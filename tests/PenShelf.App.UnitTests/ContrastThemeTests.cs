using Avalonia.Platform;
using PenShelf.App.Theming;

namespace PenShelf.App.UnitTests;

public sealed class ContrastThemeTests
{
    [Theory]
    [InlineData(PlatformThemeVariant.Light)]
    [InlineData(PlatformThemeVariant.Dark)]
    public void NoHighContrast_FollowsTheSystemTheme(PlatformThemeVariant system) =>
        Assert.Null(ContrastTheme.Select(Values(system, ColorContrastPreference.NoPreference), systemWindowIsDark: true));

    [Theory]
    [InlineData(true, PlatformThemeVariant.Light)]
    [InlineData(false, PlatformThemeVariant.Dark)]
    public void HighContrast_UsesTheSystemWindowColor_OverTheAppTheme(bool windowIsDark, PlatformThemeVariant appTheme)
    {
        var variant = ContrastTheme.Select(Values(appTheme, ColorContrastPreference.High), windowIsDark);
        Assert.Same(windowIsDark ? ContrastTheme.HighContrastDark : ContrastTheme.HighContrastLight, variant);
    }

    [Theory]
    [InlineData(PlatformThemeVariant.Dark)]
    [InlineData(PlatformThemeVariant.Light)]
    public void HighContrast_WithoutAWindowColor_UsesTheAppTheme(PlatformThemeVariant appTheme)
    {
        var variant = ContrastTheme.Select(Values(appTheme, ColorContrastPreference.High), systemWindowIsDark: null);
        Assert.Same(appTheme == PlatformThemeVariant.Dark ? ContrastTheme.HighContrastDark : ContrastTheme.HighContrastLight,
            variant);
    }

    [Fact]
    public void HighContrastVariants_InheritFluentsLightAndDark()
    {
        Assert.Equal(Avalonia.Styling.ThemeVariant.Dark, ContrastTheme.HighContrastDark.InheritVariant);
        Assert.Equal(Avalonia.Styling.ThemeVariant.Light, ContrastTheme.HighContrastLight.InheritVariant);
    }

    private static PlatformColorValues Values(PlatformThemeVariant theme, ColorContrastPreference contrast) =>
        new() { ThemeVariant = theme, ContrastPreference = contrast };
}
