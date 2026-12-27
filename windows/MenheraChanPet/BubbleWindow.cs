using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Image = System.Windows.Controls.Image;
using TextBlock = System.Windows.Controls.TextBlock;

namespace MenheraChanPet;

/// <summary>
/// Click-through, topmost overlay window that renders a pre-rendered speech bubble
/// (or a code-drawn text bubble for special states) underneath the pet window.
/// Mirrors android/.../BubbleOverlayView.kt.
/// </summary>
public sealed class BubbleWindow : Window
{
    private const double AppearMs = 200.0;
    private const double FadeMs = 280.0;
    private const double VisibleMs = 3100.0;

    private readonly Dictionary<string, BitmapImage> _cache = new(StringComparer.Ordinal);
    private readonly Grid _root = new();
    private readonly Image _image = new() { Stretch = Stretch.Uniform };
    private readonly Border _textBubble;
    private readonly TextBlock _textBlock;
    private readonly ScaleTransform _scale = new();
    private readonly TranslateTransform _slide = new();

    private double _width = 220;
    private double _height = 74;
    private long _showStart;
    private long _hideAt;
    private bool _active;

    public BubbleWindow()
    {
        AllowsTransparency = true;
        WindowStyle = WindowStyle.None;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        Topmost = true;
        IsHitTestVisible = false;
        Focusable = false;
        Opacity = 0;

        _textBlock = new TextBlock
        {
            Foreground = new SolidColorBrush(Color.FromRgb(0x5B, 0x3B, 0x45)),
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            FontFamily = new FontFamily("Microsoft YaHei UI"),
        };
        _textBubble = new Border
        {
            CornerRadius = new CornerRadius(18),
            Background = new SolidColorBrush(Color.FromRgb(0xFF, 0xFD, 0xF9)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0xD6, 0xDD)),
            BorderThickness = new Thickness(1.5),
            Padding = new Thickness(14, 8, 14, 10),
            Visibility = Visibility.Collapsed,
            Child = _textBlock,
        };

        _root.Children.Add(_image);
        _root.Children.Add(_textBubble);
        var group = new TransformGroup();
        group.Children.Add(_scale);
        group.Children.Add(_slide);
        _root.RenderTransform = group;
        Content = _root;
        SetWidth(_width);

        SourceInitialized += (_, _) => NativeMethods.MakeOverlay(this, clickThrough: true);
        CompositionTarget.Rendering += OnRendering;
        Closed += (_, _) => CompositionTarget.Rendering -= OnRendering;
    }

    public void SetWidth(double width)
    {
        _width = Math.Clamp(width, 150, 360);
        _height = _width / 3.0;
        Width = _width;
        Height = _height;
        _scale.CenterX = _width * 0.5;
        _scale.CenterY = _height * 0.9;
        _textBlock.FontSize = Math.Max(11, _width * 0.064);
    }

    public void ShowBubble(string uri)
    {
        if (!_cache.TryGetValue(uri, out var bmp))
        {
            bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.UriSource = new Uri(uri, UriKind.Absolute);
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.EndInit();
            bmp.Freeze();
            _cache[uri] = bmp;
        }
        _textBubble.Visibility = Visibility.Collapsed;
        _image.Visibility = Visibility.Visible;
        _image.Source = bmp;
        StartAnimation();
    }

    public void ShowTextBubble(string text, double visibleMs = VisibleMs)
    {
        _image.Visibility = Visibility.Collapsed;
        _textBlock.Text = text;
        _textBubble.Visibility = Visibility.Visible;
        StartAnimation(visibleMs);
    }

    private void StartAnimation(double visibleMs = VisibleMs)
    {
        long now = Environment.TickCount64;
        _showStart = now;
        _hideAt = now + (long)visibleMs;
        _active = true;
        Opacity = 1;
    }

    public void Dismiss()
    {
        _active = false;
        Opacity = 0;
        _image.Source = null;
        _textBubble.Visibility = Visibility.Collapsed;
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        if (!_active) return;
        long now = Environment.TickCount64;
        if (now >= _hideAt)
        {
            Dismiss();
            return;
        }

        double elapsed = now - _showStart;
        double remaining = _hideAt - now;
        double appearT = Math.Clamp(elapsed / AppearMs, 0, 1);
        double easeOut = 1 - Math.Pow(1 - appearT, 3);
        double c1 = 1.70158;
        double c3 = c1 + 1;
        double t1 = appearT - 1;
        double back = 1 + c3 * t1 * t1 * t1 + c1 * t1 * t1;

        double alphaIn = easeOut;
        double alphaOut = Math.Clamp(remaining / FadeMs, 0, 1);
        Opacity = Math.Clamp(Math.Min(alphaIn, alphaOut), 0, 1);

        double scale = 0.84 + 0.16 * back;
        _scale.ScaleX = scale;
        _scale.ScaleY = scale;
        _slide.Y = (1 - easeOut) * 5;
    }
}
