// Copyright (c) 2026 Hyuntae Jeong. All rights reserved.
// 이 파일은 Woodada 스페셜 스킨 디자인으로, MIT License 적용 대상이 아닙니다. 사용 조건은 같은 폴더의 LICENSE를 보세요.
// This file is a Woodada special skin design and is NOT covered by the MIT License. See LICENSE in this folder.

using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Woodada.Core;
using Woodada.Rendering;
using Woodada.Rewards;
using Woodada.Settings;
using Woodada.UI;

namespace Woodada.Sprites;

/// <summary>
/// 산타냥·루돌프냥 등장 연출(SkinReveal). 눈 내리는 크리스마스 밤, 커다란 달.
/// 1. 깜깜한 데서 별·달·눈이 밝아진다. 멀리 오른쪽 하늘에 빨간 코가 반짝인다.
/// 2. 루돌프냥이 끄는 썰매가 조그맣게 달 앞을 오른쪽에서 왼쪽으로 가로지르며 반짝이 꼬리를 남긴다.
/// 3. 왼쪽 위에서 크게 돌아 들어와 비스듬히 내려오고, 썰매 날이 눈밭에 닿으면 눈보라와 반짝임이 터진다.
/// 4. 눈밭을 달리고(제자리), 산타냥이 선물을 던져 색종이가 터진다. 위에 NEW 간판이 켜지고 글·버튼이 올라온다(SkinReveal 공통).
/// 썰매·두 고양이는 오버레이와 같은 코드(SledTeam·SkinPainter)로 그린다. 썰매 한 벌을 한 덩어리로 옮기고 키워서 날게 한다.
/// </summary>
internal sealed class ChristmasReveal : SkinReveal
{
    private static readonly Runway Endless = new(0, 1_000_000_000, 0, HangBelow: false);
    /// <summary>썰매 한 벌 키(루돌프냥 몸 키, 시안 단위). 가까이 내려앉았을 때 크기다.</summary>
    private const double TeamH = 108;
    private const double FloorY = 408, Cx = DesignWidth / 2;
    /// <summary>루돌프냥 쪽 사용률. 70%를 넘어 코가 반짝반짝 깜빡이고 앞길을 비추고 방울에서 음표가 나온다.</summary>
    private const double DeerUsage = 74;

    /// <summary>멀리 달 앞을 지나가는 때, 돌아 들어와 내려앉는 때, 썰매를 땅에 내리기 시작하는 때.</summary>
    private const double PassFrom = 0.9, PassTo = 2.75, SwoopFrom = 2.95, SwoopTo = 4.1, LandFrom = 3.75;

    private static readonly Point Moon = new(478, 204);
    private const double MoonR = 80;

    private static readonly Color Gold = Color.FromRgb(0xF2, 0xC1, 0x4E);
    private static readonly Color NoseRed = Color.FromRgb(255, 60, 55);
    private static readonly Color SkyTop = Color.FromRgb(0x05, 0x08, 0x16), SkyBottom = Color.FromRgb(0x18, 0x26, 0x48);
    private static readonly Color SnowTop = Color.FromRgb(0x3E, 0x52, 0x7E), SnowBottom = Color.FromRgb(0x10, 0x18, 0x2E);

    private static readonly (double X, double Y, double R, double Speed, double Phase)[] Stars;
    private static readonly (double X, double H, double W)[] Pines;

    static ChristmasReveal()
    {
        var rng = new Random(1225);
        Stars = Enumerable.Range(0, 90).Select(_ => (rng.NextDouble() * DesignWidth, rng.NextDouble() * 330, 0.5 + rng.NextDouble() * 1.3,
            1 + rng.NextDouble() * 2.5, rng.NextDouble() * Math.PI * 2)).ToArray();
        Pines = Enumerable.Range(0, 16).Select(i => (i * 47 + rng.NextDouble() * 30 - 20, 26 + rng.NextDouble() * 34, 0.36 + rng.NextDouble() * 0.12))
            .ToArray();
    }

    private RunnerInstance _deer = null!, _santa = null!;
    private RunnerInstance[] _runners = null!;
    private SledTeam _sled = null!;
    private readonly List<RunnerFrame> _frames = new();
    private readonly List<Flake> _flakes = new();
    private readonly List<Puff> _puffs = new();
    private double _trailAcc, _groundScroll;
    private bool _touched;

    protected override double CtaAt => 5.05;
    protected override Color Accent => Gold;
    protected override Color Backdrop => SnowBottom;

    protected override int Price => RewardCatalog.LimitedPrice;
    protected override string Headline => Loc.T("크리스마스 고양이가 왔어요!", "Christmas cats are here!");
    protected override string Subline => Loc.T("한정 판매에서 12월 동안만 만날 수 있어요", "Only in the limited sale, through December");
    protected override string ReadyNote => Loc.T("지금 바로 데려올 수 있어요!", "You can bring one home now!");
    protected override string PrimaryReady => Loc.T("지금 데려오러 가기", "Get one now");
    protected override string PrimaryGo => Loc.T("한정 판매 보러 가기", "See the limited sale");

    private sealed class Flake
    {
        public double X, Y, R, V, Sway, Phase;
        public bool Near;
    }

    private sealed class Puff
    {
        public double X, Y, Vx, Vy, R, Age, Life;
    }

    protected override void Reset()
    {
        // 루돌프냥은 순록처럼 갈색, 산타냥은 하양(냥뽑기 무대·도감·한정 판매 무대와 같은 몸색).
        _deer = new RunnerInstance(new RunnerConfig
        {
            Id = "reveal-deer", Metric = MetricKind.Cpu, SpriteId = "cat", Enabled = true,
            Skin = RunnerSkins.ToId(RunnerSkin.Rudolph), Color = ColorUtil.ToHex(RewardCatalog.ShowcaseColor(RunnerSkin.Rudolph)),
        }, SpriteRegistry.Get("cat"));
        _santa = new RunnerInstance(new RunnerConfig
        {
            Id = "reveal-santa", Metric = MetricKind.Memory, SpriteId = "cat", Enabled = true,
            Skin = RunnerSkins.ToId(RunnerSkin.Santa), Color = ColorUtil.ToHex(RewardCatalog.ShowcaseColor(RunnerSkin.Santa)),
        }, SpriteRegistry.Get("cat"));
        foreach (var r in new[] { _deer, _santa })
        {
            r.HeightOverride = TeamH;
            r.State.Direction = 1;
        }
        _santa.Christmas.Demo = true;
        _runners = new[] { _deer, _santa };
        // 장면 전체에 눈이 내리니 썰매 둘레 눈은 끈다.
        _sled = new SledTeam { HoldFlight = true, Snowfall = false };

        // 처음부터 날고 있고 다리·코가 제 박자에 있게 미리 조금 돌려 둔다. 그동안 흘린 반짝이·선물은 지운다.
        for (int i = 0; i < 150; i++) Advance(1 / 60.0);
        _sled.Flecks.Clear();
        _deer.Christmas.ClearBits();
        _santa.Christmas.ClearBits();
        // 첫 선물은 내려앉은 바로 뒤에 던진다(그 뒤로는 시연 간격).
        _santa.Christmas.GiftDue = 4.75;

        _flakes.Clear();
        for (int i = 0; i < 130; i++)
        {
            bool near = i % 9 == 0;
            double depth = Rng.NextDouble();
            _flakes.Add(new Flake
            {
                X = Rng.NextDouble() * DesignWidth, Y = Rng.NextDouble() * DesignHeight, Near = near,
                R = near ? 2.4 + Rng.NextDouble() * 1.6 : 0.6 + depth * 1.4,
                V = near ? 70 + Rng.NextDouble() * 30 : 18 + depth * 34,
                Sway = 6 + Rng.NextDouble() * 14, Phase = Rng.NextDouble() * Math.PI * 2,
            });
        }
        _puffs.Clear();
        _trailAcc = _groundScroll = 0;
        _touched = false;
    }

    private void Advance(double dt)
    {
        _deer.Update(dt, DeerUsage, Endless);
        _santa.Update(dt, 55, Endless);
        _sled.Step(dt, _runners);
    }

    protected override void Update(double dt)
    {
        if (T >= LandFrom) _sled.HoldFlight = false;
        Advance(dt);

        foreach (var f in _flakes)
        {
            f.Y += f.V * dt;
            // 썰매가 내려앉아 달리면 눈이 조금 왼쪽으로 밀린다.
            f.X += (Math.Sin(T * 0.8 + f.Phase) * f.Sway - (_touched ? f.V * 0.5 : 0)) * dt;
            if (f.Y > DesignHeight + 6) { f.Y -= DesignHeight + 12; f.X = Rng.NextDouble() * DesignWidth; }
            if (f.X < -6) f.X += DesignWidth + 12;
            if (f.X > DesignWidth + 6) f.X -= DesignWidth + 12;
        }

        for (int i = _puffs.Count - 1; i >= 0; i--)
        {
            var p = _puffs[i];
            p.Age += dt;
            if (p.Age >= p.Life) { _puffs.RemoveAt(i); continue; }
            double drag = Math.Pow(0.08, dt);
            p.Vx *= drag;
            p.Vy = p.Vy * drag + 60 * dt;
            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;
        }

        // 날고 있는 동안 썰매 뒤 끝에서 반짝이 꼬리를 흘린다(시안 좌표라 썰매가 움직인 길에 남는다).
        var team = TeamMatrix();
        if (Flying && Scale > 0)
        {
            _trailAcc += dt * 55;
            while (_trailAcc >= 1)
            {
                _trailAcc--;
                var back = team.Transform(SledBack());
                var c = Rng.NextDouble() < 0.5 ? Gold : White;
                double s = Scale;
                AddGlint(back.X + (Rng.NextDouble() - 0.5) * 10 * s, back.Y + (Rng.NextDouble() - 0.5) * 8 * s,
                    (3 + Rng.NextDouble() * 6) * Math.Max(0.6, s), 0.5 + Rng.NextDouble() * 0.5, 0, c);
            }
        }

        // 썰매 날이 눈밭에 닿았다: 눈보라 + 반짝임.
        if (!_touched && T > LandFrom && _sled.Lift < 0.16)
        {
            _touched = true;
            var sled = team.Transform(new Point(_sled.SledX - TeamCenter, 0));
            var deer = team.Transform(new Point(_deer.State.X + _deer.BodySize.Width * 0.6 - TeamCenter, 0));
            foreach (var at in new[] { sled, deer })
                for (int i = 0; i < 26; i++)
                {
                    double ang = -Math.PI / 2 + (Rng.NextDouble() - 0.5) * 2.6, v = 60 + Rng.NextDouble() * 170;
                    _puffs.Add(new Puff
                    {
                        X = at.X + (Rng.NextDouble() - 0.5) * 70, Y = at.Y - 2, Vx = Math.Cos(ang) * v, Vy = Math.Sin(ang) * v * 0.7,
                        R = 3 + Rng.NextDouble() * 7, Life = 0.6 + Rng.NextDouble() * 0.6,
                    });
                }
            for (int i = 0; i < 18; i++)
                AddSpark(sled.X + (Rng.NextDouble() - 0.5) * 60, sled.Y - 6, 120 + Rng.NextDouble() * 200,
                    -Math.PI / 2 + (Rng.NextDouble() - 0.5) * 2.2, 0.45 + Rng.NextDouble() * 0.35);
            GlintBurst(new Rect(Cx - 190, FloorY - 150, 380, 150), 14);
        }

        // 내려앉은 뒤에는 바닥이 지나가서 제자리에서도 달리는 것처럼 보인다.
        if (_touched) _groundScroll += _deer.State.Speed * dt;
    }

    private bool Flying => _sled.Lift > 0.3;

    /// <summary>썰매 한 벌 가운데(썰매 뒤 끝 ~ 루돌프냥 코의 가운데쯤, 트랙 X). 이 자리를 무대 위 한 점에 놓는다.</summary>
    private double TeamCenter => (_deer.State.X + _deer.BodySize.Width / 2 + _sled.SledX) / 2;

    /// <summary>썰매 뒤 끝(썰매 한 벌 좌표: 가운데가 0, 바닥이 0).</summary>
    private Point SledBack() =>
        new(_sled.SledX - TeamCenter - _sled.Dir * 54 * _sled.Unit, _sled.SledY - 4 * _sled.Unit);

    // ───────────────────────── 썰매가 가는 길 ─────────────────────────

    /// <summary>지금 썰매 한 벌을 놓을 자리(바닥 가운데), 크기, 좌우(1 오른쪽, -1 왼쪽), 기울기. 보이지 않으면 크기 0.</summary>
    private (Point At, double Scale, int Facing, double Tilt) Pose(double t)
    {
        if (t < PassFrom - 0.05) return (default, 0, 1, 0);
        if (t < PassTo)
        {
            // 멀리 작게: 오른쪽 밖에서 달 앞을 지나 왼쪽 밖으로. 살짝 올라갔다 내려오는 둥근 길.
            double p = Seg(t, PassFrom, PassTo);
            double x = 790 - 960 * p, y = 268 - 64 * Math.Sin(Math.PI * p);
            double s = 0.3 + 0.06 * p;
            double tilt = -0.18 * Math.Cos(Math.PI * p);
            return (new Point(x, y), s, -1, tilt);
        }
        if (t < SwoopFrom) return (default, 0, 1, 0);
        {
            // 가까이 크게: 왼쪽 위에서 들어와 비스듬히 내려와 가운데에 내려앉는다.
            double p = Seg(t, SwoopFrom, SwoopTo);
            double ex = EaseOut(p), ey = EaseInOut(p);
            double x = -250 + (Cx - -250) * ex, y = 150 + (FloorY - 150) * ey;
            double s = 0.6 + 0.4 * EaseOut(p);
            // 내려오는 만큼 앞으로 기울였다가 내려앉으며 펴진다.
            double tilt = 0.22 * Math.Sin(Math.PI * Math.Min(1, p * 1.15));
            return (new Point(x, y), s, 1, tilt);
        }
    }

    private double Scale => Pose(T).Scale;

    /// <summary>썰매 한 벌 좌표(가운데·바닥이 0) → 시안 좌표. 그릴 때와 입자 뿌릴 때 같은 자리를 쓰게 시간으로만 정한다.</summary>
    private Matrix TeamMatrix()
    {
        var (at, s, facing, tilt) = Pose(T);
        return Matrix.CreateScale(facing * s, s) * Matrix.CreateRotation(facing * tilt) * Matrix.CreateTranslation(at.X, at.Y);
    }

    // ───────────────────────── 그림 ─────────────────────────

    protected override void DrawScene(DrawingContext ctx)
    {
        double dawn = EaseOut(Seg(T, 0, 1.1));
        Background(ctx, SkyTop, SkyBottom);
        DrawStars(ctx, dawn);
        DrawMoon(ctx, dawn);
        DrawFlakes(ctx, near: false, dawn);
        DrawHills(ctx);

        // 멀리 빨간 코: 썰매가 오기 전에 오른쪽 하늘에서 반짝반짝.
        double tease = Seg(T, 0.35, 0.55) * (1 - Seg(T, PassFrom + 0.1, PassFrom + 0.3));
        if (tease > 0)
        {
            double blink = 0.5 + 0.5 * Math.Max(0, Math.Sin(T * Math.PI * 2 * 2.2) * 2.5 + 0.5);
            var at = new Point(668, 262);
            Bloom(ctx, at, 26, 26, NoseRed, 0.55 * tease * blink);
            Bloom(ctx, at, 6, 6, Color.FromRgb(255, 200, 200), 0.9 * tease * blink);
        }

        DrawGlints(ctx);
        DrawTeam(ctx);
        DrawPuffs(ctx);
        DrawSparks(ctx);
        DrawFlakes(ctx, near: true, dawn);
        Vignette(ctx, 0.55);
        if (dawn < 1)
            ctx.FillRectangle(new ImmutableSolidColorBrush(WithAlpha(Colors.Black, 1 - dawn)),
                new Rect(-DesignWidth, -DesignHeight, DesignWidth * 3, DesignHeight * 3));
    }

    private void DrawTeam(DrawingContext ctx)
    {
        double s = Scale;
        if (s <= 0) return;
        _frames.Clear();
        SkinPainter.AddSled(_frames, _sled, TeamCenter, 0, lightBackground: false);
        var team = TeamMatrix();

        // 내려앉은 썰매 둘레를 따뜻하게 밝힌다.
        double warm = Seg(T, SwoopTo - 0.3, SwoopTo + 0.6);
        if (warm > 0) Bloom(ctx, new Point(Cx, FloorY - 50), 320, 150, Gold, 0.12 * warm);
        // 썰매 그림자
        if (_touched || T > SwoopFrom)
        {
            double lift = _sled.Lift;
            var shadow = team.Transform(new Point(0, 0));
            ctx.DrawEllipse(new ImmutableSolidColorBrush(WithAlpha(Color.FromRgb(0x05, 0x08, 0x14), 0.35 * (1 - 0.6 * lift) * Seg(T, SwoopTo - 0.6, SwoopTo))),
                null, new Point(shadow.X, FloorY + 4), 190 * s, 9 * s);
        }

        using (ctx.PushTransform(team))
            SkinPainter.Draw(ctx, _frames, Scaling * s);

        // 멀리 있을 때는 코가 작아서, 코에 빛을 더 얹어 빨간 점이 반짝이는 게 보이게 한다.
        double far = 1 - Seg(s, 0.5, 0.8);
        if (far > 0 && NoseOf() is { } nose)
        {
            var p = team.Transform(nose);
            double blink = 0.55 + 0.45 * Math.Max(0, Math.Sin(T * Math.PI * 2 * 2.2) * 2.5 + 0.5);
            Bloom(ctx, p, 22, 22, NoseRed, 0.5 * far * blink);
            Bloom(ctx, p, 5, 5, Color.FromRgb(255, 210, 210), 0.8 * far * blink);
        }
    }

    /// <summary>루돌프냥 코 자리(썰매 한 벌 좌표).</summary>
    private Point? NoseOf()
    {
        foreach (var f in _frames)
        {
            if (f.Layer != FrameLayer.Body || f.Skin != RunnerSkin.Rudolph) continue;
            if (f.Sprite.AnchorsFor(f.Pose) is not { } a) return null;
            return ChristmasSkin.NoseAt(f.Box, f.Pose, a);
        }
        return null;
    }

    private void DrawStars(DrawingContext ctx, double dawn)
    {
        foreach (var (x, y, r, speed, phase) in Stars)
        {
            double a = (0.25 + 0.45 * (0.5 + 0.5 * Math.Sin(T * speed + phase))) * dawn;
            // 달 가까이는 달빛에 묻힌다.
            double d = Math.Sqrt((x - Moon.X) * (x - Moon.X) + (y - Moon.Y) * (y - Moon.Y));
            a *= Seg(d, MoonR * 1.1, MoonR * 2.2);
            if (a < 0.02) continue;
            if (r > 1.4) Bloom(ctx, new Point(x, y), r * 4, r * 4, Color.FromRgb(0xC8, 0xD8, 0xFF), a * 0.4);
            ctx.DrawEllipse(new ImmutableSolidColorBrush(WithAlpha(White, a)), null, new Point(x, y), r, r);
        }
    }

    private void DrawMoon(DrawingContext ctx, double dawn)
    {
        var glow = Color.FromRgb(0xFF, 0xF1, 0xC8);
        Bloom(ctx, Moon, MoonR * 3.2, MoonR * 3.2, Color.FromRgb(0x9F, 0xB6, 0xE8), 0.22 * dawn);
        Bloom(ctx, Moon, MoonR * 1.6, MoonR * 1.6, glow, 0.35 * dawn);
        var face = new RadialGradientBrush
        {
            Center = new RelativePoint(0.4, 0.38, RelativeUnit.Relative),
            GradientOrigin = new RelativePoint(0.4, 0.38, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(WithAlpha(Color.FromRgb(0xFF, 0xFB, 0xEA), dawn), 0),
                new GradientStop(WithAlpha(Color.FromRgb(0xF6, 0xE6, 0xBC), dawn), 0.8),
                new GradientStop(WithAlpha(Color.FromRgb(0xE6, 0xD0, 0x9C), dawn), 1),
            },
        };
        ctx.DrawEllipse(face, null, Moon, MoonR, MoonR);
        // 은은한 무늬
        var spot = new ImmutableSolidColorBrush(WithAlpha(Color.FromRgb(0xC9, 0xB2, 0x80), 0.22 * dawn));
        ctx.DrawEllipse(spot, null, Moon + new Point(-26, -18), 17, 14);
        ctx.DrawEllipse(spot, null, Moon + new Point(22, 20), 23, 18);
        ctx.DrawEllipse(spot, null, Moon + new Point(-10, 38), 10, 8);
        ctx.DrawEllipse(spot, null, Moon + new Point(36, -30), 8, 7);
    }

    /// <summary>먼 언덕·소나무 그림자, 가까운 눈밭. 눈밭 위 반짝이는 바닥이 지나가는 만큼 흘러간다.</summary>
    private void DrawHills(DrawingContext ctx)
    {
        // 먼 언덕
        var far = new StreamGeometry();
        using (var c = far.Open())
        {
            c.BeginFigure(new Point(-10, DesignHeight), true);
            for (double x = -10; x <= DesignWidth + 10; x += 10)
                c.LineTo(new Point(x, FloorY - 52 + 14 * Math.Sin(x / 95 + 0.6) + 8 * Math.Sin(x / 37 + 2)));
            c.LineTo(new Point(DesignWidth + 10, DesignHeight));
            c.EndFigure(true);
        }
        ctx.DrawGeometry(new ImmutableSolidColorBrush(Color.FromRgb(0x1D, 0x2A, 0x4C)), null, far);

        // 소나무 그림자(먼 언덕 위)
        var pine = new ImmutableSolidColorBrush(Color.FromRgb(0x10, 0x18, 0x31));
        double drift = (_groundScroll * 0.12) % 752;
        foreach (var (x0, h, w) in Pines)
        {
            double x = x0 - drift;
            if (x < -30) x += 752;
            double baseY = FloorY - 50 + 14 * Math.Sin(x / 95 + 0.6) + 8 * Math.Sin(x / 37 + 2);
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                for (int k = 0; k < 3; k++)
                {
                    double top = baseY - h + k * h * 0.26, bottom = baseY - h * 0.28 + k * h * 0.3, half = h * w * (0.55 + k * 0.25);
                    c.BeginFigure(new Point(x, top), true);
                    c.LineTo(new Point(x + half, bottom));
                    c.LineTo(new Point(x - half, bottom));
                    c.EndFigure(true);
                }
            }
            ctx.DrawGeometry(pine, null, g);
            ctx.FillRectangle(pine, new Rect(x - 1.5, baseY - h * 0.1, 3, h * 0.14));
        }

        // 가까운 눈밭: 달빛 받은 윗면이 조금 밝다.
        var snow = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, FloorY - 14, RelativeUnit.Absolute),
            EndPoint = new RelativePoint(0, DesignHeight, RelativeUnit.Absolute),
            GradientStops = { new GradientStop(SnowTop, 0), new GradientStop(Color.FromRgb(0x22, 0x30, 0x52), 0.3), new GradientStop(SnowBottom, 1) },
        };
        var near = new StreamGeometry();
        using (var c = near.Open())
        {
            c.BeginFigure(new Point(-DesignWidth, DesignHeight * 2), true);
            c.LineTo(new Point(-DesignWidth, FloorY - 6));
            for (double x = -10; x <= DesignWidth + 10; x += 10)
                c.LineTo(new Point(x, FloorY - 6 + 5 * Math.Sin(x / 140) * (1 - Math.Exp(-Math.Abs(x - Cx) / 160))));
            c.LineTo(new Point(DesignWidth * 2, FloorY - 6));
            c.LineTo(new Point(DesignWidth * 2, DesignHeight * 2));
            c.EndFigure(true);
        }
        ctx.DrawGeometry(snow, Pen(WithAlpha(Color.FromRgb(0xA8, 0xBE, 0xEA), 0.35), 1.2), near);

        // 눈밭 위 반짝이: 바닥과 같이 흘러간다.
        const double gap = 23;
        double offset = _groundScroll % (gap * 40);
        for (int i = 0; i < 40; i++)
        {
            double x = i * gap * 1.37 % (gap * 40) - offset;
            if (x < -10) x += gap * 40;
            if (x > DesignWidth + 10) continue;
            double y = FloorY + 8 + Hash(i) * 70;
            double tw = 0.5 + 0.5 * Math.Sin(T * (2 + Hash(i + 50) * 3) + i);
            double a = (0.15 + 0.5 * tw) * (1 - (y - FloorY) / 120);
            ctx.DrawEllipse(new ImmutableSolidColorBrush(WithAlpha(Color.FromRgb(0xDD, 0xE8, 0xFF), a)), null, new Point(x, y), 1.1, 1.1);
        }
    }

    private void DrawFlakes(DrawingContext ctx, bool near, double dawn)
    {
        var brush = new ImmutableSolidColorBrush(WithAlpha(Color.FromRgb(0xF4, 0xF8, 0xFF), (near ? 0.85 : 0.6) * dawn));
        foreach (var f in _flakes)
        {
            if (f.Near != near) continue;
            if (near) Bloom(ctx, new Point(f.X, f.Y), f.R * 2.6, f.R * 2.6, White, 0.18 * dawn);
            ctx.DrawEllipse(brush, null, new Point(f.X, f.Y), f.R, f.R);
        }
    }

    private void DrawPuffs(DrawingContext ctx)
    {
        foreach (var p in _puffs)
        {
            double k = p.Age / p.Life, r = p.R * (1 + 1.4 * k);
            ctx.DrawEllipse(new ImmutableSolidColorBrush(WithAlpha(Color.FromRgb(0xEE, 0xF3, 0xFF), 0.55 * (1 - k))), null, new Point(p.X, p.Y), r, r);
        }
    }
}
