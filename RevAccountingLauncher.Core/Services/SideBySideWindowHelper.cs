using System.Runtime.InteropServices;

namespace RevAccountingLauncher.Services;

/// <summary>
/// Tiles the console on the left and the target app on the right using the work area of the monitor nearest the console.
/// </summary>
public static class SideBySideWindowHelper
{
    private const uint MonitorDefaultToNearest = 2;
    private const int MinimumHalfWidth = 240;

    /// <summary>Moves/resizes only the console to occupy the left half (prepare before the target process exists).</summary>
    public static void PositionConsoleLeftHalf(IntPtr consoleHwnd)
    {
        if (!IsUsable(consoleHwnd))
            return;

        var monitor = MonitorFromWindow(consoleHwnd, MonitorDefaultToNearest);
        if (monitor == IntPtr.Zero)
            return;

        var info = CreateMonitorInfo();
        if (!GetMonitorInfo(monitor, ref info))
            return;

        var work = info.rcWork;
        var totalWidth = work.Right - work.Left;
        var height = work.Bottom - work.Top;
        var half = Math.Max(MinimumHalfWidth, totalWidth / 2);

        MoveWindow(consoleHwnd, work.Left, work.Top, half, height, repaint: true);
    }

    /// <summary>Splits work area: console left, application right.</summary>
    public static void ArrangeConsoleLeftAppRight(IntPtr consoleHwnd, IntPtr appHwnd)
    {
        if (!IsUsable(consoleHwnd) || !IsUsable(appHwnd))
            return;

        var monitor = MonitorFromWindow(consoleHwnd, MonitorDefaultToNearest);
        if (monitor == IntPtr.Zero)
            return;

        var info = CreateMonitorInfo();
        if (!GetMonitorInfo(monitor, ref info))
            return;

        var work = info.rcWork;
        var totalWidth = work.Right - work.Left;
        var height = work.Bottom - work.Top;
        var gap = 8;
        var usable = Math.Max(MinimumHalfWidth * 2 + gap, totalWidth - gap);
        var leftWidth = Math.Max(MinimumHalfWidth, (usable - gap) / 2);
        var rightWidth = Math.Max(MinimumHalfWidth, totalWidth - leftWidth - gap);

        var leftX = work.Left;
        var rightX = work.Left + leftWidth + gap;

        MoveWindow(consoleHwnd, leftX, work.Top, leftWidth, height, repaint: true);
        MoveWindow(appHwnd, rightX, work.Top, rightWidth, height, repaint: true);
    }

    private static MONITORINFO CreateMonitorInfo()
    {
        return new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
    }

    private static bool IsUsable(IntPtr h) => h != IntPtr.Zero && IsWindow(h);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    [DllImport("user32.dll")]
    private static extern bool MoveWindow(IntPtr hWnd, int x, int y, int width, int height, bool repaint);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }
}
