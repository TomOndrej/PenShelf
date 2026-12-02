namespace PenShelf.Core;

public static class SizeFormat
{
    private const double KiB = 1024;
    private const double MiB = KiB * 1024;
    private const double GiB = MiB * 1024;

    /// <summary>Whole kilobytes below one megabyte ("164 kB"), whole megabytes otherwise ("96 MB").</summary>
    public static string Rounded(long bytes, IFormatProvider? provider = null) =>
        bytes < MiB
            ? string.Format(provider, "{0:0} kB", bytes / KiB)
            : string.Format(provider, "{0:0} MB", bytes / MiB);

    /// <summary>"1.2 GB" from one gigabyte up, otherwise <see cref="Rounded"/>; the decimal separator follows the provider.</summary>
    public static string Auto(long bytes, IFormatProvider? provider = null) =>
        bytes >= GiB ? string.Format(provider, "{0:0.0} GB", bytes / GiB) : Rounded(bytes, provider);
}
