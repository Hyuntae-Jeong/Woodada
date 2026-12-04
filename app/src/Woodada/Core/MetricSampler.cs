using Woodada.Platform;
using Woodada.Platform.Windows;

namespace Woodada.Core;

public enum MetricKind { Cpu, Memory }

/// <summary>CPU·메모리 사용률 수집. Windows는 PDH를 우선 사용하고 기존 CPU 시간은 대체 경로로 유지한다.</summary>
public sealed class MetricSampler : IDisposable
{
    private readonly IPlatform _platform = PlatformServices.Current;
    private readonly CpuTimeDelta _legacy = new();
    private readonly WindowsCpuCounters? _windowsCpu;
    private readonly CpuMode _mode;

    public double Cpu { get; private set; }
    public double Memory { get; private set; }
    public string CpuSource { get; private set; } = "Waiting";

    public MetricSampler()
    {
        if (OperatingSystem.IsWindows())
        {
            _mode = WindowsCpuCounters.ReadMode(Path.Combine(AppContext.BaseDirectory, "cpu_mode.txt"));
            _windowsCpu = new WindowsCpuCounters();
        }
        Sample();
    }

    public double Read(MetricKind kind) => kind switch
    {
        MetricKind.Cpu => Cpu,
        MetricKind.Memory => Memory,
        _ => 0,
    };

    /// <summary>기존 지수이동평균과 이동 속도 계산을 그대로 유지한다.</summary>
    public static double Smooth(double previous, double raw, double dt) =>
        double.IsNaN(previous) ? raw : previous + (raw - previous) * Math.Min(1, dt / 0.6);

    public void Sample()
    {
        double? legacy = null;
        if (_platform.TryReadCpuTimes(out ulong idle, out ulong total)) legacy = _legacy.Sample(idle, total);
        if (_windowsCpu is not null)
        {
            _windowsCpu.Sample();
            var reading = WindowsCpuCounters.Choose(_mode, _windowsCpu.Time, _windowsCpu.Utility, legacy);
            if (reading.Value is double cpu) Cpu = cpu;
            CpuSource = reading.Value is null ? "Waiting / last value" : reading.Source;
        }
        else if (legacy is double cpu)
        {
            Cpu = cpu;
            CpuSource = "CPU time";
        }
        if (_platform.ReadMemoryPercent() is { } memory) Memory = memory;
    }

    public void Dispose() => _windowsCpu?.Dispose();
}
