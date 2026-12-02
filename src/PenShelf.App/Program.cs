using Avalonia;
using PenShelf.App.Diagnostics;
using PenShelf.App.Localization;
using PenShelf.Core;

namespace PenShelf.App;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        Loc.ApplyCulture(args);
        AppLog.Start(AppPaths.Default, args);
        CrashHandler.InstallProcessHandlers();
        try
        {
            BuildAvaloniaApp()
                .AfterSetup(_ => AvaloniaLogSink.Install())
                .StartWithClassicDesktopLifetime(args);
        }
        finally
        {
            AppLog.Stop();
        }
    }

    // Also used by the Avalonia previewer.
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}
