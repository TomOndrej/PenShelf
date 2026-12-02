using Avalonia;
using Avalonia.Headless;
using PenShelf.App;
using PenShelf.App.UiTests;

[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]
// The UI language is process-wide (CultureInfo defaults), so UI tests must not run in parallel.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace PenShelf.App.UiTests;

/// <summary>The real application (XAML, styles, bindings) on the headless platform with Skia rendering.</summary>
public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
