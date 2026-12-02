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

    public PenFileViewModel(PenFile file, CoverCache covers)
    {
        File = file;
        _covers = covers;
        _sizeAndDate = string.Format(CultureInfo.CurrentCulture, "{0} · {1:d}",
            SizeFormat.Rounded(file.Size, CultureInfo.CurrentCulture), file.LastWriteTime.LocalDateTime);
        Title = file.Name;
        Details = _sizeAndDate;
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
