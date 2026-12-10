using System.Diagnostics;
using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using Woodada.Core;
using Woodada.Platform;
using Woodada.Settings;
using Woodada.Sprites;
using Woodada.Stats;

namespace Woodada.Rendering;

/// <summary>프레임 루프: 지표 샘플링 → 러너 이동 → 오버레이 창에 그리기. 모든 OS에서 같은 코드다.</summary>
internal sealed class OverlayController : IDisposable
{
    private const double SampleInterval = 0.5;
    private const double GeometryInterval = 1.0;
    private const double TopmostInterval = 0.5;
    private const double MaxFrameDelta = 0.25; // 절전·디버거 정지 후 돌아왔을 때 순간이동 방지
    /// <summary>
    /// 맨 앞 창이 바뀐 뒤 이 시간 동안은 전체 화면 여부를 <see cref="FastFullScreenInterval"/>마다 본다.
    /// 캡처 도구(Win+Shift+S)처럼 화면을 덮는 창은 앞에 온 뒤 조금 있다 화면을 다 덮어서, 바뀐 순간 한 번만 보면 놓친다.
    /// </summary>
    private const double FastFullScreenWindow = 1.5;
    private const double FastFullScreenInterval = 0.1;

    private readonly IPlatform _platform = PlatformServices.Current;
    private readonly SettingsStore _store;
    private readonly StatsStore _stats;
    /// <summary>캡처에서 빼는 방식이 바뀌면 새로 만든다(<see cref="EnsureWindowMode"/>).</summary>
    private OverlayWindow _window;
    private readonly DispatcherTimer _timer = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly List<RunnerInstance> _runners = new();
    /// <summary>털실냥들이 차는 털실. 두 마리가 털실냥이면 하나를 같이 쓴다.</summary>
    private readonly YarnPlay _yarn = new();
    /// <summary>다꾸냥들이 붙인 스티커. 두 마리가 다꾸냥이면 같은 판에 붙인다.</summary>
    private readonly DakuBoard _daku = new();
    /// <summary>한 러너가 루돌프냥, 다른 러너가 산타냥이면 둘이 묶여 타는 썰매.</summary>
    private readonly SledTeam _sled = new();
    private readonly FishMeter _fish = new();

    private double _last;
    private double _sampleAcc, _geometryAcc, _topmostAcc, _fullScreenAcc;
    /// <summary>이 시각(_clock 초)까지 전체 화면 여부를 자주 본다.</summary>
    private double _fastFullScreenUntil;
    private readonly IDisposable _foregroundWatch;
    private Screen? _screen;
    private Runway _runway;
    private PixelPitch _pitch = new(0.25, false, null, 0, 0);
    private bool _fullScreenApp;
    private bool _lightBar;
    private MultiMonitorOverlay? _multi;

    public OverlayController(SettingsStore store, StatsStore stats)
    {
        _store = store;
        _stats = stats;
        Sampler = new MetricSampler();
        _window = CreateWindow(NeedsLayeredWindow(store.Current));
        _store.Changed += (_, _) => ApplySettings();

        ApplySettings();

        _timer.Tick += (_, _) => Tick();
        _timer.Start();
        _foregroundWatch = _platform.WatchForeground(OnForegroundChanged);
    }

    /// <summary>맨 앞 창이 바뀌었다. 바로 한 번 보고, 잠시 동안 자주 본다.</summary>
    private void OnForegroundChanged()
    {
        _fastFullScreenUntil = _clock.Elapsed.TotalSeconds + FastFullScreenWindow;
        _fullScreenAcc = 0;
        RefreshFullScreen();
    }

    public MetricSampler Sampler { get; }

    /// <summary>Windows에서 캡처에서 뺄 때는 그림을 OS에 직접 넘기는 창을 쓴다(WindowsPlatform 참고).</summary>
    private bool NeedsLayeredWindow(AppSettings settings) =>
        settings.HideFromCapture && _platform.CanHideFromCapture && _platform.CaptureHidingNeedsLayeredSurface;

    private OverlayWindow CreateWindow(bool layered)
    {
        var window = new OverlayWindow(layered);
        window.Screens.Changed += OnDisplayChanged;
        return window;
    }

    /// <summary>그리는 방식이 설정과 다르면 창을 바꾼다. 새 창은 다음 프레임에 뜬다.</summary>
    private void EnsureWindowMode(AppSettings settings)
    {
        bool layered = NeedsLayeredWindow(settings);
        if (_window.IsLayered == layered) return;
        var old = _window;
        _window = CreateWindow(layered);
        old.Screens.Changed -= OnDisplayChanged;
        old.Close();
    }

    private void OnDisplayChanged(object? sender, EventArgs e)
    {
        MonitorPitch.Invalidate();
        RefreshEnvironment();
    }

    /// <summary>설정이 바뀌면 러너 목록을 다시 만들되, 같은 Id 러너는 위치·방향을 유지한다.</summary>
    private void ApplySettings()
    {
        var settings = _store.Current;
        if (!settings.SledEnabled) _sled.Release();
        RefreshEnvironment(); // 모니터가 바뀌었을 수 있으니 다음 주기를 기다리지 않고 바로 다시 잡는다
        _timer.Interval = TimeSpan.FromMilliseconds(Math.Max(1, 1000 / settings.FramesPerSecond));
        EnsureWindowMode(settings);
        _window.SetCaptureVisible(!settings.HideFromCapture);

        var existing = _runners.ToDictionary(r => r.Config.Id);
        _runners.Clear();
        foreach (var cfg in settings.Runners.Where(r => r.Enabled))
        {
            var sprite = SpriteRegistry.Get(cfg.SpriteId);
            if (existing.TryGetValue(cfg.Id, out var runner))
            {
                runner.Config = cfg;
                runner.Sprite = sprite;
            }
            else
            {
                runner = new RunnerInstance(cfg, sprite);
            }
            _runners.Add(runner);
        }
    }

    private void RefreshEnvironment()
    {
        var settings = _store.Current;
        if (ScreenCatalog.IsAllMonitors(settings.MonitorDeviceName))
        {
            if (_multi is null)
            {
                _window.HideOverlay();
                _sled.Release();
                _yarn.Step(0, Array.Empty<RunnerInstance>(), default);
                _daku.Step(0, Array.Empty<RunnerInstance>(), default);
                foreach (var r in _runners) r.ResetPlacement();
                _multi = new MultiMonitorOverlay(_platform, _stats);
            }
            _multi.Refresh(_window.Screens, settings, NeedsLayeredWindow(settings), SafeIsBarLight());
            return;
        }
        if (_multi is not null)
        {
            _multi.Dispose();
            _multi = null;
            foreach (var r in _runners) r.ResetPlacement();
        }
        _screen = ScreenCatalog.Resolve(_window.Screens, settings.MonitorDeviceName);
        if (_screen is not { } screen)
        {
            _runway = default;
            return;
        }
        _runway = Runway.FromBar(_platform.FindBar(screen));
        _pitch = MonitorPitch.For(screen);
        _lightBar = SafeIsBarLight();
        RefreshFullScreen();
    }

    /// <summary>전체 화면 여부만 다시 본다. 가벼워서 맨 앞 창이 바뀐 직후 자주 불러도 된다.</summary>
    private void RefreshFullScreen()
    {
        var settings = _store.Current;
        if (_multi is not null)
        {
            _multi.RefreshFullScreen(settings);
            return;
        }
        _fullScreenApp = _screen is { } screen && settings.HideInFullScreen && _platform.CanDetectFullScreen
            && _platform.IsFullScreenAppActive(screen);
    }

    private void Tick()
    {
        double now = _clock.Elapsed.TotalSeconds;
        double dt = Math.Min(now - _last, MaxFrameDelta);
        _last = now;
        // 고양이가 숨어 있는 시간도 센다. 그동안 생선이 안 모이는 것까지 속도에 들어가야 한다.
        _stats.Pace.Tick(dt);

        _sampleAcc += dt;
        if (_sampleAcc >= SampleInterval)
        {
            Sampler.Sample();
            _sampleAcc = 0;
        }

        _geometryAcc += dt;
        if (_geometryAcc >= GeometryInterval)
        {
            RefreshEnvironment();
            _geometryAcc = 0;
        }
        else if (now < _fastFullScreenUntil)
        {
            _fullScreenAcc += dt;
            if (_fullScreenAcc >= FastFullScreenInterval)
            {
                RefreshFullScreen();
                _fullScreenAcc = 0;
            }
        }

        if (_multi is not null)
        {
            bool visible = _multi.Step(dt, now, _runners, Sampler, _store.Current.SledEnabled);
            if (visible) _stats.AddFish(_fish.Advance(dt, Sampler));
            _stats.SaveIfDue();
            _topmostAcc += dt;
            if (_topmostAcc >= TopmostInterval)
            {
                _multi.BringToTop();
                _topmostAcc = 0;
            }
            return;
        }

        if (_runners.Count == 0 || _fullScreenApp || _runway.Width <= 0)
        {
            _window.HideOverlay();
            if (_runners.Count == 0) _sled.Release();
            return;
        }

        foreach (var r in _runners)
        {
            double moved = r.Update(dt, Sampler.Read(r.Config.Metric), _runway);
            // 지금 달리는 모니터 기준으로 바로 환산해 둔다. 나중에 합계를 한꺼번에 바꾸면
            // 모니터를 옮겨 다닌 기록이 한 모니터 기준으로 뭉개진다.
            _stats.Add(r.Config.Id, moved, moved / Math.Max(1, r.BodySize.Width), moved * _pitch.MillimetersPerPixel);
        }
        _yarn.Step(dt, _runners, _runway);
        _daku.Step(dt, _runners, _runway);
        SledPlayback.StepSingle(_sled, dt, _runners, _store.Current.SledEnabled);
        // 생선은 러너 기록과 따로 센다. 한 마리라도 떠 있으면 켜고 끈 것과 상관없이 CPU·메모리 몫이 다 쌓인다.
        // 둘 다 끄거나 숨어 있으면 위에서 이미 돌아갔으니 쌓이지 않는다.
        _stats.AddFish(_fish.Advance(dt, Sampler));
        _stats.SaveIfDue();
        Render();

        _topmostAcc += dt;
        if (_topmostAcc >= TopmostInterval)
        {
            _window.BringToTop();
            _topmostAcc = 0;
        }
    }

    private void Render()
    {
        // 몸 위 여유분: 출렁임, 그리고 스킨이 있으면 떠오르는 높이와 몸 밖으로 번지는 발광까지.
        int stripHeight = _runners.Max(r => r.Config.Size + RunnerSkins.Headroom(r.Skin, r.Config.Size));
        // 다꾸냥을 작게 줄였거나 꺼도, 남은 스티커가 다 떨어질 때까지는 띠를 그 높이만큼 남긴다.
        stripHeight = Math.Max(stripHeight, (int)Math.Ceiling(_daku.Reach) + 2);
        // 썰매는 하늘로 뜨고 그 위에 산타냥이 앉으니 썰매 한 벌 키만큼 더 둔다.
        if (_sled.Active) stripHeight = Math.Max(stripHeight, (int)Math.Ceiling(_sled.Height) + SledTeam.Headroom((int)Math.Ceiling(_sled.Height)));
        var strip = _runway.GetStrip(stripHeight);
        double seconds = _clock.Elapsed.TotalSeconds;

        var frames = new List<RunnerFrame>();
        SkinPainter.AddDaku(frames, _daku, strip.X, strip.Height);
        SkinPainter.AddYarn(frames, _yarn, front: false, strip.X, strip.Height, _lightBar);
        foreach (var r in _runners)
            if (!_sled.Rides(r)) SkinPainter.AddRunner(frames, r, strip.X, strip.Height, seconds, _lightBar);
        SkinPainter.AddSled(frames, _sled, strip.X, strip.Height, _lightBar);
        SkinPainter.AddYarn(frames, _yarn, front: true, strip.X, strip.Height, _lightBar);

        _window.Present(strip, frames, _runway.HangBelow);
    }

    /// <summary>테마를 못 읽어도(레지스트리 권한 등) 러너는 계속 달려야 하니 어두운 막대로 본다.</summary>
    private bool SafeIsBarLight()
    {
        try { return _platform.IsBarLight(); }
        catch (Exception) { return false; }
    }

    /// <summary>로그오프·종료처럼 정상 종료 경로를 못 탈 수 있을 때 먼저 불러 기록을 남긴다.</summary>
    public void SaveStats() => _stats.Save();

    public void Dispose()
    {
        _foregroundWatch.Dispose();
        _window.Screens.Changed -= OnDisplayChanged;
        _timer.Stop();
        Sampler.Dispose();
        _multi?.Dispose();
        _sled.Release();
        _stats.Save();
        _window.Close();
    }
}
