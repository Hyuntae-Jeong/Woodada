using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using System.Globalization;
using Woodada.Core;
using Woodada.Notices;
using Woodada.Platform;
using Woodada.Rewards;
using Woodada.Settings;
using Woodada.Sprites;
using Woodada.Stats;

namespace Woodada.UI;

/// <summary>
/// 맨 위: 가진 생선 · 다음 생선까지 진행 막대.
/// 고양이 — CPU·메모리 고양이 카드(표시 · 미리보기 · 크기)와 색 칸 20개(기본 10 + 나만의 색 10).
/// 옷장 — 러너 모음. 기록 — 달린 거리. 일반 — 모니터 · 전체 화면 · 메뉴 막대 생선 수 · 언어, 카드 아래 버전·의견 보내기.
/// 냥뽑기 — 생선으로 스페셜 스킨 뽑기(꽝 있음). 뽑은 스킨은 고양이 탭 맨 아래 스킨 줄에서 입힌다.
/// 한정 판매 — 기간 한정 스킨(산타냥·루돌프냥)을 생선으로 산다. 판매 기간에만 탭이 보인다. 둘 다 입히면 썰매를 탄다.
/// 공지 — 홈페이지 docs/notices.json에서 받은 소식(NoticeBoard)과 의견 보내기.
/// 개발용 빌드는 아직 공개하지 않은 스킨까지 보이고, 뽑기 탭에 개발용 도구가 붙는다.
/// 바꾸는 즉시 오버레이에 반영하고 저장한다.
/// </summary>
internal sealed class SettingsWindow : Window
{
    public enum Page { Cats, Closet, Profile, General, Gacha, Limited, Notices }

    private readonly IPlatform _platform = PlatformServices.Current;
    private readonly SettingsStore _store;
    private readonly StatsStore _stats;
    private readonly RewardStore _rewards;
    private readonly MetricSampler _sampler;
    private AppSettings _working;
    private string _selectedId = "cpu";
    private bool _loading;
    private long _lastFish = -1;

    private readonly WalletHeader _header = new();
    private readonly Dictionary<Page, (NavPill Pill, Control View)> _pages = new();
    private readonly Panel _content = new();
    /// <summary>창 내용 전체. 새 스킨 등장 연출(SkinReveal)을 그 위에 덮는다.</summary>
    private readonly Panel _shell = new();
    private SkinReveal? _reveal;
    private Page _page = Page.Cats;
    private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromSeconds(1) };
    // 옷장의 출시 예정 칸에 마우스를 올렸을 때 제자리 달리기를 보여 주는 타이머.
    private readonly DispatcherTimer _teaserTimer = new() { Interval = TimeSpan.FromMilliseconds(110) };
    private Action? _teaserStep;

    // 고양이 탭
    private readonly StackPanel _cards = new() { Orientation = Orientation.Horizontal };
    private readonly List<RunnerCard> _runnerCards = new();
    private readonly List<(PresetColor Color, ShopTile Tile)> _presetTiles = new();
    private readonly List<ShopTile> _customTiles = new();
    private readonly TextBlock _catsHint = new();
    private readonly StackPanel _trialButtons = new() { Orientation = Orientation.Horizontal, Spacing = 4 };
    private readonly GameButton _trialBuy = new("", primary: true);
    private readonly GameButton _trialCancel = new(Loc.T("그만", "Stop"));
    private Trial? _trial;

    /// <summary>
    /// 사기 전에 입어 보는 팔레트 색. 나만의 색 칸은 색 고르기 창에서 고양이를 보며 고르고 바로 사니 여기에 오지 않는다.
    /// </summary>
    private sealed record Trial(PresetColor Preset)
    {
        public string Hex => Preset.Hex;
        public int Price => Preset.Price;
    }

    // 고양이 탭: 스페셜 스킨 줄
    private readonly List<(RunnerSkin Skin, ShopTile Tile)> _skinTiles = new();
    // 스킨 칸 고양이가 제자리 달리기를 하도록 다시 그리는 타이머. 고양이 탭을 볼 때만 일한다.
    private readonly DispatcherTimer _skinTimer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly GameButton _gotoGacha = new(Loc.T("냥뽑기로 가기", "Go to Gacha")) { IsVisible = false, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly GameButton _gotoLimited = new(Loc.T("한정 판매로 가기", "Go to the sale")) { IsVisible = false, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };

    // 냥뽑기 탭
    private readonly GachaStage _stage = new() { Height = 210 };
    private readonly Grid _pullRow = new() { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
    private readonly TextBlock _pullTitle = new();
    private readonly TextBlock _pullSub = new();
    private readonly PriceLabel _gachaPrice = new() { Price = RewardCatalog.GachaPrice };
    private readonly GameButton _pull = new(Loc.T("한 번 뽑기", "Pull once"), primary: true) { MinWidth = 96 };
    private readonly Grid _resultRow = new() { ColumnDefinitions = new ColumnDefinitions("*,Auto"), IsVisible = false };
    private readonly TextBlock _resultName = new();
    private readonly TextBlock _resultStars = new();
    private readonly TextBlock _resultDesc = new();
    private readonly GameButton _again = new(Loc.T("한 번 더", "Again"), primary: true);
    private readonly TextBlock _dexCount = new();
    private readonly List<DexSlot> _dexSlots = new();
    private readonly ComboBox _devPick = new() { MinWidth = 110 };
    private List<RunnerSkin?> _devPickSkins = new();
    private readonly CheckBox _devFree = new() { Content = Loc.T("생선 안 쓰고 뽑기", "Pull without fish") };
    /// <summary>방금 뽑아 연출 중이거나 결과를 보여 주는 스킨. None이면 꽝이다.</summary>
    private RunnerSkin _pulled;
    /// <summary>뽑기 직전의 꽝 연속 횟수. 연출 중에는 이 값을 보여 줘야 결과가 미리 새지 않는다.</summary>
    private int _streakBeforePull;
    /// <summary>방금 꽝으로 돌려받은 생선.</summary>
    private int _pullRefund;
    /// <summary>
    /// 생선 띠에 아직 더하지 않은 돌려받은 생선. 저장은 뽑자마자 하지만, 띠의 "+n"은 무대에서 생선이 날아간 뒤에 보여 준다.
    /// 먼저 늘면 무대보다 먼저 꽝인 걸 알려 버린다.
    /// </summary>
    private int _heldRefund;
    private readonly Border _resultBadge = new()
    {
        CornerRadius = new CornerRadius(9), Padding = new Thickness(7, 1), VerticalAlignment = VerticalAlignment.Center,
    };
    private readonly TextBlock _resultBadgeText = new() { FontSize = 10.5, FontWeight = FontWeight.Bold, Foreground = GameArt.Brush(Colors.White) };
    private static readonly Color MissBadge = Color.FromRgb(0x8A, 0x93, 0xA1);

    // 한정 판매 탭
    private readonly SledStage _sledStage = new() { Height = 200 };
    private readonly List<LimitedOffer> _offers = new();
    private readonly TextBlock _sledNote = new();
    private readonly GameButton _sledButton = new(Loc.T("썰매 태우기", "Ride the sled"), primary: true) { MinWidth = 96 };

    /// <summary>한정 스킨 한 마리를 파는 카드와, 상태에 따라 바꾸는 부분.</summary>
    private sealed record LimitedOffer(SkinInfo Info, ProfileStage Stage, PriceLabel Price, GameButton Buy, TextBlock Status, TextBlock Bonus);

    // 옷장 탭
    private readonly WrapPanel _runnerTiles = new() { Orientation = Orientation.Horizontal };
    private readonly TextBlock _closetHint = new();

    // 기록 탭
    private readonly TextBlock _todayHeadline = new();
    private readonly TextBlock _todayCompare = new();
    private readonly Grid _runnerStats = new();
    private readonly Dictionary<string, (TextBlock Today, TextBlock Total)> _runnerStatLabels = new();
    private readonly TextBlock _totalLine = new();
    private readonly TextBlock _totalCompare = new();
    private readonly TextBlock _fishLine = new();
    private readonly TextBlock _pitchNote = new();

    // 일반 탭
    private readonly ComboBox _monitor = new();
    private List<ScreenCatalog.MonitorItem> _monitorItems = new();
    private readonly CheckBox _hideFullScreen = new();
    private readonly CheckBox _hideFromCapture = new();
    private readonly CheckBox _menuBarFish = new();
    private readonly ComboBox _language = new() { Width = 200 };

    // 공지 탭
    private readonly StackPanel _noticeList = new() { Spacing = 10 };
    /// <summary>펼쳐 둔 공지. 새 공지가 와서 목록을 다시 만들어도 읽던 글이 접히지 않게 기억한다.</summary>
    private readonly HashSet<string> _openNotices = new();

    /// <summary>언어 고르기 목록. 각 언어는 제 말로 적어야 못 읽는 언어로 바뀌었을 때도 돌아올 수 있다.</summary>
    private static readonly (AppLanguage Language, string Label)[] Languages =
    {
        (AppLanguage.English, "English"),
        (AppLanguage.Korean, "한국어"),
    };

    public SettingsWindow(SettingsStore store, StatsStore stats, RewardStore rewards, MetricSampler sampler)
    {
        _store = store;
        _stats = stats;
        _rewards = rewards;
        _sampler = sampler;
        _working = store.Current.Clone();
        _selectedId = _working.Runners.FirstOrDefault()?.Id ?? "cpu";

        Title = AppInfo.IsDev ? Loc.T("Woodada (개발용)", "Woodada (Dev)") : "Woodada";
        Icon = AppIcon.Window;
        Width = 700;
        // 고양이 탭 맨 아래 스페셜 스킨 줄까지 들어가는 높이.
        Height = 804;
        CanResize = false;
        CanMinimize = false;
        CanMaximize = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = GameArt.Brush(GameArt.Background);
        Foreground = GameArt.Brush(GameArt.Text);
        FontSize = GameArt.FontBody;

        BuildLayout();
        LoadAll();
        RefreshWallet();
        ShowPage(Page.Cats);
        // 크기는 창이 뜬 뒤에야 제대로 잴 수 있다(뜨기 전에는 글꼴·템플릿이 덜 붙어 작게 나온다).
        Opened += (_, _) =>
        {
            FitHeightToPages();
            MaybeShowReveal();
        };

        // 표시 여부를 다른 곳에서 바꿔도 열려 있는 설정 창이 따라가게 한다.
        _store.Changed += OnStoreChanged;
        _rewards.Changed += OnRewardsChanged;
        // 창이 열려 있는 동안 고양이가 달리는 만큼 생선과 기록이 올라가게 한다.
        _tick.Tick += (_, _) =>
        {
            RefreshWallet();
            if (_page == Page.Profile) RefreshProfile();
        };
        _tick.Start();
        // 공지는 창을 열 때 홈페이지에서 다시 받는다. 받기 전에는 남겨 둔 공지를 보여 주고, 새 글이 오면 점·목록을 고친다.
        NoticeBoard.Changed += OnNoticesChanged;
        _ = NoticeBoard.RefreshAsync();
        _teaserTimer.Tick += (_, _) => _teaserStep?.Invoke();
        _skinTimer.Tick += (_, _) => AnimateSkinTiles();
        _skinTimer.Start();
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Close();
        };
        Closed += (_, _) =>
        {
            _store.Changed -= OnStoreChanged;
            _rewards.Changed -= OnRewardsChanged;
            NoticeBoard.Changed -= OnNoticesChanged;
            _tick.Stop();
            _teaserTimer.Stop();
            _skinTimer.Stop();
        };
    }

    public void ShowPage(Page page)
    {
        if (page != Page.Cats) EndTrial();
        _page = page;
        foreach (var (p, (pill, view)) in _pages)
        {
            pill.Selected = p == page;
            view.IsVisible = p == page;
        }
        RefreshNewDot();
        if (page == Page.Profile)
        {
            BuildRunnerStatRows();
            RefreshProfile();
        }
        if (page == Page.Closet) RefreshCloset();
        if (page == Page.Notices) OpenNotices();
        if (page == Page.Limited)
        {
            _rewards.MarkLimitedTabOpened();
            RefreshLimited();
        }
        if (page != Page.Gacha && _heldRefund > 0)
        {
            // 연출 도중 다른 탭으로 가면 무대가 멈춘다. 돌려받은 생선을 띠에 바로 더해서 다른 탭의 생선 수와 맞춘다.
            _heldRefund = 0;
            RefreshWallet();
        }
        if (page == Page.Gacha)
        {
            _rewards.MarkGachaTabOpened();
            // 다시 들어오면 지난 결과 대신 뽑기 전 화면부터(다 모았으면 "도감 완성!"). 연출 중이면 그대로 둔다.
            if (!_stage.IsPlaying)
            {
                _stage.ShowIdle();
                _pullRow.IsVisible = true;
                _resultRow.IsVisible = false;
            }
            RefreshGacha();
        }
    }

    /// <summary>
    /// 새 스킨이 나온 뒤 창을 처음 열면 그 스킨의 등장 연출을 창 전체에 덮어 한 번 보여 준다.
    /// 어느 스킨에 연출이 있는지는 SkinReveals, 언제 보여 줄지는 RewardStore.PendingReveal(NEW 규칙)이 정한다.
    /// 버튼이 나오기 시작하면 본 것으로 적는다. 그 전에 창을 닫으면 다음에 열 때 다시 나온다.
    /// </summary>
    private void MaybeShowReveal()
    {
        if (_rewards.PendingReveal(SkinReveals.Has) is { } skin) ShowReveal(skin, remember: true);
    }

    private void ShowReveal(RunnerSkin skin, bool remember)
    {
        if (_reveal is not null || SkinReveals.Create(skin) is not { } reveal) return;
        reveal.Fish = _rewards.Fish;
        // 연출을 같이 쓰는 스킨(산타냥·루돌프냥)은 한 번 보면 모두 본 것으로 적는다.
        if (remember)
            reveal.CtaShown += () =>
            {
                foreach (var s in SkinReveals.SharedWith(skin)) _rewards.MarkRevealShown(s);
            };
        // 한정 스킨은 냥뽑기가 아니라 한정 판매 탭에서 산다.
        var shop = RewardCatalog.FindSkin(skin)?.Limited == true ? Page.Limited : Page.Gacha;
        reveal.GoToShop += () => ShowPage(shop);
        reveal.Gone += () =>
        {
            _shell.Children.Remove(reveal);
            _reveal = null;
        };
        _reveal = reveal;
        _shell.Children.Add(reveal);
    }

    /// <summary>
    /// 냥뽑기 탭의 빨간 점: 아직 없는 새 스킨이 생긴 뒤로 탭을 열지 않았으면 켠다.
    /// 공지 탭의 빨간 점: 아직 읽지 않은 공지가 있으면 켠다.
    /// </summary>
    private void RefreshNewDot()
    {
        if (_pages.TryGetValue(Page.Gacha, out var gacha)) gacha.Pill.Dot = _rewards.HasUnopenedNewSkin;
        if (_pages.TryGetValue(Page.Limited, out var limited)) limited.Pill.Dot = _rewards.HasUnopenedLimitedSale;
        if (_pages.TryGetValue(Page.Notices, out var notices)) notices.Pill.Dot = NoticeBoard.Current.Any(n => !_working.ReadNotices.Contains(n.Id));
    }

    /// <summary>생선이 어떻게 모이는지(FishMeter). 맨 위 생선 줄의 "?"에서 연다.</summary>
    private void ShowFishHelp() => _ = Dialogs.ShowInfoAsync(this, Loc.T("생선은 이렇게 모여요", "How fish add up"),
        new[]
        {
            Loc.T("고양이가 빨리 달릴수록 생선이 빨리 쌓여요. CPU·메모리를 많이 쓸수록 빨리 달려요.",
                "The faster the cats run, the faster fish add up. They run faster when CPU and memory are busy."),
            Loc.T("고양이가 한 마리만 떠 있어도 CPU 고양이와 메모리 고양이 몫이 함께 쌓여요.",
                "Even with one cat on screen, you get fish for both the CPU cat and the memory cat."),
            Loc.T("고양이 크기는 상관없어요. 작아도 커도 똑같이 쌓여요.",
                "Cat size doesn't matter. Small or big, you get the same fish."),
        },
        Loc.T("두 마리를 모두 숨기거나 전체 화면 앱 때문에 숨어 있으면 쌓이지 않아요.",
            "No fish while both cats are hidden, or while they hide for a full-screen app."));

    private RunnerConfig? Selected => _working.Runners.FirstOrDefault(r => r.Id == _selectedId) ?? _working.Runners.FirstOrDefault();

    // ───────────────────────── 레이아웃 ─────────────────────────

    private void BuildLayout()
    {
        var root = new Grid { RowDefinitions = new RowDefinitions("72,Auto,*,Auto") };
        _shell.Children.Add(root);
        Content = _shell;

        root.Children.Add(_header);
        _header.HelpRequested += (_, _) => ShowFishHelp();

        var nav = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 10, 12, 4) };
        Grid.SetRow(nav, 1);
        root.Children.Add(nav);

        _content.Margin = new Thickness(12, 4, 12, 0);
        Grid.SetRow(_content, 2);
        root.Children.Add(_content);

        AddPage(nav, Page.Cats, Loc.T("고양이", "Cats"), BuildCatsPage());
        AddPage(nav, Page.Closet, Loc.T("옷장", "Closet"), BuildClosetPage());
        AddPage(nav, Page.Profile, Loc.T("기록", "Stats"), Scrollable(BuildProfilePage()));
        AddPage(nav, Page.General, Loc.T("일반", "General"), Scrollable(BuildGeneralPage()));
        AddPage(nav, Page.Gacha, Loc.T("냥뽑기", "Cat Gacha"), Scrollable(BuildGachaPage()));
        // 한정 판매 탭은 파는 동안에만 보인다. 판매가 끝나도 산 스킨은 고양이 탭 스킨 줄에 그대로 남는다.
        if (RewardCatalog.LimitedSaleOpen(DateTime.Now)) AddPage(nav, Page.Limited, Loc.T("한정 판매", "Limited"), Scrollable(BuildLimitedPage()));
        AddPage(nav, Page.Notices, Loc.T("공지", "News"), BuildNoticesPage());
        // 한정 판매 탭까지 일곱 개면 기본 너비(96)로는 창 폭(676)을 넘어 오른쪽 탭이 잘린다. 다 들어가게 줄인다.
        double pillWidth = Math.Min(96, Math.Floor((Width - 24) / nav.Children.Count - 6));
        foreach (var pill in nav.Children) pill.Width = pillWidth;

        var close = new GameButton(Loc.T("닫기", "Close")) { MinWidth = 80, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(12, 6, 12, 12) };
        close.Click += (_, _) => Close();
        Grid.SetRow(close, 3);
        root.Children.Add(close);
    }

    /// <summary>
    /// 가장 긴 탭이 다 들어가게 창 높이를 늘린다. 화면에 들어가면 기본 높이(804)보다 줄이지는 않는다. 탭을 옮겨 다녀도 창 크기는 그대로다.
    /// 스킨이 늘어 도감이 한 줄 더 생기면(개발용 빌드는 모든 스킨이 보여서 먼저 늘어난다) 아래 칸·개발용 도구가 잘리지 않게.
    /// 창이 놓인 모니터의 작업 영역보다 커지지 않게 하고(1080p에 배율 125%면 기본 높이도 넘친다), 바뀐 만큼 옮겨 가운데를 지킨다.
    /// 그래서 다 못 들어간 탭은 안에서 내려 본다(Scrollable).
    /// 공지 탭은 재지 않는다. 글이 길면 탭 안에서 내려 읽으니, 공지 때문에 창이 커지지 않게.
    /// </summary>
    private void FitHeightToPages()
    {
        // 탭마다 따로 잰다. 숨은 탭은 크기가 0으로 재지니 잠깐 보이게 하고, 같은 폭에서 높이 제한 없이 잰다.
        double tallest = 0, width = _content.Bounds.Width;
        foreach (var (page, (_, view)) in _pages)
        {
            if (page == Page.Notices) continue;
            view.IsVisible = true;
            view.InvalidateMeasure();
            view.Measure(new Size(width, double.PositiveInfinity));
            tallest = Math.Max(tallest, view.DesiredSize.Height);
            view.IsVisible = page == _page;
        }
        _content.InvalidateMeasure();

        // 탭 자리(_content)만 늘리면 되니, 지금 창 높이에 모자란 만큼만 더한다.
        double before = ClientSize.Height, height = Math.Max(before, Math.Ceiling(before + tallest - _content.Bounds.Height));
        var screen = Screens.ScreenFromWindow(this) ?? Screens.Primary;
        double scaling = screen?.Scaling ?? 1;
        // 작업 영역에서 제목 줄·창 테두리 몫을 뺀다.
        if (screen is not null) height = Math.Min(height, screen.WorkingArea.Height / scaling - (FrameSize?.Height ?? before + 40) + before);
        if (Math.Abs(height - before) <= 0.5) return;
        Height = height;
        if (screen is not null)
        {
            int up = (int)Math.Round((height - before) * scaling / 2);
            Position = new PixelPoint(Position.X, Math.Max(screen.WorkingArea.Y, Position.Y - up));
        }
    }

    private void AddPage(StackPanel nav, Page page, string title, Control view)
    {
        var pill = new NavPill(title);
        pill.Click += (_, _) => ShowPage(page);
        nav.Children.Add(pill);
        view.IsVisible = false;
        _content.Children.Add(view);
        _pages[page] = (pill, view);
    }

    private static TextBlock Label(string text, double size, Color color, FontWeight weight = FontWeight.Normal) => new()
    {
        Text = text, FontSize = size, Foreground = GameArt.Brush(color), FontWeight = weight,
    };

    private static Control SectionHeader(string title, string note)
    {
        var t = Label(title, GameArt.FontSection, GameArt.Text, FontWeight.Bold);
        t.Margin = new Thickness(0, 12, 8, 4);
        t.VerticalAlignment = VerticalAlignment.Bottom;
        var n = Label(note, GameArt.FontBody, GameArt.SubText);
        n.Margin = new Thickness(0, 0, 0, 5);
        n.VerticalAlignment = VerticalAlignment.Bottom;
        return new StackPanel { Orientation = Orientation.Horizontal, Children = { t, n } };
    }

    private static Border HintBox(TextBlock label, Control? right = null)
    {
        label.FontSize = GameArt.FontBody;
        label.Foreground = GameArt.Brush(GameArt.Text);
        label.VerticalAlignment = VerticalAlignment.Center;
        label.TextTrimming = TextTrimming.CharacterEllipsis;
        label.Margin = new Thickness(12, 0);
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { label } };
        if (right is not null)
        {
            Grid.SetColumn(right, 1);
            grid.Children.Add(right);
        }
        return new Border
        {
            Background = GameArt.Brush(GameArt.AccentSoft), Height = 40, Margin = new Thickness(0, 10, 0, 0),
            CornerRadius = new CornerRadius(6), Child = grid,
        };
    }

    /// <summary>
    /// 탭 내용이 창보다 길면(작은 화면, 큰 배율) 내려 볼 수 있게 감싼다. 다 들어가면 감싸기 전과 똑같이 보인다.
    /// 아래 안내 상자(footer)는 내용과 함께 밀려나지 않고 늘 보인다. 고양이 탭의 사기 버튼이 여기에 붙는다.
    /// </summary>
    private static Control Scrollable(Control content, Control? footer = null)
    {
        var grid = new Grid
        {
            RowDefinitions = new RowDefinitions("*,Auto"),
            VerticalAlignment = VerticalAlignment.Top,
            Children =
            {
                // 창 오른쪽 여백(12)까지 넓혀서, 스크롤 막대가 칸을 가리지 않고 반올림으로 1px 넘친 칸 테두리도 잘리지 않게 한다.
                new ScrollViewer
                {
                    Margin = new Thickness(0, 0, -12, 0),
                    Content = new Border { Padding = new Thickness(0, 0, 12, 0), Child = content },
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                },
            },
        };
        if (footer is not null)
        {
            Grid.SetRow(footer, 1);
            grid.Children.Add(footer);
        }
        return grid;
    }

    // ───────────────────────── 고양이 탭 ─────────────────────────

    private Control BuildCatsPage()
    {
        var page = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
        page.Children.Add(_cards);

        page.Children.Add(SectionHeader(Loc.T("기본 색", "Basic colors"), Loc.T("까망·하양은 처음부터 있어요. 나머지는 생선으로 열어요", "Black and White are free. Unlock the rest with fish")));
        var presets = TileRow();
        foreach (var color in RewardCatalog.Presets)
        {
            var tile = ColorTile(color.Name, color.Hex);
            tile.Price = color.Price;
            var c = color;
            tile.Click += (_, _) => OnPresetClicked(c);
            tile.PointerEntered += (_, _) => ShowHint(PresetHint(c));
            tile.PointerExited += (_, _) => ShowHint(DefaultCatsHint());
            presets.Children.Add(tile);
            _presetTiles.Add((color, tile));
        }
        page.Children.Add(presets);

        page.Children.Add(SectionHeader(Loc.T("나만의 색", "My colors"), Loc.T($"직접 고른 색을 담아요. 앞 칸부터 열리고, 10칸을 다 열면 생선 {RewardCatalog.CustomRecolorPrice}개로 색을 바꿀 수 있어요",
            $"Colors you pick yourself. Slots open in order; open all 10 to recolor them for {RewardCatalog.CustomRecolorPrice} fish")));
        var customs = TileRow();
        for (int i = 0; i < RewardCatalog.CustomSlotCount; i++)
        {
            int index = i;
            var tile = ColorTile(Loc.T($"{i + 1}번 칸", $"Slot {i + 1}"), null);
            tile.Price = RewardCatalog.CustomSlotPrice(i);
            tile.Click += (_, _) => OnCustomClicked(index, rightClick: false);
            tile.RightClick += (_, _) => OnCustomClicked(index, rightClick: true);
            tile.PointerEntered += (_, _) => ShowHint(CustomHint(index));
            tile.PointerExited += (_, _) => ShowHint(DefaultCatsHint());
            customs.Children.Add(tile);
            _customTiles.Add(tile);
        }
        page.Children.Add(customs);

        // 색 칸 아래 안내 상자. 입어 보는 중에는 오른쪽에 사기 · 그만 버튼이 붙는다.
        _trialButtons.Margin = new Thickness(0, 0, 6, 0);
        _trialButtons.VerticalAlignment = VerticalAlignment.Center;
        _trialButtons.IsVisible = false;
        _trialBuy.Click += (_, _) => BuyTrial();
        _trialCancel.Click += (_, _) => EndTrial();
        _trialButtons.Children.Add(_trialBuy);
        _trialButtons.Children.Add(_trialCancel);
        page.Children.Add(BuildSkinRow());
        _gotoGacha.Click += (_, _) => ShowPage(Page.Gacha);
        _gotoLimited.Click += (_, _) => ShowPage(Page.Limited);
        var hintButtons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Children = { _trialButtons, _gotoGacha, _gotoLimited } };
        return Scrollable(page, HintBox(_catsHint, hintButtons));
    }

    /// <summary>입어 보는 중에는 마우스를 올린 칸 설명으로 안내를 덮지 않는다.</summary>
    private void ShowHint(string text)
    {
        if (_trial is not null) return;
        _catsHint.Text = text;
        _gotoGacha.IsVisible = false;
        _gotoLimited.IsVisible = false;
    }

    // 10칸 + 사이 9칸 = 676, 창 안쪽 폭에 딱 맞는다.
    private static StackPanel TileRow() => new() { Orientation = Orientation.Horizontal, Spacing = 4 };

    private static ShopTile ColorTile(string caption, string? hex) => new()
    {
        Caption = caption,
        Width = 64,
        Height = 84,
        Art = (ctx, box, scaling) => DrawCatSwatch(ctx, box, hex, scaling),
    };

    /// <summary>칸 그림: 둥근 받침 위에 그 색 고양이. 연한 색은 받침을 어둡게 깔아야 보인다.</summary>
    private static void DrawCatSwatch(DrawingContext ctx, Rect box, string? hex, double scaling)
    {
        double d = Math.Min(box.Width, box.Height);
        var disc = new Rect(box.X + (box.Width - d) / 2, box.Y + (box.Height - d) / 2, d, d);
        if (hex is null || !ColorUtil.TryParse(hex, out var color))
        {
            // 아직 색이 없는 나만의 색 칸: 점선 원 + "+"
            var inner = disc.Deflate(d * 0.12);
            var sub = GameArt.Brush(GameArt.SubText);
            ctx.DrawEllipse(null, new Pen(sub, 1.2, new DashStyle(new double[] { 3, 2 }, 0)), inner);
            var plus = new Pen(sub, 1.6);
            var c = inner.Center;
            double arm = inner.Width * 0.2;
            ctx.DrawLine(plus, new Point(c.X - arm, c.Y), new Point(c.X + arm, c.Y));
            ctx.DrawLine(plus, new Point(c.X, c.Y - arm), new Point(c.X, c.Y + arm));
            return;
        }
        ctx.DrawEllipse(GameArt.Brush(GameArt.SwatchBackFor(color)), null, disc);
        var sprite = SpriteRegistry.Get("cat");
        var size = sprite.Measure(Math.Max(4, d * 0.5));
        var catBox = new Rect(disc.X + (d - size.Width) / 2, disc.Y + (d - size.Height) / 2 + d * 0.04, size.Width, size.Height);
        sprite.Draw(ctx, catBox, new RunnerPose(1, 0.0, 0.3), color, scaling);
    }

    private void BuildRunnerCards()
    {
        _runnerCards.Clear();
        _cards.Children.Clear();
        foreach (var r in _working.Runners)
        {
            var metric = r.Metric;
            var card = new RunnerCard(r.Id, () => _sampler.Read(metric));
            card.Picked += (_, _) => SelectRunner(card.RunnerId);
            card.VisibleToggled += (_, on) => SetEnabled(card.RunnerId, on);
            card.RunnerSizeChanged += (_, size) => EditRunner(card.RunnerId, x => x.Size = size);
            _runnerCards.Add(card);
            _cards.Children.Add(card);
        }
        if (_runnerCards.Count > 0) _runnerCards[^1].Margin = new Thickness(0);
    }

    private void SelectRunner(string id)
    {
        if (_selectedId == id) return;
        _trial = null;
        _selectedId = id;
        RefreshCards();
        RefreshShop();
        UpdateTrialBar();
        _closetHint.Text = DefaultClosetHint();
    }

    private void RefreshCards()
    {
        foreach (var card in _runnerCards)
        {
            var r = _working.Runners.FirstOrDefault(x => x.Id == card.RunnerId);
            if (r is null) continue;
            bool selected = r.Id == Selected?.Id;
            card.Bind(r, ColorName(r.Color), selected ? _trial?.Hex : null);
            card.Highlighted = selected;
        }
    }

    /// <summary>색 칸 20개의 잠김·입는 중 표시를 지금 생선 수와 선택한 고양이에 맞춘다.</summary>
    private void RefreshShop()
    {
        string? wearing = Selected?.Color;
        long fish = _rewards.Fish;
        foreach (var (color, tile) in _presetTiles)
        {
            tile.State = _rewards.Owns(color)
                ? (SameColor(color.Hex, wearing) ? TileState.Equipped : TileState.Owned)
                : (fish >= color.Price ? TileState.Buyable : TileState.TooExpensive);
            tile.Previewing = _trial?.Preset.Id == color.Id;
        }
        int opened = _rewards.CustomSlotsOpened;
        for (int i = 0; i < _customTiles.Count; i++)
        {
            var tile = _customTiles[i];
            string? hex = i < opened ? _rewards.Current.CustomColors[i] : null;
            tile.Art = (ctx, box, scaling) => DrawCatSwatch(ctx, box, hex, scaling);
            tile.State = i < opened
                ? (SameColor(hex, wearing) ? TileState.Equipped : TileState.Owned)
                : i > opened ? TileState.Unavailable
                : fish >= tile.Price ? TileState.Buyable : TileState.TooExpensive;
        }
        RefreshSkinTiles();
    }

    private static bool SameColor(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private string ColorName(string hex)
    {
        if (RewardCatalog.FindPreset(hex) is { } p) return p.Name;
        int i = _rewards.Current.CustomColors.FindIndex(c => SameColor(c, hex));
        return i >= 0 ? Loc.T($"나만의 색 {i + 1}", $"My color {i + 1}") : hex.ToUpperInvariant();
    }

    private string DefaultCatsHint() =>
        Selected is { } r
            ? Loc.T($"{RunnerName(r)}에게 입힐 색과 스킨을 골라요. 위 카드를 누르면 다른 고양이를 고를 수 있어요.", $"Pick a color and skin for the {RunnerName(r)}. Click a card above to switch cats.")
            : "";

    private string PresetHint(PresetColor c)
    {
        if (_rewards.Owns(c))
            return SameColor(c.Hex, Selected?.Color)
                ? Loc.T($"{c.Name} — 지금 입고 있어요", $"{c.Name} — wearing it now")
                : Loc.T($"{c.Name} — 눌러서 입혀요", $"{c.Name} — click to wear");
        return LockedHint(c.Name, c.Price, Loc.T("눌러서 입어 보고 살 수 있어요", "Click to try it on and buy"),
            Loc.T("입어 보기는 지금도 돼요", "you can still try it on"));
    }

    private string CustomHint(int index)
    {
        string name = Loc.T($"나만의 색 {index + 1}", $"My color {index + 1}");
        int opened = _rewards.CustomSlotsOpened;
        if (index < opened)
        {
            bool wearing = SameColor(_rewards.Current.CustomColors[index], Selected?.Color);
            if (!_rewards.CanRecolorCustomSlots)
                return wearing ? Loc.T($"{name} — 입고 있어요", $"{name} — wearing it") : Loc.T($"{name} — 눌러서 입혀요", $"{name} — click to wear");
            return wearing
                ? Loc.T($"{name} — 입고 있어요. 한 번 더 누르면 생선 {RewardCatalog.CustomRecolorPrice}개로 색을 바꿀 수 있어요", $"{name} — wearing it. Click again to change its color for {RewardCatalog.CustomRecolorPrice} fish")
                : Loc.T($"{name} — 눌러서 입혀요. 오른쪽 클릭하면 생선 {RewardCatalog.CustomRecolorPrice}개로 색을 바꿔요", $"{name} — click to wear, right-click to change its color for {RewardCatalog.CustomRecolorPrice} fish");
        }
        string price = GameArt.FormatCount(RewardCatalog.CustomSlotPrice(index));
        if (index > opened) return Loc.T($"{name} — 앞 칸을 먼저 열어야 해요 (생선 {price}개)", $"{name} — open the slot before it first ({price} fish)");
        return LockedHint(name, RewardCatalog.CustomSlotPrice(index), Loc.T("눌러서 색을 고르고 바로 살 수 있어요", "Click to pick a color and buy it"),
            Loc.T("색 골라 보기는 지금도 돼요", "you can still pick a color to see it"));
    }

    /// <param name="stillCan">생선이 모자라도 할 수 있는 일(입어 보기 등). 괄호로 덧붙인다.</param>
    private string LockedHint(string name, int price, string action, string? stillCan = null)
    {
        long fish = _rewards.Fish;
        string cost = Loc.T($"{name} — 생선 {GameArt.FormatCount(price)}개", $"{name} — {GameArt.FormatCount(price)} fish");
        string more = GameArt.FormatCount(price - fish);
        string extra = stillCan is null ? "" : $" ({stillCan})";
        return fish >= price ? $"{cost}. {action}"
            : Loc.T($"{cost}. {more}개 더 모으면 열 수 있어요{extra}", $"{cost}. {more} more to unlock{extra}");
    }

    private void OnPresetClicked(PresetColor color)
    {
        if (Selected is not { } r) return;
        if (_rewards.Owns(color))
        {
            _trial = null; // 다른 칸을 누르면 입어 보던 건 내려놓는다
            Wear(color.Hex);
            UpdateTrialBar();
            _catsHint.Text = Loc.T($"{RunnerName(r)}가 {color.Name} 색을 입었어요", $"The {RunnerName(r)} is now wearing {color.Name}");
            return;
        }
        StartTrial(new Trial(color));
    }

    private async void OnCustomClicked(int index, bool rightClick)
    {
        if (Selected is not { } r) return;
        int opened = _rewards.CustomSlotsOpened;
        if (index < opened)
        {
            EndTrial();
            string hex = _rewards.Current.CustomColors[index];
            // 입고 있는 칸을 다시 누르거나 오른쪽 클릭하면 색을 바꾼다. 10칸을 다 연 뒤에만 된다.
            if (rightClick || SameColor(hex, r.Color))
            {
                if (!_rewards.CanRecolorCustomSlots)
                {
                    _catsHint.Text = Loc.T($"나만의 색 10칸을 모두 열면 칸의 색을 바꿀 수 있어요 (지금 {opened}/{RewardCatalog.CustomSlotCount}칸)",
                        $"Open all 10 of My colors to recolor slots (now {opened}/{RewardCatalog.CustomSlotCount})");
                    return;
                }
                if (await PickColorAsync(hex, index, recolor: true, RewardCatalog.CustomRecolorPrice) is not { } picked || SameColor(picked, hex)) return;
                if (!_rewards.TryRecolorCustomSlot(index, picked))
                {
                    _catsHint.Text = CustomHint(index);
                    return;
                }
                Recolor(hex, picked);
                _catsHint.Text = Loc.T($"나만의 색 {index + 1}번 칸 색을 바꿨어요", $"Changed the color of My color slot {index + 1}");
                return;
            }
            Wear(hex);
            _catsHint.Text = Loc.T($"{RunnerName(r)}가 나만의 색 {index + 1}을 입었어요", $"The {RunnerName(r)} is now wearing My color {index + 1}");
            return;
        }
        if (rightClick) return;
        if (index > opened)
        {
            EndTrial();
            _catsHint.Text = CustomHint(index);
            return;
        }
        // 색 고르기 창에서 고양이에 입혀 보며 고르고, "생선 N개로 사기"를 누르면 바로 산다. 취소하면 아무것도 바뀌지 않는다.
        EndTrial();
        int price = RewardCatalog.CustomSlotPrice(index);
        if (await PickColorAsync(r.Color, index, recolor: false, price) is not { } chosen) return;
        if (!_rewards.TryBuyCustomSlot(chosen))
        {
            _catsHint.Text = CustomHint(index);
            return;
        }
        Wear(chosen);
        _catsHint.Text = Loc.T($"나만의 색 {index + 1}번 칸을 열었어요! {RunnerName(r)}가 입었어요", $"Opened My color slot {index + 1}! The {RunnerName(r)} is wearing it");
    }

    // ───────── 입어 보기: 팔레트 색을 사기 전에 미리보기 고양이에만 입혀 본다 ─────────

    private void StartTrial(Trial trial)
    {
        _trial = trial;
        RefreshCards();
        RefreshShop();
        UpdateTrialBar();
    }

    private void EndTrial()
    {
        if (_trial is null) return;
        _trial = null;
        RefreshCards();
        RefreshShop();
        UpdateTrialBar();
    }

    /// <summary>안내 상자와 사기 버튼을 입어 보는 상태와 지금 생선 수에 맞춘다.</summary>
    private void UpdateTrialBar()
    {
        _trialButtons.IsVisible = _trial is not null;
        _gotoGacha.IsVisible = false;
        if (_trial is not { } t || Selected is not { } r)
        {
            _catsHint.Text = DefaultCatsHint();
            return;
        }
        long fish = _rewards.Fish;
        bool affordable = fish >= t.Price;
        _trialBuy.IsEnabled = affordable;
        _trialBuy.Text = affordable
            ? Loc.T($"생선 {GameArt.FormatCount(t.Price)}개로 사기", $"Buy for {GameArt.FormatCount(t.Price)} fish")
            : Loc.T($"생선 {GameArt.FormatCount(t.Price - fish)}개 부족", $"{GameArt.FormatCount(t.Price - fish)} fish short");
        _catsHint.Text = Loc.T($"{RunnerName(r)}가 {t.Preset.Name} 색을 입어 보는 중이에요", $"The {RunnerName(r)} is trying on {t.Preset.Name}");
    }

    private void BuyTrial()
    {
        if (_trial is not { } t || Selected is not { } r) return;
        if (!_rewards.TryBuy(t.Preset))
        {
            UpdateTrialBar();
            return;
        }
        _trial = null;
        Wear(t.Hex);
        UpdateTrialBar();
        _catsHint.Text = Loc.T($"{t.Preset.Name} 색을 얻었어요! {RunnerName(r)}가 입었어요", $"Got {t.Preset.Name}! The {RunnerName(r)} is wearing it");
    }

    private Task<bool> ConfirmPurchaseAsync(string question, int price) =>
        Dialogs.ConfirmAsync(this, Loc.T("잠금 해제", "Unlock"),
            Loc.T($"{question}\n\n남는 생선: {GameArt.FormatCount(_rewards.Fish - price)}개", $"{question}\n\nFish left: {GameArt.FormatCount(_rewards.Fish - price)}"));

    private Task<string?> PickColorAsync(string initial, int slotIndex, bool recolor, int price) =>
        Dialogs.PickColorAsync(this, initial, slotIndex, recolor, price, _rewards.Fish);

    /// <summary>
    /// 나만의 색 칸의 색을 바꾼 뒤, 그 색을 입고 있던 고양이도 새 색으로 갈아입힌다.
    /// 그대로 두면 칸에서 빠진 색을 계속 입고 있게 된다.
    /// </summary>
    private void Recolor(string oldHex, string newHex)
    {
        if (_rewards.OwnsColor(oldHex)) return; // 다른 칸이나 팔레트에 같은 색이 남아 있으면 그대로 입어도 된다
        bool changed = false;
        foreach (var r in _working.Runners.Where(r => SameColor(r.Color, oldHex)))
        {
            r.Color = newHex;
            changed = true;
        }
        if (changed) CommitAndRefresh();
    }

    private void Wear(string hex) => EditRunner(_selectedId, r => r.Color = hex);

    // ───────── 고양이 탭: 스페셜 스킨 줄 ─────────

    /// <summary>
    /// 기본 모습 + 스킨들. 가진 칸은 고른 고양이 색으로 제자리 달리기를 하고, 없는 칸은 실루엣과 물음표다.
    /// 한 줄에 SkinColumns칸씩, 넘치면 아래 줄로 넘어간다. 칸 너비는 줄과 상관없이 같다.
    /// 한정 판매 스킨은 파는 동안, 또는 이미 산 것만 보인다.
    /// </summary>
    private Control BuildSkinRow()
    {
        var now = DateTime.Now;
        bool saleOpen = RewardCatalog.LimitedSaleOpen(now);
        var limited = RewardCatalog.LimitedSkins.Where(s => saleOpen || _rewards.OwnsSkin(s.Skin)).Select(s => s.Skin).ToList();
        var skins = RewardCatalog.GachaSkins.Select(s => s.Skin).Prepend(RunnerSkin.None).Concat(limited).ToList();
        // 칸 사이 8px: 칸마다 4px 여백을 두고 바깥을 -4px 당겨 가장자리를 위 색 칸과 맞춘다(도감과 같은 방식).
        var grid = new UniformGrid { Columns = SkinColumns, Margin = new Thickness(-4) };
        foreach (var skin in skins)
        {
            var runner = new TreadmillRunner();
            var tile = new ShopTile { Height = 84, Margin = new Thickness(4) };
            tile.Art = (ctx, box, scaling) => DrawSkinTileArt(ctx, box, skin, runner, scaling);
            tile.Click += (_, _) => OnSkinClicked(skin);
            // 나갈 때 안내를 되돌리지 않는다. 없는 칸의 "뽑기로 가기" 버튼을 누르러 마우스를 옮겨도 남아 있게.
            tile.PointerEntered += (_, _) => ShowSkinHint(skin);
            grid.Children.Add(tile);
            _skinTiles.Add((skin, tile));
        }
        string note = limited.Count > 0
            ? Loc.T("뽑기나 한정 판매로 얻어요. 색은 그대로 두고 겉모습만 바뀌어요", "From the gacha or the limited sale. They change the look and keep your color")
            : Loc.T("뽑기로 얻어요. 색은 그대로 두고 겉모습만 바뀌어요", "Win them in the gacha. They change the look and keep your color");
        return new StackPanel
        {
            Children = { SectionHeader(Loc.T("스페셜 스킨", "Special skins"), note), grid },
        };
    }

    /// <summary>스킨 줄 한 줄의 칸 수. 칸이 넉넉해 "천사악마냥" 같은 긴 이름도 잘리지 않는다. 넘치면 두 줄이 된다.</summary>
    private const int SkinColumns = 7;

    private void DrawSkinTileArt(DrawingContext ctx, Rect box, RunnerSkin skin, TreadmillRunner runner, double scaling)
    {
        double floor = box.Bottom - 8, height = Math.Min(28, box.Height * 0.5);
        if (!_rewards.OwnsSkin(skin) && !IsLimited(skin))
        {
            SkinRunnerView.DrawStage(ctx, box, 6, light: false, floorInset: 8);
            var hint = _rewards.IsNewSkin(skin) ? RewardCatalog.FindSkin(skin)?.Accent : null;
            using (ctx.PushClip(box)) SkinRunnerView.DrawMystery(ctx, box.Center.X, floor, height, scaling, hint);
            return;
        }
        var color = ColorUtil.Parse(Selected?.Color, Colors.Black);
        // 색 칸처럼 몸이 바탕에 묻히면 반대 톤 바탕을 깐다(까망 고양이는 밝게, 하양·유령은 어둡게).
        var look = RunnerSkins.LookColor(skin, color);
        bool light = !GameArt.LowContrast(look, UI.Theme.Current.SwatchBack);
        SkinRunnerView.DrawStage(ctx, box, 6, light, floorInset: 8);
        // 플래시 잔상·얼음 서리·줄줄이 새끼·다꾸냥 스티커는 뒤로 길게 끌려서, 몸을 앞에 두어야 칸 안에 들어온다.
        double cx = box.Center.X + skin switch
        {
            RunnerSkin.Flash or RunnerSkin.Ice or RunnerSkin.Daku => height * 0.4,
            RunnerSkin.Kittens => height * 1.1,
            _ => 0,
        };
        using (ctx.PushClip(box)) runner.Draw(ctx, cx, floor, height, skin, color, 30, scaling);
    }

    private void AnimateSkinTiles()
    {
        if (_page != Page.Cats) return;
        foreach (var (skin, tile) in _skinTiles)
            if (_rewards.OwnsSkin(skin) || IsLimited(skin)) tile.Redraw();
    }

    private static bool IsLimited(RunnerSkin skin) => RewardCatalog.FindSkin(skin)?.Limited == true;

    private void RefreshSkinTiles()
    {
        var wearing = RunnerSkins.Parse(Selected?.Skin);
        foreach (var (skin, tile) in _skinTiles)
        {
            bool owned = _rewards.OwnsSkin(skin);
            // 한정 스킨은 숨기지 않는다. 사려면 무엇인지 보여야 하니 이름과 가격을 그대로 단다.
            bool limited = IsLimited(skin);
            tile.Caption = skin == RunnerSkin.None ? Loc.T("기본 모습", "Default") : owned || limited ? RewardCatalog.FindSkin(skin)!.Name : "???";
            tile.Price = limited ? RewardCatalog.LimitedPrice : 0;
            tile.LockedNote = owned || limited ? null : Loc.T("뽑기로 얻어요", "Gacha");
            tile.IsNew = !owned && _rewards.IsNewSkin(skin);
            tile.State = owned ? (skin == wearing ? TileState.Equipped : TileState.Owned)
                : limited && _rewards.Fish >= RewardCatalog.LimitedPrice ? TileState.Buyable : TileState.TooExpensive;
            tile.Redraw();
        }
    }

    private void ShowSkinHint(RunnerSkin skin)
    {
        if (_trial is not null || Selected is not { } r) return;
        bool wearing = RunnerSkins.Parse(r.Skin) == skin;
        _gotoGacha.IsVisible = false;
        _gotoLimited.IsVisible = false;
        if (skin == RunnerSkin.None)
        {
            _catsHint.Text = wearing
                ? Loc.T("기본 모습 — 지금 스킨 없이 달리고 있어요", "Default — running without a skin")
                : Loc.T("기본 모습 — 눌러서 스킨을 벗어요", "Default — click to take the skin off");
            return;
        }
        if (!_rewards.OwnsSkin(skin) && IsLimited(skin))
        {
            var limited = RewardCatalog.FindSkin(skin)!;
            _catsHint.Text = Loc.T($"{limited.Name} — 크리스마스 한정이에요. 한정 판매에서 생선 {GameArt.FormatCount(RewardCatalog.LimitedPrice)}개로 데려와요",
                $"{limited.Name} — a Christmas limited skin. Get it for {GameArt.FormatCount(RewardCatalog.LimitedPrice)} fish in the limited sale");
            if (_rewards.BonusColorToGet(limited) is { } bonus)
                _catsHint.Text += Loc.T($" ({bonus.Name} 색깔 덤)", $" (+ {bonus.Name} color)");
            _gotoLimited.IsVisible = _pages.ContainsKey(Page.Limited);
            return;
        }
        if (!_rewards.OwnsSkin(skin))
        {
            _catsHint.Text = Loc.T($"아직 없는 스킨이에요. 뽑기에서 생선 {GameArt.FormatCount(RewardCatalog.GachaPrice)}개로 뽑을 수 있어요",
                $"You don't have this skin yet. Try the gacha for {GameArt.FormatCount(RewardCatalog.GachaPrice)} fish");
            _gotoGacha.IsVisible = true;
            return;
        }
        var info = RewardCatalog.FindSkin(skin)!;
        _catsHint.Text = wearing
            ? Loc.T($"{info.Name} — 지금 입고 있어요", $"{info.Name} — wearing it now")
            : Loc.T($"{info.Name} — 눌러서 {RunnerName(r)}에게 입혀요", $"{info.Name} — click to put it on the {RunnerName(r)}");
    }

    private void OnSkinClicked(RunnerSkin skin)
    {
        if (Selected is not { } r) return;
        EndTrial();
        if (!_rewards.OwnsSkin(skin))
        {
            ShowSkinHint(skin);
            return;
        }
        WearSkin(r.Id, skin);
        _catsHint.Text = RewardCatalog.FindSkin(skin) is { } info
            ? Loc.T($"{RunnerName(r)}가 {info.Name} 스킨을 입었어요", $"The {RunnerName(r)} is now wearing {info.Name}")
            : Loc.T($"{RunnerName(r)}가 스킨을 벗었어요", $"The {RunnerName(r)} took its skin off");
    }

    private void WearSkin(string runnerId, RunnerSkin skin) => EditRunner(runnerId, x => x.Skin = RunnerSkins.ToId(skin));

    // ───────────────────────── 냥뽑기 탭 ─────────────────────────

    private Control BuildGachaPage()
    {
        var page = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };

        _stage.Finished += (_, _) => ShowPullResult();
        page.Children.Add(new Border { CornerRadius = new CornerRadius(10), ClipToBounds = true, Child = _stage });

        // 뽑기 줄과 결과 줄은 같은 자리를 번갈아 쓴다.
        _pullTitle.FontSize = GameArt.FontTitle;
        _pullTitle.FontWeight = FontWeight.Bold;
        _pullTitle.Foreground = GameArt.Brush(GameArt.Text);
        _pullSub.FontSize = GameArt.FontBody;
        _pullSub.Foreground = GameArt.Brush(GameArt.SubText);
        _pullRow.Children.Add(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { _pullTitle, _pullSub } });
        _gachaPrice.Margin = new Thickness(0, 0, 10, 0);
        _gachaPrice.VerticalAlignment = VerticalAlignment.Center;
        _pull.VerticalAlignment = VerticalAlignment.Center;
        _pull.Click += (_, _) => Pull();
        var pullRight = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Children = { _gachaPrice, _pull } };
        Grid.SetColumn(pullRight, 1);
        _pullRow.Children.Add(pullRight);

        // 당첨이면 빨간 "NEW", 꽝이면 회색 "꽝".
        _resultBadge.Child = _resultBadgeText;
        _resultName.FontSize = GameArt.FontTotal;
        _resultName.FontWeight = FontWeight.Bold;
        _resultName.VerticalAlignment = VerticalAlignment.Center;
        _resultStars.FontSize = GameArt.FontBody;
        _resultStars.VerticalAlignment = VerticalAlignment.Center;
        _resultDesc.FontSize = GameArt.FontBody;
        _resultDesc.Foreground = GameArt.Brush(GameArt.SubText);
        _resultDesc.TextWrapping = TextWrapping.Wrap;
        _resultDesc.Margin = new Thickness(0, 2, 12, 0);
        var nameLine = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _resultBadge, _resultName, _resultStars } };
        _resultRow.Children.Add(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { nameLine, _resultDesc } });
        _again.Click += (_, _) => Pull();
        var resultRight = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center, Children = { _again },
        };
        Grid.SetColumn(resultRight, 1);
        _resultRow.Children.Add(resultRight);
        page.Children.Add(new CardPanel
        {
            Margin = new Thickness(0, 10, 0, 0), MinHeight = 64, Child = new Panel { Children = { _pullRow, _resultRow } },
        });

        // 도감: 한 줄에 4칸씩, 스킨이 늘면 아래 줄로 넘어간다. 없는 칸은 실루엣과 "???"만 보이고 등급도 숨긴다(확률은 보여 주지 않는다).
        // 모은 칸을 누르면 홈페이지의 그 스킨 프로필이 열린다(DexSlot).
        var dexTitle = Label(Loc.T("도감", "Collection"), GameArt.FontSection, GameArt.Text, FontWeight.Bold);
        dexTitle.Margin = new Thickness(0, 12, 8, 4);
        dexTitle.VerticalAlignment = VerticalAlignment.Bottom;
        _dexCount.FontSize = GameArt.FontBody;
        _dexCount.Foreground = GameArt.Brush(GameArt.SubText);
        _dexCount.Margin = new Thickness(0, 0, 0, 5);
        _dexCount.VerticalAlignment = VerticalAlignment.Bottom;
        page.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { dexTitle, _dexCount } });

        var skinsInDex = RewardCatalog.GachaSkins;
        // 칸 사이 8px: 칸마다 4px 여백을 두고 바깥을 -4px 당겨 가장자리를 위 카드와 맞춘다.
        var dex = new UniformGrid { Columns = DexColumns, Margin = new Thickness(-4) };
        foreach (var info in skinsInDex)
        {
            var slot = new DexSlot(info);
            dex.Children.Add(slot);
            _dexSlots.Add(slot);
        }
        page.Children.Add(dex);

        if (AppInfo.IsDev) page.Children.Add(BuildGachaDevBar());
        RefreshGacha();
        return page;
    }

    /// <summary>도감 한 줄의 칸 수. 칸이 넉넉해 "★★★★ 전설"이 잘리지 않는다.</summary>
    private const int DexColumns = 4;

    /// <summary>연출을 거듭 확인할 때 쓰는 도구. 개발용 빌드에만 붙는다.</summary>
    private Control BuildGachaDevBar()
    {
        _devFree.IsCheckedChanged += (_, _) => RefreshGacha();
        var addFish = new GameButton(Loc.T($"생선 +{GameArt.FormatCount(5000)}", $"Fish +{GameArt.FormatCount(5000)}"));
        addFish.Click += (_, _) => _rewards.DevAddFish(5000);
        var clear = new GameButton(Loc.T("도감 비우기", "Clear collection"));
        clear.Click += (_, _) => ClearSkinsForDev();
        var fill = new GameButton(Loc.T("도감 채우기", "Fill collection"));
        ToolTip.SetTip(fill, Loc.T("한정 판매 스킨까지 모든 스킨을 줘요", "Gives every skin, limited ones included"));
        fill.Click += (_, _) => FillSkinsForDev();
        // 없는 스킨을 모두 방금 나온 새 스킨으로 만든다. 탭 빨간 점은 다른 탭으로 갔다 오면 보인다.
        var resetNew = new GameButton(Loc.T("NEW 다시 켜기", "Reset NEW"));
        resetNew.Click += (_, _) =>
        {
            _rewards.DevResetNewSkins();
            RefreshSkinTiles();
        };

        // 새 스킨 등장 연출을 바로 다시 본다(본 것으로 적지 않는다). 누를 때마다 다음 연출로 돌아간다.
        var reveals = SkinReveals.All.ToArray();
        int nextReveal = 0;
        var reveal = new GameButton(Loc.T("등장 연출", "Reveal"));
        ToolTip.SetTip(reveal, Loc.T("누를 때마다 다음 스킨의 연출", "Next skin's reveal on each click"));
        reveal.Click += (_, _) =>
        {
            if (reveals.Length == 0) return;
            ShowReveal(reveals[nextReveal], remember: false);
            nextReveal = (nextReveal + 1) % reveals.Length;
        };

        var title = Label(Loc.T("개발용", "Dev"), GameArt.FontBody, Color.FromRgb(0x8A, 0x64, 0x10), FontWeight.Bold);
        var pickLabel = Label(Loc.T("결과", "Result"), GameArt.FontBody, GameArt.Text);
        foreach (var c in new Control[] { title, pickLabel, _devPick, _devFree, addFish, clear, fill, resetNew, reveal })
        {
            c.VerticalAlignment = VerticalAlignment.Center;
            c.Margin = new Thickness(0, 2, 12, 2);
        }
        pickLabel.Margin = new Thickness(0, 2, 6, 2);
        return new Border
        {
            Background = GameArt.Brush(Color.FromRgb(0xFF, 0xF7, 0xE3)),
            BorderBrush = GameArt.Brush(Color.FromRgb(0xC9, 0x96, 0x2A)),
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12, 4),
            Margin = new Thickness(0, 10, 0, 0),
            Child = new WrapPanel { Children = { title, pickLabel, _devPick, _devFree, addFish, clear, fill, resetNew, reveal } },
        };
    }

    /// <summary>
    /// 이 스킨이 도감·뽑기 줄에 "가진 것"으로 보이는지. 방금 뽑아 연출 중인 스킨은 아직 아니다.
    /// 무대에서 정체가 드러나기 전에 도감에 먼저 뜨면 안 되니까.
    /// </summary>
    private bool Revealed(RunnerSkin skin) => _rewards.OwnsSkin(skin) && !(_stage.IsPlaying && skin == _pulled);

    private void RefreshGacha()
    {
        var all = RewardCatalog.GachaSkins;
        var left = all.Where(s => !Revealed(s.Skin)).ToList();
        bool done = left.Count == 0;
        bool free = _devFree.IsChecked == true;
        bool canPay = free || _rewards.Fish >= RewardCatalog.GachaPrice;

        _stage.Complete = done;
        _pullTitle.Text = done ? Loc.T("스페셜 스킨을 모두 모았어요", "You've collected every special skin") : Loc.T("스페셜 스킨 뽑기", "Special skin gacha");
        _pullSub.Text = done ? Loc.T("새 스킨이 나오면 다시 뽑을 수 있어요", "You can pull again when a new skin comes out")
            : (left.Count == all.Count
                ? Loc.T($"스킨 {left.Count}종 중 하나, 아니면 꽝이 나와요", $"One of {left.Count} skins, or a miss")
                : Loc.T($"아직 없는 스킨 {left.Count}종, 아니면 꽝이 나와요", $"One of the {left.Count} skins you don't have, or a miss"))
              + PityNote();
        _gachaPrice.IsVisible = !done;
        _gachaPrice.Affordable = canPay;
        _pull.Text = done ? Loc.T("모두 모았어요", "All collected") : canPay ? Loc.T("한 번 뽑기", "Pull once") : Loc.T("생선이 모자라요", "Not enough fish");
        _pull.IsEnabled = !done && canPay && !_stage.IsPlaying;
        _again.IsVisible = !done;
        _again.IsEnabled = canPay;

        // 방금 뽑은 새 스킨은 정체가 드러날 때까지 NEW도 그대로 둔다. 먼저 꺼지면 무엇이 나왔는지 들킨다.
        foreach (var slot in _dexSlots) slot.Show(Revealed(slot.Info.Skin), _rewards.IsNewSkin(slot.Info.Skin));
        RefreshNewDot();
        _dexCount.Text = Loc.T($"{all.Count}칸 중 {all.Count - left.Count}칸", $"{all.Count - left.Count} of {all.Count}");

        // 결과 고르기: 무작위 · 꽝(None) · 남은 스킨. 남은 스킨이 바뀔 때만 다시 만든다. 매번 만들면 고른 항목이 풀린다.
        var pickable = left.Select(s => (RunnerSkin?)s.Skin).Prepend(RunnerSkin.None).Prepend(null).ToList();
        if (!pickable.SequenceEqual(_devPickSkins))
        {
            var keep = _devPick.SelectedIndex > 0 && _devPick.SelectedIndex < _devPickSkins.Count ? _devPickSkins[_devPick.SelectedIndex] : null;
            _devPickSkins = pickable;
            _devPick.ItemsSource = pickable.Select(s => s switch
            {
                null => Loc.T("무작위", "Random"),
                RunnerSkin.None => Loc.T("꽝", "Miss"),
                { } k => RewardCatalog.FindSkin(k)!.Name,
            }).ToList();
            _devPick.SelectedIndex = Math.Max(0, pickable.IndexOf(keep));
        }
    }

    /// <summary>
    /// 꽝이 이어지고 있으면 천장까지 남은 횟수. 확률이 아니라 약속이라 보여 준다.
    /// 연출 중에는 뽑기 전 값을 보여 준다. 바로 바뀌면 "꽝 1번"이 무대보다 먼저 결과를 알려 버린다.
    /// </summary>
    private string PityNote()
    {
        int streak = _stage.IsPlaying ? _streakBeforePull : _rewards.Current.GachaMissStreak;
        if (streak <= 0) return "";
        int until = Math.Max(1, RewardCatalog.GachaPity + 1 - streak);
        string misses = streak == 1 ? "1 miss" : $"{streak} misses";
        return until <= 1
            ? Loc.T($" · 꽝 {streak}번, 다음엔 꼭 나와요", $" · {misses}, the next one is guaranteed")
            : Loc.T($" · 꽝 {streak}번, {until}번 안에 꼭 나와요", $" · {misses}, guaranteed within {until}");
    }

    private void Pull()
    {
        if (_stage.IsPlaying) return;
        RunnerSkin? forced = _devPick.SelectedIndex > 0 && _devPick.SelectedIndex < _devPickSkins.Count ? _devPickSkins[_devPick.SelectedIndex] : null;
        _streakBeforePull = _rewards.Current.GachaMissStreak;
        // 결과(스킨이든 꽝이든)는 연출 전에 바로 저장된다. 연출 중에 창을 닫아도 잃지 않는다.
        if (_rewards.TryPull(forced, _devFree.IsChecked == true) is not { } result)
        {
            RefreshGacha();
            return;
        }
        var skin = result.Skin;
        _pulled = skin;
        _pullRefund = result.Refund;
        _heldRefund = result.Refund;
        RefreshWallet();
        _pullRow.IsVisible = true;
        _resultRow.IsVisible = false;
        _stage.Play(skin == RunnerSkin.None ? null : skin, result.Refund);
        RefreshGacha();
    }

    private void ShowPullResult()
    {
        // 무대의 생선이 다 날아갔다(또는 건너뛰었다). 이제 생선 띠에 "+n"으로 더한다.
        _heldRefund = 0;
        RefreshWallet();
        _pullRow.IsVisible = false;
        _resultRow.IsVisible = true;
        if (RewardCatalog.FindSkin(_pulled) is not { } info)
        {
            // 꽝: 회색 배지와 무대 문구, 천장까지 남은 횟수.
            _resultBadge.Background = GameArt.Brush(MissBadge);
            _resultBadgeText.Text = Loc.T("꽝", "MISS");
            _resultName.Text = Loc.T("앗, 도망갔어요!", "Oops, it got away!");
            _resultStars.Text = "";
            int until = _rewards.PullsUntilGuaranteed;
            string price = GameArt.FormatCount(RewardCatalog.GachaPrice);
            string spent = _pullRefund > 0
                ? Loc.T($"생선 {price}개를 쓰고 {GameArt.FormatCount(_pullRefund)}개를 돌려받았어요.",
                    $"Spent {price} fish, got {GameArt.FormatCount(_pullRefund)} back.")
                : Loc.T($"생선 {price}개를 썼어요.", $"Spent {price} fish.");
            _resultDesc.Text = until <= 1
                ? Loc.T($"{spent} 다음 번엔 꼭 스킨이 나와요", $"{spent} Your next pull is guaranteed a skin")
                : Loc.T($"{spent} {until}번 안에 꼭 스킨이 나와요", $"{spent} A skin is guaranteed within {until} pulls");
            RefreshGacha();
            return;
        }
        _resultBadge.Background = GameArt.Brush(GameArt.NewBadge);
        _resultBadgeText.Text = "NEW";
        _resultName.Text = info.Name;
        _resultStars.Text = $"{new string('★', info.Stars)}{new string('☆', 4 - info.Stars)}  {info.Tier}";
        _resultStars.Foreground = GameArt.Brush(info.Ink);
        _resultDesc.Text = info.Description;
        // 입히기는 고양이 탭 스페셜 스킨 줄에서 한다(뽑기 탭은 뽑기만).
        RefreshGacha();
        RefreshSkinTiles();
    }

    /// <summary>개발용: 뽑은 스킨을 다 지우고, 입고 있던 스킨도 벗긴다. 없는 스킨을 입은 채로 남지 않게.</summary>
    private void ClearSkinsForDev()
    {
        if (_stage.IsPlaying) return;
        _rewards.DevClearSkins();
        bool changed = false;
        foreach (var r in _working.Runners.Where(r => r.Skin is not null))
        {
            r.Skin = null;
            changed = true;
        }
        if (changed) CommitAndRefresh();
        _stage.ShowIdle();
        _pullRow.IsVisible = true;
        _resultRow.IsVisible = false;
        RefreshGacha();
        RefreshSkinTiles();
    }

    /// <summary>개발용: 모든 스킨을 한 번에 준다. 여러 스킨을 입혀 보려고 하나씩 뽑지 않아도 되게.</summary>
    private void FillSkinsForDev()
    {
        if (_stage.IsPlaying) return;
        _rewards.DevFillSkins();
        _stage.ShowIdle();
        _pullRow.IsVisible = true;
        _resultRow.IsVisible = false;
        RefreshGacha();
        RefreshSkinTiles();
        RefreshLimited();
    }

    // ───────────────────────── 옷장 탭 ─────────────────────────

    private Control BuildClosetPage()
    {
        var page = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
        page.Children.Add(SectionHeader(Loc.T("러너 모음", "Runners"), Loc.T("생선을 모아 새 친구를 데려오면 고양이 대신 달리게 할 수 있어요", "Bring home new friends with fish to run in place of the cat")));
        _runnerTiles.Margin = new Thickness(0, 4, 0, 0);
        _runnerTiles.MaxWidth = 680;
        _runnerTiles.HorizontalAlignment = HorizontalAlignment.Left;
        page.Children.Add(_runnerTiles);
        return Scrollable(page, HintBox(_closetHint));
    }

    private string DefaultClosetHint() =>
        Selected is { } r ? Loc.T($"고양이 탭에서 고른 {RunnerName(r)}에게 입혀요.", $"Applies to the {RunnerName(r)} picked in the Cats tab.") : "";

    private void RefreshCloset()
    {
        StopTeaser();
        _runnerTiles.Children.Clear();
        long fish = _rewards.Fish;
        var wearing = Selected;

        foreach (var sprite in SpriteRegistry.All)
        {
            var s = sprite;
            int price = RewardCatalog.RunnerPrice(s.Id);
            if (SpriteRegistry.IsUpcoming(s.Id))
            {
                _runnerTiles.Children.Add(UpcomingTile(s, price, wearing?.Color));
                continue;
            }
            bool owned = _rewards.OwnsRunner(s.Id);
            var tile = RunnerTile(s.DisplayName, (ctx, box, scaling) => DrawRunnerArt(ctx, box, s, wearing?.Color, scaling));
            tile.Price = price;
            tile.State = owned
                ? (string.Equals(wearing?.SpriteId, s.Id, StringComparison.OrdinalIgnoreCase) ? TileState.Equipped : TileState.Owned)
                : fish >= price ? TileState.Buyable : TileState.TooExpensive;
            tile.Click += (_, _) => OnRunnerClicked(s, price);
            tile.PointerEntered += (_, _) => _closetHint.Text = RunnerHint(s, price);
            tile.PointerExited += (_, _) => _closetHint.Text = DefaultClosetHint();
            _runnerTiles.Children.Add(tile);
        }

        // 다음에 나올 러너 자리. 그림이 생기기 전에도 목표가 보이게 한다.
        int next = RewardCatalog.NextUnreleasedRunnerPrice;
        var soon = RunnerTile(Loc.T("새 친구", "New friend"), (ctx, box, _) => DrawMystery(ctx, box));
        soon.Price = next;
        soon.State = TileState.Unavailable;
        soon.Cursor = Cursor.Default;
        soon.PointerEntered += (_, _) =>
            _closetHint.Text = Loc.T($"새 러너를 준비하고 있어요. 생선 {GameArt.FormatCount(next)}개를 모아 두면 나오자마자 데려올 수 있어요",
                $"A new runner is on the way. Save up {GameArt.FormatCount(next)} fish to bring it home as soon as it's out");
        soon.PointerExited += (_, _) => _closetHint.Text = DefaultClosetHint();
        _runnerTiles.Children.Add(soon);
        _closetHint.Text = DefaultClosetHint();
    }

    private static ShopTile RunnerTile(string caption, Action<DrawingContext, Rect, double> art) => new()
    {
        Caption = caption, Width = 128, Height = 140, Margin = new Thickness(0, 0, 8, 8), Art = art,
    };

    /// <summary>
    /// 출시 예정 러너 칸. 그림은 보여 주되 데려올 수는 없다.
    /// 마우스를 올리면 그 자리에서 달리기 연습을 해서 어떻게 뛰는지 미리 보여 준다.
    /// </summary>
    private ShopTile UpcomingTile(IRunnerSprite sprite, int price, string? hex)
    {
        double phase = 0.4; // 멈춰 있을 때는 다른 칸과 같은 자세
        var tile = RunnerTile(sprite.DisplayName, (ctx, box, scaling) => DrawRunnerArt(ctx, box, sprite, hex, scaling, phase));
        tile.Price = price;
        tile.State = TileState.ComingSoon;
        tile.Cursor = Cursor.Default;
        tile.PointerEntered += (_, _) =>
        {
            _closetHint.Text = UpcomingTeaser(sprite, price);
            StartTeaser(() =>
            {
                // 생선이 늘면 옷장을 새로 그리면서 이 칸이 사라질 수 있다.
                if (!_runnerTiles.Children.Contains(tile)) { StopTeaser(); return; }
                phase = (phase + 0.2) % 1.0; // 5프레임을 한 칸씩
                tile.Redraw();
            });
        };
        tile.PointerExited += (_, _) =>
        {
            StopTeaser();
            phase = 0.4;
            tile.Redraw();
            _closetHint.Text = DefaultClosetHint();
        };
        tile.Click += (_, _) =>
            _closetHint.Text = Loc.T($"{WithTopic(sprite.DisplayName)} 아직 연습 중이라 데려올 수 없어요. 조금만 기다려 주세요!",
                $"The {Lower(sprite.DisplayName)} is still practicing, so it can't come home yet. Hang tight!");
        return tile;
    }

    private static string UpcomingTeaser(IRunnerSprite sprite, int price)
    {
        string practice = sprite.Id switch
        {
            "dachshund" => Loc.T("닥스훈트가 짧은 다리로 열심히 달리기 연습 중이에요", "The dachshund is practicing hard on its short legs"),
            "rabbit" => Loc.T("토끼가 깡충 뛰기 연습 중이에요", "The rabbit is practicing its hops"),
            _ => Loc.T($"{sprite.DisplayName}가 달리기 연습 중이에요", $"The {Lower(sprite.DisplayName)} is practicing its run"),
        };
        return Loc.T($"{practice}. 곧 출시돼요! 생선 {GameArt.FormatCount(price)}개를 모아 두면 나오자마자 데려올 수 있어요",
            $"{practice}. Coming soon! Save up {GameArt.FormatCount(price)} fish to bring it home on day one");
    }

    /// <summary>영어 문장 가운데 들어가는 러너 이름은 소문자로 쓴다("the dachshund").</summary>
    private static string Lower(string name) => name.ToLowerInvariant();

    /// <summary>받침이 있으면 "은", 없으면 "는".</summary>
    private static string WithTopic(string word)
    {
        char last = word[^1];
        bool batchim = last is >= '가' and <= '힣' && (last - '가') % 28 != 0;
        return word + (batchim ? "은" : "는");
    }

    private void StartTeaser(Action step)
    {
        _teaserStep = step;
        _teaserTimer.Start();
    }

    private void StopTeaser()
    {
        _teaserTimer.Stop();
        _teaserStep = null;
    }

    private static void DrawRunnerArt(DrawingContext ctx, Rect box, IRunnerSprite sprite, string? hex, double scaling, double phase = 0.4)
    {
        var color = ColorUtil.Parse(hex, Colors.Black);
        GameArt.FillRound(ctx, box, 8, GameArt.SwatchBackFor(color));
        var size = sprite.Measure(Math.Max(4, box.Height * 0.55));
        var catBox = new Rect(box.X + (box.Width - size.Width) / 2, box.Y + (box.Height - size.Height) / 2, size.Width, size.Height);
        sprite.Draw(ctx, catBox, new RunnerPose(1, phase, 0.5), color, scaling);
    }

    private static void DrawMystery(DrawingContext ctx, Rect box)
    {
        GameArt.FillRound(ctx, box, 8, GameArt.Mystery);
        GameArt.DrawCentered(ctx, GameArt.Format("?", 34.7, GameArt.SubText, FontWeight.Bold), box);
    }

    private string RunnerHint(IRunnerSprite sprite, int price)
    {
        if (_rewards.OwnsRunner(sprite.Id))
        {
            return string.Equals(Selected?.SpriteId, sprite.Id, StringComparison.OrdinalIgnoreCase)
                ? Loc.T($"{sprite.DisplayName} — {(Selected is { } r ? RunnerName(r) : "")}로 달리고 있어요",
                        $"{sprite.DisplayName} — running as the {(Selected is { } r1 ? RunnerName(r1) : "")}")
                : Loc.T($"{sprite.DisplayName} — 눌러서 {(Selected is { } r2 ? MetricName(r2.Metric) : "")} 러너로 바꿔요",
                        $"{sprite.DisplayName} — click to make it the {(Selected is { } r3 ? MetricName(r3.Metric) : "")} runner");
        }
        return LockedHint(sprite.DisplayName, price, Loc.T("눌러서 데려와요", "Click to bring it home"));
    }

    private async void OnRunnerClicked(IRunnerSprite sprite, int price)
    {
        if (Selected is not { } r) return;
        if (!_rewards.OwnsRunner(sprite.Id))
        {
            if (_rewards.Fish < price)
            {
                _closetHint.Text = RunnerHint(sprite, price);
                return;
            }
            string question = Loc.T($"{sprite.DisplayName}를 생선 {GameArt.FormatCount(price)}개로 데려올까요?",
                $"Bring home the {Lower(sprite.DisplayName)} for {GameArt.FormatCount(price)} fish?");
            if (!await ConfirmPurchaseAsync(question, price)) return;
            if (!_rewards.TryBuyRunner(sprite.Id)) return;
        }
        EditRunner(r.Id, x => x.SpriteId = sprite.Id);
        RefreshCloset();
    }


    // ───────────────────────── 한정 판매 탭 ─────────────────────────

    /// <summary>
    /// 맨 위 무대에서 썰매가 달리고, 그 아래 한정 스킨 카드(그림·설명·가격·데려오기)가 나란히, 맨 아래에 썰매 보너스 안내와 "썰매 태우기"가 있다.
    /// 산 스킨은 고양이 탭 스킨 줄에서 입히고, 둘 다 있으면 "썰매 태우기"로 한 번에 나눠 입힌다.
    /// </summary>
    private Control BuildLimitedPage()
    {
        var page = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
        _sledStage.Title = Loc.T("크리스마스 한정 판매", "Christmas limited sale");
        _sledStage.Subtitle = SalePeriodText();
        page.Children.Add(new Border { CornerRadius = new CornerRadius(10), ClipToBounds = true, Child = _sledStage });

        var offers = RewardCatalog.LimitedSkins;
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions(string.Join(",10,", offers.Select(_ => "*"))), Margin = new Thickness(0, 10, 0, 0) };
        foreach (var (info, i) in offers.Select((o, i) => (o, i)))
        {
            var card = BuildOfferCard(info);
            Grid.SetColumn(card, i * 2);
            row.Children.Add(card);
        }
        page.Children.Add(row);

        var title = Label(Loc.T("썰매 보너스", "Sled bonus"), GameArt.FontSection, GameArt.Text, FontWeight.Bold);
        var about = Label(Loc.T(
                "한 고양이는 루돌프냥, 다른 고양이는 산타냥을 입히면 루돌프냥이 썰매를 끌고 산타냥이 타요. 썰매 속도는 루돌프냥 쪽, 선물은 산타냥 쪽 사용률을 따르고, 가끔 아무 때나 하늘로 날아올라요.",
                "Put Rudolph on one cat and Santa on the other: Rudolph pulls a sled and Santa rides it. Speed follows Rudolph's side, gifts follow Santa's side, and now and then the sled takes off into the sky."),
            GameArt.FontBody, GameArt.SubText);
        about.TextWrapping = TextWrapping.Wrap;
        about.Margin = new Thickness(0, 3, 12, 0);
        _sledNote.FontSize = GameArt.FontBody;
        _sledNote.FontWeight = FontWeight.Bold;
        _sledNote.Foreground = GameArt.Brush(GameArt.Accent);
        _sledNote.TextWrapping = TextWrapping.Wrap;
        _sledNote.Margin = new Thickness(0, 4, 12, 0);
        _sledButton.VerticalAlignment = VerticalAlignment.Center;
        _sledButton.Click += (_, _) => RideSled();
        var sledGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        sledGrid.Children.Add(new StackPanel { Children = { title, about, _sledNote } });
        Grid.SetColumn(_sledButton, 1);
        sledGrid.Children.Add(_sledButton);
        page.Children.Add(new CardPanel { Margin = new Thickness(0, 10, 0, 0), Child = sledGrid });

        RefreshLimited();
        return page;
    }

    private Control BuildOfferCard(SkinInfo info)
    {
        // 팔기 전에도 무슨 스킨인지 보여야 하니 가진 것처럼 달리게 한다(산타냥은 선물을 던지고, 루돌프냥은 코가 차례로 밝아진다).
        var view = new SkinRunnerView { Skin = info.Skin, Owned = true, Height = 84 };
        var name = Label(info.Name, GameArt.FontTitle, GameArt.Text, FontWeight.Bold);
        name.VerticalAlignment = VerticalAlignment.Center;
        var badge = new Border
        {
            Background = GameArt.Brush(GameArt.NewBadge), CornerRadius = new CornerRadius(9), Padding = new Thickness(7, 1),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = Loc.T("크리스마스 한정", "Christmas only"), FontSize = 10.5, FontWeight = FontWeight.Bold, Foreground = GameArt.Brush(Colors.White) },
        };
        var nameLine = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 8, 0, 0), Children = { name, badge } };
        var desc = Label(info.Description, GameArt.FontBody, GameArt.SubText);
        desc.TextWrapping = TextWrapping.Wrap;
        desc.Margin = new Thickness(0, 3, 0, 0);
        desc.MinHeight = 54;

        // 덤 색이 있으면(루돌프냥의 삼색) 색 동그라미와 함께 알린다. 문구는 RefreshLimited가 가진 것에 맞춰 채운다.
        var bonusText = Label("", GameArt.FontBody, GameArt.SubText, FontWeight.Bold);
        bonusText.VerticalAlignment = VerticalAlignment.Center;
        var bonusColor = RewardCatalog.BonusColorOf(info);
        var bonusLine = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(0, 6, 0, 0), VerticalAlignment = VerticalAlignment.Top,
            IsVisible = bonusColor is not null,
        };
        if (bonusColor is not null)
            bonusLine.Children.Add(new Border
            {
                Width = 13, Height = 13, CornerRadius = new CornerRadius(6.5), VerticalAlignment = VerticalAlignment.Center,
                Background = GameArt.Brush(Color.Parse(bonusColor.Hex)),
                BorderBrush = GameArt.Brush(Color.FromArgb(60, 0, 0, 0)), BorderThickness = new Thickness(1),
            });
        bonusLine.Children.Add(bonusText);

        var status = Label("", GameArt.FontBody, GameArt.Good, FontWeight.Bold);
        status.VerticalAlignment = VerticalAlignment.Center;
        status.TextWrapping = TextWrapping.Wrap;
        var price = new PriceLabel { Price = RewardCatalog.LimitedPrice, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
        var buy = new GameButton(Loc.T("데려오기", "Get it"), primary: true) { MinWidth = 88, VerticalAlignment = VerticalAlignment.Center };
        buy.Click += (_, _) => BuyLimited(info);
        var buyRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), Margin = new Thickness(0, 8, 0, 0) };
        buyRow.Children.Add(status);
        Grid.SetColumn(price, 1);
        buyRow.Children.Add(price);
        Grid.SetColumn(buy, 2);
        buyRow.Children.Add(buy);

        // 데려온 뒤에는 무대에 마우스를 올리면 도감처럼 "프로필 보기"가 뜬다(RefreshLimited가 켠다).
        var stage = new ProfileStage(view);
        _offers.Add(new LimitedOffer(info, stage, price, buy, status, bonusText));
        // 덤 줄이 한 카드에만 있어도 두 카드의 데려오기 버튼이 같은 높이에 오게, 버튼 줄은 카드 맨 아래에 붙인다.
        var content = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,Auto,*,Auto") };
        foreach (var (part, row) in new Control[] { stage, nameLine, desc, bonusLine, buyRow }.Select((c, i) => (c, i)))
        {
            Grid.SetRow(part, row);
            content.Children.Add(part);
        }
        return new CardPanel { Child = content };
    }

    /// <summary>"12월 31일까지 · 25일 남았어요". 개발용 빌드에서 기간 밖이면 그렇다고 적는다.</summary>
    private static string SalePeriodText()
    {
        var today = DateTime.Today;
        var last = RewardCatalog.LimitedSaleEnd.AddDays(-1);
        string until = Loc.T($"{last.Month}월 {last.Day}일까지", $"Until {last:MMM d}");
        if (today < RewardCatalog.LimitedSaleStart || today > last)
            return Loc.T($"{until} · 개발용이라 기간 밖에도 열려 있어요", $"{until} · open outside the period in the dev build");
        int days = (int)(RewardCatalog.LimitedSaleEnd - today).TotalDays;
        return days <= 1
            ? Loc.T($"{until} · 오늘이 마지막 날이에요", $"{until} · today is the last day")
            : Loc.T($"{until} · {days}일 남았어요", $"{until} · {days} days left");
    }

    /// <summary>카드의 데려오기 버튼·가격과 썰매 보너스 줄을 지금 생선 수·가진 스킨·입힌 스킨에 맞춘다.</summary>
    private void RefreshLimited()
    {
        if (!_pages.ContainsKey(Page.Limited) && _offers.Count == 0) return;
        bool open = RewardCatalog.LimitedSaleOpen(DateTime.Now);
        long fish = _rewards.Fish;
        foreach (var offer in _offers)
        {
            bool owned = _rewards.OwnsSkin(offer.Info.Skin);
            bool canPay = fish >= RewardCatalog.LimitedPrice;
            offer.Price.IsVisible = !owned;
            offer.Price.Affordable = canPay;
            offer.Buy.Text = owned ? Loc.T("데려왔어요", "Got it") : !open ? Loc.T("판매가 끝났어요", "Sale ended")
                : canPay ? Loc.T("데려오기", "Get it") : Loc.T("생선이 모자라요", "Not enough fish");
            offer.Buy.IsEnabled = !owned && open && canPay;
            offer.Status.Text = owned ? Loc.T("고양이 탭에서 입혀요", "Wear it in the Cats tab") : "";
            // 홈페이지에 프로필이 있는 건 공개한 스킨뿐이라 개발용 빌드에서만 보이는 스킨은 열지 않는다(도감과 같다).
            offer.Stage.Linkable = owned && offer.Info.Released;
            if (RewardCatalog.BonusColorOf(offer.Info) is { } bonus)
            {
                bool getsBonus = !owned && _rewards.BonusColorToGet(offer.Info) is not null;
                offer.Bonus.Text = owned ? Loc.T($"{bonus.Name} 색깔을 입히면 더 잘 어울려요", $"Looks best in {bonus.Name}")
                    : getsBonus ? Loc.T($"덤으로 {bonus.Name} 색깔도 드려요", $"Comes with the {bonus.Name} color")
                    : Loc.T($"덤: {bonus.Name} 색깔 (이미 갖고 있어요)", $"Bonus: {bonus.Name} color (already yours)");
                offer.Bonus.Foreground = GameArt.Brush(getsBonus ? GameArt.Accent : GameArt.SubText);
            }
        }
        RefreshSledBonus();
    }

    /// <summary>썰매 보너스 줄: 둘 다 있는지, 이미 타고 있는지에 따라 안내와 "썰매 태우기" 버튼을 바꾼다.</summary>
    private void RefreshSledBonus()
    {
        bool both = _rewards.OwnsSkin(RunnerSkin.Santa) && _rewards.OwnsSkin(RunnerSkin.Rudolph);
        var (deer, santa) = SledPair();
        bool riding = _working.Runners.Any(r => r.Enabled && RunnerSkins.Parse(r.Skin) == RunnerSkin.Rudolph)
                      && _working.Runners.Any(r => r.Enabled && RunnerSkins.Parse(r.Skin) == RunnerSkin.Santa);
        _sledButton.IsEnabled = both && deer is not null && santa is not null && !riding;
        _sledButton.Text = riding ? Loc.T("타는 중", "Riding") : Loc.T("썰매 태우기", "Ride the sled");
        if (riding)
        {
            var d = _working.Runners.First(r => r.Enabled && RunnerSkins.Parse(r.Skin) == RunnerSkin.Rudolph);
            var s = _working.Runners.First(r => r.Enabled && RunnerSkins.Parse(r.Skin) == RunnerSkin.Santa);
            _sledNote.Text = Loc.T($"{RunnerName(d)}가 끌고 {RunnerName(s)}가 타고 있어요. 작업표시줄을 보세요!",
                $"The {RunnerName(d)} is pulling and the {RunnerName(s)} is riding. Check your taskbar!");
        }
        else if (!both)
            _sledNote.Text = Loc.T("둘 다 데려오면 탈 수 있어요", "Get both to ride");
        else if (deer is null || santa is null)
            _sledNote.Text = Loc.T("고양이가 두 마리 있어야 해요", "You need two cats");
        else if (SledDeerColor() is { } color)
            _sledNote.Text = Loc.T($"누르면 {RunnerName(deer)}는 루돌프냥과 {color.Name} 색깔, {RunnerName(santa)}는 산타냥을 입어요",
                $"Click to dress the {RunnerName(deer)} as Rudolph in {color.Name} and the {RunnerName(santa)} as Santa");
        else
            _sledNote.Text = Loc.T($"누르면 {RunnerName(deer)}는 루돌프냥, {RunnerName(santa)}는 산타냥을 입어요",
                $"Click to dress the {RunnerName(deer)} as Rudolph and the {RunnerName(santa)} as Santa");
    }

    /// <summary>
    /// 썰매 태우기로 끄는 고양이에 같이 입힐 색: 루돌프냥을 살 때 덤으로 주는 색(삼색)이다. 순록처럼 갈색이라 잘 어울린다.
    /// 그 색이 없으면(덤이 생기기 전에 산 개발용 데이터 등) null이라 고른 색을 그대로 둔다.
    /// </summary>
    private PresetColor? SledDeerColor() =>
        RewardCatalog.FindSkin(RunnerSkin.Rudolph) is { } info && RewardCatalog.BonusColorOf(info) is { } color && _rewards.Owns(color)
            ? color : null;

    /// <summary>썰매를 태울 두 고양이: CPU 고양이가 끌고(사용률이 잘 오르내려 날기도 잘 보인다) 다른 고양이가 탄다.</summary>
    private (RunnerConfig? Deer, RunnerConfig? Santa) SledPair()
    {
        var deer = _working.Runners.FirstOrDefault(r => r.Metric == MetricKind.Cpu) ?? _working.Runners.FirstOrDefault();
        var santa = _working.Runners.FirstOrDefault(r => r != deer);
        return (deer, santa);
    }

    private async void BuyLimited(SkinInfo info)
    {
        if (_rewards.OwnsSkin(info.Skin) || _rewards.Fish < RewardCatalog.LimitedPrice) return;
        string question = Loc.T($"{info.Name}을 생선 {GameArt.FormatCount(RewardCatalog.LimitedPrice)}개로 데려올까요?",
            $"Get {info.Name} for {GameArt.FormatCount(RewardCatalog.LimitedPrice)} fish?");
        if (_rewards.BonusColorToGet(info) is { } bonus)
            question += Loc.T($"\n덤으로 {bonus.Name} 색깔도 드려요.", $"\nThe {bonus.Name} color comes with it.");
        if (!await ConfirmPurchaseAsync(question, RewardCatalog.LimitedPrice)) return;
        if (!_rewards.TryBuyLimitedSkin(info.Skin)) return;
        RefreshLimited();
        // 덤 색이 생겼을 수 있으니 고양이 탭의 색 칸도 다시 그린다(스킨 칸도 같이 그린다).
        RefreshShop();
    }

    /// <summary>CPU 고양이는 루돌프냥(삼색이 있으면 삼색도), 다른 고양이는 산타냥을 입히고 둘 다 보이게 한다. 썰매는 둘이 다 떠 있어야 나온다.</summary>
    private void RideSled()
    {
        var (deer, santa) = SledPair();
        if (deer is null || santa is null) return;
        if (!_rewards.OwnsSkin(RunnerSkin.Santa) || !_rewards.OwnsSkin(RunnerSkin.Rudolph)) return;
        deer.Skin = RunnerSkins.ToId(RunnerSkin.Rudolph);
        if (SledDeerColor() is { } color) deer.Color = color.Hex;
        deer.Enabled = true;
        santa.Skin = RunnerSkins.ToId(RunnerSkin.Santa);
        santa.Enabled = true;
        CommitAndRefresh();
    }

    // ───────────────────────── 기록 탭 ─────────────────────────

    private Control BuildProfilePage()
    {
        var layout = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,Auto,Auto,*,Auto"),
            Margin = new Thickness(8, 14, 8, 4),
        };

        void Add(Control c, int row)
        {
            Grid.SetRow(c, row);
            layout.Children.Add(c);
        }

        _todayHeadline.FontSize = GameArt.FontHeadline;
        _todayHeadline.FontWeight = FontWeight.Bold;
        _todayHeadline.Margin = new Thickness(0, 0, 0, 2);
        Add(_todayHeadline, 0);

        _todayCompare.FontSize = GameArt.FontLarge;
        _todayCompare.Foreground = GameArt.Brush(GameArt.SubText);
        _todayCompare.Margin = new Thickness(2, 0, 0, 14);
        Add(_todayCompare, 1);

        _runnerStats.ColumnDefinitions = new ColumnDefinitions("52,*,110,110");
        Add(new CardPanel { Height = 150, Child = _runnerStats }, 2);

        _totalLine.FontSize = GameArt.FontTotal;
        _totalLine.FontWeight = FontWeight.Bold;
        _totalLine.Margin = new Thickness(2, 18, 0, 2);
        Add(_totalLine, 3);

        _totalCompare.FontSize = GameArt.FontLarge;
        _totalCompare.Foreground = GameArt.Brush(GameArt.SubText);
        _totalCompare.Margin = new Thickness(2, 0, 0, 0);
        Add(_totalCompare, 4);

        _fishLine.FontSize = GameArt.FontLarge;
        _fishLine.Foreground = GameArt.Brush(GameArt.FishDark);
        _fishLine.Margin = new Thickness(2, 14, 0, 0);
        Add(_fishLine, 5);

        _pitchNote.FontSize = GameArt.FontNote;
        _pitchNote.Foreground = GameArt.Brush(GameArt.SubText);
        _pitchNote.Margin = new Thickness(2, 8, 0, 0);
        Add(_pitchNote, 7);
        return layout;
    }

    /// <summary>러너 구성(색·표시 여부)이 바뀌었을 수 있으니 탭을 열 때마다 표를 새로 만든다. 숫자는 RefreshProfile이 채운다.</summary>
    private void BuildRunnerStatRows()
    {
        _runnerStats.Children.Clear();
        _runnerStatLabels.Clear();

        // 줄 높이를 고정하고 남는 높이는 맨 아래 빈 줄에 몰아준다.
        _runnerStats.RowDefinitions = new RowDefinitions("24," + string.Concat(_working.Runners.Select(_ => "40,")) + "*");
        Place(StatHeader(Loc.T("오늘", "Today")), 0, 2);
        Place(StatHeader(Loc.T("지금까지", "All time")), 0, 3);

        int row = 1;
        foreach (var r in _working.Runners)
        {
            Place(new RunnerIcon(r) { Width = 48, Height = 34, HorizontalAlignment = HorizontalAlignment.Left }, row, 0);
            Place(StatCell(RunnerName(r) + (r.Enabled ? "" : Loc.T(" (숨김)", " (hidden)")), TextAlignment.Left), row, 1);
            var today = StatCell("", TextAlignment.Right);
            var total = StatCell("", TextAlignment.Right);
            Place(today, row, 2);
            Place(total, row, 3);
            _runnerStatLabels[r.Id] = (today, total);
            row++;
        }

        void Place(Control c, int r, int col)
        {
            Grid.SetRow(c, r);
            Grid.SetColumn(c, col);
            _runnerStats.Children.Add(c);
        }
    }

    private static TextBlock StatHeader(string text) => new()
    {
        Text = text, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
        FontSize = GameArt.FontBody, Foreground = GameArt.Brush(GameArt.SubText),
    };

    private static TextBlock StatCell(string text, TextAlignment align) => new()
    {
        Text = text, TextAlignment = align, VerticalAlignment = VerticalAlignment.Center,
        FontSize = GameArt.FontSection, Foreground = GameArt.Brush(GameArt.Text),
    };

    private void RefreshProfile()
    {
        double today = _stats.TodayMillimeters();
        _todayHeadline.Text = today > 0
            ? Loc.T($"오늘 {DistanceText.Format(today)} 달렸어요", $"Ran {DistanceText.Format(today)} today")
            : Loc.T("오늘은 아직 쉬는 중이에요", "Resting so far today");
        _todayCompare.Text = today > 0 ? DistanceText.Compare(today) : Loc.T("고양이가 달리기 시작하면 여기 쌓여요", "Distance adds up here once the cats start running");

        foreach (var (id, labels) in _runnerStatLabels)
        {
            labels.Today.Text = DistanceText.Format(_stats.TodayMillimeters(id));
            labels.Total.Text = DistanceText.Format(_stats.Total(id).Millimeters);
        }

        double total = _stats.TotalMillimeters();
        _totalLine.Text = Loc.T($"지금까지 총 {DistanceText.Format(total)}", $"{DistanceText.Format(total)} in total");
        _totalCompare.Text = DistanceText.Compare(total);
        string earned = GameArt.FormatCount(_rewards.EarnedFish), spentFish = GameArt.FormatCount(_rewards.Current.SpentFish);
        _fishLine.Text = Loc.T($"지금까지 생선 {earned}개를 모았고, {spentFish}개를 썼어요", $"Earned {earned} fish so far and spent {spentFish}");

        var screens = ScreenCatalog.ResolveAll(Screens, _working.MonitorDeviceName);
        if (screens.Count > 1)
        {
            // 모니터마다 1px 길이가 달라서, 고양이가 지나간 모니터의 길이로 그때그때 환산한다.
            int measured = screens.Count(s => MonitorPitch.For(s).Measured);
            _pitchNote.Text = measured == screens.Count
                ? Loc.T($"모니터 {screens.Count}대를 지날 때마다 그 모니터의 실제 크기로 1px 길이를 계산해요",
                    $"Measured with the real size of each of the {screens.Count} monitors as the cat passes it")
                : Loc.T($"모니터 {screens.Count}대를 지날 때마다 그 모니터의 1px 길이로 계산해요 · 크기를 알 수 없는 {screens.Count - measured}대는 화면 배율로 추정",
                    $"Measured with each of the {screens.Count} monitors' own pixel size as the cat passes · {screens.Count - measured} of unknown size estimated from display scaling");
            return;
        }
        if (screens.Count == 0)
        {
            _pitchNote.Text = "";
            return;
        }
        var screen = screens[0];
        var pitch = MonitorPitch.For(screen);
        _pitchNote.Text = pitch.Measured
            ? Loc.T($"{pitch.MonitorName ?? "모니터"} 실제 크기({pitch.WidthMm} × {pitch.HeightMm} mm)로 계산했어요 · 1px = {pitch.MillimetersPerPixel:0.000} mm",
                    $"Measured from {pitch.MonitorName ?? "the monitor"}'s real size ({pitch.WidthMm} × {pitch.HeightMm} mm) · 1px = {pitch.MillimetersPerPixel:0.000} mm")
            : Loc.T($"모니터 크기를 알 수 없어 화면 배율로 추정했어요 · 1px ≈ {pitch.MillimetersPerPixel:0.000} mm",
                    $"Monitor size unknown, estimated from display scaling · 1px ≈ {pitch.MillimetersPerPixel:0.000} mm");
    }

    // ───────────────────────── 일반 탭 ─────────────────────────

    private Control BuildGeneralPage()
    {
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*"),
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,Auto"),
        };

        var label = Label(Loc.T("달릴 모니터", "Monitor"), GameArt.FontBody, GameArt.Text, FontWeight.Bold);
        label.VerticalAlignment = VerticalAlignment.Center;
        label.Margin = new Thickness(0, 0, 16, 0);
        grid.Children.Add(label);

        _monitor.Width = 380;
        _monitor.SelectionChanged += (_, _) =>
        {
            if (_loading || _monitor.SelectedIndex < 0 || _monitor.SelectedIndex >= _monitorItems.Count) return;
            _working.MonitorDeviceName = _monitorItems[_monitor.SelectedIndex].Key;
            Commit();
        };
        var refresh = new GameButton(Loc.T("다시 찾기", "Refresh")) { Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        refresh.Click += (_, _) => LoadMonitors();
        var monitorRow = new StackPanel { Orientation = Orientation.Horizontal, Children = { _monitor, refresh } };
        Grid.SetColumn(monitorRow, 1);
        grid.Children.Add(monitorRow);

        // 전체 화면 앱을 알아챌 수 없는 OS가 생기면 옵션을 숨긴다(지금은 Windows·macOS 모두 알아챈다).
        _hideFullScreen.Content = Loc.T("전체 화면 앱(게임·발표) 실행 중에는 숨기기", "Hide while a full-screen app (game, presentation) is running");
        _hideFullScreen.Margin = new Thickness(0, 10, 0, 0);
        _hideFullScreen.IsVisible = _platform.CanDetectFullScreen;
        _hideFullScreen.IsCheckedChanged += (_, _) =>
        {
            if (_loading) return;
            _working.HideInFullScreen = _hideFullScreen.IsChecked == true;
            Commit();
        };
        Grid.SetRow(_hideFullScreen, 1);
        Grid.SetColumn(_hideFullScreen, 1);
        grid.Children.Add(_hideFullScreen);

        // 캡처에서 뺄 수 없는 OS(Windows 10 2004 이전)에서는 옵션을 숨긴다.
        _hideFromCapture.Content = Loc.T("스크린샷·화면 녹화·화면 공유에서 고양이 숨기기", "Hide cats from screenshots, recordings and screen sharing");
        _hideFromCapture.Margin = new Thickness(0, 10, 0, 0);
        _hideFromCapture.IsVisible = _platform.CanHideFromCapture;
        _hideFromCapture.IsCheckedChanged += (_, _) =>
        {
            if (_loading) return;
            _working.HideFromCapture = _hideFromCapture.IsChecked == true;
            Commit();
        };
        Grid.SetRow(_hideFromCapture, 2);
        Grid.SetColumn(_hideFromCapture, 1);
        grid.Children.Add(_hideFromCapture);

        // Windows 트레이 아이콘은 작은 정사각형이라 숫자를 붙일 자리가 없어 macOS에서만 보인다.
        _menuBarFish.Content = Loc.T("메뉴 막대 아이콘 옆에 생선 수 보여 주기", "Show fish count next to the menu bar icon");
        _menuBarFish.Margin = new Thickness(0, 10, 0, 0);
        _menuBarFish.IsVisible = OperatingSystem.IsMacOS();
        _menuBarFish.IsCheckedChanged += (_, _) =>
        {
            if (_loading) return;
            _working.ShowFishInMenuBar = _menuBarFish.IsChecked == true;
            Commit();
        };
        Grid.SetRow(_menuBarFish, 3);
        Grid.SetColumn(_menuBarFish, 1);
        grid.Children.Add(_menuBarFish);

        // 언어를 바꾸면 메뉴 글자가 바뀌고, 설정 창은 같은 자리에서 새 언어로 다시 열린다(TrayApp).
        var languageLabel = Label(Loc.T("언어", "Language"), GameArt.FontBody, GameArt.Text, FontWeight.Bold);
        languageLabel.VerticalAlignment = VerticalAlignment.Center;
        languageLabel.Margin = new Thickness(0, 12, 16, 0);
        Grid.SetRow(languageLabel, 4);
        grid.Children.Add(languageLabel);

        _language.ItemsSource = Languages.Select(l => l.Label).ToList();
        _language.Margin = new Thickness(0, 12, 0, 0);
        _language.SelectionChanged += (_, _) =>
        {
            if (_loading || _language.SelectedIndex < 0 || _language.SelectedIndex >= Languages.Length) return;
            _working.Language = Loc.ToId(Languages[_language.SelectedIndex].Language);
            Commit();
        };
        Grid.SetRow(_language, 4);
        Grid.SetColumn(_language, 1);
        grid.Children.Add(_language);

        var card = new CardPanel { Padding = new Thickness(16, 14, 16, 12), Child = grid, VerticalAlignment = VerticalAlignment.Top };
        return new StackPanel { Margin = new Thickness(0, 12, 0, 0), Children = { card, BuildAboutRow() } };
    }

    /// <summary>
    /// 카드 아래 버전 줄. 설정이 아니라 정보라서 카드 밖에 흐리게 둔다.
    /// 오른쪽에는 홈페이지·GitHub로 가는 버튼. 의견 보내기는 공지 탭 맨 아래에만 둔다.
    /// </summary>
    private static Control BuildAboutRow()
    {
        var version = Label($"Woodada {ExternalLinks.VersionText}", GameArt.FontNote, GameArt.SubText);
        version.VerticalAlignment = VerticalAlignment.Center;

        var homepage = new GameButton(Loc.T("홈페이지 방문하기", "Visit the website"));
        homepage.Click += (_, _) => ExternalLinks.Open(ExternalLinks.HomepageUrl());
        var github = new GameButton(Loc.T("GitHub 방문하기", "Visit GitHub"));
        github.Click += (_, _) => ExternalLinks.Open(ExternalLinks.RepositoryUrl());
        var links = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center, Children = { homepage, github } };
        Grid.SetColumn(links, 1);

        return new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            Margin = new Thickness(4, 10, 0, 0),
            Children = { version, links },
        };
    }

    // ───────────────────────── 공지 탭 ─────────────────────────

    /// <summary>위에는 최신 공지부터 접힌 카드로, 맨 아래에는 의견 보내기. 글이 길면 공지 목록만 내려 읽는다.</summary>
    private Control BuildNoticesPage()
    {
        var scroll = new ScrollViewer
        {
            Content = _noticeList,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        var footer = HintBox(Label(Loc.T("하고 싶은 말이 있으면 언제든 보내 주세요", "Anything on your mind? Send it anytime."), GameArt.FontBody, GameArt.Text),
            new Border { Margin = new Thickness(0, 0, 6, 0), Child = FeedbackButton.Create() });
        Grid.SetRow(footer, 1);
        return new Grid
        {
            RowDefinitions = new RowDefinitions("*,Auto"),
            Margin = new Thickness(0, 12, 0, 0),
            Children = { scroll, footer },
        };
    }

    /// <summary>공지 탭을 열 때: 읽지 않은 공지에 NEW를 붙여 보여 준다. 읽음은 본문을 펼칠 때 저장한다(MarkNoticeRead).</summary>
    private void OpenNotices()
    {
        RebuildNotices(NoticeBoard.Current);
        RefreshNewDot();
    }

    /// <summary>본문을 펼친 공지를 읽음으로 저장한다. 모두 읽으면 탭의 빨간 점이 꺼진다.</summary>
    private void MarkNoticeRead(string id)
    {
        if (_working.ReadNotices.Contains(id)) return;
        _working.ReadNotices.Add(id);
        Commit();
        RefreshNewDot();
    }

    private void RebuildNotices(IReadOnlyList<Notice> notices)
    {
        _noticeList.Children.Clear();
        if (notices.Count == 0)
        {
            var empty = Label(Loc.T("아직 공지가 없어요", "No news yet"), GameArt.FontBody, GameArt.SubText);
            empty.Margin = new Thickness(4, 8, 0, 0);
            _noticeList.Children.Add(empty);
            return;
        }
        foreach (var n in notices) _noticeList.Children.Add(NoticeCard(n, !_working.ReadNotices.Contains(n.Id)));
    }

    /// <summary>
    /// [NEW] 제목 ··· 날짜 ▾ / 본문 / (있으면) 오른쪽 아래 버튼.
    /// 처음에는 제목 줄만 보이고, 제목 줄을 누르면 본문과 버튼이 펼쳐진다. 다시 누르면 접힌다.
    /// 처음 펼치면 읽은 공지가 되어 NEW가 사라진다.
    /// </summary>
    private Control NoticeCard(Notice notice, bool fresh)
    {
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto") };
        Border? badge = null;
        if (fresh)
        {
            // 냥뽑기 결과의 NEW와 같은 빨간 알약.
            badge = new Border
            {
                Background = GameArt.Brush(GameArt.NewBadge), CornerRadius = new CornerRadius(9), Padding = new Thickness(7, 1),
                Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = "NEW", FontSize = 10.5, FontWeight = FontWeight.Bold, Foreground = GameArt.Brush(Colors.White) },
            };
            head.Children.Add(badge);
        }
        var title = Label(notice.Title, GameArt.FontTitle, GameArt.Text, FontWeight.Bold);
        title.TextWrapping = TextWrapping.Wrap;
        title.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(title, 1);
        head.Children.Add(title);
        var date = Label(notice.Date.ToString(Loc.T("yyyy. M. d.", "MMM d, yyyy"), CultureInfo.InvariantCulture), GameArt.FontNote, GameArt.SubText);
        date.Margin = new Thickness(12, 0, 0, 0);
        date.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(date, 2);
        head.Children.Add(date);
        var arrow = Label("▾", GameArt.FontBody, GameArt.SubText);
        arrow.Margin = new Thickness(10, 0, 0, 0);
        arrow.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(arrow, 3);
        head.Children.Add(arrow);

        var body = Label(notice.Body, GameArt.FontBody, GameArt.Text);
        body.TextWrapping = TextWrapping.Wrap;
        body.LineHeight = 20;

        var content = new StackPanel { Margin = new Thickness(16, 0, 16, 14), Children = { body } };
        if (notice.Link is { } link)
        {
            var button = new GameButton(link.Label, primary: true)
            {
                Icon = BrandIcons.Find(link.Icon), HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0),
            };
            button.Click += (_, _) => ExternalLinks.Open(ExternalLinks.WithAppLanguage(link.Url));
            content.Children.Add(button);
        }

        // 여백까지 눌리도록 안쪽 여백은 카드 대신 제목 줄이 갖고, 투명하게 칠한다.
        var toggle = new Border
        {
            Background = Brushes.Transparent, Padding = new Thickness(16, 12), Cursor = new Cursor(StandardCursorType.Hand), Child = head,
        };
        void ShowOpen(bool open)
        {
            content.IsVisible = open;
            arrow.Text = open ? "▴" : "▾";
        }
        toggle.PointerReleased += (_, e) =>
        {
            if (e.InitialPressMouseButton != MouseButton.Left || !new Rect(toggle.Bounds.Size).Contains(e.GetPosition(toggle))) return;
            bool open = _openNotices.Add(notice.Id);
            if (!open) _openNotices.Remove(notice.Id);
            ShowOpen(open);
            if (!open) return;
            if (badge is not null) badge.IsVisible = false;
            MarkNoticeRead(notice.Id);
        };
        ShowOpen(_openNotices.Contains(notice.Id));
        return new CardPanel { Padding = new Thickness(0), Child = new StackPanel { Children = { toggle, content } } };
    }

    /// <summary>창이 열린 뒤 홈페이지에서 공지가 새로 왔다.</summary>
    private void OnNoticesChanged(object? sender, EventArgs e)
    {
        if (_page == Page.Notices) OpenNotices();
        else RefreshNewDot();
    }

    // ───────────────────────── 데이터 ↔ 화면 ─────────────────────────

    private void LoadAll()
    {
        _loading = true;
        try
        {
            if (_working.Runners.All(r => r.Id != _selectedId)) _selectedId = _working.Runners.FirstOrDefault()?.Id ?? "cpu";
            BuildRunnerCards();
            _hideFullScreen.IsChecked = _working.HideInFullScreen;
            _hideFromCapture.IsChecked = _working.HideFromCapture;
            _menuBarFish.IsChecked = _working.ShowFishInMenuBar;
            _language.SelectedIndex = Array.FindIndex(Languages, l => l.Language == Loc.Parse(_working.Language));
            LoadMonitors();
        }
        finally
        {
            _loading = false;
        }
        RefreshAllViews();
    }

    private void RefreshAllViews()
    {
        RefreshCards();
        RefreshShop();
        UpdateTrialBar();
        // 기록을 보는 중에 표시 여부가 바뀌면 표의 "(숨김)"도 따라가게 한다.
        if (_page == Page.Profile) BuildRunnerStatRows();
        if (_page == Page.Closet) RefreshCloset();
        // 트레이 메뉴에서 스킨·표시 여부를 바꿔도 썰매 보너스 줄이 따라가게 한다.
        RefreshLimited();
    }

    private void LoadMonitors()
    {
        bool wasLoading = _loading;
        _loading = true;
        try
        {
            _monitorItems = ScreenCatalog.List(Screens).ToList();
            _monitor.ItemsSource = _monitorItems.Select(m => m.Label).ToList();
            // 저장된 모니터가 지금 없으면(분리됨) 실제로 쓰이는 주 모니터를 선택해 보여준다.
            // 모든 모니터인데 지금 한 대뿐이면 목록에 그 항목이 없으니, 역시 그 한 대(주 모니터)가 선택된다.
            string? current = ScreenCatalog.IsAll(_working.MonitorDeviceName) && _monitorItems.Any(m => m.Key == ScreenCatalog.AllMonitorsKey)
                ? ScreenCatalog.AllMonitorsKey
                : ScreenCatalog.Resolve(Screens, _working.MonitorDeviceName) is { } s ? _platform.ScreenKey(s) : null;
            int index = _monitorItems.FindIndex(m => m.Key == current);
            _monitor.SelectedIndex = index >= 0 ? index : _monitorItems.Count > 0 ? 0 : -1;
        }
        finally
        {
            _loading = wasLoading;
        }
    }

    private void RefreshWallet()
    {
        long fish = _rewards.Fish;
        _header.SetWallet(Math.Max(0, fish - _heldRefund), _rewards.NextFishProgress, _rewards.SecondsPerFish);
        if (fish == _lastFish) return;
        _lastFish = fish;
        // 생선이 늘면 잠긴 칸이 "살 수 있음"으로, 입어 보던 색의 사기 버튼이 켜짐으로 바뀔 수 있다.
        RefreshShop();
        if (_trial is not null) UpdateTrialBar();
        if (_page == Page.Closet) RefreshCloset();
        if (_page == Page.Gacha) RefreshGacha();
        if (_page == Page.Limited) RefreshLimited();
    }

    private void SetEnabled(string id, bool enabled) => EditRunner(id, r => r.Enabled = enabled);

    private void EditRunner(string id, Action<RunnerConfig> change)
    {
        if (_loading) return;
        var r = _working.Runners.FirstOrDefault(x => x.Id == id);
        if (r is null) return;
        change(r);
        CommitAndRefresh();
    }

    private void CommitAndRefresh()
    {
        Commit();
        RefreshCards();
        RefreshShop();
        RefreshLimited();
    }

    private void Commit() => _store.Update(_working.Clone());

    private void OnStoreChanged(object? sender, EventArgs e)
    {
        // 내가 방금 저장한 값이면 화면과 같으므로, 창 밖에서 바뀔 수 있는 값(표시 여부, 개발용 트레이의 스킨)만
        // 비교해서 다를 때만 다시 읽는다. 다시 읽지 않으면 이 창이 들고 있던 옛 값으로 다음 저장 때 덮어쓴다.
        var current = _store.Current;
        bool differs = current.Runners.Count != _working.Runners.Count ||
                       current.Runners.Zip(_working.Runners).Any(p =>
                           p.First.Enabled != p.Second.Enabled || p.First.Skin != p.Second.Skin);
        if (!differs) return;
        _working = current.Clone();
        LoadAll();
    }

    private void OnRewardsChanged(object? sender, EventArgs e)
    {
        _lastFish = -1; // 생선을 썼으니 지갑과 칸 상태를 바로 다시 그린다
        RefreshWallet();
        RefreshCards();
        RefreshGacha();
        RefreshLimited();
    }

    public static string RunnerName(RunnerConfig r) => $"{MetricName(r.Metric)} {SpriteRegistry.Get(r.SpriteId).DisplayName}";

    public static string MetricName(MetricKind m) => m switch
    {
        MetricKind.Cpu => "CPU",
        MetricKind.Memory => Loc.T("메모리", "Memory"),
        _ => m.ToString(),
    };
}
