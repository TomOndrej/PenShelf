namespace PenShelf.Core;

public static class UrlPolicy
{
    /// <summary>
    /// Only https web pages may be opened in the browser. URLs come from the public catalog, so anything else
    /// (file://, custom schemes) is refused rather than handed to the operating system.
    /// </summary>
    public static bool IsAllowed(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;
}
