using PenShelf.App.ViewModels;

namespace PenShelf.App.UnitTests;

/// <summary>Unit tests of the label filter logic (no window); the click tests are FilterTests in PenShelf.App.UiTests.</summary>
public sealed class FilterChipsTests
{
    private sealed record Row(string Name, BadgeKind? Badge);

    private static readonly Row[] Rows =
    [
        new("a", BadgeKind.NotOnPen),
        new("b", BadgeKind.NotOnPen),
        new("c", BadgeKind.OnPen),
        new("d", BadgeKind.OlderOnPen),
    ];

    private static FilterChips CatalogChips() => new(
        (BadgeKind.NotOnPen, "BadgeNotOnPen"),
        (BadgeKind.OlderOnPen, "BadgeOlderOnPen"),
        (BadgeKind.OnPen, "BadgeOnPen"),
        (BadgeKind.Queued, "BadgeQueued"));

    private static (List<Row> Rows, bool HasLabels) Apply(FilterChips chips, IReadOnlyList<Row> rows, string? search = null) =>
        chips.Apply(rows, r => search is null || r.Name.Contains(search, StringComparison.Ordinal), r => r.Badge);

    private static FilterChipViewModel Chip(FilterChips chips, BadgeKind kind) => chips.Items.Single(c => c.Kind == kind);

    private static string Names(List<Row> rows) => string.Concat(rows.Select(r => r.Name));

    [Fact]
    public void NothingSelected_ShowsAllRows_AndCountsEachLabel()
    {
        var chips = CatalogChips();

        var (rows, hasLabels) = Apply(chips, Rows);

        Assert.Equal("abcd", Names(rows));
        Assert.True(hasLabels);
        Assert.Equal([2, 1, 1, 0], chips.Items.Select(c => c.Count));
    }

    [Fact]
    public void SelectedLabels_ShowRowsWithAnyOfThem()
    {
        var chips = CatalogChips();
        Chip(chips, BadgeKind.NotOnPen).IsSelected = true;
        Assert.Equal("ab", Names(Apply(chips, Rows).Rows));

        Chip(chips, BadgeKind.OnPen).IsSelected = true;
        Assert.Equal("abc", Names(Apply(chips, Rows).Rows));

        // The counts do not depend on the selection, only on the search.
        Assert.Equal([2, 1, 1, 0], chips.Items.Select(c => c.Count));
    }

    [Fact]
    public void Search_AppliesTogetherWithLabels_AndCountsFollowTheSearch()
    {
        var chips = CatalogChips();
        Chip(chips, BadgeKind.NotOnPen).IsSelected = true;

        Assert.Equal("b", Names(Apply(chips, Rows, search: "b").Rows));
        Assert.Equal([1, 0, 0, 0], chips.Items.Select(c => c.Count));
        Assert.Empty(Apply(chips, Rows, search: "c").Rows); // "c" exists, but not with the selected label
    }

    [Fact]
    public void WithoutAnyLabel_FilterIsSuspended_AndSelectionIsKept()
    {
        var chips = CatalogChips();
        Chip(chips, BadgeKind.NotOnPen).IsSelected = true;
        Row[] noPen = [new("a", null), new("b", null), new("c", null)];

        var (rows, hasLabels) = Apply(chips, noPen);

        Assert.Equal("abc", Names(rows));
        Assert.False(hasLabels);
        Assert.All(chips.Items, c => Assert.Equal(0, c.Count));
        Assert.True(Chip(chips, BadgeKind.NotOnPen).IsSelected);
        // Labels are back (pen connected again): the remembered selection applies.
        Assert.Equal("ab", Names(Apply(chips, Rows).Rows));
    }

    [Fact]
    public void LabelsStayAvailable_WhenTheSearchHidesAllLabelledRows()
    {
        var chips = CatalogChips();

        var (rows, hasLabels) = Apply(chips, Rows, search: "x");

        Assert.Empty(rows);
        Assert.True(hasLabels); // the label row must not disappear just because of the search
    }

    [Fact]
    public void Chip_IsHiddenWithoutRows_UnlessSelected()
    {
        var chips = CatalogChips();
        Apply(chips, Rows);
        var queued = Chip(chips, BadgeKind.Queued);
        Assert.False(queued.IsVisible);

        queued.IsSelected = true;

        Assert.True(queued.IsVisible);
        Assert.StartsWith("✓ ", queued.Text);
        Assert.EndsWith(" 0", queued.Text);
    }

    [Fact]
    public void TogglingAChip_RaisesSelectionChangedOnce()
    {
        var chips = CatalogChips();
        var raised = 0;
        chips.SelectionChanged += (_, _) => raised++;

        Chip(chips, BadgeKind.OnPen).IsSelected = true;
        Chip(chips, BadgeKind.OnPen).IsSelected = true; // no change
        Chip(chips, BadgeKind.OnPen).IsSelected = false;

        Assert.Equal(2, raised);
    }
}
