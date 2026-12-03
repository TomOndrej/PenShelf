using Avalonia.Headless.XUnit;
using PenShelf.App.ViewModels;
using static PenShelf.App.UiTests.Fakes.TestCatalog;
using static PenShelf.App.UiTests.MainWindowTests;

namespace PenShelf.App.UiTests;

/// <summary>
/// Closing the window must end the process. The exit handler blocks the UI thread until the host has stopped,
/// so stopping may not need that thread; it once did, and every closed app stayed running without a window.
/// </summary>
public sealed class ShutdownTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [AvaloniaFact]
    public async Task Shutdown_FromTheUiThread_FinishesWithAPenConnected()
    {
        await using var ui = await UiSession.StartAsync(nameof(Shutdown_FromTheUiThread_FinishesWithAPenConnected));
        await ui.ConnectAsync(FirstPen(ui));

        Assert.True(ui.Host.Shutdown(Timeout));
    }

    [AvaloniaFact]
    public async Task Shutdown_DuringAnUpload_CancelsItAndLeavesNoPartialFile()
    {
        await using var ui = await UiSession.StartAsync(nameof(Shutdown_DuringAnUpload_CancelsItAndLeavesNoPartialFile));
        var pen = FirstPen(ui);
        await ui.ConnectAsync(pen);
        await WaitForMatchedPen(ui, VelkaKnihaHer, NotOnPen);
        ui.Server.HoldBooks = true;

        ((BookItemViewModel)ui.CatalogRow(VelkaKnihaHer).DataContext!).UploadCommand.Execute(null);
        await ui.WaitUntil(() => ui.Server.Requests.Any(u => u.EndsWith("velka_kniha_her_3000.bnl", StringComparison.Ordinal)),
            "download started");

        Assert.True(ui.Host.Shutdown(Timeout));
        Assert.Empty(Directory.GetFiles(pen.Root, "velka_kniha_her_3000.*"));
    }

    [AvaloniaFact]
    public async Task Shutdown_Twice_IsHarmless()
    {
        await using var ui = await UiSession.StartAsync(nameof(Shutdown_Twice_IsHarmless));

        Assert.True(ui.Host.Shutdown(Timeout));
        Assert.True(ui.Host.Shutdown(Timeout));
        // UiSession disposes the host once more at the end.
    }
}
