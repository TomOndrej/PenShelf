using System.Globalization;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PenShelf.App.Localization;
using PenShelf.App.Services;
using PenShelf.Core;
using PenShelf.Core.Catalog;
using PenShelf.Core.Images;

namespace PenShelf.App.ViewModels;

public sealed partial class BookItemViewModel : ObservableObject
{
    private readonly CoverCache _covers;
    private readonly IUrlLauncher _launcher;
    private readonly IUploadTarget _uploadTarget;
    private Bitmap? _cover;
    private bool _coverRequested;
    private bool _largeLoading;

    public BookItemViewModel(Book book, CoverCache covers, IUrlLauncher launcher, IUploadTarget uploadTarget)
    {
        Book = book;
        _covers = covers;
        _launcher = launcher;
        _uploadTarget = uploadTarget;

        Details = FormatDetails(book);
        SearchKey = SearchText.Normalize(string.Join(' ',
            new[] { book.Title, book.Number }.Concat(book.Files.Select(f => f.FileName))));
    }

    public Book Book { get; }
    public string Title => Book.Title;
    public string Details { get; private set; }
    public string SearchKey { get; }
    public bool HasCover => Book.CoverUrl is not null;

    /// <summary>Loaded lazily: the virtualized list only asks for covers of visible rows.</summary>
    public Bitmap? Cover
    {
        get
        {
            if (!_coverRequested && Book.CoverUrl is { } url)
            {
                _coverRequested = true;
                _ = LoadCoverAsync(url);
            }
            return _cover;
        }
    }

    /// <summary>
    /// Hover preview. Only requested when the tooltip opens; until the large image is decoded
    /// the small thumbnail is shown scaled up, so the bubble is never empty.
    /// </summary>
    public Bitmap? LargeCover
    {
        get
        {
            if (Book.CoverUrl is not { } url) return null;
            if (CoverLoader.TryGetLarge(url) is { } large) return large;
            if (!_largeLoading)
            {
                _largeLoading = true;
                _ = LoadLargeCoverAsync(url);
            }
            return Cover;
        }
    }

    [RelayCommand(CanExecute = nameof(CanOpenPage))]
    private Task OpenPageAsync() => _launcher.OpenAsync(Book.PageUrl);

    private bool CanOpenPage() => UrlPolicy.IsAllowed(Book.PageUrl);

    /// <summary>Context menu text; says why uploading is not possible when it is disabled.</summary>
    public string UploadHeader => _uploadTarget.Check(Book) switch
    {
        UploadAvailability.OlderOnPen when _uploadTarget.ReplacesOlder(Book) =>
            Loc.Format("UpdateOnPen", _uploadTarget.TargetName),
        // An older version is there, but it cannot be told apart from another book: upload only, keep the old file.
        UploadAvailability.Ready or UploadAvailability.OlderOnPen => Loc.Format("UploadToPen", _uploadTarget.TargetName),
        UploadAvailability.AlreadyOnPen => Loc.Get("UploadAlreadyOnPen"),
        UploadAvailability.Queued => Loc.Get("UploadQueued"),
        UploadAvailability.Checking => Loc.Get("UploadChecking"),
        _ => Loc.Get("UploadNoPen"),
    };

    [RelayCommand(CanExecute = nameof(CanUpload))]
    private void Upload() => _uploadTarget.Upload(Book);

    private bool CanUpload() => _uploadTarget.Check(Book) is UploadAvailability.Ready or UploadAvailability.OlderOnPen;

    /// <summary>Badge telling whether the selected pen has this book; null without a matched pen.</summary>
    public string? PenBadgeText => _uploadTarget.Check(Book) switch
    {
        UploadAvailability.Ready => Loc.Get("BadgeNotOnPen"),
        UploadAvailability.OlderOnPen => Loc.Get("BadgeOlderOnPen"),
        UploadAvailability.AlreadyOnPen => Loc.Get("BadgeOnPen"),
        UploadAvailability.Queued => Loc.Get("BadgeQueued"),
        _ => null,
    };

    public bool HasPenBadge => PenBadgeText is not null;

    /// <summary>What a screen reader announces for the row: title, details and the pen state.</summary>
    public string AccessibleName => AccessibleText.Join(Title, Details, PenBadgeText);

    /// <summary>Label of the row for filtering; null while no pen is matched.</summary>
    public BadgeKind? Badge => _uploadTarget.Check(Book) switch
    {
        UploadAvailability.Ready => BadgeKind.NotOnPen,
        UploadAvailability.OlderOnPen => BadgeKind.OlderOnPen,
        UploadAvailability.AlreadyOnPen => BadgeKind.OnPen,
        UploadAvailability.Queued => BadgeKind.Queued,
        _ => null,
    };
    public bool IsMissing => _uploadTarget.Check(Book) == UploadAvailability.Ready;
    public bool IsOlderOnPen => _uploadTarget.Check(Book) == UploadAvailability.OlderOnPen;
    public bool IsOnPen => _uploadTarget.Check(Book) == UploadAvailability.AlreadyOnPen;
    public bool IsQueued => _uploadTarget.Check(Book) == UploadAvailability.Queued;

    /// <summary>Called by the catalog when the selected pen, its content or the transfer queue changed.</summary>
    public void RefreshUploadState()
    {
        OnPropertyChanged(nameof(UploadHeader));
        OnPropertyChanged(nameof(PenBadgeText));
        OnPropertyChanged(nameof(HasPenBadge));
        OnPropertyChanged(nameof(AccessibleName));
        OnPropertyChanged(nameof(IsMissing));
        OnPropertyChanged(nameof(IsOlderOnPen));
        OnPropertyChanged(nameof(IsOnPen));
        OnPropertyChanged(nameof(IsQueued));
        UploadCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Called by the catalog after a language change: the texts and the size format follow it.</summary>
    public void RefreshTexts()
    {
        Details = FormatDetails(Book);
        OnPropertyChanged(nameof(Details));
        RefreshUploadState();
    }

    private static string FormatDetails(Book book)
    {
        var size = SizeFormat.Rounded(book.TotalSize, Loc.Culture);
        return book.Number is null ? size : $"{Loc.Format("BookNumber", book.Number)} · {size}";
    }

    private async Task LoadCoverAsync(string url)
    {
        // Awaited on the UI thread (the getter runs there), so the property can be updated directly.
        _cover = await CoverLoader.LoadAsync(_covers, url);
        if (_cover is not null) OnPropertyChanged(nameof(Cover));
    }

    private async Task LoadLargeCoverAsync(string url)
    {
        try
        {
            if (await CoverLoader.LoadLargeAsync(_covers, url) is not null) OnPropertyChanged(nameof(LargeCover));
        }
        finally
        {
            // Allow a reload later if the preview gets evicted from the shared cache.
            _largeLoading = false;
        }
    }
}
