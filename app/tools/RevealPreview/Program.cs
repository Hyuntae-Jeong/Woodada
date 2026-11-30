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
            int shot = Array.IndexOf(args, "--shot");
            if (shot >= 0 && shot + 1 < args.Length)
            {
                Shots.Run(args[shot + 1]);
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
    public static readonly (string Name, string About, Func<SkinReveal> Make)[] Live = SkinReveals.All
        .Select(skin => (RewardCatalog.FindSkin(skin)?.Name.ToString() ?? skin.ToString(), "앱에 들어간 등장 연출", (Func<SkinReveal>)(() => SkinReveals.Create(skin)!)))
        .ToArray();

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

    public static readonly (string Name, string About, Func<SkinReveal> Make)[] All = Live.Concat(Past).ToArray();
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
        Title = "Woodada · 네온냥 등장 연출 미리보기";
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
            bool live = i < Candidates.Live.Length;
            if (i == Candidates.Live.Length)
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
        Show(0);
    }

    private void Show(int index)
    {
        _index = index;
        if (_scene is not null) _host.Children.Remove(_scene);
        _scene = Candidates.All[index].Make();
        _scene.Fish = _rich.IsChecked == true ? 1240 : 320;
        _scene.GoToGacha += () => _toast.Text = "→ 앱에서는 냥뽑기 탭으로 가요";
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

    public static void Run(string folder)
    {
        Directory.CreateDirectory(folder);
        var size = new Size(SkinReveal.DesignWidth, SkinReveal.DesignHeight);
        for (int i = 0; i < Candidates.All.Length; i++)
        {
            foreach (var t in Times)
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
}
