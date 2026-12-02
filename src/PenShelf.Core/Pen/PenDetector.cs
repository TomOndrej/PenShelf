namespace PenShelf.Core.Pen;

/// <summary>A connected Albi pen, identified by its mount point.</summary>
public sealed record PenDrive(string Root, string? Label, long TotalBytes, long FreeBytes)
{
    public string DisplayName => string.IsNullOrEmpty(Label) ? Root : $"{Label} ({Root})";

    /// <summary>Stable identity between two checks; free space is deliberately not part of it.</summary>
    public string Key => $"{Root}|{Label}|{TotalBytes}";
}

public static class PenDetector
{
    public const string PenLabel = "ALBI";
    public const string SystemVoiceFile = "SystemVoiceData.bin";

    // Linux/macOS pseudo and system mounts that can never be a pen; skipping them avoids pointless probing.
    private static readonly string[] SystemMountPrefixes =
        ["/proc", "/sys", "/dev", "/snap", "/boot", "/System/Volumes", "/private/var"];

    public static IReadOnlyList<PenDrive> Detect(IDriveProvider drives) =>
        drives.GetDrives()
            .Where(IsPen)
            .Select(d => new PenDrive(d.Root, string.IsNullOrEmpty(d.Label) ? null : d.Label, d.TotalBytes, d.FreeBytes))
            .OrderBy(p => p.Root, StringComparer.Ordinal)
            .ToList();

    /// <summary>
    /// The drive type is only used to skip obviously wrong drives: on macOS and Linux a USB stick is not
    /// reliably reported as Removable, so the volume label and the pen's system file decide.
    /// </summary>
    public static bool IsPen(DriveSnapshot d)
    {
        if (!d.IsReady) return false;
        if (d.Type is DriveType.Network or DriveType.CDRom or DriveType.Ram or DriveType.NoRootDirectory) return false;
        if (d.Root == "/" || SystemMountPrefixes.Any(p => d.Root.StartsWith(p, StringComparison.Ordinal))) return false;

        return string.Equals(d.Label, PenLabel, StringComparison.OrdinalIgnoreCase)
               || File.Exists(Path.Combine(d.Root, SystemVoiceFile));
    }
}
