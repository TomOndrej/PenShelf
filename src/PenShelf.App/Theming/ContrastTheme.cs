using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;

namespace PenShelf.App.Theming;

/// <summary>
/// Follows the operating system's high contrast setting. FluentTheme has no high contrast variant, so the app
/// switches to its own variants: they inherit Fluent's dark or light resources and override the app's palette
/// (Styles/Palette.axaml) with a single foreground color.
/// </summary>
public static class ContrastTheme
{
    public static readonly ThemeVariant HighContrastDark = new("HighContrastDark", ThemeVariant.Dark);
    public static readonly ThemeVariant HighContrastLight = new("HighContrastLight", ThemeVariant.Light);

    /// <summary>
    /// The variant to request: null follows the system light/dark theme. In high contrast the system window
    /// color decides (a high contrast theme can be light or dark regardless of the app light/dark setting).
    /// </summary>
    public static ThemeVariant? Select(PlatformColorValues values, bool? systemWindowIsDark)
    {
        if (values.ContrastPreference != ColorContrastPreference.High)
            return null;
        var dark = systemWindowIsDark ?? values.ThemeVariant == PlatformThemeVariant.Dark;
        return dark ? HighContrastDark : HighContrastLight;
    }

    /// <summary>Applies the variant now and whenever the system colors change.</summary>
    public static void Follow(Application app)
    {
        if (app.PlatformSettings is not { } settings)
            return;

        void Apply() =>
            app.RequestedThemeVariant = Select(settings.GetColorValues(), SystemWindowIsDark()) ?? ThemeVariant.Default;

        Apply();
        settings.ColorValuesChanged += (_, _) => Dispatcher.UIThread.Post(Apply);
    }

    private static bool? SystemWindowIsDark()
    {
        if (!OperatingSystem.IsWindows())
            return null;
        var bgr = GetSysColor(ColorWindow);
        double r = bgr & 0xFF, g = (bgr >> 8) & 0xFF, b = (bgr >> 16) & 0xFF;
        return (0.2126 * r) + (0.7152 * g) + (0.0722 * b) < 128;
    }

    private const int ColorWindow = 5;

    [DllImport("user32.dll")]
    private static extern uint GetSysColor(int index);
}
