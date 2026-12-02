using System.Globalization;
using System.Resources;
using Avalonia.Markup.Xaml;

[assembly: NeutralResourcesLanguage("cs")]

namespace PenShelf.App.Localization;

/// <summary>Access to the UI strings in Resources/Strings*.resx.</summary>
public static class Loc
{
    private static readonly ResourceManager Resources =
        new("PenShelf.App.Resources.Strings", typeof(Loc).Assembly);

    /// <summary>
    /// Czech is the default UI language regardless of the OS language.
    /// "--lang en" switches to English. Formatting of dates and numbers follows the chosen language.
    /// </summary>
    public static void ApplyCulture(string[] args)
    {
        var lang = "cs-CZ";
        var i = Array.IndexOf(args, "--lang");
        if (i >= 0 && i + 1 < args.Length && args[i + 1].StartsWith("en", StringComparison.OrdinalIgnoreCase))
            lang = "en-US";

        var culture = CultureInfo.GetCultureInfo(lang);
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }

    public static string Get(string key) => Get(key, CultureInfo.CurrentUICulture);

    /// <summary>A text in a given language, e.g. for output that does not follow the UI.</summary>
    public static string Get(string key, CultureInfo culture) =>
        Resources.GetString(key, culture) ?? $"[{key}]";

    public static string Format(string key, params object?[] args) =>
        string.Format(CultureInfo.CurrentCulture, Get(key), args);
}

/// <summary>XAML usage: Text="{loc:Tr CatalogHeader}".</summary>
public sealed class TrExtension(string key) : MarkupExtension
{
    public string Key { get; set; } = key;

    public override object ProvideValue(IServiceProvider serviceProvider) => Loc.Get(Key);
}
