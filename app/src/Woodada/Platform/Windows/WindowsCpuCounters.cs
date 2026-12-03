using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Woodada.Platform.Windows;

internal enum CpuMode { Utility, Time }
internal readonly record struct CpuReading(double? Value, string Source);

/// <summary>System-wide, language-independent PDH sampling. UI calls on one thread.</summary>
internal sealed class WindowsCpuCounters : IDisposable
{
    private const uint DoubleFormat = 0x00000200;
    private const uint NoCap100 = 0x00008000;
    private IntPtr _query, _time, _utility;
    private long _lastPoll, _retryAt;
    private bool _primed, _disposed;
    public double? Time { get; private set; }
    public double? Utility { get; private set; }
    public uint LastStatus { get; private set; }

    public static CpuMode ParseMode(string? value) =>
        string.Equals(value?.Trim(), "time", StringComparison.OrdinalIgnoreCase) ? CpuMode.Time : CpuMode.Utility;

    public static CpuMode ReadMode(string path)
    {
        try { return ParseMode(File.ReadAllText(path)); }
        catch (IOException) { return CpuMode.Utility; }
        catch (UnauthorizedAccessException) { return CpuMode.Utility; }
    }

    private static bool Valid(double? v) => v is double n && double.IsFinite(n) && n >= 0;

    public static CpuReading Choose(CpuMode mode, double? time, double? utility, double? legacy)
    {
        if (mode == CpuMode.Utility && Valid(utility)) return new(Math.Clamp(utility!.Value, 0, 100), "PDH Utility");
        if (Valid(time)) return new(Math.Clamp(time!.Value, 0, 100), "PDH Time");
        if (Valid(utility)) return new(Math.Clamp(utility!.Value, 0, 100), "PDH Utility");
        if (Valid(legacy)) return new(Math.Clamp(legacy!.Value, 0, 100), "GetSystemTimes");
        return new(null, "Waiting");
    }

    public void Sample()
    {
        if (_disposed) return;
        long now = Stopwatch.GetTimestamp();
        // PDH counters should not be collected more than once a second.
        if (_lastPoll != 0 && Stopwatch.GetElapsedTime(_lastPoll, now).TotalSeconds < 1) return;
        _lastPoll = now;
        try
        {
            if (_query == IntPtr.Zero)
            {
                if (now < _retryAt) return;
                if (!Open()) { Reset(now); return; }
            }
            LastStatus = PdhCollectQueryData(_query);
            if (LastStatus != 0) { Reset(now); return; }
            // Rate counters need two samples; never interpret an unprimed value as zero.
            if (!_primed) { _primed = true; return; }
            Time = Read(_time);
            Utility = Read(_utility);
            if (Time is null && Utility is null) Reset(now);
        }
        catch (DllNotFoundException) { Reset(now); }
        catch (EntryPointNotFoundException) { Reset(now); }
    }

    private bool Open()
    {
        LastStatus = PdhOpenQueryW(null, UIntPtr.Zero, out _query);
        if (LastStatus != 0) { _query = IntPtr.Zero; return false; }
        _time = Add(@"\Processor Information(_Total)\% Processor Time");
        if (_time == IntPtr.Zero) _time = Add(@"\Processor(_Total)\% Processor Time");
        _utility = Add(@"\Processor Information(_Total)\% Processor Utility");
        return _time != IntPtr.Zero || _utility != IntPtr.Zero;
    }

    private IntPtr Add(string path)
    {
        LastStatus = PdhAddEnglishCounterW(_query, path, UIntPtr.Zero, out var counter);
        return LastStatus == 0 ? counter : IntPtr.Zero;
    }

    private double? Read(IntPtr counter)
    {
        if (counter == IntPtr.Zero) return null;
        uint result = PdhGetFormattedCounterValue(counter, DoubleFormat | NoCap100, IntPtr.Zero, out var value);
        if (result != 0) { LastStatus = result; return null; }
        if (value.Status > 1) { LastStatus = value.Status; return null; }
        return Valid(value.Value) ? value.Value : null;
    }

    private void Reset(long now)
    {
        Close();
        Time = Utility = null;
        _retryAt = now + 30 * Stopwatch.Frequency;
    }

    private void Close()
    {
        if (_query != IntPtr.Zero) PdhCloseQuery(_query);
        _query = _time = _utility = IntPtr.Zero;
        _primed = false;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Close();
    }

    // PDH_FMT_COUNTERVALUE: DWORD status, aligned union at byte offset 8.
    [StructLayout(LayoutKind.Explicit, Size = 16)]
    private struct CounterValue
    {
        [FieldOffset(0)] public uint Status;
        [FieldOffset(8)] public double Value;
    }
    [DllImport("pdh.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint PdhOpenQueryW(string? dataSource, UIntPtr userData, out IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint PdhAddEnglishCounterW(IntPtr query, string path, UIntPtr userData, out IntPtr counter);
    [DllImport("pdh.dll", ExactSpelling = true)]
    private static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll", ExactSpelling = true)]
    private static extern uint PdhGetFormattedCounterValue(IntPtr counter, uint format, IntPtr type, out CounterValue value);
    [DllImport("pdh.dll", ExactSpelling = true)]
    private static extern uint PdhCloseQuery(IntPtr query);
}
