namespace PenShelf.App.ViewModels;

/// <summary>Builds the names screen readers announce for list rows.</summary>
public static class AccessibleText
{
    /// <summary>Joins the non-empty parts with commas, which screen readers read as short pauses.</summary>
    public static string Join(params string?[] parts) =>
        string.Join(", ", parts.Where(p => !string.IsNullOrWhiteSpace(p)));
}
