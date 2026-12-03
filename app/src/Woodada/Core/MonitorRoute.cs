namespace Woodada.Core;

/// <summary>One horizontal runway in left-to-right desktop order (physical pixels on Windows).</summary>
internal readonly record struct RouteSegment(string Key, double Left, double Right);
internal readonly record struct RoutePosition(string Key, double X, int Direction);
internal readonly record struct RouteLeg(string Key, double Distance);
internal sealed record RouteStep(RoutePosition Position, IReadOnlyList<RouteLeg> Legs, bool Transferred)
{
    public double Distance => Legs.Sum(leg => leg.Distance);
}

/// <summary>
/// Move a complete body along each local runway, then hand it to the next runway.
/// Only the first and last usable runways reflect direction. No off-screen gap, vertical
/// step, or body-width handoff is added to the recorded running distance.
/// </summary>
internal static class MonitorRoute
{
    public static RouteStep Advance(IReadOnlyList<RouteSegment> route, double bodyWidth,
        RoutePosition? current, double distance)
    {
        if (route.Count == 0) throw new ArgumentException("Route is empty.", nameof(route));
        if (!double.IsFinite(bodyWidth) || bodyWidth <= 0) throw new ArgumentOutOfRangeException(nameof(bodyWidth));
        if (!double.IsFinite(distance) || distance < 0) throw new ArgumentOutOfRangeException(nameof(distance));
        // A screen with no room to run must not trap the runner in a zero-length segment.
        var usable = route.Where(s => s.Right - s.Left >= bodyWidth + 1).ToArray();
        if (usable.Length == 0)
        {
            var first = route[0];
            return new(new(first.Key, first.Left, 1), Array.Empty<RouteLeg>(), current?.Key != first.Key);
        }

        int index = current is { } pos ? Array.FindIndex(usable, s => s.Key == pos.Key) : -1;
        bool transferred = index < 0;
        if (index < 0) index = 0;
        int direction = transferred || current!.Value.Direction >= 0 ? 1 : -1;
        double x = transferred ? usable[index].Left
            : Math.Clamp(current!.Value.X, usable[index].Left, usable[index].Right - bodyWidth);
        var legs = new List<RouteLeg>();
        while (distance > 0)
        {
            var segment = usable[index];
            double edge = direction > 0 ? segment.Right - bodyWidth : segment.Left;
            double room = Math.Abs(edge - x);
            // If the distance lands exactly on the edge, complete the handoff/reflection now.
            if (distance < room)
            {
                x += direction * distance;
                legs.Add(new(segment.Key, distance));
                break;
            }
            if (room > 0) legs.Add(new(segment.Key, room));
            distance -= room;
            x = edge;
            int next = index + direction;
            if (next < 0 || next >= usable.Length)
            {
                direction = -direction;
            }
            else
            {
                index = next;
                transferred = true;
                x = direction > 0 ? usable[index].Left : usable[index].Right - bodyWidth;
            }
        }
        return new(new(usable[index].Key, x, direction), legs, transferred);
    }
}
