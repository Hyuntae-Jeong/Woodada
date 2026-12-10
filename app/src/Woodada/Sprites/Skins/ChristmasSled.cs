// Copyright (c) 2026 Hyuntae Jeong. All rights reserved.
// 이 파일은 Woodada 스페셜 스킨 디자인으로, MIT License 적용 대상이 아닙니다. 사용 조건은 같은 폴더의 LICENSE를 보세요.
// This file is a Woodada special skin design and is NOT covered by the MIT License. See LICENSE in this folder.

using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Woodada.Core;

namespace Woodada.Sprites;

/// <summary>
/// 썰매 보너스: 한 러너가 루돌프냥, 다른 러너가 산타냥을 입으면 루돌프냥이 앞에서 썰매를 끌고 산타냥이 썰매에 탄다.
/// 오버레이·한정 판매 무대가 저마다 하나씩 갖고, 러너들이 움직인 바로 뒤에 Step을 부른다.
///  · 썰매 속도·코·방울은 루돌프냥이 입은 러너의 지표를 따른다. 루돌프냥 러너가 평소처럼 달리고 썰매는 따라온다.
///  · 선물 던지는 간격은 산타냥이 입은 러너의 지표를 따른다. 선물은 썰매 뒤에 실린 자루에서 나온다.
///  · 썰매는 루돌프냥이 지나온 길을 몸 길이 하나만큼 뒤에서 따라온다. 벽에서 루돌프냥이 먼저 돌고, 썰매는 그 자리까지 와서 따라 돈다(U턴).
///  · 하늘로 뜨기는 사용률과 상관없이 가끔 아무 때나 한다. 땅에서 GroundSeconds만큼 달리다 FlightSeconds만큼 날며 반짝이 꼬리를 남긴다.
///  · 땅에서 달릴 때는 썰매 날 뒤로 눈가루가 튄다.
///  · 개발용 빌드에서는 둘이 합체해 있는 동안 둘레에 눈이 내린다(Snowfall).
/// 좌표는 트랙(러너 State.X와 같은 화면 좌표)이고, 높이는 바닥에서 아래로 +다(바닥 위는 음수).
/// 썰매 그림 좌표는 고양이 프레임 픽셀(키 73) 기준이며 2026-12-07 시안의 썰매를 그대로 옮겼다.
/// </summary>
public sealed class SledTeam
{
    private const int MaxFlecks = 160;

    /// <summary>땅에서 달리는 시간(초) 범위. 이만큼 달리다 하늘로 뜬다. 작업표시줄에 늘 있으니 너무 자주 날면 정신없다.</summary>
    private static readonly (double Min, double Max) GroundSeconds = (30, 90);
    /// <summary>한 번 날 때 떠 있는 시간(초) 범위.</summary>
    private static readonly (double Min, double Max) FlightSeconds = (6, 12);
    /// <summary>썰매를 처음 묶은 뒤 첫 비행까지(초). "썰매 태우기"를 누르고 오래 기다리지 않게 짧게 둔다.</summary>
    private static readonly (double Min, double Max) FirstGroundSeconds = (8, 15);
    /// <summary>한정 판매 무대처럼 잠깐 보는 곳의 땅·하늘 시간(초).</summary>
    private static readonly (double Min, double Max) DemoGroundSeconds = (4, 8), DemoFlightSeconds = (4, 6);

    /// <summary>잠깐 보는 무대용: 자주 난다.</summary>
    public bool Demo { get; init; }

    /// <summary>등장 연출처럼 날고 내리는 때를 직접 정하는 곳에서 쓴다. true면 계속 날고 false면 땅에 있다. null이면 저절로 번갈아 간다.</summary>
    internal bool? HoldFlight { get; set; }

    /// <summary>끄는 루돌프냥과 타는 산타냥. 둘 중 하나라도 없으면 썰매가 없다.</summary>
    internal RunnerInstance? Deer { get; private set; }
    internal RunnerInstance? Santa { get; private set; }

    public bool Active => Deer is not null && Santa is not null;

    /// <summary>이 러너가 썰매에 묶여 있어서 따로 그리지 않는지.</summary>
    public bool Rides(RunnerInstance runner) => Active && (runner == Deer || runner == Santa);

    /// <summary>썰매 한 벌의 키(루돌프냥 몸 키, px)와 썰매 그림 한 칸(px).</summary>
    internal double Height, Unit;
    /// <summary>썰매 가운데(트랙 X)와 방향.</summary>
    internal double SledX;
    internal int Dir = 1;
    /// <summary>썰매가 달리는 속도(px/초).</summary>
    internal double Speed;
    /// <summary>썰매 날 바닥(바닥에서 아래로 +). 땅에서는 덜컹이고 하늘에서는 떠 있다.</summary>
    internal double SledY;
    /// <summary>루돌프냥 몸이 떠오른 높이(px, 위가 +). 하늘에서는 썰매보다 조금 더 높이 난다.</summary>
    internal double DeerRise;
    /// <summary>썰매에 앉은 산타냥 몸 상자 왼쪽(트랙 X)과 크기.</summary>
    internal double SantaX;
    internal Size SantaSize;
    /// <summary>썰매 뒤에 실린 자루의 기울기. 썰매가 덜컹일 때 같이 흔들린다.</summary>
    internal double SackAngle;
    /// <summary>0~1. 하늘로 뜬 정도.</summary>
    internal double Lift;
    internal bool Flying;
    internal double Clock;
    internal readonly List<Fleck> Flecks = new();
    private double _snowAcc, _sparkAcc;
    /// <summary>지금 땅(또는 하늘)에 남은 시간(초). NaN이면 막 묶여서 아직 안 정했다.</summary>
    private double _flightTimer = double.NaN;

    /// <summary>눈가루(땅) 또는 반짝이(하늘). 썰매가 지나간 자리에 남는다.</summary>
    internal sealed class Fleck
    {
        public bool Spark;
        public double X, Y, Vx, Vy, R, Age, Life;
        public Color Color;
    }

    // ───────── 둘레에 내리는 눈 ─────────

    /// <summary>
    /// 한꺼번에 내리고 있는 눈송이 수. 위에서 막 나타나는 것까지 세서, 또렷이 보이는 건 2~3개쯤이다.
    /// 많으면 눈 내리는 곳이 상자처럼 보인다(처음엔 화면에 수십 개였다).
    /// </summary>
    private const int SnowCount = 4;
    /// <summary>
    /// Wind는 한 송이가 금방 지나가고 앞 끝에서 나타나고 뒤 끝에서 흐려지는 동안이 길어서,
    /// 또렷한 게 2~3개가 되려면 더 자주, 더 많이 만들어야 한다.
    /// </summary>
    private const int WindSnowCount = 7;
    private static readonly (double Min, double Max) WindSnowGapSeconds = (0.15, 0.55);
    /// <summary>한 송이가 내려앉은 뒤 다음 송이가 생기기까지(초). 한꺼번에 몰려 생기지 않게 띄운다.</summary>
    private static readonly (double Min, double Max) SnowGapSeconds = (0.3, 1.2);
    /// <summary>썰매 한 벌 앞뒤로 눈이 더 내리는 너비(몸 키 단위).</summary>
    private const double SnowMargin = 1.2;
    /// <summary>바닥에 닿은 눈송이가 녹아 사라지는 시간(초).</summary>
    internal const double SnowMeltSeconds = 0.35;

    /// <summary>
    /// 둘이 합체해 있는 동안 둘레에 눈이 내리는지. 지금은 개발용 빌드에서만 켠다.
    /// 장면 전체에 눈이 내리는 등장 연출은 끈다.
    /// </summary>
    public bool Snowfall { get; init; } = AppInfo.IsDev;

    /// <summary>눈이 움직이는 방식.</summary>
    public enum SnowMotion
    {
        /// <summary>위에서 아래로 하늘거리며 내린다. 눈 내리는 곳이 썰매를 따라다닌다.</summary>
        Fall,
        /// <summary>제자리에서 천천히 내리는 눈 속을 썰매가 달려 나가서, 눈송이가 앞에서 나타나 뒤로 흘러간다.</summary>
        Wind,
    }

    /// <summary>Wind로 정했다(2026-12-10). Fall은 견줘 본 방식으로 남겨 둔다.</summary>
    internal const SnowMotion DefaultSnowMotion = SnowMotion.Wind;
    public SnowMotion SnowStyle { get; set; } = DefaultSnowMotion;
    /// <summary>Wind: 달리면서 맞는 바람. 썰매가 서 있어도 눈송이가 이만큼(몸 키/초) 뒤로 간다.</summary>
    private const double SnowWind = 0.5;

    /// <summary>눈이 내리는 곳의 가운데(트랙 X)와 반너비(px). 썰매 뒤 끝~루돌프냥 앞 끝에 SnowMargin만큼씩 더 둔다.</summary>
    internal double SnowCenterX, SnowHalfWidth;
    /// <summary>눈이 생기는 높이(바닥에서 잰 음수, 띠 맨 위). 여기서부터 내려오며 서서히 나타난다.</summary>
    internal double SnowTop;
    internal readonly List<Snowflake> Snow = new();
    private double _snowGap;
    private bool _snowPrimed;

    /// <summary>
    /// 눈송이 하나. X는 SnowCenterX에서 잰 거리라 썰매 한 벌을 따라다니고, Y는 바닥에서 잰다(위가 음수).
    /// Near면 썰매 앞에 그리는 가까운 눈(크고 진하다), 아니면 뒤에 그리는 먼 눈. Crystal이면 육각 눈결정으로 그린다.
    /// </summary>
    internal sealed class Snowflake
    {
        public double X, Y, Vy, R, Sway, Phase, Spin, Age, Melt = -1;
        public bool Near, Crystal;
    }

    /// <summary>썰매 한 벌이 몸 위로 더 차지하는 높이(화면 단위): 하늘로 뜬 썰매와 그 위 산타냥·모자, 루돌프냥 뿔까지.</summary>
    public static int Headroom(int height) => (int)Math.Ceiling(height * 1.25) + 4;

    public void Step(double dt, IReadOnlyList<RunnerInstance> runners)
    {
        RunnerInstance? deer = null, santa = null;
        foreach (var r in runners)
        {
            if (deer is null && r.Skin == RunnerSkin.Rudolph) deer = r;
            else if (santa is null && r.Skin == RunnerSkin.Santa) santa = r;
        }
        if (deer is null || santa is null)
        {
            Release();
            return;
        }
        if (deer != Deer || santa != Santa)
        {
            Release();
            Deer = deer;
            Santa = santa;
        }

        var body = deer.BodySize;
        double h = body.Height, w = body.Width, u = h / AngelDevilSkin.CatHeight;
        Height = h;
        Unit = u;

        // 썰매는 루돌프냥이 몸 길이 하나 전에 있던 자리(몸 가운데)에 온다. 똑바로 달리면 시안처럼 루돌프냥 바로 뒤다.
        var trail = deer.Behind(w) ?? new TrailSample(deer.Odometer, deer.State.X, deer.State.Direction, deer.State.GaitPhase);
        double sledX = trail.X + w / 2;
        // 다른 모니터로 옮겨져 새 자리에서 출발했으면 남은 눈가루가 엉뚱한 곳에 그려지지 않게 비운다.
        if (Math.Abs(sledX - SledX) > w * 4) Flecks.Clear();
        SledX = sledX;
        Dir = trail.Direction;
        Speed = deer.State.Speed;

        // 하늘로 뜨기: 사용률과 상관없이 땅과 하늘을 아무렇게나 정한 시간만큼 번갈아 간다.
        if (double.IsNaN(_flightTimer)) _flightTimer = Rand(Demo ? DemoGroundSeconds : FirstGroundSeconds);
        _flightTimer -= dt;
        if (HoldFlight is { } hold) Flying = hold;
        else if (_flightTimer <= 0)
        {
            Flying = !Flying;
            _flightTimer = Rand(Flying ? (Demo ? DemoFlightSeconds : FlightSeconds) : (Demo ? DemoGroundSeconds : GroundSeconds));
        }
        Lift += ((Flying ? 1 : 0) - Lift) * Math.Min(1, dt * 1.7);
        Clock += dt;
        double rise = Lift * h * (0.55 + 0.05 * Math.Sin(Clock * 3));
        SledY = -rise + 0.6 * u * Math.Sin(Clock * 11) * (1 - Lift);
        DeerRise = rise + Lift * 0.06 * h;
        SackAngle = -0.08 + 0.03 * Math.Sin(Clock * 9);

        // 산타냥은 썰매 가운데보다 조금 뒤에 앉는다. 다리를 모은 가운데 프레임이라 몸 가운데쯤이 엉덩이다.
        SantaSize = santa.Sprite.Measure(h);
        double seat = SledX - Dir * 8 * u;
        SantaX = seat - SantaSize.Width * (Dir > 0 ? 0.55 : 0.45);
        // 썰매가 풀리면 산타냥은 지금 자리에서 다시 달린다.
        santa.State.X = SantaX;
        santa.State.Direction = Dir;

        var ride = santa.Christmas;
        ride.Riding = true;
        ride.RideDir = Dir;
        ride.RideV = Speed;
        ride.RideHeight = h;
        var mouth = new Point(-44 + 18 * Math.Sin(SackAngle), -34 - 18 * Math.Cos(SackAngle));
        ride.RideMouth = new Point(SledX + Dir * mouth.X * u, SledY + mouth.Y * u);
        deer.Christmas.Rise = DeerRise;

        // 눈가루는 여전히 루돌프냥 쪽 사용률을 따른다(빨리 달릴수록 많이 튄다).
        SpawnFlecks(dt, deer.Usage, deer, h, u, w);
        StepFlecks(dt, h);
        if (Snowfall) StepSnow(dt, deer, h, w);
    }

    /// <summary>
    /// 둘레에 내리는 눈. 눈 내리는 곳은 썰매 한 벌을 따라다닌다(X는 그 가운데에서 잰다).
    ///  · Fall: 띠 맨 위에서 생겨 좌우로 하늘거리며 내려오고 바닥에 닿으면 녹는다. 달리는 만큼 뒤로 조금 밀린다.
    ///  · Wind: 눈송이는 제자리에서 천천히 내리고 썰매가 그 속을 달려 나간다. 그래서 앞에서 나타나 뒤로 흘러간다.
    ///    가까운 눈은 더 빨리, 먼 눈은 더 느리게 지나가서 깊이가 느껴진다.
    /// </summary>
    private void StepSnow(double dt, RunnerInstance deer, double h, double w)
    {
        // U턴 중에는 루돌프냥과 썰매가 엇갈려 있으니 둘을 다 감싸게 잡는다.
        double left = Math.Min(SledX - ChristmasSkin.SledHalfWidth * Unit, deer.State.X);
        double right = Math.Max(SledX + ChristmasSkin.SledHalfWidth * Unit, deer.State.X + w);
        double center = (left + right) / 2;
        // 눈 내리는 곳이 이번에 옮겨 간 거리. 바닥·바람 속 눈은 그만큼 뒤로 가야 제자리에 있는 것처럼 보인다.
        // 다른 모니터로 옮겨져 크게 뛰었으면 처음부터 다시 뿌린다.
        double moved = center - SnowCenterX;
        if (_snowPrimed && Math.Abs(moved) > 4 * w)
        {
            Snow.Clear();
            _snowPrimed = false;
        }
        if (!_snowPrimed) moved = 0;
        SnowCenterX = center;
        SnowHalfWidth = (right - left) / 2 + SnowMargin * h;
        double top = SnowTop = -(h + Headroom((int)Math.Ceiling(h)));
        bool wind = SnowStyle == SnowMotion.Wind;
        if (!_snowPrimed)
        {
            // 합체한 순간부터 내리고 있던 것처럼 흩어서 미리 뿌려 둔다.
            _snowPrimed = true;
            for (int i = 0, count = wind ? WindSnowCount : SnowCount; i < count; i++)
                if (wind) SpawnSnow(h, Rand(-1, 1) * SnowHalfWidth, Rand(0.65 * top, -0.15 * h), Rand(1, 3));
                else SpawnSnow(h, Spread(), Rand(top, -0.1 * h), Rand(1, 3));
        }
        // 녹는 송이는 빼고 세서, 모자라면 조금 기다렸다가 하나 더 만든다. Fall은 맨 위, Wind는 썰매 앞 끝에서.
        _snowGap -= dt;
        if (_snowGap <= 0 && Snow.Count(p => p.Melt < 0) < (wind ? WindSnowCount : SnowCount))
        {
            if (wind) SpawnSnow(h, Dir * SnowHalfWidth * Rand(0.85, 1), Rand(0.65 * top, -0.15 * h), 0);
            else SpawnSnow(h, Spread(), top * Rand(0.88, 1), 0);
            _snowGap = Rand(wind ? WindSnowGapSeconds : SnowGapSeconds);
        }

        double drift = -Dir * Speed * 0.12;
        for (int i = Snow.Count - 1; i >= 0; i--)
        {
            var p = Snow[i];
            p.Age += dt;
            if (p.Melt >= 0)
            {
                // 바닥에 닿은 눈은 제자리에 있어야 하니 썰매 한 벌이 옮겨 간 만큼 뒤로 간다.
                p.X -= moved;
                p.Melt += dt;
                if (p.Melt > SnowMeltSeconds) Snow.RemoveAt(i);
                continue;
            }
            if (wind)
            {
                double depth = p.Near ? 1.3 : 0.7;
                p.X -= (moved + Dir * SnowWind * h * dt) * depth;
                p.Y += (p.Vy * 0.25 + p.Sway * h * Math.Sin(p.Age * 2.2 + p.Phase)) * dt;
            }
            else
            {
                p.X += (drift + p.Sway * h * Math.Sin(p.Age * 1.6 + p.Phase)) * dt;
                p.Y += p.Vy * dt;
            }
            if (p.Y >= -p.R)
            {
                p.Y = -p.R;
                p.Melt = 0;
            }
            if (Math.Abs(p.X) > SnowHalfWidth + h) Snow.RemoveAt(i);
        }
    }

    /// <summary>Fall에서 눈송이 X: 두 난수의 평균이라 가운데에 많고 가장자리로 갈수록 드물다. 고르게 뿌리면 경계가 상자처럼 보인다.</summary>
    private double Spread() => (Rand(-1, 1) + Rand(-1, 1)) / 2 * SnowHalfWidth;

    /// <param name="age">미리 뿌릴 때는 1초 넘게 줘서 처음부터 다 보이게 한다(새 눈송이는 0.5초 동안 나타난다).</param>
    private void SpawnSnow(double h, double x, double y, double age)
    {
        bool near = Random.Shared.NextDouble() < 0.3;
        bool crystal = near && Random.Shared.NextDouble() < 0.3;
        Snow.Add(new Snowflake
        {
            X = x, Y = y, Age = age, Near = near, Crystal = crystal,
            R = h * (crystal ? Rand(0.11, 0.14) : near ? Rand(0.06, 0.085) : Rand(0.04, 0.06)),
            Vy = h * (near ? Rand(0.5, 0.7) : Rand(0.32, 0.48)),
            Sway = Rand(0.12, 0.28), Phase = Rand(0, Math.PI * 2), Spin = Rand(-1.5, 1.5),
        });
    }

    /// <summary>썰매를 푼다. 두 러너는 따로 달린다.</summary>
    public void Release()
    {
        Deer?.Christmas.LeaveSled();
        Santa?.Christmas.LeaveSled();
        Deer = Santa = null;
        Flecks.Clear();
        Snow.Clear();
        _snowPrimed = false;
        _snowGap = 0;
        Lift = _snowAcc = _sparkAcc = 0;
        Flying = false;
        _flightTimer = double.NaN;
    }

    private void SpawnFlecks(double dt, double usage, RunnerInstance deer, double h, double u, double w)
    {
        var back = new Point(SledX - Dir * 54 * u, SledY - 1 * u);
        if (Lift < 0.15)
        {
            _sparkAcc = 0;
            _snowAcc += dt * 46 * Math.Clamp((usage / 100 - 0.1) / 0.9, 0, 1);
            while (_snowAcc >= 1)
            {
                _snowAcc--;
                Add(new Fleck
                {
                    X = back.X, Y = -1, Vx = -Dir * Rand(0.1, 0.5) * h, Vy = -Rand(0.3, 0.8) * h,
                    R = h * Rand(0.018, 0.035), Life = 0.7,
                });
            }
            return;
        }
        _snowAcc = 0;
        _sparkAcc += dt * 50 * Lift;
        while (_sparkAcc >= 1)
        {
            _sparkAcc--;
            Point at;
            if (Random.Shared.NextDouble() < 0.7) at = back;
            else
            {
                // 루돌프냥 배 밑에서도 흩날린다.
                double fx = Rand(39, 89) * u;
                at = new Point(deer.State.Direction > 0 ? deer.State.X + fx : deer.State.X + w - fx, -2 * u - DeerRise);
            }
            Add(new Fleck
            {
                Spark = true, X = at.X + Rand(-3, 3) * u, Y = at.Y + Rand(-3, 3) * u,
                Vx = Rand(-0.1, 0.1) * h, Vy = Rand(-0.05, 0.15) * h, R = h * Rand(0.02, 0.045),
                Color = Random.Shared.NextDouble() < 0.5 ? Color.FromRgb(0xFF, 0xE3, 0x8A) : Colors.White, Life = Rand(0.6, 1.0),
            });
        }
    }

    private void StepFlecks(double dt, double h)
    {
        for (int i = Flecks.Count - 1; i >= 0; i--)
        {
            var p = Flecks[i];
            p.Age += dt;
            if (p.Spark)
            {
                p.Vx += (0 - p.Vx) * Math.Min(1, dt * 6);
                p.Vy += 0.3 * h * dt;
            }
            else
            {
                p.Vy += 3 * h * dt;
                p.Vx += (0 - p.Vx) * Math.Min(1, dt * 3);
            }
            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;
            if (p.Age > p.Life || (!p.Spark && p.Y > 0)) Flecks.RemoveAt(i);
        }
    }

    private void Add(Fleck fleck)
    {
        if (Flecks.Count < MaxFlecks) Flecks.Add(fleck);
    }

    private static double Rand(double min, double max) => min + (max - min) * Random.Shared.NextDouble();
    private static double Rand((double Min, double Max) range) => Rand(range.Min, range.Max);
}

internal static partial class ChristmasSkin
{
    // 썰매 그림. 썰매 좌표: 날 바닥 가운데가 0, 오른쪽이 앞, 위가 -y. 단위는 고양이 프레임 픽셀.
    private static readonly Geometry SledRunner = Geometry.Parse("M-56 -4 Q-55 0 -50 0 L44 0 C56 0 64 -6 62 -14 C61 -20 54 -21 52 -16 C51 -13 54 -11 56 -12");
    private static readonly Geometry SledStruts = Geometry.Parse("M-38 0 L-38 -9 M-6 0 L-6 -9 M26 0 L26 -9");
    private static readonly Geometry SledShell = Geometry.Parse("M-52 -9 L36 -9 C46 -9 52 -15 51 -25 C50 -31 44 -33 41 -29 C30 -23 2 -24 -24 -29 C-38 -32 -44 -44 -55 -45 C-61 -45 -60 -36 -52 -9 Z");
    private static readonly Geometry SledTrim = Geometry.Parse("M41 -29 C30 -23 2 -24 -24 -29 C-38 -32 -44 -44 -55 -45");
    private static readonly Geometry SledSwirl = Geometry.Parse("M-34 -17 C-30 -23 -22 -22 -23 -17 C-24 -13 -29 -14 -28 -17 M-12 -14 C-6 -20 6 -20 12 -14 M20 -15 C24 -21 32 -20 31 -15 C30 -11 25 -12 26 -15");
    private static readonly Color SledEdge = Color.FromRgb(0x5A, 0x0D, 0x17);
    private static readonly IImmutableBrush SledBrush = new ImmutableLinearGradientBrush(
        new[]
        {
            new ImmutableGradientStop(0, Color.FromRgb(0xE0, 0x40, 0x4C)),
            new ImmutableGradientStop(0.55, Color.FromRgb(0xC6, 0x2B, 0x36)),
            new ImmutableGradientStop(1, Color.FromRgb(0x7E, 0x16, 0x22)),
        },
        1, null, null, GradientSpreadMethod.Pad,
        new RelativePoint(0, -45, RelativeUnit.Absolute), new RelativePoint(0, -9, RelativeUnit.Absolute));

    /// <summary>썰매 상자(SkinPainter가 잡는다): 썰매 가운데에서 앞뒤로 60칸, 위로 50칸.</summary>
    internal const double SledHalfWidth = 60, SledBoxHeight = 50;

    /// <summary>썰매 좌표 → 화면. box는 썰매 상자다.</summary>
    private static Matrix SledToScreen(Rect box, int facing)
    {
        double k = box.Height / SledBoxHeight;
        return Matrix.CreateScale(facing * k, k) * Matrix.CreateTranslation(box.X + SledHalfWidth * k, box.Bottom);
    }

    /// <summary>고삐 끝: 루돌프냥 목(머리 좌표 (-12, 9))의 화면 자리. box는 루돌프냥 몸 상자다.</summary>
    internal static Point ReinsEnd(Rect box, RunnerPose pose, SpriteAnchors a)
    {
        int facing = pose.Facing >= 0 ? 1 : -1;
        double k = box.Height / a.Height, unit = a.Height / CatHeight;
        var p = Head(a, unit, -12, 9);
        return new Point(facing > 0 ? box.X + p.X * k : box.Right - p.X * k, box.Y + p.Y * k);
    }

    /// <summary>빨간 코 가운데(머리 좌표 (1.8, 7.2))의 화면 자리. box는 루돌프냥 몸 상자다.</summary>
    internal static Point NoseAt(Rect box, RunnerPose pose, SpriteAnchors a)
    {
        int facing = pose.Facing >= 0 ? 1 : -1;
        double k = box.Height / a.Height, unit = a.Height / CatHeight;
        var p = Head(a, unit, 1.8, 7.2);
        return new Point(facing > 0 ? box.X + p.X * k : box.Right - p.X * k, box.Y + p.Y * k);
    }

    /// <summary>썰매 뒤에 실린 초록 자루. 산타냥보다 먼저 그려 산타냥 등 뒤로 보이게 한다.</summary>
    public static void DrawSledLoad(DrawingContext ctx, Rect box, int facing, SledTeam team, ChristmasState santa)
    {
        using var _ = ctx.PushTransform(SledToScreen(box, facing));
        DrawSackAt(ctx, new Point(-44, -34), team.SackAngle, 1, santa.Kick);
    }

    /// <summary>썰매 몸통·날과 고삐. 고삐는 썰매 앞에서 루돌프냥 목까지 늘어지고 방울 셋이 달린다. reinsEnd는 화면 좌표다.</summary>
    public static void DrawSled(DrawingContext ctx, Rect box, int facing, Point reinsEnd)
    {
        var toScreen = SledToScreen(box, facing);
        using (ctx.PushTransform(toScreen))
        {
            var goldDark = PenFor(GoldDark, 1, 5);
            var gold = PenFor(Gold, 1, 3);
            ctx.DrawGeometry(null, goldDark, SledRunner);
            ctx.DrawGeometry(null, goldDark, SledStruts);
            ctx.DrawGeometry(null, gold, SledRunner);
            ctx.DrawGeometry(null, gold, SledStruts);
            ctx.DrawGeometry(SledBrush, PenFor(SledEdge, 1, 1.2), SledShell);
            ctx.DrawGeometry(null, PenFor(Gold, 1, 2.6), SledTrim);
            var thin = PenFor(Gold, 1, 1.4);
            ctx.DrawLine(thin, new Point(-51, -11.5), new Point(37, -11.5));
            ctx.DrawGeometry(null, thin, SledSwirl);
            ctx.DrawGeometry(BrushFor(Gold, 1), null, Star4(new Point(4, -21), 3));
        }

        double k = box.Height / SledBoxHeight;
        var from = toScreen.Transform(new Point(47, -28));
        var mid = new Point((from.X + reinsEnd.X) / 2, Math.Max(from.Y, reinsEnd.Y) + 9 * k);
        var reins = new StreamGeometry();
        using (var g = reins.Open())
        {
            g.BeginFigure(from, false);
            g.QuadraticBezierTo(mid, reinsEnd);
            g.EndFigure(false);
        }
        ctx.DrawGeometry(null, new ImmutablePen(BrushFor(SledEdge, 1), 3.2 * k, lineCap: PenLineCap.Round), reins);
        ctx.DrawGeometry(null, new ImmutablePen(BrushFor(Collar, 1), 2 * k, lineCap: PenLineCap.Round), reins);
        foreach (double t in new[] { 0.3, 0.55, 0.8 })
        {
            double m = 1 - t;
            var p = new Point(m * m * from.X + 2 * m * t * mid.X + t * t * reinsEnd.X, m * m * from.Y + 2 * m * t * mid.Y + t * t * reinsEnd.Y);
            ctx.DrawEllipse(BrushFor(BellEdge, 1), null, new Point(p.X, p.Y + 1.6 * k), 2.2 * k, 2.2 * k);
            ctx.DrawEllipse(BrushFor(Bell, 1), null, new Point(p.X, p.Y + 1.4 * k), 1.8 * k, 1.8 * k);
        }
    }

    /// <summary>썰매 날 뒤 눈가루와 하늘을 날 때 반짝이. box는 썰매 자리의 바닥 상자다(왼쪽이 썰매 가운데, 키가 썰매 한 벌 키).</summary>
    public static void DrawSledFlecks(DrawingContext ctx, Rect box, SledTeam team)
    {
        if (team.Flecks.Count == 0) return;
        double s = box.Height / Math.Max(1e-6, team.Height);
        foreach (var p in team.Flecks)
        {
            var at = new Point(box.X + (p.X - team.SledX) * s, box.Bottom + p.Y * s);
            double k = 1 - p.Age / p.Life;
            if (p.Spark) ctx.DrawGeometry(BrushFor(p.Color, k), null, Star4(at, p.R * s * (0.5 + 0.5 * k)));
            else ctx.DrawEllipse(BrushFor(Color.FromRgb(0xF4, 0xF8, 0xFF), 0.85 * k), null, at, p.R * s, p.R * s);
        }
    }

    /// <summary>
    /// 눈송이 색과 테두리. 썰매는 작업표시줄 위 창·바탕화면 앞을 달려서 뒤가 하얀 창일 때도 많다.
    /// 그래서 흰 눈에 옅은 파랑 테두리를 둘러 어디서나 보이게 하고, 밝은 작업표시줄이면 테두리를 더 진하게 한다.
    /// </summary>
    private static double Smooth(double t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }

    private static readonly Color SnowFill = Color.FromRgb(0xF6, 0xF9, 0xFF), SnowRim = Color.FromRgb(0x4A, 0x62, 0x86);

    /// <summary>
    /// 둘레에 내리는 눈. front면 썰매·고양이 앞(가까운 눈), 아니면 뒤(먼 눈).
    /// box는 왼쪽이 눈 내리는 곳 가운데(SnowCenterX)인 바닥 상자고, 키가 썰매 한 벌 키다.
    /// </summary>
    public static void DrawSledSnow(DrawingContext ctx, Rect box, SledTeam team, bool front, bool light)
    {
        if (team.Snow.Count == 0) return;
        double h = team.Height, s = box.Height / Math.Max(1e-6, h);
        double rimAlpha = light ? 0.7 : 0.55;
        foreach (var p in team.Snow)
        {
            if (p.Near != front) continue;
            double a = (p.Near ? 0.95 : 0.7) * Math.Min(1, p.Age / 0.5);
            if (p.Melt >= 0) a *= 1 - p.Melt / SledTeam.SnowMeltSeconds;
            // 위로는 띠 맨 위에서 내려오는 처음 40% 동안 서서히 나타나고, 옆으로는 가장자리 40%에서 서서히 흐려진다.
            // 그래야 눈 내리는 곳의 위·옆 경계가 선처럼 보이지 않는다.
            a *= Smooth((p.Y - team.SnowTop) / (-0.4 * team.SnowTop));
            a *= 1 - Smooth((Math.Abs(p.X) / team.SnowHalfWidth - 0.6) / 0.4);
            if (a < 0.03) continue;
            var at = new Point(box.X + p.X * s, box.Bottom + p.Y * s);
            // 작업표시줄 크기에서도 점으로 보이게 1px보다 작게는 그리지 않는다.
            double r = Math.Max(1, p.R * s);
            if (!p.Crystal)
            {
                ctx.DrawEllipse(BrushFor(SnowRim, a * rimAlpha), null, at, r + 0.6, r + 0.6);
                ctx.DrawEllipse(BrushFor(SnowFill, a), null, at, r, r);
                continue;
            }
            // 눈결정: 가지 셋이 천천히 돈다. 테두리를 먼저 다 그리고 흰 가지를 그 위에 그린다.
            // 굵기는 0.25px 단위로 맞춰 펜을 덜 만든다.
            double width = Math.Max(0.75, Math.Round(r * 0.3 * 4) / 4);
            var rim = PenFor(SnowRim, a * rimAlpha, width + 1.2);
            var pen = PenFor(SnowFill, a, width);
            for (int pass = 0; pass < 2; pass++)
                for (int k = 0; k < 3; k++)
                {
                    double angle = p.Spin * p.Age + k * Math.PI / 3;
                    var d = new Vector(Math.Cos(angle) * r, Math.Sin(angle) * r);
                    ctx.DrawLine(pass == 0 ? rim : pen, at - d, at + d);
                }
        }
    }
}
