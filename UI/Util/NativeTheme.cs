using System.Runtime.InteropServices;

namespace NMSE.UI.Util;

/// <summary>Asks Windows to draw its own parts (title bar, scroll bars, drop-down arrows) dark or light.</summary>
internal static class NativeTheme
{
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Control, object> Hooked = new();
    private static bool _dark;

    /// <summary>Applies the mode to a control now, or as soon as its window exists.</summary>
    internal static void Apply(Control control, bool dark)
    {
        _dark = dark;
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 18362)) return;
        // Handles are recreated by some property changes, so the hook stays.
        if (Hooked.TryAdd(control, control))
            control.HandleCreated += (_, _) => ApplyToHandle(control);
        if (control.IsHandleCreated) ApplyToHandle(control);
    }

    private static void ApplyToHandle(Control control)
    {
        if (control is Form)
        {
            int value = _dark ? 1 : 0;
            DwmSetWindowAttribute(control.Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref value, sizeof(int));
        }
        string? theme = !_dark ? null : control is ComboBox or TextBoxBase ? "DarkMode_CFD" : "DarkMode_Explorer";
        SetWindowTheme(control.Handle, theme, null);
    }

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hWnd, string? appName, string? idList);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hWnd, int attribute, ref int value, int size);
}
