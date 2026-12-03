using System.Text;
using System.Text.RegularExpressions;

namespace PenShelf.Core.Matching;

/// <summary>
/// Normalizes book file names and titles so that an old file on the pen ("Atlas_sveta.bnl") can be paired with
/// a catalog book ("Atlas světa", "atlas_sveta_1978.bnl"). Matching on the resulting keys is exact, not fuzzy:
/// fuzzy scoring produced wrong pairs on a real pen. The only wildcard is <see cref="LostLetterPattern"/>: a fixed
/// rule for letters that the tool which wrote the pen could not encode and replaced with "_".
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

    /// <summary>
    /// Pattern for names whose "_" may stand for a letter the writing tool could not encode ("Ka_párkova hudebka"
    /// for "Kašpárkova hudebka", "Starověké _ecko" for "Starověké Řecko"). Each "_" matches one letter, a space or
    /// nothing; the pattern must match a whole <see cref="Key"/>. Null when the name has no "_".
    /// </summary>
    public static Regex? LostLetterPattern(string fileName)
    {
        var s = Extension().Replace(fileName.Trim(), "");
        s = NumberSuffix().Replace(s, "");
        if (!s.Contains('_')) return null;

        var parts = SearchText.Normalize(s).Split('_').Select(p => NonAlphanumeric().Replace(p, " ")).ToArray();
        parts[0] = parts[0].TrimStart();
        parts[^1] = parts[^1].TrimEnd();
        var sb = new StringBuilder("^");
        for (var i = 0; i < parts.Length; i++)
        {
            var part = parts[i];
            // "a _ b": the "_" is a plain separator, keep a single space around it.
            if (i > 0 && part.StartsWith(' ') && parts[i - 1].EndsWith(' ')) part = part[1..];
            if (i > 0) sb.Append("[a-z ]?");
            sb.Append(Regex.Escape(part));
        }
        return new Regex(sb.Append('$').ToString(), RegexOptions.CultureInvariant);
    }

    /// <summary>Book number from the file name suffix ("…_3571.bnl" → "3571"), or null.</summary>
    public static string? Number(string fileName)
    {
        var m = NumberSuffix().Match(Extension().Replace(fileName.Trim(), ""));
        return m.Success ? m.Groups[1].Value : null;
    }
}
