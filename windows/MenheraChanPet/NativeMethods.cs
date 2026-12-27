using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace MenheraChanPet;

internal static class NativeMethods
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_NOACTIVATE = 0x0010;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter,
        int x, int y, int cx, int cy, uint uFlags);

    [StructLayout(LayoutKind.Sequential)]
    public struct WinPoint
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    public static extern bool GetCursorPos(out WinPoint lpPoint);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    /// <summary>Applies the native Windows 11 rounded corners to a borderless window.</summary>
    public static void ApplyRoundedCorners(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero) return;
        int preference = 2; // DWMWCP_ROUND
        try
        {
            DwmSetWindowAttribute(hwnd, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, ref preference, sizeof(int));
        }
        catch
        {
            // Older Windows versions keep square corners.
        }
    }

    /// <summary>Current cursor position converted to WPF device-independent pixels.</summary>
    public static Point CursorLogicalPoint(Window window)
    {
        var dpi = VisualTreeHelper.GetDpi(window);
        return GetCursorPos(out var p)
            ? new Point(p.X / dpi.DpiScaleX, p.Y / dpi.DpiScaleY)
            : new Point(0, 0);
    }

    /// <summary>
    /// Moves a window with the lightweight Win32 call instead of WPF Left/Top,
    /// which avoids layout and property-change overhead during drags.
    /// </summary>
    public static void MoveWindowTo(Window window, double logicalX, double logicalY)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero) return;
        var dpi = VisualTreeHelper.GetDpi(window);
        SetWindowPos(hwnd, IntPtr.Zero,
            (int)Math.Round(logicalX * dpi.DpiScaleX),
            (int)Math.Round(logicalY * dpi.DpiScaleY),
            0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
    }

    /// <summary>Makes a layered overlay click-through and hides it from Alt+Tab.</summary>
    public static void MakeOverlay(Window window, bool clickThrough)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero) return;
        int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
        if (clickThrough) ex |= WS_EX_TRANSPARENT;
        ex |= WS_EX_TOOLWINDOW;
        SetWindowLong(hwnd, GWL_EXSTYLE, ex);
    }

    /// <summary>Keeps the pet window above the bubble window in the topmost Z order.</summary>
    public static void PlaceAbove(Window above, Window below)
    {
        var h = new WindowInteropHelper(above).Handle;
        var b = new WindowInteropHelper(below).Handle;
        if (h != IntPtr.Zero && b != IntPtr.Zero)
            SetWindowPos(h, b, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }
}
