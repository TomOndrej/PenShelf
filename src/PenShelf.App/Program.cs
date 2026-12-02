using Avalonia;
using PenShelf.App.Localization;

namespace PenShelf.App;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        Loc.ApplyCulture(args);
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    // Also used by the Avalonia previewer.
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}
