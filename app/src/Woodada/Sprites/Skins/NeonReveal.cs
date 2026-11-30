// Copyright (c) 2026 Hyuntae Jeong. All rights reserved.
// 이 파일은 Woodada 스페셜 스킨 디자인으로, MIT License 적용 대상이 아닙니다. 사용 조건은 같은 폴더의 LICENSE를 보세요.
// This file is a Woodada special skin design and is NOT covered by the MIT License. See LICENSE in this folder.

using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Woodada.Rewards;
using Woodada.UI;

namespace Woodada.Sprites;

/// <summary>
/// 네온냥 등장 연출(SkinReveal). 어두운 벽돌 벽 앞.
/// 1. 완전히 깜깜한 데서 눈 두 개만 반짝 뜬다. 깜빡이고, 왼쪽·오른쪽 두리번거리고, 두 번 깜빡인다.
/// 2. 눈은 켜진 채로 몸 전체가 한꺼번에 지지직 깜빡이며 켜진다(꺼진 시간이 점점 짧아진다). 켜질 때마다 관에서 불똥이 튄다.
/// 3. 다 켜지면 반짝임이 터지고, 바닥 네온 줄이 가운데서 양옆으로 그어지며 제자리 달리기를 시작한다.
/// 4. 위에 NEW 간판이 켜지고 글·버튼이 올라온다(SkinReveal 공통).
/// 고양이는 앱의 네온 스킨 그림(FrameSprite.DrawNeon) 그대로다. 미리보기 앱(tools/RevealPreview)에서 후보 여럿 중 "B1 지지직 한 번에"로 골랐다(2026-11-27).
/// </summary>
internal sealed class NeonReveal : SkinReveal
{
    private const double CatH = 140, FloorY = 400, Cx = DesignWidth / 2;
    /// <summary>눈 뜨는 때, 몸이 깜빡이기 시작하는 때, 다 켜지는 때.</summary>
    private const double EyesOpen = 0.8, BodyFrom = 2.95, IgniteAt = 3.85;
    private const double RunAt = IgniteAt + 0.5;

    private static readonly Color CatColor = RewardCatalog.ShowcaseColor(RunnerSkin.Neon);
    /// <summary>네온관 색. 쇼케이스 색이 무채색이라 청록(NeonSkin.TubeColor).</summary>
    private static readonly Color Neon = NeonSkin.TubeColor(CatColor);

    /// <summary>몸 밝기 계단(때, 밝기). 꺼진 시간이 점점 짧아지다 켜진다.</summary>
    private static readonly (double, double)[] Body =
    {
        (0, 0), (BodyFrom, 0.85), (3.0, 0), (3.22, 0.9), (3.27, 0.05), (3.42, 0.6), (3.46, 0), (3.6, 1), (3.66, 0.2),
        (3.72, 1), (3.76, 0.45), (3.8, 1),
    };

    private double _phase, _lit, _prevLit;
    private bool _ignited;

    protected override double CtaAt => IgniteAt + 0.95;
    protected override Color Accent => Neon;

    private static Rect Box => CatBox(Cx, FloorY, CatH);

    protected override void Reset()
    {
        _phase = CatOutline.Phase;
        _lit = _prevLit = 0;
        _ignited = false;
    }

    protected override void Update(double dt)
    {
        _prevLit = _lit;
        double buzz = 1 - 0.07 * Hash(Math.Floor(T * 40));
        // 다 켜진 뒤에도 아주 가끔 짧게 흔들린다(진짜 간판처럼).
        double later = T > IgniteAt + 3 && Frac((T - IgniteAt) / 5.3) < 0.025 ? 0.35 : 1;
        _lit = (T < IgniteAt ? Script(Body, T) : later) * buzz;

        var box = Box;
        if (_prevLit < 0.5 && _lit >= 0.5 && T < IgniteAt + 0.1)
        {
            // 켜질 때마다 관 어딘가에서 불똥이 튄다.
            double x = box.X + box.Width * (0.25 + Rng.NextDouble() * 0.6), y = box.Y + box.Height * (0.2 + Rng.NextDouble() * 0.4);
            for (int i = 0; i < 7; i++)
                AddSpark(x, y, 80 + Rng.NextDouble() * 160, -Math.PI / 2 + (Rng.NextDouble() - 0.5) * 2.4, 0.35 + Rng.NextDouble() * 0.3);
        }
        if (!_ignited && T >= IgniteAt)
        {
            _ignited = true;
            GlintBurst(box, 12);
        }
        if (T > RunAt) _phase += dt * 2.3 * Seg(T, RunAt, RunAt + 0.5);
    }

    // ───────────────────────── 눈 ─────────────────────────

    /// <summary>눈꺼풀이 열린 정도(0~1). 깜빡임 포함.</summary>
    private double Open
    {
        get
        {
            if (T < EyesOpen) return 0;
            double open = EaseOut(Seg(T, EyesOpen, EyesOpen + 0.12));
            foreach (var at in new[] { 1.6, 2.72, 2.86 })
                open *= 1 - (Seg(T, at, at + 0.06) - Seg(T, at + 0.06, at + 0.13));
            return open;
        }
    }

    /// <summary>두리번: 왼쪽 보고, 오른쪽 보고, 가운데(가로로 옮기는 거리).</summary>
    private double Look =>
        -2.6 * (EaseInOut(Seg(T, 1.95, 2.1)) - EaseInOut(Seg(T, 2.3, 2.45))) + 2.6 * (EaseInOut(Seg(T, 2.3, 2.45)) - EaseInOut(Seg(T, 2.6, 2.7)));

    /// <summary>따로 그린 눈의 밝기. 몸이 다 켜지면 진짜 눈(관 그림)이 보이니 사라진다.</summary>
    private double EyeGlow => Open * (1 - Seg(T, IgniteAt - 0.05, IgniteAt + 0.25));

    private static Point EyeAt(Rect box, Point eye) => new(box.X + eye.X * box.Width, box.Y + eye.Y * box.Height);

    // ───────────────────────── 그림 ─────────────────────────

    private double Surge => T >= IgniteAt ? 1 + 0.7 * Math.Exp(-(T - IgniteAt) * 3.5) : 1;

    /// <summary>벽·먼지를 비추는 빛: 눈(몸이 켜지기 전), 고양이 간판.</summary>
    private (Point P, double Power, double Radius)[] Lights()
    {
        var box = Box;
        var lights = new List<(Point, double, double)>();
        var eyes = CatOutline.Eyes;
        if (EyeGlow > 0 && eyes.Length > 0)
            lights.Add((EyeAt(box, new Point(eyes.Average(p => p.X), eyes.Average(p => p.Y))), 0.45 * EyeGlow, 95));
        if (T >= BodyFrom) lights.Add((box.Center, _lit * Surge, 230));
        return lights.ToArray();
    }

    protected override void DrawScene(DrawingContext ctx)
    {
        Background(ctx, Color.FromRgb(0x07, 0x08, 0x0E), Color.FromRgb(0x0B, 0x0E, 0x18));
        var box = Box;
        var lights = Lights();
        DrawBricks(ctx, lights);
        double light = _lit * Surge;
        if (T >= BodyFrom) Bloom(ctx, box.Center, 300 * (0.8 + 0.2 * Surge), 230 * (0.8 + 0.2 * Surge), Neon, 0.13 * light);
        DrawMotes(ctx, lights.Select(l => (l.P, l.Power * 0.9, l.Radius * 0.92)).ToArray(), 0.6);

        // 바닥 네온 줄: 가운데서 양옆으로
        double half = 210 * EaseOut(Seg(T, RunAt - 0.15, RunAt + 0.35));
        if (half > 1) GlowLine(ctx, new Point(Cx - half, FloorY + 8), new Point(Cx + half, FloorY + 8), Neon, 0.85 * Math.Min(1, light + 0.3));

        if (T >= BodyFrom) NeonCat(ctx, box, _phase, _lit);
        DrawEyes(ctx, box);
        DrawSparks(ctx);
        DrawGlints(ctx);
        Vignette(ctx);
    }

    /// <summary>
    /// 고양이. 작업표시줄 크기에 맞춘 관(1단위)이라 크게 보이면 너무 가늘어서, 반 크기로 만들어 두 배로 키워 그린다
    /// (뽑기 무대가 줄여 그리는 것과 같은 방식). 관·번짐이 두 배 굵어진다.
    /// </summary>
    private void NeonCat(DrawingContext ctx, Rect box, double phase, double lit) =>
        SpriteRegistry.Get("cat").DrawNeon(ctx, box, new RunnerPose(1, Frac(phase), 0.6), CatColor, Scaling / 2, Math.Clamp(lit, 0, 1), 60);

    private void DrawEyes(DrawingContext ctx, Rect box)
    {
        double g = EyeGlow;
        if (g <= 0.01) return;
        double open = Open;
        foreach (var e in CatOutline.Eyes)
        {
            var c = EyeAt(box, e) + new Point(Look, 0);
            Bloom(ctx, c, 30, 30, Neon, 0.6 * g);
            Bloom(ctx, c, 8, 8, Mix(Neon, White, 0.6), 0.8 * g);
            using (ctx.PushOpacity(g))
                ctx.DrawEllipse(new ImmutableSolidColorBrush(Mix(Neon, White, 0.75)), null, c, 3.8, Math.Max(0.4, 3.8 * open));
        }
    }

    /// <summary>벽돌 줄눈. 빛 가까운 곳만 보이고, 그 빛 색으로 물든다.</summary>
    private static void DrawBricks(DrawingContext ctx, (Point P, double Power, double Radius)[] lights)
    {
        const double bw = 66, bh = 28;
        var wall = Color.FromRgb(0x30, 0x34, 0x44);
        var seam = Color.FromRgb(0x50, 0x58, 0x6C);
        for (int row = 0; row * bh < DesignHeight; row++)
        {
            double y = row * bh, offset = row % 2 == 0 ? 0 : bw / 2;
            for (double x = -offset; x < DesignWidth; x += bw)
            {
                double ill = 0;
                foreach (var (p, power, radius) in lights)
                {
                    if (power <= 0) continue;
                    double dx = x + bw / 2 - p.X, dy = y + bh / 2 - p.Y, r = radius * 1.13;
                    ill += power * Math.Exp(-(dx * dx + dy * dy) / (r * r));
                }
                ill = Math.Min(1.3, ill);
                double a = 0.05 + 0.22 * ill;
                ctx.DrawRectangle(new ImmutableSolidColorBrush(WithAlpha(Mix(wall, Neon, Math.Min(1, 0.35 * ill)), a * 0.5)),
                    Pen(WithAlpha(Mix(seam, Neon, Math.Min(1, 0.5 * ill)), a), 1), new Rect(x + 1.5, y + 1.5, bw - 3, bh - 3), 2, 2);
            }
        }
    }
}
