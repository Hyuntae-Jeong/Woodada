// Copyright (c) 2026 Hyuntae Jeong. All rights reserved.
// 이 파일은 Woodada 스페셜 스킨 디자인으로, MIT License 적용 대상이 아닙니다. 사용 조건은 app/src/Woodada/Sprites/Skins/LICENSE를 보세요.
// This file is a Woodada special skin design and is NOT covered by the MIT License. See app/src/Woodada/Sprites/Skins/LICENSE.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Woodada;
using Woodada.Rewards;
using Woodada.UI;

namespace RevealPreview;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        Loc.Use(Loc.KoreanId);
        AppBuilder.Configure<PreviewApp>()
            .UsePlatformDetect()
            // 앱과 똑같이 CPU로 그린다(Woodada Program.BuildAvaloniaApp).
            .With(new Win32PlatformOptions { RenderingMode = new[] { Win32RenderingMode.Software } })
            .With(new AvaloniaNativePlatformOptions { RenderingMode = new[] { AvaloniaNativeRenderingMode.Software } })
            .LogToTrace()
            .StartWithClassicDesktopLifetime(args);
    }
}

internal sealed class PreviewApp : Application
{
    public override void Initialize()
    {
        RequestedThemeVariant = ThemeVariant.Light;
        Styles.Add(new FluentTheme());
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var args = desktop.Args ?? Array.Empty<string>();
            int shot = Array.IndexOf(args, "--shot"), video = Array.IndexOf(args, "--video");
            if (video >= 0 && video + 2 < args.Length)
            {
                // --video 폴더 이름 [초] [배율]: 홍보 영상용으로 한 장면을 1/30초씩 이어 진행하며 프레임을 모두 뜬다.
                Shots.Video(args[video + 1], args[video + 2],
                    video + 3 < args.Length ? double.Parse(args[video + 3], System.Globalization.CultureInfo.InvariantCulture) : 9,
                    video + 4 < args.Length ? double.Parse(args[video + 4], System.Globalization.CultureInfo.InvariantCulture) : 2);
                Environment.Exit(0);
            }
            else if (shot >= 0 && shot + 1 < args.Length)
            {
                Shots.Run(args[shot + 1], shot + 2 < args.Length ? args[shot + 2] : null);
                Environment.Exit(0);
            }
            else
            {
                desktop.MainWindow = new PreviewWindow();
            }
        }
        base.OnFrameworkInitializationCompleted();
    }
}

internal static class Candidates
{
    /// <summary>앱에 들어간 연출(SkinReveals). 스킨을 더하면 여기에 저절로 생긴다.</summary>
    /// 연출을 같이 쓰는 스킨(산타냥·루돌프냥)은 한 칸에 이름을 이어 적는다.
    public static readonly (string Name, string About, Func<SkinReveal> Make)[] Live = SkinReveals.All
        .Select(skin => (string.Join("·", SkinReveals.SharedWith(skin).Select(s => RewardCatalog.FindSkin(s)?.Name.ToString() ?? s.ToString())),
            "앱에 들어간 등장 연출", (Func<SkinReveal>)(() => SkinReveals.Create(skin)!)))
        .ToArray();

    /// <summary>새로 만들어 고르는 중인 연출. 아직 앱(SkinReveals)에 등록하지 않은 것을 여기에 넣어 본다.</summary>
    public static readonly (string Name, string About, Func<SkinReveal> Make)[] Drafts = { };

    /// <summary>크게 보이는 칸(앱에 들어간 것 + 새로 만든 것). 그 뒤는 지난 후보.</summary>
    public static int Featured => Live.Length + Drafts.Length;

    /// <summary>네온냥 연출을 고를 때 만든 지난 후보. 다음 스킨 연출을 만들 때 참고용.</summary>
    public static readonly (string Name, string About, Func<SkinReveal> Make)[] Past =
    {
        (EyesPiecesReveal.Label, EyesPiecesReveal.About, () => new EyesPiecesReveal()),
        (EyesSwellReveal.Label, EyesSwellReveal.About, () => new EyesSwellReveal()),
        (SignBootReveal.Label, SignBootReveal.About, () => new SignBootReveal()),
        (ChargeReveal.Label, ChargeReveal.About, () => new ChargeReveal()),
        (PowerLineReveal.Label, PowerLineReveal.About, () => new PowerLineReveal()),
        (HeartbeatReveal.Label, HeartbeatReveal.About, () => new HeartbeatReveal()),
        (TraceReveal.Label, TraceReveal.About, () => new TraceReveal()),
        (RunInReveal.Label, RunInReveal.About, () => new RunInReveal()),
    };

    public static readonly (string Name, string About, Func<SkinReveal> Make)[] All = Live.Concat(Drafts).Concat(Past).ToArray();
}

/// <summary>왼쪽은 설정 창 크기(700×804) 무대, 오른쪽은 후보 고르기.</summary>
internal sealed class PreviewWindow : Window
{
    private readonly Panel _host;
    private readonly List<Button> _buttons = new();
    private readonly TextBlock _toast = new() { TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DimGray, FontSize = 12 };
    private readonly CheckBox _rich = new() { Content = "생선 넉넉함 (1,240개)" };
    private SkinReveal? _scene;
    private int _index;

    public PreviewWindow()
    {
        Title = "Woodada · 새 스킨 등장 연출 미리보기";
        Width = SkinReveal.DesignWidth + 250;
        Height = SkinReveal.DesignHeight;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.FromRgb(0xF4, 0xF1, 0xEC));

        var placeholder = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(0xF7, 0xF4, 0xEF)),
            Child = new TextBlock
            {
                Text = "(여기는 설정 창)\n오른쪽 '다시 보기'로 다시 볼 수 있어요",
                TextAlignment = TextAlignment.Center,
                Foreground = Brushes.Gray,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        _host = new Panel { Width = SkinReveal.DesignWidth, Height = SkinReveal.DesignHeight, Children = { placeholder } };

        var side = new StackPanel { Margin = new Thickness(16, 12), Spacing = 8, Width = 218 };
        side.Children.Add(new TextBlock { Text = "새 스킨 등장 연출", FontSize = 18, FontWeight = FontWeight.Bold });
        side.Children.Add(new TextBlock { Text = "새 스킨이 나온 뒤 설정 창을 처음 열 때 한 번 나와요. 앱과 같은 코드로 그려요.", TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DimGray, FontSize = 12 });
        for (int i = 0; i < Candidates.All.Length; i++)
        {
            int index = i;
            var (name, about, _) = Candidates.All[i];
            bool live = i < Candidates.Featured;
            if (i == Candidates.Featured)
                side.Children.Add(new TextBlock { Text = "지난 후보 (네온냥, 참고용)", FontSize = 12, FontWeight = FontWeight.Bold, Foreground = Brushes.DimGray, Margin = new Thickness(0, 6, 0, -4) });
            var b = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = live ? new Thickness(12, 8) : new Thickness(10, 3),
                Content = live
                    ? new StackPanel
                    {
                        Spacing = 2,
                        Children =
                        {
                            new TextBlock { Text = name, FontWeight = FontWeight.Bold, FontSize = 14 },
                            new TextBlock { Text = about, TextWrapping = TextWrapping.Wrap, FontSize = 11, Foreground = Brushes.DimGray },
                        },
                    }
                    : new TextBlock { Text = name, FontSize = 12 },
            };
            if (!live) ToolTip.SetTip(b, about);
            b.Click += (_, _) => Show(index);
            _buttons.Add(b);
            side.Children.Add(b);
        }
        var replay = new Button { Content = "↻ 다시 보기", HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
        replay.Click += (_, _) => Show(_index);
        side.Children.Add(replay);
        _rich.IsCheckedChanged += (_, _) => Show(_index);
        side.Children.Add(_rich);
        side.Children.Add(new TextBlock { Text = "건너뛰기 없이 끝까지 나오고, 버튼은 다 나온 뒤에 눌러져요.", Foreground = Brushes.DimGray, FontSize = 12, TextWrapping = TextWrapping.Wrap });
        side.Children.Add(_toast);

        // 배율이 다른 모니터로 옮겨지거나 화면이 작아 창이 줄어도 잘리지 않게, 전체를 창 크기에 맞춰 줄인다.
        var root = new DockPanel { Width = SkinReveal.DesignWidth + 250, Height = SkinReveal.DesignHeight };
        DockPanel.SetDock(side, Dock.Right);
        root.Children.Add(side);
        root.Children.Add(_host);
        Content = new Viewbox { Stretch = Stretch.Uniform, Child = root };
        // 고르는 중인 연출이 있으면 그것부터, 없으면 가장 최근에 앱에 넣은 연출부터 보여 준다.
        Show(Candidates.Drafts.Length > 0 ? Candidates.Live.Length : Math.Max(0, Candidates.Live.Length - 1));
    }

    private void Show(int index)
    {
        _index = index;
        if (_scene is not null) _host.Children.Remove(_scene);
        _scene = Candidates.All[index].Make();
        _scene.Fish = _rich.IsChecked == true ? 1240 : 320;
        _scene.GoToShop += () => _toast.Text = "→ 앱에서는 냥뽑기 탭(한정 스킨은 한정 판매 탭)으로 가요";
        _scene.Gone += () => _toast.Text = (string.IsNullOrEmpty(_toast.Text) ? "" : _toast.Text + "\n") + "덮개가 사라지고 설정 창이 보여요";
        _toast.Text = "";
        _host.Children.Add(_scene);
        for (int i = 0; i < _buttons.Count; i++)
            _buttons[i].Background = i == index ? new SolidColorBrush(Color.FromRgb(0xCF, 0xE6, 0xF7)) : null;
    }
}

/// <summary>--shot 폴더: 후보마다 몇 장면을 PNG로 떠서 확인용으로 남긴다.</summary>
internal static class Shots
{
    private static readonly double[] Times = { 1.2, 3.05, 3.25, 3.45, 3.65, 3.9, 4.3, 5.9 };

    /// <param name="only">이 글이 이름에 든 후보만, 0.4초마다 촘촘히 뜬다. 없으면 모든 후보를 Times 때에.</param>
    public static void Run(string folder, string? only = null)
    {
        Directory.CreateDirectory(folder);
        var size = new Size(SkinReveal.DesignWidth, SkinReveal.DesignHeight);
        var times = only is null ? Times : Enumerable.Range(1, 18).Select(k => k * 0.4).ToArray();
        for (int i = 0; i < Candidates.All.Length; i++)
        {
            if (only is not null && !Candidates.All[i].Name.Contains(only)) continue;
            foreach (var t in times)
            {
                var scene = Candidates.All[i].Make();
                scene.Measure(size);
                scene.Arrange(new Rect(size));
                scene.SkipTo(t);
                using var rtb = new RenderTargetBitmap(new PixelSize((int)size.Width, (int)size.Height), new Vector(96, 96));
                rtb.Render(scene);
                rtb.Save(Path.Combine(folder, $"c{i + 1}_{t:0.00}.png"));
            }
        }
    }

    /// <summary>
    /// 홍보 영상용 프레임: 이름이 든 첫 연출 하나를 처음부터 1/30초씩 이어 진행하며 f0000.png… 로 뜬다.
    /// 장면을 scale배 크기에 놓아서 고양이 그림도 그 해상도로 그린다(작게 그려 키우지 않는다). 생선은 넉넉해서 "데려오러 가기" 버튼이 뜬다.
    /// </summary>
    public static void Video(string folder, string name, double seconds, double scale)
    {
        Directory.CreateDirectory(folder);
        var pick = Candidates.All.First(c => c.Name.Contains(name));
        var scene = pick.Make();
        scene.Fish = 1240;
        var size = new Size(SkinReveal.DesignWidth * scale, SkinReveal.DesignHeight * scale);
        scene.Measure(size);
        scene.Arrange(new Rect(size));
        int frames = (int)Math.Round(seconds * 30);
        for (int k = 0; k < frames; k++)
        {
            if (k > 0) { scene.Step(1 / 60.0); scene.Step(1 / 60.0); }
            using var rtb = new RenderTargetBitmap(new PixelSize((int)size.Width, (int)size.Height), new Vector(96, 96));
            rtb.Render(scene);
            rtb.Save(Path.Combine(folder, $"f{k:0000}.png"));
        }
    }
}
