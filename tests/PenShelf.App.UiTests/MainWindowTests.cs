using System.Security.Cryptography;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using PenShelf.App.UiTests.Fakes;
using PenShelf.App.Views;
using static PenShelf.App.UiTests.Fakes.TestCatalog;

namespace PenShelf.App.UiTests;

/// <summary>Click tests of the main window: catalog on the left, pen on the right, uploads at the bottom.</summary>
public sealed class MainWindowTests
{
    private const string NotOnPen = "Není v tužce";
    private const string OnPen = "V tužce";
    private const string OlderOnPen = "Starší v tužce";

    /// <summary>
    /// Pen with the current Doprava, an older Zvěrolékař (other content, old file name) and an unknown file.
    /// </summary>
    private static FakePen FirstPen(UiSession ui) =>
        ui.NewPen("pen1")
            .WithFile("doprava_1001.bnl", ui.Catalog.Content(Doprava))
            .WithFile("Zverolekar.bnl", Bytes("old zverolekar", 6_500))
            .WithFile("neznama.bnl", Bytes("unknown", 1_234));

    /// <summary>Pen with only Velká kniha her.</summary>
    private static FakePen SecondPen(UiSession ui) =>
        ui.NewPen("pen2").WithFile("velka_kniha_her_3000.bnl", ui.Catalog.Content(VelkaKnihaHer));

    private static Task WaitForMatchedPen(UiSession ui, string title, string badge) =>
        ui.WaitUntil(() => ui.CatalogBadge(title) == badge, $"catalog badge '{badge}' on '{title}'");

    [AvaloniaFact]
    public async Task Catalog_LoadsAndShowsAllBooks()
    {
        await using var ui = await UiSession.StartAsync(nameof(Catalog_LoadsAndShowsAllBooks));

        Assert.Equal(
            ui.Catalog.Books.Select(b => b.Title).Order(StringComparer.Create(new("cs-CZ"), true)),
            ui.CatalogRows().Select(r => ((ViewModels.BookItemViewModel)r.DataContext!).Title));
        Assert.True(ui.ShowsTextStartingWith("Knížek: 4"));
        Assert.True(ui.ShowsText("č. 2600 · 7 kB"));
        ui.Screenshot("catalog");
    }

    [AvaloniaFact]
    public async Task Search_FiltersRows_AndReportsNoResults()
    {
        await using var ui = await UiSession.StartAsync(nameof(Search_FiltersRows_AndReportsNoResults));

        ui.Click(ui.SearchBox);
        ui.Type("zvero");
        await ui.WaitUntil(() => ui.CatalogRows().Count == 1, "one row left");
        Assert.NotNull(ui.CatalogRow(Zverolekar));
        Assert.True(ui.ShowsTextStartingWith("Zobrazeno 1 z 4"));

        ui.Type("xyz");
        await ui.WaitUntil(() => ui.CatalogRows().Count == 0, "no rows left");
        Assert.True(ui.ShowsText("Nic nenalezeno"));
        ui.Screenshot("no-results");
    }

    [AvaloniaFact]
    public async Task WithoutPen_PanelAsksToConnect_AndCatalogHasNoBadges()
    {
        await using var ui = await UiSession.StartAsync(nameof(WithoutPen_PanelAsksToConnect_AndCatalogHasNoBadges));

        Assert.True(ui.ShowsText("Připojte Albi tužku k počítači"));
        Assert.All(ui.CatalogRows(), row => Assert.Null(UiSession.Badge(row)));
    }

    [AvaloniaFact]
    public async Task ConnectingPen_ListsFiles_AndMarksCatalog()
    {
        await using var ui = await UiSession.StartAsync(nameof(ConnectingPen_ListsFiles_AndMarksCatalog));

        await ui.ConnectAsync(FirstPen(ui));
        await WaitForMatchedPen(ui, Doprava, OnPen);

        Assert.Equal(OlderOnPen, ui.CatalogBadge(Zverolekar));
        Assert.Equal(NotOnPen, ui.CatalogBadge(VelkaKnihaHer));
        Assert.Equal(NotOnPen, ui.CatalogBadge(Atlas));

        await ui.WaitUntil(() => ui.PenRows().Count == 3, "three pen rows");
        Assert.Equal("Aktuální", UiSession.Badge(ui.PenRow("doprava_1001.bnl")));
        Assert.Equal("Starší verze", UiSession.Badge(ui.PenRow("Zverolekar.bnl")));
        Assert.Equal("Neznámý", UiSession.Badge(ui.PenRow("neznama.bnl")));
        ui.Screenshot("pen-connected");
    }

    [AvaloniaFact]
    public async Task SwitchingPens_UpdatesCatalogBadges()
    {
        await using var ui = await UiSession.StartAsync(nameof(SwitchingPens_UpdatesCatalogBadges));
        var second = SecondPen(ui);
        await ui.ConnectAsync(FirstPen(ui));
        await ui.ConnectAsync(second);
        await WaitForMatchedPen(ui, Doprava, OnPen); // the first pen stays selected

        var picker = ui.Single<PenPanel>().GetVisualDescendants().OfType<ComboBox>().Single();
        await ui.WaitUntil(() => picker.IsEffectivelyVisible, "pen picker shown");
        ui.Click(picker);
        await ui.WaitUntil(() => picker.IsDropDownOpen, "pen picker open");
        var item = ui.Visible<ComboBoxItem>().Single(i => i.DataContext is Core.Pen.PenDrive d && d.Root == second.Root);
        ui.Click(item);

        await WaitForMatchedPen(ui, VelkaKnihaHer, OnPen);
        Assert.Equal(NotOnPen, ui.CatalogBadge(Doprava));
        Assert.Equal(NotOnPen, ui.CatalogBadge(Zverolekar));
        ui.Screenshot("second-pen");
    }

    [AvaloniaFact]
    public async Task DisconnectingPen_RemovesBadges()
    {
        await using var ui = await UiSession.StartAsync(nameof(DisconnectingPen_RemovesBadges));
        var pen = FirstPen(ui);
        await ui.ConnectAsync(pen);
        await WaitForMatchedPen(ui, Doprava, OnPen);

        await ui.DisconnectAsync(pen);

        await ui.WaitUntil(() => ui.CatalogRows().All(r => UiSession.Badge(r) is null), "badges removed");
        Assert.True(ui.ShowsText("Připojte Albi tužku k počítači"));
    }

    [AvaloniaFact]
    public async Task UploadFromContextMenu_CopiesVerifiedFileToPen()
    {
        await using var ui = await UiSession.StartAsync(nameof(UploadFromContextMenu_CopiesVerifiedFileToPen));
        var pen = FirstPen(ui);
        await ui.ConnectAsync(pen);
        await WaitForMatchedPen(ui, VelkaKnihaHer, NotOnPen);

        var items = await ui.OpenContextMenuAsync(ui.CatalogRow(VelkaKnihaHer));
        var upload = items[0];
        Assert.Equal($"Nahrát do tužky {pen.DisplayName}", upload.Header);
        Assert.True(upload.IsEffectivelyEnabled);
        ui.Screenshot("context-menu");
        ui.Click(upload);

        await WaitForMatchedPen(ui, VelkaKnihaHer, OnPen);
        await ui.WaitUntil(() => ui.ShowsText($"Nahráno: {VelkaKnihaHer}"), "upload done message");
        var written = File.ReadAllBytes(pen.PathOf("velka_kniha_her_3000.bnl"));
        Assert.Equal(SHA256.HashData(ui.Catalog.Content(VelkaKnihaHer)), SHA256.HashData(written));
        Assert.Empty(Directory.GetFiles(pen.Root, "*.part"));
        await ui.WaitUntil(() => ui.PenRows().Count == 4, "uploaded file listed on the pen");
        ui.Screenshot("uploaded");
    }

    [AvaloniaFact]
    public async Task ContextMenu_BookAlreadyOnPen_DisablesUpload()
    {
        await using var ui = await UiSession.StartAsync(nameof(ContextMenu_BookAlreadyOnPen_DisablesUpload));
        await ui.ConnectAsync(FirstPen(ui));
        await WaitForMatchedPen(ui, Doprava, OnPen);

        var items = await ui.OpenContextMenuAsync(ui.CatalogRow(Doprava));

        Assert.Equal("Už je v tužce", items[0].Header);
        Assert.False(items[0].IsEffectivelyEnabled);
    }

    [AvaloniaFact]
    public async Task OpenBookPage_FromContextMenuAndEnterKey()
    {
        await using var ui = await UiSession.StartAsync(nameof(OpenBookPage_FromContextMenuAndEnterKey));
        var atlas = ui.Catalog.Book(Atlas);

        var items = await ui.OpenContextMenuAsync(ui.CatalogRow(Atlas));
        var open = items.Single(i => (string?)i.Header == "Otevřít stránku knížky");
        ui.Click(open);
        await ui.WaitUntil(() => ui.Launcher.Opened.Count == 1, "page opened from the menu");
        Assert.Equal(atlas.PageUrl, ui.Launcher.Opened[0]);

        var zverolekar = ui.Catalog.Book(Zverolekar);
        ui.Click(ui.CatalogRow(Zverolekar));
        ui.PressKey(Key.Enter, PhysicalKey.Enter);
        await ui.WaitUntil(() => ui.Launcher.Opened.Count == 2, "page opened with Enter");
        Assert.Equal(zverolekar.PageUrl, ui.Launcher.Opened[1]);
    }

    [AvaloniaFact]
    public async Task HoveringTrimmedTitle_ShowsFullTitleAndDetails()
    {
        await using var ui = await UiSession.StartAsync(nameof(HoveringTrimmedTitle_ShowsFullTitleAndDetails), width: 700);
        var texts = ui.CatalogRow(Atlas).GetVisualDescendants().OfType<StackPanel>()
            .First(p => ToolTip.GetTip(p) is not null);

        ui.Hover(texts);
        await ui.WaitUntil(() => ToolTip.GetIsOpen(texts), "tooltip open");

        var tip = (Control)ToolTip.GetTip(texts)!;
        var lines = tip.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text).ToList();
        Assert.Equal([Atlas, "8 kB"], lines);
        ui.Screenshot("tooltip");
    }

    [AvaloniaFact]
    public async Task EnglishUi_ShowsEnglishTexts()
    {
        await using var ui = await UiSession.StartAsync(nameof(EnglishUi_ShowsEnglishTexts), language: "en");
        await ui.ConnectAsync(FirstPen(ui));

        await WaitForMatchedPen(ui, Doprava, "On pen");
        Assert.Equal("Not on pen", ui.CatalogBadge(Atlas));
        Assert.Equal("Older on pen", ui.CatalogBadge(Zverolekar));
        var items = await ui.OpenContextMenuAsync(ui.CatalogRow(Atlas));
        Assert.Contains(items, i => (string?)i.Header == "Open book page");
        ui.Screenshot("english");
    }
}
