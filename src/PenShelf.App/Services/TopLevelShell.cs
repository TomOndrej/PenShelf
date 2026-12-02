using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using PenShelf.App.ViewModels;

namespace PenShelf.App.Services;

/// <summary>Clipboard and file manager of a window (resolved lazily: the window may not exist yet).</summary>
public sealed class TopLevelShell(Func<TopLevel?> topLevel) : IProblemReportShell
{
    public async Task CopyAsync(string text)
    {
        if (topLevel()?.Clipboard is { } clipboard) await clipboard.SetTextAsync(text);
    }

    public async Task OpenFolderAsync(string path)
    {
        if (topLevel() is { } top) await top.Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(path));
    }
}
