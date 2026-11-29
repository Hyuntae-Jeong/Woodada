using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Woodada.Settings;

namespace Woodada.UI;

/// <summary>설정 창에서 쓰는 작은 창들. 두 OS에서 똑같이 보이도록 직접 만든다.</summary>
internal static class Dialogs
{
    /// <summary>예/아니요를 묻는다.</summary>
    public static Task<bool> ConfirmAsync(Window owner, string title, string message)
    {
        var dialog = NewDialog(title, 380);
        var yes = DialogButton(Loc.T("예", "Yes"), primary: true);
        var no = DialogButton(Loc.T("아니요", "No"), primary: false);
        yes.Click += (_, _) => dialog.Close(true);
        no.Click += (_, _) => dialog.Close(false);
        dialog.Content = DialogBody(
            new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, FontSize = GameArt.FontLarge, Foreground = GameArt.Brush(GameArt.Text) },
            yes, no);
        dialog.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) dialog.Close(false);
        };
        return dialog.ShowDialog<bool>(owner);
    }

    /// <summary>
    /// 점 목록으로 된 안내 창. 확인 하나만 있다.
    /// note가 있으면 목록 끝에 연한 글씨로 덧붙인다(예외나 참고처럼 덜 중요한 내용).
    /// </summary>
    public static Task ShowInfoAsync(Window owner, string title, IReadOnlyList<string> points, string? note = null)
    {
        var dialog = NewDialog(title, 380);
        var ok = DialogButton(Loc.T("확인", "OK"), primary: true);
        ok.Click += (_, _) => dialog.Close();

        var list = new StackPanel { Spacing = 10 };
        foreach (string point in points) list.Children.Add(Bullet(point, GameArt.Text));
        if (note is not null) list.Children.Add(Bullet(note, GameArt.SubText));

        dialog.Content = DialogBody(list, ok);
        dialog.KeyDown += (_, e) =>
        {
            if (e.Key is Key.Escape or Key.Enter) dialog.Close();
        };
        return dialog.ShowDialog(owner);
    }

    private static Control Bullet(string text, Color color)
    {
        // 점도 본문과 같은 줄 높이를 줘야 첫 줄 가운데에 온다.
        double lineHeight = GameArt.FontLarge * 1.5;
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("14,*") };
        row.Children.Add(new TextBlock { Text = "•", FontSize = GameArt.FontLarge, LineHeight = lineHeight, Foreground = GameArt.Brush(color) });
        var body = new TextBlock
        {
            Text = KeepWordsTogether(text), TextWrapping = TextWrapping.Wrap, FontSize = GameArt.FontLarge,
            Foreground = GameArt.Brush(color), LineHeight = lineHeight,
        };
        Grid.SetColumn(body, 1);
        row.Children.Add(body);
        return row;
    }

    /// <summary>
    /// 한글은 글자마다 줄을 바꿀 수 있어서 "많|이"처럼 낱말 가운데서 잘린다.
    /// 띄어쓰기 사이 글자들을 보이지 않는 이음표(U+2060)로 묶어 띄어쓰기에서만 줄이 바뀌게 한다.
    /// </summary>
    private static string KeepWordsTogether(string text)
    {
        var sb = new System.Text.StringBuilder(text.Length * 2);
        for (int i = 0; i < text.Length; i++)
        {
            sb.Append(text[i]);
            if (i + 1 < text.Length && !char.IsWhiteSpace(text[i]) && !char.IsWhiteSpace(text[i + 1])
                && !char.IsHighSurrogate(text[i]))
                sb.Append('\u2060');
        }
        return sb.ToString();
    }

    /// <summary>
    /// 나만의 색 칸의 색을 고른다. 취소하면 null.
    /// 색깔 바퀴 가운데서 고양이가 고른 색으로 달리고, 아래 막대로 진하기·밝기를 맞춘다. 색 코드 칸을 누르면 직접 칠 수 있다.
    /// </summary>
    /// <param name="slotIndex">0부터 센 칸 번호.</param>
    /// <param name="recolor">10칸을 다 열어서 산 칸의 색을 바꾸는 중인지. 아니면 새 칸을 사는 중이다.</param>
    /// <param name="price">확인 버튼을 누르면 쓰는 생선 수. 버튼이 "생선 N개로 사기/바꾸기"가 되고, fish가 모자라면 눌리지 않는다.</param>
    public static Task<string?> PickColorAsync(Window owner, string initialHex, int slotIndex, bool recolor, int price, long fish) =>
        NewColorPicker(initialHex, slotIndex, recolor, price, fish).ShowDialog<string?>(owner);

    private static Window NewColorPicker(string initialHex, int slotIndex, bool recolor, int price, long fish)
    {
        int n = slotIndex + 1;
        var dialog = NewDialog(recolor ? Loc.T($"나만의 색 {n}번 칸 색 바꾸기", $"Recolor My color {n}") : Loc.T($"나만의 색 {n}번 칸", $"My color {n}"), 380);
        var color = new PickedColor(ColorUtil.Parse(initialHex, Colors.Black));

        var wheel = new ColorWheel(color) { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 6) };
        var hex = new HexChip(color);
        var saturation = new PawSlider(color, c => c.Saturation, (c, v) => c.Set(saturation: v),
            c => (HsvColor.ToRgb(c.Hue, 0, c.Value), HsvColor.ToRgb(c.Hue, 1, c.Value)));
        var brightness = new PawSlider(color, c => c.Value, (c, v) => c.Set(value: v),
            c => (Colors.Black, HsvColor.ToRgb(c.Hue, c.Saturation, 1)));

        var content = new StackPanel
        {
            Children =
            {
                wheel,
                SliderLabel(Loc.T("진하기", "Vividness"), hex),
                saturation,
                SliderLabel(Loc.T("밝기", "Brightness"), null),
                brightness,
                ColorNote(recolor, price),
            },
        };

        var ok = DialogButton("", primary: true);
        ok.IsEnabled = fish >= price;
        string cost = GameArt.FormatCount(price);
        ok.Text = !ok.IsEnabled
            ? Loc.T($"생선 {GameArt.FormatCount(price - fish)}개 부족", $"{GameArt.FormatCount(price - fish)} fish short")
            : recolor ? Loc.T($"생선 {cost}개로 바꾸기", $"Change for {cost} fish")
            : Loc.T($"생선 {cost}개로 사기", $"Buy for {cost} fish");
        var cancel = DialogButton(Loc.T("취소", "Cancel"), primary: false);
        ok.Click += (_, _) => dialog.Close(ColorUtil.ToHex(color.Color));
        cancel.Click += (_, _) => dialog.Close(null);
        dialog.Content = DialogBody(content, ok, cancel);
        dialog.KeyDown += (_, e) =>
        {
            if (hex.Editing) return; // 코드를 치는 동안의 Enter·Esc는 코드 칸 몫이다
            // 사기·바꾸기 모두 생선이 나가니 Enter로는 닫지 않고, 버튼을 눌러야만 한다.
            if (e.Key == Key.Escape) dialog.Close(null);
        };
        return dialog;
    }

    private static Control SliderLabel(string text, Control? right)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(2, 10, 0, 4), MinHeight = 24 };
        row.Children.Add(new TextBlock
        {
            Text = text, FontSize = GameArt.FontBody, FontWeight = FontWeight.SemiBold,
            Foreground = GameArt.Brush(GameArt.SubText), VerticalAlignment = VerticalAlignment.Center,
        });
        if (right is not null)
        {
            Grid.SetColumn(right, 1);
            row.Children.Add(right);
        }
        return row;
    }

    // 주의(잠김)는 주황 점선 쪽지, 10칸을 다 연 뒤에는 초록 쪽지.
    private static readonly Color LockInk = Color.FromRgb(0x7A, 0x4A, 0x12);
    private static readonly Color LockIcon = Color.FromRgb(0xB5, 0x65, 0x1D);
    private static readonly Color LockBack = Color.FromRgb(0xFF, 0xFA, 0xF2);
    private static readonly Color LockLine = Color.FromRgb(0xF0, 0xB9, 0x79);
    private static readonly Color FreeInk = Color.FromRgb(0x2F, 0x6B, 0x47);
    private static readonly Color FreeBack = Color.FromRgb(0xF2, 0xFB, 0xF5);
    private static readonly Color FreeLine = Color.FromRgb(0x9F, 0xD4, 0xB4);

    private static readonly FontFamily KoreanFont = new(OperatingSystem.IsMacOS() ? "Apple SD Gothic Neo" : "Malgun Gothic");

    /// <summary>새 칸이면 "한 번 사면 10칸을 다 열기 전까지 못 바꾼다"는 쪽지, 다 열었으면 생선 price개로 언제든 바꿀 수 있다는 쪽지.</summary>
    private static Control ColorNote(bool recolor, int price)
    {
        var ink = recolor ? FreeInk : LockInk;
        var text = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap, FontSize = GameArt.FontBody, LineHeight = GameArt.FontBody * 1.5,
            Foreground = GameArt.Brush(ink), VerticalAlignment = VerticalAlignment.Center,
        };
        if (recolor)
        {
            text.Text = KeepWordsTogether(Loc.T($"10칸을 모두 열어서 이 칸 색은 언제든 생선 {GameArt.FormatCount(price)}개로 바꿀 수 있어요.",
                $"All 10 slots are open, so you can change this color anytime for {GameArt.FormatCount(price)} fish."));
        }
        else
        {
            // 굵은 글씨가 한글로 시작하면 기본 글꼴의 한글 대체 글꼴이 굵기를 놓쳐 첫 낱말이 얇게 나온다.
            // 한글이 든 글꼴을 직접 지정해 대체 글꼴을 거치지 않게 한다.
            if (Loc.Korean) text.FontFamily = KoreanFont;
            text.Inlines = new InlineCollection
            {
                new Run(KeepWordsTogether(Loc.T("한 번 사면 ", "Once you buy it, this color stays "))),
                new Run(KeepWordsTogether(Loc.T("나만의 색 10칸을 모두 열기 전까지", "until all 10 My colors are open"))) { FontWeight = FontWeight.Bold },
                new Run(KeepWordsTogether(Loc.T(" 이 칸 색은 바꿀 수 없어요.", ". Pick carefully!"))),
            };
        }
        var icon = new LockIconView(recolor ? FreeInk : LockIcon, open: recolor) { Width = 13, Height = 14, VerticalAlignment = VerticalAlignment.Center };
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Margin = new Thickness(12, 9) };
        row.Children.Add(icon);
        Grid.SetColumn(text, 1);
        text.Margin = new Thickness(9, 0, 0, 0);
        row.Children.Add(text);

        var frame = new Avalonia.Controls.Shapes.Rectangle
        {
            RadiusX = 12, RadiusY = 12,
            Fill = GameArt.Brush(recolor ? FreeBack : LockBack),
            Stroke = GameArt.Brush(recolor ? FreeLine : LockLine), StrokeThickness = 2,
            StrokeDashArray = new Avalonia.Collections.AvaloniaList<double> { 2.5, 2 },
        };
        return new Grid { Margin = new Thickness(0, 14, 0, 0), Children = { frame, row } };
    }

    /// <summary>쪽지의 자물쇠. 열려 있으면 고리 한쪽이 들린다.</summary>
    private sealed class LockIconView(Color color, bool open) : Control
    {
        public override void Render(DrawingContext ctx)
        {
            if (!open)
            {
                GameArt.DrawLock(ctx, new Rect(Bounds.Size), color);
                return;
            }
            double w = Bounds.Width, h = Bounds.Height;
            var shackle = new StreamGeometry();
            using (var g = shackle.Open())
            {
                g.BeginFigure(new Point(w * 0.25, h * 0.45), false);
                g.LineTo(new Point(w * 0.25, h * 0.28));
                g.ArcTo(new Point(w * 0.78, h * 0.2), new Size(w * 0.28, h * 0.25), 0, false, SweepDirection.Clockwise);
                g.EndFigure(false);
            }
            ctx.DrawGeometry(null, new Pen(GameArt.Brush(color), Math.Max(1.5, w * 0.16)), shackle);
            GameArt.FillRound(ctx, new Rect(0, h * 0.42, w, h * 0.58), w * 0.18, color);
        }
    }

    private static Window NewDialog(string title, double width) => new()
    {
        Title = title,
        Width = width,
        SizeToContent = SizeToContent.Height,
        CanResize = false,
        CanMinimize = false,
        CanMaximize = false,
        ShowInTaskbar = false,
        WindowStartupLocation = WindowStartupLocation.CenterOwner,
        Background = GameArt.Brush(GameArt.Background),
        Icon = AppIcon.Window,
    };

    private static Control DialogBody(Control content, params GameButton[] actions)
    {
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8,
            Margin = new Thickness(0, 16, 0, 0),
        };
        buttons.Children.AddRange(actions);
        return new StackPanel { Margin = new Thickness(20, 18, 20, 16), Children = { content, buttons } };
    }

    public static GameButton DialogButton(string text, bool primary) => new(text, primary) { MinWidth = 80 };
}

/// <summary>화면 오른쪽 아래에 잠깐 떴다 사라지는 알림. 누르면 onClick을 부르고 닫힌다.</summary>
internal static class Toast
{
    private static readonly TimeSpan ShowFor = TimeSpan.FromSeconds(6);

    public static void Show(string title, string message, Action? onClick = null)
    {
        var body = new Border
        {
            Background = GameArt.Brush(GameArt.Card),
            BorderBrush = GameArt.Brush(GameArt.CardBorder),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16, 12),
            Cursor = onClick is null ? Cursor.Default : new Cursor(StandardCursorType.Hand),
            Child = new StackPanel
            {
                Spacing = 2,
                Children =
                {
                    new TextBlock { Text = title, FontWeight = FontWeight.Bold, FontSize = GameArt.FontLarge, Foreground = GameArt.Brush(GameArt.Text) },
                    new TextBlock { Text = message, FontSize = GameArt.FontBody, Foreground = GameArt.Brush(GameArt.SubText), TextWrapping = TextWrapping.Wrap, MaxWidth = 300 },
                },
            },
        };
        var window = new Window
        {
            Title = title,
            SystemDecorations = SystemDecorations.None,
            Topmost = true,
            ShowInTaskbar = false,
            ShowActivated = false,
            CanResize = false,
            SizeToContent = SizeToContent.WidthAndHeight,
            Background = Brushes.Transparent,
            TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent },
            WindowStartupLocation = WindowStartupLocation.Manual,
            Position = new PixelPoint(-32000, -32000),
            Content = body,
        };
        bool closed = false;
        window.Closed += (_, _) => closed = true;
        void CloseOnce()
        {
            if (!closed) window.Close();
        }
        body.PointerReleased += (_, _) =>
        {
            onClick?.Invoke();
            CloseOnce();
        };
        // 크기가 정해진 뒤에 화면 오른쪽 아래(작업표시줄·독 위)로 옮긴다.
        window.Opened += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            if (window.Screens.Primary is not { } screen) return;
            double s = window.DesktopScaling > 0 ? window.DesktopScaling : 1;
            var area = screen.WorkingArea;
            int margin = (int)(16 * s);
            window.Position = new PixelPoint(
                area.Right - (int)(window.Bounds.Width * s) - margin,
                area.Bottom - (int)(window.Bounds.Height * s) - margin);
        }, DispatcherPriority.Background);
        window.Show();
        DispatcherTimer.RunOnce(CloseOnce, ShowFor);
    }
}

/// <summary>앱 아이콘(Woodada.ico). 창과 Windows 트레이가 함께 쓴다.</summary>
internal static class AppIcon
{
    private static WindowIcon? _icon;

    public static WindowIcon Window => _icon ??= Load();

    public static WindowIcon Load() => FromResource("Woodada.ico");

    /// <summary>macOS 메뉴 막대 아이콘. 검정 + 투명 템플릿이라 macOS가 막대 색에 맞춰 칠한다.</summary>
    public static WindowIcon LoadMenuBarTemplate() => FromResource("MenuBarTemplate.png");

    private static WindowIcon FromResource(string name)
    {
        using var stream = typeof(AppIcon).Assembly.GetManifestResourceStream(name)
                           ?? throw new InvalidOperationException($"리소스 없음: {name}");
        return new WindowIcon(stream);
    }
}
