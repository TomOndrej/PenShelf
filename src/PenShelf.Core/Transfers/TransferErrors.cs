namespace PenShelf.Core.Transfers;

/// <summary>Not enough free space on the pen or on this computer.</summary>
public sealed class InsufficientSpaceException(string message, long required, long available, bool onPen)
    : IOException(message)
{
    public long Required { get; } = required;
    public long Available { get; } = available;
    public bool OnPen { get; } = onPen;
}

/// <summary>A different file with the same name already exists on the pen; it is never overwritten.</summary>
public sealed class NameConflictException(string fileName)
    : IOException($"A different file named '{fileName}' already exists on the pen.")
{
    public string FileName { get; } = fileName;
}

/// <summary>Downloaded or written data does not match the catalog checksums.</summary>
public sealed class ChecksumMismatchException(string message) : IOException(message);

/// <summary>The file could not be downloaded from any of its URLs.</summary>
public sealed class DownloadFailedException(string message, Exception? inner = null) : IOException(message, inner);
