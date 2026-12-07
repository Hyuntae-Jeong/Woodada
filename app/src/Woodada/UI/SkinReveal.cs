using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using Woodada.Rewards;
using Woodada.Sprites;

namespace Woodada.UI;

/// <summary>
/// 새 스페셜 스킨 등장 연출 한 편. 새 스킨이 나온 뒤 설정 창을 처음 열 때 창 전체를 덮고 한 번 나온다(SettingsWindow.MaybeShowReveal).
/// 장면은 스킨마다 따로 디자인한다(SkinReveals.Create). 이 클래스는 공통 부분: 시간 흐름, 떠다니는 먼지, 반짝임·불꽃,
/// 마지막 글·버튼("새 고양이가 왔어요!" · 생선 · 냥뽑기 보러 가기 · 나중에).
/// 건너뛰기는 없다. 몇 초뿐이라 끝까지 보여 주고, 버튼은 다 나온 뒤에만 눌린다.
/// 장면은 시간 T(초)로 그리고 먼지·불꽃 같은 입자만 Step에서 움직여서, 미리보기 앱(tools/RevealPreview)이 같은 T를 다시 만들어 캡처할 수 있다.
/// 좌표는 700×804(설정 창 기본 크기) 시안 좌표이고, 창이 더 크면 가운데에 놓고 남는 곳은 바탕색으로 채운다.
/// </summary>
internal abstract class SkinReveal : Control
{
    public const double DesignWidth = 700, DesignHeight = 804;

    protected static readonly Color White = Colors.White;
    private static readonly Color DustColor = Color.FromRgb(0xA9, 0xB8, 0xCC);

    // 연출 동안은 부드럽게 60fps, 버튼이 다 나온 뒤(고양이만 달리고 버튼이 숨 쉬는 동안)는 30fps로 줄인다.
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly Stopwatch _clock = new();
    private double _last;
    private double _closeAt = double.NaN;

    protected Random Rng = new(7);
    protected readonly List<Mote> Motes = new();
    protected readonly List<Glint> Glints = new();
    protected readonly List<Spark> Sparks = new();
    /// <summary>논리 단위 1이 장치 픽셀 몇 개인지(창 배율 × 장면 축소).</summary>
    protected double Scaling = 1;

    public double T { get; private set; }
    /// <summary>지금 가진 생선. 버튼 위 생선 막대에 보인다.</summary>
    public long Fish { get; set; }

    /// <summary>버튼이 나오기 시작했다(이때부터 본 것으로 친다). 창을 그 전에 닫으면 다음에 다시 나온다.</summary>
    public event Action? CtaShown;
    /// <summary>큰 버튼("냥뽑기 보러 가기", 한정 스킨은 "한정 판매 보러 가기")을 눌렀다. 덮개는 이어서 사라진다.</summary>
    public event Action? GoToShop;
    /// <summary>다 사라졌다. 이제 떼어 내도 된다.</summary>
    public event Action? Gone;

    /// <summary>글·버튼이 나오기 시작하는 때.</summary>
    protected abstract double CtaAt { get; }
    /// <summary>이 스킨의 대표 빛 색. 버튼·먼지·불꽃·NEW 간판에 쓴다.</summary>
    protected abstract Color Accent { get; }
    /// <summary>창이 시안(700×804)보다 클 때 남는 곳을 채우는 색. 장면 바탕 끝 색과 맞춘다.</summary>
    protected virtual Color Backdrop => Color.FromRgb(0x0B, 0x0E, 0x18);

    // 마지막 글·버튼. 냥뽑기 스킨이 기본이고, 한정 판매 스킨처럼 데려오는 곳이 다르면 바꾼다.
    /// <summary>한 마리 값(생선). 생선 막대가 이만큼을 채운다.</summary>
    protected virtual int Price => RewardCatalog.GachaPrice;
    protected virtual string Headline => Loc.T("새 고양이가 왔어요!", "A new cat is here!");
    protected virtual string Subline => Loc.T("냥뽑기에서 만날 수 있어요", "Meet it in Cat Gacha");
    /// <summary>생선이 넉넉할 때 생선 막대 위 글의 뒷부분.</summary>
    protected virtual string ReadyNote => Loc.T("지금 바로 뽑을 수 있어요!", "You can pull now!");
    protected virtual string PrimaryReady => Loc.T("지금 뽑으러 가기", "Pull now");
    protected virtual string PrimaryGo => Loc.T("냥뽑기 보러 가기", "Go to Cat Gacha");
    private const double CtaFull = 1.2;
    private bool _ctaShown, _gone;

    protected SkinReveal()
    {
        _timer.Tick += (_, _) =>
        {
            double now = _clock.Elapsed.TotalSeconds;
            double dt = Math.Clamp(now - _last, 0, 0.05);
            _last = now;
            Step(dt);
            if (T > CtaAt + CtaFull + 0.5) _timer.Interval = TimeSpan.FromMilliseconds(33);
            InvalidateVisual();
        };
        AttachedToVisualTree += (_, _) =>
        {
            _clock.Restart();
            _last = 0;
            _timer.Start();
        };
        DetachedFromVisualTree += (_, _) => _timer.Stop();
        Restart();
    }

    public void Restart()
    {
        T = 0;
        Rng = new Random(7);
        Motes.Clear();
        Glints.Clear();
        Sparks.Clear();
        _closeAt = double.NaN;
        _ctaShown = _gone = false;
        _timer.Interval = TimeSpan.FromMilliseconds(16);
        IsHitTestVisible = true;
        SpawnMotes(90);
        Reset();
        InvalidateVisual();
    }

    protected abstract void Reset();
    protected abstract void Update(double dt);
    protected abstract void DrawScene(DrawingContext ctx);

    public void Step(double dt)
    {
        T += dt;
        foreach (var m in Motes) m.Step(dt);
        for (int i = Glints.Count - 1; i >= 0; i--)
            if (T - Glints[i].Born > Glints[i].Life) Glints.RemoveAt(i);
        for (int i = Sparks.Count - 1; i >= 0; i--)
        {
            var s = Sparks[i];
            s.Age += dt;
            if (s.Age >= s.Life) { Sparks.RemoveAt(i); continue; }
            double drag = Math.Pow(0.15, dt);
            s.Vx *= drag;
            s.Vy = s.Vy * drag + s.Gravity * dt;
            s.X += s.Vx * dt;
            s.Y += s.Vy * dt;
        }
        Update(dt);
        if (!_ctaShown && T >= CtaAt)
        {
            _ctaShown = true;
            CtaShown?.Invoke();
        }
        if (!double.IsNaN(_closeAt) && T - _closeAt > 0.4)
        {
            IsHitTestVisible = false;
            if (!_gone)
            {
                _gone = true;
                _timer.Stop();
                Gone?.Invoke();
            }
        }
    }

    /// <summary>캡처용: 1/60초씩 t까지 진행한다.</summary>
    public void SkipTo(double t)
    {
        while (T < t) Step(1 / 60.0);
        InvalidateVisual();
    }

    /// <summary>시안 좌표를 컨트롤 좌표로: 비율을 지켜 줄이고 가운데에 놓는다.</summary>
    private (double Scale, double X, double Y) Layout()
    {
        var b = Bounds;
        double s = Math.Min(b.Width / DesignWidth, b.Height / DesignHeight);
        return (s, (b.Width - DesignWidth * s) / 2, (b.Height - DesignHeight * s) / 2);
    }

    private Point ToDesign(Point p)
    {
        var (s, x, y) = Layout();
        return new Point((p.X - x) / s, (p.Y - y) / s);
    }

    public override void Render(DrawingContext ctx)
    {
        var b = Bounds;
        if (b.Width <= 0 || b.Height <= 0) return;
        var (s, ox, oy) = Layout();
        Scaling = (TopLevel.GetTopLevel(this)?.RenderScaling ?? 1) * s;
        double fade = double.IsNaN(_closeAt) ? 1 : 1 - Seg(T, _closeAt, _closeAt + 0.35);
        if (fade <= 0) return;
        using (ctx.PushOpacity(fade))
        using (ctx.PushClip(new Rect(b.Size)))
        {
            ctx.FillRectangle(new ImmutableSolidColorBrush(Backdrop), new Rect(b.Size));
            using (ctx.PushTransform(Matrix.CreateScale(s, s) * Matrix.CreateTranslation(ox, oy)))
            {
                DrawScene(ctx);
                DrawCta(ctx);
            }
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var p = ToDesign(e.GetPosition(this));
        bool over = double.IsNaN(_closeAt) && T >= CtaAt + CtaFull && (PrimaryRect.Inflate(6).Contains(p) || LaterRect.Inflate(6).Contains(p));
        Cursor = over ? new Cursor(StandardCursorType.Hand) : Cursor.Default;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (!double.IsNaN(_closeAt)) return;
        var p = ToDesign(e.GetPosition(this));
        // 건너뛰기는 없다. 몇 초 안 되니 끝까지 보고, 버튼이 다 나온 뒤에만 누를 수 있다.
        if (T < CtaAt + CtaFull) return;
        if (PrimaryRect.Inflate(6).Contains(p))
        {
            _closeAt = T;
            Cursor = Cursor.Default;
            GoToShop?.Invoke();
        }
        else if (LaterRect.Inflate(6).Contains(p))
        {
            _closeAt = T;
            Cursor = Cursor.Default;
        }
    }

    // ───────────────────────── 공통 그림 ─────────────────────────

    /// <summary>위아래 그라데이션 바탕. 시안 밖(창이 더 클 때)까지 끝 색으로 이어 칠한다.</summary>
    protected static void Background(DrawingContext ctx, Color top, Color bottom)
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Absolute),
            EndPoint = new RelativePoint(0, DesignHeight, RelativeUnit.Absolute),
            GradientStops = { new GradientStop(top, 0), new GradientStop(bottom, 1) },
        };
        ctx.FillRectangle(brush, new Rect(-DesignWidth, -DesignHeight, DesignWidth * 3, DesignHeight * 3));
    }

    /// <summary>가장자리를 어둡게.</summary>
    protected static void Vignette(DrawingContext ctx, double strength = 0.65)
    {
        var brush = new RadialGradientBrush
        {
            GradientStops =
            {
                new GradientStop(Color.FromArgb(0, 0, 0, 0), 0.55),
                new GradientStop(Color.FromArgb((byte)(strength * 255), 0, 0, 0), 1),
            },
        };
        ctx.DrawEllipse(brush, null, new Point(DesignWidth / 2, DesignHeight * 0.45), DesignWidth * 0.85, DesignHeight * 0.75);
    }

    /// <summary>가운데가 진하고 바깥으로 사라지는 빛.</summary>
    protected static void Bloom(DrawingContext ctx, Point center, double rx, double ry, Color color, double alpha)
    {
        if (alpha <= 0.003 || rx <= 0 || ry <= 0) return;
        alpha = Math.Min(1, alpha);
        var brush = new RadialGradientBrush
        {
            GradientStops =
            {
                new GradientStop(WithAlpha(color, alpha), 0),
                new GradientStop(WithAlpha(color, alpha * 0.38), 0.35),
                new GradientStop(WithAlpha(color, alpha * 0.1), 0.7),
                new GradientStop(WithAlpha(color, 0), 1),
            },
        };
        ctx.DrawEllipse(brush, null, center, rx, ry);
    }

    protected static Rect CatBox(double centerX, double floorY, double height)
    {
        var size = SpriteRegistry.Get("cat").Measure(height);
        return new Rect(centerX - size.Width / 2, floorY - size.Height, size.Width, size.Height);
    }

    /// <summary>빛나는 선(네온관처럼): 넓고 옅은 번짐 몇 겹 + 선 + 하얀 심.</summary>
    protected static void GlowLine(DrawingContext ctx, Point a, Point b, Color color, double lit, double width = 2.2)
    {
        if (lit <= 0.01) return;
        foreach (var (w, al) in GlowLayers)
            ctx.DrawLine(Pen(WithAlpha(color, al * lit), w + width), a, b);
        ctx.DrawLine(Pen(WithAlpha(color, lit), width), a, b);
        ctx.DrawLine(Pen(WithAlpha(Mix(color, White, 0.75), 0.9 * lit), width * 0.4), a, b);
    }

    private static readonly (double Width, double Alpha)[] GlowLayers = { (22, 0.04), (13, 0.07), (7, 0.12), (3.5, 0.22) };

    // ── 먼지 ──

    protected sealed class Mote
    {
        public double X, Y, Vx, Vy, R, Phase, Speed, Base;
        /// <summary>평소 떠다니는 속도. 밀리거나 끌려가도 천천히 이 속도로 돌아온다.</summary>
        public double BaseVx, BaseVy;

        public void Step(double dt)
        {
            double relax = 1 - Math.Pow(0.08, dt);
            Vx += (BaseVx - Vx) * relax;
            Vy += (BaseVy - Vy) * relax;
            X += Vx * dt;
            Y += Vy * dt;
            if (X < -10) X += DesignWidth + 20;
            if (X > DesignWidth + 10) X -= DesignWidth + 20;
            if (Y < -10) Y += DesignHeight + 20;
            if (Y > DesignHeight + 10) Y -= DesignHeight + 20;
        }
    }

    private void SpawnMotes(int count)
    {
        for (int i = 0; i < count; i++)
        {
            double depth = Rng.NextDouble();
            double vx = (Rng.NextDouble() - 0.5) * 7, vy = -1.5 - Rng.NextDouble() * 5;
            Motes.Add(new Mote
            {
                X = Rng.NextDouble() * DesignWidth,
                Y = Rng.NextDouble() * DesignHeight,
                R = 0.5 + depth * depth * 2.0,
                Vx = vx, Vy = vy, BaseVx = vx, BaseVy = vy,
                Phase = Rng.NextDouble() * Math.PI * 2,
                Speed = 0.5 + Rng.NextDouble() * 1.8,
                Base = 0.06 + Rng.NextDouble() * 0.18,
            });
        }
    }

    /// <summary>먼지. 빛(light, 세기 power, 반경 radius) 가까이 있는 먼지는 네온색으로 반짝인다.</summary>
    protected void DrawMotes(DrawingContext ctx, Point light, double power, double radius, double ambient = 1) =>
        DrawMotes(ctx, new[] { (light, power, radius) }, ambient);

    /// <summary>빛이 여러 개일 때. 각 빛의 밝힘을 더한다.</summary>
    protected void DrawMotes(DrawingContext ctx, (Point P, double Power, double Radius)[] lights, double ambient = 1)
    {
        foreach (var m in Motes)
        {
            double tw = 0.5 + 0.5 * Math.Sin(T * m.Speed * 2 + m.Phase);
            double ill = 0;
            foreach (var (p, power, radius) in lights)
            {
                if (power <= 0) continue;
                double dx = m.X - p.X, dy = m.Y - p.Y;
                ill += power * Math.Exp(-(dx * dx + dy * dy) / (radius * radius));
            }
            ill = Math.Min(1.2, ill);
            double a = m.Base * ambient * (0.4 + 0.6 * tw) + ill * (0.35 + 0.65 * tw);
            if (a < 0.01) continue;
            var c = Mix(DustColor, Mix(Accent, White, 0.35), Math.Min(1, ill * 1.4));
            if (ill > 0.15 && m.R > 1.0) Bloom(ctx, new Point(m.X, m.Y), m.R * 5, m.R * 5, c, a * 0.35);
            ctx.DrawEllipse(new ImmutableSolidColorBrush(WithAlpha(c, Math.Min(1, a))), null, new Point(m.X, m.Y), m.R, m.R);
        }
    }

    // ── 반짝임 ──

    protected sealed class Glint
    {
        public double X, Y, Born, Life, Size, Spin;
        public Color Color;
    }

    protected void AddGlint(double x, double y, double size, double life, double delay = 0, Color? color = null) =>
        Glints.Add(new Glint
        {
            X = x, Y = y, Size = size, Life = life, Born = T + delay, Spin = (Rng.NextDouble() - 0.5) * 0.8,
            Color = color ?? Mix(Accent, White, 0.4),
        });

    /// <summary>box 둘레 타원에 반짝임 n개를 조금씩 늦게 뿌린다.</summary>
    protected void GlintBurst(Rect box, int n, double spread = 0.35)
    {
        for (int i = 0; i < n; i++)
        {
            double ang = Rng.NextDouble() * Math.PI * 2, d = 0.55 + Rng.NextDouble() * 0.5;
            AddGlint(box.Center.X + Math.Cos(ang) * box.Width * d * 0.9, box.Center.Y + Math.Sin(ang) * box.Height * d,
                7 + Rng.NextDouble() * 12, 0.45 + Rng.NextDouble() * 0.5, Rng.NextDouble() * spread);
        }
    }

    protected void DrawGlints(DrawingContext ctx)
    {
        foreach (var g in Glints)
        {
            double p = (T - g.Born) / g.Life;
            if (p <= 0 || p >= 1) continue;
            double k = Math.Sin(Math.PI * p);
            double s = g.Size * k;
            Bloom(ctx, new Point(g.X, g.Y), s * 1.8, s * 1.8, g.Color, 0.35 * k);
            var star = Star(s, 0.16);
            using (ctx.PushTransform(Matrix.CreateRotation(g.Spin * p) * Matrix.CreateTranslation(g.X, g.Y)))
                ctx.DrawGeometry(new ImmutableSolidColorBrush(WithAlpha(Mix(g.Color, White, 0.6), k)), null, star);
        }
    }

    private static Geometry Star(double s, double waist)
    {
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            double w = s * waist;
            c.BeginFigure(new Point(0, -s), true);
            c.LineTo(new Point(w, -w));
            c.LineTo(new Point(s, 0));
            c.LineTo(new Point(w, w));
            c.LineTo(new Point(0, s));
            c.LineTo(new Point(-w, w));
            c.LineTo(new Point(-s, 0));
            c.LineTo(new Point(-w, -w));
            c.EndFigure(true);
        }
        return g;
    }

    // ── 불꽃 ──

    protected sealed class Spark
    {
        public double X, Y, Vx, Vy, Age, Life, Gravity;
    }

    protected void AddSpark(double x, double y, double speed, double angle, double life, double gravity = 260) =>
        Sparks.Add(new Spark
        {
            X = x, Y = y, Vx = Math.Cos(angle) * speed, Vy = Math.Sin(angle) * speed, Life = life, Gravity = gravity,
        });

    protected void DrawSparks(DrawingContext ctx)
    {
        foreach (var s in Sparks)
        {
            double p = s.Age / s.Life, k = 1 - p;
            var c = Mix(White, Accent, Math.Min(1, p * 1.6));
            var head = new Point(s.X, s.Y);
            var tail = new Point(s.X - s.Vx * 0.035, s.Y - s.Vy * 0.035);
            ctx.DrawLine(Pen(WithAlpha(c, 0.25 * k), 4 * k + 1), tail, head);
            ctx.DrawLine(Pen(WithAlpha(c, k), 1.4 * k + 0.4), tail, head);
        }
    }

    // ───────────────────────── 글·버튼 ─────────────────────────

    private Rect PrimaryRect => new(DesignWidth / 2 - 140, 650, 280, 54);
    private Rect LaterRect => new(DesignWidth / 2 - 60, 718, 120, 32);

    private static readonly (double At, double Lit)[] SignFlicker =
        { (0, 0), (0.04, 0.9), (0.09, 0.05), (0.2, 1), (0.25, 0.15), (0.36, 1) };

    private void DrawCta(DrawingContext ctx)
    {
        double c = T - CtaAt;
        if (c < 0) return;

        // NEW 간판: 지직거리며 켜진다
        double sign = Script(SignFlicker, c) * (1 - 0.05 * Hash(Math.Floor(T * 30)));
        GlowTextOutline(ctx, "NEW", 46, new Point(DesignWidth / 2, 92), Accent, sign);

        bool enough = Fish >= Price;
        Appear(ctx, c, 0.25, () => GlowText(ctx, Headline, 34, FontWeight.Bold,
            DesignWidth / 2, 486, White, Accent, 1));
        Appear(ctx, c, 0.4, () => GlowText(ctx, Subline, 15,
            FontWeight.Normal, DesignWidth / 2, 536, Color.FromRgb(0xA9, 0xB6, 0xC9), Accent, 0));
        Appear(ctx, c, 0.55, () => DrawFishMeter(ctx, 590, enough));
        Appear(ctx, c, 0.7, () => DrawPrimary(ctx, enough));
        Appear(ctx, c, 0.85, () =>
        {
            var t = Text(Loc.T("나중에", "Later"), 15, Color.FromRgb(0x8C, 0x98, 0xAA));
            ctx.DrawText(t, new Point(LaterRect.Center.X - t.Width / 2, LaterRect.Center.Y - t.Height / 2));
        });
    }

    private void DrawFishMeter(DrawingContext ctx, double y, bool enough)
    {
        double barW = 240, x = DesignWidth / 2 - barW / 2;
        string label = enough
            ? Loc.T($"생선 {GameArt.FormatCount(Fish)}개 · {ReadyNote}", $"{GameArt.FormatCount(Fish)} fish · {ReadyNote}")
            : Loc.T($"생선 {GameArt.FormatCount(Fish)} / {Price} · 조금만 더 모으면 돼요", $"{GameArt.FormatCount(Fish)} / {Price} fish · Almost there");
        var t = Text(label, 14, enough ? Mix(Accent, White, 0.3) : Color.FromRgb(0xC9, 0xD2, 0xDE), FontWeight.SemiBold);
        double iconW = 22, total = iconW + 8 + t.Width, ix = DesignWidth / 2 - total / 2;
        GameArt.DrawFish(ctx, new Rect(ix, y - 7, iconW, 14), Color.FromRgb(0xFF, 0xB8, 0x4D));
        ctx.DrawText(t, new Point(ix + iconW + 8, y - t.Height / 2));
        double fill = Math.Clamp((double)Fish / Price, 0, 1);
        var track = new Rect(x, y + 18, barW, 6);
        ctx.DrawRectangle(new ImmutableSolidColorBrush(Color.FromArgb(40, 255, 255, 255)), null, track, 3, 3);
        if (fill > 0)
        {
            var bar = new Rect(x, y + 18, barW * fill, 6);
            Bloom(ctx, new Point(bar.Right, bar.Center.Y), 18, 10, Accent, 0.5);
            ctx.DrawRectangle(new ImmutableSolidColorBrush(Accent), null, bar, 3, 3);
        }
    }

    private void DrawPrimary(DrawingContext ctx, bool enough)
    {
        var r = PrimaryRect;
        double pulse = 0.75 + 0.25 * Math.Sin(T * 3.2);
        Bloom(ctx, r.Center, r.Width * 0.75, r.Height * 1.3, Accent, 0.28 * pulse);
        var outline = new RoundedRect(r, r.Height / 2);
        foreach (var (w, al) in GlowLayers)
            ctx.DrawRectangle(null, Pen(WithAlpha(Accent, al * pulse), w), outline);
        ctx.DrawRectangle(new ImmutableSolidColorBrush(Accent), Pen(WithAlpha(Mix(Accent, White, 0.7), 0.9), 1.2), outline);
        var t = Text(enough ? PrimaryReady : PrimaryGo, 18,
            Color.FromRgb(0x03, 0x1A, 0x22), FontWeight.Bold);
        ctx.DrawText(t, new Point(r.Center.X - t.Width / 2, r.Center.Y - t.Height / 2));
    }


    /// <summary>at초 뒤부터 0.45초 동안 살짝 올라오며 나타난다.</summary>
    private static void Appear(DrawingContext ctx, double c, double at, Action draw)
    {
        double p = EaseOut(Seg(c, at, at + 0.45));
        if (p <= 0) return;
        using (ctx.PushOpacity(p))
        using (ctx.PushTransform(Matrix.CreateTranslation(0, (1 - p) * 14)))
            draw();
    }

    // 글자 모양(geometry)은 만들기 비싸서 한 번 만든 것을 둔다.
    private static readonly Dictionary<(string, double, FontWeight, double, double), Geometry?> GeometryCache = new();
    private static readonly Dictionary<(string, double, uint, FontWeight), FormattedText> TextCache = new();

    protected static FormattedText Text(string s, double size, Color color, FontWeight weight = FontWeight.Normal)
    {
        var key = (s, size, color.ToUInt32(), weight);
        if (!TextCache.TryGetValue(key, out var t)) TextCache[key] = t = GameArt.Format(s, size, color, weight);
        return t;
    }

    private static Geometry? Outline(string s, double size, FontWeight weight, Point origin)
    {
        var key = (s, size, weight, origin.X, origin.Y);
        if (!GeometryCache.TryGetValue(key, out var g))
            GeometryCache[key] = g = Text(s, size, Colors.White, weight).BuildGeometry(origin);
        return g;
    }

    /// <summary>가운데 정렬 글자 + 둘레 은은한 빛(glow 0이면 빛 없이).</summary>
    protected static void GlowText(DrawingContext ctx, string s, double size, FontWeight weight, double centerX, double top,
        Color fill, Color glowColor, double glow)
    {
        var t = Text(s, size, fill, weight);
        var origin = new Point(centerX - t.Width / 2, top);
        if (glow > 0 && Outline(s, size, weight, origin) is { } g)
            foreach (var (w, al) in GlowLayers)
                ctx.DrawGeometry(null, Pen(WithAlpha(glowColor, al * glow * 0.8), w * 0.7), g);
        ctx.DrawText(t, origin);
    }

    /// <summary>글자 테두리를 빛나는 관처럼: 꺼진 유리관 + 켜진 만큼 관·심·번짐(NEW 간판).</summary>
    protected static void GlowTextOutline(DrawingContext ctx, string s, double size, Point center, Color color, double lit)
    {
        var t = Text(s, size, Colors.White, FontWeight.Black);
        var origin = new Point(center.X - t.Width / 2, center.Y - t.Height / 2);
        if (Outline(s, size, FontWeight.Black, origin) is not { } g) return;
        ctx.DrawGeometry(null, Pen(WithAlpha(Mix(color, Color.FromRgb(0x55, 0x55, 0x60), 0.7), 0.5), 2.2), g);
        if (lit <= 0.01) return;
        Bloom(ctx, center, t.Width * 1.1, t.Height * 1.1, color, 0.12 * lit);
        foreach (var (w, al) in GlowLayers)
            ctx.DrawGeometry(null, Pen(WithAlpha(color, al * lit), w + 2.2), g);
        ctx.DrawGeometry(null, Pen(WithAlpha(color, lit), 2.2), g);
        ctx.DrawGeometry(null, Pen(WithAlpha(Mix(color, White, 0.75), 0.9 * lit), 0.9), g);
    }

    // ───────────────────────── 계산 도우미 ─────────────────────────

    protected static double Seg(double t, double a, double b) => Math.Clamp((t - a) / (b - a), 0, 1);
    protected static double EaseOut(double x) => 1 - Math.Pow(1 - x, 3);
    protected static double EaseInOut(double x) => x < 0.5 ? 4 * x * x * x : 1 - Math.Pow(-2 * x + 2, 3) / 2;
    protected static double Frac(double x) => x - Math.Floor(x);

    /// <summary>(때, 값) 계단. t가 넘은 마지막 값.</summary>
    protected static double Script((double At, double Lit)[] steps, double t)
    {
        double v = steps[0].Lit;
        foreach (var (at, lit) in steps)
        {
            if (t < at) break;
            v = lit;
        }
        return v;
    }

    /// <summary>같은 n이면 같은 0~1. 캡처를 다시 떠도 같은 잔떨림이 나오게.</summary>
    protected static double Hash(double n)
    {
        double x = Math.Sin(n * 12.9898) * 43758.5453;
        return x - Math.Floor(x);
    }

    protected static Color WithAlpha(Color c, double a) => Color.FromArgb((byte)Math.Clamp(Math.Round(a * 255), 0, 255), c.R, c.G, c.B);

    protected static Color Mix(Color a, Color b, double t) => Color.FromRgb(
        (byte)Math.Round(a.R + (b.R - a.R) * t), (byte)Math.Round(a.G + (b.G - a.G) * t), (byte)Math.Round(a.B + (b.B - a.B) * t));

    protected static IPen Pen(Color c, double width) =>
        new ImmutablePen(new ImmutableSolidColorBrush(c), width, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
}
