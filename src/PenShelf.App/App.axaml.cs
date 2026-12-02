using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using PenShelf.App.Services;
using PenShelf.App.ViewModels;
using PenShelf.App.Views;
using PenShelf.Core;
using PenShelf.Core.Catalog;
using PenShelf.Core.Images;
using PenShelf.Core.Library;
using PenShelf.Core.Pen;
using PenShelf.Core.Transfers;

namespace PenShelf.App;

public partial class App : Application
{
    private HttpClient? _http;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("PenShelf/0.1");

            var paths = AppPaths.Default;
            var covers = new CoverCache(_http, paths);
            // Resolved lazily: the main window is created below.
            var launcher = new AvaloniaUrlLauncher(() => desktop.MainWindow);
            var transfers = new TransferQueue(new BookStore(_http, paths), new PenWriter());

            // The catalog offers "Upload to pen", the pen panel decides; the proxy breaks the construction cycle.
            var uploadTarget = new UploadTargetProxy();
            var catalog = new CatalogViewModel(
                new CatalogClient(_http, paths, CatalogClient.ResolveUrl()), covers, launcher, uploadTarget);

            var watcher = new PenWatcher(new SystemDriveProvider(), TimeSpan.FromSeconds(2));
            var pen = new PenViewModel(watcher, catalog, covers, transfers);
            uploadTarget.Inner = pen;

            desktop.MainWindow = new MainWindow
            {
                DataContext = new MainWindowViewModel(catalog, pen, new TransferBarViewModel(transfers)),
            };
            desktop.Exit += (_, _) =>
            {
                // Cancels a running upload; the writer removes its partial file from the pen.
                transfers.DisposeAsync().AsTask().GetAwaiter().GetResult();
                watcher.DisposeAsync().AsTask().GetAwaiter().GetResult();
                _http.Dispose();
            };
            _ = catalog.InitializeAsync();
            watcher.Start();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
