using Avalonia.Controls;
using Avalonia.Platform;

namespace Woodada.Platform;

/// <summary>화면 1단위(Windows 물리 픽셀, macOS 포인트)의 실제 길이. 고양이가 달린 거리를 cm·km로 바꾸는 데 쓴다.</summary>
/// <param name="MillimetersPerPixel">지금 해상도 기준 1단위의 가로 길이(mm).</param>
/// <param name="Measured">모니터가 알려준 실제 크기로 계산했으면 true, 화면 배율로 추정했으면 false.</param>
/// <param name="MonitorName">모니터 모델명. 없으면 null.</param>
/// <param name="WidthMm">패널 가로 길이(mm). 추정이면 0.</param>
/// <param name="HeightMm">패널 세로 길이(mm). 추정이면 0.</param>
public readonly record struct PixelPitch(double MillimetersPerPixel, bool Measured, string? MonitorName, int WidthMm, int HeightMm);

/// <summary>
/// 모니터가 알려주는 패널 실제 크기(mm)를 지금 해상도로 나눠 1단위 길이를 구한다.
/// TV·프로젝터·원격 데스크톱처럼 크기를 알 수 없으면 화면 배율(DPI)로 추정한다.
/// </summary>
public static class MonitorPitch
{
    private static readonly Dictionary<(string Key, int Width, int Height), PixelPitch> Cache = new();

    /// <summary>해상도·배치가 바뀌면 불러서 다시 읽게 한다.</summary>
    public static void Invalidate() => Cache.Clear();

    public static PixelPitch For(Screen screen)
    {
        var key = (PlatformServices.Current.ScreenKey(screen), screen.Bounds.Width, screen.Bounds.Height);
        if (!Cache.TryGetValue(key, out var pitch))
        {
            pitch = Measure(screen) ?? Estimate(screen);
            Cache[key] = pitch;
        }
        return pitch;
    }

    private static PixelPitch? Measure(Screen screen)
    {
        if (PlatformServices.Current.MeasureMonitor(screen) is not { } size) return null;
        int wMm = size.WidthMm, hMm = size.HeightMm;

        // 세로로 돌려 놓은 모니터는 패널 크기(가로 기준)와 화면의 가로·세로가 뒤바뀐다.
        var b = screen.Bounds;
        if ((b.Width > b.Height) != (wMm > hMm)) (wMm, hMm) = (hMm, wMm);

        // 고유 해상도보다 낮춰 쓰면 1단위가 커지므로, 패널 크기를 "지금" 해상도로 나눈다.
        return new PixelPitch((double)wMm / b.Width, true, size.Name, wMm, hMm);
    }

    /// <summary>OS는 화면 배율을 대략 실제 픽셀 밀도에 맞춰 고르므로, 배율 DPI를 실제 DPI로 본다.</summary>
    private static PixelPitch Estimate(Screen screen) =>
        new(25.4 / (96 * Math.Max(0.5, screen.Scaling)), false, null, 0, 0);

    /// <summary>10cm 미만이나 5m 넘는 화면은 잘못 적힌 값으로 본다.</summary>
    public static bool Plausible(int w, int h) => w is >= 100 and <= 5000 && h is >= 50 and <= 5000;
}

/// <summary>모니터 찾기와 설정 화면에 보여줄 모니터 목록.</summary>
public static class ScreenCatalog
{
    public sealed record MonitorItem(string Key, string Label);

    /// <summary>
    /// "모든 모니터"를 고르면 설정에 저장하는 값. 실제 모니터 키(Windows \\.\DISPLAY1, macOS display:ID)와 겹치지 않는다.
    /// 이 값을 모르는 예전 버전은 없는 모니터로 보고 주 모니터에서 달린다.
    /// </summary>
    public const string AllMonitorsKey = "all";

    public static bool IsAll(string? key) => key == AllMonitorsKey;

    /// <summary>화면 배치 순서(왼쪽→오른쪽, 같은 열이면 위→아래). 목록 번호와 모든 모니터 모드의 달리는 순서가 같다.</summary>
    public static IEnumerable<Screen> Ordered(Screens screens) =>
        screens.All.OrderBy(s => s.Bounds.X).ThenBy(s => s.Bounds.Y);

    /// <summary>저장된 모니터. 지금 연결돼 있지 않거나 모든 모니터 모드면 주 모니터로 대체한다.</summary>
    public static Screen? Resolve(Screens screens, string? key)
    {
        var p = PlatformServices.Current;
        return screens.All.FirstOrDefault(s => p.ScreenKey(s) == key) ?? screens.Primary ?? screens.All.FirstOrDefault();
    }

    /// <summary>러너가 달릴 모니터들(달리는 순서대로). 모든 모니터 모드가 아니면 <see cref="Resolve"/> 하나뿐이다.</summary>
    public static IReadOnlyList<Screen> ResolveAll(Screens screens, string? key)
    {
        if (IsAll(key)) return Ordered(screens).ToList();
        return Resolve(screens, key) is { } screen ? new[] { screen } : Array.Empty<Screen>();
    }

    public static IReadOnlyList<MonitorItem> List(Screens screens)
    {
        var p = PlatformServices.Current;
        // 화면 배치 순서(왼쪽→오른쪽)대로 번호를 붙여야 사용자가 보는 배치와 맞는다.
        var items = Ordered(screens)
            .Select((s, i) =>
            {
                var tags = new List<string>();
                if (s.IsPrimary) tags.Add(Loc.T("주 모니터", "main"));
                if (!p.FindBar(s).HasBar) tags.Add(Loc.T($"{p.BarName} 없음 → 화면 아래", $"no {p.BarName} → bottom of screen"));
                string suffix = tags.Count > 0 ? $" ({string.Join(", ", tags)})" : "";
                return new MonitorItem(p.ScreenKey(s), $"{Loc.T("모니터", "Monitor")} {i + 1} — {s.Bounds.Width}×{s.Bounds.Height}{suffix}");
            })
            .ToList();
        // 모니터가 하나뿐이면 고를 의미가 없어 넣지 않는다. 이미 저장돼 있어도 그 한 대에서 똑같이 달린다.
        if (items.Count > 1)
            items.Insert(0, new MonitorItem(AllMonitorsKey, Loc.T(
                $"모든 모니터 — 모니터 1부터 {items.Count}까지 이어 달리기",
                $"All monitors — run across monitors 1 to {items.Count}")));
        return items;
    }
}
