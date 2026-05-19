using System.Runtime.InteropServices;

namespace RevAccountingLauncher.Services;

/// <summary>
/// Brings a native HWND to the foreground so automation is visible (best-effort; Windows may still restrict focus steals).
/// </summary>
internal static class WindowForegroundHelper
{
    private const int SwRestore = 9;
    private const int SwShow = 5;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    public static void BringToFront(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !IsWindow(hwnd))
            return;

        ShowWindow(hwnd, SwRestore);
        ShowWindow(hwnd, SwShow);
        SetForegroundWindow(hwnd);
    }
}
