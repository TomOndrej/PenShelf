using Avalonia.Controls;
using PenShelf.App.Services;
using PenShelf.App.ViewModels;
using PenShelf.Core;
using PenShelf.Core.Backups;
using PenShelf.Core.Catalog;
using PenShelf.Core.Images;
using PenShelf.Core.Library;
using PenShelf.Core.Pen;
using PenShelf.Core.Transfers;

namespace PenShelf.App;

/// <summary>Everything the composition root depends on; tests replace the network, the disk and the drives.</summary>
public sealed record AppHostOptions(
    HttpMessageHandler? HttpHandler,
    AppPaths Paths,
    IDriveProvider Drives,
    Uri CatalogUrl,
    TimeSpan PenPollInterval)
{
    public static AppHostOptions Production() => new(
        HttpHandler: null,
        AppPaths.Default,
        new SystemDriveProvider(),
        CatalogClient.ResolveUrl(),
        TimeSpan.FromSeconds(2));

    /// <summary>Clock for the backup retention; tests move it forward.</summary>
    public TimeProvider Time { get; init; } = TimeProvider.System;

    /// <summary>Opens book pages; null uses the system browser through the main window.</summary>
    public IUrlLauncher? UrlLauncher { get; init; }
}

/// <summary>Composition root: builds the view models and the background services they share.</summary>
public sealed class AppHost : IAsyncDisposable
{
    private readonly HttpClient _http;
    private readonly TransferQueue _transfers;

    private AppHost(AppHostOptions options, Func<TopLevel?> mainWindow)
    {
        _http = options.HttpHandler is { } handler ? new HttpClient(handler) : new HttpClient();
        _http.Timeout = TimeSpan.FromSeconds(30);
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("PenShelf/0.1");

        var covers = new CoverCache(_http, options.Paths);
        var launcher = options.UrlLauncher ?? new AvaloniaUrlLauncher(mainWindow);
        Backups = new BackupStore(options.Paths, options.Time);
        _transfers = new TransferQueue(new BookStore(_http, options.Paths), new PenWriter(), Backups);

        // The catalog offers "Upload to pen", the pen panel decides; the proxy breaks the construction cycle.
        var uploadTarget = new UploadTargetProxy();
        Catalog = new CatalogViewModel(
            new CatalogClient(_http, options.Paths, options.CatalogUrl), covers, launcher, uploadTarget);

        Watcher = new PenWatcher(options.Drives, options.PenPollInterval);
        var overlay = new OverlayHost();
        Pen = new PenViewModel(Watcher, Catalog, covers, _transfers, Backups, overlay);
        uploadTarget.Inner = Pen;

        MainViewModel = new MainWindowViewModel(Catalog, Pen, new TransferBarViewModel(_transfers), overlay);
    }

    public CatalogViewModel Catalog { get; }
    public PenViewModel Pen { get; }
    public PenWatcher Watcher { get; }
    public BackupStore Backups { get; }
    public MainWindowViewModel MainViewModel { get; }

    /// <param name="mainWindow">Resolved lazily: the window is usually created after the host.</param>
    public static AppHost Create(AppHostOptions options, Func<TopLevel?> mainWindow) => new(options, mainWindow);

    /// <summary>Loads the catalog and starts watching for pens.</summary>
    public Task StartAsync()
    {
        // Retention cleanup off the UI thread; a damaged backup folder must not stop the app from starting.
        _ = Task.Run(() =>
        {
            try { Backups.Prune(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        });
        Watcher.Start();
        return Catalog.InitializeAsync();
    }

    public async ValueTask DisposeAsync()
    {
        // Cancels a running upload; the writer removes its partial file from the pen.
        await _transfers.DisposeAsync();
        await Watcher.DisposeAsync();
        _http.Dispose();
    }
}
