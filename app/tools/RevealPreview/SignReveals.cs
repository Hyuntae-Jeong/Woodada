// Copyright (c) 2026 Hyuntae Jeong. All rights reserved.
// 이 파일은 Woodada 스페셜 스킨 디자인으로, MIT License 적용 대상이 아닙니다. 사용 조건은 app/src/Woodada/Sprites/Skins/LICENSE를 보세요.
// This file is a Woodada special skin design and is NOT covered by the MIT License. See app/src/Woodada/Sprites/Skins/LICENSE.

using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;

using Woodada.UI;

namespace RevealPreview;

/// <summary>
/// "간판 점등" 계열의 공통 무대: 어두운 벽돌 벽, 가운데 고양이 간판, 켜진 뒤 바닥 네온 줄과 제자리 달리기.
/// 장면마다 켜지기 전(IgniteAt까지)의 밝기와 앞뒤로 더 그리는 것만 다르다.
/// </summary>
internal abstract class SignScene : NeonCandidate
{
    protected const double CatH = 140, FloorY = 400, Cx = DesignWidth / 2;
    protected static Rect Box => CatBox(Cx, FloorY, CatH);

    /// <summary>다 켜지는 때(번쩍).</summary>
    protected abstract double IgniteAt { get; }
    protected override double CtaAt => IgniteAt + 0.95;
    private double RunAt => IgniteAt + 0.5;
    /// <summary>켜질 때 화면 흔들림(최대 px).</summary>
    protected virtual double IgniteShake => 0;

    protected double Phase, Lit, Shake;
    private double _prevLit;
    private bool _ignited;

    protected override void Reset()
    {
        Phase = CatOutline.Phase;
        Lit = _prevLit = 0;
        Shake = 0;
        _ignited = false;
        ResetIntro();
    }

    protected virtual void ResetIntro() { }
    /// <summary>켜지기 전 관의 밝기(0~1).</summary>
    protected abstract double IntroLit();
    protected virtual void IntroUpdate(double dt) { }
    protected virtual void OnIgnite() => GlintBurst(Box, 12);

    protected override void Update(double dt)
    {
        _prevLit = Lit;
        double buzz = 1 - 0.07 * Hash(Math.Floor(T * 40));
        if (T < IgniteAt) Lit = IntroLit() * buzz;
        else
        {
            // 다 켜진 뒤에도 아주 가끔 짧게 흔들린다(진짜 간판처럼).
            double later = T > IgniteAt + 3 && Frac((T - IgniteAt) / 5.3) < 0.025 ? 0.35 : 1;
            Lit = buzz * later;
        }

        var box = Box;
        if (_prevLit < 0.5 && Lit >= 0.5 && T < IgniteAt + 0.1)
        {
            // 켜질 때마다 관 어딘가에서 불똥이 튄다.
            double x = box.X + box.Width * (0.25 + Rng.NextDouble() * 0.6), y = box.Y + box.Height * (0.2 + Rng.NextDouble() * 0.4);
            for (int i = 0; i < 7; i++)
                AddSpark(x, y, 80 + Rng.NextDouble() * 160, -Math.PI / 2 + (Rng.NextDouble() - 0.5) * 2.4, 0.35 + Rng.NextDouble() * 0.3);
        }
        if (!_ignited && T >= IgniteAt)
        {
            _ignited = true;
            OnIgnite();
        }
        if (T > RunAt) Phase += dt * 2.3 * Seg(T, RunAt, RunAt + 0.5);

        Shake = 0;
        IntroUpdate(dt);
        if (T >= IgniteAt) Shake = Math.Max(Shake, IgniteShake * Math.Exp(-(T - IgniteAt) * 7));
    }

    protected double Surge => T >= IgniteAt ? 1 + 0.7 * Math.Exp(-(T - IgniteAt) * 3.5) : 1;

    /// <summary>벽·먼지를 비추는 빛들. 기본은 고양이 간판 하나.</summary>
    protected virtual IEnumerable<(Point P, double Power, double Radius)> Lights()
    {
        yield return (Box.Center, Lit * Surge, 230);
    }

    protected virtual void DrawBehind(DrawingContext ctx) { }
    protected virtual void DrawFront(DrawingContext ctx) { }
    protected virtual void DrawCat(DrawingContext ctx, Rect box) => NeonCat(ctx, box, Phase, Lit);

    protected override void DrawScene(DrawingContext ctx)
    {
        double sx = 0, sy = 0;
        if (Shake > 0.05)
        {
            sx = (Hash(Math.Floor(T * 60)) - 0.5) * 2 * Shake;
            sy = (Hash(Math.Floor(T * 60) + 17.3) - 0.5) * 2 * Shake;
        }
        using var _ = ctx.PushTransform(Matrix.CreateTranslation(sx, sy));

        Background(ctx, Color.FromRgb(0x07, 0x08, 0x0E), Color.FromRgb(0x0B, 0x0E, 0x18));
        var box = Box;
        var lights = Lights().ToArray();
        DrawBricks(ctx, lights);
        double light = Lit * Surge;
        Bloom(ctx, box.Center, 300 * (0.8 + 0.2 * Surge), 230 * (0.8 + 0.2 * Surge), Neon, 0.13 * light);
        DrawBehind(ctx);
        DrawMotes(ctx, lights.Select(l => (l.P, l.Power * 0.9, l.Radius * 0.92)).ToArray(), 0.6);

        double half = 210 * EaseOut(Seg(T, RunAt - 0.15, RunAt + 0.35));
        if (half > 1) GlowLine(ctx, new Point(Cx - half, FloorY + 8), new Point(Cx + half, FloorY + 8), Neon, 0.85 * Math.Min(1, light + 0.3));

        DrawCat(ctx, box);
        DrawFront(ctx);
        DrawSparks(ctx);
        DrawGlints(ctx);
        Vignette(ctx);
    }

    /// <summary>벽돌 줄눈. 빛 가까운 곳만 보인다.</summary>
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
                var rect = new Rect(x + 1.5, y + 1.5, bw - 3, bh - 3);
                ctx.DrawRectangle(new ImmutableSolidColorBrush(WithAlpha(Mix(wall, Neon, Math.Min(1, 0.35 * ill)), a * 0.5)),
                    Pen(WithAlpha(Mix(seam, Neon, Math.Min(1, 0.5 * ill)), a), 1), rect, 2, 2);
            }
        }
    }

    /// <summary>가운데에서 퍼지는 빛 고리.</summary>
    protected static void Shockwave(DrawingContext ctx, Point c, double p, double maxR, double squash = 0.92, double strength = 1)
    {
        if (p <= 0 || p >= 1) return;
        double r = 30 + maxR * EaseOut(p), a = (1 - p) * strength;
        foreach (var (w, al) in new[] { (16.0, 0.05), (8.0, 0.1), (3.0, 0.35) })
            ctx.DrawEllipse(null, Pen(WithAlpha(Neon, al * a), w), c, r, r * squash);
        ctx.DrawEllipse(null, Pen(WithAlpha(Mix(Neon, White, 0.6), a), 1.4), c, r, r * squash);
    }

    protected static Point EyeAt(Rect box, Point eye) => new(box.X + eye.X * box.Width, box.Y + eye.Y * box.Height);
}

// ═══════════════════════════════ A. 간판 점등 (지난 버전) ═══════════════════════════════

/// <summary>꺼진 유리관만 희미하던 고양이 간판이 지지직거리며 켜진다. 다 켜지면 번쩍 + 반짝임.</summary>
internal sealed class SignBootReveal : SignScene
{
    public const string Label = "A. 간판 점등 (지난 버전)";
    public const string About = "어두운 벽에서 고양이 간판이 지지직 켜져요. 약 2.8초";

    private static readonly (double, double)[] Boot =
    {
        (0, 0), (0.75, 0.9), (0.8, 0), (1.0, 1), (1.05, 0.08), (1.25, 0.55), (1.3, 0), (1.52, 1), (1.6, 0.2),
        (1.68, 1), (1.74, 0.45), (1.85, 1),
    };

    protected override double IgniteAt => 1.85;
    protected override double IntroLit() => Script(Boot, T);
}

// ═══════════════════════════════ B. 눈부터 반짝 ═══════════════════════════════

/// <summary>
/// 완전히 깜깜한 데서 눈 두 개만 반짝 뜬다. 깜빡이고, 두리번거리고, 또 깜빡인다(BodyFrom까지 공통).
/// 그 뒤 몸이 켜지는 방식만 장면마다 다르다(B1~B3).
/// </summary>
internal abstract class EyesFirstBase : SignScene
{
    protected const double EyesOpen = 0.8, BodyFrom = 2.95;

    /// <summary>눈꺼풀이 열린 정도(0~1). 깜빡임 포함.</summary>
    private double Open
    {
        get
        {
            if (T < EyesOpen) return 0;
            double open = EaseOut(Seg(T, EyesOpen, EyesOpen + 0.12));
            foreach (var at in new[] { 1.6, 2.72, 2.86 })
            {
                double b = Seg(T, at, at + 0.06) - Seg(T, at + 0.06, at + 0.13);
                open *= 1 - b;
            }
            return open;
        }
    }

    /// <summary>두리번: 왼쪽 보고, 오른쪽 보고, 가운데.</summary>
    private double Look =>
        -2.6 * (EaseInOut(Seg(T, 1.95, 2.1)) - EaseInOut(Seg(T, 2.3, 2.45))) + 2.6 * (EaseInOut(Seg(T, 2.3, 2.45)) - EaseInOut(Seg(T, 2.6, 2.7)));

    /// <summary>몸이 다 켜지면 진짜 눈(관 그림)이 보이니 따로 그린 눈은 사라진다. 몸이 켜지는 동안에는 눈이 계속 빛난다.</summary>
    protected double EyeGlow => Open * (1 - Seg(T, IgniteAt - 0.05, IgniteAt + 0.25));

    protected Point EyesCenter
    {
        get
        {
            var e = CatOutline.Eyes;
            return EyeAt(Box, new Point(e.Average(p => p.X), e.Average(p => p.Y)));
        }
    }

    protected override IEnumerable<(Point P, double Power, double Radius)> Lights()
    {
        if (EyeGlow > 0 && CatOutline.Eyes.Length > 0) yield return (EyesCenter, 0.45 * EyeGlow, 95);
        if (T >= BodyFrom) yield return (Box.Center, Lit * Surge, 230);
    }

    protected override void DrawCat(DrawingContext ctx, Rect box)
    {
        if (T < BodyFrom) return; // 몸은 아직 깜깜
        DrawBody(ctx, box);
    }

    /// <summary>BodyFrom부터 그리는 몸. 기본은 지금 밝기 그대로.</summary>
    protected virtual void DrawBody(DrawingContext ctx, Rect box) => NeonCat(ctx, box, Phase, Lit);

    protected override void DrawFront(DrawingContext ctx)
    {
        double g = EyeGlow;
        if (g <= 0.01) return;
        var box = Box;
        double open = Open;
        foreach (var e in CatOutline.Eyes)
        {
            var c = EyeAt(box, e) + new Point(Look, 0);
            Bloom(ctx, c, 30, 30, Neon, 0.6 * g);
            Bloom(ctx, c, 8, 8, Mix(Neon, White, 0.6), 0.8 * g);
            double ry = Math.Max(0.4, 3.8 * open);
            using (ctx.PushOpacity(g))
                ctx.DrawEllipse(new ImmutableSolidColorBrush(Mix(Neon, White, 0.75)), null, c, 3.8, ry);
        }
    }
}

// B1(지지직 한 번에)은 골라서 앱으로 옮겼다: src/Woodada/Sprites/Skins/NeonReveal.cs

/// <summary>
/// B2. 여러 토막으로 된 진짜 네온 간판처럼, 몸이 한 토막씩 딸깍딸깍 켜진다. 순서는 머리 → 앞발 → 귀 → 등 → 뒷다리 → 꼬리.
/// 토막은 몸 가운데를 중심으로 한 부채꼴로 나눈다. 다 켜지면 한 번 다 같이 깜빡하고 번쩍.
/// </summary>
internal sealed class EyesPiecesReveal : EyesFirstBase
{
    public const string Label = "B2. 관 하나씩";
    public const string About = "머리, 앞발, 귀… 네온관이 한 토막씩 딸깍딸깍 켜져요. 약 5.0초";

    /// <summary>(시작 각도, 끝 각도, 켜지는 때). 각도는 화면 기준(0=오른쪽, 90=아래).</summary>
    private static readonly (double From, double To, double At)[] Pieces =
    {
        (-50, 10, 3.05), (10, 70, 3.3), (-110, -50, 3.5), (-170, -110, 3.68), (70, 130, 3.83), (130, 190, 3.96),
    };
    private const double AllDip = 4.08;

    private readonly bool[] _sparked = new bool[Pieces.Length];

    protected override double IgniteAt => 4.15;
    protected override void ResetIntro() => Array.Clear(_sparked);

    /// <summary>토막 하나의 밝기: 딸깍(켜짐) → 잠깐 꺼짐 → 켜짐. 다 켜진 뒤 다 같이 한 번 깜빡.</summary>
    private double PieceLit(double at)
    {
        if (T < at) return 0;
        double v = T < at + 0.04 ? 0.9 : T < at + 0.09 ? 0.12 : 1;
        if (T >= AllDip && T < AllDip + 0.05) v = 0.2;
        return v;
    }

    protected override double IntroLit()
    {
        double sum = 0;
        foreach (var p in Pieces) sum += PieceLit(p.At);
        return sum / Pieces.Length;
    }

    protected override void IntroUpdate(double dt)
    {
        var box = Box;
        for (int i = 0; i < Pieces.Length; i++)
        {
            var (from, to, at) = Pieces[i];
            if (T < at || _sparked[i]) continue;
            _sparked[i] = true;
            // 그 토막 가운데 각도의 테두리에서 불똥
            int bin = (((int)Math.Round((from + to) / 2)) % 360 + 360) % 360;
            var e = CatOutline.Edge[bin];
            double x = box.X + e.X * box.Width, y = box.Y + e.Y * box.Height;
            for (int k = 0; k < 9; k++)
                AddSpark(x, y, 70 + Rng.NextDouble() * 150, (from + to) / 2 * Math.PI / 180 + (Rng.NextDouble() - 0.5) * 1.6,
                    0.3 + Rng.NextDouble() * 0.3);
            AddGlint(x, y, 11, 0.3);
        }
    }

    protected override void DrawBody(DrawingContext ctx, Rect box)
    {
        if (T >= IgniteAt)
        {
            NeonCat(ctx, box, Phase, Lit);
            return;
        }
        // 꺼진 유리관이 어둠 속에서 살짝 드러나고, 켜진 토막만 빛난다.
        using (ctx.PushOpacity(Seg(T, BodyFrom, BodyFrom + 0.3)))
            NeonCat(ctx, box, Phase, 0);
        var c = new Point(box.X + CatOutline.Centroid.X * box.Width, box.Y + CatOutline.Centroid.Y * box.Height);
        foreach (var (from, to, at) in Pieces)
        {
            double lit = PieceLit(at);
            if (lit <= 0.01) continue;
            // 딱 잘라 내면 번진 빛이 직선으로 잘려 쐐기처럼 보여서, 경계를 각도 방향으로 부드럽게 흐린다.
            var maskRect = new Rect(c.X - 400, c.Y - 400, 800, 800);
            using (ctx.PushOpacityMask(SectorMask(from, to), maskRect))
                NeonCat(ctx, box, Phase, lit);
        }
    }

    /// <summary>
    /// 부채꼴 모양 마스크(가운데 기준). 각도는 화면 기준(0=오른쪽)이고, 원뿔 그라데이션은 위(12시)에서 시작하니 90을 더한다.
    /// 경계 양쪽 Feather도만큼 서서히 사라진다.
    /// </summary>
    private static IBrush SectorMask(double fromDeg, double toDeg)
    {
        const double feather = 9;
        static double Off(double deg) => Math.Clamp((((deg + 90) % 360 + 360) % 360) / 360, 0, 1);
        double a0 = Off(fromDeg), a1 = Off(toDeg);
        if (a1 <= a0) a1 += 1; // 12시를 넘는 토막은 없지만 혹시 몰라 끝을 넘긴다
        double f = feather / 360;
        var stops = new GradientStops
        {
            new GradientStop(Colors.Transparent, 0),
            new GradientStop(Colors.Transparent, Math.Clamp(a0 - f, 0, 1)),
            new GradientStop(Colors.White, Math.Clamp(a0 + f, 0, 1)),
            new GradientStop(Colors.White, Math.Clamp(a1 - f, 0, 1)),
            new GradientStop(Colors.Transparent, Math.Clamp(a1 + f, 0, 1)),
            new GradientStop(Colors.Transparent, 1),
        };
        return new ConicGradientBrush { Center = RelativePoint.Center, Angle = 0, GradientStops = stops };
    }
}

/// <summary>
/// B3. 어둠 속에서 몸이 은은하게 스르륵 차오른다(숨 들이쉬듯). 다 차기 직전 잠깐 멈칫 어두워졌다가
/// 번쩍! 하고 한 번에 켜진다. 빛 고리가 퍼지고 화면이 살짝 흔들린다.
/// </summary>
internal sealed class EyesSwellReveal : EyesFirstBase
{
    public const string Label = "B3. 차오르다 번쩍";
    public const string About = "몸이 은은하게 차오르다 잠깐 멈칫, 번쩍! 하고 켜져요. 약 4.8초";

    private const double SwellTo = 3.55, PopAt = 3.85;

    protected override double IgniteAt => PopAt;
    protected override double IgniteShake => 4;

    protected override double IntroLit()
    {
        if (T < SwellTo) return 0.4 * EaseInOut(Seg(T, BodyFrom, SwellTo));
        return 0.4 - 0.33 * EaseOut(Seg(T, SwellTo, SwellTo + 0.15)); // 멈칫
    }

    protected override void DrawBody(DrawingContext ctx, Rect box)
    {
        using (ctx.PushOpacity(Seg(T, BodyFrom, BodyFrom + 0.4)))
            NeonCat(ctx, box, Phase, Lit);
    }

    protected override void OnIgnite()
    {
        var box = Box;
        GlintBurst(box, 16, 0.25);
        var c = box.Center;
        for (int i = 0; i < 34; i++)
            AddSpark(c.X, c.Y, 220 + Rng.NextDouble() * 240, Rng.NextDouble() * Math.PI * 2, 0.4 + Rng.NextDouble() * 0.4, 200);
    }

    protected override void DrawBehind(DrawingContext ctx)
    {
        if (T < IgniteAt) return;
        var c = Box.Center;
        double f = Math.Exp(-(T - IgniteAt) * 4);
        Bloom(ctx, c, 400, 320, Mix(Neon, White, 0.6), 0.32 * f);
        Shockwave(ctx, c, Seg(T, IgniteAt, IgniteAt + 0.9), 430);
    }
}

// ═══════════════════════════════ C. 충전 ═══════════════════════════════

/// <summary>
/// 먼지가 고양이 쪽으로 빨려 들어가고, 빛 고리가 안으로 조여 오며, 관이 점점 잦게 번쩍인다. 몸도 웅웅 떨린다.
/// 다 모이면 한순간 깜깜하게 숨을 멈췄다가 쾅: 번쩍, 빛 고리가 밖으로 터지고, 먼지가 사방으로 날아가고, 화면이 흔들린다.
/// </summary>
internal sealed class ChargeReveal : SignScene
{
    public const string Label = "C. 충전";
    public const string About = "먼지가 빨려 들고 빛이 모이다가… 쾅! 하고 켜져요. 약 4.9초";

    private const double ChargeFrom = 0.4, ChargeTo = 3.3;
    private static readonly (double, double)[] Strike = { (0, 0), (3.72, 0.7), (3.77, 0), (3.83, 0.9), (3.87, 0.15) };

    protected override double IgniteAt => 3.95;
    protected override double IgniteShake => 7;

    private double Charge => Seg(T, ChargeFrom, ChargeTo);

    protected override double IntroLit()
    {
        if (T < ChargeTo)
        {
            double c = Charge;
            double slot = Math.Floor(T * 22);
            bool on = Hash(slot) < 0.03 + 0.55 * c * c;
            return on ? 0.15 + 0.65 * c : 0.05 * c;
        }
        return Script(Strike, T);
    }

    protected override IEnumerable<(Point P, double Power, double Radius)> Lights()
    {
        var box = Box;
        double glow = T < ChargeTo ? 0.35 * Charge * Charge : 0;
        yield return (box.Center, Math.Max(Lit * Surge, glow), 230);
    }

    protected override void IntroUpdate(double dt)
    {
        var c = Box.Center;
        if (T > ChargeFrom && T < ChargeTo)
        {
            double k = Charge;
            foreach (var m in Motes)
            {
                double dx = c.X - m.X, dy = c.Y - m.Y, d = Math.Sqrt(dx * dx + dy * dy);
                if (d < 24)
                {
                    // 빨려 들어간 먼지는 멀리서 다시 나온다.
                    double a = Rng.NextDouble() * Math.PI * 2, r = 300 + Rng.NextDouble() * 120;
                    m.X = c.X + Math.Cos(a) * r;
                    m.Y = c.Y + Math.Sin(a) * r * 0.9;
                    m.Vx = m.BaseVx;
                    m.Vy = m.BaseVy;
                    continue;
                }
                double acc = 40 + 1400 * k * k;
                m.Vx += dx / d * acc * dt;
                m.Vy += dy / d * acc * dt;
            }
            Shake = 1.4 * k * k; // 웅웅
            if (Rng.NextDouble() < dt * 14 * k)
            {
                var b = Box;
                AddSpark(b.X + b.Width * Rng.NextDouble(), b.Y + b.Height * (0.2 + 0.6 * Rng.NextDouble()),
                    30 + Rng.NextDouble() * 60, Rng.NextDouble() * Math.PI * 2, 0.2 + Rng.NextDouble() * 0.2, 0);
            }
        }
    }

    protected override void OnIgnite()
    {
        var box = Box;
        var c = box.Center;
        GlintBurst(box, 16, 0.25);
        for (int i = 0; i < 44; i++)
            AddSpark(c.X, c.Y, 240 + Rng.NextDouble() * 280, Rng.NextDouble() * Math.PI * 2, 0.45 + Rng.NextDouble() * 0.4, 200);
        foreach (var m in Motes)
        {
            double dx = m.X - c.X, dy = m.Y - c.Y, d = Math.Max(10, Math.Sqrt(dx * dx + dy * dy));
            double push = 900 * Math.Exp(-d / 260);
            m.Vx += dx / d * push;
            m.Vy += dy / d * push;
        }
    }

    protected override void DrawBehind(DrawingContext ctx)
    {
        var c = Box.Center;
        if (T > ChargeFrom && T < ChargeTo)
        {
            // 안으로 조여 오는 고리. 충전될수록 빠르고 진하다.
            double k = Charge;
            double speed = 0.8 + 2.4 * k;
            for (int i = 0; i < 3; i++)
            {
                double u = Frac(T * speed + i / 3.0);
                double r = 40 + 300 * (1 - u);
                double a = 0.35 * k * Math.Sin(Math.PI * u);
                ctx.DrawEllipse(null, Pen(WithAlpha(Neon, a * 0.3), 8), c, r, r * 0.9);
                ctx.DrawEllipse(null, Pen(WithAlpha(Neon, a), 1.2), c, r, r * 0.9);
            }
            Bloom(ctx, c, 140, 120, Neon, 0.12 * k * k);
        }
        if (T >= IgniteAt)
        {
            double f = Math.Exp(-(T - IgniteAt) * 4);
            Bloom(ctx, c, 420, 340, Mix(Neon, White, 0.6), 0.35 * f);
            Shockwave(ctx, c, Seg(T, IgniteAt, IgniteAt + 0.9), 430);
            Shockwave(ctx, c, Seg(T, IgniteAt + 0.12, IgniteAt + 1.1), 330, strength: 0.6);
        }
    }
}

// ═══════════════════════════════ D. 전선 타고 ═══════════════════════════════

/// <summary>
/// 벽을 타고 내려온 전선과 바닥의 작은 변압기. 빨간 불이 깜빡이다 딸깍, 불꽃 하나가 전선을 타고 내려와
/// 변압기에 닿으면 초록 불이 켜지고, 그 전기로 간판이 지지직 켜진다.
/// </summary>
internal sealed class PowerLineReveal : SignScene
{
    public const string Label = "D. 전선 타고";
    public const string About = "전선을 타고 전기가 내려와 간판에 불이 들어와요. 약 4.3초";

    private const double TravelFrom = 0.9, TravelTo = 2.0;
    private static readonly Point P0 = new(-10, 120), P1 = new(150, 470), P2 = new(214, 372);
    private static readonly Rect Transformer = new(202, 372, 26, 28);

    private static readonly (double, double)[] Boot =
    {
        (0, 0), (2.15, 0.9), (2.2, 0), (2.4, 1), (2.45, 0.08), (2.65, 0.55), (2.7, 0), (2.92, 1), (3.0, 0.2),
        (3.08, 1), (3.14, 0.45), (3.3, 1),
    };

    private bool _arrived;

    protected override double IgniteAt => 3.3;
    protected override double IntroLit() => Script(Boot, T);
    protected override void ResetIntro() => _arrived = false;

    private static Point Bezier(double s) => new(
        (1 - s) * (1 - s) * P0.X + 2 * (1 - s) * s * P1.X + s * s * P2.X,
        (1 - s) * (1 - s) * P0.Y + 2 * (1 - s) * s * P1.Y + s * s * P2.Y);

    private double Travel => EaseInOut(Seg(T, TravelFrom, TravelTo));
    private bool Traveling => T > TravelFrom && T < TravelTo;

    protected override IEnumerable<(Point P, double Power, double Radius)> Lights()
    {
        if (Traveling) yield return (Bezier(Travel), 0.75, 110);
        if (T >= TravelTo) yield return (Transformer.Center, 0.25 * Math.Exp(-(T - TravelTo) * 2), 120);
        yield return (Box.Center, Lit * Surge, 230);
    }

    protected override void IntroUpdate(double dt)
    {
        if (Traveling && Rng.NextDouble() < dt * 45)
        {
            var h = Bezier(Travel);
            AddSpark(h.X, h.Y, 40 + Rng.NextDouble() * 110, Rng.NextDouble() * Math.PI * 2, 0.25 + Rng.NextDouble() * 0.3, 380);
        }
        if (!_arrived && T >= TravelTo)
        {
            _arrived = true;
            var c = Transformer.Center;
            for (int i = 0; i < 22; i++)
                AddSpark(c.X, Transformer.Y, 90 + Rng.NextDouble() * 200, -Math.PI / 2 + (Rng.NextDouble() - 0.5) * 2.6, 0.35 + Rng.NextDouble() * 0.35, 420);
            AddGlint(c.X, Transformer.Y - 4, 16, 0.4);
        }
        if (T >= TravelTo) Shake = 2.2 * Math.Exp(-(T - TravelTo) * 9);
    }

    protected override void DrawBehind(DrawingContext ctx)
    {
        // 전선: 늘 어둡게 보이고, 불꽃이 지나간 뒤로 잠깐 빛이 남는다.
        var cable = new StreamGeometry();
        using (var g = cable.Open())
        {
            g.BeginFigure(P0, false);
            g.QuadraticBezierTo(P1, P2);
            g.EndFigure(false);
        }
        ctx.DrawGeometry(null, Pen(Color.FromRgb(0x05, 0x06, 0x0A), 5), cable);
        ctx.DrawGeometry(null, Pen(WithAlpha(Color.FromRgb(0x3A, 0x42, 0x55), 0.55 + 0.4 * Lit), 1.2), cable);
        if (T > TravelFrom && T < TravelTo + 0.4)
        {
            double head = Travel, fade = 1 - Seg(T, TravelTo, TravelTo + 0.4);
            for (int i = 0; i < 24; i++)
            {
                double s0 = head - 0.24 * i / 24, s1 = head - 0.24 * (i + 1) / 24;
                if (s1 < 0) break;
                double a = (1 - i / 24.0) * fade;
                ctx.DrawLine(Pen(WithAlpha(Neon, 0.12 * a), 7), Bezier(s1), Bezier(s0));
                ctx.DrawLine(Pen(WithAlpha(Mix(Neon, White, 0.5), 0.8 * a), 1.6), Bezier(s1), Bezier(s0));
            }
        }
        // 변압기에서 간판 꼬리로 가는 짧은 선
        var tail = new Point(Box.X + Box.Width * 0.12, FloorY - 6);
        ctx.DrawLine(Pen(Color.FromRgb(0x05, 0x06, 0x0A), 4), new Point(Transformer.Right, Transformer.Y + 16), tail);
        ctx.DrawLine(Pen(WithAlpha(Color.FromRgb(0x3A, 0x42, 0x55), 0.6), 1), new Point(Transformer.Right, Transformer.Y + 16), tail);

        // 변압기
        ctx.DrawRectangle(new ImmutableSolidColorBrush(Color.FromRgb(0x14, 0x17, 0x20)),
            Pen(WithAlpha(Color.FromRgb(0x4A, 0x52, 0x66), 0.8), 1), Transformer, 3, 3);
        ctx.DrawLine(Pen(WithAlpha(Color.FromRgb(0x4A, 0x52, 0x66), 0.6), 1), new Point(Transformer.X + 5, Transformer.Y + 19), new Point(Transformer.Right - 5, Transformer.Y + 19));
        ctx.DrawLine(Pen(WithAlpha(Color.FromRgb(0x4A, 0x52, 0x66), 0.6), 1), new Point(Transformer.X + 5, Transformer.Y + 23), new Point(Transformer.Right - 5, Transformer.Y + 23));
        // 불: 기다리는 동안 빨강 깜빡, 전기가 닿으면 초록
        var led = new Point(Transformer.Center.X, Transformer.Y + 8);
        bool green = T >= TravelTo;
        double on = green ? 1 : (Frac(T / 0.45) < 0.5 ? 1 : 0.25);
        var col = green ? Color.FromRgb(0x5D, 0xFF, 0x9A) : Color.FromRgb(0xFF, 0x4D, 0x5E);
        Bloom(ctx, led, 14, 14, col, 0.6 * on);
        ctx.DrawEllipse(new ImmutableSolidColorBrush(WithAlpha(Mix(col, White, 0.4), on)), null, led, 2.2, 2.2);
    }

    protected override void DrawFront(DrawingContext ctx)
    {
        if (!Traveling) return;
        var h = Bezier(Travel);
        Bloom(ctx, h, 30, 30, Mix(Neon, White, 0.5), 0.9);
        ctx.DrawEllipse(new ImmutableSolidColorBrush(Colors.White), null, h, 3, 3);
    }
}

// ═══════════════════════════════ E. 두근두근 ═══════════════════════════════

/// <summary>
/// 어두운 간판이 심장처럼 두근(쿵쿵)거린다. 박동마다 더 세지고 빨라지며, 빛 고리가 퍼지고 먼지가 밀려난다.
/// 마지막 박동 뒤 숨을 멈춘 듯 깜깜하다가, 지직 하고 다 켜지며 쿵.
/// </summary>
internal sealed class HeartbeatReveal : SignScene
{
    public const string Label = "E. 두근두근";
    public const string About = "간판이 심장처럼 쿵쿵 뛰다가 마지막에 확 켜져요. 약 4.8초";

    private static readonly (double At, double Amp)[] Beats = { (0.7, 0.25), (1.55, 0.42), (2.3, 0.62), (2.95, 0.85) };
    private static readonly (double, double)[] Strike = { (0, 0), (3.62, 0.8), (3.67, 0), (3.73, 1), (3.78, 0.3) };
    private readonly HashSet<int> _beaten = new();

    protected override double IgniteAt => 3.85;
    protected override double IgniteShake => 6;
    protected override void ResetIntro() => _beaten.Clear();

    protected override double IntroLit()
    {
        if (T >= 3.6) return Script(Strike, T);
        double v = 0;
        foreach (var (at, amp) in Beats)
        {
            if (T >= at) v += amp * Math.Exp(-(T - at) * 10);                // 쿵
            if (T >= at + 0.19) v += 0.7 * amp * Math.Exp(-(T - at - 0.19) * 10); // 쿵
        }
        return Math.Min(1, v);
    }

    protected override void IntroUpdate(double dt)
    {
        var c = Box.Center;
        for (int i = 0; i < Beats.Length; i++)
        {
            var (at, amp) = Beats[i];
            if (T < at || !_beaten.Add(i)) continue;
            foreach (var m in Motes)
            {
                double dx = m.X - c.X, dy = m.Y - c.Y, d = Math.Max(10, Math.Sqrt(dx * dx + dy * dy));
                double push = 260 * amp * Math.Exp(-d / 220);
                m.Vx += dx / d * push;
                m.Vy += dy / d * push;
            }
        }
        foreach (var (at, amp) in Beats)
            if (T >= at) Shake = Math.Max(Shake, 2.2 * amp * Math.Exp(-(T - at) * 12));
    }

    protected override void DrawBehind(DrawingContext ctx)
    {
        var c = Box.Center;
        foreach (var (at, amp) in Beats)
            Shockwave(ctx, c, Seg(T, at, at + 0.9), 220 + 160 * amp, strength: 0.55 * amp);
        if (T >= IgniteAt)
        {
            double f = Math.Exp(-(T - IgniteAt) * 4);
            Bloom(ctx, c, 400, 320, Mix(Neon, White, 0.6), 0.3 * f);
            Shockwave(ctx, c, Seg(T, IgniteAt, IgniteAt + 0.9), 430);
        }
    }

    protected override void OnIgnite()
    {
        var box = Box;
        GlintBurst(box, 16, 0.25);
        var c = box.Center;
        for (int i = 0; i < 30; i++)
            AddSpark(c.X, c.Y, 220 + Rng.NextDouble() * 240, Rng.NextDouble() * Math.PI * 2, 0.4 + Rng.NextDouble() * 0.4, 200);
    }
}
