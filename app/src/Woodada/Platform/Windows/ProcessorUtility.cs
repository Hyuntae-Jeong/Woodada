using System.Runtime.Versioning;

namespace Woodada.Platform.Windows;

/// <summary>
/// 작업 관리자가 보여 주는 CPU 사용률(Processor Information\% Processor Utility).
/// Windows 10 후반부터 작업 관리자는 이 값을 쓰고, GetSystemTimes로 낸 값보다 꽤 높게 나온다.
/// 사용자는 작업 관리자와 비교하므로 숫자를 맞춘다.
/// 카운터를 열 수 없는 PC(성능 카운터가 꺼졌거나 깨진 경우)에서는 null을 돌려주고, 그때는 GetSystemTimes를 쓴다.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed class ProcessorUtility
{
    private const string CounterPath = @"\Processor Information(_Total)\% Processor Utility";

    private IntPtr _query, _counter;
    private bool _opening;
    private volatile bool _ready, _failed;

    /// <summary>마지막으로 읽은 값. 한 번 못 읽으면 이 값을 그대로 돌려준다(낮은 예비 값으로 잠깐 떨어지지 않게).</summary>
    private double? _last;

    /// <summary>
    /// 지난번 부른 뒤로의 평균 사용률 0~100. 처음 한 번은 비교할 앞 값이 없어 null이다.
    /// 터보로 기본 클럭보다 빨리 돌면 100을 넘을 수 있어 100에서 자른다(작업 관리자도 100에서 멈춘다).
    /// </summary>
    public double? Read()
    {
        if (_failed) return null;
        if (!_ready)
        {
            // 처음 열 때 성능 카운터 목록을 불러오느라 1~2초 걸린다. 화면이 멈추지 않게 뒤에서 열고,
            // 그동안은 null이라 GetSystemTimes 값을 쓴다.
            if (!_opening)
            {
                _opening = true;
                Task.Run(Open);
            }
            return null;
        }
        return Collect() ?? _last;
    }

    private double? Collect()
    {
        if (Win32.PdhCollectQueryData(_query) != 0) return null;
        if (Win32.PdhGetFormattedCounterValue(_counter, Win32.PDH_FMT_DOUBLE | Win32.PDH_FMT_NOCAP100, IntPtr.Zero, out var value) != 0)
            return null;
        if (value.CStatus is not (Win32.PDH_CSTATUS_VALID_DATA or Win32.PDH_CSTATUS_NEW_DATA)) return null;
        if (!double.IsFinite(value.doubleValue)) return null;
        return _last = Math.Clamp(value.doubleValue, 0, 100);
    }

    /// <summary>뒤 스레드에서 한 번만 돈다. 비율 카운터라 여는 김에 한 번 수집해 두고, 값은 다음 수집부터 나온다.</summary>
    private void Open()
    {
        try
        {
            if (Win32.PdhOpenQueryW(null, IntPtr.Zero, out _query) == 0
                && Win32.PdhAddEnglishCounterW(_query, CounterPath, IntPtr.Zero, out _counter) == 0
                && Win32.PdhCollectQueryData(_query) == 0)
            {
                _ready = true;
                return;
            }
            if (_query != IntPtr.Zero) Win32.PdhCloseQuery(_query);
            _query = IntPtr.Zero;
        }
        catch (Exception)
        {
            // pdh.dll을 못 불러오는 환경 등. 예비 값으로 계속 달린다.
        }
        _failed = true;
    }
}
