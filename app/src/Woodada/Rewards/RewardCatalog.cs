using Avalonia.Media;
using Woodada.Sprites;

namespace Woodada.Rewards;

/// <summary>기본 팔레트의 색 하나. Price가 0이면 처음부터 갖고 있다.</summary>
public sealed record PresetColor(string Id, LocText Name, string Hex, int Price)
{
    public bool IsFree => Price <= 0;
}

/// <summary>뽑기로 얻는 스페셜 스킨 하나.</summary>
/// <param name="Stars">등급. 2 레어, 3 에픽, 4 전설. 뽑기 비율이 등급으로 정해진다(RewardCatalog.WeightOf).</param>
/// <param name="Released">일반 버전에 공개했는지. 아직이면 개발용 빌드에서만 보이고 뽑힌다.</param>
/// <param name="Accent">무대의 빛·별 색.</param>
/// <param name="Ink">흰 바탕 위 글자(별·등급) 색.</param>
/// <param name="Limited">기간 한정으로 생선을 주고 사는 스킨. 냥뽑기·도감에는 없고 한정 판매 탭에서 산다.</param>
/// <param name="BonusColor">한정 판매로 살 때 덤으로 주는 기본 팔레트 색의 Id(Presets). 이미 갖고 있으면 덤은 없다.</param>
public sealed record SkinInfo(RunnerSkin Skin, LocText Name, int Stars, LocText Tier, bool Released, LocText Description, Color Accent, Color Ink,
    bool Limited = false, string? BonusColor = null);

/// <summary>
/// 생선 보상 규칙과 가격표.
/// 평소(CPU 10%, 메모리 50%)에 두 고양이를 합쳐 시간당 생선 약 22개, 하루 8시간이면 150개쯤 모이도록 맞췄다.
/// </summary>
public static class RewardCatalog
{
    /// <summary>
    /// 몸 길이 이만큼 달리면 생선 1개. 픽셀이 아니라 몸 길이로 세야 크기를 키워 생선을 더 버는 일이 없다.
    /// 기본 크기(28px)로는 약 4만 px, 화면을 20번쯤 가로지르는 거리다.
    /// </summary>
    public const double BodyLengthsPerFish = 1000;

    /// <summary>그리드 순서 그대로. 무료 → 흔함 → 보통 → 희귀.</summary>
    public static readonly IReadOnlyList<PresetColor> Presets = new PresetColor[]
    {
        new("black", new("까망", "Black"), "#1E1E22", 0),
        new("white", new("하양", "White"), "#ECE7DF", 0),
        new("cheese", new("치즈", "Ginger"), "#F4A261", 50),
        new("mackerel", new("고등어", "Tabby"), "#6D8BA8", 50),
        new("gray", new("회색", "Gray"), "#9A9AA0", 50),
        new("calico", new("삼색", "Calico"), "#C9825B", 150),
        new("mint", new("민트", "Mint"), "#7FB8A4", 150),
        new("lemon", new("레몬", "Lemon"), "#E6C55A", 150),
        new("lavender", new("라벤더", "Lavender"), "#AE8FC7", 300),
        new("cherry", new("체리", "Cherry"), "#D9626B", 300),
    };

    /// <summary>아무 색이나 직접 골라 넣는 칸 수.</summary>
    public const int CustomSlotCount = 10;

    /// <summary>나만의 색 칸은 앞에서부터 차례로 연다. 모든 칸이 500이다(예전에는 첫 칸 500에서 한 칸마다 100씩 올랐다).</summary>
    public static int CustomSlotPrice(int index) => 500;

    /// <summary>10칸을 모두 연 뒤 칸 하나의 색을 바꾸는 값. 다 모은 뒤에도 생선 쓸 곳이 남게 한다.</summary>
    public const int CustomRecolorPrice = 100;

    /// <summary>처음부터 갖고 있는 러너.</summary>
    public const string FreeRunnerId = "cat";

    /// <summary>새 러너는 등록된 순서대로 1,000 → 2,000 → 3,000 …</summary>
    public static int RunnerPrice(string spriteId)
    {
        if (string.Equals(spriteId, FreeRunnerId, StringComparison.OrdinalIgnoreCase)) return 0;
        int index = PaidRunners.ToList().FindIndex(s => string.Equals(s.Id, spriteId, StringComparison.OrdinalIgnoreCase));
        return index < 0 ? NextUnreleasedRunnerPrice : 1000 * (index + 1);
    }

    /// <summary>아직 그림이 없는 다음 러너의 가격. 옷장에 "곧 만나요" 칸으로 보여준다.</summary>
    public static int NextUnreleasedRunnerPrice => 1000 * (PaidRunners.Count() + 1);

    private static IEnumerable<IRunnerSprite> PaidRunners =>
        SpriteRegistry.All.Where(s => !string.Equals(s.Id, FreeRunnerId, StringComparison.OrdinalIgnoreCase));

    public static PresetColor? FindPreset(string? hex) =>
        Presets.FirstOrDefault(p => string.Equals(p.Hex, hex, StringComparison.OrdinalIgnoreCase));

    // ───────────────────────── 스페셜 스킨 뽑기 (냥뽑기) ─────────────────────────

    /// <summary>뽑기 한 번 가격. 꽝이 나올 수 있다.</summary>
    public const int GachaPrice = 500;

    /// <summary>
    /// 한 번 뽑을 때 스킨이 나올 확률(나머지는 꽝). 스킨을 모아도 그대로이고, 남은 스킨이 이 몫을 나눠 갖는다.
    /// 35%면 스킨 하나에 평균 생선 약 1,360개(천장 포함), 3종을 다 모으려면 평균 약 4,100개다.
    /// </summary>
    public const double GachaWinChance = 0.35;

    /// <summary>천장: 꽝이 이만큼 이어지면 다음 뽑기는 꼭 스킨이 나온다. 스킨 하나에 최대 생선 3,500개.</summary>
    public const int GachaPity = 6;

    /// <summary>꽝일 때 도망냥이 떨어뜨리고 가는 생선(돌려주는 생선)은 1개부터 이만큼까지. 이게 나오면 무대 문구가 달라진다.</summary>
    public const int GachaRefundMax = 100;

    /// <summary>
    /// 새로 공개한 스킨에 NEW를 붙여 두는 날 수. 출시일이 아니라 이 PC의 앱이 그 스킨을 처음 본 날부터 센다.
    /// 업데이트를 늦게 받은 사람도 NEW를 보게 하려는 것이다. 그 전에 뽑으면 바로 꺼진다.
    /// </summary>
    public const int NewSkinDays = 7;

    /// <summary>
    /// NEW 표시가 생기기 전에 이미 공개한 스킨. 이 기능이 처음 도는 날 이 스킨들은 새것으로 치지 않는다.
    /// 새 스킨을 공개할 때 여기에 더하지 않는다.
    /// </summary>
    public static readonly IReadOnlySet<RunnerSkin> SkinsBeforeNewMarks =
        new HashSet<RunnerSkin> { RunnerSkin.Ghost, RunnerSkin.Flash, RunnerSkin.Glitch };

    /// <summary>
    /// 돌려주는 생선 n개가 나올 무게는 e^(−n/25). 적은 수일수록 잘 나오고 하나 늘 때마다 약 4%씩 덜 나온다.
    /// 평균 약 24개를 돌려줘서 꽝 한 번에 실제로 드는 생선은 약 476개다. 10개 이하가 약 34%, 50개 이상이 약 12%,
    /// 90개 이상이 약 1%, 100개는 약 0.08%(1,300번에 한 번꼴)다. 확률은 화면에 보여 주지 않는다.
    /// </summary>
    private const double GachaRefundFalloff = 25;

    private static readonly double[] GachaRefundWeights =
        Enumerable.Range(1, GachaRefundMax).Select(n => Math.Exp(-n / GachaRefundFalloff)).ToArray();

    public static int RollGachaRefund()
    {
        double roll = Random.Shared.NextDouble() * GachaRefundWeights.Sum();
        for (int i = 0; i < GachaRefundWeights.Length; i++)
        {
            roll -= GachaRefundWeights[i];
            if (roll < 0) return i + 1;
        }
        return 1;
    }

    /// <summary>
    /// 모든 스킨, 도감 순서 그대로. 일반 버전에는 Released인 것만 보인다(AvailableSkins).
    /// 1.0.0에 공개한 것: 유령냥·플래시냥·글리치냥. 1.5.0에 털실냥, 1.6.0에 다꾸냥, 1.9.0에 네온냥. 얼음냥·줄줄이냥·포탈냥·천사악마냥은 아직 개발용 빌드에서만.
    /// 산타냥·루돌프냥은 12월 한정 판매(생선 LimitedPrice개)용이라 냥뽑기·도감에는 없다. 2.0.0에 한정 판매 탭과 함께 공개했다.
    /// </summary>
    private static readonly LocText Rare = new("레어", "Rare");
    private static readonly LocText Epic = new("에픽", "Epic");
    private static readonly LocText Legendary = new("전설", "Legendary");
    private static readonly LocText LimitedTier = new("한정", "Limited");

    public static readonly IReadOnlyList<SkinInfo> Skins = new SkinInfo[]
    {
        new(RunnerSkin.Ghost, new("유령냥", "Ghost Cat"), 2, Rare, true,
            new("반투명한 몸으로 작업표시줄 위를 둥실둥실 떠다녀요. 고른 색 대신 유령색을 입어요.",
                "Floats along your taskbar with a see-through body. Wears ghostly white instead of your color."),
            Color.FromRgb(0x8E, 0xC5, 0xFF), Color.FromRgb(0x3D, 0x86, 0xD6)),
        new(RunnerSkin.Neon, new("네온냥", "Neon Cat"), 2, Rare, true,
            new("몸 테두리가 네온사인처럼 빛나요. 가끔 간판처럼 깜빡이는데, 사용률이 높을수록 더 환하고 자주 깜빡여요.",
                "Its outline glows like a neon sign. Now and then it flickers; the busier it gets, the brighter and more often."),
            Color.FromRgb(0x3E, 0xF0, 0xFF), Color.FromRgb(0x12, 0xA3, 0xC4)),
        new(RunnerSkin.Flash, new("플래시냥", "Flash Cat"), 3, Epic, true,
            new("지나온 길에 잔상과 불꽃을 남겨요. 빠를수록 꼬리가 길어져요.",
                "Leaves afterimages and sparks behind. The faster it runs, the longer the trail."),
            Color.FromRgb(0xFF, 0x8A, 0x1F), Color.FromRgb(0xE0, 0x70, 0x10)),
        new(RunnerSkin.Ice, new("얼음냥", "Ice Cat"), 3, Epic, false,
            new("얼음빛 몸으로 달리며 발자국마다 서리를 남겨요. 빠를수록 서리가 촘촘하고 오래 남아요.",
                "Runs with an icy body and leaves frost on every step. The faster it runs, the thicker the frost."),
            Color.FromRgb(0x7F, 0xD8, 0xF5), Color.FromRgb(0x1F, 0x9A, 0xC8)),
        new(RunnerSkin.Yarn, new("털실냥", "Yarn Cat"), 3, Epic, true,
            new("털실 뭉치를 툭툭 차면서 달려요. 빨리 달릴수록 세게 차서 털실이 통통 튀며 멀리 굴러가요. 두 마리가 함께 입으면 털실 하나로 패스해요.",
                "Kicks a ball of yarn along as it runs. The faster it goes, the harder the kick and the farther the yarn bounces. Two cats wearing it pass one ball between them."),
            Color.FromRgb(0xFF, 0x6B, 0x7A), Color.FromRgb(0xD9, 0x43, 0x4F)),
        new(RunnerSkin.Daku, new("다꾸냥", "Sticker Cat"), 3, Epic, true,
            new("흰 테두리를 두른 스티커 모습으로 달리며 지나간 자리에 스티커를 붙여요. 사용률이 높을수록 자주 붙여요.",
                "Runs as a sticker with a white outline and decorates its trail with stickers. The busier your computer, the more it sticks."),
            Color.FromRgb(0xFF, 0xB0, 0xDA), Color.FromRgb(0xD6, 0x58, 0x9E)),
        new(RunnerSkin.Glitch, new("글리치냥", "Glitch Cat"), 4, Legendary, true,
            new("가끔 화면이 고장 난 것처럼 지지직거려요. CPU가 바쁠수록 자주요.",
                "Now and then it flickers like a broken screen. More often when your CPU is busy."),
            Color.FromRgb(0xC0, 0x7B, 0xFF), Color.FromRgb(0x9A, 0x4F, 0xE0)),
        new(RunnerSkin.Kittens, new("줄줄이냥", "Kitten Parade"), 4, Legendary, false,
            new("새끼 고양이들이 졸졸 따라와요. CPU가 바쁠수록 한 마리씩 늘어나 최대 네 마리까지요.",
                "A line of kittens tags along. One more joins as your CPU gets busier, up to four."),
            Color.FromRgb(0xFF, 0x9E, 0xC4), Color.FromRgb(0xE0, 0x5A, 0x95)),
        new(RunnerSkin.Portal, new("포탈냥", "Portal Cat"), 4, Legendary, false,
            new("가끔 포탈을 쏴서 파랑으로 들어가 주황으로 튀어나와요. CPU가 바쁠수록 자주요.",
                "Now and then it shoots a blue and an orange portal, runs into one and pops out of the other. More often when your CPU is busy."),
            Color.FromRgb(0x5F, 0xB4, 0xFF), Color.FromRgb(0x2A, 0x86, 0xE0)),
        new(RunnerSkin.AngelDevil, new("천사악마냥", "Angel-Devil Cat"), 4, Legendary, false,
            new("평소엔 링과 하얀 날개를 단 천사예요. 사용률이 55%를 넘으면 링이 깨지고 뿔이 솟아 악마로 변하고, 45% 아래로 내려오면 다시 천사가 돼요.",
                "A halo and white wings while things are calm. Past 55% usage the halo shatters and horns pop out as it turns into a devil; below 45% it turns back into an angel."),
            Color.FromRgb(0xFF, 0xD2, 0x4A), Color.FromRgb(0xC9, 0x8A, 0x12)),
        new(RunnerSkin.Santa, new("산타냥", "Santa Cat"), 3, LimitedTier, true,
            new("산타 모자와 벨트 산타복을 입고 등에 초록 자루를 멨어요. 가끔 선물 상자를 뒤로 톡 던지고, 바쁠수록 자주 던져요.",
                "Wears a Santa hat and a belted Santa suit with a green sack on its back. Now and then it tosses a gift box behind it, more often when your computer is busy."),
            Color.FromRgb(0xFF, 0x5A, 0x66), Color.FromRgb(0xC6, 0x1F, 0x33), Limited: true),
        new(RunnerSkin.Rudolph, new("루돌프냥", "Rudolph Cat"), 3, LimitedTier, true,
            new("몽글몽글한 뿔과 빨간 코, 방울 목걸이를 했어요. 바쁠수록 코가 앞길을 붉게 비추고 반짝반짝 깜빡이며, 방울에서 음표가 떠올라요.",
                "Plush antlers, a red nose and a bell collar. The busier it gets, the more its nose lights the way and blinks, and music notes float up from the bell."),
            Color.FromRgb(0xFF, 0x6A, 0x5A), Color.FromRgb(0x9E, 0x4A, 0x22), Limited: true, BonusColor: "calico"),
    };

    /// <summary>
    /// 이 빌드에서 보이고 뽑히는 스킨. 일반 버전은 공개한 것만, 개발용 빌드는 전부.
    /// 도감·스킨 줄·뽑기가 모두 이 목록을 쓴다. Skins보다 아래에 있어야 초기화 순서가 맞는다.
    /// </summary>
    public static readonly IReadOnlyList<SkinInfo> AvailableSkins =
        AppInfo.IsDev ? Skins : Skins.Where(s => s.Released).ToList();

    public static bool IsAvailable(RunnerSkin skin) => AvailableSkins.Any(s => s.Skin == skin);

    /// <summary>냥뽑기에서 나오고 도감에 칸이 있는 스킨. 한정 판매 스킨은 기간이 지나면 못 얻어서 도감 완성에 넣지 않는다.</summary>
    public static readonly IReadOnlyList<SkinInfo> GachaSkins = AvailableSkins.Where(s => !s.Limited).ToList();

    /// <summary>기간 한정으로 생선을 주고 사는 스킨(한정 판매 탭).</summary>
    public static readonly IReadOnlyList<SkinInfo> LimitedSkins = AvailableSkins.Where(s => s.Limited).ToList();

    /// <summary>한정 스킨 한 마리 값. 냥뽑기 한 번과 같아서, 뽑기처럼 꽝 걱정 없이 바로 데려온다.</summary>
    public const int LimitedPrice = 500;

    /// <summary>크리스마스 한정 판매 기간(이 PC 시각). 12월 1일 0시부터 12월 31일 끝까지 판다.</summary>
    public static readonly DateTime LimitedSaleStart = new(2026, 12, 1);

    /// <summary>이 시각부터는 팔지 않는다. 이미 산 스킨은 그대로 입는다.</summary>
    public static readonly DateTime LimitedSaleEnd = new(2027, 1, 1);

    /// <summary>지금 한정 스킨을 파는지. 개발용 빌드는 기간과 상관없이 늘 판다(판매 화면을 언제든 확인하려고).</summary>
    public static bool LimitedSaleOpen(DateTime now) =>
        LimitedSkins.Count > 0 && (AppInfo.IsDev || (now >= LimitedSaleStart && now < LimitedSaleEnd));

    /// <summary>
    /// 뽑기 비율. 등급 몫(레어 60 : 에픽 30 : 전설 10)을 이 빌드의 냥뽑기에 있는 같은 등급 스킨끼리 똑같이 나눈다.
    /// 일반 버전(1.6.0)은 유령이 60, 플래시·털실·다꾸가 10씩, 글리치가 10이고, 개발용 빌드는 유령·네온이 30씩, 플래시·얼음·털실·다꾸가 7.5씩, 글리치·줄줄이·포탈·천사악마가 2.5씩이다.
    /// 가진 스킨을 빼고 남은 것끼리 이 비율로 고른다.
    /// </summary>
    public static double WeightOf(SkinInfo skin) =>
        TierShare(skin.Stars) / Math.Max(1, GachaSkins.Count(s => s.Stars == skin.Stars));

    private static double TierShare(int stars) => stars switch
    {
        <= 2 => 60,
        3 => 30,
        _ => 10,
    };

    public static SkinInfo? FindSkin(RunnerSkin skin) => Skins.FirstOrDefault(s => s.Skin == skin);

    /// <summary>이 한정 스킨을 사면 덤으로 주는 색. 루돌프냥은 순록처럼 보이는 삼색을 준다.</summary>
    public static PresetColor? BonusColorOf(SkinInfo skin) =>
        skin.BonusColor is { } id ? Presets.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase)) : null;

    /// <summary>
    /// 뽑기 무대·도감에서 입힐 몸색. 플래시냥은 달아오른 빨간 고양이(체리)로, 다꾸냥은 흰 테두리가 보이게 솜사탕 분홍으로,
    /// 루돌프냥은 순록처럼 갈색(삼색, 살 때 덤으로 주는 색)으로, 나머지는 하양으로 보여 준다.
    /// </summary>
    public static Color ShowcaseColor(RunnerSkin skin) => skin switch
    {
        RunnerSkin.Rudolph => Color.FromRgb(0xC9, 0x82, 0x5B),
        RunnerSkin.Flash => Color.FromRgb(0xD9, 0x62, 0x6B),
        RunnerSkin.Daku => Color.FromRgb(0xFF, 0xB0, 0xDA),
        _ => Color.FromRgb(0xEC, 0xE7, 0xDF),
    };
}
