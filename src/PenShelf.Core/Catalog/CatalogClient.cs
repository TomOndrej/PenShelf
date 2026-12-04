using System.Net;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System.Net.Http.Headers;

namespace PenShelf.Core.Catalog;

public enum RefreshStatus
{
    /// <summary>A new catalog was downloaded and saved.</summary>
    Updated,
    /// <summary>The server confirmed the saved catalog is current (HTTP 304).</summary>
    NotModified,
    /// <summary>The download failed; the saved catalog is returned.</summary>
    Offline,
    /// <summary>The download failed and there is no saved catalog.</summary>
    Failed,
}

public sealed record CatalogRefreshResult(BookCatalog? Catalog, RefreshStatus Status, string? Error = null);

/// <summary>Downloads the public catalog and keeps a local copy so the app also works offline.</summary>
public sealed class CatalogClient(HttpClient http, AppPaths paths, Uri catalogUrl, ILogger? logger = null)
{
    private readonly ILogger _log = logger ?? NullLogger.Instance;

    public static readonly Uri DefaultUrl =
        new("https://raw.githubusercontent.com/TomOndrej/albi-katalog/main/catalogs/cz.json");

    /// <summary>Catalog URL, overridable with the PENSHELF_CATALOG_URL environment variable.</summary>
    public static Uri ResolveUrl() =>
        Environment.GetEnvironmentVariable("PENSHELF_CATALOG_URL") is { Length: > 0 } url
            ? new Uri(url)
            : DefaultUrl;

    /// <summary>Returns the saved catalog, or null when there is none or it is unreadable.</summary>
    public async Task<BookCatalog?> LoadCachedAsync(CancellationToken ct = default)
    {
        if (!File.Exists(paths.CatalogFile)) return null;
        try
        {
            return BookCatalog.Parse(await File.ReadAllTextAsync(paths.CatalogFile, ct));
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException)
        {
            _log.LogWarning(ex, "Saved catalog is unreadable");
            return null;
        }
    }

    public async Task<CatalogRefreshResult> RefreshAsync(CancellationToken ct = default)
    {
        var cached = await LoadCachedAsync(ct);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, catalogUrl);
            var etag = cached is not null && File.Exists(paths.CatalogEtagFile)
                ? (await File.ReadAllTextAsync(paths.CatalogEtagFile, ct)).Trim()
                : null;
            if (!string.IsNullOrEmpty(etag) && EntityTagHeaderValue.TryParse(etag, out var tag))
                request.Headers.IfNoneMatch.Add(tag);

            using var response = await http.SendAsync(request, ct);
            if (response.StatusCode == HttpStatusCode.NotModified && cached is not null)
            {
                _log.LogInformation("Catalog not modified ({Books} books)", cached.Books.Count);
                return new CatalogRefreshResult(cached, RefreshStatus.NotModified);
            }

            response.EnsureSuccessStatusCode();
            var json = await response.Content.ReadAsStringAsync(ct);
            var catalog = BookCatalog.Parse(json);

            Directory.CreateDirectory(paths.Root);
            await WriteAtomicallyAsync(paths.CatalogFile, json, ct);
            if (response.Headers.ETag is { } newTag)
                await File.WriteAllTextAsync(paths.CatalogEtagFile, newTag.ToString(), ct);
            else if (File.Exists(paths.CatalogEtagFile))
                File.Delete(paths.CatalogEtagFile);

            _log.LogInformation("Catalog downloaded ({Books} books)", catalog.Books.Count);
            return new CatalogRefreshResult(catalog, RefreshStatus.Updated);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or InvalidDataException
                                   && !ct.IsCancellationRequested)
        {
            _log.LogWarning(ex, "Catalog download failed from {Url}; using {Source}", catalogUrl,
                cached is null ? "nothing" : "the saved copy");
            return cached is not null
                ? new CatalogRefreshResult(cached, RefreshStatus.Offline, ex.Message)
                : new CatalogRefreshResult(null, RefreshStatus.Failed, ex.Message);
        }
    }

    private static async Task WriteAtomicallyAsync(string path, string content, CancellationToken ct)
    {
        var tmp = path + ".tmp";
        await File.WriteAllTextAsync(tmp, content, ct);
        File.Move(tmp, path, overwrite: true);
    }
}
