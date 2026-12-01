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
/// 뽑기 무대. 바탕화면과 작업표시줄을 흉내 낸 어두운 상자다.
/// 뽑기 전: "누가 달려올까요?" · 뽑는 중: CPU가 치솟으며 검은 실루엣이 달려와 멈추고, 등급 색으로 빛나다 번쩍 ·
/// 뽑은 뒤: 그 스킨이 작업표시줄 위에서 제자리 달리기를 한다. 뽑는 중에 누르면 건너뛴다.
/// 꽝(도망냥): 똑같이 달려와 "?"까지 가지만, 빛이 깜빡깜빡 불발되다 꺼지고 "!" 하고 놀라 반대로 도망간다. 번쩍은 없다.
/// 다 모았으면(도감 완성) 한 마리씩 주인공이 되어 왼쪽에서 달려와 가운데에서 제자리 달리기를 하고 오른쪽으로 빠진다.
/// 작업표시줄 아이콘 자리에 스킨 아이콘이 놓이고, 지금 주인공은 켜진 앱처럼 밑줄이 그어진다. 아이콘을 누르면 그 고양이로 넘어간다.
/// 도망가면서 놀라 생선(돌려주는 생선 10개마다 1마리, 올림)을 떨어뜨리고, 그 생선은 잠시 뒤 왼쪽 위(창 맨 위 생선 띠 쪽)로 날아간다.
/// 높이 300짜리 시안 좌표로 그리고 실제 높이에 맞춰 줄인다.
/// </summary>
internal sealed class GachaStage : Control
{
    private enum Mode { Idle, Playing, Showing }

    private const double DesignHeight = 300;
    /// <summary>작업표시줄 윗선(시안 좌표).</summary>
    private const double BarTop = 256;
    private const double PlaySeconds = 3.0;
    /// <summary>꽝 연출 길이. 3초까지는 당첨과 같고, 그 뒤 놀라서 도망가며 생선을 떨어뜨린다. 생선이 다 날아가면 끝난다.</summary>
    private const double MissSeconds = 5.05;
    /// <summary>떨어뜨린 생선 1마리가 나타내는 돌려준 생선 수(올림).</summary>
    private const int FishPerDrop = 10;
    private const double DropFishHeight = 14;
    private const double RunnerHeight = 54;
    private const double ShowcaseHeight = 92;
    /// <summary>결과 고양이가 달리는 사용률. 효과가 다 보이되 플래시 몸이 달아오르기(50%) 전이다.</summary>
    private const double ShowcaseUsage = 45;
    /// <summary>도감 완성 화면에서 한 마리의 차례: 0.9초 동안 들어와 3.5초까지 제자리에서 달리고, 4.2초에 오른쪽 밖으로 나간다.</summary>
    private const double HeroSeconds = 4.2;
    private const double HeroEnter = 0.9;
    private const double HeroLeave = 3.5;
    /// <summary>주인공 높이. 결과 화면(92)보다 조금 작게 해서 플래시 잔상이나 줄줄이 새끼 줄이 무대 안에 더 많이 들어오게 한다.</summary>
    private const double HeroHeight = 78;
    /// <summary>작업표시줄 아이콘 한 칸과 칸 사이(시안 좌표).</summary>
    private const double IconSize = 22, IconGap = 10;
    private static readonly RunnerPose IconPose = new(1, 0.0, 0.3);

    private static readonly IImmutableBrush DeskBrush = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        GradientStops = { new GradientStop(Color.FromRgb(0x1A, 0x25, 0x37), 0), new GradientStop(Color.FromRgb(0x2A, 0x3D, 0x63), 1) },
    }.ToImmutable();
    private static readonly IImmutableBrush BarBrush = new ImmutableSolidColorBrush(Color.FromRgb(0x20, 0x20, 0x20));
    private static readonly IImmutableBrush BarLine = new ImmutableSolidColorBrush(Colors.White, 0.08);
    private static readonly IImmutableBrush IconBrush = new ImmutableSolidColorBrush(Colors.White, 0.17);
    private static readonly IImmutableBrush ActiveIconBrush = new ImmutableSolidColorBrush(Colors.White, 0.14);
    private static readonly IImmutableBrush MeterBack = new ImmutableSolidColorBrush(Colors.Black, 0.35);
    private static readonly IImmutableBrush MeterTrack = new ImmutableSolidColorBrush(Colors.White, 0.15);
    private static readonly IImmutableBrush MeterFill = new ImmutableSolidColorBrush(Color.FromRgb(0x5C, 0x9B, 0xD5));
    private static readonly IImmutableBrush MeterHot = new ImmutableSolidColorBrush(Color.FromRgb(0xFF, 0x7A, 0x59));
    private static readonly IImmutableBrush Black = new ImmutableSolidColorBrush(Colors.Black);
    private static readonly IImmutableBrush White = new ImmutableSolidColorBrush(Colors.White);
    private static readonly IImmutableBrush Dust = new ImmutableSolidColorBrush(Color.FromRgb(200, 210, 225));
    private static readonly Color Shadow = Color.FromRgb(0x0B, 0x0F, 0x16);

    /// <summary>결과 고양이 뒤에서 천천히 도는 빛줄기 12개.</summary>
    private static readonly Geometry Rays = BuildRays();
    private static readonly Geometry BubbleTail = BuildTail();

    // 붓·글자를 매 프레임 새로 만들지 않는다(오버레이의 플래시 불꽃 줄기와 같은 이유).
    private readonly Dictionary<RunnerSkin, (IImmutableBrush Accent, IImmutableBrush Glow, IImmutableBrush Ray)> _skinBrushes = new();
    private readonly Dictionary<(string, double, uint, FontWeight), FormattedText> _texts = new();

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly TreadmillRunner _showcase = new();
    private readonly Cursor _hand = new(StandardCursorType.Hand);
    // 도감 완성 화면의 지금 주인공(AvailableSkins 번호)과 그 차례가 시작된 때.
    // 차례마다 러너를 새로 만든다. 같은 러너를 쓰면 앞 스킨이 남긴 잔상·스티커·털실이 다음 고양이에게 따라온다.
    private int _heroIndex;
    private double _heroStart;
    private TreadmillRunner _hero = new();
    private readonly List<Particle> _particles = new();
    private Mode _mode = Mode.Idle;
    private RunnerSkin _result;
    private double _start;
    private double _lastTick;
    private double _runPhase;
    private double _designWidth = 640;

    public GachaStage()
    {
        _timer.Tick += (_, _) => Tick();
        AttachedToVisualTree += (_, _) => _timer.Start();
        DetachedFromVisualTree += (_, _) => _timer.Stop();
    }

    /// <summary>스킨을 다 모았으면 뽑기 전 화면이 "도감 완성!"이 된다.</summary>
    public bool Complete { get; set; }

    public bool IsPlaying => _mode == Mode.Playing;

    /// <summary>지금 연출(또는 결과)이 꽝인지.</summary>
    private bool _miss;
    /// <summary>꽝일 때 돌려준 생선.</summary>
    private int _refund;
    /// <summary>떨어뜨린 생선마다: 내려앉을 자리(가운데 기준 가로 거리), 튀어 오르는 높이, 기울기.</summary>
    private readonly List<(double Dx, double Height, double Tilt)> _drops = new();

    /// <summary>연출이 끝났거나 건너뛰어 결과가 보이기 시작할 때.</summary>
    public event EventHandler? Finished;

    private double Now => _clock.Elapsed.TotalSeconds;

    /// <param name="result">나온 스킨. null이면 꽝이다.</param>
    /// <param name="refund">꽝일 때 돌려준 생선. 10개마다 생선 1마리를 떨어뜨린다.</param>
    public void Play(RunnerSkin? result, int refund = 0)
    {
        _miss = result is null;
        _result = result ?? RunnerSkin.None;
        _refund = _miss ? refund : 0;
        _drops.Clear();
        // 1~10개면 1마리, 11~20개면 2마리 … 100개면 10마리.
        int count = _refund <= 0 ? 0 : (_refund + FishPerDrop - 1) / FishPerDrop;
        for (int i = 0; i < count; i++)
        {
            double spread = count > 1 ? Math.Min(34, 300.0 / (count - 1)) : 0;
            double dx = (i - (count - 1) / 2.0) * spread + (Random.Shared.NextDouble() - 0.5) * 8;
            _drops.Add((dx, 55 + Random.Shared.NextDouble() * 35, (Random.Shared.NextDouble() - 0.5) * 1.2));
        }
        _mode = Mode.Playing;
        _start = Now;
        _runPhase = 0;
        _particles.Clear();
        Cursor = new Cursor(StandardCursorType.Hand);
        InvalidateVisual();
    }

    public void ShowIdle()
    {
        _mode = Mode.Idle;
        _start = Now;
        Cursor = Cursor.Default;
        SetHero(0);
        InvalidateVisual();
    }

    /// <summary>도감 완성 화면의 주인공을 바꾼다. 새 주인공은 왼쪽 밖에서부터 달려 들어온다.</summary>
    private void SetHero(int index)
    {
        _heroIndex = index;
        _heroStart = Now;
        _hero = new TreadmillRunner();
    }

    private void Finish()
    {
        if (_mode != Mode.Playing) return;
        _mode = Mode.Showing;
        _start = Now;
        Cursor = Cursor.Default;
        if (!_miss && RewardCatalog.FindSkin(_result) is { } info) Burst(_designWidth / 2, 200, info.Accent);
        Finished?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_mode == Mode.Playing) Finish();
        else if (IconAt(e.GetPosition(this)) is var i and >= 0 && i != _heroIndex) SetHero(i);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_mode != Mode.Idle) return;
        // 바뀔 때만 넣는다. 움직일 때마다 넣으면 커서가 매번 다시 잡힌다.
        var want = IconAt(e.GetPosition(this)) >= 0 ? _hand : Cursor.Default;
        if (!ReferenceEquals(Cursor, want)) Cursor = want;
    }

    /// <summary>도감 완성 화면에서 이 자리(컨트롤 좌표)에 있는 작업표시줄 스킨 아이콘 번호. 없으면 -1.</summary>
    private int IconAt(Point p)
    {
        if (_mode != Mode.Idle || !Complete || Bounds.Height <= 0) return -1;
        double s = Bounds.Height / DesignHeight;
        var q = new Point(p.X / s, p.Y / s);
        int count = RewardCatalog.AvailableSkins.Count;
        for (int i = 0; i < count; i++)
        {
            // 아이콘 사이 틈과 작업표시줄 위아래까지 눌리게 넓혀 잡는다.
            var hit = IconRect(_designWidth, count, i).Inflate(new Thickness(IconGap / 2, 11));
            if (hit.Contains(q)) return i;
        }
        return -1;
    }

    private void Tick()
    {
        double now = Now;
        double dt = Math.Clamp(now - _lastTick, 0, 0.05);
        _lastTick = now;
        if (!IsEffectivelyVisible) return;

        // 가려져 있던 동안의 차례는 몰아서 넘기지 않는다. 다시 보이면 다음 고양이부터 새로 들어온다.
        if (_mode == Mode.Idle && Complete && now - _heroStart >= HeroSeconds)
            SetHero((_heroIndex + 1) % Math.Max(1, RewardCatalog.AvailableSkins.Count));

        if (_mode == Mode.Playing)
        {
            double t = now - _start;
            // 달려오면서 점점 느려진다. 다리도 그만큼 천천히 움직이다 멈춘다.
            double p = Seg(t, 0, 2.0);
            _runPhase += dt * (p < 1 ? 5 + 20 * (1 - p) : 0);
            if (_miss)
            {
                // 놀란 뒤 반대로 내달린다.
                if (t > 3.3) _runPhase += dt * 26;
                if (t >= MissSeconds) Finish();
            }
            else if (t >= PlaySeconds)
            {
                Finish();
            }
        }
        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var q = _particles[i];
            q.Life += dt;
            if (q.Life >= q.MaxLife) { _particles.RemoveAt(i); continue; }
            q.Vy += 320 * dt;
            q.X += q.Vx * dt;
            q.Y += q.Vy * dt;
        }
        InvalidateVisual();
    }

    public override void Render(DrawingContext ctx)
    {
        double w = Bounds.Width, h = Bounds.Height;
        if (w <= 0 || h <= 0) return;
        double s = h / DesignHeight;
        double width = w / s;
        _designWidth = width;
        // 스프라이트는 장치 픽셀 크기로 그림을 만들어 두므로, 줄인 만큼을 배율에 곱해 넘겨야 흐리지 않다.
        double scaling = (TopLevel.GetTopLevel(this)?.RenderScaling ?? 1) * s;
        double t = Now - _start;

        using (ctx.PushClip(new Rect(Bounds.Size)))
        using (ctx.PushTransform(Matrix.CreateScale(s, s)))
        {
            switch (_mode)
            {
                case Mode.Idle:
                    DrawIdle(ctx, width, t, scaling);
                    break;
                case Mode.Playing when _miss && t >= PlaySeconds:
                    DrawMissEscape(ctx, width, t, scaling);
                    break;
                case Mode.Playing:
                    DrawPlaying(ctx, width, t, scaling);
                    break;
                case Mode.Showing when _miss:
                    DrawMissEscape(ctx, width, MissSeconds, scaling);
                    break;
                default:
                    DrawShowing(ctx, width, t, scaling);
                    break;
            }
            DrawParticles(ctx);
        }
    }

    // ───────────────────────── 장면 ─────────────────────────

    private void DrawIdle(DrawingContext ctx, double width, double t, double scaling)
    {
        if (!Complete)
        {
            DrawDesk(ctx, width, 12 + 3 * Math.Sin(t * 1.3));
            TextAt(ctx, Loc.T("누가 달려올까요?", "Who's coming?"), 22, Color.FromArgb(191, 255, 255, 255), FontWeight.Bold, width / 2, 150);
            TextAt(ctx, "?", 54, Color.FromArgb(46, 255, 255, 255), FontWeight.Bold, width / 2, 208 + 4 * Math.Sin(t * 2));
            return;
        }
        // 다 모았으면 한 마리씩 주인공이 된다. 나란히 세우면 잔상·새끼 줄처럼 몸 뒤로 뻗는 효과가 옆 고양이와 겹친다.
        var skins = RewardCatalog.AvailableSkins;
        if (skins.Count == 0) return;
        int index = _heroIndex % skins.Count;
        var info = skins[index];
        var brushes = BrushesFor(info);
        double u = Math.Min(Now - _heroStart, HeroSeconds);

        DrawDesk(ctx, width, null, icons: false);
        using (ctx.PushOpacity(0.35))
            ctx.FillRectangle(Black, new Rect(0, 0, width, BarTop));

        // 자리를 잡으면 결과 화면처럼 빛이 켜지고, 나가기 시작하면 꺼진다. 글자도 같이.
        double show = Seg(u, 0.3, HeroEnter) * (1 - Seg(u, HeroLeave, HeroLeave + 0.5));
        if (show > 0)
        {
            using (ctx.PushOpacity(show))
            {
                ctx.DrawEllipse(brushes.Glow, null, new Point(width / 2, 230), 170, 170);
                using (ctx.PushTransform(Matrix.CreateRotation(t * 0.25) * Matrix.CreateTranslation(width / 2, 230)))
                    ctx.DrawGeometry(brushes.Ray, null, Rays);
                DrawTwinkles(ctx, width, t, brushes.Accent);
            }
        }
        // 아이콘은 빛 위에 그려야 빛줄기에 묻히지 않는다.
        DrawSkinIcons(ctx, width, index, scaling);

        // 왼쪽 밖에서 달려와 가운데에서 서서히 멈추고, 차례가 끝나면 점점 빨라지며 오른쪽 밖으로.
        // 나가는 거리를 넉넉히 잡아 몸 뒤로 끌리는 새끼 줄·잔상까지 무대를 벗어난 뒤 다음 차례가 된다.
        double x = u < HeroEnter ? Lerp(-120, width / 2, Out(u / HeroEnter))
            : u < HeroLeave ? width / 2
            : width / 2 + Math.Pow(Seg(u, HeroLeave, HeroSeconds), 2) * (width / 2 + 480);
        _hero.Draw(ctx, x, BarTop, HeroHeight, info.Skin, RewardCatalog.ShowcaseColor(info.Skin), ShowcaseUsage, scaling);

        if (show > 0)
        {
            using (ctx.PushOpacity(show))
            {
                TextAt(ctx, new string('★', info.Stars) + new string('☆', 4 - info.Stars), 15, info.Accent, FontWeight.Bold, width / 2, 30);
                TextAt(ctx, info.Name, 24, Colors.White, FontWeight.Bold, width / 2, 58 - 6 * (1 - show));
                TextAt(ctx, Loc.T($"도감 완성 · {index + 1} / {skins.Count}", $"Collection complete · {index + 1} / {skins.Count}"),
                    12, Color.FromArgb(179, 255, 255, 255), FontWeight.Medium, width / 2, 84);
            }
        }
    }

    /// <summary>
    /// 도감 완성 화면의 작업표시줄: 회색 아이콘 대신 스킨마다 등급 색 실루엣을 놓는다.
    /// 지금 주인공은 켜진 앱처럼 바탕이 밝고 아래에 밑줄이 있다.
    /// </summary>
    private void DrawSkinIcons(DrawingContext ctx, double width, int active, double scaling)
    {
        var skins = RewardCatalog.AvailableSkins;
        var sprite = SpriteRegistry.Get("cat");
        var size = sprite.Measure(14);
        for (int i = 0; i < skins.Count; i++)
        {
            var info = skins[i];
            var rect = IconRect(width, skins.Count, i);
            bool on = i == active;
            if (on)
            {
                ctx.DrawRectangle(ActiveIconBrush, null, rect.Inflate(3), 5, 5);
                ctx.DrawRectangle(BrushesFor(info).Accent, null, new Rect(rect.Center.X - 7, rect.Bottom + 5, 14, 3), 1.5, 1.5);
            }
            var box = new Rect(rect.Center.X - size.Width / 2, rect.Center.Y - size.Height / 2, size.Width, size.Height);
            sprite.DrawSilhouette(ctx, box, IconPose, info.Accent, on ? 1 : 0.5, scaling);
        }
    }

    /// <summary>작업표시줄 가운데에 count개를 나란히 놓을 때 i번째 아이콘 자리(시안 좌표).</summary>
    private static Rect IconRect(double width, int count, int i)
    {
        double start = width / 2 - (count * IconSize + (count - 1) * IconGap) / 2;
        return new Rect(start + i * (IconSize + IconGap), BarTop + 11, IconSize, IconSize);
    }

    private void DrawPlaying(DrawingContext ctx, double width, double t, double scaling)
    {
        var accent = RewardCatalog.FindSkin(_result)?.Accent ?? Colors.White;
        DrawDesk(ctx, width, 12 + 88 * InOut(Seg(t, 0.1, 1.5)));

        double dim = Seg(t, 2.0, 2.4);
        if (dim > 0)
            using (ctx.PushOpacity(0.35 * dim))
                ctx.FillRectangle(Black, new Rect(0, 0, width, BarTop));

        // 왼쪽 밖에서 달려와 가운데에서 멈춘다.
        double p = Seg(t, 0, 2.0);
        double cx = Lerp(-50, width / 2, Out(p));
        var sprite = SpriteRegistry.Get("cat");
        var size = sprite.Measure(RunnerHeight);
        var box = new Rect(cx - size.Width / 2, BarTop - size.Height, size.Width, size.Height);
        var pose = new RunnerPose(1, _runPhase / 5 % 1, 0.8);

        if (p is > 0.6 and < 1)
        {
            // 멈추면서 이는 먼지
            for (int i = 0; i < 3; i++)
            {
                double a = (1 - p) * 2.5 * Hash(Math.Floor(t * 30) + i);
                double r = 3 + i * 1.5;
                using (ctx.PushOpacity(Math.Clamp(0.35 * a, 0, 1)))
                    ctx.DrawEllipse(Dust, null, new Point(box.X - 6 - i * 9, BarTop - 4 - i * 2), r, r);
            }
        }

        if (!_miss)
        {
            // 멈춘 뒤 등급 색으로 두근두근 빛난다.
            double pulse = Seg(t, 2.2, 2.6) * (0.55 + 0.45 * Math.Sin(t * 14));
            if (pulse > 0)
            {
                foreach (var (dx, dy) in Ring(2.5))
                    sprite.DrawSilhouette(ctx, box.Translate(new Vector(dx, dy)), pose, accent, pulse, scaling);
            }
        }
        else if (t > 2.2)
        {
            // 꽝: 여러 등급 색이 깜빡깜빡 바뀌다가 불발되어 꺼진다.
            double fade = 1 - Seg(t, 2.5, 2.95);
            if (fade > 0)
            {
                var skins = RewardCatalog.AvailableSkins;
                var flicker = skins[(int)(t * 14) % skins.Count].Accent;
                foreach (var (dx, dy) in Ring(2.5))
                    sprite.DrawSilhouette(ctx, box.Translate(new Vector(dx, dy)), pose, flicker, 0.9 * fade, scaling);
            }
        }
        DrawShadowCat(ctx, sprite, box, pose, scaling);

        double b = Seg(t, 2.0, 2.3);
        if (b > 0) DrawBubble(ctx, cx + 6, BarTop - size.Height - 26, Back(b), "?");

        if (_miss) return; // 꽝은 번쩍하지 않는다
        double flash = Seg(t, 2.75, 3.0);
        if (flash > 0)
            using (ctx.PushOpacity(flash))
                ctx.FillRectangle(White, new Rect(0, 0, width, DesignHeight));
    }

    /// <summary>꽝의 뒷부분: "!" 하고 놀라 폴짝 뛴 뒤 반대로 도망가고, "앗, 도망갔어요!"가 뜬다.</summary>
    private void DrawMissEscape(DrawingContext ctx, double width, double t, double scaling)
    {
        DrawDesk(ctx, width, 100);
        using (ctx.PushOpacity(0.35))
            ctx.FillRectangle(Black, new Rect(0, 0, width, BarTop));

        var sprite = SpriteRegistry.Get("cat");
        var size = sprite.Measure(RunnerHeight);
        if (t < 3.3)
        {
            double hop = Math.Sin(Seg(t, 3.0, 3.3) * Math.PI) * 12;
            var box = new Rect(width / 2 - size.Width / 2, BarTop - hop - size.Height, size.Width, size.Height);
            DrawShadowCat(ctx, sprite, box, new RunnerPose(1, 0.4, 0.8), scaling);
            DrawBubble(ctx, width / 2 + 6, box.Y - 26, 1, "!");
        }
        else
        {
            double q = Seg(t, 3.3, 4.0);
            if (q < 1)
            {
                // 점점 빨라지며 왼쪽 밖으로. 뒤(오른쪽)에 먼지가 인다.
                double cx = width / 2 - q * q * q * (width / 2 + 90);
                var box = new Rect(cx - size.Width / 2, BarTop - size.Height, size.Width, size.Height);
                DrawShadowCat(ctx, sprite, box, new RunnerPose(-1, _runPhase / 5 % 1, 1), scaling);
                for (int i = 0; i < 3; i++)
                {
                    double a = 1.6 * Hash(Math.Floor(t * 30) + i);
                    double r = 3 + i * 1.5;
                    using (ctx.PushOpacity(Math.Clamp(0.35 * a, 0, 1)))
                        ctx.DrawEllipse(Dust, null, new Point(box.Right + 6 + i * 9, BarTop - 4 - i * 2), r, r);
                }
            }
        }

        DrawDrops(ctx, width, t);

        double ta = Seg(t, 3.4, 3.75);
        if (ta > 0)
        {
            using (ctx.PushOpacity(ta))
            {
                TextAt(ctx, Loc.T("앗, 도망갔어요!", "Oops, it got away!"), 24, Colors.White, FontWeight.Bold, width / 2, 58 - 6 * (1 - ta));
                TextAt(ctx, MissNote(), 13, Color.FromArgb(184, 255, 255, 255), FontWeight.Medium, width / 2, 88);
            }
        }
    }

    private string MissNote()
    {
        if (_refund <= 0) return Loc.T("꽝 · 다음엔 꼭 잡아 봐요", "No luck · catch it next time");
        string n = GameArt.FormatCount(_refund);
        return _refund >= RewardCatalog.GachaRefundMax
            ? Loc.T($"깜짝 놀라 생선 {n}개를 몽땅 떨어뜨리고 갔어요!", $"So startled it dropped all {n} fish!")
            : Loc.T($"놀라서 생선 {n}개를 떨어뜨리고 갔어요", $"It dropped {n} fish in surprise");
    }

    /// <summary>
    /// 떨어뜨린 생선: 도망치는 순간 고양이 자리에서 튀어나와 작업표시줄에 톡 떨어지고,
    /// 잠시 뒤 하나씩 왼쪽 위(창 맨 위 생선 띠 쪽)로 날아가 무대 밖으로 나간다.
    /// </summary>
    private void DrawDrops(DrawingContext ctx, double width, double t)
    {
        double fishW = DropFishHeight * GameArt.FishAspect;
        var color = GameArt.Fish;
        for (int i = 0; i < _drops.Count; i++)
        {
            var (dx, height, tilt) = _drops[i];
            double delay = i * 0.04;
            double p = Seg(t, 3.3 + delay, 3.75 + delay);
            if (p <= 0) continue;
            double fly = Seg(t, 4.25 + i * 0.035, 4.7 + i * 0.035);
            if (fly >= 1) continue;

            double x = Lerp(width / 2, width / 2 + dx, p);
            double y = BarTop - 24 - Math.Sin(p * Math.PI) * height + p * 18;
            double angle = tilt * p;
            double land = Seg(t, 3.75 + delay, 3.95 + delay);
            if (land > 0)
            {
                y = BarTop - DropFishHeight / 2 - 1 - Math.Abs(Math.Sin(land * Math.PI)) * 6;
                if (fly <= 0)
                    using (ctx.PushOpacity(0.25))
                        ctx.DrawEllipse(MeterFill, null, new Point(x, BarTop - 1), 12, 2.5);
            }
            if (fly > 0)
            {
                // 살짝 위로 휘며 왼쪽 위 밖으로.
                double e = fly * fly;
                x = Lerp(x, 40, e);
                y = Lerp(y, -30, e) - Math.Sin(fly * Math.PI) * 30;
                angle = Lerp(angle, 0, e);
            }
            using (ctx.PushTransform(Matrix.CreateTranslation(-fishW / 2, -DropFishHeight / 2) * Matrix.CreateRotation(angle) * Matrix.CreateTranslation(x, y)))
                GameArt.DrawFish(ctx, new Rect(0, 0, fishW, DropFishHeight), color);
        }
    }

    /// <summary>어두운 바탕에서도 모양이 보이게 옅은 테두리를 두른 검은 실루엣.</summary>
    private static void DrawShadowCat(DrawingContext ctx, IRunnerSprite sprite, Rect box, RunnerPose pose, double scaling)
    {
        foreach (var (dx, dy) in Ring(1.2))
            sprite.DrawSilhouette(ctx, box.Translate(new Vector(dx, dy)), pose, Colors.White, 0.22, scaling);
        sprite.DrawSilhouette(ctx, box, pose, Shadow, 1, scaling);
    }

    /// <summary>머리 위 말풍선("?", "!"). (x, y)가 풍선 가운데, k는 튀어나오는 크기.</summary>
    private void DrawBubble(DrawingContext ctx, double x, double y, double k, string text)
    {
        using (ctx.PushTransform(Matrix.CreateScale(k, k) * Matrix.CreateTranslation(x, y)))
        {
            ctx.DrawEllipse(White, null, new Point(0, 0), 16, 16);
            ctx.DrawGeometry(White, null, BubbleTail);
            TextAt(ctx, text, 20, Color.FromRgb(0x20, 0x25, 0x30), FontWeight.Bold, 0, 1);
        }
    }

    private void DrawShowing(DrawingContext ctx, double width, double t, double scaling)
    {
        if (RewardCatalog.FindSkin(_result) is not { } info) return;
        var brushes = BrushesFor(info);
        DrawDesk(ctx, width, null);
        using (ctx.PushOpacity(0.35))
            ctx.FillRectangle(Black, new Rect(0, 0, width, BarTop));

        ctx.DrawEllipse(brushes.Glow, null, new Point(width / 2, 230), 170, 170);
        using (ctx.PushTransform(Matrix.CreateRotation(t * 0.25) * Matrix.CreateTranslation(width / 2, 230)))
            ctx.DrawGeometry(brushes.Ray, null, Rays);
        DrawTwinkles(ctx, width, t, brushes.Accent);

        // 발밑을 축으로 톡 튀어나오듯 커진다.
        double k = Back(Seg(t, 0.05, 0.5));
        if (k > 0.01)
        {
            var pop = Matrix.CreateTranslation(-width / 2, -BarTop) * Matrix.CreateScale(k, k) * Matrix.CreateTranslation(width / 2, BarTop);
            using (ctx.PushTransform(pop))
                _showcase.Draw(ctx, width / 2, BarTop, ShowcaseHeight, info.Skin, RewardCatalog.ShowcaseColor(info.Skin), ShowcaseUsage, scaling);
        }

        double ta = Seg(t, 0.25, 0.6);
        if (ta > 0)
        {
            using (ctx.PushOpacity(ta))
            {
                TextAt(ctx, new string('★', info.Stars) + new string('☆', 4 - info.Stars), 15, info.Accent, FontWeight.Bold, width / 2, 30);
                TextAt(ctx, info.Name, 24, Colors.White, FontWeight.Bold, width / 2, 58 - 6 * (1 - ta));
                TextAt(ctx, $"{info.Tier} · NEW", 12, Color.FromArgb(179, 255, 255, 255), FontWeight.Medium, width / 2, 84);
            }
        }

        double flash = 1 - Seg(t, 0, 0.35);
        if (flash > 0)
            using (ctx.PushOpacity(flash))
                ctx.FillRectangle(White, new Rect(0, 0, width, DesignHeight));
    }

    /// <summary>바탕화면 + 작업표시줄. cpu가 있으면 왼쪽 위에 CPU 막대를 띄운다. icons가 false면 회색 앱 아이콘을 빼고 그린다.</summary>
    private void DrawDesk(DrawingContext ctx, double width, double? cpu, bool icons = true)
    {
        ctx.FillRectangle(DeskBrush, new Rect(0, 0, width, DesignHeight));
        ctx.FillRectangle(BarBrush, new Rect(0, BarTop, width, DesignHeight - BarTop));
        ctx.FillRectangle(BarLine, new Rect(0, BarTop, width, 1));
        if (icons)
            for (int i = 0; i < 6; i++)
                ctx.DrawRectangle(IconBrush, null, IconRect(width, 6, i), 5, 5);

        if (cpu is not { } c) return;
        ctx.DrawRectangle(MeterBack, null, new Rect(14, 14, 120, 36), 8, 8);
        var label = Color.FromArgb(204, 255, 255, 255);
        var cpuText = Text("CPU", 11, label, FontWeight.Bold);
        ctx.DrawText(cpuText, new Point(24, 26 - cpuText.Height / 2));
        var pct = Text($"{Math.Round(c):0}%", 11, label, FontWeight.Bold);
        ctx.DrawText(pct, new Point(124 - pct.Width, 26 - pct.Height / 2));
        ctx.DrawRectangle(MeterTrack, null, new Rect(24, 36, 100, 6), 3, 3);
        ctx.DrawRectangle(c > 80 ? MeterHot : MeterFill, null, new Rect(24, 36, Math.Max(6, c), 6), 3, 3);
    }

    private static void DrawTwinkles(DrawingContext ctx, double width, double t, IImmutableBrush accentBrush)
    {
        for (int i = 0; i < 14; i++)
        {
            double k = Math.Max(0, Math.Sin(t * 2.4 + i * 1.7));
            if (k <= 0) continue;
            double x = Hash(i + 3) * width, y = Hash(i + 33) * DesignHeight * 0.7 + 10, s = 1.5 + 2.5 * k;
            bool white = i % 3 == 0;
            using (ctx.PushOpacity((white ? 0.8 : 0.7) * k))
            {
                var brush = white ? White : accentBrush;
                ctx.FillRectangle(brush, new Rect(x - s / 2, y - 0.6, s, 1.2));
                ctx.FillRectangle(brush, new Rect(x - 0.6, y - s / 2, 1.2, s));
            }
        }
    }

    // ───────────────────────── 파티클 ─────────────────────────

    private sealed class Particle
    {
        public double X, Y, Vx, Vy, Life, MaxLife, Size;
        public bool White;
    }

    private RunnerSkin _particleSkin;

    private void Burst(double x, double y, Color color)
    {
        _particleSkin = _result;
        for (int i = 0; i < 50; i++)
        {
            double angle = Random.Shared.NextDouble() * Math.PI * 2;
            double speed = 260 * (0.3 + Random.Shared.NextDouble() * 0.9);
            _particles.Add(new Particle
            {
                X = x, Y = y, Vx = Math.Cos(angle) * speed, Vy = Math.Sin(angle) * speed - 60,
                MaxLife = 0.6 + Random.Shared.NextDouble() * 0.7, Size = 1.5 + Random.Shared.NextDouble() * 3,
                White = Random.Shared.NextDouble() < 0.3,
            });
        }
    }

    private void DrawParticles(DrawingContext ctx)
    {
        if (_particles.Count == 0) return;
        var accent = RewardCatalog.FindSkin(_particleSkin) is { } info ? BrushesFor(info).Accent : White;
        foreach (var q in _particles)
        {
            using (ctx.PushOpacity(1 - q.Life / q.MaxLife))
                ctx.FillRectangle(q.White ? White : accent, new Rect(q.X - q.Size / 2, q.Y - q.Size / 2, q.Size, q.Size));
        }
    }

    // ───────────────────────── 도우미 ─────────────────────────

    private (IImmutableBrush Accent, IImmutableBrush Glow, IImmutableBrush Ray) BrushesFor(SkinInfo info)
    {
        if (_skinBrushes.TryGetValue(info.Skin, out var b)) return b;
        b = (new ImmutableSolidColorBrush(info.Accent), Glow(info.Accent, 0.45), new ImmutableSolidColorBrush(info.Accent, 0.05));
        _skinBrushes[info.Skin] = b;
        return b;
    }

    private static IImmutableBrush Glow(Color color, double alpha) => new RadialGradientBrush
    {
        GradientStops =
        {
            new GradientStop(Color.FromArgb((byte)(255 * alpha), color.R, color.G, color.B), 0),
            new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 1),
        },
    }.ToImmutable();

    private FormattedText Text(string text, double size, Color color, FontWeight weight)
    {
        var key = (text, size, color.ToUInt32(), weight);
        if (_texts.TryGetValue(key, out var ft)) return ft;
        if (_texts.Count > 64) _texts.Clear();
        ft = GameArt.Format(text, size, color, weight);
        _texts[key] = ft;
        return ft;
    }

    /// <summary>글자 가운데를 (x, y)에 맞춘다.</summary>
    private void TextAt(DrawingContext ctx, string text, double size, Color color, FontWeight weight, double x, double y)
    {
        var ft = Text(text, size, color, weight);
        ctx.DrawText(ft, new Point(x - ft.Width / 2, y - ft.Height / 2));
    }

    private static IEnumerable<(double, double)> Ring(double d)
    {
        yield return (d, 0);
        yield return (-d, 0);
        yield return (0, d);
        yield return (0, -d);
    }

    private static Geometry BuildRays()
    {
        var g = new StreamGeometry();
        using var c = g.Open();
        for (int i = 0; i < 12; i++)
        {
            double a = i * Math.PI / 6;
            Point Rot(double x, double y) => new(x * Math.Cos(a) - y * Math.Sin(a), x * Math.Sin(a) + y * Math.Cos(a));
            c.BeginFigure(new Point(0, 0), true);
            c.LineTo(Rot(-26, -420));
            c.LineTo(Rot(26, -420));
            c.EndFigure(true);
        }
        return g;
    }

    private static Geometry BuildTail()
    {
        var g = new StreamGeometry();
        using var c = g.Open();
        c.BeginFigure(new Point(-5, 12), true);
        c.LineTo(new Point(-10, 22));
        c.LineTo(new Point(4, 14));
        c.EndFigure(true);
        return g;
    }

    private static double Seg(double t, double a, double b) => Math.Clamp((t - a) / (b - a), 0, 1);
    private static double Lerp(double a, double b, double t) => a + (b - a) * t;
    private static double Out(double t) => 1 - Math.Pow(1 - t, 3);
    private static double InOut(double t) => t < 0.5 ? 4 * t * t * t : 1 - Math.Pow(-2 * t + 2, 3) / 2;

    private static double Back(double t)
    {
        const double c1 = 1.70158, c3 = c1 + 1;
        return 1 + c3 * Math.Pow(t - 1, 3) + c1 * Math.Pow(t - 1, 2);
    }

    /// <summary>같은 n이면 늘 같은 0~1 값. 반짝이 자리처럼 프레임마다 흔들리면 안 되는 무작위에 쓴다.</summary>
    private static double Hash(double n)
    {
        double x = Math.Sin(n * 127.1 + 311.7) * 43758.5453;
        return x - Math.Floor(x);
    }
}
