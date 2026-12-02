using System.Globalization;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using PenShelf.App.Localization;
using PenShelf.Core;
using PenShelf.Core.Catalog;
using PenShelf.Core.Images;
using PenShelf.Core.Matching;
using PenShelf.Core.Pen;

namespace PenShelf.App.ViewModels;

public sealed partial class PenFileViewModel : ObservableObject
{
    private static readonly StringComparer CzechTitles =
        StringComparer.Create(CultureInfo.GetCultureInfo("cs-CZ"), ignoreCase: true);

    private readonly CoverCache _covers;
    private readonly string _sizeAndDate;
    private string? _coverUrl;
    private Bitmap? _cover;
    private bool _coverRequested;
    private bool _largeLoading;

    public PenFileViewModel(PenFile file, CoverCache covers)
    {
        File = file;
        _covers = covers;
        _sizeAndDate = string.Format(CultureInfo.CurrentCulture, "{0} · {1:d}",
            SizeFormat.Rounded(file.Size, CultureInfo.CurrentCulture), file.LastWriteTime.LocalDateTime);
        Title = file.Name;
        Details = _sizeAndDate;
        SearchKey = SearchText.Normalize(file.Name);
        StatusText = Loc.Get("MatchPending");
    }

    public PenFile File { get; }

    [ObservableProperty] public partial string Title { get; private set; }
    [ObservableProperty] public partial string Details { get; private set; }
    [ObservableProperty] public partial string StatusText { get; private set; }

    // One flag per state so that XAML can switch the badge style with Classes.xxx bindings.
    [ObservableProperty] public partial bool IsPending { get; private set; } = true;
    [ObservableProperty] public partial bool IsCurrent { get; private set; }
    [ObservableProperty] public partial bool IsOlder { get; private set; }
    [ObservableProperty] public partial bool IsUnknown { get; private set; }
    [ObservableProperty] public partial bool IsDuplicate { get; private set; }

    public MatchKind? Kind { get; private set; }

    /// <summary>Normalized file name, plus the paired books' titles and numbers once matched.</summary>
    public string SearchKey { get; private set; }

    /// <summary>Label of the row for filtering; null until the file is matched.</summary>
    public BadgeKind? Badge { get; private set; }

    public Bitmap? Cover
    {
        get
        {
            if (!_coverRequested && _coverUrl is { } url)
            {
                _coverRequested = true;
                _ = LoadCoverAsync(url);
            }
            return _cover;
        }
    }

    /// <summary>True once the file is paired with a catalog book that has a cover.</summary>
    public bool HasCover => _coverUrl is not null;

    /// <summary>Hover preview, same behavior as in the catalog panel (see <see cref="BookItemViewModel.LargeCover"/>).</summary>
    public Bitmap? LargeCover
    {
        get
        {
            if (_coverUrl is not { } url) return null;
            if (CoverLoader.TryGetLarge(url) is { } large) return large;
            if (!_largeLoading)
            {
                _largeLoading = true;
                _ = LoadLargeCoverAsync(url);
            }
            return Cover;
        }
    }

    public void Apply(PenFileMatch match)
    {
        Kind = match.Kind;
        var books = match.Books.OrderBy(b => b.Title, CzechTitles).ToList();

        Title = match.Kind switch
        {
            MatchKind.Current when books.Count > 1 => Loc.Format("MatchAndMore", books[0].Title, books.Count - 1),
            MatchKind.Current or MatchKind.Older when books.Count == 1 => books[0].Title,
            MatchKind.Older => Loc.Format("MatchMaybe", string.Join(" / ", books.Select(b => b.Title))),
            _ => File.Name,
        };
        Details = Title == File.Name ? _sizeAndDate : $"{File.Name} · {_sizeAndDate}";

        SearchKey = SearchText.Normalize(string.Join(' ',
            new[] { File.Name }.Concat(books.SelectMany(b => new[] { b.Title, b.Number }))));
        Badge = match.Duplicate ? BadgeKind.Duplicate : match.Kind switch
        {
            MatchKind.Current => BadgeKind.Current,
            MatchKind.Older => BadgeKind.Older,
            _ => BadgeKind.Unknown,
        };

        IsPending = false;
        IsDuplicate = match.Duplicate;
        IsCurrent = !match.Duplicate && match.Kind == MatchKind.Current;
        IsOlder = !match.Duplicate && match.Kind == MatchKind.Older;
        IsUnknown = !match.Duplicate && match.Kind == MatchKind.Unknown;
        StatusText = Loc.Get(match.Duplicate ? "MatchDuplicate" : match.Kind switch
        {
            MatchKind.Current => "MatchCurrent",
            MatchKind.Older => "MatchOlder",
            _ => "MatchUnknown",
        });

        var coverUrl = books.Count > 0 ? books[0].CoverUrl : null;
        if (coverUrl != _coverUrl)
        {
            _coverUrl = coverUrl;
            _cover = null;
            _coverRequested = false;
            OnPropertyChanged(nameof(Cover));
            OnPropertyChanged(nameof(HasCover));
            OnPropertyChanged(nameof(LargeCover));
        }
    }

    private async Task LoadLargeCoverAsync(string url)
    {
        try
        {
            if (await CoverLoader.LoadLargeAsync(_covers, url) is not null && url == _coverUrl)
                OnPropertyChanged(nameof(LargeCover));
        }
        finally
        {
            _largeLoading = false;
        }
    }

    private async Task LoadCoverAsync(string url)
    {
        var bitmap = await CoverLoader.LoadAsync(_covers, url);
        if (bitmap is null || url != _coverUrl) return;
        _cover = bitmap;
        OnPropertyChanged(nameof(Cover));
    }
}
