using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace PenShelf.App.Theming;

/// <summary>
/// Fluent's TextBox template draws the placeholder at Opacity 0.5, which leaves it at about 2:1 against the box
/// (WCAG 1.4.3 needs 4.5:1). The template value beats any style, so it is replaced by a local value here; the color
/// itself comes from the TextBox PlaceholderForeground style in Styles/Badges.axaml.
/// </summary>
public static class PlaceholderContrast
{
    public static void Install() =>
        TemplatedControl.TemplateAppliedEvent.AddClassHandler<TextBox>((_, e) =>
        {
            if (e.NameScope.Find<TextBlock>("PART_Placeholder") is { } placeholder)
                placeholder.Opacity = 1;
        });
}
