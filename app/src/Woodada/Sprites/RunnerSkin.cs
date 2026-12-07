using Avalonia.Media;

namespace Woodada.Sprites;

/// <summary>색만으로는 낼 수 없는 외형(스페셜 스킨). 가차로 얻을 예정이다.</summary>
public enum RunnerSkin
{
    None,
    Ghost,
    Flash,
    Glitch,
    Ice,
    Kittens,
    Portal,
    Neon,
    Yarn,
    Daku,
    AngelDevil,
    Santa,
    Rudolph,
}

public static class RunnerSkins
{
    /// <summary>settings.json에 저장하는 Id. enum을 그대로 저장하면 나중에 스킨을 빼거나 이름을 바꿨을 때
    /// 옛 파일을 읽다가 설정 전체가 기본값으로 날아가므로, 모르는 Id는 그냥 무시하는 문자열로 둔다.</summary>
    private static readonly (RunnerSkin Skin, string Id)[] Known =
    {
        (RunnerSkin.Ghost, "ghost"),
        (RunnerSkin.Flash, "flash"),
        (RunnerSkin.Glitch, "glitch"),
        (RunnerSkin.Ice, "ice"),
        (RunnerSkin.Kittens, "kittens"),
        (RunnerSkin.Portal, "portal"),
        (RunnerSkin.Neon, "neon"),
        (RunnerSkin.Yarn, "yarn"),
        (RunnerSkin.Daku, "daku"),
        (RunnerSkin.AngelDevil, "angeldevil"),
        (RunnerSkin.Santa, "santa"),
        (RunnerSkin.Rudolph, "rudolph"),
    };

    public static RunnerSkin Parse(string? id) =>
        Known.FirstOrDefault(k => string.Equals(k.Id, id, StringComparison.OrdinalIgnoreCase)).Skin;

    public static string? ToId(RunnerSkin skin) => Known.FirstOrDefault(k => k.Skin == skin).Id;

    /// <summary>
    /// 이 스킨을 입었을 때 실제로 보이는 몸색. 유령·얼음은 고른 색 대신 제 색을 입고, 네온은 빛나는 관 색이 보인다.
    /// 천사악마냥도 색이 고정인데, 평소(사용률이 낮을 때) 모습인 천사 몸색으로 본다.
    /// 설정 창이 몸과 바탕의 대비를 볼 때 쓴다.
    /// </summary>
    public static Color LookColor(RunnerSkin skin, Color chosen) => skin switch
    {
        RunnerSkin.Ghost => GhostSkin.DisplayColor,
        RunnerSkin.Ice => IceSkin.DisplayColor,
        RunnerSkin.Neon => NeonSkin.TubeColor(chosen),
        RunnerSkin.AngelDevil => AngelDevilSkin.AngelBody,
        _ => chosen,
    };

    /// <summary>오버레이 띠에서 몸 위로 남겨 둘 여유(화면 단위). 출렁임·둥실 효과와 몸 밖으로 번지는 발광이 잘리지 않게.
    /// 플래시의 불꽃 줄기는 몸 높이 안에서 살짝만 들려서 기본 여유로 충분하다. 포탈은 키보다 커서, 털실냥은 털실을 머리 위로 넘겨서,
    /// 다꾸냥은 키 꼭대기에 붙은 스티커가 톡 커지거나 떨어지며 튀어 올라서, 천사악마냥은 머리 위 링과 활공 때문에,
    /// 산타냥은 모자와 던져 올린 선물 상자, 루돌프냥은 뿔과 떠오르는 음표 때문에 따로 잡는다.</summary>
    public static int Headroom(RunnerSkin skin, int height)
    {
        int basic = Math.Max(4, height / 8); // 몸이 위아래로 출렁이는 여유분
        return skin switch
        {
            RunnerSkin.Ghost => Math.Max(basic, GhostSkin.Headroom(height)),
            RunnerSkin.Portal => Math.Max(basic, PortalSkin.Headroom(height)),
            RunnerSkin.Neon => Math.Max(basic, NeonSkin.Headroom),
            RunnerSkin.Yarn => Math.Max(basic, YarnSkin.Headroom(height)),
            RunnerSkin.Daku => Math.Max(basic, DakuSkin.Headroom(height)),
            RunnerSkin.AngelDevil => Math.Max(basic, AngelDevilSkin.Headroom(height)),
            RunnerSkin.Santa or RunnerSkin.Rudolph => Math.Max(basic, ChristmasSkin.Headroom(skin, height)),
            _ => basic,
        };
    }

    /// <summary>바닥에서 떠 있는 높이(화면 단위). 천사악마냥의 활공은 러너마다 상태가 달라서 SkinPainter가 따로 더한다.</summary>
    public static double Lift(RunnerSkin skin, int height, double seconds, double phase) =>
        skin == RunnerSkin.Ghost ? GhostSkin.Lift(height, seconds, phase) : 0;
}
