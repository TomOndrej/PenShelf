using CommunityToolkit.Mvvm.ComponentModel;
using PenShelf.App.Localization;
using PenShelf.Core.Settings;

namespace PenShelf.App.ViewModels;

/// <summary>The language picker: switches the UI at once and remembers the choice for the next start.</summary>
public sealed partial class LanguageViewModel : ObservableObject
{
    private readonly UserSettingsStore _settings;

    public LanguageViewModel(UserSettingsStore settings)
    {
        _settings = settings;
        Selected = Loc.Current;
    }

    public IReadOnlyList<UiLanguage> Languages => Loc.Languages;

    [ObservableProperty]
    public partial UiLanguage Selected { get; set; }

    partial void OnSelectedChanged(UiLanguage value)
    {
        // Null while the ComboBox rebuilds its items; the language stays as it is.
        if (value is null || value == Loc.Current) return;
        _settings.Save(_settings.Load() with { Language = value.CultureName });
        Loc.SetLanguage(value);
    }
}
