using System.Globalization;
using System.Runtime.InteropServices;
using Woodada.Core;
using Woodada.Platform.Windows;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
int checks = 0;
void Check(bool ok, string name)
{
    if (!ok) throw new Exception("FAIL: " + name);
    checks++;
    Console.WriteLine("PASS: " + name);
}
var delta = new CpuTimeDelta();
Check(delta.Sample(100, 200) is null, "first sample primes");
Check(delta.Sample(140, 300) == 60, "60 percent busy");
Check(delta.Sample(235, 400) == 5, "5 percent busy");
Check(delta.Sample(335, 500) == 0, "valid zero usage");
Check(delta.Sample(335, 600) == 100, "100 percent busy");
Check(delta.Sample(10, 20) is null, "counter reset");
Check(delta.Sample(50, 120) == 60, "recover after reset");
Check(delta.Sample(200, 220) is null, "invalid idle delta");
Check(delta.Sample(200, 220) is null, "zero elapsed");
Check(WindowsCpuCounters.ParseMode("UTILITY\r\n") == CpuMode.Utility, "utility override");
Check(WindowsCpuCounters.ParseMode("bad") == CpuMode.Utility, "unknown mode defaults to utility");
Check(WindowsCpuCounters.ParseMode(null) == CpuMode.Utility, "null mode defaults to utility");
Check(WindowsCpuCounters.ParseMode("  ") == CpuMode.Utility, "empty mode defaults to utility");
Check(WindowsCpuCounters.ParseMode("TIME\r\n") == CpuMode.Time, "explicit time override");
Check(default(CpuMode) == CpuMode.Utility, "enum default is utility");
var modePath = Path.Combine(Path.GetTempPath(), "woodada-cpu-test-" + Guid.NewGuid().ToString("N") + ".txt");
try
{
    Check(WindowsCpuCounters.ReadMode(modePath) == CpuMode.Utility, "missing mode file defaults to utility");
    File.WriteAllText(modePath, "time");
    Check(WindowsCpuCounters.ReadMode(modePath) == CpuMode.Time, "saved time override preserved");
    File.WriteAllText(modePath, "utility");
    Check(WindowsCpuCounters.ReadMode(modePath) == CpuMode.Utility, "saved utility override preserved");
}
finally { if (File.Exists(modePath)) File.Delete(modePath); }
Check(WindowsCpuCounters.Choose(CpuMode.Utility, 90, 0, 5).Value == 0, "valid utility zero is not replaced");
Check(WindowsCpuCounters.Choose(CpuMode.Time, 60, 5, 4) == new CpuReading(60, "PDH Time"), "standard time primary");
Check(WindowsCpuCounters.Choose(CpuMode.Utility, 5, 60, 4) == new CpuReading(60, "PDH Utility"), "utility primary");
Check(WindowsCpuCounters.Choose(CpuMode.Time, 0, 90, 4).Value == 0, "do not mistake zero for missing");
Check(WindowsCpuCounters.Choose(CpuMode.Utility, 10, 140, 4).Value == 100, "turbo above 100 clamped for runner");
Check(WindowsCpuCounters.Choose(CpuMode.Utility, 25, double.NaN, 4).Value == 25, "utility invalid -> time");
Check(WindowsCpuCounters.Choose(CpuMode.Time, null, 60, 4).Value == 60, "time unavailable -> utility");
Check(WindowsCpuCounters.Choose(CpuMode.Time, -1, double.PositiveInfinity, 4).Value == 4, "both invalid -> legacy");
Check(WindowsCpuCounters.Choose(CpuMode.Time, null, null, null).Value is null, "no false zero");
// Replay all 30 successful samples from the user's 2026-12-03 Windows diagnostic.
// This checks the selection policy, not Task Manager equivalence.
(double Time, double Utility, double Legacy)[] observed =
{
    (2.86, 44.42, 2.57),
    (8.56, 52.20, 8.12),
    (1.03, 37.29, 1.65),
    (1.61, 46.38, 1.56),
    (2.08, 46.91, 2.30),
    (0.71, 31.48, 1.10),
    (1.57, 26.97, 0.84),
    (0.57, 25.26, 0.83),
    (0.09, 12.82, 0.64),
    (1.99, 14.61, 0.75),
    (0.09, 20.02, 0.92),
    (1.45, 28.40, 0.84),
    (1.17, 28.74, 0.92),
    (0.39, 29.68, 1.36),
    (2.44, 29.36, 1.77),
    (0.00, 14.41, 0.55),
    (2.12, 11.59, 0.75),
    (0.50, 13.91, 0.83),
    (0.55, 31.87, 1.10),
    (0.94, 28.35, 1.38),
    (2.37, 30.04, 1.59),
    (1.75, 32.19, 2.57),
    (2.31, 22.32, 1.49),
    (1.71, 37.81, 1.38),
    (0.00, 16.85, 1.01),
    (0.48, 24.44, 0.64),
    (2.57, 29.15, 1.87),
    (0.49, 29.45, 0.92),
    (1.22, 30.56, 1.47),
    (1.50, 25.54, 0.93),
};
int sampleIndex = 0;
foreach (var sample in observed)
{
    sampleIndex++;
    Check(WindowsCpuCounters.Choose(WindowsCpuCounters.ParseMode(null), sample.Time, sample.Utility, sample.Legacy)
          == new CpuReading(sample.Utility, "PDH Utility"), $"diagnostic replay {sampleIndex}: utility selected by default");
}
Console.WriteLine($"CPU_TESTS=PASS ({checks} checks)");
if (!OperatingSystem.IsWindows() || args.Contains("--tests-only")) return;
int seconds = args.Contains("--long") ? 30 : 6;
Console.WriteLine($"CPU_LIVE_PROBE: {seconds} samples, no generated CPU load. OS={Environment.OSVersion.Version}; LogicalProcessors={Environment.ProcessorCount}");
Console.WriteLine("timestamp,pdh_time,pdh_utility,legacy_getsystemtimes,time_mode,utility_mode,pdh_status");
using var pdh = new WindowsCpuCounters();
var legacy = new CpuTimeDelta();
double? ReadLegacy() => GetSystemTimes(out ulong idle, out ulong kernel, out ulong user) ? legacy.Sample(idle, kernel + user) : null;
string F(double? n) => n?.ToString("F2", CultureInfo.InvariantCulture) ?? "NA";
pdh.Sample(); ReadLegacy();
int timeValid = 0, utilityValid = 0, legacyValid = 0;
for (int i = 0; i < seconds; i++)
{
    Thread.Sleep(1050);
    pdh.Sample();
    var old = ReadLegacy();
    if (pdh.Time.HasValue) timeValid++;
    if (pdh.Utility.HasValue) utilityValid++;
    if (old.HasValue) legacyValid++;
    Console.WriteLine($"{DateTimeOffset.Now:O},{F(pdh.Time)},{F(pdh.Utility)},{F(old)},{F(WindowsCpuCounters.Choose(CpuMode.Time, pdh.Time, pdh.Utility, old).Value)},{F(WindowsCpuCounters.Choose(CpuMode.Utility, pdh.Time, pdh.Utility, old).Value)},0x{pdh.LastStatus:X8}");
}
Console.WriteLine($"CPU_LIVE_PROBE={(timeValid == 0 && utilityValid == 0 ? "PDH_UNAVAILABLE" : "PDH_AVAILABLE")} time={timeValid}/{seconds} utility={utilityValid}/{seconds} legacy={legacyValid}/{seconds}");
if (timeValid == 0 && utilityValid == 0 && legacyValid == 0) throw new Exception("No CPU data source available.");

[DllImport("kernel32.dll", SetLastError = true)]
[return: MarshalAs(UnmanagedType.Bool)]
static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);
