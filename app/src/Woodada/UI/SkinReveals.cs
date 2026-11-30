using Woodada.Sprites;

namespace Woodada.UI;

/// <summary>
/// 스킨별 등장 연출 목록. 연출이 있는 스킨만, 새로 나온 뒤(NEW) 설정 창을 처음 열 때 한 번 보여 준다.
/// 스킨마다 장면을 따로 디자인하고 여기에 등록한다. 미리보기 앱(tools/RevealPreview)도 이 목록을 띄운다.
/// </summary>
internal static class SkinReveals
{
    private static readonly Dictionary<RunnerSkin, Func<SkinReveal>> Makers = new()
    {
        [RunnerSkin.Neon] = () => new NeonReveal(),
    };

    public static IEnumerable<RunnerSkin> All => Makers.Keys;

    public static bool Has(RunnerSkin skin) => Makers.ContainsKey(skin);

    public static SkinReveal? Create(RunnerSkin skin) => Makers.TryGetValue(skin, out var make) ? make() : null;
}
