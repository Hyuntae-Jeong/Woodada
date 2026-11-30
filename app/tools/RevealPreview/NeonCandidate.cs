// Copyright (c) 2026 Hyuntae Jeong. All rights reserved.
// 이 파일은 Woodada 스페셜 스킨 디자인으로, MIT License 적용 대상이 아닙니다. 사용 조건은 app/src/Woodada/Sprites/Skins/LICENSE를 보세요.
// This file is a Woodada special skin design and is NOT covered by the MIT License. See app/src/Woodada/Sprites/Skins/LICENSE.

using Avalonia;
using Avalonia.Media;
using Woodada.Rewards;
using Woodada.Sprites;
using Woodada.UI;

namespace RevealPreview;

/// <summary>
/// 네온냥 등장 연출을 고를 때 만든 지난 후보들의 공통 부분(네온 색, 네온 고양이 그리기).
/// 고른 연출은 앱으로 옮겼다(src/Woodada/Sprites/Skins/NeonReveal.cs). 다음 스킨 연출을 만들 때 참고하려고 남겨 둔다.
/// </summary>
internal abstract class NeonCandidate : SkinReveal
{
    protected static readonly Color CatColor = RewardCatalog.ShowcaseColor(RunnerSkin.Neon);
    protected static readonly Color Neon = NeonSkin.TubeColor(CatColor);

    protected override Color Accent => Neon;

    /// <summary>앱의 네온 스킨 그림 그대로. thick배 작게 만들어 키워 그려 관·번짐을 굵게 한다.</summary>
    protected void NeonCat(DrawingContext ctx, Rect box, double phase, double lit, double thick = 2, int facing = 1) =>
        SpriteRegistry.Get("cat").DrawNeon(ctx, box, new RunnerPose(facing, Frac(phase), 0.6), CatColor, Scaling / thick,
            Math.Clamp(lit, 0, 1), 60);
}
