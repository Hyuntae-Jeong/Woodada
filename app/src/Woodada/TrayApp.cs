using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using Woodada.Platform;
using Woodada.Platform.Mac;
using Woodada.Rendering;
using Woodada.Rewards;
using Woodada.Settings;
using Woodada.Sprites;
using Woodada.Stats;
using Woodada.UI;
using Woodada.Update;

namespace Woodada;

/// <summary>창 없이 트레이 아이콘(macOS는 메뉴 막대 아이콘)으로 상주하는 앱 본체.</summary>
internal sealed class TrayApp : IDisposable
{
    private readonly IPlatform _platform = PlatformServices.Current;
    private readonly IClassicDesktopStyleApplicationLifetime _lifetime;
    private readonly SettingsStore _store = new();
    private readonly StatsStore _stats = new();
    private readonly RewardStore _rewards;
    private readonly OverlayController _overlay;
    private readonly TrayIcon _tray;
    private readonly NativeMenu _menu = new();
    private readonly NativeMenuItem _settingsItem;
    private readonly NativeMenuItem _startupItem;
    private readonly NativeMenuItem _restartItem;
    private readonly NativeMenuItem _quitItem;
    private readonly DispatcherTimer _tooltipTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly CancellationTokenSource _updateCts = new();
    private SettingsWindow? _settingsWindow;

    /// <summary>설정 창을 만드는 중인지. 만드는 도중에 끼어든 트레이 클릭이 창을 하나 더 만들지 않게 막는다.</summary>
    private bool _creatingSettings;

    /// <summary>메뉴 막대 아이콘에 지금 그려 둔 생선 수 글자. null이면 고양이만 있는 기본 아이콘이다.</summary>
    private string? _menuBarCount;

    /// <summary>
    /// 업데이트 확인할 때가 됐는지 <see cref="UpdatePollInterval"/>마다 보는 타이머.
    /// 타이머 하나로 6시간을 세지 않는다. 맥에서 DispatcherTimer는 잠자는 동안 멈추는 시계로 재서,
    /// 맥을 가끔만 깨우면 며칠이 지나도 6시간이 차지 않아 확인을 한 번도 안 했다(2026-11-18, v1.3.0이 6일간 그대로).
    /// 그래서 마지막 확인 시각(<see cref="_lastUpdateCheck"/>)을 실제 시계로 기억해 두고, 깨어날 때마다 비교한다.
    /// </summary>
    private readonly DispatcherTimer _updateTimer = new() { Interval = UpdatePollInterval };

    /// <summary>확인할 때가 됐는지 보는 간격. 맥을 깨운 뒤 이 시간 안에 밀린 확인을 한다.</summary>
    private static readonly TimeSpan UpdatePollInterval = TimeSpan.FromMinutes(15);

    /// <summary>마지막으로 업데이트를 확인한 실제 시각(UTC). 잠자는 동안에도 흐른다.</summary>
    private DateTime _lastUpdateCheck;

    private bool _updateCheckRunning;

    /// <summary>설정 창이 열려 있거나 맥 화면이 꺼져 있을 때 받아 둔 업데이트. 창을 닫고 화면이 켜지면 설치한다.</summary>
    private Updater.Staged? _pendingInstall;

    /// <summary>화면이 꺼져 있어 미룬 업데이트를 설치해도 되는지 보는 타이머. 미룬 동안에만 돈다.</summary>
    private readonly DispatcherTimer _installRetryTimer = new() { Interval = TimeSpan.FromSeconds(10) };

    /// <summary>바꿔 끼울 수 없을 때(macOS .dmg 안 등) 메뉴 맨 위에 붙이는 "새 버전 받기" 항목과, 마지막으로 알림을 띄운 버전.</summary>
    private NativeMenuItem? _downloadItem;
    private string _downloadUrl = "";
    private string _downloadVersion = "";
    private Version? _notifiedVersion;

    public TrayApp(IClassicDesktopStyleApplicationLifetime lifetime, bool openSettings, bool updated, bool checkForUpdate)
    {
        _lifetime = lifetime;
        Loc.Use(_store.Current.Language);
        TryRun(_platform.MigrateLegacyStartup);
        ApplyStartupDefault();
        _rewards = new RewardStore(_stats);
        _rewards.GrantStartingItems(_store.Current);
        _overlay = new OverlayController(_store, _stats);

        _settingsItem = new NativeMenuItem();
        _settingsItem.Click += (_, _) => ShowSettings();
        _startupItem = new NativeMenuItem
        {
            ToggleType = NativeMenuItemToggleType.CheckBox,
            IsChecked = SafeIsStartupEnabled(),
        };
        _startupItem.Click += (_, _) => ToggleStartup();
        _restartItem = new NativeMenuItem();
        _restartItem.Click += (_, _) => Restart();
        _quitItem = new NativeMenuItem();
        _quitItem.Click += (_, _) => _lifetime.Shutdown();
        _menu.Items.Add(_settingsItem);
        _menu.Items.Add(_startupItem);
        _menu.Items.Add(_restartItem);
        _menu.Items.Add(_quitItem);
        LabelMenu();
        _store.Changed += (_, _) => OnLanguageMaybeChanged();

        _tray = new TrayIcon
        {
            // macOS는 다른 메뉴 막대 아이콘처럼 한 색으로 칠해지는 템플릿 아이콘을 쓴다.
            Icon = OperatingSystem.IsMacOS() ? AppIcon.LoadMenuBarTemplate() : AppIcon.Load(),
            ToolTipText = AppInfo.Tag + "Woodada",
            Menu = _menu,
            IsVisible = true,
        };
        // 아이콘을 넣은 뒤에 켜야 그 그림에 템플릿 표시가 붙는다.
        if (OperatingSystem.IsMacOS()) MacOSProperties.SetIsTemplateIcon(_tray, true);
        UpdateMenuBarCount();
        _store.Changed += (_, _) => UpdateMenuBarCount();
        _rewards.Changed += (_, _) => UpdateMenuBarCount(); // 생선을 쓰면 1초를 기다리지 않고 바로 줄인다
        // Windows에서 아이콘을 왼쪽 클릭하면 설정을 연다. macOS는 누르면 메뉴가 열린다.
        _tray.Clicked += (_, _) => ShowSettings();

        _tooltipTimer.Tick += (_, _) =>
        {
            // 설정 창을 열지 않고도 마우스만 올려 생선 수를 볼 수 있게 둘째 줄에 늘 넣는다.
            // 이모지는 Windows 툴팁에서 흑백이나 네모로 깨질 수 있어 글자로만 쓴다.
            string fish = GameArt.FormatCount(_rewards.Fish);
            _tray.ToolTipText = $"{AppInfo.Tag}CPU {_overlay.Sampler.Cpu:0}% · Memory {_overlay.Sampler.Memory:0}%\n"
                + Loc.T($"생선 {fish}개", $"{fish} fish");
            UpdateMenuBarCount();
        };
        _tooltipTimer.Start();

        // 로그오프·종료 때는 앱이 정상 종료 경로를 못 탈 수 있으니 기록부터 저장한다.
        _lifetime.ShutdownRequested += (_, _) => _overlay.SaveStats();
        AppDomain.CurrentDomain.ProcessExit += (_, _) => _stats.Save();

        _installRetryTimer.Tick += (_, _) => InstallPending();

        if (openSettings) ShowSettings();
        if (updated) Toast.Show("Woodada", Loc.T($"v{Updater.Current.ToString(3)}(으)로 업데이트했어요.", $"Updated to v{Updater.Current.ToString(3)}."));
        // 로컬 빌드(0.0.0)는 업데이트하지 않는다.
        if (Updater.IsReleaseBuild)
        {
            _updateTimer.Tick += (_, _) => RunUpdateCheckIfDue();
            Updater.DeleteLegacyCheckRecord();
            // 켜질 때 바로 한 번 확인하고, 그 뒤로 켜져 있는 동안 6시간마다 확인한다.
            // 설치에 실패해 다시 뜬 실행(checkForUpdate=false)은 같은 업데이트를 또 받지 않도록 6시간을 꽉 채워 기다린다.
            if (checkForUpdate) _ = RunUpdateCheckAsync();
            else _lastUpdateCheck = DateTime.UtcNow;
            _updateTimer.Start();
        }
    }

    /// <summary>마지막 확인에서 실제 시간으로 6시간이 지났으면 확인한다. 시계를 뒤로 돌렸으면 지난 것으로 본다.</summary>
    private void RunUpdateCheckIfDue()
    {
        var now = DateTime.UtcNow;
        if (now - _lastUpdateCheck >= Updater.CheckInterval || now < _lastUpdateCheck) _ = RunUpdateCheckAsync();
    }

    /// <summary>새 릴리즈를 한 번 확인한다. 실패해도 다음 확인은 6시간 뒤다.</summary>
    private async Task RunUpdateCheckAsync()
    {
        if (_updateCheckRunning) return;
        _updateCheckRunning = true;
        _lastUpdateCheck = DateTime.UtcNow;
        try
        {
            await CheckForUpdateAsync();
        }
        finally
        {
            _updateCheckRunning = false;
        }
    }

    /// <summary>
    /// 새 릴리즈가 있으면 묻지 않고 바꿔 끼운 뒤 다시 실행한다. 내려받기는 백그라운드에서, 설치 단계로 넘기고 종료하는 건 UI 스레드에서 한다.
    /// 설정 창이 열려 있으면 쓰던 화면이 갑자기 닫히지 않게 창을 닫을 때까지 설치를 미룬다.
    /// macOS에서 바꿔 끼울 수 없는 곳(.dmg 안, 쓰기 권한 없는 폴더)에서 돌면 알림과 메뉴 항목으로 새 버전을 알려 주기만 한다.
    /// </summary>
    private async Task CheckForUpdateAsync()
    {
        try
        {
            if (_pendingInstall is not null) return; // 이미 받아 둔 업데이트가 설정 창이 닫히거나 화면이 켜지길 기다리는 중
            if (OperatingSystem.IsWindows() || Updater.CanInstallHere())
            {
                var staged = await Task.Run(() => Updater.PrepareAsync(_updateCts.Token));
                if (staged is null || _updateCts.IsCancellationRequested) return;
                if (_settingsWindow is not null)
                {
                    _pendingInstall = staged;
                    Updater.Log($"v{staged.Version.ToString(3)}을 받아 두었습니다. 설정 창을 닫으면 설치합니다");
                    return;
                }
                Install(staged);
                return;
            }

            var release = await Task.Run(() => Updater.FindNewerReleaseAsync(_updateCts.Token));
            if (release is null || _updateCts.IsCancellationRequested) return;
            NotifyNewRelease(release);
        }
        catch (Exception ex)
        {
            // 버려진 Task라 여기서 잡지 않으면 실패가 아무 흔적 없이 사라진다. 앱은 지금 버전으로 계속 돈다.
            Updater.Log($"업데이트 확인 실패: {ex.Message}");
        }
    }

    private void Install(Updater.Staged staged)
    {
        // 맥이 화면 없이 잠깐 깬 사이에 설치하면, 도중에 다시 잠들고 새 앱도 화면 없이 떠야 한다. 화면이 켜진 뒤에 설치한다.
        if (OperatingSystem.IsMacOS() && !MacDisplayGate.HasAwakeDisplay())
        {
            if (!_installRetryTimer.IsEnabled) Updater.Log($"v{staged.Version.ToString(3)}을 받아 두었습니다. 화면이 켜지면 설치합니다");
            _pendingInstall = staged;
            _installRetryTimer.Start();
            return;
        }
        _installRetryTimer.Stop();
        if (Updater.StartInstaller(staged)) _lifetime.Shutdown();
    }

    /// <summary>미뤄 둔 업데이트가 있으면 설치해 본다. 설정 창이 열려 있으면 창을 닫을 때 다시 온다.</summary>
    private void InstallPending()
    {
        if (_settingsWindow is not null || _pendingInstall is not { } staged) return;
        _pendingInstall = null;
        Install(staged);
    }

    /// <summary>
    /// 바꿔 끼울 수 없을 때만 온다. 메뉴 맨 위에 "새 버전 받기"를 하나만 두고 버전을 맞춘다.
    /// 알림은 새 버전마다 한 번만 띄운다. 6시간 뒤 확인에서 같은 버전이 또 보여도 다시 알리지 않는다.
    /// </summary>
    private void NotifyNewRelease(Updater.Release release)
    {
        string version = release.Version.ToString(3);
        _downloadUrl = release.PageUrl;
        if (_downloadItem is null)
        {
            _downloadItem = new NativeMenuItem();
            _downloadItem.Click += (_, _) => ExternalLinks.Open(_downloadUrl);
            _menu.Items.Insert(0, _downloadItem);
        }
        _downloadVersion = version;
        LabelMenu();

        if (release.Version == _notifiedVersion) return;
        _notifiedVersion = release.Version;
        Toast.Show(Loc.T("새 버전이 나왔어요", "A new version is out"),
            Loc.T($"Woodada v{version}을 받을 수 있어요. 눌러서 다운로드 페이지를 열어요.", $"Woodada v{version} is ready. Click to open the download page."),
            () => ExternalLinks.Open(_downloadUrl));
    }

    private void ShowSettings(SettingsWindow.Page page = SettingsWindow.Page.Cats, PixelPoint? position = null)
    {
        if (_settingsWindow is not null)
        {
            _settingsWindow.ShowPage(page);
            _settingsWindow.Activate();
            return;
        }
        // 트레이 아이콘을 더블클릭하면 클릭이 두 번 오는데, 탐색기는 이 클릭을 줄 세우지 않고 바로 보내서(sent message)
        // 첫 클릭으로 설정 창을 만드는 도중에 두 번째 클릭이 끼어들 수 있다. 그때는 _settingsWindow가 아직 비어 있어
        // 창이 하나 더 생기므로, 만드는 중이면 새로 만들지 않는다.
        if (_creatingSettings) return;
        SettingsWindow window;
        _creatingSettings = true;
        try { window = new SettingsWindow(_store, _stats, _rewards, _overlay.Sampler); }
        finally { _creatingSettings = false; }
        _settingsWindow = window;
        window.ShowPage(page);
        if (position is { } p)
        {
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Position = p;
        }
        window.Closed += (_, _) =>
        {
            if (_settingsWindow != window) return; // 언어를 바꿔 다시 연 창이 이어받았다
            _settingsWindow = null;
            InstallPending();
        };
        window.Show();
        window.Activate();
    }

    /// <summary>
    /// 일반 탭에서 켜 두면(macOS만) 메뉴 막대 아이콘 옆에 생선 수를 그린다. 1초마다 불리지만
    /// 보이는 글자가 바뀔 때만 그림을 다시 만든다(12.3k처럼 줄인 뒤로는 100마리마다 한 번).
    /// </summary>
    private void UpdateMenuBarCount()
    {
        if (!OperatingSystem.IsMacOS()) return;
        string? text = _store.Current.ShowFishInMenuBar ? MenuBarIcon.FormatCount(_rewards.Fish) : null;
        if (text == _menuBarCount) return;
        _menuBarCount = text;
        try
        {
            _tray.Icon = text is null ? AppIcon.LoadMenuBarTemplate() : MenuBarIcon.Render(text);
            // 숫자를 붙이면 그림이 넓어지니 항목 폭을 그림에 맞춘다. 끄면 원래 정사각형 폭으로 돌린다.
            if (!MacStatusItem.SetFitsImage(text is not null))
                Updater.Log("메뉴 막대 항목을 찾지 못해 폭을 바꾸지 못했습니다");
        }
        catch (Exception ex)
        {
            // 그리기에 실패해도 앱은 기본 아이콘으로 계속 돈다.
            Updater.Log($"메뉴 막대 생선 수를 그리지 못했습니다: {ex.Message}");
        }
    }

    /// <summary>
    /// 같은 실행 파일을 새로 띄우고 끝낸다. 개발용으로 띄웠으면 개발용이, 설치한 앱이면 설치한 앱이 다시 뜬다.
    /// 새 앱은 이 앱이 끝나길 기다렸다가 뜬다. 띄우지 못하면 끝내지 않고 그대로 둔다.
    /// </summary>
    private void Restart()
    {
        // 개발용 앱은 고친 코드를 보려고 재시작하므로 다시 빌드해서 띄운다.
        if ((AppInfo.IsDev && Updater.StartDevRebuild()) || Updater.StartRestart()) _lifetime.Shutdown();
        else Toast.Show("Woodada", Loc.T("다시 시작하지 못했어요. 종료 후 직접 실행해 주세요.", "Couldn't restart. Quit and open Woodada again."));
    }

    /// <summary>메뉴 글자를 지금 언어로 맞춘다.</summary>
    private void LabelMenu()
    {
        _settingsItem.Header = Loc.T("설정…", "Settings…");
        _startupItem.Header = _platform.StartupMenuLabel;
        _restartItem.Header = AppInfo.IsDev ? Loc.T("다시 빌드해서 재시작", "Rebuild and restart") : Loc.T("재시작", "Restart");
        _quitItem.Header = Loc.T("종료", "Quit");
        if (_downloadItem is not null)
            _downloadItem.Header = Loc.T($"새 버전 v{_downloadVersion} 받기…", $"Get v{_downloadVersion}…");
    }

    /// <summary>
    /// 일반 탭에서 언어를 바꾸면 메뉴 글자를 바꾸고, 설정 창은 같은 자리·같은 탭(일반)에서 새 언어로 다시 연다.
    /// 창의 글자는 만들 때 정해지는 게 많아서, 하나씩 바꾸기보다 새로 여는 편이 빠짐없다.
    /// 설정 창의 이벤트 처리 도중이라 닫기는 그 처리가 끝난 뒤로 미룬다.
    /// </summary>
    private void OnLanguageMaybeChanged()
    {
        if (!Loc.Use(_store.Current.Language)) return;
        LabelMenu();
        if (_settingsWindow is not { } old) return;
        Dispatcher.UIThread.Post(() =>
        {
            if (_settingsWindow != old) return;
            var position = old.Position;
            _settingsWindow = null;
            ShowSettings(SettingsWindow.Page.General, position);
            old.Close();
        });
    }

    /// <summary>
    /// 처음 설치해서 띄우면 "시작 시 실행"을 켠다. 한 번만 하므로 그 뒤 사용자가 끄면 꺼진 채로 둔다.
    /// 개발용 빌드는 PC를 켤 때마다 뜨면 귀찮으니 건너뛴다.
    /// 맥에서 DMG 안에서 바로 띄운 경우처럼 등록할 수 없는 자리면 표시를 남기지 않고 다음 실행 때 다시 해 본다.
    /// </summary>
    private void ApplyStartupDefault()
    {
        var settings = _store.Current;
        if (settings.StartupDefaultApplied || AppInfo.IsDev || !_platform.CanRegisterStartupHere) return;
        try { _platform.SetStartup(true); }
        catch (Exception) { return; } // 등록이 막혔으면(권한·보안 프로그램) 다음 실행 때 다시 해 본다
        var updated = settings.Clone();
        updated.StartupDefaultApplied = true;
        _store.Update(updated);
    }

    private bool SafeIsStartupEnabled()
    {
        try { return _platform.IsStartupEnabled(); }
        catch (Exception) { return false; }
    }

    private void ToggleStartup()
    {
        TryRun(() => _platform.SetStartup(!_platform.IsStartupEnabled()));
        _startupItem.IsChecked = SafeIsStartupEnabled();
    }

    /// <summary>자동 실행 등록이 막혀 있어도(권한·보안 프로그램) 앱은 계속 돌아야 한다.</summary>
    private static void TryRun(Action action)
    {
        try { action(); }
        catch (Exception) { }
    }

    public void Dispose()
    {
        _updateCts.Cancel();
        _updateTimer.Stop();
        _installRetryTimer.Stop();
        _tooltipTimer.Stop();
        _settingsWindow?.Close();
        _tray.IsVisible = false;
        _tray.Dispose();
        _overlay.Dispose();
    }
}
