using Avalonia.Controls;
using PenShelf.Core;

namespace PenShelf.App.Services;

/// <summary>Opens a web page in the user's default browser.</summary>
public interface IUrlLauncher
{
    Task<bool> OpenAsync(string url);
}

/// <summary>Uses Avalonia's cross-platform launcher of the given window.</summary>
public sealed class AvaloniaUrlLauncher(Func<TopLevel?> topLevel) : IUrlLauncher
{
    public async Task<bool> OpenAsync(string url)
    {
        if (!UrlPolicy.IsAllowed(url) || topLevel() is not { } top) return false;
        return await top.Launcher.LaunchUriAsync(new Uri(url));
    }
}
