using System.Drawing;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Threading;
using Application = System.Windows.Application;
using ContextMenuStrip = System.Windows.Forms.ContextMenuStrip;
using NotifyIcon = System.Windows.Forms.NotifyIcon;
using ToolStripMenuItem = System.Windows.Forms.ToolStripMenuItem;

namespace MenheraChanPet;

/// <summary>
/// Owns the two overlay windows, expression rotation, position persistence,
/// tray icon and settings window. Mirrors android/.../PetService.kt.
/// </summary>
public sealed class PetController : IPetController, IDisposable
{
    private const double EdgeMargin = 16;
    private const double MinY = 32;
    private const double ReactionGateMs = 1200;
    private const double DizzyDurationMs = 6500;

    private readonly DispatcherTimer _rotateTimer;
    private readonly NotifyIcon _tray;
    private readonly ContextMenuStrip _trayMenu;

    private BubbleWindow? _bubble;
    private PetWindow? _pet;
    private QuickMenuWindow? _menu;
    private SettingsWindow? _settingsWindow;

    private double _dragOriginX;
    private double _dragOriginY;
    private double _petX;
    private double _petY;
    private bool _dragging;

    public PetSettings Settings { get; } = PetSettings.Load();
    public bool IsRunning => _pet != null;

    private double PetSize => Settings.ClampedPetSize;
    private double BubbleWidth => Settings.ClampedBubbleWidth;
    private double BubbleLift => Settings.ClampedBubbleHeight * 0.42;

    public PetController()
    {
        _rotateTimer = new DispatcherTimer();
        _rotateTimer.Tick += (_, _) => OnRotateTick();

        Icon icon;
        try
        {
            var info = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/app.ico"));
            icon = new Icon(info!.Stream);
        }
        catch
        {
            icon = SystemIcons.Application;
        }

        _trayMenu = new ContextMenuStrip();
        _trayMenu.Items.Add("打开设置", null, (_, _) => OpenSettings());
        _trayMenu.Items.Add("换个表情", null, (_, _) =>
        {
            if (IsRunning) SelectExpression(Settings.CurrentExpression + 1, showBubble: true);
        });
        _trayMenu.Items.Add("收起胡桃", null, (_, _) => StopPet());
        _trayMenu.Items.Add(new ToolStripSeparator());
        _trayMenu.Items.Add("退出", null, (_, _) => Application.Current?.Shutdown());

        _tray = new NotifyIcon
        {
            Icon = icon,
            Text = "七濑胡桃桌宠",
            ContextMenuStrip = _trayMenu,
            Visible = true,
        };
        _tray.DoubleClick += (_, _) => OpenSettings();
    }

    private static Rect WorkArea => SystemParameters.WorkArea;

    public void StartPet()
    {
        if (IsRunning) return;
        _bubble = new BubbleWindow();
        _bubble.SetWidth(BubbleWidth);
        _pet = new PetWindow(this, PetSize);
        _pet.SetExpression(Settings.CurrentExpression);

        RestorePosition();

        // Bubble first, pet second: the pet's sprout/ears overlap the bubble tail.
        _bubble.Show();
        _pet.Show();
        NativeMethods.PlaceAbove(_pet, _bubble);

        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(420) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if (IsRunning)
                ShowExpressionBubble(Expressions.All[Expressions.Clamp(Settings.CurrentExpression)]);
        };
        timer.Start();

        ApplySettings();
        _settingsWindow?.Refresh();
    }

    public void StopPet()
    {
        DismissMenu();
        _rotateTimer.Stop();
        _pet?.Close();
        _bubble?.Close();
        _pet = null;
        _bubble = null;
        _dragging = false;
        Settings.Save();
        _settingsWindow?.Refresh();
    }

    public void ApplySettings()
    {
        Settings.Save();
        if (IsRunning)
        {
            _pet?.SetSize(PetSize);
            _pet?.SetExpression(Settings.CurrentExpression);
            _bubble?.SetWidth(BubbleWidth);
            ClampPosition();
            ApplyPositions();
            SavePosition();
            ScheduleRotation(Settings.ClampedInterval * 1000.0);
        }
        _settingsWindow?.Refresh();
    }

    public void SelectExpression(int index, bool showBubble = true, bool resetTimer = true)
    {
        int idx = Expressions.Clamp(index);
        Settings.CurrentExpression = idx;
        _pet?.SetExpression(idx);
        if (showBubble) ShowExpressionBubble(Expressions.All[idx]);
        Settings.Save();
        if (resetTimer) ScheduleRotation(Settings.ClampedInterval * 1000.0);
        _settingsWindow?.Refresh();
    }

    private void ShowExpressionBubble(Expression ex)
    {
        if (_bubble == null) return;
        if (!string.IsNullOrEmpty(ex.BubbleUri)) _bubble.ShowBubble(ex.BubbleUri);
        else _bubble.ShowTextBubble(ex.Phrase);
    }

    public void OpenSettings()
    {
        // Tray and quick-menu callbacks run inside nested WinForms/popup message loops.
        // Posting WPF window creation to the Dispatcher avoids message-loop reentrancy hangs.
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null) return;
        if (dispatcher.CheckAccess()) dispatcher.BeginInvoke(new Action(OpenSettingsCore));
        else dispatcher.Invoke(new Action(OpenSettingsCore));
    }

    private void OpenSettingsCore()
    {
        if (_settingsWindow == null || !_settingsWindow.IsLoaded)
        {
            _settingsWindow = new SettingsWindow(this);
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        }
        _settingsWindow.Show();
        _settingsWindow.Topmost = true;
        _settingsWindow.Refresh();
    }

    // ------------------------------------------------------------------ position

    private void RestorePosition()
    {
        var area = WorkArea;
        double maxX = Math.Max(0, area.Right - PetSize);
        double maxY = Math.Max(MinY, area.Bottom - PetSize);
        if (Settings.HasPos)
        {
            _petX = Math.Clamp(Settings.PosX, 0, maxX);
            _petY = Math.Clamp(Settings.PosY, MinY, maxY);
        }
        else
        {
            _petX = Math.Max(0, area.Right - PetSize - 10);
            _petY = Math.Max(MinY, area.Bottom - PetSize - 84);
        }
        _pet!.Left = _petX;
        _pet.Top = _petY;
        _bubble!.Left = _petX + (PetSize - BubbleWidth) * 0.5;
        _bubble.Top = _petY - BubbleLift;
    }

    private void ClampPosition()
    {
        var area = WorkArea;
        double maxX = Math.Max(0, area.Right - PetSize);
        double maxY = Math.Max(MinY, area.Bottom - PetSize);
        _petX = Math.Clamp(_petX, 0, maxX);
        _petY = Math.Clamp(_petY, MinY, maxY);
    }

    private void ApplyPositions()
    {
        if (_pet == null || _bubble == null) return;
        NativeMethods.MoveWindowTo(_pet, _petX, _petY);
        NativeMethods.MoveWindowTo(_bubble, _petX + (PetSize - BubbleWidth) * 0.5, _petY - BubbleLift);
    }

    private void SavePosition()
    {
        if (_pet == null) return;
        Settings.PosX = _petX;
        Settings.PosY = _petY;
        Settings.HasPos = true;
        Settings.Save();
    }

    // ------------------------------------------------------------------ rotation

    private void ScheduleRotation(double delayMs)
    {
        _rotateTimer.Stop();
        if (!Settings.AutoRotate || !IsRunning) return;
        _rotateTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(200, delayMs));
        _rotateTimer.Start();
    }

    private void OnRotateTick()
    {
        if (!IsRunning || _dragging || _menu != null || _pet?.IsReacting() == true || _pet?.IsDizzy == true)
        {
            ScheduleRotation(350);
            return;
        }
        SelectExpression(Settings.CurrentExpression + 1,
            showBubble: Settings.ShowBubble, resetTimer: false);
        ScheduleRotation(Settings.ClampedInterval * 1000.0);
    }

    // ------------------------------------------------------------------ gestures

    public void OnDragStart()
    {
        if (_pet == null) return;
        _dragOriginX = _petX;
        _dragOriginY = _petY;
        DismissMenu();
    }

    public void OnDrag(double dx, double dy)
    {
        if (_pet == null) return;
        _dragging = true;
        _petX = _dragOriginX + dx;
        _petY = _dragOriginY + dy;
        ClampPosition();
        ApplyPositions();
    }

    public void OnDragEnd()
    {
        if (!_dragging || _pet == null) return;
        _dragging = false;
        var area = WorkArea;
        double maxX = Math.Max(0, area.Right - PetSize);
        if (_petX <= EdgeMargin) _petX = 0;
        else if (_petX >= maxX - EdgeMargin) _petX = maxX;
        ClampPosition();
        ApplyPositions();
        SavePosition();
        ScheduleRotation(Settings.ClampedInterval * 1000.0);
    }

    public void OnTap()
    {
        if (!IsRunning) return;
        _pet?.PlayReaction();
        _bubble?.ShowBubble(Expressions.PatBubbleUri);
        ScheduleRotation(ReactionGateMs);
    }

    public void OnDoubleTap()
    {
        SelectExpression(Settings.CurrentExpression + 1, showBubble: true, resetTimer: true);
    }

    public void OnContextMenu() => ShowMenu();

    public void OnShakeDizzy()
    {
        if (!IsRunning) return;
        _bubble?.ShowTextBubble("呜哇…胡桃被摇晕啦…", DizzyDurationMs * 0.65);
        _rotateTimer.Stop();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(DizzyDurationMs + 300) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if (IsRunning) ScheduleRotation(Settings.ClampedInterval * 1000.0);
        };
        timer.Start();
    }

    // ------------------------------------------------------------------ quick menu

    private void ShowMenu()
    {
        if (_menu != null || _pet == null) return;
        _bubble?.Dismiss();
        _menu = new QuickMenuWindow(
            () => SelectExpression(Settings.CurrentExpression + 1, showBubble: true),
            () => OpenSettings(),
            () => StopPet());
        _menu.Closed += (_, _) =>
        {
            _menu = null;
            if (!_dragging && IsRunning) ScheduleRotation(Settings.ClampedInterval * 1000.0);
        };
        var area = WorkArea;
        double x = Math.Clamp(_petX + (PetSize - _menu.Width) / 2, 8, Math.Max(8, area.Right - _menu.Width - 8));
        double y = Math.Max(8, _petY - _menu.Height + 18);
        _menu.Left = x;
        _menu.Top = y;
        _menu.Show();
        NativeMethods.PlaceAbove(_menu, _pet);
    }

    private void DismissMenu()
    {
        var menu = _menu;
        if (menu == null) return;
        _menu = null;
        menu.Close();
    }

    public void Dispose()
    {
        StopPet();
        _tray.Visible = false;
        _tray.Dispose();
        _trayMenu.Dispose();
    }
}
