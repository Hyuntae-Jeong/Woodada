using Avalonia;
using Avalonia.Media;
using Woodada.Core;
using Woodada.Settings;
using Woodada.Sprites;

namespace Woodada.Rendering;

/// <summary>한 번 그릴 것이 무엇인지.</summary>
internal enum FrameLayer
{
    /// <summary>러너 몸(스킨 포함).</summary>
    Body,
    /// <summary>플래시 스킨 잔상: 한 색 실루엣을 Opacity만큼.</summary>
    Afterimage,
    /// <summary>플래시 스킨 불꽃 줄기. Box는 몸 자리다.</summary>
    FlashWisps,
    /// <summary>얼음 스킨 서리·눈가루. Box는 몸 자리고, 바닥에 남은 것들은 Frost에서 읽는다.</summary>
    IceFrost,
    /// <summary>포탈 스킨 포탈의 몸 뒤 부분(발광·안쪽 빛). Box는 포탈 자리다.</summary>
    PortalBack,
    /// <summary>포탈 스킨 포탈의 몸 앞 부분(테두리·불꽃). Box는 포탈 자리다.</summary>
    PortalFront,
    /// <summary>털실냥 털실의 몸 뒤 부분(실 꼬리·그림자). Box는 털실 자리다.</summary>
    YarnBack,
    /// <summary>털실냥 털실의 몸 앞 부분(털실·찰 때 튄 선). Box는 털실 자리고, Seconds는 털실 시계다.</summary>
    YarnFront,
    /// <summary>다꾸냥이 붙인 스티커 한 장. Box는 스티커 자리고, Seconds는 스티커 시계다.</summary>
    DakuSticker,
    /// <summary>천사악마냥 몸 뒤에 깔리는 빛줄기·떨어진 부품·불씨. Box는 떠오르기 전 몸 자리다.</summary>
    AngelDevilBits,
    /// <summary>산타냥이 던진 선물·뚜껑·색종이처럼 몸 뒤에 깔리는 입자. Box는 몸 자리다.</summary>
    ChristmasBack,
    /// <summary>선물이 열릴 때 오르는 반짝이, 루돌프냥 방울 음표처럼 몸 앞에 오는 입자. Box는 몸 자리다.</summary>
    ChristmasFront,
    /// <summary>썰매 날 뒤 눈가루·하늘을 날 때 반짝이. Box는 왼쪽이 썰매 가운데인 바닥 상자다.</summary>
    SledFlecks,
    /// <summary>썰매 뒤에 실린 자루. Box는 썰매 상자다.</summary>
    SledLoad,
    /// <summary>썰매에 앉은 산타냥. 썰매 몸통 아래로 내려간 다리는 잘라 낸다. Box는 산타냥 몸 자리다.</summary>
    SledRider,
    /// <summary>썰매 몸통·날과 고삐. Box는 썰매 상자고, Aim이 고삐 끝(루돌프냥 목)이다.</summary>
    SledBody,
    /// <summary>썰매 둘레에 내리는 눈 중 먼 눈(썰매 뒤). Box는 왼쪽이 눈 내리는 곳 가운데인 바닥 상자다.</summary>
    SledSnowBack,
    /// <summary>썰매 둘레에 내리는 눈 중 가까운 눈(고양이 앞). Box는 SledSnowBack과 같다.</summary>
    SledSnowFront,
}

/// <summary>
/// 그릴 것 하나. 대부분 러너 몸이고, 플래시 스킨은 잔상·불꽃 줄기가, 얼음 스킨은 서리가 앞에 더 붙는다.
/// 줄줄이 스킨의 새끼들은 작은 몸(Body)으로 엄마보다 먼저 들어간다.
/// </summary>
/// <param name="LightBackground">밝은 작업표시줄·독 위인지. 스킨이 외곽선 톤을 고르는 데 쓴다.</param>
/// <param name="Usage">사용률(%). 불꽃 줄기 길이·진하기를 정한다.</param>
/// <param name="Seconds">불꽃이 일렁이는 시계.</param>
/// <param name="Phase">러너마다 다른 효과 위상.</param>
/// <param name="Frost">얼음 스킨 서리. 그리는 쪽과 진행시키는 쪽이 모두 UI 스레드라 복사하지 않고 그대로 넘긴다.</param>
/// <param name="OriginX">서리처럼 트랙 좌표로 기억한 것을 그릴 때 빼는 값.</param>
/// <param name="Portal">포탈 스킨 상태. 포탈 레이어가 열린 정도·불꽃 시간을 읽는다.</param>
/// <param name="PortalIndex">0 입구(파랑), 1 출구(주황).</param>
/// <param name="ShotDx">포탈 구슬이 떠난 자리가 포탈 가운데 선에서 얼마나 떨어졌는지(포탈 키 대비).</param>
/// <param name="Passing">고양이 몸이 지금 포탈에 걸쳐 있는지. 걸쳐 있는 동안 포탈이 환하다.</param>
/// <param name="Cut">
/// 포탈에 걸친 몸: 몸 왼쪽 끝에서 너비의 이 비율만큼 간 세로선에서 자른다. NaN이면 자르지 않는다.
/// 화면 좌표가 아니라 몸 대비 비율이라 오버레이가 Box를 논리 단위로 바꿔도 그대로 맞는다.
/// </param>
/// <param name="Keep">+1이면 자른 선 오른쪽, -1이면 왼쪽을 남긴다.</param>
/// <param name="Yarn">털실냥 털실. 털실 레이어가 높이·실 꼬리·찰 때 튄 선을 읽는다.</param>
/// <param name="Sticker">다꾸냥 스티커. 붙고 떨어지는 때와 그림을 읽는다.</param>
/// <param name="AngelDevil">천사악마냥 상태. 몸은 변신 진행을, 입자 레이어는 입자를 읽는다.</param>
/// <param name="Christmas">산타냥·루돌프냥 상태. 몸은 자루 출렁임·코 밝기를, 입자 레이어는 선물·음표를 읽는다.</param>
/// <param name="Sled">썰매(루돌프냥이 끌고 산타냥이 탄다). 눈가루·반짝이와 자루 기울기를 읽는다.</param>
/// <param name="Aim">썰매 고삐 끝. Box 왼쪽 위에서 Box 키를 1로 잰 자리라 오버레이가 Box를 논리 단위로 바꿔도 그대로 맞는다.</param>
internal readonly record struct RunnerFrame(IRunnerSprite Sprite, Rect Box, RunnerPose Pose, Color Color,
    RunnerSkin Skin = RunnerSkin.None, bool LightBackground = false,
    FrameLayer Layer = FrameLayer.Body, double Opacity = 1, double Usage = 0, double Seconds = 0, double Phase = 0,
    GlitchShape? Glitch = null, IceState? Frost = null, double OriginX = 0,
    PortalState? Portal = null, int PortalIndex = 0, double ShotDx = 0, bool Passing = false, double Cut = double.NaN, int Keep = 0,
    YarnBall? Yarn = null, DakuSticker? Sticker = null, AngelDevilState? AngelDevil = null, ChristmasState? Christmas = null,
    SledTeam? Sled = null, Vector Aim = default);

/// <summary>
/// 러너 한 마리를 스킨까지 입혀 그릴 것들(불꽃 줄기 · 잔상 · 서리 · 새끼 · 몸)로 풀고, 그린다.
/// 오버레이와 설정 창(미리보기·스킨 칸·뽑기 무대)이 같은 코드로 그려서 어디서나 똑같은 모습이 나온다.
/// </summary>
internal static class SkinPainter
{
    /// <param name="originX">r.State.X에서 이만큼 뺀 자리에 그린다.</param>
    /// <param name="floorY">발이 닿는 선.</param>
    public static void AddRunner(List<RunnerFrame> frames, RunnerInstance r, double originX, double floorY, double seconds,
        bool lightBackground)
    {
        var size = r.BodySize;
        var skin = r.Skin;
        var color = ColorUtil.Parse(r.Config.Color, Colors.Orange);
        double lift = RunnerSkins.Lift(skin, (int)Math.Round(r.Height), seconds, r.EffectPhase);
        var box = new Rect(r.State.X - originX, floorY - size.Height - lift, size.Width, size.Height);
        var pose = new RunnerPose(r.State.Direction, r.State.GaitPhase, r.State.Intensity);
        if (skin == RunnerSkin.Flash)
        {
            // 아주 빠르면 몸이 달아오른다. 잔상의 몸 쪽 색도 이 색에서 이어지게 같은 색을 넘긴다.
            color = FlashSkin.BodyColor(color, r.Usage);
            // 플래시 효과는 몸 아래에 깔려야 하니 몸보다 먼저 넣는다.
            AddFlashTrail(frames, r, originX, box, pose, color, seconds);
        }
        GlitchShape? glitch = null;
        if (skin == RunnerSkin.Glitch)
        {
            GlitchSkin.Advance(r.Glitch, seconds, r.Usage);
            glitch = r.Glitch.Shape;
        }
        if (skin == RunnerSkin.Ice)
        {
            // 서리는 바닥에 남으니 몸보다 먼저 넣어 몸 아래에 깔리게 한다.
            IceSkin.Advance(r.Ice, seconds, r.Usage, r.State, size);
            frames.Add(new RunnerFrame(r.Sprite, box, pose, color, RunnerSkin.Ice, lightBackground,
                Layer: FrameLayer.IceFrost, Seconds: seconds, Frost: r.Ice, OriginX: originX));
        }
        if (skin == RunnerSkin.Kittens) AddKittens(frames, r, originX, floorY, box, pose, color, seconds);
        if (skin == RunnerSkin.Neon)
        {
            // 네온은 Opacity에 켜진 정도(깜빡임)를 싣는다.
            NeonSkin.Advance(r.Neon, seconds, r.Usage);
            frames.Add(new RunnerFrame(r.Sprite, box, pose, color, RunnerSkin.Neon, lightBackground,
                Opacity: r.Neon.Lit, Usage: r.Usage));
            return;
        }
        if (skin == RunnerSkin.Portal)
        {
            AddPortals(frames, r, originX, floorY, box, pose, color, seconds, lightBackground);
            return;
        }
        if (skin == RunnerSkin.AngelDevil)
        {
            // 입자는 트랙 좌표로 기억해서, 지금 몸 자리를 적어 두고 그 상자에 맞춰 그린다. 활공하면 몸만 떠오른다.
            var state = r.AngelDevil;
            state.BodyX = r.State.X;
            state.BodyHeight = size.Height;
            frames.Add(new RunnerFrame(r.Sprite, box, pose, color, skin, lightBackground,
                Layer: FrameLayer.AngelDevilBits, AngelDevil: state));
            var lifted = box.Translate(new Vector(0, -AngelDevilSkin.Lift(state, size.Height)));
            frames.Add(new RunnerFrame(r.Sprite, lifted, AngelDevilSkin.GlidePose(state, pose), color, skin, lightBackground,
                Usage: r.Usage, AngelDevil: state));
            return;
        }
        if (skin is RunnerSkin.Santa or RunnerSkin.Rudolph)
        {
            // 입자는 트랙 좌표로 기억해서, 지금 몸 자리를 적어 두고 그 상자에 맞춰 그린다.
            var state = r.Christmas;
            state.BodyX = r.State.X;
            state.BodyHeight = size.Height;
            frames.Add(new RunnerFrame(r.Sprite, box, pose, color, skin, lightBackground, Layer: FrameLayer.ChristmasBack, Christmas: state));
            frames.Add(new RunnerFrame(r.Sprite, box, pose, color, skin, lightBackground, Christmas: state));
            frames.Add(new RunnerFrame(r.Sprite, box, pose, color, skin, lightBackground, Layer: FrameLayer.ChristmasFront, Christmas: state));
            return;
        }
        frames.Add(new RunnerFrame(r.Sprite, box, pose, color, skin, lightBackground, Glitch: glitch));
    }

    /// <summary>
    /// 썰매: 루돌프냥이 앞에서 끌고 산타냥이 탄다(SledTeam). 두 러너를 한꺼번에 넣으니 둘은 AddRunner로 따로 넣지 않는다.
    /// 먼 눈 → 눈가루·반짝이 → 선물 → 썰매에 실린 자루 → 산타냥 → 썰매·고삐 → 루돌프냥 → 몸 앞 입자(반짝이·음표) → 가까운 눈 순서로 쌓는다.
    /// </summary>
    public static void AddSled(List<RunnerFrame> frames, SledTeam team, double originX, double floorY, bool lightBackground)
    {
        if (team.Deer is not { } deer || team.Santa is not { } santa) return;
        double h = team.Height, u = team.Unit;
        var deerSize = deer.BodySize;
        var deerColor = ColorUtil.Parse(deer.Config.Color, Colors.Orange);
        var santaColor = ColorUtil.Parse(santa.Config.Color, Colors.Orange);
        var deerPose = new RunnerPose(deer.State.Direction, deer.State.GaitPhase, deer.State.Intensity);
        // 썰매에 앉은 산타냥은 다리를 모은 가운데 프레임으로 고정한다.
        var santaPose = new RunnerPose(team.Dir, 0.5, santa.State.Intensity);

        var deerFloor = new Rect(deer.State.X - originX, floorY - deerSize.Height, deerSize.Width, deerSize.Height);
        var santaFloor = new Rect(team.SantaX - originX, floorY - h, team.SantaSize.Width, h);
        var deerBox = deerFloor.Translate(new Vector(0, -team.DeerRise));
        // 산타냥은 썰매 날보다 8칸 위에 앉는다(썰매 몸통이 다리를 가린다).
        var santaBox = santaFloor.Translate(new Vector(0, team.SledY - 8 * u));
        double sledBottom = floorY + team.SledY;
        var sledBox = new Rect(team.SledX - originX - ChristmasSkin.SledHalfWidth * u, sledBottom - ChristmasSkin.SledBoxHeight * u,
            ChristmasSkin.SledHalfWidth * 2 * u, ChristmasSkin.SledBoxHeight * u);
        var fleckBox = new Rect(team.SledX - originX, floorY - h, h, h);
        var snowBox = new Rect(team.SnowCenterX - originX, floorY - h, h, h);
        bool snow = team.Snow.Count > 0;

        // 입자는 트랙 좌표로 기억해서, 지금 몸 자리를 적어 두고 그 상자에 맞춰 그린다(산타냥은 썰매에 앉은 자리).
        var deerState = deer.Christmas;
        deerState.BodyX = deer.State.X;
        deerState.BodyHeight = deerSize.Height;
        var santaState = santa.Christmas;
        santaState.BodyX = team.SantaX;
        santaState.BodyHeight = h;

        var anchors = deer.Sprite.AnchorsFor(deerPose)
                      ?? SpriteAnchors.Guess(deerSize.Width * AngelDevilSkin.CatHeight / deerSize.Height, AngelDevilSkin.CatHeight);
        var reinsEnd = ChristmasSkin.ReinsEnd(deerBox, deerPose, anchors);
        var aim = new Vector((reinsEnd.X - sledBox.X) / sledBox.Height, (reinsEnd.Y - sledBox.Y) / sledBox.Height);

        if (snow) frames.Add(new RunnerFrame(deer.Sprite, snowBox, deerPose, deerColor, RunnerSkin.Rudolph, lightBackground, Layer: FrameLayer.SledSnowBack, Sled: team));
        frames.Add(new RunnerFrame(deer.Sprite, fleckBox, deerPose, deerColor, RunnerSkin.Rudolph, lightBackground, Layer: FrameLayer.SledFlecks, Sled: team));
        frames.Add(new RunnerFrame(santa.Sprite, santaFloor, santaPose, santaColor, RunnerSkin.Santa, lightBackground, Layer: FrameLayer.ChristmasBack, Christmas: santaState));
        frames.Add(new RunnerFrame(deer.Sprite, deerFloor, deerPose, deerColor, RunnerSkin.Rudolph, lightBackground, Layer: FrameLayer.ChristmasBack, Christmas: deerState));
        frames.Add(new RunnerFrame(santa.Sprite, sledBox, santaPose, santaColor, RunnerSkin.Santa, lightBackground, Layer: FrameLayer.SledLoad, Christmas: santaState, Sled: team));
        frames.Add(new RunnerFrame(santa.Sprite, santaBox, santaPose, santaColor, RunnerSkin.Santa, lightBackground, Layer: FrameLayer.SledRider, Christmas: santaState));
        frames.Add(new RunnerFrame(deer.Sprite, sledBox, santaPose, deerColor, RunnerSkin.Rudolph, lightBackground, Layer: FrameLayer.SledBody, Aim: aim));
        frames.Add(new RunnerFrame(deer.Sprite, deerBox, deerPose, deerColor, RunnerSkin.Rudolph, lightBackground, Christmas: deerState));
        frames.Add(new RunnerFrame(santa.Sprite, santaFloor, santaPose, santaColor, RunnerSkin.Santa, lightBackground, Layer: FrameLayer.ChristmasFront, Christmas: santaState));
        frames.Add(new RunnerFrame(deer.Sprite, deerFloor, deerPose, deerColor, RunnerSkin.Rudolph, lightBackground, Layer: FrameLayer.ChristmasFront, Christmas: deerState));
        if (snow) frames.Add(new RunnerFrame(deer.Sprite, snowBox, deerPose, deerColor, RunnerSkin.Rudolph, lightBackground, Layer: FrameLayer.SledSnowFront, Sled: team));
    }

    /// <summary>
    /// 털실냥 털실. 털실은 고양이 한 마리 것이 아니라(두 마리가 같이 쓴다) 러너들과 따로 넣는다.
    /// 실 꼬리·그림자(back)는 러너들보다 먼저, 털실(front)은 러너들 뒤에 넣어 고양이 위로 굴러가게 한다.
    /// </summary>
    public static void AddYarn(List<RunnerFrame> frames, YarnPlay play, bool front, double originX, double floorY,
        bool lightBackground)
    {
        if (play.Sprite is not { } sprite) return;
        foreach (var b in play.Balls)
            frames.Add(new RunnerFrame(sprite, YarnSkin.BoxFor(b, originX, floorY), default, b.Color, RunnerSkin.Yarn,
                lightBackground, Layer: front ? FrameLayer.YarnFront : FrameLayer.YarnBack, Seconds: play.Time, Yarn: b));
    }

    /// <summary>
    /// 다꾸냥 스티커. 바닥에 붙어 있으니 다른 무엇보다 먼저 넣어 고양이·털실 밑에 깔리게 한다.
    /// 두 마리가 같은 판에 붙여서 러너들과 따로 넣는다.
    /// </summary>
    public static void AddDaku(List<RunnerFrame> frames, DakuBoard board, double originX, double floorY)
    {
        if (board.Stickers.Count == 0) return;
        var sprite = SpriteRegistry.Get("cat");
        foreach (var k in board.Stickers)
            frames.Add(new RunnerFrame(sprite, DakuSkin.BoxFor(k, originX, floorY), default, default, RunnerSkin.Daku,
                Layer: FrameLayer.DakuSticker, Seconds: board.Time, Sticker: k));
    }

    /// <summary>
    /// 포탈 스킨: 포탈 뒤 부분 → 몸 → 포탈 앞 부분(구슬 포함) 순서로 넣는다. 몸이 포탈에 걸쳐 있으면 몸을 두 번 넣는다.
    /// 입구 쪽은 포탈 선 뒤만, 출구 쪽은 같은 몸을 출구로 옮겨서 포탈 선 앞만 남긴다.
    /// 그래서 들어간 만큼이 그대로 나온 만큼이 된다.
    /// </summary>
    private static void AddPortals(List<RunnerFrame> frames, RunnerInstance r, double originX, double floorY, Rect box,
        RunnerPose pose, Color color, double seconds, bool lightBackground)
    {
        var state = r.Portal;
        if (!state.Active)
        {
            frames.Add(new RunnerFrame(r.Sprite, box, pose, color, RunnerSkin.Portal, lightBackground));
            return;
        }

        // 몸이 걸쳐 있으면 두 포탈 모두 환해진다.
        var transit = PortalSkin.Transit(state, r.State, box.Width);
        var single = PortalSkin.SingleTransit(state, r.State, box.Width);
        bool passing = transit is not null || single is not null;

        // 프레임마다 그리는 곳이라 배열을 만들지 않고 지역 변수 두 개로 둔다.
        var entryPortal = PortalSkin.PortalBox(state.At[0] - originX, floorY, r.Height);
        var exitPortal = PortalSkin.PortalBox(state.At[1] - originX, floorY, r.Height);
        AddPortalLayer(FrameLayer.PortalBack, 0, entryPortal);
        AddPortalLayer(FrameLayer.PortalBack, 1, exitPortal);

        if (transit is { } t)
        {
            var (entry, exit, dir) = t;
            // 지금 몸은 옮겨지기 전이면 입구 쪽, 뒤면 출구 쪽에 있다. 반대쪽 몸은 두 포탈 거리만큼 옮긴 자리다.
            bool atExit = state.Entered;
            var entryBox = atExit ? box.Translate(new Vector(entry - exit, 0)) : box;
            var exitBox = atExit ? box : box.Translate(new Vector(exit - entry, 0));
            frames.Add(new RunnerFrame(r.Sprite, entryBox, pose, color, RunnerSkin.Portal, lightBackground,
                Cut: (entry - originX - entryBox.X) / entryBox.Width, Keep: -dir));
            frames.Add(new RunnerFrame(r.Sprite, exitBox, pose, color, RunnerSkin.Portal, lightBackground,
                Cut: (exit - originX - exitBox.X) / exitBox.Width, Keep: dir));
        }
        else if (single is { } one)
        {
            // 포탈 하나 연출: 들어갈 땐 포탈 선 뒤만, 다 들어간 뒤엔 몸을 뒤로 물려 포탈 선 앞만 남긴다.
            var (line, dir, lag, emerging) = one;
            var bodyBox = box.Translate(new Vector(-dir * lag, 0));
            frames.Add(new RunnerFrame(r.Sprite, bodyBox, pose, color, RunnerSkin.Portal, lightBackground,
                Cut: (line - originX - bodyBox.X) / bodyBox.Width, Keep: emerging ? dir : -dir));
        }
        else
        {
            frames.Add(new RunnerFrame(r.Sprite, box, pose, color, RunnerSkin.Portal, lightBackground));
        }

        // 구슬은 고양이 위로 날아가야 하니 앞 부분에서 함께 그린다.
        AddPortalLayer(FrameLayer.PortalFront, 0, entryPortal);
        AddPortalLayer(FrameLayer.PortalFront, 1, exitPortal);

        void AddPortalLayer(FrameLayer layer, int i, Rect portal) =>
            frames.Add(new RunnerFrame(r.Sprite, portal, pose, color, RunnerSkin.Portal, lightBackground,
                Layer: layer, Seconds: seconds, Portal: state, PortalIndex: i,
                ShotDx: (state.FromX[i] - state.At[i]) / portal.Height, Passing: passing));
    }

    /// <summary>
    /// 줄줄이 스킨: 새끼들을 맨 끝부터 엄마 쪽으로 넣는다(엄마 가까운 새끼가 위에 오게). 새끼는 엄마가 지나온 길 위에 놓여서
    /// 벽에서 엄마가 돌아서면 새끼들도 그 자리까지 가서 돌아선다. 같은 스프라이트라 닥스훈트면 강아지들이 따라온다.
    /// </summary>
    private static void AddKittens(List<RunnerFrame> frames, RunnerInstance r, double originX, double floorY, Rect box,
        RunnerPose pose, Color color, double seconds)
    {
        var kitten = r.Sprite.Measure(r.Height * KittenSkin.Scale);
        var state = r.Kittens;
        KittenSkin.Advance(state, seconds, r.Usage, r.Odometer, box.Width, kitten.Width);
        for (int i = KittenSkin.MaxKittens - 1; i >= 0; i--)
        {
            double presence = state.Presence[i];
            if (presence <= 0.01) continue;
            if (r.Behind(KittenSkin.Distance(i, presence, box.Width, kitten.Width)) is not { } s) continue;
            // 지나온 길은 엄마 몸 왼쪽 끝 자리라, 몸 가운데끼리 맞춘다.
            double centerX = s.X + box.Width / 2 - originX;
            double lift = KittenSkin.Hop(state, i, r.Usage) * kitten.Height;
            var kitBox = new Rect(centerX - kitten.Width / 2, floorY - kitten.Height - lift, kitten.Width, kitten.Height);
            frames.Add(new RunnerFrame(r.Sprite, kitBox, new RunnerPose(s.Direction, state.Phase[i], pose.Intensity),
                KittenSkin.ColorFor(color, i), Opacity: Math.Min(1, presence * 1.4)));
        }
    }

    /// <summary>
    /// 플래시 스킨: 불꽃 줄기 → 잔상(꼬리 끝부터 몸 쪽으로) 순서로 넣는다. 잔상은 지나온 길을 따라 놓여서
    /// 벽에서 돌아서면 꼬리도 그 길을 따라 꺾인다.
    /// </summary>
    private static void AddFlashTrail(List<RunnerFrame> frames, RunnerInstance r, double originX, Rect box, RunnerPose pose,
        Color color, double seconds)
    {
        double usage = r.Usage;
        if (FlashSkin.Strength(usage) <= 0) return;

        frames.Add(new RunnerFrame(r.Sprite, box, pose, color, RunnerSkin.Flash,
            Layer: FrameLayer.FlashWisps, Usage: usage, Seconds: seconds, Phase: r.EffectPhase));

        double tail = FlashSkin.TailLength(box.Width, usage);
        for (int i = FlashSkin.AfterimageCount; i >= 1; i--)
        {
            double q = i / (double)FlashSkin.AfterimageCount;
            if (r.Behind(tail * q) is not { } s) continue;
            var ghostBox = new Rect(s.X - originX, box.Y, box.Width, box.Height);
            var ghostPose = new RunnerPose(s.Direction, s.GaitPhase, pose.Intensity);
            frames.Add(new RunnerFrame(r.Sprite, ghostBox, ghostPose, FlashSkin.TrailColor(q, color), RunnerSkin.Flash,
                Layer: FrameLayer.Afterimage, Opacity: FlashSkin.AfterimageOpacity(i, usage)));
        }
    }

    private static Rect CutClip(Rect box, double cut, int keep)
    {
        double line = box.X + box.Width * cut, far = box.Width * 2 + box.Height * 2;
        return keep > 0
            ? new Rect(line, box.Y - far, far, box.Height + far * 2)
            : new Rect(line - far, box.Y - far, far, box.Height + far * 2);
    }

    /// <summary>
    /// 그릴 것들을 dx만큼 왼쪽으로 옮긴다. originX만 바꿔 다시 만든 것과 같다(Box와 OriginX만 originX를 쓰고, 입자들은 Box 기준이다).
    /// 모든 모니터 모드에서 한 번 만든 그림을 모니터마다 제 자리로 옮겨 보여 줄 때 쓴다.
    /// 다시 만들지 않는 건, AddRunner가 만들면서 스킨 상태(글리치·서리·네온·새끼)를 진행시켜서 한 프레임에 한 번만 불러야 하기 때문이다.
    /// </summary>
    public static List<RunnerFrame> Shift(IReadOnlyList<RunnerFrame> frames, double dx) =>
        frames.Select(f => f with { Box = new Rect(f.Box.X - dx, f.Box.Y, f.Box.Width, f.Box.Height), OriginX = f.OriginX + dx }).ToList();

    public static void Draw(DrawingContext ctx, IReadOnlyList<RunnerFrame> frames, double scaling)
    {
        foreach (var f in frames)
        {
            switch (f.Layer)
            {
                case FrameLayer.Afterimage:
                    f.Sprite.DrawSilhouette(ctx, f.Box, f.Pose, f.Color, f.Opacity, scaling);
                    break;
                case FrameLayer.FlashWisps:
                    FlashSkin.DrawWisps(ctx, f.Box, f.Pose.Facing, f.Usage, f.Seconds, f.Phase, f.Color, scaling);
                    break;
                case FrameLayer.IceFrost:
                    IceSkin.DrawFrost(ctx, f.Frost!, f.OriginX, f.Box.Bottom, f.Box.Height, f.LightBackground, f.Seconds, scaling);
                    break;
                case FrameLayer.PortalBack:
                    PortalSkin.DrawBack(ctx, f.Box, f.Portal!, f.PortalIndex, f.Passing, f.Seconds, scaling);
                    break;
                case FrameLayer.PortalFront:
                    PortalSkin.DrawFront(ctx, f.Box, f.Portal!, f.PortalIndex, f.ShotDx, f.Passing, f.Seconds, scaling);
                    break;
                case FrameLayer.Body when !double.IsNaN(f.Cut):
                    // 포탈에 걸친 몸. 남길 쪽만 보이게 자른다. 위아래는 넉넉히 둬서 잘리지 않게.
                    using (ctx.PushClip(CutClip(f.Box, f.Cut, f.Keep)))
                        f.Sprite.Draw(ctx, f.Box, f.Pose, f.Color, scaling, f.Skin, f.LightBackground);
                    break;
                case FrameLayer.YarnBack:
                    YarnSkin.DrawBack(ctx, f.Box, f.Yarn!, f.LightBackground, scaling);
                    break;
                case FrameLayer.YarnFront:
                    YarnSkin.DrawFront(ctx, f.Box, f.Yarn!, f.Seconds, f.LightBackground, scaling);
                    break;
                case FrameLayer.DakuSticker:
                    DakuSkin.DrawSticker(ctx, f.Box, f.Sticker!, f.Seconds, scaling);
                    break;
                case FrameLayer.AngelDevilBits:
                    AngelDevilSkin.DrawBits(ctx, f.Box, f.Pose.Facing, f.AngelDevil!);
                    break;
                case FrameLayer.ChristmasBack:
                    ChristmasSkin.DrawBits(ctx, f.Box, f.Christmas!, front: false);
                    break;
                case FrameLayer.ChristmasFront:
                    ChristmasSkin.DrawBits(ctx, f.Box, f.Christmas!, front: true);
                    break;
                case FrameLayer.SledFlecks:
                    ChristmasSkin.DrawSledFlecks(ctx, f.Box, f.Sled!);
                    break;
                case FrameLayer.SledLoad:
                    ChristmasSkin.DrawSledLoad(ctx, f.Box, f.Pose.Facing, f.Sled!, f.Christmas!);
                    break;
                case FrameLayer.SledRider:
                {
                    // 썰매 몸통 윗선(앉은 자리보다 4칸 위)까지만 보인다. 위로는 모자가 잘리지 않게 넉넉히 둔다.
                    var b = f.Box;
                    double cut = b.Bottom - 4 * b.Height / AngelDevilSkin.CatHeight;
                    using (ctx.PushClip(new Rect(b.X - b.Width, b.Y - b.Height * 2, b.Width * 3, cut - (b.Y - b.Height * 2))))
                        f.Sprite.DrawChristmas(ctx, b, f.Pose, f.Color, scaling, f.Skin, f.Christmas!);
                    break;
                }
                case FrameLayer.SledBody:
                    ChristmasSkin.DrawSled(ctx, f.Box, f.Pose.Facing, f.Box.TopLeft + f.Aim * f.Box.Height);
                    break;
                case FrameLayer.SledSnowBack:
                case FrameLayer.SledSnowFront:
                    ChristmasSkin.DrawSledSnow(ctx, f.Box, f.Sled!, front: f.Layer == FrameLayer.SledSnowFront, f.LightBackground);
                    break;
                case FrameLayer.Body when f.Christmas is { } christmas:
                    f.Sprite.DrawChristmas(ctx, f.Box, f.Pose, f.Color, scaling, f.Skin, christmas);
                    break;
                case FrameLayer.Body when f.Skin == RunnerSkin.AngelDevil && f.AngelDevil is { } angelDevil:
                    f.Sprite.DrawAngelDevil(ctx, f.Box, f.Pose, scaling, angelDevil, f.Usage);
                    break;
                case FrameLayer.Body when f.Skin == RunnerSkin.Neon:
                    f.Sprite.DrawNeon(ctx, f.Box, f.Pose, f.Color, scaling, f.Opacity, f.Usage);
                    break;
                case FrameLayer.Body when f.Skin == RunnerSkin.Glitch:
                    f.Sprite.DrawGlitch(ctx, f.Box, f.Pose, f.Color, scaling, f.Glitch);
                    break;
                case FrameLayer.Body when f.Opacity < 1:
                    // 합류하거나 처지는 중인 새끼
                    using (ctx.PushOpacity(f.Opacity)) f.Sprite.Draw(ctx, f.Box, f.Pose, f.Color, scaling, f.Skin, f.LightBackground);
                    break;
                default:
                    f.Sprite.Draw(ctx, f.Box, f.Pose, f.Color, scaling, f.Skin, f.LightBackground);
                    break;
            }
        }
    }
}
