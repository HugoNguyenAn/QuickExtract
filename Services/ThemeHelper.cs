using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace QuickExtract.Services;

public static class ThemeHelper
{
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWA_BORDER_COLOR = 34;
    private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;

    private const int DWMWCP_ROUND = 2;
    private const int DWMSBT_MAINWINDOW = 2;       // Mica
    private const int DWMSBT_TRANSIENTWINDOW = 3;  // Acrylic

    [StructLayout(LayoutKind.Sequential)]
    private struct MARGINS
    {
        public int Left;
        public int Right;
        public int Top;
        public int Bottom;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("dwmapi.dll")]
    private static extern int DwmExtendFrameIntoClientArea(IntPtr hWnd, ref MARGINS pMarInset);

    public static bool IsDarkMode()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("AppsUseLightTheme") is int value)
            {
                return value == 0;
            }
        }
        catch { }

        return true;
    }

    public static Color GetAccentColor(bool isDark)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM");
            if (key?.GetValue("AccentColor") is int abgr)
            {
                byte r = (byte)(abgr & 0xFF);
                byte g = (byte)((abgr >> 8) & 0xFF);
                byte b = (byte)((abgr >> 16) & 0xFF);
                // Lighten slightly for Win11 dark-mode readability if needed.
                if (isDark)
                {
                    return Color.FromRgb(
                        (byte)Math.Min(255, r + (255 - r) * 0.35),
                        (byte)Math.Min(255, g + (255 - g) * 0.35),
                        (byte)Math.Min(255, b + (255 - b) * 0.35));
                }

                return Color.FromRgb(r, g, b);
            }
        }
        catch { }

        return isDark ? Color.FromRgb(96, 205, 255) : Color.FromRgb(0, 103, 192);
    }

    public static void ApplyFluentResources(ResourceDictionary resources)
    {
        bool dark = IsDarkMode();
        var accent = GetAccentColor(dark);

        Color accentHover = dark
            ? ShiftColor(accent, 0.12)
            : ShiftColor(accent, -0.08);
        Color accentPressed = dark
            ? ShiftColor(accent, -0.14)
            : ShiftColor(accent, -0.18);
        Color accentText = GetContrastTextColor(accent);

        // Translucent Mica overlays so the real Win11 wallpaper tints through cleanly.
        SetBrush(resources, "WindowTintBrush", dark
            ? Color.FromArgb(0xB8, 0x1E, 0x1E, 0x20)
            : Color.FromArgb(0xCC, 0xF5, 0xF6, 0xF8));
        SetBrush(resources, "WindowFallbackBrush", dark
            ? Color.FromRgb(0x20, 0x20, 0x22)
            : Color.FromRgb(0xF3, 0xF3, 0xF5));
        SetBrush(resources, "CardFillBrush", dark
            ? Color.FromArgb(0x16, 0xFF, 0xFF, 0xFF)
            : Color.FromArgb(0xC8, 0xFF, 0xFF, 0xFF));
        SetBrush(resources, "CardBorderBrush", dark
            ? Color.FromArgb(0x1E, 0xFF, 0xFF, 0xFF)
            : Color.FromArgb(0x18, 0x00, 0x00, 0x00));
        SetBrush(resources, "ControlFillBrush", dark
            ? Color.FromArgb(0x18, 0xFF, 0xFF, 0xFF)
            : Color.FromArgb(0xD9, 0xFF, 0xFF, 0xFF));
        SetBrush(resources, "ControlHoverBrush", dark
            ? Color.FromArgb(0x24, 0xFF, 0xFF, 0xFF)
            : Color.FromArgb(0xEE, 0xF9, 0xF9, 0xFB));
        SetBrush(resources, "ControlPressedBrush", dark
            ? Color.FromArgb(0x10, 0xFF, 0xFF, 0xFF)
            : Color.FromArgb(0xCC, 0xEE, 0xEE, 0xF0));
        SetBrush(resources, "ControlBorderBrush", dark
            ? Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF)
            : Color.FromArgb(0x20, 0x00, 0x00, 0x00));
        SetBrush(resources, "ControlStrongBorderBrush", dark
            ? Color.FromArgb(0x88, 0xFF, 0xFF, 0xFF)
            : Color.FromArgb(0x70, 0x00, 0x00, 0x00));
        SetBrush(resources, "InputFillBrush", dark
            ? Color.FromArgb(0x28, 0x0F, 0x0F, 0x11)
            : Color.FromArgb(0xEA, 0xFF, 0xFF, 0xFF));
        SetBrush(resources, "TextPrimaryBrush", dark
            ? Color.FromRgb(0xFF, 0xFF, 0xFF)
            : Color.FromRgb(0x1A, 0x1A, 0x1A));
        SetBrush(resources, "TextSecondaryBrush", dark
            ? Color.FromArgb(0xC8, 0xFF, 0xFF, 0xFF)
            : Color.FromArgb(0xB3, 0x1A, 0x1A, 0x1A));
        SetBrush(resources, "TextTertiaryBrush", dark
            ? Color.FromArgb(0x90, 0xFF, 0xFF, 0xFF)
            : Color.FromArgb(0x80, 0x1A, 0x1A, 0x1A));
        SetBrush(resources, "DividerBrush", dark
            ? Color.FromArgb(0x1A, 0xFF, 0xFF, 0xFF)
            : Color.FromArgb(0x14, 0x00, 0x00, 0x00));
        SetBrush(resources, "AccentBrush", accent);
        SetBrush(resources, "AccentHoverBrush", accentHover);
        SetBrush(resources, "AccentPressedBrush", accentPressed);
        SetBrush(resources, "AccentTextBrush", accentText);
        SetBrush(resources, "AccentSubtleBrush", Color.FromArgb(dark ? (byte)0x2E : (byte)0x1E, accent.R, accent.G, accent.B));
        SetBrush(resources, "SuccessBrush", dark
            ? Color.FromRgb(0x6C, 0xCB, 0x5F)
            : Color.FromRgb(0x0F, 0x7B, 0x0F));
        SetBrush(resources, "WarningBgBrush", dark
            ? Color.FromArgb(0x28, 0xFC, 0xE1, 0x00)
            : Color.FromArgb(0x24, 0xC1, 0x9C, 0x00));
        SetBrush(resources, "WarningTextBrush", dark
            ? Color.FromRgb(0xFC, 0xE1, 0x00)
            : Color.FromRgb(0x7A, 0x5B, 0x00));
        SetBrush(resources, "ErrorBgBrush", dark
            ? Color.FromArgb(0x30, 0xFF, 0x6B, 0x6B)
            : Color.FromArgb(0x20, 0xC4, 0x2B, 0x1C));
        SetBrush(resources, "ErrorTextBrush", dark
            ? Color.FromRgb(0xFF, 0x99, 0xA4)
            : Color.FromRgb(0xC4, 0x2B, 0x1C));
        SetBrush(resources, "CloseHoverBrush", Color.FromRgb(0xC4, 0x2B, 0x1C));
    }

    public static bool TryEnableMica(Window window, bool useAcrylic = false)
    {
        try
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return false;

            bool dark = IsDarkMode();
            int darkVal = dark ? 1 : 0;
            DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkVal, sizeof(int));

            int corner = DWMWCP_ROUND;
            DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(int));

            // Subtle crisp border matching theme
            int borderColor = dark ? 0x003D3D42 : 0x00D8D8DC;
            DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref borderColor, sizeof(int));

            var margins = new MARGINS { Left = -1, Right = -1, Top = -1, Bottom = -1 };
            DwmExtendFrameIntoClientArea(hwnd, ref margins);

            var hwndSource = HwndSource.FromHwnd(hwnd);
            if (hwndSource?.CompositionTarget is not null)
            {
                hwndSource.CompositionTarget.BackgroundColor = Colors.Transparent;
            }

            int backdrop = useAcrylic ? DWMSBT_TRANSIENTWINDOW : DWMSBT_MAINWINDOW;
            int hr = DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop, sizeof(int));
            return hr == 0;
        }
        catch
        {
            return false;
        }
    }

    public static Brush GetFormatBadgeBrush(string formatBadge) =>
        Freeze(formatBadge.ToUpperInvariant() switch
        {
            "RAR" or "REV" => Color.FromRgb(0x9C, 0x4D, 0xCC),
            "ZIP" or "ZIPX" => Color.FromRgb(0x00, 0x78, 0xD4),
            "7Z" => Color.FromRgb(0x0F, 0x8A, 0x7E),
            "TAR" or "GZ" or "BZ2" or "XZ" or "TGZ" or "TBZ2" or "TXZ" => Color.FromRgb(0xD9, 0x77, 0x06),
            _ => Color.FromRgb(0x4F, 0x6B, 0xED)
        });

    private static void SetBrush(ResourceDictionary resources, string key, Color color)
    {
        var brush = Freeze(color);
        if (resources.Contains(key))
        {
            resources[key] = brush;
        }
        else
        {
            resources.Add(key, brush);
        }
    }

    private static SolidColorBrush Freeze(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    private static Color ShiftColor(Color c, double amount)
    {
        if (amount >= 0)
        {
            return Color.FromRgb(
                (byte)Math.Clamp(c.R + (255 - c.R) * amount, 0, 255),
                (byte)Math.Clamp(c.G + (255 - c.G) * amount, 0, 255),
                (byte)Math.Clamp(c.B + (255 - c.B) * amount, 0, 255));
        }
        double f = 1.0 + amount;
        return Color.FromRgb(
            (byte)Math.Clamp(c.R * f, 0, 255),
            (byte)Math.Clamp(c.G * f, 0, 255),
            (byte)Math.Clamp(c.B * f, 0, 255));
    }

    private static Color GetContrastTextColor(Color bg)
    {
        double luminance = (0.299 * bg.R + 0.587 * bg.G + 0.114 * bg.B) / 255.0;
        return luminance > 0.58 ? Color.FromRgb(0x0A, 0x0A, 0x0A) : Colors.White;
    }
}
