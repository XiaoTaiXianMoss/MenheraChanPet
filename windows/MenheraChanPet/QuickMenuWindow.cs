using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace MenheraChanPet;

/// <summary>Short-lived quick menu shown on long press, mirrors android/.../view_pet_menu.xml.</summary>
public sealed class QuickMenuWindow : Window
{
    private readonly DispatcherTimer _hideTimer;

    public QuickMenuWindow(Action onNext, Action onOpenSettings, Action onClosePet)
    {
        Width = 152;
        Height = 138;
        AllowsTransparency = true;
        WindowStyle = WindowStyle.None;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        Topmost = true;
        Focusable = false;

        var border = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(0xFF, 0xFA, 0xF6)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0xD6, 0xDD)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(8),
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 14, ShadowDepth = 2, Opacity = 0.18, Color = Colors.Black
            },
        };
        var stack = new StackPanel();
        AddButton(stack, "换个表情", onNext);
        AddButton(stack, "打开设置", onOpenSettings);
        AddButton(stack, "收起胡桃", onClosePet);
        border.Child = stack;
        Content = border;

        SourceInitialized += (_, _) => NativeMethods.MakeOverlay(this, clickThrough: false);
        _hideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(5000) };
        _hideTimer.Tick += (_, _) => Close();
        _hideTimer.Start();
        Closed += (_, _) => _hideTimer.Stop();
    }

    private void AddButton(StackPanel parent, string label, Action action)
    {
        var button = new Button
        {
            Content = label,
            Height = 34,
            Margin = new Thickness(0, 0, 0, 6),
            Background = new SolidColorBrush(Color.FromRgb(0xFF, 0xEC, 0xF0)),
            Foreground = new SolidColorBrush(Color.FromRgb(0x6B, 0x3B, 0x2D)),
            BorderThickness = new Thickness(0),
            FontFamily = new FontFamily("Microsoft YaHei UI"),
            FontSize = 13,
            Cursor = Cursors.Hand,
        };
        button.Click += (_, _) =>
        {
            _hideTimer.Stop();
            action();
            Close();
        };
        parent.Children.Add(button);
    }
}
