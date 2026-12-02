using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.Logging;
using PenShelf.App.Diagnostics;
using PenShelf.App.ViewModels;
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
            CrashHandler.InstallUiHandler(desktop);
            var host = AppHost.Create(AppHostOptions.Production(), () => desktop.MainWindow);
            var window = new MainWindow { DataContext = host.MainViewModel };
            desktop.MainWindow = window;
            desktop.Exit += (_, _) => host.DisposeAsync().AsTask().GetAwaiter().GetResult();
            window.Opened += (_, _) =>
            {
                if (CrashHandler.TakePendingReport() is { } report)
                    host.ShowProblemReport(ProblemReportKind.PreviousCrash, report);
            };
            _ = host.StartAsync().ContinueWith(
                t => AppLog.For("PenShelf").LogError(t.Exception, "Start-up failed"),
                CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
        }

        base.OnFrameworkInitializationCompleted();
    }
}
