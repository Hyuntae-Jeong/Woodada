// Copyright (c) 2026 Hyuntae Jeong. All rights reserved.
// 이 파일은 Woodada 스페셜 스킨 디자인으로, MIT License 적용 대상이 아닙니다. 사용 조건은 같은 폴더의 LICENSE를 보세요.
// This file is a Woodada special skin design and is NOT covered by the MIT License. See LICENSE in this folder.

using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using SkiaSharp;
using Woodada.Core;

namespace Woodada.Sprites;

/// <summary>러너 한 마리의 산타냥·루돌프냥 상태: 던진 선물과 터진 색종이, 방울에서 나온 음표, 다음에 던지고 울릴 때.</summary>
public sealed class ChristmasState
{
    /// <summary>
    /// 시연: 냥뽑기 무대·스킨 칸·설정 미리보기처럼 사용률을 고정해 그리거나 잠깐만 보는 곳에서 쓴다.
    /// 산타냥은 선물을 자주 던지고, 루돌프냥은 코 은은하게 → 앞길 비추기 → 반짝반짝 깜빡을 차례로 보여 준다.
    /// 작업표시줄 러너는 쓰지 않는다.
    /// </summary>
    public bool Demo { get; set; }

    internal bool Worn;
    internal RunnerSkin Skin;
    internal readonly List<ChristmasSkin.Bit> Bits = new();
    /// <summary>입은 뒤 흐른 시간(초). 코 깜빡임과 시연 순서를 이 시계로 맞춘다.</summary>
    internal double Clock;
    internal double GiftDue, SecondDue, NoteDue;
    /// <summary>0~1. 선물을 던진 순간 자루가 불룩 튀어 오른 정도. 금방 가라앉는다.</summary>
    internal double Kick;
    /// <summary>0~1. 효과 세기. CPU면 사용률 그대로, 메모리 루돌프냥은 메모리 기준(75·80·88%)을 CPU 기준(50·55·70%)으로 옮긴 값.</summary>
    internal double Level;

    /// <summary>입자는 트랙 좌표(px)로 기억한다. 그릴 때 몸 상자로 옮기려고 지난번 그린 몸 자리·키를 적어 둔다.</summary>
    internal double BodyX, BodyHeight = 1;

    // 썰매(SledTeam)가 프레임마다 채운다. 썰매가 풀리면 비운다.
    /// <summary>산타냥이 썰매에 타 있다. 자루는 등이 아니라 썰매 뒤에 실려 있다.</summary>
    internal bool Riding;
    /// <summary>썰매에 탄 산타냥이 선물을 꺼내는 자루 입구(트랙 좌표, Y는 바닥에서 아래로 +), 썰매 방향과 속도(px/초).</summary>
    internal Point RideMouth;
    internal int RideDir = 1;
    internal double RideV;
    /// <summary>썰매 한 벌의 키(px, 루돌프냥 몸 키). 썰매에서 던진 선물은 산타냥 혼자 키가 아니라 이 키에 맞춘다.</summary>
    internal double RideHeight;
    /// <summary>썰매가 하늘로 뜬 높이(px, 위가 +). 루돌프냥 음표가 떠 있는 방울에서 나오고, 앞길 빛이 진짜 바닥까지 닿게 한다.</summary>
    internal double Rise;

    public void Reset()
    {
        Worn = false;
        Bits.Clear();
        Clock = GiftDue = SecondDue = NoteDue = Kick = Level = 0;
        LeaveSled();
    }

    internal void LeaveSled()
    {
        Riding = false;
        Rise = RideV = RideHeight = 0;
    }

    /// <summary>러너가 다른 모니터로 옮겨져 새 자리에서 출발할 때. 남은 선물·음표가 엉뚱한 곳에 그려지지 않게 비운다.</summary>
    public void ClearBits() => Bits.Clear();
}

/// <summary>
/// 크리스마스 기간 한정 스킨 두 마리. 냥뽑기에서는 나오지 않고 설정 창 한정 판매 탭에서 생선 500개씩 기간 동안만 판다.
///  · 산타냥: 산타 모자, 벨트 산타복(앞다리·허리까지, 목둘레·소매 끝 흰 털, 검은 벨트와 금 버클), 등에 초록 자루.
///    자루에서 선물을 뒤로 던지고, 바닥에 떨어진 선물은 뚜껑이 튀며 색종이가 터진다. 사용률이 높을수록 자주 던진다(7초 → 1.8초).
///  · 루돌프냥: 몽글 뿔, 빨간 목줄과 금방울, 빨간 코. 코는 숨 쉬듯 빛나다 55%부터 앞길을 비추고, 70%를 넘으면 반짝반짝 깜빡인다.
///    50%를 넘으면 방울에서 음표가 나온다. 메모리 러너가 입으면 기준이 75·80·88%로 높아진다(메모리는 늘 높게 깔려 있어서).
/// 몸색은 고른 색 그대로다. 값은 2026-12-07 시안(claude.ai 아티팩트 "산타냥·루돌프냥 시안")에서 사용자가 고른 그대로다.
/// 부품 좌표·크기는 고양이 프레임 픽셀(키 73) 기준이고, 다른 러너는 키 비율로 늘린다.
/// 한 러너가 루돌프냥, 다른 러너가 산타냥을 입으면 루돌프냥이 썰매를 끌고 산타냥이 탄다(ChristmasSled.cs).
/// </summary>
internal static partial class ChristmasSkin
{
    private const double Tau = Math.PI * 2;
    private const int MaxBits = 220;
    private static double CatHeight => AngelDevilSkin.CatHeight;

    // 산타 모자·옷
    private static readonly Color Hat = Color.FromRgb(0xD6, 0x28, 0x3B), HatDark = Color.FromRgb(0x97, 0x14, 0x2A), HatLight = Color.FromRgb(0xEE, 0x5A, 0x66);
    private static readonly Color Fur = Colors.White, FurShade = Color.FromRgb(0xD9, 0xD2, 0xC6);
    private static readonly Color HatEdge = Color.FromRgb(90, 8, 20);
    private static readonly Color Belt = Color.FromRgb(0x26, 0x26, 0x2B);
    private static readonly Color Gold = Color.FromRgb(0xE8, 0xB5, 0x3A), GoldDark = Color.FromRgb(0x8C, 0x62, 0x10);
    // 초록 자루
    private static readonly Color Sack = Color.FromRgb(0x2F, 0x7A, 0x4D), SackDark = Color.FromRgb(0x1B, 0x4D, 0x31), SackLight = Color.FromRgb(0x4F, 0xA0, 0x6E);
    // 루돌프
    private static readonly Color AntlerNear = Color.FromRgb(0xC9, 0x8B, 0x55), AntlerNearEdge = Color.FromRgb(0x6B, 0x41, 0x22);
    private static readonly Color AntlerFar = Color.FromRgb(0xB9, 0x7D, 0x4A), AntlerFarEdge = Color.FromRgb(0x5E, 0x37, 0x19);
    private static readonly Color AntlerShine = Color.FromRgb(0xF2, 0xC9, 0x96);
    private static readonly Color Collar = Color.FromRgb(0xC6, 0x2B, 0x36), CollarEdge = Color.FromRgb(0x6E, 0x0F, 0x18);
    private static readonly Color Bell = Color.FromRgb(0xF2, 0xC1, 0x4E), BellEdge = Color.FromRgb(0x8A, 0x5A, 0x12), BellShine = Color.FromRgb(0xFF, 0xF1, 0xB8);
    private static readonly Color NoseEdge = Color.FromRgb(0x8A, 0x0A, 0x16);
    private static readonly Color NoseDim = Color.FromRgb(0xD8, 0x1B, 0x2B), NoseLit = Color.FromRgb(0xFF, 0x3A, 0x44);
    private static readonly Color NoseShineDim = Color.FromRgb(0xFF, 0x8A, 0x8A), NoseShineLit = Color.FromRgb(0xFF, 0xD6, 0xD6);
    private static readonly Color NoseGlow = Color.FromRgb(255, 60, 55), BeamColor = Color.FromRgb(255, 70, 60);
    private static readonly Color Note = Color.FromRgb(0xF7, 0xD4, 0x6A);
    private static readonly Color Poof = Color.FromRgb(255, 240, 190);

    /// <summary>선물 상자 색(상자, 리본).</summary>
    private static readonly (Color Box, Color Ribbon)[] Gifts =
    {
        (Color.FromRgb(0xD6, 0x28, 0x3B), Color.FromRgb(0xF2, 0xC1, 0x4E)),
        (Color.FromRgb(0x2F, 0x7A, 0x4D), Color.FromRgb(0xF0, 0x5A, 0x64)),
        (Color.FromRgb(0xF4, 0xF1, 0xEA), Color.FromRgb(0xD6, 0x28, 0x3B)),
        (Color.FromRgb(0xE8, 0xB5, 0x3A), Color.FromRgb(0x2F, 0x7A, 0x4D)),
        (Color.FromRgb(0x3D, 0x72, 0xC2), Color.FromRgb(0xF4, 0xF1, 0xEA)),
    };

    private static readonly Color[] Confetti =
    {
        Color.FromRgb(0xD6, 0x28, 0x3B), Color.FromRgb(0x2F, 0x9A, 0x5F), Color.FromRgb(0xF2, 0xC1, 0x4E),
        Colors.White, Color.FromRgb(0x5B, 0x8F, 0xE0),
    };

    /// <summary>모자 천. 머리 좌표에서 뒤(어둡게) → 앞(밝게).</summary>
    private static readonly IImmutableBrush HatBrush = Gradient(-16, -20, 10, -16, HatDark, Hat, HatLight);
    /// <summary>자루 천. 자루 좌표에서 왼쪽 위(밝게) → 오른쪽 아래(어둡게).</summary>
    private static readonly IImmutableBrush SackBrush = Gradient(-12, -16, 10, 2, SackLight, Sack, SackDark);

    /// <summary>시연 때 루돌프냥이 차례로 보여 주는 세기(코 은은하게, 앞길 비추기, 반짝반짝 깜빡)와 한 단계 길이(초).</summary>
    private static readonly double[] DemoLevels = { 0.3, 0.65, 0.9 };
    private const double DemoStep = 4;
    /// <summary>시연 때 산타냥이 선물을 던지는 간격(초).</summary>
    private const double DemoGiftEvery = 2.4;
    /// <summary>던진 선물 상자 한 변(몸 키에 대한 비율). 작업표시줄에서도 잘 보이게 키웠다(0.13~0.16 → 0.28~0.32).</summary>
    private const double GiftMin = 0.28, GiftMax = 0.32;

    /// <summary>모자·던져 올린 선물(산타냥), 뿔·떠오르는 음표(루돌프냥)가 잘리지 않을 여유(화면 단위).</summary>
    public static int Headroom(RunnerSkin skin, int height) =>
        (int)Math.Ceiling(height * (skin == RunnerSkin.Santa ? 0.55 : 0.45)) + 2;

    /// <summary>
    /// 효과 세기(0~1). 메모리는 평소에도 60~70%라 CPU 기준을 그대로 쓰면 루돌프냥 코가 늘 켜져 있다.
    /// 그래서 메모리 75%가 CPU 50%(방울), 80%가 55%(앞길 비추기), 88%가 70%(깜빡임)에 오게 옮긴다.
    /// 산타냥 선물 간격은 사용률 그대로 따른다.
    /// </summary>
    public static double LevelOf(RunnerSkin skin, double usagePercent, MetricKind metric)
    {
        double u = Clamp01(usagePercent / 100);
        if (skin != RunnerSkin.Rudolph || metric != MetricKind.Memory) return u;
        return u < 0.75 ? u / 0.75 * 0.5
            : u < 0.8 ? Lerp(0.5, 0.55, Seg(u, 0.75, 0.8))
            : u < 0.88 ? Lerp(0.55, 0.7, Seg(u, 0.8, 0.88))
            : Lerp(0.7, 1, Seg(u, 0.88, 1));
    }

    // ───────────────────────── 시간에 따라 ─────────────────────────

    /// <summary>
    /// 한 프레임 진행한다. 산타냥은 때가 되면 자루 입구에서 선물을 던지고, 루돌프냥은 방울에서 음표를 띄운다. 입자를 움직인다.
    /// 러너가 움직인 바로 뒤에 불러야 선물이 지금 자루 자리에서 나온다.
    /// </summary>
    public static void Advance(ChristmasState state, RunnerSkin skin, double dt, double usagePercent, MetricKind metric,
        RunnerState runner, IRunnerSprite sprite, Size body)
    {
        if (!state.Worn || state.Skin != skin)
        {
            state.Reset();
            state.Worn = true;
            state.Skin = skin;
            // 입자마자 금방 한 번 던지거나 울려서 무슨 스킨인지 바로 보이게 한다.
            state.GiftDue = state.Demo ? 0.6 : 1.5;
            state.NoteDue = 0.4;
            state.Level = state.Demo && skin == RunnerSkin.Rudolph ? DemoLevels[0] : LevelOf(skin, usagePercent, metric);
        }
        state.Clock += dt;
        if (state.Demo && skin == RunnerSkin.Rudolph)
        {
            double want = DemoLevels[(int)(state.Clock / DemoStep) % DemoLevels.Length];
            state.Level += (want - state.Level) * Math.Min(1, dt * 2.5);
        }
        else
        {
            // 사용률은 이미 RunnerInstance가 부드럽게 따라간 값이다.
            state.Level = LevelOf(skin, usagePercent, metric);
        }
        state.Kick = Math.Max(0, state.Kick - dt * 4);

        // 썰매에 타 있으면 선물·색종이 크기와 무게는 썰매 한 벌 키를 따른다. 산타냥이 루돌프냥보다 작아도 썰매에 걸맞게 보이게.
        double h = state.Riding && state.RideHeight > 0 ? state.RideHeight : body.Height;
        var pose = new RunnerPose(runner.Direction, runner.GaitPhase, runner.Intensity);
        var a = sprite.AnchorsFor(pose) ?? SpriteAnchors.Guess(body.Width * CatHeight / body.Height, CatHeight);
        var f = new FrameSpace(runner.X, body, a, runner.Direction);
        double unit = a.Height / CatHeight, ph = runner.GaitPhase * Tau;

        if (skin == RunnerSkin.Santa)
        {
            // 선물은 달리던 속도를 그대로 갖고 뒤로 던져진다. 썰매에 타 있으면 썰매 뒤 자루에서 썰매 속도로.
            bool riding = state.Riding;
            int dir = riding ? state.RideDir : runner.Direction;
            double catV = riding ? state.RideDir * state.RideV : runner.Direction * runner.Speed;
            var mouth = riding ? state.RideMouth : f.At(SackMouth(a, unit, ph));
            if (state.SecondDue > 0)
            {
                state.SecondDue -= dt;
                if (state.SecondDue <= 0) Throw(state, mouth, dir, catV, h);
            }
            state.GiftDue -= dt;
            if (state.GiftDue <= 0)
            {
                Throw(state, mouth, dir, catV, h);
                double every = state.Demo ? DemoGiftEvery : Lerp(7, 1.8, state.Level);
                state.GiftDue = every * Rand(0.85, 1.15);
                // 아주 바쁠 때는 가끔 하나 더 던진다.
                if (!state.Demo && state.Level > 0.8 && Random.Shared.NextDouble() < 0.45) state.SecondDue = 0.22;
            }
        }
        else if (state.Level < 0.5)
        {
            state.NoteDue = Math.Min(state.NoteDue, 0.6);
        }
        else
        {
            state.NoteDue -= dt;
            if (state.NoteDue <= 0)
            {
                state.NoteDue = Lerp(1.5, 0.45, Seg(state.Level, 0.5, 1)) * Rand(0.8, 1.2);
                var bell = f.At(Head(a, unit, -4, 19.5));
                Add(state, new Bit
                {
                    Kind = BitKind.Note, Front = true, X = bell.X, Y = bell.Y - state.Rise, Vx = -runner.Direction * 0.12 * h, Vy = -0.5 * h,
                    S = h * Rand(0.07, 0.09), Wob = Rand(0, Tau), Life = 1.3,
                });
            }
        }

        Step(state, dt, h);
    }

    /// <summary>프레임 픽셀 → 트랙 좌표(px). Y는 바닥에서 아래로 +라 바닥 위는 음수다.</summary>
    private readonly record struct FrameSpace(double X, Size Body, SpriteAnchors A, int Facing)
    {
        private double K => Body.Height / A.Height;
        public Point At(Point p) => new(Facing > 0 ? X + p.X * K : X + Body.Width - p.X * K, -(A.Height - p.Y) * K);
    }

    // ───────────────────────── 입자 ─────────────────────────

    internal enum BitKind { Gift, Lid, Confetti, Star, Poof, Note }

    internal sealed class Bit
    {
        public BitKind Kind;
        /// <summary>몸 앞에 그리는지(반짝이·음표). 나머지는 몸 뒤에 깔린다.</summary>
        public bool Front;
        public double X, Y, Vx, Vy, Rot, Vr, Age, Life, S, R, W, Wob, Alpha = 1;
        public int Gift, Bounces;
        public bool Landed, Opened;
        public double LandedAt, OpenedAt;
        public Color Color;
    }

    private static void Add(ChristmasState state, Bit bit)
    {
        if (state.Bits.Count >= MaxBits) return;
        state.Bits.Add(bit);
    }

    private static void Throw(ChristmasState state, Point mouth, int dir, double catV, double h)
    {
        state.Kick = 1;
        Add(state, new Bit
        {
            Kind = BitKind.Gift, X = mouth.X, Y = mouth.Y,
            Vx = catV - dir * Rand(0.45, 0.85) * h, Vy = -Rand(1.6, 2.1) * h, Vr = -dir * Rand(2, 4),
            S = h * Rand(GiftMin, GiftMax), Gift = Random.Shared.Next(Gifts.Length),
        });
    }

    /// <summary>바닥에 떨어진 선물이 열린다: 뚜껑이 튀고, 색종이가 터지고, 반짝이가 오르고, 빛이 퍼진다.</summary>
    private static void Burst(ChristmasState state, Bit g, double h)
    {
        Add(state, new Bit
        {
            Kind = BitKind.Lid, X = g.X, Y = g.Y - g.S * 0.55, Vx = Rand(-0.3, 0.3) * h, Vy = -Rand(1.3, 1.7) * h,
            Vr = Rand(-9, 9), S = g.S, Gift = g.Gift, Life = 0.9,
        });
        for (int i = 0; i < 16; i++)
            Add(state, new Bit
            {
                Kind = BitKind.Confetti, X = g.X + Rand(-0.3, 0.3) * g.S, Y = g.Y - g.S * 0.5,
                Vx = Rand(-0.9, 0.9) * h, Vy = -Rand(1.1, 2.1) * h, Rot = Rand(0, Tau), Vr = Rand(-14, 14),
                W = h * Rand(0.028, 0.042), Color = Confetti[i % Confetti.Length], Life = Rand(0.9, 1.4),
            });
        for (int i = 0; i < 5; i++)
            Add(state, new Bit
            {
                Kind = BitKind.Star, Front = true, X = g.X + Rand(-0.5, 0.5) * g.S, Y = g.Y - g.S * Rand(0.5, 1.2),
                Vx = Rand(-0.2, 0.2) * h, Vy = -Rand(0.3, 0.7) * h, R = h * Rand(0.035, 0.06),
                Color = i % 2 == 1 ? Color.FromRgb(0xFF, 0xF3, 0xB0) : Colors.White, Life = Rand(0.6, 0.9),
            });
        Add(state, new Bit { Kind = BitKind.Poof, X = g.X, Y = g.Y - g.S * 0.4, R = g.S * 1.4, Life = 0.35 });
    }

    private static void Step(ChristmasState state, double dt, double h)
    {
        var bits = state.Bits;
        // 뒤에서부터 돌아서, 선물이 열리며 새로 붙인 입자는 이번 프레임에 건너뛴다.
        for (int i = bits.Count - 1; i >= 0; i--)
        {
            var p = bits[i];
            p.Age += dt;
            switch (p.Kind)
            {
                case BitKind.Gift when !p.Landed:
                {
                    p.Vy += 7 * h * dt;
                    p.X += p.Vx * dt;
                    p.Y += p.Vy * dt;
                    p.Rot += p.Vr * dt;
                    double floor = -p.S / 2;
                    if (p.Y >= floor)
                    {
                        p.Y = floor;
                        if (p.Bounces < 1)
                        {
                            // 한 번 통 튀고 선다.
                            p.Vy *= -0.3;
                            p.Vr *= 0.4;
                            p.Vx *= 0.4;
                            p.Bounces++;
                        }
                        else
                        {
                            p.Landed = true;
                            p.Vy = 0;
                            p.LandedAt = p.Age;
                        }
                    }
                    break;
                }
                case BitKind.Gift:
                {
                    p.Vx = Lerp(p.Vx, 0, Math.Min(1, dt * 14));
                    p.X += p.Vx * dt;
                    // 리본이 위로 오게 똑바로 선다.
                    p.Rot = Lerp(p.Rot, Math.Round(p.Rot / Tau) * Tau, Math.Min(1, dt * 14));
                    if (!p.Opened && p.Age - p.LandedAt > 0.3)
                    {
                        p.Opened = true;
                        p.OpenedAt = p.Age;
                        Burst(state, p, h);
                    }
                    if (p.Opened)
                    {
                        double k = p.Age - p.OpenedAt;
                        p.Alpha = 1 - Seg(k, 1.0, 1.4);
                        if (k > 1.4)
                        {
                            bits.RemoveAt(i);
                            continue;
                        }
                    }
                    break;
                }
                case BitKind.Lid:
                    p.Vy += 6 * h * dt;
                    p.Vx = Lerp(p.Vx, 0, Math.Min(1, dt * 1.5));
                    p.X += p.Vx * dt;
                    p.Y += p.Vy * dt;
                    p.Rot += p.Vr * dt;
                    break;
                case BitKind.Confetti:
                    // 팔랑이며 천천히 떨어진다.
                    p.Vy = Math.Min(p.Vy + 3 * h * dt, 0.5 * h);
                    p.Vx = Lerp(p.Vx, 0, Math.Min(1, dt * 2.2));
                    p.X += p.Vx * dt;
                    p.Y += p.Vy * dt;
                    p.Rot += p.Vr * dt;
                    break;
                case BitKind.Poof:
                    break;
                default: // 반짝이·음표
                    p.Vx = Lerp(p.Vx, 0, Math.Min(1, dt * 1.2));
                    p.X += p.Vx * dt;
                    p.Y += p.Vy * dt;
                    break;
            }
            if (p.Life > 0 && p.Age > p.Life) bits.RemoveAt(i);
        }
    }

    /// <summary>
    /// 입자를 그린다. front면 몸 앞에 오는 것(반짝이·음표), 아니면 몸 뒤에 깔리는 것(선물·뚜껑·색종이·빛).
    /// floorBox는 몸 자리다. 입자는 트랙 좌표로 기억해서 이 상자로 옮겨 그린다.
    /// </summary>
    public static void DrawBits(DrawingContext ctx, Rect floorBox, ChristmasState state, bool front)
    {
        if (state.Bits.Count == 0) return;
        double s = floorBox.Height / Math.Max(1e-6, state.BodyHeight);
        foreach (var p in state.Bits)
        {
            if (p.Front != front) continue;
            var at = new Point(floorBox.X + (p.X - state.BodyX) * s, floorBox.Bottom + p.Y * s);
            switch (p.Kind)
            {
                case BitKind.Gift:
                {
                    if (p.Alpha <= 0.01) break;
                    using var _ = ctx.PushOpacity(p.Alpha);
                    using (ctx.PushTransform(Matrix.CreateRotation(p.Rot) * Matrix.CreateTranslation(at)))
                        DrawGiftBox(ctx, p.S * s, p.Gift, p.Opened);
                    break;
                }
                case BitKind.Lid:
                {
                    double alpha = 1 - Seg(p.Age, p.Life * 0.6, p.Life), size = p.S * s;
                    if (alpha <= 0.01) break;
                    var (box, ribbon) = Gifts[p.Gift];
                    using var _ = ctx.PushOpacity(alpha);
                    using (ctx.PushTransform(Matrix.CreateRotation(p.Rot) * Matrix.CreateTranslation(at)))
                    {
                        ctx.FillRectangle(BrushFor(box, 1), new Rect(-size * 0.56, -size * 0.14, size * 1.12, size * 0.28));
                        ctx.FillRectangle(BrushFor(ribbon, 1), new Rect(-size * 0.09, -size * 0.14, size * 0.18, size * 0.28));
                        DrawBow(ctx, new Point(0, -size * 0.14), size * 0.2, ribbon);
                    }
                    break;
                }
                case BitKind.Confetti:
                {
                    double alpha = 1 - Seg(p.Age, p.Life * 0.7, p.Life), w = p.W * s;
                    double flip = 0.3 + 0.7 * Math.Abs(Math.Sin(p.Age * 10 + p.Vr));
                    using (ctx.PushTransform(Matrix.CreateScale(1, flip) * Matrix.CreateRotation(p.Rot) * Matrix.CreateTranslation(at)))
                        ctx.FillRectangle(BrushFor(p.Color, alpha), new Rect(-w / 2, -w * 0.35, w, w * 0.7));
                    break;
                }
                case BitKind.Star:
                {
                    double k = Math.Sin(Math.PI * Clamp01(p.Age / p.Life));
                    ctx.DrawGeometry(BrushFor(p.Color, k), null, Star4(at, p.R * s * (0.6 + 0.4 * k)));
                    break;
                }
                case BitKind.Poof:
                {
                    double k = p.Age / p.Life, r = p.R * s * (0.5 + 0.7 * k), alpha = 0.5 * (1 - k);
                    // 가운데가 진하고 바깥으로 옅어지는 빛. 동심원을 겹쳐 흉내 낸다.
                    foreach (double q in new[] { 1.0, 0.8, 0.6, 0.4, 0.2 })
                        ctx.DrawEllipse(BrushFor(Poof, alpha / 5), null, at, r * q, r * q);
                    break;
                }
                case BitKind.Note:
                {
                    double alpha = Seg(p.Age, 0, 0.15) * (1 - Seg(p.Age, p.Life * 0.6, p.Life));
                    if (alpha <= 0.01) break;
                    var pos = new Point(at.X + Math.Sin(p.Age * 5 + p.Wob) * state.BodyHeight * 0.03 * s, at.Y);
                    double scale = p.S * s / 10;
                    var brush = BrushFor(Note, alpha);
                    using (ctx.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(pos)))
                    {
                        using (ctx.PushTransform(Matrix.CreateRotation(-0.4))) ctx.DrawEllipse(brush, null, default, 3.2, 2.4);
                        ctx.FillRectangle(brush, new Rect(2.1, -10, 1.3, 10));
                        var flag = new StreamGeometry();
                        using (var g = flag.Open())
                        {
                            g.BeginFigure(new Point(3.4, -10), true);
                            g.QuadraticBezierTo(new Point(7, -8), new Point(6, -4));
                            g.QuadraticBezierTo(new Point(5.6, -7), new Point(3.4, -7.4));
                            g.EndFigure(true);
                        }
                        ctx.DrawGeometry(brush, null, flag);
                    }
                    break;
                }
            }
        }
    }

    // ───────────────────────── 그리기: 몸과 부품 ─────────────────────────

    /// <summary>
    /// 몸과 몸에 붙은 것을 그린다. paintBody가 몸(산타냥은 산타복까지)을 찍는다.
    ///  · 산타냥: 몸·산타복 → 자루 → 모자.
    ///  · 루돌프냥: 앞길 빛·코 둘레 넓은 빛 → 먼 뿔 → 몸 → 목줄·방울 → 가까운 뿔 → 코 → 코에 붙은 작은 빛.
    /// </summary>
    public static void DrawBody(DrawingContext ctx, Rect box, RunnerPose pose, SpriteAnchors a, RunnerSkin skin,
        ChristmasState state, Action paintBody)
    {
        int facing = pose.Facing >= 0 ? 1 : -1;
        double k = box.Height / a.Height, unit = a.Height / CatHeight, ph = pose.GaitPhase * Tau;
        // 프레임 픽셀 → 화면. 왼쪽을 보면 좌우를 뒤집는다.
        var toScreen = Matrix.CreateScale(facing * k, k) * Matrix.CreateTranslation(facing > 0 ? box.X : box.Right, box.Y);
        // 머리 좌표(두 눈 가운데가 0, 두 눈을 잇는 선이 x축) → 프레임 픽셀
        var head = Matrix.CreateScale(unit, unit) * Matrix.CreateRotation(a.EyeTilt) * Matrix.CreateTranslation(a.EyeMid.X, a.EyeMid.Y);

        if (skin == RunnerSkin.Santa)
        {
            paintBody();
            using (ctx.PushTransform(toScreen))
            {
                // 썰매에 타면 자루는 썰매 뒤에 실려 있고(SledTeam이 그린다), 모자는 썰매 바람에 뒤로 눕는다.
                if (!state.Riding) DrawSack(ctx, a, unit, ph, state.Kick);
                double phi = state.Riding ? HatPhi(0.5, state.Clock * 6) : HatPhi(state.Level, ph);
                using (ctx.PushTransform(head)) DrawHat(ctx, phi);
            }
            return;
        }

        double bright = NoseBrightness(state.Level, state.Clock);
        var nose = toScreen.Transform(Head(a, unit, 1.8, 7.2));
        // 썰매로 하늘을 날면 몸 상자가 떠 있어서, 앞길 빛은 떠오른 만큼 아래 진짜 바닥까지 비춘다.
        double ground = box.Bottom + state.Rise * box.Height / Math.Max(1e-6, state.BodyHeight);
        DrawBeam(ctx, nose, bright, state.Level, facing, box.Height, ground);
        DrawGlow(ctx, nose, box.Height, bright, behind: true);
        using (ctx.PushTransform(toScreen))
        using (ctx.PushTransform(head))
            DrawPlush(ctx, new Point(-8.5, -11.5), 0.85, -0.22 + 0.03 * Math.Sin(ph * 2 + 0.5), AntlerFar, AntlerFarEdge, shine: false);
        paintBody();
        using (ctx.PushTransform(toScreen))
        using (ctx.PushTransform(head))
        {
            DrawCollar(ctx, ph);
            DrawPlush(ctx, new Point(1.5, -12.5), 1, 0.06 + 0.04 * Math.Sin(ph * 2), AntlerNear, AntlerNearEdge, shine: true);
            DrawNose(ctx, bright);
        }
        DrawGlow(ctx, nose, box.Height, bright, behind: false);
    }

    /// <summary>머리 좌표(고양이 프레임 픽셀) → 이 프레임 픽셀.</summary>
    private static Point Head(SpriteAnchors a, double unit, double lx, double ly)
    {
        double c = Math.Cos(a.EyeTilt), s = Math.Sin(a.EyeTilt);
        lx *= unit;
        ly *= unit;
        return new Point(a.EyeMid.X + lx * c - ly * s, a.EyeMid.Y + lx * s + ly * c);
    }

    // ── 산타냥 ──

    /// <summary>모자 끝이 꺾인 방향(0 위, π/2 뒤). 바쁠수록 바람에 덜 눕고 꼿꼿해지며, 달리는 박자에 흔들린다.</summary>
    private static double HatPhi(double level, double ph) => Lerp(2.05, 1.4, Clamp01(level)) + 0.16 * Math.Sin(ph - 1.1);

    /// <summary>머리 좌표. 원뿔 꼭대기에서 끝이 뒤로 꺾여 방울이 달린다.</summary>
    private static void DrawHat(DrawingContext ctx, double phi)
    {
        var b = new Point(-3, -11);
        var k = new Point(-5, -29);
        var t = new Point(k.X - 14 * Math.Sin(phi), k.Y - 14 * Math.Cos(phi));
        Span<Point> left = stackalloc Point[17], right = stackalloc Point[17];
        for (int i = 0; i <= 16; i++)
        {
            double q = i / 16.0, m = 1 - q;
            double px = m * m * b.X + 2 * m * q * k.X + q * q * t.X, py = m * m * b.Y + 2 * m * q * k.Y + q * q * t.Y;
            double tx = 2 * m * (k.X - b.X) + 2 * q * (t.X - k.X), ty = 2 * m * (k.Y - b.Y) + 2 * q * (t.Y - k.Y);
            double l = Math.Max(1e-6, Math.Sqrt(tx * tx + ty * ty));
            tx /= l;
            ty /= l;
            double w = Lerp(12.5, 1.6, Math.Pow(q, 0.8));
            left[i] = new Point(px + ty * w, py - tx * w);
            right[i] = new Point(px - ty * w, py + tx * w);
        }
        var cone = new StreamGeometry();
        using (var g = cone.Open())
        {
            g.BeginFigure(left[0], true);
            for (int i = 1; i <= 16; i++) g.LineTo(left[i]);
            for (int i = 16; i >= 0; i--) g.LineTo(right[i]);
            g.EndFigure(true);
        }
        ctx.DrawGeometry(HatBrush, PenFor(HatEdge, 0.55, 0.8), cone);

        // 흰 털 테두리
        using (ctx.PushTransform(Matrix.CreateRotation(-0.06) * Matrix.CreateTranslation(-3, -10.5)))
        {
            ctx.DrawRectangle(BrushFor(FurShade, 1), null, new Rect(-16.5, -3, 31, 7.6), 3.8, 3.8);
            ctx.DrawRectangle(BrushFor(Fur, 1), null, new Rect(-16.5, -4.4, 31, 7.2), 3.6, 3.6);
            foreach (double x in new[] { -12.5, -7.5, -2.5, 2.5, 7.5, 11 })
                ctx.DrawEllipse(BrushFor(Fur, 1), null, new Point(x, -4.2), 2.1, 2.1);
        }
        // 방울
        ctx.DrawEllipse(BrushFor(FurShade, 1), null, new Point(t.X + 0.7, t.Y + 0.9), 4.9, 4.9);
        ctx.DrawEllipse(BrushFor(Fur, 1), null, t, 4.6, 4.6);
        foreach (var (dx, dy) in new[] { (-2.6, -2.2), (2.4, -2.6), (3.2, 1.4), (-3.0, 1.8), (0.0, 3.6), (0.0, -3.8) })
            ctx.DrawEllipse(BrushFor(Fur, 1), null, new Point(t.X + dx * 0.9, t.Y + dy * 0.9), 1.7, 1.7);
    }

    /// <summary>자루를 얹는 자리와 기울기(프레임 픽셀). 등 가운데 등선 위에 얹고, 달리는 박자보다 조금 늦게 출렁인다.</summary>
    private static (Point At, double Angle) SackPose(SpriteAnchors a, double unit, double ph) =>
        (new Point(a.Seat.X, a.Seat.Y + (5 + 1.3 * Math.Sin(ph * 2 - 0.9)) * unit), a.SeatAngle + 0.05 * Math.Sin(ph * 2 - 1.4));

    /// <summary>선물이 나오는 자루 입구(프레임 픽셀).</summary>
    private static Point SackMouth(SpriteAnchors a, double unit, double ph)
    {
        var (at, angle) = SackPose(a, unit, ph);
        return new Point(at.X + 18 * unit * Math.Sin(angle), at.Y - 18 * unit * Math.Cos(angle));
    }

    /// <summary>초록 끈 자루. 자루 좌표: 등 위 바닥 가운데가 0, 위가 -y, 오른쪽이 머리 쪽. 던지는 순간 위로 불룩 튄다.</summary>
    private static void DrawSack(DrawingContext ctx, SpriteAnchors a, double unit, double ph, double kick)
    {
        var (at, angle) = SackPose(a, unit, ph);
        DrawSackAt(ctx, at, angle, unit, kick);
    }

    /// <summary>자루를 at(자루 바닥 가운데)에 angle만큼 기울여 그린다. 썰매 뒤에 실을 때도 쓴다.</summary>
    private static void DrawSackAt(DrawingContext ctx, Point at, double angle, double unit, double kick)
    {
        using var _ = ctx.PushTransform(Matrix.CreateScale((1 - 0.05 * kick) * unit, (1 + 0.14 * kick) * unit) *
                                        Matrix.CreateRotation(angle) * Matrix.CreateTranslation(at));
        ctx.DrawEllipse(BrushFor(SackDark, 1), null, new Point(0, -16.5), 7, 1.8);
        // 입구로 삐죽 나온 선물 둘
        foreach (var (gx, gy, size, rot, gift) in new[] { (-3.5, -20.5, 8.5, -0.28, 0), (4.0, -19.5, 7.0, 0.3, 2) })
            using (ctx.PushTransform(Matrix.CreateRotation(rot) * Matrix.CreateTranslation(gx, gy - kick * 3)))
                DrawGiftBox(ctx, size, gift, open: false);

        var bag = new StreamGeometry();
        using (var g = bag.Open())
        {
            g.BeginFigure(new Point(-10, 0), true);
            g.CubicBezierTo(new Point(-15.5, -3), new Point(-15, -13), new Point(-7, -16.5));
            g.LineTo(new Point(7, -16.5));
            g.CubicBezierTo(new Point(15, -13), new Point(15.5, -3), new Point(10, 0));
            g.QuadraticBezierTo(new Point(0, 2.6), new Point(-10, 0));
            g.EndFigure(true);
        }
        ctx.DrawGeometry(SackBrush, PenFor(SackDark, 1, 0.9), bag);

        // 주름
        var folds = new StreamGeometry();
        using (var g = folds.Open())
        {
            g.BeginFigure(new Point(-4, -14), false);
            g.QuadraticBezierTo(new Point(-6, -8), new Point(-3, -3));
            g.EndFigure(false);
            g.BeginFigure(new Point(4, -14), false);
            g.QuadraticBezierTo(new Point(6, -9), new Point(5, -4));
            g.EndFigure(false);
        }
        ctx.DrawGeometry(null, PenFor(Colors.Black, 0.22, 0.8), folds);

        // 금 끈과 매듭
        var rope = new StreamGeometry();
        using (var g = rope.Open())
        {
            g.BeginFigure(new Point(-7.5, -14.5), false);
            g.QuadraticBezierTo(new Point(0, -12.5), new Point(7.5, -14.5));
            g.EndFigure(false);
        }
        ctx.DrawGeometry(null, PenFor(Gold, 1, 1.6), rope);
        DrawBow(ctx, new Point(2, -13.6), 2.2, Gold);
    }

    /// <summary>선물 상자 하나. 가운데가 0이고 한 변이 size다. 열린 상자는 뚜껑 없이 안쪽이 어둡게 보인다.</summary>
    private static void DrawGiftBox(DrawingContext ctx, double size, int gift, bool open)
    {
        var (box, ribbon) = Gifts[gift];
        double q = size / 2;
        ctx.FillRectangle(BrushFor(box, 1), new Rect(-q, -q, size, size));
        ctx.FillRectangle(BrushFor(Colors.Black, 0.16), new Rect(q * 0.25, -q, q * 0.75, size));
        ctx.FillRectangle(BrushFor(ribbon, 1), new Rect(-size * 0.09, -q, size * 0.18, size));
        if (open)
        {
            ctx.FillRectangle(BrushFor(Colors.Black, 0.35), new Rect(-q, -q, size, size * 0.14));
            return;
        }
        ctx.FillRectangle(BrushFor(box, 1), new Rect(-q * 1.12, -q * 1.12, size * 1.12, size * 0.28));
        ctx.FillRectangle(BrushFor(Colors.White, 0.2), new Rect(-q * 1.12, -q * 1.12, size * 1.12, size * 0.07));
        ctx.FillRectangle(BrushFor(ribbon, 1), new Rect(-size * 0.09, -q * 1.12, size * 0.18, size * 0.28));
        DrawBow(ctx, new Point(0, -q * 1.12), size * 0.2, ribbon);
    }

    private static void DrawBow(DrawingContext ctx, Point c, double r, Color color)
    {
        var brush = BrushFor(color, 1);
        foreach (int side in new[] { -1, 1 })
            using (ctx.PushTransform(Matrix.CreateRotation(-side * 0.5) * Matrix.CreateTranslation(c.X + side * r * 0.85, c.Y - r * 0.45)))
                ctx.DrawEllipse(brush, null, default, r * 0.9, r * 0.55);
        ctx.DrawEllipse(brush, null, new Point(c.X, c.Y - r * 0.2), r * 0.38, r * 0.38);
    }

    // ── 루돌프냥 ──

    /// <summary>몽글 뿔. 뿔 좌표: 뿌리가 0, 위가 -y. 짧고 통통하게 굵은 테두리 위에 속을 한 번 더 긋는다.</summary>
    private static void DrawPlush(DrawingContext ctx, Point root, double scale, double rot, Color color, Color edge, bool shine)
    {
        using var _ = ctx.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateRotation(rot) * Matrix.CreateTranslation(root));
        var plush = new StreamGeometry();
        using (var g = plush.Open())
        {
            g.BeginFigure(new Point(0, 0), false);
            g.QuadraticBezierTo(new Point(-2.5, -6), new Point(-2, -11.5));
            g.EndFigure(false);
            g.BeginFigure(new Point(-1.6, -6.5), false);
            g.QuadraticBezierTo(new Point(1.6, -7.6), new Point(3, -10.6));
            g.EndFigure(false);
            g.BeginFigure(new Point(-2, -11.5), false);
            g.QuadraticBezierTo(new Point(-4.5, -13), new Point(-5.5, -15.5));
            g.EndFigure(false);
        }
        ctx.DrawGeometry(null, PenFor(edge, 1, 7.2), plush);
        ctx.DrawGeometry(null, PenFor(color, 1, 5.6), plush);
        if (!shine) return;
        var hi = new StreamGeometry();
        using (var g = hi.Open())
        {
            g.BeginFigure(new Point(-1.1, -2), false);
            g.QuadraticBezierTo(new Point(-2.6, -6), new Point(-2.5, -9.5));
            g.EndFigure(false);
        }
        ctx.DrawGeometry(null, PenFor(AntlerShine, 1, 1.4), hi);
    }

    /// <summary>빨간 목줄과 금방울. 방울은 달리는 박자에 달랑인다. 머리 좌표.</summary>
    private static void DrawCollar(DrawingContext ctx, double ph)
    {
        var collar = new StreamGeometry();
        using (var g = collar.Open())
        {
            g.BeginFigure(new Point(-19.5, 1.5), false);
            g.QuadraticBezierTo(new Point(-12, 12.5), new Point(-1.5, 15.2));
            g.EndFigure(false);
        }
        ctx.DrawGeometry(null, PenFor(CollarEdge, 1, 4.4), collar);
        ctx.DrawGeometry(null, PenFor(Collar, 1, 3), collar);

        using var _ = ctx.PushTransform(Matrix.CreateRotation(0.35 * Math.Sin(ph * 2 + 0.6)) * Matrix.CreateTranslation(-4, 16));
        ctx.DrawEllipse(BrushFor(BellEdge, 1), null, new Point(0, 2.6), 2.6, 2.6);
        ctx.DrawEllipse(BrushFor(Bell, 1), null, new Point(-0.25, 2.35), 2.15, 2.15);
        ctx.DrawEllipse(BrushFor(BellShine, 0.9), null, new Point(-0.8, 1.6), 0.8, 0.8);
        ctx.DrawLine(PenFor(BellEdge, 1, 0.6), new Point(-1.5, 3.7), new Point(1.5, 3.7));
    }

    /// <summary>코 밝기(0~1): 70% 아래는 숨 쉬듯, 넘으면 반짝반짝 깜빡인다.</summary>
    private static double NoseBrightness(double level, double t) =>
        level >= 0.7
            ? 0.3 + 0.7 * Clamp01(Math.Sin(t * Tau * 2.2) * 2.5 + 0.5)
            : Clamp01(0.45 + 0.4 * level + 0.12 * Math.Sin(t * 2.4));

    /// <summary>빨간 코. 밝을수록 속이 환해진다. 머리 좌표.</summary>
    private static void DrawNose(DrawingContext ctx, double bright)
    {
        ctx.DrawEllipse(BrushFor(NoseEdge, 1), null, new Point(1.8, 7.2), 3.4, 3.4);
        ctx.DrawEllipse(BrushFor(Mix(NoseDim, NoseLit, bright), 1), null, new Point(1.45, 6.85), 2.85, 2.85);
        ctx.DrawEllipse(BrushFor(Mix(NoseShineDim, NoseShineLit, bright), 0.85), null, new Point(1.0, 6.4), 1.35, 1.35);
        ctx.DrawEllipse(BrushFor(Colors.White, 0.6 + 0.3 * bright), null, new Point(0.7, 5.9), 0.9, 0.9);
    }

    /// <summary>
    /// 코 둘레 붉은 빛. 화면 좌표. 시안은 빛을 더하는 합성이라 흰 몸 위에서는 안 보였는데, 여기서는 덮어 칠해서
    /// 몸 위에 크게 그리면 얼굴이 분홍으로 물든다. 그래서 넓은 빛(behind)은 몸 뒤에 깔아 몸 둘레로만 번지게 하고,
    /// 몸 앞에는 코에 붙은 작은 빛만 그린다.
    /// </summary>
    private static void DrawGlow(DrawingContext ctx, Point nose, double h, double bright, bool behind)
    {
        if (behind)
        {
            double r = h * (0.14 + 0.2 * bright);
            foreach (var (q, alpha) in new[] { (1.0, 0.06), (0.7, 0.08), (0.45, 0.12) })
                ctx.DrawEllipse(BrushFor(NoseGlow, alpha * bright), null, nose, r * q, r * q);
            return;
        }
        double near = h * (0.05 + 0.05 * bright);
        foreach (var (q, alpha) in new[] { (1.0, 0.1), (0.65, 0.14) })
            ctx.DrawEllipse(BrushFor(NoseGlow, alpha * bright), null, nose, near * q, near * q);
    }

    /// <summary>
    /// 앞길을 비추는 붉은 빛(55%부터 80%까지 점점 진하게). 넓고 옅은 원뿔부터 좁고 진한 원뿔까지 겹치고,
    /// 바닥에 닿은 곳은 둥글게 밝힌다. 바닥 아래로는 비추지 않는다. 화면 좌표.
    /// </summary>
    private static void DrawBeam(DrawingContext ctx, Point nose, double bright, double level, int facing, double h, double ground)
    {
        double strength = Seg(level, 0.55, 0.8) * bright;
        if (strength < 0.01) return;
        double far = nose.X + facing * h * 2.2;
        using var _ = ctx.PushClip(new Rect(Math.Min(nose.X, far) - h, ground - h * 4, Math.Abs(far - nose.X) + h * 2, h * 4));
        // 원뿔 끝보다 조금 앞에서 다 옅어지게 한다. 끝까지 옅어지면 아주 옅은 색이 반올림되며 끝에 경계선이 비친다.
        var brush = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(nose.X, 0, RelativeUnit.Absolute),
            EndPoint = new RelativePoint(Lerp(nose.X, far, 0.85), 0, RelativeUnit.Absolute),
            GradientStops =
            {
                new GradientStop(Color.FromArgb(Byte(0.13 * strength), BeamColor.R, BeamColor.G, BeamColor.B), 0),
                new GradientStop(Color.FromArgb(0, BeamColor.R, BeamColor.G, BeamColor.B), 1),
            },
        };
        foreach (double w in new[] { 1, 0.7, 0.45 })
        {
            var cone = new StreamGeometry();
            using (var g = cone.Open())
            {
                g.BeginFigure(new Point(nose.X, nose.Y - h * 0.02), true);
                g.LineTo(new Point(far, nose.Y - h * 0.3 * w));
                g.LineTo(new Point(far, nose.Y + h * 1.1 * w));
                g.LineTo(new Point(nose.X, nose.Y + h * 0.03));
                g.EndFigure(true);
            }
            ctx.DrawGeometry(brush, null, cone);
        }
        if (nose.Y + h * 0.9 < ground) return;
        // 바닥에 닿은 빛: 납작한 타원을 겹쳐 가운데가 진하게
        var spot = new Point(nose.X + facing * h * 1.2, ground);
        double sr = h * 0.8;
        foreach (double q in new[] { 1.0, 0.7, 0.45, 0.25 })
            ctx.DrawEllipse(BrushFor(BeamColor, 0.07 * strength), null, spot, sr * q, sr * 0.12 * q);
    }

    // ───────────────────────── 산타복 그림 ─────────────────────────

    /// <summary>
    /// 산타복이 덮는 곳(프레임 픽셀, 오른쪽을 볼 때). Poly: 옷 영역(몸 윤곽으로 한 번 더 잘린다), Cuffs: 소매 끝 흰 털 선,
    /// BeltFrom→BeltTo: 벨트 가운데 선(등 → 배).
    /// </summary>
    internal readonly record struct SuitShape(Point[] Poly, Point[][] Cuffs, Point BeltFrom, Point BeltTo);

    /// <summary>
    /// 고양이 프레임 다섯 장에서 손으로 잡은 산타복 자리. 시안 그림(120×100)에서 잘라낸 만큼(1, 27) 옮긴 값이다.
    /// 옷 영역은 등 위 밑단 시작점에서 시계 방향으로 앞쪽·앞다리 소매 끝을 돌아 배 밑(앞다리 뒤)까지만 적고,
    /// 거기서 등으로 돌아오는 허리 밑단은 WithHem이 둥글게 잇는다.
    /// </summary>
    private static readonly SuitShape[] CatSuits =
    {
        new(WithHem(P(54, 11, 124, 11, 124, 51, 98, 51, 98, 64, 78, 64)), new[] { P(98, 52, 98, 63), P(79, 63.5, 96, 63.5) }, new(73, 15), new(76, 57)),
        new(WithHem(P(49, 8, 119, 8, 119, 63, 70, 63)), new[] { P(69, 63, 84, 63) }, new(62, 13), new(65, 63)),
        new(WithHem(P(55, 13, 119, 13, 119, 56, 72, 56)), new[] { P(71, 56, 86, 56) }, new(68, 15), new(71, 55)),
        new(WithHem(P(49, 11, 124, 11, 124, 35, 99, 35, 99, 51, 84, 51)), new[] { P(99, 35, 99, 51) }, new(67, 13), new(70, 47)),
        new(WithHem(P(52, 11, 124, 11, 124, 39, 100, 39, 100, 61, 85, 61, 84, 52)), new[] { P(100, 39, 100, 61) }, new(69, 13), new(71, 49)),
    };

    private static Point[] P(params double[] xy)
    {
        var points = new Point[xy.Length / 2];
        for (int i = 0; i < points.Length; i++) points[i] = new Point(xy[i * 2], xy[i * 2 + 1]);
        return points;
    }

    /// <summary>
    /// 허리 밑단: 마지막 점(배 밑, 앞다리 뒤)에서 첫 점(등 위)으로 돌아오는 둥근 곡선을 붙인다.
    /// 등에서는 거의 곧게 내려오다가 배 쪽에서 앞으로 휘어, 반려동물 옷처럼 배 쪽이 짧고 둥글게 파인다.
    /// 직선으로 이으면 배와 허벅지를 가로지르는 곧은 선이 보인다.
    /// </summary>
    private static Point[] WithHem(Point[] front)
    {
        const int Steps = 24;
        Point b = front[0], f = front[^1];
        var p1 = new Point(b.X + 1.5, b.Y + (f.Y - b.Y) * 0.7);
        var p2 = new Point(b.X + (f.X - b.X) * 0.35, f.Y + 1);
        var points = new List<Point>(front);
        for (int i = 1; i < Steps; i++)
        {
            double t = 1 - i / (double)Steps, m = 1 - t;
            points.Add(new Point(
                m * m * m * b.X + 3 * m * m * t * p1.X + 3 * m * t * t * p2.X + t * t * t * f.X,
                m * m * m * b.Y + 3 * m * m * t * p1.Y + 3 * m * t * t * p2.Y + t * t * t * f.Y));
        }
        return points.ToArray();
    }

    /// <summary>
    /// 이 러너·프레임의 산타복 자리. 고양이는 손으로 잡은 값을, 다른 러너(닥스훈트·토끼)는 몸에서 짐작한다:
    /// 자루 자리(허리)부터 앞쪽, 자루 자리 등선 높이부터 키의 78%(다리 끝 위)까지를 덮는다.
    /// 등선보다 위는 비워야 닥스훈트처럼 머리 뒤로 늘어진 귀가 옷에 덮이지 않는다.
    /// </summary>
    internal static SuitShape SuitFor(string spriteId, int frame, SpriteAnchors a)
    {
        if (spriteId == "cat" && frame >= 0 && frame < CatSuits.Length) return CatSuits[frame];
        double s = a.Height / CatHeight, x0 = a.Seat.X, top = a.Seat.Y - 2 * s, cut = a.Height * 0.78, right = a.Width + 10 * s;
        return new SuitShape(
            WithHem(new[] { new Point(x0 - 2 * s, top), new Point(right, top), new Point(right, cut), new Point(x0 + 12 * s, cut) }),
            new[] { new[] { new Point(x0 + 5 * s, cut), new Point(right, cut) } },
            new Point(x0 + 17 * s, top), new Point(x0 + 20 * s, a.Height * 0.85));
    }

    /// <summary>
    /// 산타복 한 장을 목표 크기(width×height 장치 픽셀)로 그린 premultiplied BGRA(행 우선, 빈틈 없이). 몸 그림 위에 그대로 겹쳐 찍는다.
    /// 1) 옷 영역을 빨간 천으로 칠하고(등 쪽 밝게, 배 쪽 어둡게) 목둘레 원과 얼굴 앞쪽을 빼고 몸 윤곽으로 자른다.
    /// 2) 그 천 위에만 검은 벨트와 금 버클을 그린다. 3) 목둘레·소매 끝에 흰 털을 두르고, 몸보다 살짝 부푼 윤곽까지만 남긴다.
    /// </summary>
    internal static byte[] ComposeSuit(byte[] bodyAlpha, int frameWidth, int frameHeight, SpriteAnchors a, SuitShape shape,
        int width, int height)
    {
        double unit = a.Height / CatHeight;
        float sx = width / (float)frameWidth, sy = height / (float)frameHeight;
        var info = new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);

        // 몸 윤곽(프레임 크기, 흰색 + 알파)
        using var mask = new SKBitmap(new SKImageInfo(frameWidth, frameHeight, SKColorType.Bgra8888, SKAlphaType.Premul));
        var maskBytes = new byte[frameWidth * frameHeight * 4];
        for (int i = 0; i < bodyAlpha.Length; i++)
            maskBytes[i * 4] = maskBytes[i * 4 + 1] = maskBytes[i * 4 + 2] = maskBytes[i * 4 + 3] = bodyAlpha[i];
        Marshal.Copy(maskBytes, 0, mask.GetPixels(), maskBytes.Length);
        using var maskPaint = new SKPaint { FilterQuality = SKFilterQuality.High };

        using var cloth = new SKBitmap(info);
        using (var c = new SKCanvas(cloth))
        {
            c.Clear(SKColors.Transparent);
            c.Scale(sx, sy);

            // 1) 빨간 천
            using (var path = Polygon(shape.Poly))
            using (var shader = SKShader.CreateLinearGradient(
                       new SKPoint(0, (float)(a.EyeMid.Y - 12 * unit)), new SKPoint(0, (float)(a.EyeMid.Y + 28 * unit)),
                       new[] { Sk(HatLight), Sk(Hat), Sk(HatDark) }, new[] { 0f, 0.4f, 1f }, SKShaderTileMode.Clamp))
            using (var paint = new SKPaint { IsAntialias = true, Shader = shader })
                c.DrawPath(path, paint);

            // 머리 빼기: 목둘레 원 + 얼굴 앞쪽(턱 높이 위)은 통째로 뺀다. 앞으로 뻗은 다리는 턱보다 아래라 남는다.
            using (var cut = new SKPaint { IsAntialias = true, Color = SKColors.Black, BlendMode = SKBlendMode.DstOut })
            {
                var neck = Head(a, unit, -4, 1.5);
                c.DrawCircle((float)neck.X, (float)neck.Y, (float)(13.5 * unit), cut);
                c.Save();
                c.Translate((float)a.EyeMid.X, (float)a.EyeMid.Y);
                c.RotateRadians((float)a.EyeTilt);
                c.Scale((float)unit);
                c.DrawRect(SKRect.Create(-1, -40, 40, 52.5f), cut);
                c.Restore();
            }
            using (var dstIn = new SKPaint { FilterQuality = SKFilterQuality.High, BlendMode = SKBlendMode.DstIn })
                c.DrawBitmap(mask, 0, 0, dstIn);

            // 2) 벨트와 금 버클 (천 위에만)
            var (b1, b2) = (shape.BeltFrom, shape.BeltTo);
            using (var belt = new SKPaint
                   {
                       IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeCap = SKStrokeCap.Butt, BlendMode = SKBlendMode.SrcATop,
                       Color = Sk(Belt), StrokeWidth = (float)(4.4 * unit),
                   })
            {
                c.DrawLine(Sk(b1), Sk(b2), belt);
                belt.Color = new SKColor(255, 255, 255, 41);
                belt.StrokeWidth = (float)(0.7 * unit);
                float off = (float)(1.4 * unit);
                c.DrawLine((float)b1.X - off, (float)b1.Y, (float)b2.X - off, (float)b2.Y, belt);
            }
            // 벨트 선에서 몸 안에 든 구간의 가운데보다 조금 등 쪽에 버클을 단다.
            double first = -1, last = -1;
            for (int i = 0; i <= 100; i++)
            {
                double t = i / 100.0;
                int x = (int)Math.Round(Lerp(b1.X, b2.X, t)), y = (int)Math.Round(Lerp(b1.Y, b2.Y, t));
                if (x < 0 || y < 0 || x >= frameWidth || y >= frameHeight || bodyAlpha[y * frameWidth + x] <= 100) continue;
                if (first < 0) first = t;
                last = t;
            }
            double mid = first >= 0 ? (first + last) / 2 : 0.5, span = first >= 0 ? last - first : 0.5, tb = mid - span * 0.08;
            c.Save();
            c.Translate((float)Lerp(b1.X, b2.X, tb), (float)Lerp(b1.Y, b2.Y, tb));
            c.RotateRadians((float)(Math.Atan2(b2.Y - b1.Y, b2.X - b1.X) - Math.PI / 2));
            c.Scale((float)unit);
            using (var buckle = new SKPaint { IsAntialias = true, BlendMode = SKBlendMode.SrcATop })
            {
                buckle.Color = Sk(GoldDark);
                c.DrawRoundRect(SKRect.Create(-3, -3.3f, 6, 6.6f), 1.2f, 1.2f, buckle);
                buckle.Color = Sk(Gold);
                c.DrawRoundRect(SKRect.Create(-2.7f, -3, 5.4f, 6), 1, 1, buckle);
                buckle.Color = Sk(Belt);
                c.DrawRect(SKRect.Create(-1.5f, -1.8f, 3, 3.6f), buckle);
                buckle.Color = Sk(Gold);
                c.DrawRect(SKRect.Create(-0.35f, -1.8f, 0.7f, 3.6f), buckle);
            }
            c.Restore();
        }

        // 3) 흰 털: 목둘레, 소매 끝. 몸보다 살짝 부푼 윤곽까지만 남겨 털이 보송하게 삐져나오게 한다.
        using var fur = new SKBitmap(info);
        using (var c = new SKCanvas(fur))
        {
            c.Clear(SKColors.Transparent);
            c.Scale(sx, sy);
            // 몸을 원본보다 많이 줄여 그릴 때(작업표시줄)는 보송이가 1픽셀도 안 돼서, 프레임마다 다르게 뭉개지며 털 가장자리가 지지직거린다.
            // 그때는 매끈한 털 띠만 그린다.
            bool fluffy = sy >= 0.7f;
            var ring = new List<Point>();
            for (double q = 1.4; q <= 3.8; q += 0.08) ring.Add(Head(a, unit, -4 + Math.Cos(q) * 13.5, 1.5 + Math.Sin(q) * 13.5));
            DrawFur(c, ring, 4.4 * unit, unit, fluffy);
            foreach (var cuff in shape.Cuffs) DrawFur(c, cuff, 3.6 * unit, unit, fluffy);

            using var swollen = new SKBitmap(info);
            using (var d = new SKCanvas(swollen))
            {
                d.Clear(SKColors.Transparent);
                d.Scale(sx, sy);
                d.DrawBitmap(mask, 0, 0, maskPaint);
                for (int i = 0; i < 8; i++)
                    d.DrawBitmap(mask, (float)(Math.Cos(i * Tau / 8) * 1.1 * unit), (float)(Math.Sin(i * Tau / 8) * 1.1 * unit), maskPaint);
            }
            c.ResetMatrix();
            using var dstIn = new SKPaint { BlendMode = SKBlendMode.DstIn };
            c.DrawBitmap(swollen, 0, 0, dstIn);
        }
        using (var c = new SKCanvas(cloth)) c.DrawBitmap(fur, 0, 0);

        var pixels = cloth.GetPixelSpan();
        var result = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
            pixels.Slice(y * cloth.RowBytes, width * 4).CopyTo(result.AsSpan(y * width * 4));
        return result;
    }

    /// <summary>흰 털 띠: 그늘 한 겹 + 흰 띠 + (fluffy면) 가장자리 보송이(양쪽 번갈아).</summary>
    private static void DrawFur(SKCanvas c, IReadOnlyList<Point> points, double w, double unit, bool fluffy)
    {
        if (points.Count < 2) return;
        using var path = new SKPath();
        path.MoveTo(Sk(points[0]));
        for (int i = 1; i < points.Count; i++) path.LineTo(Sk(points[i]));
        using var stroke = new SKPaint
        {
            IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round,
            Color = Sk(FurShade), StrokeWidth = (float)(w + 0.5 * unit),
        };
        c.Save();
        c.Translate((float)(0.3 * unit), (float)(0.6 * unit));
        c.DrawPath(path, stroke);
        c.Restore();
        stroke.Color = Sk(Fur);
        stroke.StrokeWidth = (float)w;
        c.DrawPath(path, stroke);
        if (!fluffy) return;

        using var dot = new SKPaint { IsAntialias = true, Color = Sk(Fur) };
        double step = 2.2 * unit;
        int n = 0;
        for (int i = 1; i < points.Count; i++)
        {
            var p0 = points[i - 1];
            var p1 = points[i];
            double dx = p1.X - p0.X, dy = p1.Y - p0.Y, length = Math.Sqrt(dx * dx + dy * dy);
            if (length < 1e-6) continue;
            double nx = -dy / length, ny = dx / length;
            for (double d = 0; d < length; d += step, n++)
            {
                double o = (n % 2 == 1 ? 1 : -1) * w * 0.42;
                c.DrawCircle((float)(p0.X + dx * d / length + nx * o), (float)(p0.Y + dy * d / length + ny * o), (float)(w * 0.34), dot);
            }
        }
    }

    private static SKPath Polygon(IReadOnlyList<Point> points)
    {
        var path = new SKPath();
        path.MoveTo(Sk(points[0]));
        for (int i = 1; i < points.Count; i++) path.LineTo(Sk(points[i]));
        path.Close();
        return path;
    }

    private static SKPoint Sk(Point p) => new((float)p.X, (float)p.Y);
    private static SKColor Sk(Color c) => new(c.R, c.G, c.B, c.A);

    // ───────────────────────── 도우미 ─────────────────────────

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

    /// <summary>부품 좌표(절대값)로 정한 세 색 그라디언트. 부품을 옮기는 변환을 그대로 따라간다.</summary>
    private static IImmutableBrush Gradient(double x0, double y0, double x1, double y1, Color c0, Color c1, Color c2) =>
        new ImmutableLinearGradientBrush(
            new[] { new ImmutableGradientStop(0, c0), new ImmutableGradientStop(0.5, c1), new ImmutableGradientStop(1, c2) },
            1, null, null, GradientSpreadMethod.Pad,
            new RelativePoint(x0, y0, RelativeUnit.Absolute), new RelativePoint(x1, y1, RelativeUnit.Absolute));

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
    private static double Rand(double min, double max) => min + (max - min) * Random.Shared.NextDouble();
}
