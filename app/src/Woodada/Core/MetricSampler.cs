using Woodada.Platform;

namespace Woodada.Core;

public enum MetricKind { Cpu, Memory }

/// <summary>CPU·메모리 사용률 수집. 값을 읽는 방법만 OS마다 다르고(IPlatform), 계산은 여기서 한다.</summary>
public sealed class MetricSampler
{
    private readonly IPlatform _platform = PlatformServices.Current;
    private ulong _prevIdle, _prevTotal;
    private bool _primed;

    public double Cpu { get; private set; }
    public double Memory { get; private set; }

    public MetricSampler() => Sample();

    public double Read(MetricKind kind) => kind switch
    {
        MetricKind.Cpu => Cpu,
        MetricKind.Memory => Memory,
        _ => 0,
    };

    /// <summary>
    /// 샘플이 0.5초마다 계단식으로 바뀌므로 지수이동평균으로 부드럽게 따라가게 한다(시정수 ≈ 0.6초).
    /// 처음(NaN)에는 바로 그 값에서 시작한다.
    /// </summary>
    public static double Smooth(double previous, double raw, double dt) =>
        double.IsNaN(previous) ? raw : previous + (raw - previous) * Math.Min(1, dt / 0.6);

    public void Sample()
    {
        // 누적 시간은 늘 따라 읽어 둔다. 작업 관리자 값을 한 번 못 읽었을 때 바로 이 값으로 메운다.
        double? fromTimes = null;
        if (_platform.TryReadCpuTimes(out ulong idle, out ulong total))
        {
            // 누적 카운터가 한 바퀴 돌아 줄어들었으면(macOS는 32비트 틱) 이번 값은 버리고 다시 잰다.
            if (_primed && total > _prevTotal && idle >= _prevIdle)
            {
                double busy = (total - _prevTotal) - (double)(idle - _prevIdle);
                fromTimes = Math.Clamp(100.0 * busy / (total - _prevTotal), 0, 100);
            }
            _prevIdle = idle;
            _prevTotal = total;
            _primed = true;
        }
        // 작업 관리자와 숫자를 맞추려고, OS가 보여 주는 값을 읽을 수 있으면 그것을 쓴다.
        if ((_platform.ReadCpuPercent() ?? fromTimes) is { } cpu) Cpu = cpu;

        if (_platform.ReadMemoryPercent() is { } memory) Memory = memory;
    }
}
