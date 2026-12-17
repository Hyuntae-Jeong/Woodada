using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace Woodada.UI;

/// <summary>
/// 한정 판매 카드의 무대: 스킨 하나가 제자리 달리기를 한다(SkinRunnerView).
/// 데려온 공개 스킨이면 도감 칸(DexSlot)처럼 마우스를 올렸을 때 "프로필 보기" 덮개가 뜨고, 누르면 홈페이지 프로필(docs/cats/)이 열린다.
/// 도감 칸은 칸 전체를 누르지만 여기는 무대만 누른다. 같은 카드에 "데려오기" 버튼이 있어서다.
/// </summary>
internal sealed class ProfileStage : Border
{
    private bool _linkable;
    private bool _hover;

    public ProfileStage(SkinRunnerView view)
    {
        View = view;
        CornerRadius = new CornerRadius(7);
        ClipToBounds = true;
        // 무대 그림은 직접 그리는 컨트롤이라, 바탕이 있어야 무대 어디를 눌러도 잡힌다.
        Background = Brushes.Transparent;
        Child = view;
    }

    public SkinRunnerView View { get; }

    /// <summary>프로필을 열 수 있는지. 데려왔고 홈페이지에 프로필이 있는(공개한) 스킨일 때만 켠다.</summary>
    public bool Linkable
    {
        get => _linkable;
        set
        {
            if (_linkable == value) return;
            _linkable = value;
            Cursor = value ? new Cursor(StandardCursorType.Hand) : null;
            ApplyHover();
        }
    }

    protected override void OnPointerEntered(PointerEventArgs e)
    {
        base.OnPointerEntered(e);
        _hover = true;
        ApplyHover();
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        _hover = false;
        ApplyHover();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (!_linkable || e.InitialPressMouseButton != MouseButton.Left) return;
        if (!new Rect(Bounds.Size).Contains(e.GetPosition(this))) return;
        // 주소는 누를 때 만든다. 창을 연 뒤 언어를 바꿔도 지금 언어로 열린다.
        if (ExternalLinks.SkinProfileUrl(View.Skin) is { } url) ExternalLinks.Open(url);
    }

    private void ApplyHover()
    {
        View.LinkHover = _hover && _linkable;
        View.InvalidateVisual();
    }
}
