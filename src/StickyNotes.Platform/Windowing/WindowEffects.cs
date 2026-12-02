using System.Runtime.InteropServices;

namespace StickyNotes.Platform.Windowing;

/// <summary>对 Win32 窗口的视觉效果做最小封装（Mica / 深色标题栏 / 圆角）。</summary>
public static class WindowEffects
{
    private const int DwmUseImmersiveDarkMode = 20;
    private const int DwmWindowCornerPreference = 33;
    private const int DwmSystemBackdropType = 38;

    private const int BackdropNone = 1;
    private const int BackdropMica = 2;
    private const int BackdropAcrylic = 3;

    public static bool IsWindows11 => Environment.OSVersion.Version.Build >= 22000;

    public static void SetDarkMode(IntPtr hwnd, bool enabled)
    {
        var value = enabled ? 1 : 0;
        DwmSetWindowAttribute(hwnd, DwmUseImmersiveDarkMode, ref value, sizeof(int));
    }

    public static void SetRoundedCorners(IntPtr hwnd)
    {
        var value = 2;
        DwmSetWindowAttribute(hwnd, DwmWindowCornerPreference, ref value, sizeof(int));
    }

    public static void SetMica(IntPtr hwnd)
    {
        if (!IsWindows11)
        {
            return;
        }

        var value = BackdropMica;
        DwmSetWindowAttribute(hwnd, DwmSystemBackdropType, ref value, sizeof(int));
    }

    public static void SetAcrylic(IntPtr hwnd)
    {
        if (!IsWindows11)
        {
            return;
        }

        var value = BackdropAcrylic;
        DwmSetWindowAttribute(hwnd, DwmSystemBackdropType, ref value, sizeof(int));
    }

    public static void ClearBackdrop(IntPtr hwnd)
    {
        if (!IsWindows11)
        {
            return;
        }

        var value = BackdropNone;
        DwmSetWindowAttribute(hwnd, DwmSystemBackdropType, ref value, sizeof(int));
    }

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
