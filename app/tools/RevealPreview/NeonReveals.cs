// Copyright (c) 2026 Hyuntae Jeong. All rights reserved.
// 이 파일은 Woodada 스페셜 스킨 디자인으로, MIT License 적용 대상이 아닙니다. 사용 조건은 app/src/Woodada/Sprites/Skins/LICENSE를 보세요.
// This file is a Woodada special skin design and is NOT covered by the MIT License. See app/src/Woodada/Sprites/Skins/LICENSE.

using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.Imaging;
using Woodada.Sprites;

using Woodada.UI;

namespace RevealPreview;

// ═══════════════════════════════ ② 네온 그리기 ═══════════════════════════════

/// <summary>
/// 꺼진 유리관만 보이는 고양이 테두리를 빛 한 점이 시계 방향으로 따라가며 네온관을 켠다. 지나간 자리에서 불똥이 튄다.
/// 한 바퀴를 다 돌면 번쩍 + 빛 고리가 퍼지고, 제자리 달리기를 시작한다.
/// </summary>
internal sealed class TraceReveal : NeonCandidate
{
    public const string Label = "② 네온 그리기";
    public const string About = "빛 한 점이 몸 테두리를 따라 네온을 그려요";

    private const double CatH = 140, FloorY = 400, Cx = DesignWidth / 2;
    private const double TraceFrom = 0.45, TraceTo = 2.2, RunAt = 2.6;

    private double _phase, _sparkDebt;
    private bool _done;

    protected override double CtaAt => 2.9;

    protected override void Reset()
    {
        _phase = CatOutline.Phase;
        _sparkDebt = 0;
        _done = false;
    }

    private double Sweep => 360 * EaseInOut(Seg(T, TraceFrom, TraceTo));

    private Point Head(Rect box)
    {
        var c = CatOutline.Centroid;
        double screenAngle = -90 + Sweep;
        int bin = (((int)Math.Round(screenAngle)) % 360 + 360) % 360;
        var e = CatOutline.Edge[bin];
        _ = c;
        return new Point(box.X + e.X * box.Width, box.Y + e.Y * box.Height);
    }

    protected override void Update(double dt)
    {
        var box = CatBox(Cx, FloorY, CatH);
        if (T > TraceFrom && T < TraceTo)
        {
            var h = Head(box);
            _sparkDebt += dt * 70;
            while (_sparkDebt >= 1)
            {
                _sparkDebt -= 1;
                AddSpark(h.X, h.Y, 40 + Rng.NextDouble() * 150, Rng.NextDouble() * Math.PI * 2, 0.25 + Rng.NextDouble() * 0.35, 320);
            }
            if (Rng.NextDouble() < dt * 6) AddGlint(h.X, h.Y, 10 + Rng.NextDouble() * 6, 0.35);
        }
        if (!_done && T >= TraceTo)
        {
            _done = true;
            GlintBurst(box, 14, 0.25);
            var c = Center(box);
            for (int i = 0; i < 40; i++)
                AddSpark(c.X, c.Y, 220 + Rng.NextDouble() * 260, Rng.NextDouble() * Math.PI * 2, 0.4 + Rng.NextDouble() * 0.4, 200);
        }
        if (T > RunAt) _phase += dt * 2.3 * Seg(T, RunAt, RunAt + 0.5);
    }

    private static Point Center(Rect box) =>
        new(box.X + CatOutline.Centroid.X * box.Width, box.Y + CatOutline.Centroid.Y * box.Height);

    protected override void DrawScene(DrawingContext ctx)
    {
        Background(ctx, Color.FromRgb(0x04, 0x06, 0x0D), Color.FromRgb(0x09, 0x0D, 0x1A));
        var box = CatBox(Cx, FloorY, CatH);
        var c = Center(box);
        bool tracing = T > TraceFrom && T < TraceTo;
        var head = Head(box);
        double after = _done ? 1 : 0;
        double flash = _done ? Math.Exp(-(T - TraceTo) * 4) : 0;

        // 빛: 그리는 중에는 머리 점, 다 그린 뒤에는 고양이 전체
        double litPart = Sweep / 360;
        Bloom(ctx, c, 290, 230, Neon, 0.05 + 0.08 * litPart + 0.12 * flash);
        if (tracing) Bloom(ctx, head, 90, 90, Neon, 0.22);
        DrawMotes(ctx, tracing ? head : c, tracing ? 0.8 : 0.85 * after, tracing ? 120 : 220, 0.7);

        // 빛 고리
        if (_done)
        {
            double p = Seg(T, TraceTo, TraceTo + 0.9);
            double r = 40 + 430 * EaseOut(p);
            double a = 1 - p;
            foreach (var (w, al) in new[] { (16.0, 0.05), (8.0, 0.1), (3.0, 0.35) })
                ctx.DrawEllipse(null, Pen(WithAlpha(Neon, al * a), w), c, r, r * 0.92);
            ctx.DrawEllipse(null, Pen(WithAlpha(Mix(Neon, White, 0.6), a), 1.4), c, r, r * 0.92);
        }

        // 바닥 줄
        double half = 210 * EaseOut(Seg(T, TraceTo + 0.1, TraceTo + 0.6));
        if (half > 1) GlowLine(ctx, new Point(Cx - half, FloorY + 8), new Point(Cx + half, FloorY + 8), Neon, 0.85);

        // 꺼진 유리관 + 지나간 만큼 켜진 관
        NeonCat(ctx, box, _phase, 0);
        if (Sweep >= 359.5) NeonCat(ctx, box, _phase, 1 - 0.05 * Hash(Math.Floor(T * 40)));
        else if (Sweep > 0.5)
            using (ctx.PushGeometryClip(Pie(c, -90, Sweep, 500)))
                NeonCat(ctx, box, _phase, 1);

        if (tracing)
        {
            Bloom(ctx, head, 22, 22, Mix(Neon, White, 0.5), 0.9);
            ctx.DrawEllipse(new ImmutableSolidColorBrush(Colors.White), null, head, 2.6, 2.6);
        }
        DrawSparks(ctx);
        DrawGlints(ctx);
        if (flash > 0.01) Bloom(ctx, c, 380, 320, Mix(Neon, White, 0.6), 0.32 * flash);
        Vignette(ctx);
    }

    private static Geometry Pie(Point c, double startDeg, double sweepDeg, double r)
    {
        static Point At(Point c, double deg, double r) => new(c.X + r * Math.Cos(deg * Math.PI / 180), c.Y + r * Math.Sin(deg * Math.PI / 180));
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(c, true);
            ctx.LineTo(At(c, startDeg, r));
            ctx.ArcTo(At(c, startDeg + sweepDeg, r), new Size(r, r), 0, sweepDeg > 180, SweepDirection.Clockwise);
            ctx.EndFigure(true);
        }
        return g;
    }
}

// ═══════════════════════════════ ③ 달려오기 ═══════════════════════════════

/// <summary>
/// 밤거리. 젖은 바닥에 비친 그림자와 원근 격자, 뒤로는 번진 불빛. 고양이가 빛 꼬리를 끌며 왼쪽에서 달려와
/// 가운데서 멈추고, 지지직 한 번 깜빡인 뒤 쿵 하고 바닥에 빛 고리가 퍼진다.
/// </summary>
internal sealed class RunInReveal : NeonCandidate
{
    public const string Label = "③ 달려오기";
    public const string About = "밤거리 바닥 위로 빛 꼬리를 끌며 달려와요";

    private const double CatH = 128, FloorY = 400, Cx = DesignWidth / 2;
    private const double RunFrom = 0.3, Arrive = 1.45, SurgeAt = 1.75;
    private static readonly Color Magenta = Color.FromRgb(0xFF, 0x4F, 0xD8);
    private static readonly Color Violet = Color.FromRgb(0x8B, 0x6C, 0xFF);

    private static readonly (double, double)[] Stutter = { (0, 1), (Arrive, 0.15), (1.5, 1), (1.57, 0.1), (1.66, 0.8), (SurgeAt, 1) };

    private readonly List<(double X, double Phase, double Born)> _trail = new();
    private readonly List<(double X, double Y, double R, double Vx, Color C, double A)> _bokeh = new();
    private double _x, _phase, _speed, _trailClock, _lit;
    private bool _surged;

    protected override double CtaAt => 2.3;

    protected override void Reset()
    {
        _trail.Clear();
        _bokeh.Clear();
        _x = X(0);
        _phase = 0;
        _speed = 0;
        _trailClock = 0;
        _lit = 1;
        _surged = false;
        var colors = new[] { Neon, Magenta, Violet, Neon, Magenta };
        for (int i = 0; i < 16; i++)
            _bokeh.Add((Rng.NextDouble() * DesignWidth, 40 + Rng.NextDouble() * 300, 18 + Rng.NextDouble() * 50,
                (Rng.NextDouble() - 0.5) * 6, colors[i % colors.Length], 0.05 + Rng.NextDouble() * 0.09));
    }

    private static double X(double t) => -150 + (Cx + 150) * EaseOut(Seg(t, RunFrom, Arrive));

    protected override void Update(double dt)
    {
        double nx = X(T);
        _speed = dt > 0 ? (nx - _x) / dt : 0;
        _x = nx;
        // 빠를수록 다리가 빨리 돈다. 멈춘 뒤에는 제자리 달리기 속도.
        double gait = T < Arrive ? 1.6 + _speed / 70 : 2.3 * Seg(T, SurgeAt, SurgeAt + 0.4);
        _phase += dt * gait;
        _lit = Script(Stutter, T) * (1 - 0.06 * Hash(Math.Floor(T * 40)));

        _trailClock += dt;
        if (_trailClock > 0.03)
        {
            _trailClock = 0;
            if (_speed > 40) _trail.Add((_x, _phase, T));
        }
        _trail.RemoveAll(p => T - p.Born > 0.3);

        if (!_surged && T >= SurgeAt)
        {
            _surged = true;
            var box = CatBox(Cx, FloorY, CatH);
            GlintBurst(box, 12, 0.2);
            for (int i = 0; i < 26; i++)
                AddSpark(Cx + (Rng.NextDouble() - 0.5) * box.Width, FloorY, 120 + Rng.NextDouble() * 220,
                    -Math.PI / 2 + (Rng.NextDouble() - 0.5) * 2.2, 0.4 + Rng.NextDouble() * 0.35, 420);
        }
    }

    protected override void DrawScene(DrawingContext ctx)
    {
        double fadeIn = Seg(T, 0, 0.35);
        using var _ = ctx.PushOpacity(fadeIn);

        Background(ctx, Color.FromRgb(0x08, 0x07, 0x14), Color.FromRgb(0x10, 0x0D, 0x24));
        foreach (var b in _bokeh)
        {
            double x = b.X + b.Vx * T;
            var brush = new RadialGradientBrush
            {
                GradientStops =
                {
                    new GradientStop(WithAlpha(b.C, b.A), 0), new GradientStop(WithAlpha(b.C, b.A * 0.8), 0.65),
                    new GradientStop(WithAlpha(b.C, 0), 1),
                },
            };
            ctx.DrawEllipse(brush, null, new Point(x, b.Y), b.R, b.R);
        }

        var box = CatBox(_x, FloorY, CatH);
        double surge = T >= SurgeAt ? 1 + 0.8 * Math.Exp(-(T - SurgeAt) * 3.5) : 1;
        double light = _lit * surge;

        // 바닥
        var floor = new Rect(0, FloorY, DesignWidth, DesignHeight - FloorY);
        ctx.FillRectangle(new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.FromRgb(0x0E, 0x0C, 0x20), 0), new GradientStop(Color.FromRgb(0x05, 0x05, 0x0B), 1) },
        }, floor);
        DrawGrid(ctx, light);

        // 젖은 바닥에 비친 모습
        // 비친 모습은 바닥에서 멀어질수록 옅어진다(아래 글자와 겹치지 않게).
        var fadeMask = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Colors.White, 0), new GradientStop(Colors.Transparent, 1) },
        };
        using (ctx.PushClip(floor))
        using (ctx.PushOpacityMask(fadeMask, new Rect(0, FloorY, DesignWidth, 120)))
        using (ctx.PushTransform(new Matrix(1, 0, 0, -1, 0, 2 * FloorY)))
        using (ctx.PushOpacity(0.3))
        {
            Bloom(ctx, box.Center, 200, 120, Neon, 0.12 * light);
            DrawRunner(ctx, box);
        }
        // 지평선 빛
        GlowLine(ctx, new Point(0, FloorY + 1), new Point(DesignWidth, FloorY + 1), Neon, 0.35 + 0.25 * (surge - 1), 1.2);

        Bloom(ctx, box.Center, 260, 200, Neon, 0.1 * light);
        DrawMotes(ctx, box.Center, 0.7 * light, 180, 0.6);

        // 바닥 빛 고리
        if (T >= SurgeAt)
        {
            double p = Seg(T, SurgeAt, SurgeAt + 0.9), rx = 40 + 420 * EaseOut(p), a = 1 - p;
            foreach (var (w, al) in new[] { (14.0, 0.06), (6.0, 0.14), (2.0, 0.5) })
                ctx.DrawEllipse(null, Pen(WithAlpha(Neon, al * a), w), new Point(Cx, FloorY + 4), rx, rx * 0.13);
        }

        DrawRunner(ctx, box);
        DrawSparks(ctx);
        DrawGlints(ctx);
        Vignette(ctx, 0.55);
    }

    /// <summary>빛 꼬리(지나온 자리의 네온색 잔상 + 속도선)와 고양이.</summary>
    private void DrawRunner(DrawingContext ctx, Rect box)
    {
        var sprite = SpriteRegistry.Get("cat");
        foreach (var (x, phase, born) in _trail)
        {
            double age = (T - born) / 0.3;
            var b = CatBox(x, FloorY, CatH);
            sprite.DrawSilhouette(ctx, b, new RunnerPose(1, Frac(phase), 0.6), Neon, 0.22 * (1 - age), Scaling);
        }
        double streak = Math.Clamp(_speed / 600, 0, 1);
        if (streak > 0.02)
        {
            double len = 260 * streak, y = box.Y + box.Height * 0.55, h = box.Height * 0.28;
            ctx.FillRectangle(new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
                GradientStops = { new GradientStop(WithAlpha(Neon, 0), 0), new GradientStop(WithAlpha(Neon, 0.28 * streak), 1) },
            }, new Rect(box.X + box.Width * 0.2 - len, y - h / 2, len, h), (float)(h / 2));
        }
        NeonCat(ctx, box, _phase, _lit);
    }

    /// <summary>바닥 원근 격자. 빛이 셀수록 조금 더 보인다.</summary>
    private void DrawGrid(DrawingContext ctx, double light)
    {
        var vp = new Point(Cx, FloorY - 60);
        double a = 0.05 + 0.05 * Math.Min(1, light);
        var pen = Pen(WithAlpha(Violet, a), 1);
        for (int i = -12; i <= 12; i++)
        {
            double bx = Cx + i * 90;
            // 지평선에서 바닥 끝까지
            double t0 = (FloorY - vp.Y) / (DesignHeight - vp.Y);
            var top = new Point(vp.X + (bx - vp.X) * t0, FloorY);
            ctx.DrawLine(pen, top, new Point(bx, DesignHeight));
        }
        for (int k = 1; k < 10; k++)
        {
            double d = k / 9.0;
            double y = FloorY + (DesignHeight - FloorY) * d * d;
            ctx.DrawLine(Pen(WithAlpha(Violet, a * (0.4 + d)), 1), new Point(0, y), new Point(DesignWidth, y));
        }
    }
}
