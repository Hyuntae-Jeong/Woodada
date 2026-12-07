using Avalonia;
using Avalonia.Media;

namespace Woodada.Sprites;

/// <summary>한 프레임을 그리는 데 필요한 러너 자세.</summary>
/// <param name="Facing">+1 오른쪽, -1 왼쪽.</param>
/// <param name="GaitPhase">0~1 보행 위상.</param>
/// <param name="Intensity">0~1 사용률. 보폭·몸 기울기에 쓴다.</param>
public readonly record struct RunnerPose(int Facing, double GaitPhase, double Intensity);

/// <summary>
/// 러너 종류 하나(고양이, 강아지 …). 새 러너는 이 인터페이스를 구현해서 SpriteRegistry에 등록하면
/// 설정 화면과 오버레이에 자동으로 붙는다.
/// </summary>
public interface IRunnerSprite
{
    string Id { get; }
    string DisplayName { get; }

    /// <summary>높이가 height일 때 차지하는 박스 크기(높이와 같은 단위).</summary>
    Size Measure(double height);

    /// <summary>
    /// box(논리 단위) 안에 그린다. 발은 box 아래쪽 선에 닿는다.
    /// renderScaling은 논리 단위 1이 장치 픽셀 몇 개인지다. 그 크기로 그림을 만들어야 흐리지 않다.
    /// </summary>
    void Draw(DrawingContext ctx, Rect box, RunnerPose pose, Color color, double renderScaling);

    /// <summary>
    /// 스페셜 스킨을 입혀 그린다. 발광처럼 몸 밖으로 번지는 효과는 box 밖에도 그린다.
    /// 스킨을 지원하지 않는 스프라이트는 색만 칠한다.
    /// </summary>
    /// <param name="lightBackground">밝은 작업표시줄·독 위인지. 스킨이 배경에 묻히지 않게 외곽선 톤을 고르는 데 쓴다.</param>
    void Draw(DrawingContext ctx, Rect box, RunnerPose pose, Color color, double renderScaling, RunnerSkin skin, bool lightBackground) =>
        Draw(ctx, box, pose, color, renderScaling);

    /// <summary>
    /// 글리치 스킨으로 그린다. shape가 null이면 평소 모습(가장자리에 옅은 색 번짐), 아니면 지지직거리는 모습이다.
    /// 지원하지 않는 스프라이트는 색만 칠한다.
    /// </summary>
    void DrawGlitch(DrawingContext ctx, Rect box, RunnerPose pose, Color color, double renderScaling, GlitchShape? shape) =>
        Draw(ctx, box, pose, color, renderScaling);

    /// <summary>
    /// 네온 스킨으로 그린다. lit은 관이 켜진 정도(깜빡임), usagePercent는 발광 세기를 정한다.
    /// 지원하지 않는 스프라이트는 색만 칠한다.
    /// </summary>
    void DrawNeon(DrawingContext ctx, Rect box, RunnerPose pose, Color color, double renderScaling, double lit, double usagePercent) =>
        Draw(ctx, box, pose, color, renderScaling);

    /// <summary>
    /// 천사악마냥으로 그린다. 몸은 변신 상태에 따라 천사·악마 몸을 섞어 찍고, 링·날개·뿔 같은 부품을 붙인다.
    /// 지원하지 않는 스프라이트는 천사 몸색만 칠한다.
    /// </summary>
    void DrawAngelDevil(DrawingContext ctx, Rect box, RunnerPose pose, double renderScaling, AngelDevilState state, double usagePercent) =>
        Draw(ctx, box, pose, AngelDevilSkin.AngelBody, renderScaling);

    /// <summary>
    /// 산타냥·루돌프냥으로 그린다. 몸은 고른 색 그대로이고 모자·자루(산타냥)나 뿔·코·방울(루돌프냥)을 붙인다.
    /// 산타복처럼 몸 모양에 맞춰 자른 그림이 없는 스프라이트는 옷 없이 부품만 붙인다.
    /// </summary>
    void DrawChristmas(DrawingContext ctx, Rect box, RunnerPose pose, Color color, double renderScaling, RunnerSkin skin,
        ChristmasState state) =>
        ChristmasSkin.DrawBody(ctx, box, pose,
            AnchorsFor(pose) ?? SpriteAnchors.Guess(box.Width * AngelDevilSkin.CatHeight / box.Height, AngelDevilSkin.CatHeight),
            skin, state, () => Draw(ctx, box, pose, color, renderScaling));

    /// <summary>이 자세의 프레임에서 부품을 붙일 자리. 모르면 null이고, 그러면 몸 상자 비율로 짐작한다.</summary>
    SpriteAnchors? AnchorsFor(RunnerPose pose) => null;

    /// <summary>눈 없이 한 색으로 칠한 몸 모양을 opacity만큼 비치게 그린다. 플래시 스킨의 잔상이다.</summary>
    void DrawSilhouette(DrawingContext ctx, Rect box, RunnerPose pose, Color color, double opacity, double renderScaling)
    {
        using var _ = ctx.PushOpacity(opacity);
        Draw(ctx, box, pose, color, renderScaling);
    }
}
