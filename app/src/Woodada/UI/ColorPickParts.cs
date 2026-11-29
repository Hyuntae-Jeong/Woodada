using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using Woodada.Settings;
using Woodada.Sprites;

namespace Woodada.UI;

/// <summary>
/// 색 고르기 창이 함께 보는 색. 색깔(H)·진하기(S)·밝기(V)를 따로 들고 있어서
/// 진하기나 밝기를 0까지 내려도 색깔 위치를 잃지 않는다.
/// </summary>
internal sealed class PickedColor
{
    public double Hue { get; private set; }
    public double Saturation { get; private set; }
    public double Value { get; private set; }

    public event Action? Changed;

    public PickedColor(Color start) => SetColor(start, notify: false);

    public Color Color => HsvColor.ToRgb(Hue, Saturation, Value);

    public void Set(double? hue = null, double? saturation = null, double? value = null)
    {
        if (hue is { } h) Hue = (h % 360 + 360) % 360;
        if (saturation is { } s) Saturation = Math.Clamp(s, 0, 1);
        if (value is { } v) Value = Math.Clamp(v, 0, 1);
        Changed?.Invoke();
    }

    /// <summary>직접 넣은 색으로 바꾼다. 회색처럼 색깔이 없는 색이면 지금 색깔 위치는 그대로 둔다.</summary>
    public void SetColor(Color c, bool notify = true)
    {
        var hsv = c.ToHsv();
        if (hsv.S > 0.001 && hsv.V > 0.001) Hue = hsv.H;
        Saturation = hsv.V > 0.001 ? hsv.S : Saturation;
        Value = hsv.V;
        if (notify) Changed?.Invoke();
    }

    /// <summary>"#F4A261", "f4a261", "#fa6"처럼 넣은 코드를 읽는다. 이름(red)이나 투명도는 받지 않는다.</summary>
    public static bool TryParseHex(string? text, out Color color)
    {
        color = default;
        string s = (text ?? "").Trim().TrimStart('#');
        if (s.Length == 3) s = string.Concat(s.Select(ch => $"{ch}{ch}"));
        if (s.Length != 6 || !s.All(Uri.IsHexDigit)) return false;
        color = Color.FromRgb(
            Convert.ToByte(s[..2], 16), Convert.ToByte(s[2..4], 16), Convert.ToByte(s[4..], 16));
        return true;
    }
}

/// <summary>
/// 색깔 바퀴. 바퀴를 누르거나 끌면 색깔(H)이 바뀌고, 가운데 동그라미 안에서 고양이가 고른 색으로 제자리 달리기를 한다.
/// 바퀴 색은 지금 진하기·밝기를 조금 따라가서, 파스텔을 고를 땐 바퀴도 파스텔이 된다.
/// </summary>
internal sealed class ColorWheel : Control
{
    private const int Segments = 120;
    private const double RingWidth = 30;
    private const double Gap = 6;      // 바퀴 안쪽 흰 띠
    private const double Inset = 8;    // 흰 띠 안쪽 여백(받침과 사이)

    private readonly PickedColor _color;
    private readonly TreadmillRunner _runner = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private bool _dragging;

    public ColorWheel(PickedColor color)
    {
        _color = color;
        Width = Height = 236;
        Cursor = new Cursor(StandardCursorType.Hand);
        _color.Changed += InvalidateVisual;
        _timer.Tick += (_, _) => InvalidateVisual();
        AttachedToVisualTree += (_, _) => _timer.Start();
        DetachedFromVisualTree += (_, _) => _timer.Stop();
    }

    private Point Center => new(Bounds.Width / 2, Bounds.Height / 2);
    private double Outer => Math.Min(Bounds.Width, Bounds.Height) / 2 - 2;
    private double Inner => Outer - RingWidth;

    // 색깔 0°는 12시, 시계 방향으로 돈다.
    private static Point OnCircle(Point c, double radius, double hue)
    {
        double a = (hue - 90) * Math.PI / 180;
        return new Point(c.X + Math.Cos(a) * radius, c.Y + Math.Sin(a) * radius);
    }

    public override void Render(DrawingContext ctx)
    {
        var c = Center;
        double mid = (Outer + Inner) / 2;
        // 바퀴: 칸마다 조금씩 겹치게 호를 그어서 이음매가 보이지 않게 한다.
        double ringS = Math.Max(0.35, _color.Saturation), ringV = Math.Max(0.55, _color.Value);
        double step = 360.0 / Segments;
        for (int i = 0; i < Segments; i++)
        {
            double from = i * step, to = from + step * 1.6;
            var arc = new StreamGeometry();
            using (var g = arc.Open())
            {
                g.BeginFigure(OnCircle(c, mid, from), false);
                g.ArcTo(OnCircle(c, mid, to), new Size(mid, mid), 0, false, SweepDirection.Clockwise);
                g.EndFigure(false);
            }
            var color = HsvColor.ToRgb(from + step / 2, ringS, ringV);
            ctx.DrawGeometry(null, new Pen(GameArt.Brush(color), RingWidth, lineCap: PenLineCap.Flat), arc);
        }

        // 흰 띠 + 고양이 받침. 고른 색이 받침과 비슷하면 어두운 받침을 깐다.
        var picked = _color.Color;
        ctx.DrawEllipse(Brushes.White, null, c, Inner - 0.5, Inner - 0.5);
        double back = Inner - Gap - Inset;
        ctx.DrawEllipse(GameArt.Brush(GameArt.SwatchBackFor(picked)), null, c, back, back);

        using (ctx.PushClip(new RoundedRect(new Rect(c.X - back, c.Y - back, back * 2, back * 2), back)))
        {
            double scaling = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
            _runner.Draw(ctx, c.X, c.Y + back * 0.42, back * 0.95, RunnerSkin.None, picked, usage: 25, scaling);
        }

        // 손잡이: 고른 색깔 자리에 고른 색으로 칠한 동그라미.
        var knob = OnCircle(c, mid, _color.Hue);
        ctx.DrawEllipse(null, new Pen(GameArt.Brush(Color.FromArgb(40, 0, 0, 0)), 1), knob, 16, 16);
        ctx.DrawEllipse(GameArt.Brush(picked), new Pen(Brushes.White, 4), knob, 13, 13);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var p = e.GetPosition(this);
        double d = Distance(p);
        // 바퀴와 흰 띠 근처만 받는다. 가운데 고양이를 눌러도 색이 튀지 않게.
        if (d < Inner - Gap - 4 || d > Outer + 6) return;
        _dragging = true;
        e.Pointer.Capture(this);
        PickAt(p);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_dragging) PickAt(e.GetPosition(this));
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        _dragging = false;
        e.Pointer.Capture(null);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _dragging = false;
    }

    private double Distance(Point p) => Math.Sqrt(Math.Pow(p.X - Center.X, 2) + Math.Pow(p.Y - Center.Y, 2));

    private void PickAt(Point p)
    {
        double angle = Math.Atan2(p.Y - Center.Y, p.X - Center.X) * 180 / Math.PI + 90;
        _color.Set(hue: angle);
    }
}

/// <summary>진하기·밝기 막대. 막대에는 지금 색깔로 바뀌어 가는 모습을 깔고, 손잡이는 고른 색 발바닥이다.</summary>
internal sealed class PawSlider : Control
{
    private const double TrackHeight = 16;
    private const double Thumb = 13;

    private readonly PickedColor _color;
    private readonly Func<PickedColor, double> _get;
    private readonly Action<PickedColor, double> _set;
    private readonly Func<PickedColor, (Color From, Color To)> _track;
    private bool _dragging;

    public PawSlider(PickedColor color, Func<PickedColor, double> get, Action<PickedColor, double> set,
        Func<PickedColor, (Color From, Color To)> track)
    {
        _color = color;
        _get = get;
        _set = set;
        _track = track;
        Height = Thumb * 2 + 2;
        Cursor = new Cursor(StandardCursorType.Hand);
        Focusable = true;
        _color.Changed += InvalidateVisual;
    }

    private double Left => Thumb;
    private double Right => Bounds.Width - Thumb;

    public override void Render(DrawingContext ctx)
    {
        double cy = Bounds.Height / 2;
        ctx.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        var (from, to) = _track(_color);
        var brush = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0.5, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 0.5, RelativeUnit.Relative),
            GradientStops = { new GradientStop(from, 0), new GradientStop(to, 1) },
        };
        var track = new Rect(0, cy - TrackHeight / 2, Bounds.Width, TrackHeight);
        ctx.DrawRectangle(brush, new Pen(GameArt.Brush(Color.FromArgb(16, 0, 0, 0)), 1), track, TrackHeight / 2, TrackHeight / 2);

        // 손잡이: 옅은 그림자 + 흰 동그라미 + 고른 색 테두리 + 말랑 젤리 발바닥.
        var center = new Point(Left + (Right - Left) * _get(_color), cy);
        var ink = PawInk(_color.Color);
        ctx.DrawEllipse(GameArt.Brush(Color.FromArgb(46, 0, 0, 0)), null, center + new Point(0, 1), Thumb + 0.5, Thumb + 0.5);
        ctx.DrawEllipse(Brushes.White, null, center, Thumb, Thumb);
        ctx.DrawEllipse(null, new Pen(GameArt.Brush(ColorUtil.WithAlpha(ink, 230)), 1.6), center, Thumb - 1.4, Thumb - 1.4);
        DrawPaw(ctx, center, ink);
    }

    /// <summary>하양에 가까운 색은 흰 손잡이에 묻히니 조금 어둡게 찍는다.</summary>
    private static Color PawInk(Color c) =>
        ColorUtil.Luminance(c) > 0.82 ? ColorUtil.Mix(c, Color.FromRgb(96, 105, 119), 0.45) : c;

    // 발바닥은 26×26 칸(가운데 13,13)에 그린 설계를 손잡이 가운데로 옮겨 그린다.
    // 가운데는 위가 둥근 세모꼴 발바닥, 위로 비스듬히 벌어진 콩 모양 발가락 넷, 그리고 콩마다 작은 하이라이트.
    private static readonly Geometry PawPad = Geometry.Parse(
        "M13 11.6 C15.6 11.6 18.2 14 18.2 16.5 C18.2 18.5 16.6 19.4 15.3 19.4 C14.3 19.4 13.8 18.9 13 18.9 " +
        "C12.2 18.9 11.7 19.4 10.7 19.4 C9.4 19.4 7.8 18.5 7.8 16.5 C7.8 14 10.4 11.6 13 11.6 Z");
    private static readonly (double X, double Y, double Angle)[] Toes = { (7.6, 11.6, -25), (10.9, 8.2, -8), (15.1, 8.2, 8), (18.4, 11.6, 25) };
    private static readonly (double X, double Y)[] Shines = { (7.1, 10.9), (10.5, 7.4), (14.7, 7.4), (17.9, 10.9), (11.4, 13.6) };
    private static readonly IBrush Shine = new ImmutableSolidColorBrush(Colors.White, 0.65);

    private static void DrawPaw(DrawingContext ctx, Point c, Color color)
    {
        var b = GameArt.Brush(color);
        using var _ = ctx.PushTransform(Matrix.CreateTranslation(c.X - 13, c.Y - 13));
        ctx.DrawGeometry(b, null, PawPad);
        foreach (var (x, y, angle) in Toes)
        {
            var tilt = Matrix.CreateTranslation(-x, -y) * Matrix.CreateRotation(angle * Math.PI / 180) * Matrix.CreateTranslation(x, y);
            using (ctx.PushTransform(tilt))
                ctx.DrawEllipse(b, null, new Point(x, y), 1.75, 2.25);
        }
        foreach (var (x, y) in Shines)
            ctx.DrawEllipse(Shine, null, new Point(x, y), 0.7, 0.5);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        _dragging = true;
        e.Pointer.Capture(this);
        PickAt(e.GetPosition(this).X);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_dragging) PickAt(e.GetPosition(this).X);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        _dragging = false;
        e.Pointer.Capture(null);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _dragging = false;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        double step = e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? 0.1 : 0.01;
        if (e.Key == Key.Left) _set(_color, _get(_color) - step);
        else if (e.Key == Key.Right) _set(_color, _get(_color) + step);
        else return;
        e.Handled = true;
    }

    private void PickAt(double x) => _set(_color, Math.Clamp((x - Left) / Math.Max(1, Right - Left), 0, 1));
}

/// <summary>
/// 색 코드 칸. 평소에는 "#F4A261" 글자 칸이고, 누르면 그 자리에서 코드를 직접 칠 수 있다.
/// 치는 동안 올바른 코드가 되면 바로 고양이에 입혀 보고, Enter나 다른 곳을 누르면 끝난다. Esc는 치기 전 색으로 되돌린다.
/// </summary>
internal sealed class HexChip : Panel
{
    private static readonly FontFamily Mono = new("Menlo, Consolas, Courier New, monospace");
    private const double ChipWidth = 92;

    private readonly PickedColor _color;
    private readonly Border _chip;
    private readonly TextBlock _label;
    private readonly TextBox _box;
    private Color _beforeEdit;
    private bool _typing; // 치는 중에 바뀐 색으로 글자를 다시 쓰지 않게

    public HexChip(PickedColor color)
    {
        _color = color;
        HorizontalAlignment = HorizontalAlignment.Right;
        VerticalAlignment = VerticalAlignment.Center;

        _label = new TextBlock
        {
            FontFamily = Mono, FontSize = GameArt.FontNote, Foreground = GameArt.Brush(GameArt.SubText),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        _chip = new Border
        {
            Width = ChipWidth, Height = 24,
            Background = GameArt.Brush(GameArt.Card),
            BorderBrush = GameArt.Brush(GameArt.CardBorder), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Cursor = new Cursor(StandardCursorType.Ibeam),
            Child = _label,
        };
        ToolTip.SetTip(_chip, Loc.T("눌러서 색 코드를 직접 입력해요", "Click to type a color code"));
        _chip.PointerEntered += (_, _) => _chip.BorderBrush = GameArt.Brush(GameArt.Accent);
        _chip.PointerExited += (_, _) => _chip.BorderBrush = GameArt.Brush(GameArt.CardBorder);
        _chip.PointerReleased += (_, _) => BeginEdit();

        _box = new TextBox
        {
            Width = ChipWidth, Height = 24, MinHeight = 24,
            Padding = new Thickness(6, 2), FontFamily = Mono, FontSize = GameArt.FontNote,
            VerticalContentAlignment = VerticalAlignment.Center, HorizontalContentAlignment = HorizontalAlignment.Center,
            MaxLength = 7, IsVisible = false,
        };
        _box.TextChanged += (_, _) =>
        {
            if (!_box.IsVisible || !PickedColor.TryParseHex(_box.Text, out var c)) return;
            _typing = true;
            _color.SetColor(c);
            _typing = false;
        };
        _box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { EndEdit(keep: true); e.Handled = true; }
            else if (e.Key == Key.Escape) { EndEdit(keep: false); e.Handled = true; }
        };
        _box.LostFocus += (_, _) => EndEdit(keep: true);

        Children.Add(_chip);
        Children.Add(_box);
        _color.Changed += Refresh;
        Refresh();
    }

    public bool Editing => _box.IsVisible;

    private void Refresh()
    {
        string hex = ColorUtil.ToHex(_color.Color);
        _label.Text = hex;
        if (Editing && !_typing) _box.Text = hex;
    }

    private void BeginEdit()
    {
        _beforeEdit = _color.Color;
        _box.Text = ColorUtil.ToHex(_beforeEdit);
        _chip.IsVisible = false;
        _box.IsVisible = true;
        Dispatcher.UIThread.Post(() =>
        {
            _box.Focus();
            _box.SelectAll();
        });
    }

    private void EndEdit(bool keep)
    {
        if (!Editing) return;
        // 끝까지 올바른 코드가 아니었으면 치기 전 색으로 돌린다.
        if (!keep || !PickedColor.TryParseHex(_box.Text, out _)) _color.SetColor(_beforeEdit);
        _box.IsVisible = false;
        _chip.IsVisible = true;
        _chip.BorderBrush = GameArt.Brush(GameArt.CardBorder);
        Refresh();
    }
}
