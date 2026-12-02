using System.Security.Cryptography;
using PenShelf.Core.Pen;

namespace PenShelf.Core.Matching;

/// <summary>Hashes the beginning of a file; abstracted so that matching can be tested without a pen.</summary>
public interface IPrefixReader
{
    /// <summary>SHA-256 (lowercase hex) of the first <paramref name="length"/> bytes (or the whole file if shorter).</summary>
    Task<string> HashPrefixAsync(string path, int length, CancellationToken ct);
}

public sealed class FilePrefixReader : IPrefixReader
{
    public async Task<string> HashPrefixAsync(string path, int length, CancellationToken ct)
    {
        try
        {
            var buffer = new byte[length];
            var total = 0;
            await using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite,
                             bufferSize: 1, useAsync: true))
            {
                int read;
                while (total < length && (read = await stream.ReadAsync(buffer.AsMemory(total, length - total), ct)) > 0)
                    total += read;
            }
            return Convert.ToHexStringLower(SHA256.HashData(buffer.AsSpan(0, total)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new PenUnavailableException($"Could not read '{path}': {ex.Message}", ex);
        }
    }
}
