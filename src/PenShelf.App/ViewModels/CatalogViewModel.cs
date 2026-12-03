using System.Globalization;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PenShelf.App.Localization;
using PenShelf.App.Services;
using PenShelf.Core;
using PenShelf.Core.Catalog;
using PenShelf.Core.Images;

namespace PenShelf.App.ViewModels;

public sealed partial class CatalogViewModel : ObservableObject
{
    private readonly CatalogClient _client;
    private readonly CoverCache _covers;
    private readonly IUrlLauncher _launcher;
    private readonly IUploadTarget _uploadTarget;

    public CatalogViewModel(CatalogClient client, CoverCache covers, IUrlLauncher launcher, IUploadTarget uploadTarget)
    {
        _client = client;
        _covers = covers;
        _launcher = launcher;
        _uploadTarget = uploadTarget;
        Chips = new FilterChips(
            (BadgeKind.NotOnPen, "BadgeNotOnPen"),
            (BadgeKind.OlderOnPen, "BadgeOlderOnPen"),
            (BadgeKind.OnPen, "BadgeOnPen"),
            (BadgeKind.Queued, "BadgeQueued"));
        Chips.SelectionChanged += (_, _) => ApplyFilter();
        // One subscription for all rows (rows are recreated when the catalog changes, so they must not subscribe).
        uploadTarget.Changed += (_, _) =>
        {
            foreach (var row in _all) row.RefreshUploadState();
            ApplyFilter(); // labels changed: counts and the label filter
        };
    }

    /// <summary>Clickable labels above the list (shown once the selected pen is matched).</summary>
    public FilterChips Chips { get; }

    /// <summary>The "?" button in the panel header; the main window owns the report and sets it once.</summary>
    public ICommand? ReportProblemCommand { get; set; }

    /// <summary>The language picker in the panel header; the main window owns it and sets it once.</summary>
    public LanguageViewModel? Language { get; set; }

    [ObservableProperty]
    public partial bool HasChips { get; private set; }

    private List<BookItemViewModel> _all = [];
    private BookCatalog? _catalog;
    private bool _offline;

    [ObservableProperty]
    public partial IReadOnlyList<BookItemViewModel> Books { get; private set; } = [];

    [ObservableProperty]
    public partial string SearchQuery { get; set; } = "";

    [ObservableProperty]
    public partial string StatusText { get; private set; } = Loc.Get("StatusLoading");

    [ObservableProperty]
    public partial string? ErrorText { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    public partial BookItemViewModel? SelectedBook { get; set; }

    /// <summary>Enter on the selected row: same action as the context menu item.</summary>
    [RelayCommand]
    private Task OpenSelectedPageAsync() =>
        SelectedBook?.OpenPageCommand is { } cmd && cmd.CanExecute(null) ? cmd.ExecuteAsync(null) : Task.CompletedTask;

    /// <summary>Ctrl+U on the selected row: upload (or update) it, same as the context menu item.</summary>
    [RelayCommand]
    private void UploadSelected()
    {
        if (SelectedBook?.UploadCommand is { } cmd && cmd.CanExecute(null)) cmd.Execute(null);
    }

    public bool HasNoResults => _all.Count > 0 && Books.Count == 0;

    /// <summary>The catalog currently shown, or null before the first successful load.</summary>
    public BookCatalog? Current => _catalog;

    /// <summary>Raised on the UI thread when a catalog with different content is shown.</summary>
    public event EventHandler? CatalogChanged;

    /// <summary>Shows the saved catalog immediately, then refreshes it from the internet.</summary>
    public async Task InitializeAsync()
    {
        var cached = await _client.LoadCachedAsync();
        if (cached is not null) Show(cached, offline: false);
        await RefreshAsync();
    }

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    private async Task RefreshAsync()
    {
        IsBusy = true;
        try
        {
            var result = await _client.RefreshAsync();
            if (result.Catalog is null)
            {
                ErrorText = Loc.Get("ErrorNoCatalog");
                StatusText = "";
                return;
            }
            ErrorText = null;
            Show(result.Catalog, offline: result.Status == RefreshStatus.Offline);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanRefresh() => !IsBusy;

    partial void OnSearchQueryChanged(string value) => ApplyFilter();

    private void Show(BookCatalog catalog, bool offline)
    {
        _offline = offline;
        // GeneratedAt changes whenever the catalog content changes; keep the rows (and their loaded covers) otherwise.
        if (_catalog is null || _catalog.GeneratedAt != catalog.GeneratedAt)
        {
            _catalog = catalog;
            var comparer = StringComparer.Create(CultureInfo.GetCultureInfo("cs-CZ"), ignoreCase: true);
            _all = catalog.Books
                .OrderBy(b => b.Title, comparer)
                .Select(b => new BookItemViewModel(b, _covers, _launcher, _uploadTarget))
                .ToList();
            CatalogChanged?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            _catalog = catalog; // same content, possibly newer CheckedAt
        }
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        var (rows, hasLabels) = Chips.Apply(_all,
            b => string.IsNullOrWhiteSpace(SearchQuery) || SearchText.Matches(b.SearchKey, SearchQuery),
            b => b.Badge);
        // Keep the same list instance when nothing changed, so the selection and scroll position survive refreshes.
        if (!rows.SequenceEqual(Books)) Books = rows;
        HasChips = hasLabels;
        OnPropertyChanged(nameof(HasNoResults));
        UpdateStatus();
    }

    /// <summary>Rebuilds the composed texts after a language change.</summary>
    public void RefreshTexts()
    {
        foreach (var row in _all) row.RefreshTexts();
        Chips.RefreshTexts();
        if (ErrorText is not null) ErrorText = Loc.Get("ErrorNoCatalog");
        else if (_catalog is null) StatusText = Loc.Get("StatusLoading");
        else UpdateStatus();
    }

    private void UpdateStatus()
    {
        if (_catalog is null) return;
        var count = Books.Count == _all.Count
            ? Loc.Format("BooksCount", _all.Count)
            : Loc.Format("BooksFiltered", Books.Count, _all.Count);
        var checkedAt = Loc.Format("CatalogChecked", _catalog.CheckedAt.ToLocalTime().DateTime);
        var state = Loc.Get(_offline ? "StatusOffline" : "StatusOnline");
        StatusText = $"{count} · {checkedAt} · {state}";
    }
}
