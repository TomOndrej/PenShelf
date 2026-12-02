using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using PenShelf.App.ViewModels;
using PenShelf.App.Views;
using PenShelf.Core;
using PenShelf.Core.Catalog;
using PenShelf.Core.Images;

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
            var catalog = new CatalogViewModel(
                new CatalogClient(_http, paths, CatalogClient.ResolveUrl()),
                new CoverCache(_http, paths));

            desktop.MainWindow = new MainWindow { DataContext = new MainWindowViewModel(catalog) };
            desktop.Exit += (_, _) => _http.Dispose();
            _ = catalog.InitializeAsync();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
