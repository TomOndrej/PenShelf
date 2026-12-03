using Avalonia;
using PenShelf.App.Diagnostics;
using PenShelf.App.Localization;
using PenShelf.Core;
using PenShelf.Core.Settings;

namespace PenShelf.App;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        AppLog.Start(AppPaths.Default, args);
        var saved = new UserSettingsStore(AppPaths.Default, AppLog.For("Settings")).Load();
        Loc.SetLanguage(Loc.ResolveLanguage(args, saved.Language));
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
