using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace PenShelf.Core.Images;

/// <summary>Downloads book cover images once and keeps them on disk.</summary>
public sealed class CoverCache(HttpClient http, AppPaths paths, int maxConcurrency = 4)
{
    private readonly SemaphoreSlim _gate = new(maxConcurrency);
    private readonly ConcurrentDictionary<string, Task<string?>> _pending = new(StringComparer.Ordinal);

    /// <summary>Returns the local path of the image, or null when it cannot be downloaded.</summary>
    public Task<string?> GetAsync(string url) => _pending.GetOrAdd(url, LoadAsync);

    public string LocalPathFor(string url)
    {
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(url)));
        var ext = Path.GetExtension(new Uri(url).AbsolutePath);
        if (ext.Length is 0 or > 5) ext = ".img";
        return Path.Combine(paths.CoversDirectory, hash + ext);
    }

    private async Task<string?> LoadAsync(string url)
    {
        var path = LocalPathFor(url);
        if (File.Exists(path)) return path;

        await _gate.WaitAsync();
        try
        {
            Directory.CreateDirectory(paths.CoversDirectory);
            var tmp = path + ".tmp";
            using (var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead))
            {
                response.EnsureSuccessStatusCode();
                await using var source = await response.Content.ReadAsStreamAsync();
                await using var target = File.Create(tmp);
                await source.CopyToAsync(target);
            }
            File.Move(tmp, path, overwrite: true);
            return path;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException)
        {
            // A missing cover is not an error worth surfacing; the row shows a placeholder instead.
            return null;
        }
        finally
        {
            _gate.Release();
        }
    }
}
