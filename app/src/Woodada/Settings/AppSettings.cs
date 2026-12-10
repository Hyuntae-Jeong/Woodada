using Avalonia.Media;
using Woodada.Core;

namespace Woodada.Settings;

/// <summary>settings.json 루트.</summary>
public sealed class AppSettings
{
    public const int MinSize = 16;
    public const int MaxSize = 72;

    /// <summary>까망. 색이 깨졌을 때도 이 색으로 돌린다. 무료 색이라 잠금에 걸리지 않는다.</summary>
    public const string DefaultColor = "#1E1E22";

    /// <summary>오버레이 갱신 주기. 상주 앱이라 60보다 30이 CPU에 덜 부담된다.</summary>
    public int FramesPerSecond { get; set; } = 30;

    /// <summary>전체 화면 앱(게임·발표)이 떠 있으면 숨김.</summary>
    public bool HideInFullScreen { get; set; } = true;

    /// <summary>
    /// 스크린샷·화면 녹화·화면 공유에서 러너를 뺄지. 켜면 내 화면에서는 그대로 달리지만 캡처에서는 빠진다.
    /// 기본은 끔(지금처럼 찍힘). OS가 지원하지 않으면(IPlatform.CanHideFromCapture) 이 값과 상관없이 찍힌다.
    /// </summary>
    public bool HideFromCapture { get; set; }

    /// <summary>macOS 메뉴 막대 아이콘 옆에 지금 가진 생선 수를 보여 준다. 메뉴 막대 자리를 차지하니 기본은 끔.</summary>
    public bool ShowFishInMenuBar { get; set; }

    /// <summary>
    /// 러너가 달릴 모니터(IPlatform.ScreenKey: Windows는 \.\DISPLAY2 같은 장치 이름, macOS는 display:ID).
    /// null이거나 지금 없는 모니터면 주 모니터. 이름은 예전 설정 파일과 맞추려고 그대로 둔다.
    /// Windows multi-monitor mode uses ScreenCatalog.AllMonitorsKey.
    /// </summary>
    public string? MonitorDeviceName { get; set; }

    public List<RunnerConfig> Runners { get; set; } = new();

    /// <summary>Allow the equipped Santa and Rudolph to form a sled team. Old settings default to true.</summary>
    public bool SledEnabled { get; set; } = true;

    internal (RunnerConfig? Deer, RunnerConfig? Santa) EquippedSledPair() => (
        Runners.FirstOrDefault(r => r.Enabled && Sprites.RunnerSkins.Parse(r.Skin) == Sprites.RunnerSkin.Rudolph),
        Runners.FirstOrDefault(r => r.Enabled && Sprites.RunnerSkins.Parse(r.Skin) == Sprites.RunnerSkin.Santa));

    internal (RunnerConfig? Deer, RunnerConfig? Santa) SuggestedSledPair()
    {
        var deer = Runners.FirstOrDefault(r => r.Metric == MetricKind.Cpu) ?? Runners.FirstOrDefault();
        return (deer, Runners.FirstOrDefault(r => r != deer));
    }

    // Ownership is checked by the caller; turning the sled off never changes equipment or rewards.
    internal bool ToggleSled(bool ownsBoth, string? preferredDeerColor)
    {
        if (!ownsBoth) return false;
        var (equippedDeer, equippedSanta) = EquippedSledPair();
        if (equippedDeer is not null && equippedSanta is not null)
        {
            SledEnabled = !SledEnabled;
            return true;
        }
        var (deer, santa) = SuggestedSledPair();
        if (deer is null || santa is null) return false;
        deer.Skin = Sprites.RunnerSkins.ToId(Sprites.RunnerSkin.Rudolph);
        if (preferredDeerColor is not null) deer.Color = preferredDeerColor;
        deer.Enabled = true;
        santa.Skin = Sprites.RunnerSkins.ToId(Sprites.RunnerSkin.Santa);
        santa.Enabled = true;
        SledEnabled = true;
        return true;
    }

    /// <summary>
    /// 처음 설치했을 때 "시작 시 실행"을 기본으로 켜 주는 일을 이미 했는지. 한 번 하고 나면 사용자가 끈 걸 다시 켜지 않는다.
    /// 이 값이 없는 예전 설정 파일은 이미 쓰던 사용자라 true로 읽혀, 지금 고른 대로 둔다. 새 설치만 CreateDefault의 false로 시작한다.
    /// </summary>
    public bool StartupDefaultApplied { get; set; } = true;

    /// <summary>
    /// 화면 언어("en"·"ko"). 이 값이 없는 예전 설정 파일은 한국어만 있던 시절부터 쓰던 사용자라 "ko"로 읽힌다.
    /// 새 설치는 SettingsStore.Load가 컴퓨터 화면 언어로 정한다(한국어면 "ko", 그 밖엔 "en"). CreateDefault의 "en"은 그 전 자리값이다.
    /// 자동 업데이트는 설정 파일을 건드리지 않으니 쓰던 언어가 그대로 남는다.
    /// </summary>
    public string Language { get; set; } = Loc.KoreanId;

    /// <summary>
    /// 공지 탭에서 이미 본 공지 id(docs/notices.json). 여기 없는 공지가 있으면 공지 탭에 빨간 점과 NEW를 띄운다.
    /// 새 설치는 비어 있어 지금 올라와 있는 공지가 모두 새 공지로 보인다.
    /// </summary>
    public List<string> ReadNotices { get; set; } = new();

    public static AppSettings CreateDefault() => new()
    {
        StartupDefaultApplied = false,
        Language = Loc.EnglishId,
        Runners =
        {
            // 처음부터 갖고 있는 색은 까망·하양뿐이다. 나머지는 생선으로 잠금 해제한다(RewardCatalog).
            new RunnerConfig { Id = "cpu",    Metric = MetricKind.Cpu,    SpriteId = "cat", Color = DefaultColor, Size = 28, Enabled = true },
            new RunnerConfig { Id = "memory", Metric = MetricKind.Memory, SpriteId = "cat", Color = "#ECE7DF", Size = 28, Enabled = true },
        },
    };

    /// <summary>
    /// 예전 버전 파일이거나 손으로 고친 파일이어도 CPU·메모리 러너가 반드시 하나씩 있도록 보정한다.
    /// </summary>
    public void Normalize()
    {
        Runners ??= new();
        ReadNotices ??= new();
        var defaults = CreateDefault();
        foreach (var d in defaults.Runners)
        {
            if (!Runners.Any(r => r.Id == d.Id)) Runners.Add(d);
        }
        foreach (var r in Runners)
        {
            r.Size = Math.Clamp(r.Size, MinSize, MaxSize);
            // 출시 전 러너는 입을 수 없다. 개발용으로 써 본 설정 파일에 남아 있어도 고양이로 돌린다.
            if (string.IsNullOrWhiteSpace(r.SpriteId) || Sprites.SpriteRegistry.IsUpcoming(r.SpriteId)) r.SpriteId = "cat";
            if (!ColorUtil.TryParse(r.Color, out _)) r.Color = DefaultColor;
            // 이 빌드에 없는 스킨(일반 버전의 미공개 스킨)과 모르는 Id는 지운다.
            if (!Rewards.RewardCatalog.IsAvailable(Sprites.RunnerSkins.Parse(r.Skin))) r.Skin = null;
        }
        FramesPerSecond = Math.Clamp(FramesPerSecond, 10, 60);
        Language = Loc.ToId(Loc.Parse(Language));
    }

    public AppSettings Clone() => SettingsStore.Deserialize(SettingsStore.Serialize(this));
}

/// <summary>러너 한 마리 설정.</summary>
public sealed class RunnerConfig
{
    /// <summary>고정 식별자. 같은 지표에 러너를 여러 마리 둘 수 있게 Metric과 분리했다.</summary>
    public string Id { get; set; } = "";
    public MetricKind Metric { get; set; }
    /// <summary>스프라이트 종류("cat", "dachshund", "rabbit" …). 목록은 SpriteRegistry에 있다.</summary>
    public string SpriteId { get; set; } = "cat";
    public bool Enabled { get; set; } = true;
    public string Color { get; set; } = AppSettings.DefaultColor;
    /// <summary>스페셜 스킨 Id("ghost" …). null이면 색만 칠한다. 없을 때는 파일에 쓰지 않는다.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? Skin { get; set; }
    /// <summary>러너 높이. 화면 단위라 Windows는 물리 픽셀, macOS는 포인트(레티나에서도 같은 크기로 보인다).</summary>
    public int Size { get; set; } = 28;
}

public static class ColorUtil
{
    /// <summary>"#RRGGBB" 같은 색 문자열. 설정 파일에는 늘 이 형식으로 저장한다.</summary>
    public static bool TryParse(string? hex, out Color color)
    {
        color = default;
        return !string.IsNullOrWhiteSpace(hex) && Color.TryParse(hex.Trim(), out color);
    }

    public static Color Parse(string? hex, Color fallback) => TryParse(hex, out var c) ? c : fallback;

    public static string ToHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    public static Color WithAlpha(Color c, byte alpha) => Color.FromArgb(alpha, c.R, c.G, c.B);

    /// <summary>a에서 b 쪽으로 t(0~1)만큼 섞은 색. 알파는 a를 따른다.</summary>
    public static Color Mix(Color a, Color b, double t) => Color.FromArgb(a.A,
        (byte)Math.Round(a.R + (b.R - a.R) * t), (byte)Math.Round(a.G + (b.G - a.G) * t), (byte)Math.Round(a.B + (b.B - a.B) * t));

    /// <summary>검정 고양이 눈이 안 보이는 걸 막으려고 밝기를 본다.</summary>
    public static double Luminance(Color c) => (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255.0;

    /// <summary>색상환에서 두 색상(0~360°) 사이 거리(0~180°).</summary>
    public static double HueDistance(double a, double b)
    {
        double d = Math.Abs(a - b) % 360;
        return d > 180 ? 360 - d : d;
    }

    /// <summary>
    /// 스킨 효과 색과 겹칠 만큼 색이 뚜렷한지. 까망·하양·회색처럼 무채색이거나 아주 밝거나 어두우면 아니다.
    /// 다만 아주 밝거나 어두워도 색감이 눈에 띄면(파스텔 분홍 #FFDDF8 같은 나만의 색) 색이 있는 걸로 본다.
    /// 하양(#ECE7DF)은 채도는 높게 나와도 색 진하기(최대−최소 채널)가 0.05라서 그대로 무채색이다.
    /// </summary>
    public static bool IsChromatic(Color c, double minSaturation)
    {
        var hsl = c.ToHsl();
        if (hsl.S < minSaturation) return false;
        if (hsl.L is >= 0.15 and <= 0.85) return true;
        double chroma = (Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B))) / 255.0;
        return chroma >= MinEdgeChroma;
    }

    /// <summary>아주 밝거나 어두운 색을 색 있는 걸로 볼 최소 색 진하기(0~1).</summary>
    private const double MinEdgeChroma = 0.10;
}
