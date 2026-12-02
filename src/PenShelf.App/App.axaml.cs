using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using PenShelf.App.Views;

namespace PenShelf.App;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        // Headless UI tests have no desktop lifetime; they create their own AppHost and window.
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var host = AppHost.Create(AppHostOptions.Production(), () => desktop.MainWindow);
            desktop.MainWindow = new MainWindow { DataContext = host.MainViewModel };
            desktop.Exit += (_, _) => host.DisposeAsync().AsTask().GetAwaiter().GetResult();
            _ = host.StartAsync();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
