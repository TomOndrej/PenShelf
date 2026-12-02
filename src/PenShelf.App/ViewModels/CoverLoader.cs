using Avalonia.Media.Imaging;
using PenShelf.Core.Images;

namespace PenShelf.App.ViewModels;

/// <summary>Downloads (via <see cref="CoverCache"/>) and decodes a small cover thumbnail.</summary>
public static class CoverLoader
{
    private const int DecodeWidth = 96;

    /// <summary>Returns null when the image cannot be downloaded or decoded; the row then keeps its placeholder.</summary>
    public static async Task<Bitmap?> LoadAsync(CoverCache cache, string url)
    {
        var path = await cache.GetAsync(url);
        if (path is null) return null;

        return await Task.Run(() =>
        {
            try
            {
                using var stream = File.OpenRead(path);
                return Bitmap.DecodeToWidth(stream, DecodeWidth);
            }
            catch (Exception)
            {
                // Corrupt or unsupported image.
                return null;
            }
        });
    }
}
