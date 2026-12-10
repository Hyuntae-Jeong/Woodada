using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using Woodada.Core;
using Woodada.Rendering;
using Woodada.Rewards;
using Woodada.Settings;
using Woodada.Sprites;

namespace Woodada.UI;

/// <summary>
/// 한정 판매 탭 맨 위 무대: 눈 내리는 밤, 루돌프냥이 썰매를 끌고 산타냥이 타고 제자리에서 달린다.
/// 썰매는 작업표시줄보다 자주(몇 초마다) 하늘로 떠서 나는 모습까지 보여 준다. 왼쪽 위에 판매 기간을 적는다.
/// 썰매는 오버레이와 같은 코드(SledTeam·SkinPainter)로 그려서 작업표시줄에서 보는 모습과 같다.
/// </summary>
internal sealed class SledStage : Control
{
    // 가장 빨라도 초당 몸 길이 7개라, 이 길이를 다 달리려면 몇 주가 걸린다(TreadmillRunner와 같다).
    private static readonly Runway Endless = new(0, 1_000_000_000, 0, HangBelow: false);
    private const double TeamHeight = 50;
    private const double GroundInset = 30;
    /// <summary>루돌프냥 쪽 사용률이 한 번 오르내리는 시간(초). 썰매 속도가 조금씩 바뀌어 보이게 한다.</summary>
    private const double UsageCycle = 16;

    private static readonly IImmutableBrush Sky = new ImmutableLinearGradientBrush(
        new[] { new ImmutableGradientStop(0, Color.FromRgb(0x0C, 0x16, 0x30)), new ImmutableGradientStop(1, Color.FromRgb(0x23, 0x39, 0x5F)) },
        1, null, null, GradientSpreadMethod.Pad, new RelativePoint(0, 0, RelativeUnit.Relative), new RelativePoint(0, 1, RelativeUnit.Relative));
    private static readonly IImmutableBrush Ground = new ImmutableSolidColorBrush(Color.FromRgb(0x16, 0x16, 0x16));
    private static readonly IImmutableBrush GroundLine = new ImmutableSolidColorBrush(Color.FromArgb(20, 255, 255, 255));
    private static readonly IImmutableBrush GroundDash = new ImmutableSolidColorBrush(Color.FromArgb(18, 255, 255, 255));
    private static readonly IImmutableBrush PillBack = new ImmutableSolidColorBrush(Color.FromArgb(72, 0xE8, 0xB5, 0x3A));
    private static readonly Color PillText = Color.FromRgb(0xFF, 0xE7, 0xA6);

    private readonly RunnerInstance _deer, _santa;
    private readonly RunnerInstance[] _runners;
    private readonly SledTeam _sled = new() { Demo = true };
    private readonly List<RunnerFrame> _frames = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly (double X, double Y, double R, double Speed, double Phase)[] _stars;
    private readonly double[] _flakeX, _flakeY, _flakeR, _flakeV;
    private double _last = double.NaN;

    public SledStage()
    {
        // 루돌프냥은 순록처럼 갈색, 산타냥은 하양(냥뽑기 무대·도감과 같은 몸색).
        _deer = new RunnerInstance(new RunnerConfig
        {
            Id = "sale-deer", Metric = MetricKind.Cpu, SpriteId = "cat", Enabled = true,
            Skin = RunnerSkins.ToId(RunnerSkin.Rudolph), Color = ColorUtil.ToHex(RewardCatalog.ShowcaseColor(RunnerSkin.Rudolph)),
        }, SpriteRegistry.Get("cat"));
        _santa = new RunnerInstance(new RunnerConfig
        {
            Id = "sale-santa", Metric = MetricKind.Memory, SpriteId = "cat", Enabled = true,
            Skin = RunnerSkins.ToId(RunnerSkin.Santa), Color = ColorUtil.ToHex(RewardCatalog.ShowcaseColor(RunnerSkin.Santa)),
        }, SpriteRegistry.Get("cat"));
        foreach (var r in new[] { _deer, _santa })
        {
            r.HeightOverride = TeamHeight;
            r.State.Direction = 1;
        }
        // 무대는 잠깐 보고 마니 산타냥은 선물을 자주 던진다.
        _santa.Christmas.Demo = true;
        _runners = new[] { _deer, _santa };

        var rng = new Random(1225);
        _stars = Enumerable.Range(0, 46).Select(_ => (rng.NextDouble(), rng.NextDouble() * 0.7, 1 + rng.NextDouble() * 1.2,
            1 + rng.NextDouble() * 2.5, rng.NextDouble() * Math.PI * 2)).ToArray();
        const int flakes = 40;
        _flakeX = new double[flakes];
        _flakeY = new double[flakes];
        _flakeR = new double[flakes];
        _flakeV = new double[flakes];
        for (int i = 0; i < flakes; i++)
        {
            _flakeX[i] = rng.NextDouble();
            _flakeY[i] = rng.NextDouble();
            _flakeR[i] = 0.8 + rng.NextDouble() * 1.6;
            _flakeV[i] = 10 + rng.NextDouble() * 18;
        }

        _timer.Tick += (_, _) =>
        {
            if (IsEffectivelyVisible) InvalidateVisual();
        };
        AttachedToVisualTree += (_, _) => _timer.Start();
        DetachedFromVisualTree += (_, _) => _timer.Stop();
    }

    /// <summary>왼쪽 위 큰 글씨(판매 이름)와 그 아래 작은 글씨(기간·남은 날).</summary>
    public string Title { get; set; } = "";
    public string Subtitle { get; set; } = "";

    public override void Render(DrawingContext ctx)
    {
        var box = new Rect(Bounds.Size);
        if (box.Width <= 0 || box.Height <= 0) return;
        double scaling = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        double now = _clock.Elapsed.TotalSeconds;
        // 가려져 있던 동안은 몰아서 달리지 않는다.
        double dt = double.IsNaN(_last) ? 0 : Math.Min(0.1, now - _last);
        _last = now;

        // 루돌프냥 쪽(CPU)은 25%에서 75% 사이를 오르내린다(나는 것은 사용률과 상관없다). 산타냥 쪽은 시연이라 선물을 일정하게 던진다.
        double deerUsage = 50 - 25 * Math.Cos(now * Math.PI * 2 / UsageCycle);
        _deer.Update(dt, deerUsage, Endless);
        _santa.Update(dt, 55, Endless);
        _sled.Step(dt, _runners);

        double floorY = box.Height - GroundInset;
        using (ctx.PushClip(box))
        {
            DrawBackdrop(ctx, box, floorY, now, dt);

            // 썰매 한 벌(썰매 뒤 끝 ~ 루돌프냥 코)이 무대 가운데보다 조금 오른쪽에 오게 당겨 그린다.
            double w = _deer.BodySize.Width;
            double center = _sled.Active ? (_deer.State.X + w / 2 + _sled.SledX) / 2 : _deer.State.X + w / 2;
            double originX = center - box.Width * 0.56;
            _frames.Clear();
            SkinPainter.AddSled(_frames, _sled, originX, floorY, lightBackground: false);
            SkinPainter.Draw(ctx, _frames, scaling);

            DrawTexts(ctx, box);
        }
    }

    private void DrawBackdrop(DrawingContext ctx, Rect box, double floorY, double now, double dt)
    {
        ctx.FillRectangle(Sky, new Rect(0, 0, box.Width, floorY));
        foreach (var (x, y, r, speed, phase) in _stars)
        {
            double alpha = 0.25 + 0.3 * (0.5 + 0.5 * Math.Sin(now * speed + phase));
            ctx.FillRectangle(new ImmutableSolidColorBrush(Color.FromArgb((byte)(alpha * 255), 255, 255, 255)),
                new Rect(x * box.Width, y * floorY, r, r));
        }

        // 내리는 눈. 썰매가 오른쪽으로 달리니 눈은 조금씩 왼쪽으로 밀린다.
        double drift = _deer.State.Speed * 0.12 * dt;
        var flake = new ImmutableSolidColorBrush(Color.FromArgb(170, 0xF4, 0xF8, 0xFF));
        for (int i = 0; i < _flakeX.Length; i++)
        {
            _flakeY[i] += _flakeV[i] * dt / Math.Max(1, floorY);
            _flakeX[i] -= (drift + Math.Sin(now * 0.9 + i) * 4 * dt) / Math.Max(1, box.Width);
            if (_flakeY[i] > 1) _flakeY[i] -= 1;
            if (_flakeX[i] < 0) _flakeX[i] += 1;
            if (_flakeX[i] > 1) _flakeX[i] -= 1;
            ctx.DrawEllipse(flake, null, new Point(_flakeX[i] * box.Width, _flakeY[i] * floorY), _flakeR[i], _flakeR[i]);
        }

        ctx.FillRectangle(Ground, new Rect(0, floorY, box.Width, box.Height - floorY));
        ctx.FillRectangle(GroundLine, new Rect(0, floorY, box.Width, 1));
        // 바닥 줄무늬가 지나가서 제자리에서도 달리는 것처럼 보인다.
        const double gap = 56;
        double offset = _deer.Odometer % gap;
        for (double x = -offset; x < box.Width; x += gap)
            ctx.FillRectangle(GroundDash, new Rect(x, floorY + 12, 22, 2));
    }

    private void DrawTexts(DrawingContext ctx, Rect box)
    {
        if (Title.Length > 0) ctx.DrawText(GameArt.Format(Title, GameArt.FontTotal + 2, Colors.White, FontWeight.Bold), new Point(16, 14));
        if (Subtitle.Length > 0)
            ctx.DrawText(GameArt.Format(Subtitle, GameArt.FontBody, Color.FromArgb(200, 255, 255, 255)), new Point(16, 40));

        string state = _sled.Lift > 0.5 ? Loc.T("하늘을 나는 중", "Flying") : Loc.T("썰매 끄는 중", "Pulling the sled");
        var label = GameArt.Format(state, GameArt.FontSmall, PillText, FontWeight.Bold);
        double pw = label.Width + 20, ph = 22, px = box.Width - 14 - pw, py = 14;
        ctx.DrawRectangle(PillBack, null, new Rect(px, py, pw, ph), ph / 2, ph / 2);
        ctx.DrawText(label, new Point(px + 10, py + (ph - label.Height) / 2));
    }
}
