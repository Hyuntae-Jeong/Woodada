// Copyright (c) 2026 Hyuntae Jeong. All rights reserved.
// 이 파일은 Woodada 스페셜 스킨 디자인으로, MIT License 적용 대상이 아닙니다. 사용 조건은 같은 폴더의 LICENSE를 보세요.
// This file is a Woodada special skin design and is NOT covered by the MIT License. See LICENSE in this folder.

using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Woodada.Core;

namespace Woodada.Sprites;

/// <summary>
/// 프레임 하나에서 부품을 붙일 자리. 잘라낸 프레임의 픽셀 좌표이고 오른쪽을 볼 때 기준이다.
/// 그림마다 손으로 재지 않고 몸 모양과 눈 구멍에서 찾는다(FrameSprite). 그래서 닥스훈트·토끼도 그대로 입는다.
/// </summary>
/// <param name="Width">잘라낸 프레임 너비(픽셀).</param>
/// <param name="Height">잘라낸 프레임 높이(픽셀). 몸 상자 높이가 이 픽셀 수에 맞는다.</param>
/// <param name="EyeBox">두 눈을 함께 감싼 상자.</param>
/// <param name="HornBack">뒤쪽 뿔 뿌리.</param>
/// <param name="HornFront">앞쪽 뿔 뿌리.</param>
/// <param name="Halo">링 가운데.</param>
/// <param name="Shoulder">날개 뿌리(목 바로 뒤 등선).</param>
/// <param name="Tail">꼬리 끝. 악마 화살촉이 붙는다.</param>
/// <param name="TailAngle">몸 가운데에서 꼬리 끝을 향하는 각도(라디안).</param>
/// <param name="EyeTilt">뒤 눈에서 앞 눈을 잇는 선의 기울기(라디안). 머리에 쓰는 것(산타 모자·루돌프 뿔)을 머리와 같이 기울인다.</param>
/// <param name="Seat">산타냥 자루를 얹는 등선 위 자리(두 눈 가운데에서 뒤로 44).</param>
/// <param name="SeatAngle">그 자리 등선 기울기의 60%. 자루가 등을 따라 살짝 기운다.</param>
/// <param name="EyeMid">
/// 두 눈 가운데. EyeBox는 귀 안쪽 구멍까지 감싸서 눈보다 위에 있다(천사악마냥 부품은 그 값에 맞춰 두었다).
/// 머리에 딱 맞게 쓰는 것(산타 모자·목둘레 털, 루돌프 뿔·코)은 이 점과 EyeTilt로 붙인다.
/// </param>
public readonly record struct SpriteAnchors(double Width, double Height, Rect EyeBox, Point HornBack, Point HornFront,
    Point Halo, Point Shoulder, Point Tail, double TailAngle, double EyeTilt = 0, Point Seat = default, double SeatAngle = 0,
    Point EyeMid = default)
{
    public Point Eye => EyeBox.Center;

    /// <summary>몸 상자에서 비율로 짐작한 자리. 기준점을 못 주는 러너가 쓴다.</summary>
    public static SpriteAnchors Guess(double width, double height)
    {
        double s = height / AngelDevilSkin.CatHeight;
        var eye = new Rect(width * 0.78, height * 0.25, 18 * s, 15 * s);
        return new SpriteAnchors(width, height, eye, new Point(eye.X + 3 * s, eye.Y - 2 * s), new Point(eye.Right - 4 * s, eye.Y - 3 * s),
            new Point(eye.Center.X - 4 * s, eye.Y - 18 * s), new Point(eye.Center.X - 26 * s, height * 0.35),
            new Point(width * 0.03, height * 0.2), Math.Atan2(-0.3, -1),
            Seat: new Point(eye.Center.X - 44 * s, height * 0.3), EyeMid: eye.Center);
    }
}

/// <summary>천사악마냥이 지금 어느 쪽으로 변신하는 중인지.</summary>
public enum AngelDevilChange
{
    None,
    /// <summary>링이 깨지고 뿔이 솟고 날개가 타서 박쥐 날개가 된다.</summary>
    ToDevil,
    /// <summary>뿔·박쥐 날개가 톡 떨어지고 링이 그려지고 깃털이 하나씩 자란다.</summary>
    ToAngel,
}

/// <summary>러너 한 마리의 천사악마냥 상태: 지금 모습, 변신 진행, 활공, 떨어진 부품과 불씨 같은 입자.</summary>
public sealed class AngelDevilState
{
    /// <summary>변신이 끝나면 될 모습. 변신하는 동안에도 이미 새 쪽이다.</summary>
    public bool Devil { get; internal set; }
    public AngelDevilChange Change { get; internal set; }
    /// <summary>변신을 시작한 뒤 흐른 시간(초).</summary>
    public double ChangeTime { get; internal set; }
    /// <summary>입은 뒤 흐른 시간(초). 활공 주기와 날갯짓을 이 시계로 맞춘다.</summary>
    public double Clock { get; internal set; }
    /// <summary>0~1. 천사가 날개를 펴고 떠오른 정도.</summary>
    public double Glide { get; internal set; }

    /// <summary>
    /// 시연: 사용률과 상관없이 천사와 악마를 번갈아 보여 준다. 냥뽑기 무대·스킨 칸·설정 미리보기처럼
    /// 사용률을 고정해 그리거나 잠깐만 보는 곳에서 악마 모습과 변신도 보이게 한다. 작업표시줄 러너는 쓰지 않는다.
    /// </summary>
    public bool Demo { get; set; }

    /// <summary>사용률이 바꿀 쪽 기준을 계속 넘어 있던 시간(초).</summary>
    internal double Beyond;

    internal bool Worn;
    internal readonly List<AngelDevilSkin.Bit> Bits = new();
    internal double EmberDue, MoteDue;

    /// <summary>입자는 트랙 좌표(px)로 기억한다. 그릴 때 몸 상자로 옮기려고 지난번 그린 몸 자리·키를 적어 둔다.</summary>
    internal double BodyX, BodyHeight = 1;

    public void Reset()
    {
        Worn = false;
        Beyond = 0;
        Change = AngelDevilChange.None;
        ChangeTime = 0;
        Glide = 0;
        Bits.Clear();
    }

    /// <summary>러너가 다른 모니터로 옮겨져 새 자리에서 출발할 때. 남은 입자가 엉뚱한 곳에 그려지지 않게 비운다.</summary>
    public void ClearBits() => Bits.Clear();
}

/// <summary>
/// 천사악마냥: 한 스킨이 사용률에 따라 천사와 악마를 오간다. 55%를 넘으면 악마, 45% 아래로 내려오면 천사.
/// 기준을 3초 계속 넘어야 바뀌고, 한 번 바뀌면 20초는 그대로라 변신이 잦지 않다.
/// 두 모습 모두 색이 고정이라 고른 색은 쓰지 않는다. 변신 연출이 이 스킨의 핵심이다.
///  · 천사 → 악마(2.0초): 멈춰서 링에 금이 가다 깨져 흩어지고, 뿔이 쑥 솟고, 깃털이 끝부터 타서 박쥐 날개가 접힌 채 나와 펴진다.
///    몸 전체가 주황빛으로 달아오르며 서서히 검게 물들고, 화살촉이 돋고, 눈에 불이 켜지고, 보랏빛 연기가 퍼진 뒤 다시 달린다.
///  · 악마 → 천사(2.2초): 부르르 털고, 뿔·박쥐 날개·화살촉이 톡 떨어져 바닥에 튄다. 위에서 빛줄기가 내려오며 몸 전체가 금빛으로 밝아지다 하얘지고,
///    링이 한 바퀴 그려지고, 깃털이 뿌리부터 하나씩 자란 뒤 링이 한 번 빛난다.
///  · 천사는 7초마다 한 번 날개를 펴고 붕 떠서 활공한다.
/// 값은 2026-12-03 시안(claude.ai 아티팩트 "천사악마냥 변신 시안")에서 사용자가 고른 그대로다.
/// 부품 좌표·크기는 고양이 프레임 픽셀(키 73) 기준이고, 그릴 때 몸 상자 크기에 맞춰 늘린다.
/// 변신하는 동안 잠깐 멈춰 서서, 그만큼(한 번에 1~2초) 덜 달린다.
/// </summary>
internal static class AngelDevilSkin
{
    /// <summary>부품 크기를 잰 고양이 프레임의 키(픽셀). 다른 러너는 키 비율로 늘린다.</summary>
    public const double CatHeight = 73;

    public const double ToDevilUsage = 55;
    public const double ToAngelUsage = 45;
    public const double ToDevilSeconds = 2.0;
    public const double ToAngelSeconds = 2.2;
    /// <summary>
    /// 사용률이 기준을 이만큼(초) 계속 넘어야 변신한다. 빌드·탭 하나 여는 정도로 잠깐 튀는 것에는 반응하지 않게.
    /// 사용률은 이미 RunnerInstance가 부드럽게 따라간 값이다.
    /// </summary>
    private const double SustainSeconds = 3;
    /// <summary>한 번 바뀌면 변신이 끝난 뒤 이만큼(초)은 그 모습을 유지한다. 변신이 귀찮아질 만큼 잦지 않게.</summary>
    private const double StaySeconds = 20;

    /// <summary>시연 한 바퀴: 0초부터 천사, DemoDevilAt초에 악마로 변신, DemoPeriod초에 다시 천사로.</summary>
    private const double DemoPeriod = 10, DemoDevilAt = 5;
    /// <summary>시연에서는 천사로 돌아온 뒤 한 번 활공한다(돌아오는 변신 2.2초가 끝난 뒤).</summary>
    private const double DemoGlideFrom = 2.6, DemoGlideTo = 4.4;

    private const double GlideEvery = 7, GlideFrom = 4.2, GlideTo = 6;
    /// <summary>활공 때 키 대비 떠오르는 높이.</summary>
    private const double GlideHeight = 0.6;
    private const int MaxBits = 220;

    // 고정 색
    public static readonly Color AngelBody = Color.FromRgb(0xF6, 0xF1, 0xE7);
    public static readonly Color DevilBody = Color.FromRgb(0x2B, 0x1C, 0x2E);
    public static readonly Color DevilEye = Color.FromRgb(0xFF, 0x30, 0x45);
    private static readonly Color DevilRim = Color.FromRgb(0xE0, 0x40, 0x5A);
    private static readonly Color AngelGlow = Color.FromRgb(0xFF, 0xE2, 0x96);
    private static readonly Color HaloGold = Color.FromRgb(0xFF, 0xD2, 0x4A);
    private static readonly Color HaloGlow = Color.FromRgb(0xFF, 0xE2, 0x7A);
    private static readonly Color Feather = Colors.White, FeatherEdge = Color.FromRgb(0xD2, 0xDA, 0xE6);
    private static readonly Color FeatherFar = Color.FromRgb(0xDC, 0xE3, 0xEE), FeatherFarEdge = Color.FromRgb(0xB7, 0xC2, 0xD3);
    private static readonly Color Horn = Color.FromRgb(0xD2, 0x2E, 0x44), HornEdge = Color.FromRgb(0x5E, 0x0B, 0x19);
    private static readonly Color Bat = Color.FromRgb(0x2B, 0x16, 0x31), BatEdge = Color.FromRgb(0xC0, 0x28, 0x3E);
    private static readonly Color BatFar = Color.FromRgb(0x1E, 0x0F, 0x24), BatFarEdge = Color.FromRgb(0x7E, 0x1A, 0x2B);
    private static readonly Color Ember = Color.FromRgb(0xFF, 0x8A, 0x3D), EmberGlow = Color.FromRgb(0xFF, 0x6A, 0x1F);
    private static readonly Color Burn = Color.FromRgb(0xFF, 0xB0, 0x54), Char = Color.FromRgb(0x2A, 0x1E, 0x1E);
    private static readonly Color Gold = Color.FromRgb(0xFF, 0xF0, 0xB0), GoldGlow = Color.FromRgb(0xFF, 0xE5, 0x8A);

    /// <summary>몸을 무엇으로 칠할지. 스프라이트가 프레임 그림을 골라 찍는다.</summary>
    public enum Coat
    {
        /// <summary>천사 몸(색 + 어두운 눈).</summary>
        Angel,
        /// <summary>천사 몸 둘레의 금빛. 한 색 실루엣이다.</summary>
        AngelGlow,
        /// <summary>악마 몸, 눈 없이 한 색.</summary>
        Devil,
        /// <summary>악마 몸 + 빨간 눈. Devil 위에 켜진 만큼 겹쳐 찍는다.</summary>
        DevilEyes,
        /// <summary>악마 몸 둘레의 진홍 테두리. 한 색 실루엣을 사방으로 조금씩 밀어 찍는다.</summary>
        DevilRim,
        /// <summary>천사→악마로 물드는 동안 몸 전체에 도는 주황빛.</summary>
        EmberTint,
        /// <summary>악마→천사로 물드는 동안 몸 전체에 도는 금빛.</summary>
        GoldTint,
    }

    /// <summary>한 색 실루엣으로 찍는 Coat의 색. Angel·DevilEyes는 눈이 있어 따로 만든다.</summary>
    public static Color CoatColor(Coat coat) => coat switch
    {
        Coat.Angel => AngelBody,
        Coat.AngelGlow => AngelGlow,
        Coat.Devil or Coat.DevilEyes => DevilBody,
        Coat.DevilRim => DevilRim,
        Coat.EmberTint => Ember,
        _ => Gold,
    };

    /// <summary>몸을 coat로 box에 찍는다. opacity가 1보다 작으면 그만큼 비치게.</summary>
    public delegate void CoatPainter(Coat coat, double opacity, Rect box);

    /// <summary>머리 위 링·날개 끝, 그리고 활공 높이가 잘리지 않을 여유(화면 단위).</summary>
    public static int Headroom(int height) => (int)Math.Ceiling(height * (GlideHeight + 0.4)) + 4;

    /// <summary>활공으로 떠오른 높이(몸 상자 높이 단위와 같다).</summary>
    public static double Lift(AngelDevilState state, double bodyHeight) => state.Glide * GlideHeight * bodyHeight;

    /// <summary>활공하는 동안은 다리를 모은 프레임으로 고정한다(5장 중 가운데).</summary>
    public static RunnerPose GlidePose(AngelDevilState state, RunnerPose pose) =>
        state.Glide > 0.05 ? pose with { GaitPhase = 0.5 } : pose;

    // ───────────────────────── 시간에 따라 ─────────────────────────

    /// <summary>변신하는 동안 달리는 속도 배율. 멈춰 섰다가 끝날 때쯤 다시 달린다.</summary>
    public static double SpeedFactor(AngelDevilState state)
    {
        var look = LookOf(state);
        return look.Q < 0 ? 1 : look.Speed;
    }

    /// <summary>입는 순간: 지금 사용률에 맞는 모습으로 변신 없이 바로 시작한다.</summary>
    public static void Wear(AngelDevilState state, double usagePercent)
    {
        state.Reset();
        state.Worn = true;
        state.Devil = !state.Demo && usagePercent >= ToDevilUsage;
    }

    /// <summary>
    /// 한 프레임 진행한다. 사용률로 모습을 정하고, 변신 중이면 정해진 때에 부품을 떨어뜨리거나 입자를 뿌리고, 입자를 움직인다.
    /// 러너가 움직인 바로 뒤에 불러야 입자가 지금 몸 자리에서 나온다.
    /// </summary>
    public static void Advance(AngelDevilState state, double dt, double usagePercent, RunnerState runner, IRunnerSprite sprite,
        Size body)
    {
        if (!state.Worn) Wear(state, usagePercent);
        state.Clock += dt;

        double before = state.Change == AngelDevilChange.None ? double.NaN : state.ChangeTime;
        if (state.Change != AngelDevilChange.None) state.ChangeTime += dt;
        bool wantDevil;
        if (state.Demo)
        {
            wantDevil = Mod(state.Clock, DemoPeriod) >= DemoDevilAt;
            state.Beyond = 0;
        }
        else
        {
            bool beyond = state.Devil ? usagePercent <= ToAngelUsage : usagePercent >= ToDevilUsage;
            state.Beyond = beyond ? state.Beyond + dt : 0;
            wantDevil = state.Beyond >= SustainSeconds ? !state.Devil : state.Devil;
        }
        double stay = state.Demo ? 0 : StaySeconds;
        bool busy = state.Change != AngelDevilChange.None && state.ChangeTime < Length(state.Change) + stay;
        if (!busy && wantDevil != state.Devil)
        {
            Start(state, wantDevil ? AngelDevilChange.ToDevil : AngelDevilChange.ToAngel);
            before = -1; // 시작하는 순간(0초)에 걸린 일도 이번 프레임에 일어나게
        }

        var look = LookOf(state);
        var (glideFrom, glideTo, glideEvery) = state.Demo ? (DemoGlideFrom, DemoGlideTo, DemoPeriod) : (GlideFrom, GlideTo, GlideEvery);
        double c = Mod(state.Clock, glideEvery);
        double want = !state.Devil && look.Q < 0 && c > glideFrom && c < glideTo ? Math.Sin(Math.PI * Seg(c, glideFrom, glideTo)) : 0;
        state.Glide = want >= state.Glide ? want : Math.Max(want, state.Glide - dt * 2.5);

        var pose = GlidePose(state, new RunnerPose(runner.Direction, runner.GaitPhase, runner.Intensity));
        var a = sprite.AnchorsFor(pose) ?? SpriteAnchors.Guess(body.Width * CatHeight / body.Height, CatHeight);
        var frame = new FrameSpace(runner.X, body, a, runner.Direction, Lift(state, body.Height));
        if (look.Q >= 0) Spawn(state, look, before, dt, frame, a);
        Idle(state, look, dt, usagePercent, frame, a);
        Step(state.Bits, dt, frame.U0);
    }

    private static void Start(AngelDevilState state, AngelDevilChange change)
    {
        state.Change = change;
        state.ChangeTime = 0;
        state.Devil = change == AngelDevilChange.ToDevil;
        state.EmberDue = state.MoteDue = 0;
        state.Beyond = 0;
    }

    private static double Length(AngelDevilChange change) => change == AngelDevilChange.ToDevil ? ToDevilSeconds : ToAngelSeconds;

    /// <summary>프레임 픽셀 → 트랙 좌표(px). Y는 바닥에서 아래로 +라 바닥 위는 음수다.</summary>
    private readonly record struct FrameSpace(double X, Size Body, SpriteAnchors A, int Facing, double Lift)
    {
        public double K => Body.Height / A.Height;
        /// <summary>시안의 입자 속도·크기 단위(키 38일 때 1).</summary>
        public double U0 => Body.Height / 38;
        /// <summary>부품 크기 단위(트랙 px / 고양이 프레임 픽셀).</summary>
        public double Unit => Body.Height / CatHeight;
        public Point At(Point p) => new(Facing > 0 ? X + p.X * K : X + Body.Width - p.X * K, -(A.Height - p.Y) * K - Lift);
        public Point At(double x, double y) => At(new Point(x, y));
    }

    // ───────────────────────── 변신 타임라인 ─────────────────────────

    /// <summary>지금 각 부품이 어떤 상태인지. 시안의 look()을 그대로 옮겼다.</summary>
    internal readonly struct Look
    {
        /// <summary>변신 시작 뒤 시간. 변신 중이 아니면 -1.</summary>
        public double Q { get; init; }
        public bool Devil { get; init; }
        /// <summary>변신 중이면 몸 전체가 새 몸(OverDevil)으로 물든 정도(0~1).</summary>
        public bool HasOver { get; init; }
        public bool OverDevil { get; init; }
        public double Blend { get; init; }
        /// <summary>true면 물드는 동안 주황빛으로 달아오르고(천사→악마), false면 금빛으로 밝아진다.</summary>
        public bool Embers { get; init; }
        public bool HaloShow { get; init; }
        public double HaloDraw { get; init; }
        public double HaloCrack { get; init; }
        public double HaloGlow { get; init; }
        public bool WingShow { get; init; }
        /// <summary>깃털이 타는 정도. 안 타면 -1.</summary>
        public double WingBurn { get; init; }
        /// <summary>깃털이 자라는 중이면 true. 깃털마다 GrowOf로 읽는다.</summary>
        public bool WingGrowing { get; init; }
        public double Horns { get; init; }
        public double HornWobble { get; init; }
        public double BatScale { get; init; }
        public double BatUnfurl { get; init; }
        public double Arrow { get; init; }
        public double Eyes { get; init; }
        public double Flash { get; init; }
        public double Speed { get; init; }
        public double Dx { get; init; }
        public double Dy { get; init; }
        public double Beam { get; init; }

        /// <summary>깃털 하나(0 덮깃, 1~4 깃털)가 자란 정도.</summary>
        public double GrowOf(int i) => i == 0 ? BackOut(Seg(Q, 1.05, 1.35)) : BackOut(Seg(Q, 1.15 + (i - 1) * 0.14, 1.5 + (i - 1) * 0.14));
    }

    internal static Look LookOf(AngelDevilState state)
    {
        double q = state.ChangeTime;
        if (state.Change == AngelDevilChange.None || q >= Length(state.Change))
        {
            return state.Devil
                ? new Look { Q = -1, Devil = true, Horns = 1, BatScale = 1, BatUnfurl = 1, Arrow = 1, Eyes = 1, Speed = 1, WingBurn = -1 }
                : new Look { Q = -1, HaloShow = true, HaloDraw = 1, WingShow = true, WingBurn = -1, BatUnfurl = 1, Speed = 1 };
        }
        if (state.Change == AngelDevilChange.ToDevil)
        {
            double crack = Seg(q, 0.12, 0.38);
            return new Look
            {
                Q = q, Devil = false, HasOver = true, OverDevil = true, Blend = Ease(Seg(q, 0.45, 1.3)), Embers = true,
                HaloShow = q < 0.4, HaloDraw = 1, HaloCrack = crack,
                WingShow = q < 1.1, WingBurn = Seg(q, 0.35, 1.05),
                Horns = ElasticOut(Seg(q, 0.45, 0.95)),
                BatScale = BackOut(Seg(q, 0.8, 1.2)), BatUnfurl = Ease(Seg(q, 0.85, 1.25)),
                Arrow = BackOut(Seg(q, 1.1, 1.3)),
                Eyes = Seg(q, 1.22, 1.32), Flash = q >= 1.22 ? 1 - Seg(q, 1.25, 1.6) : 0,
                Speed = 1 - Seg(q, 0, 0.2) + Seg(q, 1.6, 2.0),
                Dx = crack > 0 && q < 0.42 ? Math.Sin(q * 90) * 0.012 : 0,
                Dy = 0.04 * Math.Sin(Math.PI * Seg(q, 0, 0.3)) - 0.12 * Math.Sin(Math.PI * Seg(q, 0.45, 0.72)),
            };
        }
        return new Look
        {
            Q = q, Devil = true, HasOver = true, OverDevil = false, Blend = Ease(Seg(q, 0.45, 1.3)), Embers = false,
            HaloShow = q >= 0.9, HaloDraw = Ease(Seg(q, 0.9, 1.55)), HaloGlow = Math.Sin(Math.PI * Seg(q, 1.55, 1.95)),
            WingShow = q >= 1.05, WingBurn = -1, WingGrowing = true,
            Horns = q < 0.25 ? 1 : 0, HornWobble = q > 0.05 && q < 0.25 ? Math.Sin(q * 70) * 0.25 : 0,
            BatScale = q < 0.35 ? 1 : 0, BatUnfurl = 1,
            Arrow = q < 0.42 ? 1 : 0,
            Eyes = 1 - Seg(q, 0.2, 0.5),
            Speed = 1 - Seg(q, 0, 0.2) + Seg(q, 1.8, 2.2),
            Dx = q < 0.3 ? Math.Sin(q * 70) * 0.02 * (1 - q / 0.3) : 0,
            Dy = -0.05 * Math.Sin(Math.PI * Seg(q, 1.5, 1.9)),
            Beam = Math.Sin(Math.PI * Seg(q, 0.4, 1.6)),
        };
    }

    // ───────────────────────── 입자 ─────────────────────────

    internal enum BitKind { Shard, Spark, Ember, Ash, Puff, Horn, Arrow, Bat, Mote, Twinkle, Feather }

    /// <summary>입자 하나. 자리·속도는 트랙 px(Y는 아래로 +, 바닥이 0), 크기 K는 고양이 프레임 픽셀 하나의 트랙 px다.</summary>
    internal sealed class Bit
    {
        public BitKind Kind;
        public double X, Y, Vx, Vy, Life, Max, R, Grow, Alpha = 1, Rot, Vr, Grav, Drag, Seed, K;
        public double Flutter = double.NaN, Land = -1;
        public int Dir = 1;
        public Color Color, Edge;
        // 링 조각: 타원 중심에서 떨어진 만큼과 호
        public double A0, A1, Ox, Oy, Rx, Ry, Lw;
    }

    private static void Add(AngelDevilState state, Bit bit)
    {
        if (state.Bits.Count >= MaxBits) return;
        state.Bits.Add(bit);
    }

    /// <summary>변신 중 정해진 때(이번 프레임에 넘은 때)에 한 번씩, 그리고 구간 동안 계속 입자를 뿌린다.</summary>
    private static void Spawn(AngelDevilState state, Look look, double before, double dt, FrameSpace f, SpriteAnchors a)
    {
        double q = look.Q, u0 = f.U0, unit = f.Unit;
        int dir = f.Facing;
        bool Crossed(double at) => q >= at && (double.IsNaN(before) || before < at) && q < at + 0.4;

        if (state.Change == AngelDevilChange.ToDevil)
        {
            if (Crossed(0.4))
            {
                // 링이 여덟 조각으로 깨져 튄다.
                for (int i = 0; i < 8; i++)
                {
                    double a0 = i / 8.0 * Math.PI * 2 + 0.05, a1 = (i + 1) / 8.0 * Math.PI * 2 - 0.05, am = (a0 + a1) / 2;
                    var p = f.At(a.Halo.X + 12 * Math.Cos(am), a.Halo.Y + 3.6 * Math.Sin(am));
                    Add(state, new Bit
                    {
                        Kind = BitKind.Shard, X = p.X, Y = p.Y, Ox = 12 * Math.Cos(am) * unit, Oy = 3.6 * Math.Sin(am) * unit,
                        A0 = a0, A1 = a1, Rx = 12 * unit, Ry = 3.6 * unit, Lw = 3.2 * unit,
                        Vx = dir * Math.Cos(am) * Rand(50, 110) * u0, Vy = Rand(-130, -70) * u0, Vr = Rand(-9, 9), Grav = 520 * u0,
                        Dir = dir, Max = 2.2,
                    });
                }
                var c = f.At(a.Halo);
                for (int i = 0; i < 14; i++)
                {
                    double an = Rand(0, Math.PI * 2), sp = Rand(30, 90) * u0;
                    Add(state, new Bit { Kind = BitKind.Spark, X = c.X, Y = c.Y, Vx = Math.Cos(an) * sp, Vy = Math.Sin(an) * sp * 0.7,
                        Max = Rand(0.35, 0.6), R = Rand(1.5, 2.6) * u0, Color = HaloGlow });
                }
            }
            if (Crossed(0.45))
            {
                foreach (var h in new[] { a.HornBack, a.HornFront })
                {
                    var p = f.At(h);
                    for (int i = 0; i < 4; i++)
                        Add(state, new Bit { Kind = BitKind.Puff, X = p.X, Y = p.Y, Vx = Rand(-14, 14) * u0, Vy = Rand(-26, -10) * u0,
                            Max = 0.55, R = Rand(1.5, 3) * u0, Grow = 7 * u0, Color = Color.FromRgb(120, 90, 110), Alpha = 0.55 });
                }
            }
            if (q > 0.35 && q < 1.1)
            {
                // 타는 날개에서 불씨가 오르고 재가 떨어진다.
                state.EmberDue += 63 * dt;
                for (; state.EmberDue >= 1; state.EmberDue--)
                {
                    var p = f.At(a.Shoulder.X - Rand(0, 24), a.Shoulder.Y - Rand(0, 26));
                    Add(state, new Bit { Kind = BitKind.Ember, X = p.X, Y = p.Y, Vx = Rand(-12, 12) * u0, Vy = Rand(-55, -22) * u0,
                        Max = Rand(0.45, 0.9), R = Rand(0.9, 1.8) * u0 });
                    if (Random.Shared.NextDouble() < 0.3)
                        Add(state, new Bit { Kind = BitKind.Ash, X = p.X, Y = p.Y, Vx = Rand(-10, 10) * u0, Vy = Rand(6, 18) * u0,
                            Max = 1.4, R = Rand(0.8, 1.5) * u0, Seed = Rand(0, 9) });
                }
            }
            if (Crossed(1.3))
            {
                double cx = f.X + f.Body.Width / 2;
                for (int i = 0; i < 16; i++)
                {
                    int s = i % 2 == 1 ? 1 : -1;
                    Add(state, new Bit { Kind = BitKind.Puff, X = cx + s * Rand(0, 6) * u0, Y = -3 * u0, Vx = s * Rand(25, 70) * u0,
                        Vy = Rand(-14, -4) * u0, Max = Rand(0.8, 1.2), R = Rand(3, 5) * u0, Grow = 10 * u0,
                        Color = Color.FromRgb(110, 60, 135), Alpha = 0.5 });
                }
            }
            return;
        }

        if (Crossed(0.08))
        {
            // 부르르 털며 검은 기운이 빠져나간다.
            for (int i = 0; i < 10; i++)
            {
                var p = f.At(Rand(0.25, 0.9) * a.Width, Rand(0.25, 0.8) * a.Height);
                Add(state, new Bit { Kind = BitKind.Puff, X = p.X, Y = p.Y, Vx = Rand(-20, 20) * u0, Vy = Rand(-40, -15) * u0,
                    Max = 0.8, R = Rand(2, 3.5) * u0, Grow = 8 * u0, Color = Color.FromRgb(45, 30, 50), Alpha = 0.6 });
            }
        }
        if (Crossed(0.25))
        {
            int i = 0;
            foreach (var (h, lean) in new[] { (a.HornBack, -0.25), (a.HornFront, 0.2) })
            {
                var p = f.At(h);
                int side = i++ == 0 ? -1 : 1;
                Add(state, new Bit { Kind = BitKind.Horn, X = p.X, Y = p.Y, K = unit, Dir = dir, Rot = lean,
                    Vx = dir * side * Rand(25, 55) * u0, Vy = Rand(-170, -130) * u0, Vr = side * Rand(8, 12), Grav = 560 * u0, Max = 2.4 });
            }
        }
        if (Crossed(0.35))
        {
            var root = new Point(a.Shoulder.X, a.Shoulder.Y + 4);
            var far = f.At(root.X + 6, root.Y - 1);
            var near = f.At(root);
            Add(state, new Bit { Kind = BitKind.Bat, X = far.X, Y = far.Y, K = unit * 0.8, Dir = dir, Rot = 0.1, Color = BatFar, Edge = BatFarEdge,
                Vx = -dir * Rand(10, 35) * u0 * 0.6, Vy = Rand(-70, -45) * u0, Grav = 230 * u0, Drag = 1.6, Flutter = Rand(0, 6), Max = 2.6 });
            Add(state, new Bit { Kind = BitKind.Bat, X = near.X, Y = near.Y, K = unit, Dir = dir, Rot = 0.1, Color = Bat, Edge = BatEdge,
                Vx = -dir * Rand(10, 35) * u0, Vy = Rand(-70, -45) * u0, Grav = 230 * u0, Drag = 1.6, Flutter = Rand(0, 6), Max = 2.6 });
        }
        if (Crossed(0.42))
        {
            var p = f.At(a.Tail);
            Add(state, new Bit { Kind = BitKind.Arrow, X = p.X, Y = p.Y, K = unit, Dir = dir, Rot = a.TailAngle,
                Vx = -dir * Rand(30, 50) * u0, Vy = Rand(-110, -80) * u0, Vr = Rand(-10, -6), Grav = 520 * u0, Max = 2.2 });
        }
        if (q > 0.45 && q < 1.4)
        {
            state.MoteDue += 33 * dt;
            double cx = f.X + f.Body.Width / 2;
            for (; state.MoteDue >= 1; state.MoteDue--)
                Add(state, new Bit { Kind = BitKind.Mote, X = cx + Rand(-0.8, 0.8) * f.Body.Height, Y = -Rand(0, 0.6) * f.Body.Height,
                    Vy = Rand(-30, -14) * u0, Max = Rand(0.7, 1.2), R = Rand(0.8, 1.6) * u0, Seed = Rand(0, 9) });
        }
        if (Crossed(1.55))
        {
            var c = f.At(a.Halo);
            for (int i = 0; i < 10; i++)
            {
                double an = i / 10.0 * Math.PI * 2, sp = Rand(28, 55) * u0;
                Add(state, new Bit { Kind = BitKind.Twinkle, X = c.X, Y = c.Y, Vx = Math.Cos(an) * sp, Vy = Math.Sin(an) * sp * 0.6,
                    Max = 0.7, R = Rand(2.5, 4) * u0 });
            }
        }
    }

    /// <summary>평소: 한가한 천사는 깃털을 흘리고, 바쁜 악마는 발밑에서 보랏빛 연기를 피운다.</summary>
    private static void Idle(AngelDevilState state, Look look, double dt, double usagePercent, FrameSpace f, SpriteAnchors a)
    {
        if (look.Q >= 0) return;
        double u = Math.Clamp(usagePercent / 100, 0, 1), u0 = f.U0;
        if (!state.Devil && u < 0.4 && Random.Shared.NextDouble() < dt * (0.4 - u) / 0.4 * 1.2)
        {
            var p = f.At(a.Shoulder.X - 8, a.Shoulder.Y - 6);
            Add(state, new Bit { Kind = BitKind.Feather, X = p.X, Y = p.Y, Max = 4, Seed = Rand(0, 9) });
        }
        if (state.Devil && u >= 0.5 && Random.Shared.NextDouble() < dt * (u - 0.5) / 0.5 * 10)
        {
            double x = f.X + f.Body.Width / 2 - f.Facing * f.Body.Height * 0.5;
            Add(state, new Bit { Kind = BitKind.Puff, X = x + Rand(-4, 4) * u0, Y = -2 * u0, Vy = -10 * u0, Max = 1.1,
                R = Rand(2, 4) * u0, Grow = 6 * u0, Color = Color.FromRgb(123, 74, 146), Alpha = 0.45 });
        }
    }

    private static void Step(List<Bit> bits, double dt, double u0)
    {
        double ground = -0.45 * u0;
        for (int i = bits.Count - 1; i >= 0; i--)
        {
            var p = bits[i];
            p.Life += dt;
            if (p.Life >= p.Max) { bits.RemoveAt(i); continue; }
            switch (p.Kind)
            {
                case BitKind.Shard or BitKind.Horn or BitKind.Arrow or BitKind.Bat:
                    if (p.Land >= 0)
                    {
                        if (p.Life - p.Land > 1.0) bits.RemoveAt(i);
                        break;
                    }
                    bool flutter = !double.IsNaN(p.Flutter);
                    if (p.Drag > 0)
                    {
                        p.Vx *= Math.Exp(-p.Drag * dt);
                        p.Vy = Math.Min(p.Vy, 60 * p.K * 70 / 38);
                    }
                    p.Vy += p.Grav * dt;
                    p.X += p.Vx * dt + (flutter ? Math.Sin(p.Life * 7 + p.Flutter) * 14 * dt * p.K * 70 / 38 : 0);
                    p.Y += p.Vy * dt;
                    p.Rot = flutter ? 0.1 + Math.Sin(p.Life * 6 + p.Flutter) * 0.5 : p.Rot + p.Vr * dt;
                    if (p.Y >= ground)
                    {
                        p.Y = ground;
                        if (Math.Abs(p.Vy) > 60 * u0 / 2.2 && p.Kind != BitKind.Bat) { p.Vy *= -0.35; p.Vx *= 0.6; p.Vr *= 0.5; }
                        else { p.Land = p.Life; p.Vy = 0; }
                    }
                    break;
                case BitKind.Spark or BitKind.Twinkle:
                    p.X += p.Vx * dt;
                    p.Y += p.Vy * dt;
                    double damp = Math.Pow(p.Kind == BitKind.Spark ? 0.95 : 0.94, dt * 60);
                    p.Vx *= damp;
                    p.Vy *= damp;
                    break;
                case BitKind.Ember:
                    p.X += p.Vx * dt;
                    p.Y += p.Vy * dt;
                    break;
                case BitKind.Ash:
                    p.X += (p.Vx + Math.Sin(p.Life * 5 + p.Seed) * 10) * dt;
                    p.Y += p.Vy * dt;
                    break;
                case BitKind.Puff:
                    p.X += p.Vx * dt;
                    p.Y += p.Vy * dt;
                    p.Vx *= Math.Exp(-2.5 * dt);
                    break;
                case BitKind.Mote:
                    p.Y += p.Vy * dt;
                    p.X += Math.Sin(p.Life * 4 + p.Seed) * 6 * dt;
                    break;
                case BitKind.Feather:
                    if (p.Land >= 0)
                    {
                        if (p.Life - p.Land > 2) bits.RemoveAt(i);
                        break;
                    }
                    p.Y += 13 * u0 * dt;
                    p.X += Math.Sin(p.Life * 3 + p.Seed) * 14 * u0 * dt;
                    if (p.Y >= -1.5 * u0) { p.Y = -1.5 * u0; p.Land = p.Life; }
                    break;
            }
        }
    }

    // ───────────────────────── 그리기: 입자·빛줄기 (몸 뒤) ─────────────────────────

    /// <summary>
    /// 몸 뒤에 깔리는 것들: 악마→천사 때 내려오는 빛줄기, 떨어진 부품과 불씨·연기·깃털.
    /// floorBox는 떠오르기 전 몸 자리다. 입자는 트랙 좌표로 기억해서 이 상자로 옮겨 그린다.
    /// </summary>
    public static void DrawBits(DrawingContext ctx, Rect floorBox, int facing, AngelDevilState state)
    {
        double s = floorBox.Height / Math.Max(1e-6, state.BodyHeight);
        var look = LookOf(state);
        if (look.Beam > 0) DrawBeam(ctx, floorBox, look.Beam);

        foreach (var p in state.Bits)
        {
            double k = p.Life / p.Max;
            var at = new Point(floorBox.X + (p.X - state.BodyX) * s, floorBox.Bottom + p.Y * s);
            switch (p.Kind)
            {
                case BitKind.Shard or BitKind.Horn or BitKind.Arrow or BitKind.Bat:
                {
                    double alpha = p.Land < 0 ? 1 : 1 - Seg(p.Life - p.Land, 0.5, 1.0);
                    if (alpha <= 0) break;
                    using var _ = ctx.PushOpacity(alpha);
                    if (p.Kind == BitKind.Shard)
                    {
                        using (ctx.PushTransform(Matrix.CreateScale(p.Dir * s, s) * Matrix.CreateRotation(p.Rot) * Matrix.CreateTranslation(at)))
                        {
                            var arc = EllipseArc(new Point(-p.Ox, -p.Oy), p.Rx, p.Ry, -0.08, p.A0, p.A1, 6);
                            ctx.DrawGeometry(null, PenFor(HaloGlow, 0.35 * (1 - k), p.Lw * 2.2), arc);
                            ctx.DrawGeometry(null, PenFor(HaloGold, 1, p.Lw), arc);
                        }
                    }
                    else
                    {
                        using (ctx.PushTransform(Matrix.CreateRotation(p.Rot) * Matrix.CreateScale(p.Dir * p.K * s, p.K * s) * Matrix.CreateTranslation(at)))
                        {
                            if (p.Kind == BitKind.Horn) DrawHornShape(ctx);
                            else if (p.Kind == BitKind.Arrow) DrawArrowShape(ctx);
                            else DrawBatShape(ctx, p.Color, p.Edge, 1, Math.Sin(p.Life * 9 + p.Flutter) * 0.6);
                        }
                    }
                    break;
                }
                case BitKind.Spark or BitKind.Ember:
                {
                    bool ember = p.Kind == BitKind.Ember;
                    double alpha = (1 - k) * (ember ? 0.6 + 0.4 * Math.Sin(p.Life * 40) : 1);
                    double r = p.R * s;
                    ctx.DrawEllipse(BrushFor(ember ? EmberGlow : HaloGlow, alpha * 0.18), null, at, r * 1.8, r * 1.8);
                    ctx.DrawEllipse(BrushFor(ember ? (k < 0.4 ? Color.FromRgb(0xFF, 0xE0, 0x7A) : Color.FromRgb(0xFF, 0x7A, 0x2E)) : p.Color, alpha), null, at, r, r);
                    break;
                }
                case BitKind.Ash:
                    ctx.FillRectangle(BrushFor(Char, 0.7 * (1 - k)), new Rect(at.X - p.R * s, at.Y - p.R * 0.6 * s, p.R * 2 * s, p.R * 1.2 * s));
                    break;
                case BitKind.Puff:
                {
                    double r = (p.R + p.Grow * k) * s;
                    ctx.DrawEllipse(BrushFor(p.Color, p.Alpha * (1 - k)), null, at, r, r);
                    break;
                }
                case BitKind.Mote:
                {
                    double alpha = Math.Sin(Math.PI * k), r = p.R * s;
                    ctx.DrawEllipse(BrushFor(GoldGlow, alpha * 0.15), null, at, r * 1.8, r * 1.8);
                    ctx.DrawEllipse(BrushFor(Color.FromRgb(0xFF, 0xF4, 0xC8), alpha), null, at, r, r);
                    break;
                }
                case BitKind.Twinkle:
                {
                    double r = p.R * (1 - k * 0.5) * s;
                    ctx.DrawEllipse(BrushFor(HaloGlow, (1 - k) * 0.3), null, at, r * 1.3, r * 1.3);
                    ctx.DrawGeometry(BrushFor(Color.FromRgb(0xFF, 0xF6, 0xD0), 1 - k), null, Star4(at, r));
                    break;
                }
                case BitKind.Feather:
                {
                    double alpha = p.Land < 0 ? 1 : 1 - Seg(p.Life - p.Land, 1.2, 2);
                    if (alpha <= 0) break;
                    double u0 = state.BodyHeight / 38 * s;
                    using (ctx.PushTransform(Matrix.CreateRotation(p.Land < 0 ? Math.Sin(p.Life * 3 + p.Seed) * 0.7 : 1.3) * Matrix.CreateTranslation(at)))
                        ctx.DrawEllipse(BrushFor(Colors.White, alpha), null, default, 1.6 * u0, 4.2 * u0);
                    break;
                }
            }
        }
    }

    /// <summary>위에서 내려오는 빛줄기. 넓고 옅은 빛부터 좁고 진한 빛까지 겹쳐 가장자리를 부드럽게 한다.</summary>
    private static void DrawBeam(DrawingContext ctx, Rect box, double strength)
    {
        double x = box.Center.X, bottom = box.Bottom, h = box.Height, top = bottom - h * 2.6;
        foreach (var (wt, wb, al) in new[] { (0.6, 1.5, 0.07), (0.42, 1.1, 0.09), (0.26, 0.75, 0.12) })
        {
            var brush = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(x, top, RelativeUnit.Absolute),
                EndPoint = new RelativePoint(x, bottom, RelativeUnit.Absolute),
                GradientStops =
                {
                    new GradientStop(Color.FromArgb(0, 255, 240, 190), 0),
                    new GradientStop(Color.FromArgb(Byte(al * 0.6 * strength), 255, 240, 190), 0.55),
                    new GradientStop(Color.FromArgb(Byte(al * strength), 255, 240, 190), 1),
                },
            };
            var geo = new StreamGeometry();
            using (var g = geo.Open())
            {
                g.BeginFigure(new Point(x - h * wt, top), true);
                g.LineTo(new Point(x + h * wt, top));
                g.LineTo(new Point(x + h * wb, bottom));
                g.LineTo(new Point(x - h * wb, bottom));
                g.EndFigure(true);
            }
            ctx.DrawGeometry(brush, null, geo);
        }
    }

    // ───────────────────────── 그리기: 몸과 부품 ─────────────────────────

    /// <summary>
    /// 몸과 몸에 붙은 부품을 그린다. 먼 쪽 날개 → 몸(변신 중이면 옛 몸과 새 몸을 섞어) → 화살촉·뿔·가까운 날개·링 순서.
    /// box는 활공으로 떠오른 몸 자리다. paint가 몸 그림을 찍는다.
    /// </summary>
    public static void DrawBody(DrawingContext ctx, Rect box, RunnerPose pose, SpriteAnchors a, AngelDevilState state,
        double usagePercent, CoatPainter paint)
    {
        var look = LookOf(state);
        double u = Math.Clamp(usagePercent / 100, 0, 1), t = state.Clock;
        int facing = pose.Facing >= 0 ? 1 : -1;
        box = box.Translate(new Vector(look.Dx * box.Height * facing, look.Dy * box.Height));
        double k = box.Height / a.Height, unit = a.Height / CatHeight;
        // 프레임 픽셀 → 화면. 왼쪽을 보면 좌우를 뒤집는다.
        var toScreen = Matrix.CreateScale(facing * k, k) * Matrix.CreateTranslation(facing > 0 ? box.X : box.Right, box.Y);

        var root = new Point(a.Shoulder.X, a.Shoulder.Y + 4 * unit);
        double flapA = Lerp(Math.Sin(t * (4 + u * 6)) * 0.35, -0.55, state.Glide);
        double flapD = Math.Sin(t * (6 + u * 10)) * 0.45;

        using (ctx.PushTransform(toScreen))
        {
            var farRoot = new Point(root.X + 6 * unit, root.Y - unit);
            DrawBatWing(ctx, farRoot, flapD * 0.8 + 0.2, look.BatScale * 0.8 * unit, look.BatUnfurl, BatFar, BatFarEdge, flapD / 0.45);
            if (look.WingShow) DrawFeatherWing(ctx, farRoot, flapA * 0.8 + 0.15, 0.85 * unit, FeatherFar, FeatherFarEdge, look);
        }

        // 몸. 변신 중에는 옛 몸 위에 새 몸을 점점 진하게 겹쳐 몸 전체가 서서히 물든다.
        double eyes = look.Eyes * (0.45 + 0.55 * u);
        double rim = Math.Max(1, 1.3 * k * unit);
        // core는 몸 자체, extras는 몸 밖으로 번지는 것(악마 테두리, 천사 금빛)의 진하기.
        // 옛 몸 테두리·빛은 새 몸이 진해지는 만큼 옅어져야 새 몸 둘레에 남지 않는다. 옛 몸 자체는 새 몸 밑에 그대로 깐다.
        void Body(bool devil, double core = 1, double extras = 1)
        {
            if (devil)
            {
                if (extras > 0.01)
                    foreach (var (dx, dy) in new[] { (rim, 0.0), (-rim, 0.0), (0.0, rim), (0.0, -rim) })
                        paint(Coat.DevilRim, 0.6 * extras, box.Translate(new Vector(dx, dy)));
                if (core <= 0.01) return;
                paint(Coat.Devil, core, box);
                if (eyes > 0.01) paint(Coat.DevilEyes, Math.Min(1, eyes) * core, box);
            }
            else
            {
                double glow = Math.Max(1, 1.6 * k * unit);
                if (extras > 0.01)
                    for (int i = 0; i < 8; i++)
                    {
                        double an = i * Math.PI / 4;
                        paint(Coat.AngelGlow, 0.12 * extras, box.Translate(new Vector(Math.Cos(an) * glow, Math.Sin(an) * glow)));
                    }
                if (core > 0.01) paint(Coat.Angel, core, box);
            }
        }

        if (!look.HasOver || look.Blend <= 0) Body(look.Devil);
        else if (look.Blend >= 1) Body(look.OverDevil);
        else
        {
            // 몸 전체가 한꺼번에 옛 색에서 새 색으로 서서히 물든다. 중간쯤엔 몸 전체가 은은하게
            // 달아오르거나(천사→악마, 주황) 밝아진다(악마→천사, 금빛).
            Body(look.Devil, 1, 1 - look.Blend);
            Body(look.OverDevil, look.Blend, look.Blend);
            double glow = (look.Embers ? 0.45 : 0.55) * Math.Sin(Math.PI * look.Blend);
            if (glow > 0.02) paint(look.Embers ? Coat.EmberTint : Coat.GoldTint, glow, box);
        }

        using (ctx.PushTransform(toScreen))
        {
            if (look.Flash > 0)
            {
                // 눈에 불이 켜지는 순간 번쩍
                for (int i = 1; i <= 4; i++)
                    ctx.DrawEllipse(BrushFor(Color.FromRgb(255, 60, 80), 0.2 * look.Flash), null, a.Eye, 5.5 * i * unit, 5.5 * i * unit);
            }
            DrawArrow(ctx, a, look.Arrow * unit);
            DrawHorns(ctx, a, look.Horns * unit, look.HornWobble);
            DrawBatWing(ctx, root, flapD, look.BatScale * unit, look.BatUnfurl, Bat, BatEdge, flapD / 0.45);
            if (look.HaloShow) DrawHalo(ctx, a, unit, look, Math.Min(1, 1 - u), t);
            if (look.WingShow) DrawFeatherWing(ctx, root, flapA, unit, Feather, FeatherEdge, look);
        }
    }

    /// <summary>깃털 날개: 덮깃 하나 + 깃털 넷. 천사→악마 때는 끝부터 타고, 악마→천사 때는 뿌리부터 하나씩 자란다.</summary>
    private static readonly (double Angle, double Length)[] Feathers = { (-2.05, 33), (-2.3, 30), (-2.55, 26), (-2.8, 20) };

    private static void DrawFeatherWing(DrawingContext ctx, Point at, double angle, double scale, Color color, Color edge, Look look)
    {
        using var _ = ctx.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateRotation(angle) * Matrix.CreateTranslation(at));
        (double Size, double Alpha, Color Color, bool Glow) State(int i, double threshold)
        {
            if (look.WingGrowing)
            {
                double g = look.GrowOf(i);
                return (g, Math.Min(1, g * 1.6), color, false);
            }
            if (look.WingBurn <= 0) return (1, 1, color, false);
            double l = Clamp01((look.WingBurn - threshold) / 0.36);
            var c = l < 0.35 ? Mix(color, Burn, l / 0.35) : Mix(Burn, Char, (l - 0.35) / 0.65);
            return (1 - 0.75 * Seg(l, 0.3, 1), 1 - Seg(l, 0.75, 1), c, l > 0 && l < 0.65);
        }

        for (int j = 0; j < Feathers.Length; j++)
        {
            var (size, alpha, c, glow) = State(j + 1, j * 0.16);
            if (size <= 0.01 || alpha <= 0.01) continue;
            var (ang, len) = Feathers[j];
            using (ctx.PushTransform(Matrix.CreateRotation(ang + Math.PI / 2)))
            {
                var center = new Point(0, -len * size / 2);
                double rx = 4.2 * Math.Min(1, size + 0.25), ry = len * size / 2;
                if (glow) ctx.DrawEllipse(BrushFor(EmberGlow, 0.35 * alpha), null, center, rx + 2.5, ry + 2.5);
                ctx.DrawEllipse(BrushFor(c, alpha), PenFor(edge, alpha, 1), center, rx, ry);
            }
        }
        var (s0, a0, c0, g0) = State(0, 0.62);
        if (s0 <= 0.01 || a0 <= 0.01) return;
        using (ctx.PushTransform(Matrix.CreateRotation(-0.6) * Matrix.CreateTranslation(-6 * s0, -6 * s0)))
        {
            if (g0) ctx.DrawEllipse(BrushFor(EmberGlow, 0.35 * a0), null, default, (9 + 2.5) * s0, (6 + 2.5) * s0);
            ctx.DrawEllipse(BrushFor(c0, a0), null, default, 9 * s0, 6 * s0);
        }
    }

    /// <summary>박쥐 날개: 어깨에서 팔뼈가 손목까지 가고, 손목에서 손가락뼈 셋이 부채처럼 펴진다. 막은 손가락 끝 사이에서 안쪽으로 파인다.</summary>
    private static readonly (double Angle, double Length)[] BatOpen = { (3.405, 27), (2.793, 23.5), (2.185, 20.5) };
    private static readonly (double Angle, double Length)[] BatFold = { (1.55, 13), (1.42, 12), (1.3, 11) };

    private static void DrawBatWing(DrawingContext ctx, Point at, double angle, double scale, double unfurl, Color color, Color edge, double flex)
    {
        if (scale <= 0.01) return;
        using var _ = ctx.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateRotation(angle + (1 - unfurl) * 0.6) * Matrix.CreateTranslation(at));
        DrawBatShape(ctx, color, edge, unfurl, flex);
    }

    private static void DrawBatShape(DrawingContext ctx, Color color, Color edge, double open, double flex)
    {
        var shoulder = new Point(2, 1);
        var wrist = new Point(Lerp(-3, -8, open), Lerp(-13, -20, open) + flex * 1.2);
        Span<Point> tips = stackalloc Point[3];
        for (int i = 0; i < 3; i++)
        {
            double ang = Lerp(BatFold[i].Angle, BatOpen[i].Angle, open) + flex * (0.14 - i * 0.05);
            double len = Lerp(BatFold[i].Length, BatOpen[i].Length, open);
            tips[i] = new Point(wrist.X + Math.Cos(ang) * len, wrist.Y + Math.Sin(ang) * len);
        }
        var back = new Point(-4, 3);
        var armBend = new Point(shoulder.X - 1, wrist.Y * 0.45);

        var membrane = new StreamGeometry();
        using (var g = membrane.Open())
        {
            g.BeginFigure(new Point(shoulder.X + 1, shoulder.Y + 1), true);
            g.QuadraticBezierTo(armBend, wrist);
            g.QuadraticBezierTo(new Point(Lerp(wrist.X, tips[0].X, 0.5), Lerp(wrist.Y, tips[0].Y, 0.5) - 3.5), tips[0]);
            for (int i = 0; i < 3; i++)
            {
                var from = tips[i];
                var to = i < 2 ? tips[i + 1] : back;
                var mid = new Point((from.X + to.X) / 2, (from.Y + to.Y) / 2);
                g.QuadraticBezierTo(new Point(Lerp(mid.X, wrist.X, 0.42), Lerp(mid.Y, wrist.Y, 0.42)), to);
            }
            g.EndFigure(true);
        }
        var fill = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(wrist, RelativeUnit.Absolute),
            EndPoint = new RelativePoint(tips[1], RelativeUnit.Absolute),
            GradientStops =
            {
                new GradientStop(Mix(color, Color.FromRgb(0x8A, 0x3A, 0x72), 0.45), 0),
                new GradientStop(Mix(color, Color.FromRgb(0x5A, 0x23, 0x50), 0.25), 0.55),
                new GradientStop(color, 1),
            },
        };
        ctx.DrawGeometry(fill, PenFor(edge, 1, 1.1), membrane);

        // 뼈: 팔은 굵게, 손가락은 끝으로 갈수록 가늘게
        var bone = Mix(color, Color.FromRgb(0xC2, 0x5A, 0x8A), 0.5);
        var arm = new StreamGeometry();
        using (var g = arm.Open())
        {
            g.BeginFigure(shoulder, false);
            g.QuadraticBezierTo(armBend, wrist);
            g.EndFigure(false);
        }
        ctx.DrawGeometry(null, PenFor(bone, 1, 2.2), arm);
        for (int i = 0; i < 3; i++)
        {
            var mid = new Point(Lerp(wrist.X, tips[i].X, 0.5), Lerp(wrist.Y, tips[i].Y, 0.5));
            ctx.DrawLine(PenFor(bone, 1, 1.3 - i * 0.15), wrist, mid);
            ctx.DrawLine(PenFor(bone, 1, 0.75), mid, tips[i]);
        }
        // 손목 마디와 엄지 발톱
        ctx.DrawEllipse(BrushFor(bone, 1), null, wrist, 1.5, 1.5);
        using (ctx.PushTransform(Matrix.CreateRotation(-0.5) * Matrix.CreateTranslation(wrist)))
        {
            var claw = new StreamGeometry();
            using (var g = claw.Open())
            {
                g.BeginFigure(new Point(-1.2, 0), true);
                g.QuadraticBezierTo(new Point(-0.6, -4.2), new Point(2.6, -4.6));
                g.QuadraticBezierTo(new Point(0.6, -2.6), new Point(1.2, 0));
                g.EndFigure(true);
            }
            ctx.DrawGeometry(BrushFor(Horn, 1), PenFor(HornEdge, 1, 0.6), claw);
        }
    }

    private static void DrawHornShape(DrawingContext ctx)
    {
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            g.BeginFigure(new Point(-3.6, 0), true);
            g.QuadraticBezierTo(new Point(-4.5, -9), new Point(1.5, -13));
            g.QuadraticBezierTo(new Point(0, -6), new Point(3.6, 0));
            g.EndFigure(true);
        }
        ctx.DrawGeometry(BrushFor(Horn, 1), PenFor(HornEdge, 1, 0.9), geo);
    }

    private static void DrawHorns(DrawingContext ctx, SpriteAnchors a, double scale, double wobble)
    {
        if (scale <= 0.01) return;
        foreach (var (at, lean) in new[] { (a.HornBack, -0.25), (a.HornFront, 0.2) })
            using (ctx.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateRotation(lean + wobble) * Matrix.CreateTranslation(at)))
                DrawHornShape(ctx);
    }

    private static void DrawArrowShape(DrawingContext ctx)
    {
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            g.BeginFigure(new Point(9, 0), true);
            g.LineTo(new Point(-1, -5.5));
            g.QuadraticBezierTo(new Point(1, 0), new Point(-1, 5.5));
            g.EndFigure(true);
        }
        ctx.DrawGeometry(BrushFor(Horn, 1), PenFor(HornEdge, 1, 0.9), geo);
    }

    private static void DrawArrow(DrawingContext ctx, SpriteAnchors a, double scale)
    {
        if (scale <= 0.01) return;
        using (ctx.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateRotation(a.TailAngle) * Matrix.CreateTranslation(a.Tail)))
            DrawArrowShape(ctx);
    }

    /// <summary>링. 금이 가면 떨리며 깜빡이고, 그려지는 중이면 끝에 반짝이가 달린다. 한가할수록 환하다.</summary>
    private static void DrawHalo(DrawingContext ctx, SpriteAnchors a, double unit, Look look, double bright, double t)
    {
        double cx = a.Halo.X, cy = a.Halo.Y + Math.Sin(t * 3) * 1.2 * unit;
        if (look.HaloCrack > 0) cx += Math.Sin(t * 80) * look.HaloCrack * 0.9 * unit;
        double alpha = look.HaloCrack > 0 ? 0.65 + 0.35 * Math.Abs(Math.Sin(t * 40)) : 0.6 + 0.4 * bright;
        using var _ = ctx.PushTransform(Matrix.CreateScale(unit, unit) * Matrix.CreateTranslation(cx, cy));

        double start = -Math.PI / 2, end = start + Math.PI * 2 * look.HaloDraw;
        var ring = look.HaloDraw >= 1
            ? EllipseArc(default, 12, 3.6, -0.08, 0, Math.PI * 2, 40)
            : EllipseArc(default, 12, 3.6, -0.08, start, end, Math.Max(2, (int)(40 * look.HaloDraw)));
        var gold = look.HaloGlow > 0 ? Mix(HaloGold, Colors.White, look.HaloGlow * 0.6) : HaloGold;
        // 번지는 빛: 굵고 옅은 선을 먼저 깐다.
        double glow = 0.1 + 0.15 * bright + 0.25 * look.HaloGlow;
        ctx.DrawGeometry(null, PenFor(HaloGlow, glow * alpha, 5.5 + 2 * look.HaloGlow), ring);
        ctx.DrawGeometry(null, PenFor(gold, alpha, 3.2 + look.HaloGlow), ring);

        if (look.HaloDraw > 0 && look.HaloDraw < 1)
        {
            var tip = Rotate(new Point(12 * Math.Cos(end), 3.6 * Math.Sin(end)), -0.08);
            ctx.DrawEllipse(BrushFor(Colors.White, 0.4), null, tip, 4, 4);
            ctx.DrawGeometry(BrushFor(Colors.White, 1), null, Star4(tip, 3.2));
        }
        if (look.HaloCrack > 0)
        {
            var pen = PenFor(Color.FromRgb(0x6B, 0x45, 0x00), 1, 0.9);
            foreach (double ang in new[] { 0.5, 2.3, 4.1 })
            {
                var p = Rotate(new Point(12 * Math.Cos(ang), 3.6 * Math.Sin(ang)), -0.08);
                double l = 3.5 * look.HaloCrack;
                var zig = new StreamGeometry();
                using (var g = zig.Open())
                {
                    g.BeginFigure(new Point(p.X - 0.6, p.Y - l * 0.6), false);
                    g.LineTo(new Point(p.X + 0.7, p.Y - l * 0.1));
                    g.LineTo(new Point(p.X - 0.5, p.Y + l * 0.3));
                    g.LineTo(new Point(p.X + 0.5, p.Y + l * 0.7));
                    g.EndFigure(false);
                }
                ctx.DrawGeometry(null, pen, zig);
            }
        }
    }

    // ───────────────────────── 도우미 ─────────────────────────

    /// <summary>기울인 타원의 호를 선분으로 잇는다. 끝이 둥근 펜으로 그린다.</summary>
    private static StreamGeometry EllipseArc(Point center, double rx, double ry, double tilt, double from, double to, int segments)
    {
        var geo = new StreamGeometry();
        using var g = geo.Open();
        for (int i = 0; i <= segments; i++)
        {
            double an = from + (to - from) * i / segments;
            var p = Rotate(new Point(rx * Math.Cos(an), ry * Math.Sin(an)), tilt);
            p = new Point(p.X + center.X, p.Y + center.Y);
            if (i == 0) g.BeginFigure(p, false);
            else g.LineTo(p);
        }
        g.EndFigure(false);
        return geo;
    }

    private static StreamGeometry Star4(Point c, double r)
    {
        var geo = new StreamGeometry();
        using var g = geo.Open();
        g.BeginFigure(new Point(c.X, c.Y - r), true);
        g.QuadraticBezierTo(c, new Point(c.X + r, c.Y));
        g.QuadraticBezierTo(c, new Point(c.X, c.Y + r));
        g.QuadraticBezierTo(c, new Point(c.X - r, c.Y));
        g.QuadraticBezierTo(c, new Point(c.X, c.Y - r));
        g.EndFigure(true);
        return geo;
    }

    private static Point Rotate(Point p, double angle)
    {
        double c = Math.Cos(angle), s = Math.Sin(angle);
        return new Point(p.X * c - p.Y * s, p.X * s + p.Y * c);
    }

    // 입자는 옅어지며 사라지므로 진하기를 32단계로 끊어 붓·펜을 돌려 쓴다. 매 프레임 새로 만들지 않게.
    private const int AlphaSteps = 32;
    private static readonly Dictionary<uint, IImmutableBrush> Brushes = new();
    private static readonly Dictionary<(uint, double), ImmutablePen> Pens = new();

    private static Color Quantize(Color c, double alpha) =>
        Color.FromArgb((byte)(Math.Round(Clamp01(alpha) * AlphaSteps) * 255 / AlphaSteps), c.R, c.G, c.B);

    private static IImmutableBrush BrushFor(Color c, double alpha)
    {
        uint key = Quantize(c, alpha).ToUInt32();
        if (Brushes.TryGetValue(key, out var brush)) return brush;
        if (Brushes.Count >= 1024) Brushes.Clear();
        return Brushes[key] = new ImmutableSolidColorBrush(Color.FromUInt32(key));
    }

    private static ImmutablePen PenFor(Color c, double alpha, double thickness)
    {
        var key = (Quantize(c, alpha).ToUInt32(), Math.Round(thickness, 2));
        if (Pens.TryGetValue(key, out var pen)) return pen;
        if (Pens.Count >= 512) Pens.Clear();
        return Pens[key] = new ImmutablePen(BrushFor(c, alpha), key.Item2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
    }

    private static byte Byte(double alpha) => (byte)Math.Round(Clamp01(alpha) * 255);

    private static Color Mix(Color a, Color b, double k)
    {
        k = Clamp01(k);
        return Color.FromRgb((byte)Math.Round(Lerp(a.R, b.R, k)), (byte)Math.Round(Lerp(a.G, b.G, k)), (byte)Math.Round(Lerp(a.B, b.B, k)));
    }

    private static double Clamp01(double v) => Math.Clamp(v, 0, 1);
    private static double Seg(double t, double a, double b) => Clamp01((t - a) / (b - a));
    private static double Lerp(double a, double b, double k) => a + (b - a) * k;
    private static double Mod(double a, double n) => ((a % n) + n) % n;
    private static double Ease(double k) => k < 0.5 ? 4 * k * k * k : 1 - Math.Pow(-2 * k + 2, 3) / 2;

    private static double BackOut(double k)
    {
        if (k <= 0) return 0;
        const double c1 = 1.70158, c3 = c1 + 1;
        return 1 + c3 * Math.Pow(k - 1, 3) + c1 * Math.Pow(k - 1, 2);
    }

    private static double ElasticOut(double k) =>
        k <= 0 ? 0 : k >= 1 ? 1 : Math.Pow(2, -10 * k) * Math.Sin((k * 10 - 0.75) * (2 * Math.PI / 3)) + 1;

    private static double Rand(double min, double max) => min + (max - min) * Random.Shared.NextDouble();
}
