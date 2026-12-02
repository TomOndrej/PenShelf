using System.Globalization;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PenShelf.App.Localization;
using PenShelf.Core;
using PenShelf.Core.Images;
using PenShelf.Core.Matching;
using PenShelf.Core.Pen;
using PenShelf.Core.Transfers;

namespace PenShelf.App.ViewModels;

public enum PenPanelState
{
    NoPen,
    Loading,
    Loaded,
    Error,
}

public sealed partial class PenViewModel : ObservableObject, IUploadTarget
{
    private readonly PenWatcher _watcher;
    private readonly CatalogViewModel _catalog;
    private readonly CoverCache _covers;
    private readonly TransferQueue _transfers;
    private readonly IPrefixReader _prefixReader = new FilePrefixReader();
    private int _loadVersion;
    private PenContent? _content;
    private string _contentStatus = "";
    private CancellationTokenSource? _matchCts;
    private HashSet<string> _currentBookIds = new(StringComparer.Ordinal);
    private HashSet<string> _olderBookIds = new(StringComparer.Ordinal);

    /// <summary>
    /// Root of the pen whose content has been matched; the book sets above belong to it. Kept while the same pen
    /// reloads or rematches, so the catalog marks do not blink.
    /// </summary>
    private string? _matchedRoot;

    public PenViewModel(PenWatcher watcher, CatalogViewModel catalog, CoverCache covers, TransferQueue transfers)
    {
        _watcher = watcher;
        _catalog = catalog;
        _covers = covers;
        _transfers = transfers;
        _watcher.PensChanged += (_, pens) => Dispatcher.UIThread.Post(() => HandlePensChanged(pens));
        _catalog.CatalogChanged += (_, _) => StartMatching();
        _transfers.JobChanged += (_, job) =>
        {
            // Progress updates are frequent; only queue membership and completion matter here.
            if (job.State == TransferState.Queued || job.IsFinished)
                Dispatcher.UIThread.Post(() => HandleJobChanged(job));
        };
    }

    /// <inheritdoc />
    public event EventHandler? Changed;

    public string? TargetName => SelectedPen?.DisplayName;

    public UploadAvailability Check(Core.Catalog.Book book)
    {
        if (SelectedPen is not { } pen) return UploadAvailability.NoPen;
        if (_matchedRoot != pen.Root) return UploadAvailability.Checking;
        if (_transfers.IsPending(book.Id, pen.Root)) return UploadAvailability.Queued;
        if (_currentBookIds.Contains(book.Id)) return UploadAvailability.AlreadyOnPen;
        return _olderBookIds.Contains(book.Id) ? UploadAvailability.OlderOnPen : UploadAvailability.Ready;
    }

    public void Upload(Core.Catalog.Book book)
    {
        if (Check(book) is UploadAvailability.Ready or UploadAvailability.OlderOnPen && SelectedPen is { } pen)
            _transfers.Enqueue(book, pen);
    }

    private void ForgetMatches()
    {
        _matchedRoot = null;
        _currentBookIds = new(StringComparer.Ordinal);
        _olderBookIds = new(StringComparer.Ordinal);
    }

    private void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);

    private void HandleJobChanged(TransferJob job)
    {
        var onShownPen = job.State == TransferState.Done && SelectedPen?.Root == job.Pen.Root;
        // The writer verified the file, so the book is on the pen now; no need to wait for the rematch.
        if (onShownPen && _matchedRoot == job.Pen.Root)
        {
            _currentBookIds.Add(job.Book.Id);
            _olderBookIds.Remove(job.Book.Id);
        }
        RaiseChanged();
        // Show the new file (and its match) once a book has been written to the pen being displayed.
        if (onShownPen && !job.AlreadyPresent) _ = LoadAsync(SelectedPen!);
    }

    partial void OnStateChanged(PenPanelState value) => RaiseChanged();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMultiplePens))]
    public partial IReadOnlyList<PenDrive> Pens { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PenTitle))]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    public partial PenDrive? SelectedPen { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<PenFileViewModel> Files { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLoading), nameof(IsLoaded))]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    public partial PenPanelState State { get; private set; } = PenPanelState.NoPen;

    /// <summary>Centered message for the empty, disconnected and error states.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string? Message { get; private set; } = Loc.Get("PenNotConnected");

    [ObservableProperty]
    public partial string CapacityText { get; private set; } = "";

    [ObservableProperty]
    public partial double UsedPercent { get; private set; }

    [ObservableProperty]
    public partial string StatusText { get; private set; } = "";

    [ObservableProperty]
    public partial bool IsMatching { get; private set; }

    public bool HasMultiplePens => Pens.Count > 1;
    public bool IsLoading => State == PenPanelState.Loading;
    public bool IsLoaded => State == PenPanelState.Loaded;
    public bool HasMessage => Message is not null;
    public string PenTitle => SelectedPen?.DisplayName ?? "";

    private void HandlePensChanged(IReadOnlyList<PenDrive> pens)
    {
        Pens = pens;
        // Keep the current pen selected if it is still connected, otherwise pick the first one (or none).
        SelectedPen = pens.FirstOrDefault(p => p.Root == SelectedPen?.Root) ?? pens.FirstOrDefault();
    }

    partial void OnSelectedPenChanged(PenDrive? oldValue, PenDrive? newValue)
    {
        if (oldValue?.Root != newValue?.Root) ForgetMatches();
        RaiseChanged();
        if (newValue is null)
        {
            ShowNoPen();
            return;
        }
        if (oldValue?.Key != newValue.Key || State is PenPanelState.NoPen or PenPanelState.Error)
            _ = LoadAsync(newValue);
    }

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    private Task RefreshAsync() => SelectedPen is { } pen ? LoadAsync(pen) : Task.CompletedTask;

    private bool CanRefresh() => SelectedPen is not null && State != PenPanelState.Loading;

    private async Task LoadAsync(PenDrive pen)
    {
        var version = ++_loadVersion;
        CancelMatching();
        State = PenPanelState.Loading;
        Message = null;
        StatusText = Loc.Get("PenLoading");

        try
        {
            var content = await PenContentReader.ReadAsync(pen);
            if (version != _loadVersion) return; // a newer load or a disconnect superseded this one

            _content = content;
            var comparer = StringComparer.Create(CultureInfo.GetCultureInfo("cs-CZ"), ignoreCase: true);
            Files = content.Files.OrderBy(f => f.Name, comparer).Select(f => new PenFileViewModel(f, _covers)).ToList();

            var culture = CultureInfo.CurrentCulture;
            CapacityText = Loc.Format("PenFreeSpace",
                SizeFormat.Auto(content.FreeBytes, culture), SizeFormat.Auto(content.TotalBytes, culture));
            UsedPercent = content.TotalBytes > 0 ? 100.0 * content.UsedBytes / content.TotalBytes : 0;

            var status = Loc.Format("PenFilesSummary", Files.Count, SizeFormat.Auto(content.BooksBytes, culture));
            _contentStatus = content.UpdateFilePresent ? $"{status} · {Loc.Get("PenUpdatePending")}" : status;
            StatusText = _contentStatus;
            Message = Files.Count == 0 ? Loc.Get("PenNoBooks") : null;
            State = PenPanelState.Loaded;

            StartMatching();
        }
        catch (PenUnavailableException)
        {
            if (version != _loadVersion) return;
            ShowDisconnected();
        }
    }

    /// <summary>Pairs the listed files with the catalog in the background; rows are updated when it finishes.</summary>
    private void StartMatching()
    {
        CancelMatching();
        if (State != PenPanelState.Loaded || _content is null || SelectedPen is null || _catalog.Current is null)
            return;
        _ = MatchAsync(SelectedPen, _content, _catalog.Current, _loadVersion);
    }

    private async Task MatchAsync(PenDrive pen, PenContent content, Core.Catalog.BookCatalog catalog, int version)
    {
        var cts = _matchCts = new CancellationTokenSource();
        IsMatching = true;
        var progress = new Progress<MatchProgress>(p =>
        {
            if (!cts.IsCancellationRequested)
                StatusText = $"{_contentStatus} · {Loc.Format("MatchVerifying", p.Done, p.Total)}";
        });

        try
        {
            var matches = await Task.Run(() =>
                PenCatalogMatcher.MatchAsync(pen.Root, content, catalog, _prefixReader, progress, cts.Token));
            if (version != _loadVersion || cts.IsCancellationRequested) return;

            var byName = matches.ToDictionary(m => m.File.Name, StringComparer.Ordinal);
            foreach (var row in Files)
                if (byName.TryGetValue(row.File.Name, out var match)) row.Apply(match);

            _currentBookIds = matches.Where(m => m.Kind == MatchKind.Current)
                .SelectMany(m => m.Books).Select(b => b.Id).ToHashSet(StringComparer.Ordinal);
            _olderBookIds = matches.Where(m => m.Kind == MatchKind.Older)
                .SelectMany(m => m.Books).Select(b => b.Id)
                .Where(id => !_currentBookIds.Contains(id)).ToHashSet(StringComparer.Ordinal);
            _matchedRoot = pen.Root;
            RaiseChanged();

            StatusText = $"{_contentStatus} · {Summary(matches)}";
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer load, a catalog change or a disconnect.
        }
        catch (PenUnavailableException)
        {
            if (version == _loadVersion) ShowDisconnected();
        }
        finally
        {
            if (ReferenceEquals(_matchCts, cts)) IsMatching = false;
        }
    }

    private static string Summary(IReadOnlyList<PenFileMatch> matches)
    {
        var current = matches.Count(m => m.Kind == MatchKind.Current && !m.Duplicate);
        var older = matches.Count(m => m.Kind == MatchKind.Older && !m.Duplicate);
        var unknown = matches.Count(m => m.Kind == MatchKind.Unknown && !m.Duplicate);
        var duplicates = matches.Count(m => m.Duplicate);
        var text = Loc.Format("PenMatchSummary", current, older, unknown);
        return duplicates > 0 ? $"{text} · {Loc.Format("PenMatchDuplicates", duplicates)}" : text;
    }

    private void CancelMatching()
    {
        _matchCts?.Cancel();
        _matchCts = null;
        IsMatching = false;
    }

    private void ShowDisconnected()
    {
        CancelMatching();
        ForgetMatches();
        _content = null;
        Files = [];
        StatusText = "";
        Message = Loc.Get("PenDisconnected");
        State = PenPanelState.Error;
        // The pen most likely vanished; let the watcher notice without waiting for the next tick.
        _ = _watcher.CheckNowAsync();
    }

    private void ShowNoPen()
    {
        _loadVersion++;
        CancelMatching();
        ForgetMatches();
        _content = null;
        Files = [];
        CapacityText = "";
        UsedPercent = 0;
        StatusText = "";
        Message = Loc.Get("PenNotConnected");
        State = PenPanelState.NoPen;
    }
}
