using System.Security.Cryptography;

namespace PenShelf.Core;

public static class FileHashing
{
    /// <summary>SHA-256 (lowercase hex) of the whole file.</summary>
    public static async Task<string> HashFileAsync(string path, CancellationToken ct)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, useAsync: true);
        return Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, ct).ConfigureAwait(false));
    }

    /// <summary>SHA-256 of <paramref name="length"/> bytes starting at <paramref name="offset"/> (fewer at the end of the file).</summary>
    public static async Task<string> HashRangeAsync(string path, long offset, int length, CancellationToken ct)
    {
        var buffer = new byte[length];
        var total = 0;
        await using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1, useAsync: true))
        {
            stream.Seek(offset, SeekOrigin.Begin);
            int read;
            while (total < length && (read = await stream.ReadAsync(buffer.AsMemory(total, length - total), ct).ConfigureAwait(false)) > 0)
                total += read;
        }
        return Convert.ToHexStringLower(SHA256.HashData(buffer.AsSpan(0, total)));
    }

    /// <summary>Free space of the volume that holds <paramref name="path"/>, or null when it cannot be determined.</summary>
    public static long? FreeSpace(string path)
    {
        try
        {
            var root = Path.GetPathRoot(Path.GetFullPath(path));
            return string.IsNullOrEmpty(root) ? null : new DriveInfo(root).AvailableFreeSpace;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best effort cleanup (e.g. the pen was unplugged); nothing else to do.
        }
    }
}
