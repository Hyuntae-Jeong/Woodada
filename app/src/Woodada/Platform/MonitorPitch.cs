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
        var ordered = Ordered(screens).ToList();
        var names = ordered.Select(ModelName).ToList();
        var items = ordered
            .Select((s, i) =>
            {
                var tags = new List<string>();
                if (s.IsPrimary) tags.Add(Loc.T("주 모니터", "main"));
                if (!p.FindBar(s).HasBar) tags.Add(Loc.T($"{p.BarName} 없음 → 화면 아래", $"no {p.BarName} → bottom of screen"));
                string suffix = tags.Count > 0 ? $" ({string.Join(", ", tags)})" : "";
                return new MonitorItem(p.ScreenKey(s), $"{Title(names, i)} — {s.Bounds.Width}×{s.Bounds.Height}{suffix}");
            })
            .ToList();
        // 모니터가 하나뿐이면 고를 의미가 없어 넣지 않는다. 이미 저장돼 있어도 그 한 대에서 똑같이 달린다.
        if (items.Count > 1)
            items.Insert(0, new MonitorItem(AllMonitorsKey, Loc.T("모든 모니터", "All monitors")));
        return items;
    }

    /// <summary>
    /// 목록에 보일 이름. 모델명이 있으면 모델명, 같은 모델이 여러 대면 왼쪽부터 #1, #2를 붙인다.
    /// 모델명을 모르면(TV·프로젝터·원격 데스크톱, 이름을 안 알려 주는 노트북 화면 등) 배치 순서대로 "모니터 N"이다.
    /// </summary>
    private static string Title(IReadOnlyList<string?> names, int index)
    {
        if (names[index] is not { } name) return $"{Loc.T("모니터", "Monitor")} {index + 1}";
        int same = names.Count(n => n == name);
        if (same == 1) return name;
        int nth = names.Take(index).Count(n => n == name) + 1;
        return $"{name} #{nth}";
    }

    /// <summary>
    /// 모니터 모델명. OS가 알려 주는 이름(Windows 디스플레이 설정·macOS 디스플레이 설정과 같은 이름)을 먼저 쓰고,
    /// 없으면 EDID에서 읽은 이름. 둘 다 없으면 null.
    /// 모델명에는 제조사가 빠진 경우가 많아(VX3276-QHD) 아는 제조사면 앞에 붙인다(ViewSonic VX3276-QHD).
    /// </summary>
    private static string? ModelName(Screen screen)
    {
        string? name = screen.DisplayName?.Trim();
        // 이름 대신 \\.\DISPLAY1 같은 장치 경로가 오는 경우도 이름이 없는 것으로 본다.
        if (string.IsNullOrEmpty(name) || name.StartsWith(@"\\", StringComparison.Ordinal)) name = null;
        name ??= MonitorPitch.For(screen).MonitorName;
        if (name is null) return null;
        return MonitorBrands.Find(PlatformServices.Current.MonitorVendorId(screen)) is { } brand
               && !name.StartsWith(brand, StringComparison.OrdinalIgnoreCase)
            ? $"{brand} {name}"
            : name;
    }
}

/// <summary>
/// EDID 제조사 코드(PNP ID) → 사람들이 아는 브랜드 이름. 모니터 브랜드만 넣는다.
/// 노트북 패널 회사(LGD, AUO, BOE…)나 모르는 코드는 붙이지 않는다. "VSC"처럼 세 글자만 보이면 오히려 알아보기 어렵다.
/// </summary>
public static class MonitorBrands
{
    private static readonly Dictionary<string, string> Names = new()
    {
        ["ACI"] = "ASUS", ["AUS"] = "ASUS",
        ["ACR"] = "Acer",
        ["AOC"] = "AOC",
        ["APP"] = "Apple",
        ["BNQ"] = "BenQ",
        ["DEL"] = "Dell",
        ["ENC"] = "EIZO",
        ["GBT"] = "GIGABYTE",
        ["GSM"] = "LG",
        ["HPN"] = "HP", ["HWP"] = "HP",
        ["IVM"] = "iiyama",
        ["LEN"] = "Lenovo",
        ["MSI"] = "MSI",
        ["NEC"] = "NEC",
        ["PHL"] = "Philips",
        ["SAM"] = "Samsung",
        ["SNY"] = "Sony",
        ["VSC"] = "ViewSonic",
        ["XMI"] = "Xiaomi",
    };

    public static string? Find(ushort? vendorId) =>
        vendorId is { } id && Names.TryGetValue(Code(id), out var name) ? name : null;

    /// <summary>16비트 값에 5비트씩 세 글자가 들어 있다(1 = A … 26 = Z).</summary>
    public static string Code(ushort id) => new(new[]
    {
        (char)('A' - 1 + (id >> 10 & 0x1F)),
        (char)('A' - 1 + (id >> 5 & 0x1F)),
        (char)('A' - 1 + (id & 0x1F)),
    });
}
