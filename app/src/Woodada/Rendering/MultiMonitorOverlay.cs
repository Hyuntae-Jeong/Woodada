using Avalonia.Controls;
using Avalonia.Platform;
using Woodada.Core;
using Woodada.Platform;
using Woodada.Settings;
using Woodada.Sprites;
using Woodada.Stats;

namespace Woodada.Rendering;

/// <summary>
/// Windows all-monitor mode. A single runner state is handed between monitor-local overlays.
/// Windows are allocated lazily and never span different DPI or taskbar heights.
/// </summary>
internal sealed class MultiMonitorOverlay : IDisposable
{
    private sealed class Display
    {
        public required string Key { get; init; }
        public required Screen Screen { get; set; }
        public Runway Runway { get; set; }
        public PixelPitch Pitch { get; set; }
        public bool FullScreen { get; set; }
        public int GeometryVersion { get; set; }
        public OverlayWindow? Window { get; set; }
        public YarnPlay Yarn { get; set; } = new();
        public DakuBoard Daku { get; set; } = new();
        public List<RunnerInstance> Runners { get; } = new();

        public void CloseWindow()
        {
            var window = Window;
            Window = null;
            window?.Close();
        }
    }

    private readonly record struct Placement(string Key, int GeometryVersion);
    private readonly IPlatform _platform;
    private readonly StatsStore _stats;
    private readonly Dictionary<string, Display> _displays = new(StringComparer.Ordinal);
    private readonly Dictionary<RunnerInstance, Placement> _placements = new();
    private RouteSegment[] _route = Array.Empty<RouteSegment>();
    private bool _layered, _captureVisible = true, _lightBar;
    private int _nextGeometryVersion;
    private readonly SledTeam _sled = new();

    public MultiMonitorOverlay(IPlatform platform, StatsStore stats)
    {
        _platform = platform;
        _stats = stats;
    }

    public void Refresh(Screens screens, AppSettings settings, bool layered, bool lightBar)
    {
        if (_layered != layered)
            foreach (var display in _displays.Values) display.CloseWindow();
        _layered = layered;
        _captureVisible = !settings.HideFromCapture;
        _lightBar = lightBar;

        var route = new List<RouteSegment>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var screen in ScreenCatalog.Ordered(screens))
        {
            string key = _platform.ScreenKey(screen);
            var runway = Runway.FromBar(_platform.FindBar(screen));
            // A transient taskbar rectangle may extend a little beyond the monitor.
            // Clamp the horizontal runway to real screen pixels before building the route.
            runway = runway with { Left = Math.Max(runway.Left, screen.Bounds.X),
                Right = Math.Min(runway.Right, screen.Bounds.Right) };
            if (runway.Width <= 0 || !seen.Add(key)) continue;
            if (!_displays.TryGetValue(key, out var display))
            {
                display = new Display { Key = key, Screen = screen, Runway = runway,
                    GeometryVersion = ++_nextGeometryVersion };
                _displays.Add(key, display);
            }
            else if (display.Runway.Left != runway.Left || display.Runway.Right != runway.Right
                || display.Runway.GroundY != runway.GroundY
                || display.Runway.HangBelow != runway.HangBelow || display.Screen.Bounds != screen.Bounds)
            {
                // Reset only screen-anchored effects, not accumulated stats or usage.
                display.GeometryVersion = ++_nextGeometryVersion;
                display.Yarn = new();
                display.Daku = new();
            }
            display.Screen = screen;
            display.Runway = runway;
            display.Pitch = MonitorPitch.For(screen);
            display.Window?.SetCaptureVisible(_captureVisible);
            route.Add(new RouteSegment(key, runway.Left, runway.Right));
        }
        foreach (var key in _displays.Keys.Where(key => !seen.Contains(key)).ToArray())
        {
            _displays[key].CloseWindow();
            _displays.Remove(key);
        }
        _route = route.ToArray();
        RefreshFullScreen(settings);
    }

    public void RefreshFullScreen(AppSettings settings)
    {
        foreach (var display in _displays.Values)
        {
            display.FullScreen = settings.HideInFullScreen && _platform.CanDetectFullScreen
                && _platform.IsFullScreenAppActive(display.Screen);
            if (display.FullScreen) display.Window?.HideOverlay();
        }
    }

    /// <returns>At least one runner is visible; fish are awarded once by the controller.</returns>
    public bool Step(double dt, double seconds, IReadOnlyList<RunnerInstance> runners, MetricSampler sampler, bool sledEnabled)
    {
        foreach (var old in _placements.Keys.Where(r => !runners.Contains(r)).ToArray()) _placements.Remove(old);
        foreach (var display in _displays.Values) display.Runners.Clear();
        var (deer, santa) = SledPlayback.FindPair(runners, sledEnabled);
        bool paired = deer is not null && santa is not null;
        bool newPair = paired && (_sled.Deer != deer || _sled.Santa != santa);
        if (!paired || newPair) _sled.Release();
        if (_route.Length == 0 || runners.Count == 0 || _displays.Values.All(d => d.FullScreen))
        {
            foreach (var display in _displays.Values)
            {
                display.Window?.HideOverlay();
                if (runners.Count == 0) { display.Yarn = new(); display.Daku = new(); }
            }
            return false;
        }

        foreach (var runner in runners)
        {
            if (paired && runner == santa) continue;
            string? key = null;
            bool geometryChanged = false;
            if (_placements.TryGetValue(runner, out var placement) && _displays.TryGetValue(placement.Key, out var oldDisplay))
            {
                key = placement.Key;
                geometryChanged = placement.GeometryVersion != oldDisplay.GeometryVersion;
            }
            var step = runner.UpdateAcross(dt, sampler.Read(runner.Config.Metric), _route, key, geometryChanged);
            var display = _displays[step.Position.Key];
            _placements[runner] = new Placement(display.Key, display.GeometryVersion);
            display.Runners.Add(runner);
            AddDistance(runner, step);
            if (paired && runner == deer && santa is not null)
            {
                // A single sled team follows Rudolph, including across displays. Do not
                // let Santa independently change monitors or count a second route.
                bool handoff = newPair || step.Transferred || geometryChanged
                    || !_placements.TryGetValue(santa, out var oldSanta)
                    || oldSanta.Key != display.Key || oldSanta.GeometryVersion != display.GeometryVersion;
                AdvanceSledPassenger(_sled, runner, santa, step, dt, sampler.Read(santa.Config.Metric), handoff);
                _placements[santa] = new Placement(display.Key, display.GeometryVersion);
                display.Runners.Add(santa);
                AddDistance(santa, step);
            }
        }

        bool visible = false;
        // Clear departed overlays before presenting destination overlays. Stickers on the
        // previous screen may finish their local fade-out, without duplicating the runner.
        foreach (var display in _displays.Values)
        {
            display.Yarn.Step(dt, display.Runners, display.Runway);
            display.Daku.Step(dt, display.Runners, display.Runway);
            if (display.FullScreen || (display.Runners.Count == 0 && display.Daku.Stickers.Count == 0))
                display.Window?.HideOverlay();
        }
        foreach (var display in _displays.Values)
        {
            if (display.FullScreen || (display.Runners.Count == 0 && display.Daku.Stickers.Count == 0)) continue;
            Render(display, seconds);
            visible |= display.Runners.Count > 0;
        }
        return visible;
    }

    // Shared with the integration test: one route step and one sled update per frame.
    internal static void AdvanceSledPassenger(SledTeam sled, RunnerInstance deer, RunnerInstance santa,
        RouteStep step, double dt, double rawUsage, bool handoff)
    {
        if (handoff)
        {
            sled.Flecks.Clear();
            sled.Snow.Clear();
            santa.State.X = deer.State.X;
            santa.State.Direction = deer.State.Direction;
        }
        santa.PrepareSledPassenger(dt, rawUsage, handoff);
        sled.Step(dt, new[] { deer, santa });
        santa.UpdateSledPassenger(dt, step);
    }

    private void AddDistance(RunnerInstance runner, RouteStep step)
    {
        // Count physical travel only on visible displays; screen handoffs are not distance.
        foreach (var leg in step.Legs)
        {
            var traversed = _displays[leg.Key];
            if (!traversed.FullScreen)
                _stats.Add(runner.Config.Id, leg.Distance, leg.Distance / Math.Max(1, runner.BodySize.Width),
                    leg.Distance * traversed.Pitch.MillimetersPerPixel);
        }
    }

    private void Render(Display display, double seconds)
    {
        bool hasSled = _sled.Active && _sled.Deer is { } deer && display.Runners.Contains(deer);
        int height = display.Runners.Count == 0 ? 1
            : display.Runners.Max(r => r.Config.Size + RunnerSkins.Headroom(r.Skin, r.Config.Size));
        height = Math.Max(height, (int)Math.Ceiling(display.Daku.Reach) + 2);
        if (hasSled) height = Math.Max(height, (int)Math.Ceiling(_sled.Height) + SledTeam.Headroom((int)Math.Ceiling(_sled.Height)));
        var strip = display.Runway.GetStrip(height);
        var frames = new List<RunnerFrame>();
        SkinPainter.AddDaku(frames, display.Daku, strip.X, strip.Height);
        SkinPainter.AddYarn(frames, display.Yarn, false, strip.X, strip.Height, _lightBar);
        foreach (var runner in display.Runners)
            if (!hasSled || !_sled.Rides(runner)) SkinPainter.AddRunner(frames, runner, strip.X, strip.Height, seconds, _lightBar);
        if (hasSled) SkinPainter.AddSled(frames, _sled, strip.X, strip.Height, _lightBar);
        SkinPainter.AddYarn(frames, display.Yarn, true, strip.X, strip.Height, _lightBar);

        if (display.Window is null)
        {
            display.Window = new OverlayWindow(_layered);
            display.Window.SetCaptureVisible(_captureVisible);
        }
        display.Window.Present(strip, frames, display.Runway.HangBelow);
    }

    public void BringToTop()
    {
        foreach (var display in _displays.Values) display.Window?.BringToTop();
    }

    public void Dispose()
    {
        foreach (var display in _displays.Values) display.CloseWindow();
        _sled.Release();
        _displays.Clear();
        _placements.Clear();
    }
}
