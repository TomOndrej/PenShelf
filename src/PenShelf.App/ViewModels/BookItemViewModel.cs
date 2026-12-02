using System.Globalization;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using PenShelf.App.Localization;
using PenShelf.Core;
using PenShelf.Core.Catalog;
using PenShelf.Core.Images;

namespace PenShelf.App.ViewModels;

public sealed class BookItemViewModel : ObservableObject
{
    private readonly CoverCache _covers;
    private Bitmap? _cover;
    private bool _coverRequested;

    public BookItemViewModel(Book book, CoverCache covers)
    {
        Book = book;
        _covers = covers;

        var size = SizeFormat.Rounded(book.TotalSize, CultureInfo.CurrentCulture);
        Details = book.Number is null ? size : $"{Loc.Format("BookNumber", book.Number)} · {size}";
        SearchKey = SearchText.Normalize(string.Join(' ',
            new[] { book.Title, book.Number }.Concat(book.Files.Select(f => f.FileName))));
    }

    public Book Book { get; }
    public string Title => Book.Title;
    public string Details { get; }
    public string SearchKey { get; }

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

    private async Task LoadCoverAsync(string url)
    {
        // Awaited on the UI thread (the getter runs there), so the property can be updated directly.
        _cover = await CoverLoader.LoadAsync(_covers, url);
        if (_cover is not null) OnPropertyChanged(nameof(Cover));
    }
}
