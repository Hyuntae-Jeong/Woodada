using Avalonia;
using Avalonia.Media;
using Woodada.Core;
using Woodada.Rendering;
using Woodada.Rewards;
using Woodada.Settings;
using Woodada.Sprites;
using Woodada.Update;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        AppBuilder.Configure<TestApplication>().UsePlatformDetect().SetupWithoutStarting();
        int checks = 0;
        void Check(bool ok, string name)
        {
            if (!ok) throw new Exception("FAIL: " + name);
            Console.WriteLine("PASS: " + name); checks++;
        }
        Check(!Updater.IsReleaseBuild, "fork updater disabled independently of version");
        Check(Updater.Current.Major > 0, "nonzero application version");
        Check(Woodada.ExternalLinks.HomepageUrl() == "https://github.com/mybrainz-git/Woodada-MultiMonitor/releases", "fork manual release link");
        Check(RewardCatalog.LimitedSaleOpen(new DateTime(2026, 12, 1)), "sale opens Dec 1");
        Check(!RewardCatalog.LimitedSaleOpen(new DateTime(2027, 1, 1)), "sale ends Jan 1");
        Check(RewardCatalog.LimitedPrice == 500, "upstream limited price");
        Check(!RewardCatalog.IsAvailable(RunnerSkin.AngelDevil), "unreleased skin remains unreleased in Release");
        var sprite = new TestSprite();
        var deer = new RunnerInstance(new RunnerConfig { Id = "cpu", Metric = MetricKind.Cpu, Skin = "rudolph", Size = 28 }, sprite);
        var santa = new RunnerInstance(new RunnerConfig { Id = "memory", Metric = MetricKind.Memory, Skin = "santa", Size = 36 }, sprite);
        RouteSegment[] route = [new("4", -800, -400), new("3", -400, 0), new("1", 0, 400), new("2", 400, 800)];
        var sled = new SledTeam();
        string? key = null;
        var seen = new List<string>();
        double distance = 0;
        bool allPaired = true, allDistances = true, returned = false;
        for (int i = 0; i < 1000; i++)
        {
            var step = deer.UpdateAcross(0.05, 80, route, key, false);
            if (step.Position.Key != key) seen.Add(step.Position.Key);
            MultiMonitorOverlay.AdvanceSledPassenger(sled, deer, santa, step, 0.05, 40, key is null || step.Transferred);
            key = step.Position.Key;
            distance += step.Distance;
            allPaired &= sled.Active && sled.Rides(deer) && sled.Rides(santa) && santa.Christmas.Riding
                && Math.Abs(santa.State.X - deer.State.X) < 4 * deer.BodySize.Width;
            allDistances &= Math.Abs(deer.Odometer - distance) < 1e-6 && Math.Abs(santa.Odometer - distance) < 1e-6;
            if (seen.Count >= 7 && seen.Take(7).SequenceEqual(new[] { "4", "3", "1", "2", "1", "3", "4" })) returned = true;
        }
        Check(returned, "Rudolph route roundtrip");
        Check(allPaired, "Santa stays paired through every handoff");
        Check(allDistances, "passenger distance follows leader exactly once");
        Check(Math.Abs(deer.Usage - 80) < 1e-6 && Math.Abs(santa.Usage - 40) < 1e-6, "independent CPU and memory metrics");
        var frames = new List<RunnerFrame>();
        SkinPainter.AddSled(frames, sled, 0, 100, false);
        Check(frames.Count >= 8, "sled renderer emits combined frames");
        sled.Release();
        Check(!sled.Active && !santa.Christmas.Riding && deer.Christmas.Rise == 0, "unpair clears rider state");
        var independent = santa.UpdateAcross(0.05, 40, route, key, false);
        Check(independent.Distance > 0 && !santa.Christmas.Riding, "Santa resumes independent route");
        var settings = AppSettings.CreateDefault();
        Check(SettingsStore.Deserialize("{}").SledEnabled, "legacy settings keep automatic pairing enabled");
        Check(!settings.ToggleSled(false, null), "unowned skins cannot be equipped by toggle");
        Check(settings.ToggleSled(true, "#AABBCC") && settings.SledEnabled, "first click equips and enables sled");
        var (configuredDeer, configuredSanta) = settings.EquippedSledPair();
        Check(configuredDeer is not null && configuredSanta is not null && configuredDeer.Metric == MetricKind.Cpu,
            "first click assigns CPU Rudolph and memory Santa");
        string beforeEquipment = string.Join(";", settings.Runners.Select(r => $"{r.Id}:{r.Skin}:{r.Color}:{r.Enabled}:{r.Size}"));
        Check(settings.ToggleSled(true, "#FFFFFF") && !settings.SledEnabled, "Riding click disables pairing");
        Check(beforeEquipment == string.Join(";", settings.Runners.Select(r => $"{r.Id}:{r.Skin}:{r.Color}:{r.Enabled}:{r.Size}")),
            "dismount preserves equipment and visibility");
        Check(!settings.Clone().SledEnabled && !SettingsStore.Deserialize(SettingsStore.Serialize(settings)).SledEnabled,
            "dismounted preference survives clone and restart");
        var runtime = new[] { deer, santa };
        var disabledPair = SledPlayback.FindPair(runtime, false);
        Check(disabledPair.Deer is null && disabledPair.Santa is null, "all-monitor gate prevents automatic re-pairing");
        var enabledPair = SledPlayback.FindPair(runtime, true);
        Check(enabledPair.Deer == deer && enabledPair.Santa == santa, "all-monitor gate permits equipped pair");
        SledPlayback.StepSingle(sled, 0.05, runtime, true);
        Check(sled.Active && santa.Christmas.Riding, "single-monitor mount");
        for (int i = 0; i < 10; i++) SledPlayback.StepSingle(sled, 0.05, runtime, false);
        Check(!sled.Active && !santa.Christmas.Riding && deer.Christmas.Rise == 0 && sled.Snow.Count == 0,
            "single-monitor dismount remains released over successive frames");
        Check(settings.ToggleSled(true, "#FFFFFF") && settings.SledEnabled, "Ride the sled click remounts");
        Check(beforeEquipment == string.Join(";", settings.Runners.Select(r => $"{r.Id}:{r.Skin}:{r.Color}:{r.Enabled}:{r.Size}")),
            "remount does not overwrite color or equipment");
        SledPlayback.StepSingle(sled, 0.05, runtime, settings.SledEnabled);
        Check(sled.Active && santa.Christmas.Riding, "single-monitor re-mount after toggle");
        sled.Release();
        var angel = new RunnerInstance(new RunnerConfig { Id = "test", Metric = MetricKind.Cpu, Skin = "angeldevil" }, sprite);
        string? angelKey = null;
        for (int i = 0; i < 100; i++) angelKey = angel.UpdateAcross(0.05, 90, route, angelKey, false).Position.Key;
        Check(angel.AngelDevil.Worn && angel.AngelDevil.Devil, "angel-devil engine progresses in all-monitor mode (not unlocked)");
        Console.WriteLine($"INTEGRATION_TESTS=PASS ({checks} checks)");
    }
}
public sealed class TestApplication : Application { }
internal sealed class TestSprite : IRunnerSprite
{
    public string Id => "test";
    public string DisplayName => "test";
    public Size Measure(double height) => new(height * 1.5, height);
    public void Draw(DrawingContext ctx, Rect box, RunnerPose pose, Color color, double renderScaling) { }
}
