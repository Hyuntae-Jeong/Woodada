using Woodada.Core;
using Woodada.Sprites;

namespace Woodada.Rendering;

/// <summary>Applies the user sled preference to the desktop only, not to shop previews.</summary>
internal static class SledPlayback
{
    internal static (RunnerInstance? Deer, RunnerInstance? Santa) FindPair(
        IReadOnlyList<RunnerInstance> runners, bool enabled)
    {
        if (!enabled) return (null, null);
        return (runners.FirstOrDefault(r => r.Skin == RunnerSkin.Rudolph),
                runners.FirstOrDefault(r => r.Skin == RunnerSkin.Santa));
    }

    internal static void StepSingle(SledTeam team, double dt,
        IReadOnlyList<RunnerInstance> runners, bool enabled)
    {
        if (enabled) team.Step(dt, runners);
        else team.Release();
    }
}
