using Woodada.Core;

// Deliberately synthetic geometry: left-to-right 4, 3, 1, 2, negative X,
// different widths, plus a 100px gap. Display identifiers are not sort keys.
RouteSegment[] route = [new("4", -2200, -1200), new("3", -1200, 0),
    new("1", 0, 1920), new("2", 2020, 3940)];
const double body = 40;
int checks = 0;
void Check(bool condition, string description)
{
    if (!condition) throw new Exception("FAIL: " + description);
    checks++;
    Console.WriteLine("PASS: " + description);
}
bool Near(double a, double b) => Math.Abs(a - b) < 1e-7;
void At(RouteStep step, string key, double x, int dir, string description)
{
    Check(step.Position.Key == key && Near(step.Position.X, x) && step.Position.Direction == dir, description);
}
var s = MonitorRoute.Advance(route, body, null, 0);
At(s, "4", -2200, 1, "initial leftmost, negative coordinates");
s = MonitorRoute.Advance(route, body, s.Position, 960);
At(s, "3", -1200, 1, "4 -> 3 exactly on boundary");
Check(s.Transferred && s.Legs.Count == 1 && s.Legs[0].Key == "4" && Near(s.Distance, 960), "first monitor distance only");
s = MonitorRoute.Advance(route, body, s.Position, 1170);
At(s, "1", 10, 1, "3 -> 1 with remaining distance");
Check(s.Legs.Count == 2 && Near(s.Legs[0].Distance, 1160) && Near(s.Legs[1].Distance, 10), "distance split between monitors");
s = MonitorRoute.Advance(route, body, s.Position, 1875);
At(s, "2", 2025, 1, "1 -> 2 across desktop gap");
Check(Near(s.Distance, 1875), "gap and body handoff not counted");
s = MonitorRoute.Advance(route, body, s.Position, 1875);
At(s, "2", 3900, -1, "reflect at rightmost only");
s = MonitorRoute.Advance(route, body, s.Position, 1880);
At(s, "1", 1880, -1, "2 -> 1 heading left");
s = MonitorRoute.Advance(route, body, s.Position, 1880);
At(s, "3", -40, -1, "1 -> 3 heading left");
s = MonitorRoute.Advance(route, body, s.Position, 1160);
At(s, "4", -1240, -1, "3 -> 4 heading left");
s = MonitorRoute.Advance(route, body, s.Position, 960);
At(s, "4", -2200, 1, "reflect at leftmost only");
var roundtrip = MonitorRoute.Advance(route, body, null, 2 * (960 + 1160 + 1880 + 1880));
At(roundtrip, "4", -2200, 1, "multi-monitor overshoot / full roundtrip");
Check(Near(roundtrip.Distance, 11760), "full roundtrip distance conserved");
var a = MonitorRoute.Advance(route, body, new RoutePosition("3", -41, 1), 3);
var b = MonitorRoute.Advance(route, body, new RoutePosition("2", 2050, -1), 3);
At(a, "1", 2, 1, "runner A independent handoff");
At(b, "2", 2047, -1, "runner B independent position");
var reduced = route.Where(r => r.Key != "3").ToArray();
At(MonitorRoute.Advance(reduced, body, new RoutePosition("3", -600, 1), 12), "4", -2188, 1, "unplug current display -> safe leftmost restart");
At(MonitorRoute.Advance(reduced, body, new RoutePosition("2", 2500, -1), 12), "2", 2488, -1, "unplug another display -> preserve current runner");
At(MonitorRoute.Advance([new("1", 0, 100)], body, new RoutePosition("1", 55, 1), 10), "1", 55, -1, "single remaining monitor reflection");
At(MonitorRoute.Advance([new("narrow", 0, 39), new("1", 100, 300)], body, null, 10), "1", 110, 1, "skip unusably narrow display");
var tiny = MonitorRoute.Advance([new("narrow", 0, 39)], body, null, 100);
At(tiny, "narrow", 0, 1, "all displays too narrow -> stationary");
Check(tiny.Distance == 0, "stationary distance is zero");
At(MonitorRoute.Advance([new("1", 10, 110)], body, new RoutePosition("1", -500, 1), 8), "1", 18, 1, "clamp position after geometry change");
var random = new Random(20261203);
RoutePosition? position = null;
bool allValid = true;
for (int i = 0; i < 10000; i++)
{
    double d = random.NextDouble() * 600;
    var t = MonitorRoute.Advance(route, body, position, d);
    var segment = route.Single(r => r.Key == t.Position.Key);
    allValid &= Near(t.Distance, d) && t.Position.X >= segment.Left - 1e-7 && t.Position.X <= segment.Right - body + 1e-7;
    position = t.Position;
}
Check(allValid, "10000 deterministic steps: in bounds and distance conserved");
Console.WriteLine($"ROUTE_TESTS=PASS ({checks} checks)");
