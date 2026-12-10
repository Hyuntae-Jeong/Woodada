using Woodada.Sprites;

namespace Woodada.UI;

/// <summary>
/// 스킨별 등장 연출 목록. 연출이 있는 스킨만, 새로 나온 뒤(NEW) 설정 창을 처음 열 때 한 번 보여 준다.
/// 스킨마다 장면을 따로 디자인하고 여기에 등록한다. 미리보기 앱(tools/RevealPreview)도 이 목록을 띄운다.
/// 여러 스킨이 연출 하나를 같이 쓸 수도 있다(Shared). 그중 하나를 보면 모두 본 것으로 친다.
/// </summary>
internal static class SkinReveals
{
    private static readonly Dictionary<RunnerSkin, Func<SkinReveal>> Makers = new()
    {
        [RunnerSkin.Neon] = () => new NeonReveal(),
        [RunnerSkin.Santa] = () => new ChristmasReveal(),
        [RunnerSkin.Rudolph] = () => new ChristmasReveal(),
    };

    /// <summary>연출 하나를 같이 쓰는 스킨 묶음. 산타냥·루돌프냥은 둘이 함께 썰매를 타는 연출 하나다.</summary>
    private static readonly RunnerSkin[][] Shared = { new[] { RunnerSkin.Santa, RunnerSkin.Rudolph } };

    /// <summary>연출마다 스킨 하나(같이 쓰는 묶음은 첫 스킨). 개발용 버튼·미리보기 앱이 연출을 하나씩 띄운다.</summary>
    public static IEnumerable<RunnerSkin> All => Makers.Keys.Where(s => SharedWith(s)[0] == s);

    /// <summary>이 스킨과 같은 연출을 쓰는 스킨들(자기 포함).</summary>
    public static RunnerSkin[] SharedWith(RunnerSkin skin) => Shared.FirstOrDefault(g => g.Contains(skin)) ?? new[] { skin };

    public static bool Has(RunnerSkin skin) => Makers.ContainsKey(skin);

    public static SkinReveal? Create(RunnerSkin skin) => Makers.TryGetValue(skin, out var make) ? make() : null;
}
