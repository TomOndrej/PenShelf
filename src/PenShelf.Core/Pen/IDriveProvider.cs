namespace PenShelf.Core.Pen;

/// <summary>Snapshot of one mounted drive or volume.</summary>
public sealed record DriveSnapshot(
    string Root,
    string? Label,
    DriveType Type,
    bool IsReady,
    long TotalBytes,
    long FreeBytes);

/// <summary>Source of mounted drives; abstracted so that detection can be tested without real hardware.</summary>
public interface IDriveProvider
{
    IReadOnlyList<DriveSnapshot> GetDrives();
}

public sealed class SystemDriveProvider : IDriveProvider
{
    public IReadOnlyList<DriveSnapshot> GetDrives()
    {
        var result = new List<DriveSnapshot>();
        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                var ready = drive.IsReady;
                result.Add(new DriveSnapshot(
                    drive.RootDirectory.FullName,
                    ready ? drive.VolumeLabel : null,
                    drive.DriveType,
                    ready,
                    ready ? drive.TotalSize : 0,
                    ready ? drive.AvailableFreeSpace : 0));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A drive that disappears or refuses access while being queried is simply not a candidate.
            }
        }
        return result;
    }
}
