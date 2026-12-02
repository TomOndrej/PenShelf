using System.Globalization;
using PenShelf.Core;
using PenShelf.Core.Pen;

namespace PenShelf.App.ViewModels;

public sealed class PenFileViewModel(PenFile file)
{
    public PenFile File { get; } = file;
    public string Name => File.Name;

    public string Details { get; } = string.Format(CultureInfo.CurrentCulture, "{0} · {1:d}",
        SizeFormat.Rounded(file.Size, CultureInfo.CurrentCulture), file.LastWriteTime.LocalDateTime);
}
