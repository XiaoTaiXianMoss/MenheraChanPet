using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Button = System.Windows.Controls.Button;
using Image = System.Windows.Controls.Image;
using Slider = System.Windows.Controls.Slider;

namespace MenheraChanPet;

/// <summary>
/// Settings panel built entirely in code (no BAML/XAML load) so it never blocks
/// on WPF resource parsing inside the overlay message loop.
/// </summary>
public sealed class SettingsWindow : Window
{
    private static readonly SolidColorBrush TextDark = new(Color.FromRgb(0x6B, 0x3B, 0x2D));
    private static readonly SolidColorBrush TextSoft = new(Color.FromRgb(0x9A, 0x6E, 0x60));
    private static readonly SolidColorBrush Surface = new(Color.FromRgb(0xFF, 0xF8, 0xF4));
    private static readonly SolidColorBrush Card = new(Colors.White);

    private readonly PetController _controller;
    private readonly List<Button> _deckButtons = new();
    private readonly Image _heroImage = new() { Width = 84, Height = 84, Stretch = Stretch.Uniform };
    private readonly TextBlock _statusText = new() { FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = TextDark };
    private readonly TextBlock _expressionName = new() { FontSize = 12, Foreground = TextSoft, Margin = new Thickness(0, 6, 0, 0) };
    private readonly TextBlock _phraseText = new() { FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(0x8A, 0x5A, 0x4A)), Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap };
    private readonly Button _mainButton = new() { Height = 40, FontSize = 15, FontWeight = FontWeights.Bold, Foreground = Brushes.White, Background = new SolidColorBrush(Color.FromRgb(0xFF, 0x8F, 0xA8)), BorderThickness = new Thickness(0), Cursor = Cursors.Hand };
    private readonly CheckBox _autoRotateCheck = new() { Content = "自动轮换表情", FontSize = 13, Foreground = TextDark };
    private readonly CheckBox _showBubbleCheck = new() { Content = "轮换时显示气泡", FontSize = 13, Foreground = TextDark, Margin = new Thickness(0, 6, 0, 0) };
    private readonly Slider _intervalSlider = new() { Minimum = 3, Maximum = 30, Value = 6, TickFrequency = 1, IsSnapToTickEnabled = true, Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _intervalLabel = new() { FontSize = 12, Foreground = TextDark, MinWidth = 38, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
    private readonly Slider _petSizeSlider = new() { Minimum = 120, Maximum = 400, Value = 220, TickFrequency = 10, IsSnapToTickEnabled = true, Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _petSizeLabel = new() { FontSize = 12, Foreground = TextDark, MinWidth = 48, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
    private readonly Slider _bubbleSizeSlider = new() { Minimum = 150, Maximum = 360, Value = 220, TickFrequency = 10, IsSnapToTickEnabled = true, Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _bubbleSizeLabel = new() { FontSize = 12, Foreground = TextDark, MinWidth = 48, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
    private readonly WrapPanel _deckPanel = new() { ItemWidth = 96, ItemHeight = 82 };
    private bool _loading;

    public SettingsWindow(PetController controller)
    {
        _controller = controller;
        Title = "七濑胡桃桌宠";
        Width = 470;
        Height = 612;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = false;
        ResizeMode = ResizeMode.NoResize;
        Background = Surface;
        ShowInTaskbar = false;
        Topmost = true;
        FontFamily = new FontFamily("Microsoft YaHei UI");

        var border = new Border
        {
            CornerRadius = new CornerRadius(0),
            Background = Surface,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(22, 12, 22, 12),
        };
        Content = border;
        SourceInitialized += (_, _) => NativeMethods.ApplyRoundedCorners(this);

        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        border.Child = grid;

        // Title bar
        var titleBar = new Border { Height = 34, Cursor = Cursors.Hand };
        titleBar.MouseLeftButtonDown += (_, e) => { if (e.ChangedButton == MouseButton.Left) DragMove(); };
        var titleGrid = new Grid();
        titleGrid.Children.Add(new TextBlock
        {
            Text = "七濑胡桃桌宠 · Windows 版",
            FontSize = 17, FontWeight = FontWeights.Bold, Foreground = TextDark,
            VerticalAlignment = VerticalAlignment.Center,
        });
        var closeButton = new Button
        {
            Content = "✕", Width = 28, Height = 28, FontSize = 14,
            Background = Brushes.Transparent, BorderThickness = new Thickness(0),
            Foreground = new SolidColorBrush(Color.FromRgb(0x9A, 0x6E, 0x60)),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Cursor = Cursors.Hand,
        };
        closeButton.Click += (_, _) => Close();
        titleGrid.Children.Add(closeButton);
        titleBar.Child = titleGrid;
        grid.Children.Add(titleBar);

        // Hero preview
        var hero = new Border
        {
            Margin = new Thickness(0, 8, 0, 10),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(10),
            Background = new LinearGradientBrush(
                Color.FromRgb(0xFF, 0xF0, 0xE8), Color.FromRgb(0xFF, 0xD6, 0xDD),
                new Point(0, 0), new Point(1, 1)),
        };
        var heroGrid = new Grid();
        heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(94) });
        heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        heroGrid.Children.Add(_heroImage);
        var heroInfo = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        heroInfo.Children.Add(_statusText);
        heroInfo.Children.Add(_expressionName);
        heroInfo.Children.Add(_phraseText);
        Grid.SetColumn(heroInfo, 1);
        heroGrid.Children.Add(heroInfo);
        hero.Child = heroGrid;
        Grid.SetRow(hero, 1);
        grid.Children.Add(hero);

        // Main button
        _mainButton.Content = "一键开启胡桃";
        _mainButton.Click += (_, _) =>
        {
            if (_controller.IsRunning) _controller.StopPet();
            else _controller.StartPet();
            Refresh();
        };
        Grid.SetRow(_mainButton, 2);
        grid.Children.Add(_mainButton);

        // Settings card
        var card = new Border
        {
            Margin = new Thickness(0, 10, 0, 8),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(12, 10, 12, 10),
            Background = Card,
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xEF, 0xE2, 0xE6)),
            BorderThickness = new Thickness(1),
        };
        var cardStack = new StackPanel();
        _autoRotateCheck.Checked += OnSettingsChanged;
        _autoRotateCheck.Unchecked += OnSettingsChanged;
        _showBubbleCheck.Checked += OnSettingsChanged;
        _showBubbleCheck.Unchecked += OnSettingsChanged;
        _intervalSlider.ValueChanged += (_, _) => OnSettingsChanged(this, new RoutedEventArgs());
        _petSizeSlider.ValueChanged += (_, _) => OnSettingsChanged(this, new RoutedEventArgs());
        _bubbleSizeSlider.ValueChanged += (_, _) => OnSettingsChanged(this, new RoutedEventArgs());
        cardStack.Children.Add(_autoRotateCheck);
        AddSliderRow(cardStack, "轮换间隔", _intervalSlider, _intervalLabel);
        AddSliderRow(cardStack, "桌宠大小", _petSizeSlider, _petSizeLabel);
        AddSliderRow(cardStack, "气泡大小", _bubbleSizeSlider, _bubbleSizeLabel);
        cardStack.Children.Add(_showBubbleCheck);
        card.Child = cardStack;
        Grid.SetRow(card, 3);
        grid.Children.Add(card);

        // Expression deck: a Grid with a star row gives the ScrollViewer a bounded height,
        // unlike a vertical StackPanel which hands children infinite height and disables scrolling.
        var deckGrid = new Grid();
        deckGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        deckGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var deckHeader = new Grid { Margin = new Thickness(2, 0, 0, 6) };
        deckHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        deckHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        deckHeader.Children.Add(new TextBlock
        {
            Text = "表情图鉴", FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = TextDark
        });
        var deckHint = new TextBlock
        {
            Text = $"滚轮翻看 · 共 {Expressions.All.Count} 个",
            FontSize = 11,
            Foreground = TextSoft,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(deckHint, 1);
        deckHeader.Children.Add(deckHint);
        deckGrid.Children.Add(deckHeader);
        var deckScroll = new ScrollViewer
        {
            Content = _deckPanel,
            VerticalScrollBarVisibility = ScrollBarVisibility.Visible,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Padding = new Thickness(0, 0, 4, 0),
        };
        Grid.SetRow(deckScroll, 1);
        deckGrid.Children.Add(deckScroll);
        Grid.SetRow(deckGrid, 4);
        grid.Children.Add(deckGrid);

        // Gesture hints
        var hint = new TextBlock
        {
            Margin = new Thickness(0, 6, 0, 0), FontSize = 11,
            Foreground = new SolidColorBrush(Color.FromRgb(0xA5, 0x7E, 0x70)),
            TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center,
            Text = "轻点摸摸头 · 双击换表情 · 右键出菜单 · 拖动摆放位置",
        };
        Grid.SetRow(hint, 5);
        grid.Children.Add(hint);

        BuildDeck();
        Refresh();
    }

    private static void AddSliderRow(StackPanel parent, string caption, Slider slider, TextBlock label)
    {
        var row = new Grid { Margin = new Thickness(0, 6, 0, 0) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(new TextBlock
        {
            Text = caption, FontSize = 12, Foreground = TextSoft,
            VerticalAlignment = VerticalAlignment.Center,
        });
        Grid.SetColumn(slider, 1);
        row.Children.Add(slider);
        Grid.SetColumn(label, 2);
        row.Children.Add(label);
        parent.Children.Add(row);
    }

    private static BitmapImage LoadBitmap(string uri)
    {
        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.UriSource = new Uri(uri, UriKind.Absolute);
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.EndInit();
        bmp.Freeze();
        return bmp;
    }

    private void BuildDeck()
    {
        for (int i = 0; i < Expressions.All.Count; i++)
        {
            var ex = Expressions.All[i];
            var panel = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            panel.Children.Add(new Image
            {
                Width = 50, Height = 50, Stretch = Stretch.Uniform, Source = LoadBitmap(ex.SpriteUri)
            });
            panel.Children.Add(new TextBlock
            {
                Text = ex.Name,
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromRgb(0x8A, 0x5A, 0x4A)),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 2, 0, 0)
            });
            var button = new Button
            {
                Content = panel,
                Margin = new Thickness(3),
                Background = new SolidColorBrush(Color.FromRgb(0xFF, 0xFA, 0xF6)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0xDF, 0xE5)),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
            };
            int index = i;
            button.Click += (_, _) => _controller.SelectExpression(index, showBubble: true);
            _deckPanel.Children.Add(button);
            _deckButtons.Add(button);
        }
    }

    public void Refresh()
    {
        _loading = true;
        var s = _controller.Settings;
        bool running = _controller.IsRunning;
        _autoRotateCheck.IsChecked = s.AutoRotate;
        _intervalSlider.Value = s.ClampedInterval;
        _intervalLabel.Text = $"{s.ClampedInterval} 秒";
        _petSizeSlider.Value = s.ClampedPetSize;
        _petSizeLabel.Text = $"{(int)s.ClampedPetSize} px";
        _bubbleSizeSlider.Value = s.ClampedBubbleWidth;
        _bubbleSizeLabel.Text = $"{(int)s.ClampedBubbleWidth} px";
        _showBubbleCheck.IsChecked = s.ShowBubble;
        _mainButton.Content = running ? "收起胡桃" : "一键开启胡桃";
        _statusText.Text = running ? "胡桃正在陪你" : "胡桃正在待命";

        int idx = Expressions.Clamp(s.CurrentExpression);
        var ex = Expressions.All[idx];
        _expressionName.Text = $"当前表情：{ex.Name}";
        _phraseText.Text = ex.Phrase;
        _heroImage.Source = LoadBitmap(ex.SpriteUri);

        for (int i = 0; i < _deckButtons.Count; i++)
        {
            var b = _deckButtons[i];
            if (i == idx)
            {
                b.Background = new SolidColorBrush(Color.FromRgb(0xFF, 0xE3, 0xEA));
                b.BorderBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0x8F, 0xA8));
                b.BorderThickness = new Thickness(2);
            }
            else
            {
                b.Background = new SolidColorBrush(Color.FromRgb(0xFF, 0xFA, 0xF6));
                b.BorderBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0xDF, 0xE5));
                b.BorderThickness = new Thickness(1);
            }
        }
        _loading = false;
    }

    private void OnSettingsChanged(object? sender, RoutedEventArgs e)
    {
        if (_loading) return;
        var s = _controller.Settings;
        s.AutoRotate = _autoRotateCheck.IsChecked == true;
        s.IntervalSec = (int)_intervalSlider.Value;
        s.PetSize = (int)_petSizeSlider.Value;
        s.BubbleWidth = (int)_bubbleSizeSlider.Value;
        s.ShowBubble = _showBubbleCheck.IsChecked == true;
        _intervalLabel.Text = $"{s.ClampedInterval} 秒";
        _petSizeLabel.Text = $"{(int)s.ClampedPetSize} px";
        _bubbleSizeLabel.Text = $"{(int)s.ClampedBubbleWidth} px";
        _controller.ApplySettings();
    }
}
