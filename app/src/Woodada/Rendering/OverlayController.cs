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
/// <remarks>
/// 모든 모니터 모드에서는 모니터들의 작업표시줄을 왼쪽부터 이어 붙인 트랙 하나(<see cref="_track"/>) 위에서
/// 러너·털실·스티커·썰매가 한 모니터일 때와 똑같이 움직인다. 그림도 트랙 좌표로 한 번 만들고, 모니터마다 창을 하나씩 두어
/// 자기 구간만큼 옮겨 보여 준다. 그래서 모니터를 넘어가도 잔상·새끼·서리·포탈이 끊기지 않고, 경계에 걸친 고양이는 양쪽에 반씩 보인다.
/// 모니터가 하나면 트랙이 그 작업표시줄과 같은 화면 좌표라 예전과 똑같다.
/// </remarks>
internal sealed class OverlayController : IDisposable
{
    /// <summary>러너가 달리는 모니터 하나와 그 모니터가 트랙에서 맡은 구간.</summary>
    private sealed class Display
    {
        public required Screen Screen { get; init; }
        public required Runway Runway { get; init; }
        public required PixelPitch Pitch { get; init; }
        /// <summary>이 모니터 작업표시줄 왼쪽 끝이 트랙에서 놓이는 자리.</summary>
        public required int TrackLeft { get; init; }
        public int TrackRight => TrackLeft + Runway.Width;
        public bool FullScreen { get; set; }
    }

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
    /// <summary>
    /// 모니터(<see cref="_displays"/>)마다 하나씩, 같은 순서로. 첫 창은 늘 있고 모니터 목록(Screens)을 읽는 데도 쓴다.
    /// 캡처에서 빼는 방식이 바뀌면 모두 새로 만든다(<see cref="SyncWindows"/>).
    /// </summary>
    private readonly List<OverlayWindow> _windows = new();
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
    private readonly List<Display> _displays = new();
    /// <summary>러너가 실제로 달리는 트랙. 모니터 구간들을 이어 붙인 것이라 GroundY·HangBelow는 쓰지 않는다(모니터마다 다르다).</summary>
    private Runway _track;
    private bool _lightBar;

    public OverlayController(SettingsStore store, StatsStore stats)
    {
        _store = store;
        _stats = stats;
        Sampler = new MetricSampler();
        _windows.Add(CreateHostWindow(NeedsLayeredWindow(store.Current)));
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

    private OverlayWindow Host => _windows[0];

    private OverlayWindow CreateHostWindow(bool layered)
    {
        var window = new OverlayWindow(layered);
        window.Screens.Changed += OnDisplayChanged;
        return window;
    }

    /// <summary>
    /// 창을 모니터 수만큼 맞추고, 그리는 방식이 설정과 다르면 모두 바꾼다. 새 창은 다음 프레임에 뜬다.
    /// 모니터 순서가 바뀌어 창이 다른 모니터를 맡게 돼도 다음 Present에서 그 자리·배율로 옮겨 간다.
    /// </summary>
    private void SyncWindows()
    {
        var settings = _store.Current;
        bool layered = NeedsLayeredWindow(settings);
        if (Host.IsLayered != layered)
        {
            var old = _windows.ToList();
            _windows.Clear();
            _windows.Add(CreateHostWindow(layered));
            old[0].Screens.Changed -= OnDisplayChanged;
            foreach (var w in old) w.Close();
        }
        int want = Math.Max(1, _displays.Count);
        while (_windows.Count < want) _windows.Add(new OverlayWindow(layered));
        while (_windows.Count > want)
        {
            _windows[^1].Close();
            _windows.RemoveAt(_windows.Count - 1);
        }
        foreach (var w in _windows) w.SetCaptureVisible(!settings.HideFromCapture);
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
        RefreshEnvironment(); // 모니터가 바뀌었을 수 있으니 다음 주기를 기다리지 않고 바로 다시 잡는다. 창도 여기서 맞춘다.
        _timer.Interval = TimeSpan.FromMilliseconds(Math.Max(1, 1000 / settings.FramesPerSecond));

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
        _displays.Clear();
        int next = 0;
        foreach (var screen in ScreenCatalog.ResolveAll(Host.Screens, settings.MonitorDeviceName))
        {
            var runway = Runway.FromBar(_platform.FindBar(screen));
            // 작업표시줄 사각형이 화면 밖으로 조금 걸쳐 나오는 때가 있다. 옆 모니터 구간과 겹치지 않게 화면 안으로 자른다.
            runway = runway with { Left = Math.Max(runway.Left, screen.Bounds.X), Right = Math.Min(runway.Right, screen.Bounds.Right) };
            if (runway.Width <= 0) continue;
            // 첫 구간은 화면 좌표 그대로 둔다. 모니터가 하나면 트랙이 작업표시줄과 같아 예전과 똑같다.
            if (_displays.Count == 0) next = runway.Left;
            _displays.Add(new Display { Screen = screen, Runway = runway, Pitch = MonitorPitch.For(screen), TrackLeft = next });
            next += runway.Width;
        }
        _track = _displays.Count == 0 ? default : new Runway(_displays[0].TrackLeft, next, 0, HangBelow: false);
        _lightBar = SafeIsBarLight();
        RefreshFullScreen();
        SyncWindows();
    }

    /// <summary>전체 화면 여부만 다시 본다. 가벼워서 맨 앞 창이 바뀐 직후 자주 불러도 된다.</summary>
    private void RefreshFullScreen()
    {
        var settings = _store.Current;
        bool check = settings.HideInFullScreen && _platform.CanDetectFullScreen;
        foreach (var d in _displays) d.FullScreen = check && _platform.IsFullScreenAppActive(d.Screen);
    }

    /// <summary>트랙 위 x가 놓인 모니터. 양 끝 밖이면 가까운 끝 모니터.</summary>
    private Display DisplayAt(double x)
    {
        foreach (var d in _displays)
            if (x < d.TrackRight) return d;
        return _displays[^1];
    }

    private void HideAll()
    {
        foreach (var w in _windows) w.HideOverlay();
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

        // 모든 모니터 모드에서는 모든 모니터가 전체 화면 앱에 가려졌을 때만 멈춘다. 하나라도 보이면 트랙 전체가 계속 돈다.
        if (_runners.Count == 0 || _track.Width <= 0 || _displays.All(d => d.FullScreen))
        {
            HideAll();
            return;
        }

        bool anyVisible = false;
        foreach (var r in _runners)
        {
            double moved = r.Update(dt, Sampler.Read(r.Config.Metric), _track);
            // 지금 달리는 모니터 기준으로 바로 환산해 둔다. 나중에 합계를 한꺼번에 바꾸면
            // 모니터를 옮겨 다닌 기록이 한 모니터 기준으로 뭉개진다.
            // 전체 화면 앱에 가려진 모니터를 지나는 동안은 보이지 않으니 기록에 넣지 않는다.
            var on = DisplayAt(r.State.X + r.BodySize.Width / 2);
            if (on.FullScreen) continue;
            anyVisible = true;
            _stats.Add(r.Config.Id, moved, moved / Math.Max(1, r.BodySize.Width), moved * on.Pitch.MillimetersPerPixel);
        }
        _yarn.Step(dt, _runners, _track);
        _daku.Step(dt, _runners, _track);
        _sled.Step(dt, _runners);
        // 생선은 러너 기록과 따로 센다. 한 마리라도 보이면 켜고 끈 것과 상관없이 CPU·메모리 몫이 다 쌓인다.
        // 둘 다 끄거나 숨어 있으면(가려진 모니터에만 있어도) 쌓이지 않는다.
        if (anyVisible) _stats.AddFish(_fish.Advance(dt, Sampler));
        _stats.SaveIfDue();
        Render();

        _topmostAcc += dt;
        if (_topmostAcc >= TopmostInterval)
        {
            foreach (var w in _windows) w.BringToTop();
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
        double seconds = _clock.Elapsed.TotalSeconds;

        // 트랙 좌표로 한 번만 만든다(SkinPainter.Shift 참고). 모니터마다 띠 높이가 같아 바닥선도 같다.
        var frames = new List<RunnerFrame>();
        SkinPainter.AddDaku(frames, _daku, 0, stripHeight);
        SkinPainter.AddYarn(frames, _yarn, front: false, 0, stripHeight, _lightBar);
        foreach (var r in _runners)
            if (!_sled.Rides(r)) SkinPainter.AddRunner(frames, r, 0, stripHeight, seconds, _lightBar);
        SkinPainter.AddSled(frames, _sled, 0, stripHeight, _lightBar);
        SkinPainter.AddYarn(frames, _yarn, front: true, 0, stripHeight, _lightBar);

        for (int i = 0; i < _displays.Count; i++)
        {
            var d = _displays[i];
            if (d.FullScreen)
            {
                _windows[i].HideOverlay();
                continue;
            }
            // 모니터 구간 밖의 그림은 창 밖이라 잘려서 안 보인다. 경계에 걸친 고양이는 양쪽 창에 나뉘어 보인다.
            _windows[i].Present(d.Runway.GetStrip(stripHeight), SkinPainter.Shift(frames, d.TrackLeft), d.Runway.HangBelow);
        }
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
        Host.Screens.Changed -= OnDisplayChanged;
        _timer.Stop();
        _stats.Save();
        foreach (var w in _windows) w.Close();
    }
}
