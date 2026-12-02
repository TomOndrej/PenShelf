using System.Text.RegularExpressions;

namespace PenShelf.Core.Matching;

/// <summary>
/// Normalizes book file names and titles so that an old file on the pen ("Atlas_sveta.bnl") can be paired with
/// a catalog book ("Atlas světa", "atlas_sveta_1978.bnl"). Matching on the resulting keys is exact, not fuzzy:
/// fuzzy scoring produced wrong pairs on a real pen.
/// </summary>
public static partial class FileNameKey
{
    [GeneratedRegex(@"(\.bnl)+$", RegexOptions.IgnoreCase)]
    private static partial Regex Extension();

    // "_3571", " 3571", "-3571" and the upload timestamp variant "_3328-20220222-123801".
    [GeneratedRegex(@"[ _-](\d{3,5})(-\d{8}-\d{6})?$")]
    private static partial Regex NumberSuffix();

    [GeneratedRegex(@"[^a-z0-9]+")]
    private static partial Regex NonAlphanumeric();

    public static string Key(string fileNameOrTitle)
    {
        var s = Extension().Replace(fileNameOrTitle.Trim(), "");
        s = NumberSuffix().Replace(s, "");
        s = SearchText.Normalize(s);
        return NonAlphanumeric().Replace(s, " ").Trim();
    }

    /// <summary>Book number from the file name suffix ("…_3571.bnl" → "3571"), or null.</summary>
    public static string? Number(string fileName)
    {
        var m = NumberSuffix().Match(Extension().Replace(fileName.Trim(), ""));
        return m.Success ? m.Groups[1].Value : null;
    }
}
