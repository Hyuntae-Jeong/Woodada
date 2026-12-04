namespace Woodada.Core;

internal sealed class CpuTimeDelta
{
    private ulong _idle, _total;
    private bool _primed;

    public double? Sample(ulong idle, ulong total)
    {
        double? result = null;
        if (_primed && total > _total && idle >= _idle)
        {
            ulong elapsed = total - _total, idleDelta = idle - _idle;
            if (idleDelta <= elapsed) result = 100.0 * (elapsed - idleDelta) / elapsed;
        }
        _idle = idle;
        _total = total;
        _primed = true;
        return result;
    }
}
