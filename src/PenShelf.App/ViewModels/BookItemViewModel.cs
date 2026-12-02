using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using PenShelf.App.Localization;
using PenShelf.Core;
using PenShelf.Core.Catalog;
using PenShelf.Core.Images;

namespace PenShelf.App.ViewModels;

public sealed class BookItemViewModel : ObservableObject
{
    private const int CoverDecodeWidth = 96;

    private readonly CoverCache _covers;
    private Bitmap? _cover;
    private bool _coverRequested;

    public BookItemViewModel(Book book, CoverCache covers)
    {
        Book = book;
        _covers = covers;

        var size = SizeFormat.Rounded(book.TotalSize, System.Globalization.CultureInfo.CurrentCulture);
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
            if (!_coverRequested && Book.CoverUrl is not null)
            {
                _coverRequested = true;
                _ = LoadCoverAsync(Book.CoverUrl);
            }
            return _cover;
        }
    }

    private async Task LoadCoverAsync(string url)
    {
        var path = await _covers.GetAsync(url);
        if (path is null) return;

        var bitmap = await Task.Run(() =>
        {
            try
            {
                using var stream = File.OpenRead(path);
                return Bitmap.DecodeToWidth(stream, CoverDecodeWidth);
            }
            catch (Exception)
            {
                // Corrupt or unsupported image: keep the placeholder.
                return null;
            }
        });
        if (bitmap is null) return;

        Dispatcher.UIThread.Post(() =>
        {
            _cover = bitmap;
            OnPropertyChanged(nameof(Cover));
        });
    }
}
