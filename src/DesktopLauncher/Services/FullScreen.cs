using System.Runtime.InteropServices;
using System.Text;
using System.Windows;

namespace DesktopLauncher.Services;

/// <summary>A top-level window as seen from above, in screen pixels.</summary>
public readonly record struct ScreenWindow(Int32Rect Bounds, bool IsTopmost, bool IsOverlay, bool IsCaptionedMaximized);

/// <summary>
/// Tells whether another app is full screen on a monitor: the highest window there covers the whole
/// monitor, taskbar included. Exclusive and borderless full screen, browser and video full screen and
/// slide shows all look like this; a maximized window with a title bar does not.
/// </summary>
public static class FullScreen
{
    /// <summary>
    /// Walks windows from the top of the Z order down. Small always-on-top windows and click-through
    /// overlays above the app are passed over; the first ordinary window on the monitor decides.
    /// </summary>
    public static bool IsCovered(IEnumerable<ScreenWindow> windowsTopDown, Int32Rect monitor)
    {
        foreach (var window in windowsTopDown)
        {
            if (!Intersects(window.Bounds, monitor)) continue;
            if (Covers(window.Bounds, monitor) && !window.IsCaptionedMaximized) return true;
            if (window.IsTopmost || window.IsOverlay) continue;
            return false;
        }
        return false;
    }

    public static bool Covers(Int32Rect window, Int32Rect monitor) =>
        window.X <= monitor.X && window.Y <= monitor.Y
        && window.X + window.Width >= monitor.X + monitor.Width
        && window.Y + window.Height >= monitor.Y + monitor.Height;

    private static bool Intersects(Int32Rect a, Int32Rect b) =>
        a.X < b.X + b.Width && b.X < a.X + a.Width && a.Y < b.Y + b.Height && b.Y < a.Y + a.Height;

    /// <summary>Whether another app is full screen on the monitor that holds <paramref name="hwnd"/>.</summary>
    public static bool IsActiveOnMonitorOf(IntPtr hwnd)
    {
        var monitorHandle = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (monitorHandle == IntPtr.Zero || !GetMonitorInfo(monitorHandle, ref info)) return false;
        return IsCovered(OtherAppWindowsTopDown(), info.rcMonitor.ToInt32Rect());
    }

    private static List<ScreenWindow> OtherAppWindowsTopDown()
    {
        var ownProcess = (uint)Environment.ProcessId;
        var windows = new List<ScreenWindow>();
        var className = new StringBuilder(64);
        EnumWindows((hwnd, _) =>
        {
            if (!IsWindowVisible(hwnd) || IsIconic(hwnd)) return true;
            GetWindowThreadProcessId(hwnd, out var process);
            if (process == ownProcess) return true;
            if (DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return true;

            className.Clear();
            GetClassName(hwnd, className, className.Capacity);
            if (ShellClasses.Contains(className.ToString())) return true;
            if (!GetWindowRect(hwnd, out var rect)) return true;

            var style = GetWindowLongPtr(hwnd, GWL_STYLE).ToInt64();
            var exStyle = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
            windows.Add(new ScreenWindow(
                rect.ToInt32Rect(),
                IsTopmost: (exStyle & WS_EX_TOPMOST) != 0,
                IsOverlay: (exStyle & (WS_EX_TOOLWINDOW | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE)) != 0,
                IsCaptionedMaximized: IsZoomed(hwnd) && (style & WS_CAPTION) == WS_CAPTION));
            return true;
        }, IntPtr.Zero);
        return windows;
    }

    /// <summary>The desktop and the taskbars cover the screen without being an app.</summary>
    private static readonly HashSet<string> ShellClasses =
        ["Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd"];

    private const int GWL_STYLE = -16;
    private const int GWL_EXSTYLE = -20;
    private const long WS_CAPTION = 0x00C00000;
    private const long WS_EX_TOPMOST = 0x00000008;
    private const long WS_EX_TRANSPARENT = 0x00000020;
    private const long WS_EX_TOOLWINDOW = 0x00000080;
    private const long WS_EX_NOACTIVATE = 0x08000000;
    private const int DWMWA_CLOAKED = 14;
    private const uint MONITOR_DEFAULTTONEAREST = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left, Top, Right, Bottom;

        public readonly Int32Rect ToInt32Rect() => new(Left, Top, Right - Left, Bottom - Top);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool IsZoomed(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hwnd, StringBuilder className, int maxCount);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int value, int size);
}
