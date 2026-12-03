using PenShelf.Core.Catalog;
using PenShelf.Core.Pen;

namespace PenShelf.Core.Matching;

public enum MatchKind
{
    /// <summary>Same size and same content prefix as a catalog file: the current version.</summary>
    Current,
    /// <summary>Not identical to any catalog file, but the name or number points to a catalog book.</summary>
    Older,
    /// <summary>No relation to the catalog found.</summary>
    Unknown,
}

/// <param name="Books">Matching books: all books sharing the content for <see cref="MatchKind.Current"/>,
/// the candidates for <see cref="MatchKind.Older"/> (more than one = ambiguous), empty for unknown files.</param>
/// <param name="Duplicate">Another file on the pen has the same content and comes first by name.</param>
public sealed record PenFileMatch(PenFile File, MatchKind Kind, IReadOnlyList<Book> Books, bool Duplicate = false);

public readonly record struct MatchProgress(int Done, int Total);

public static class PenCatalogMatcher
{
    public const int PrefixSize = 64 * 1024;
    public const int HeadSize = 1024 * 1024;

    /// <summary>
    /// Older pen files that an update of each book may replace: only files whose candidates are one book, or several
    /// catalog entries with the very same files (e.g. a book also sold in a bundle with the pen). Really ambiguous
    /// files ("maybe A / B") are never removed automatically.
    /// </summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<PenFile>> ReplaceableOlderFiles(
        IEnumerable<PenFileMatch> matches) =>
        matches.Where(m => m.Kind == MatchKind.Older && IsSingleContent(m.Books))
            .SelectMany(m => m.Books.Select(b => (b.Id, m.File)))
            .GroupBy(x => x.Id, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, IReadOnlyList<PenFile> (g) => g.Select(x => x.File).ToList(),
                StringComparer.Ordinal);

    /// <summary>True for one book, or for several books whose files are identical (so they are one content).</summary>
    public static bool IsSingleContent(IReadOnlyList<Book> books)
    {
        if (books.Count == 1) return true;
        if (books.Count == 0) return false;
        var first = ContentKey(books[0]);
        return first.Length > 0 && books.All(b => ContentKey(b) == first);
    }

    private static string ContentKey(Book book) =>
        string.Join('|', book.Files.Select(CatalogIndex.ContentId).Order(StringComparer.Ordinal));

    public static async Task<IReadOnlyList<PenFileMatch>> MatchAsync(
        string penRoot, PenContent content, BookCatalog catalog, IPrefixReader reader,
        IProgress<MatchProgress>? progress = null, CancellationToken ct = default)
    {
        var index = new CatalogIndex(catalog);
        var toVerify = content.Files.Where(f => index.BySize.ContainsKey(f.Size)).ToList();
        var done = 0;
        progress?.Report(new MatchProgress(0, toVerify.Count));

        var results = new List<(PenFileMatch Match, string? ContentId)>(content.Files.Count);
        foreach (var file in content.Files)
        {
            ct.ThrowIfCancellationRequested();
            string? contentId = null;
            IReadOnlyList<Book>? exact = null;

            if (index.BySize.TryGetValue(file.Size, out var candidates))
            {
                // The pen cannot handle parallel reads well, so files are verified one after another.
                (exact, contentId) = await VerifyAsync(Path.Combine(penRoot, file.Name), candidates, index, reader, ct)
                    .ConfigureAwait(false);
                progress?.Report(new MatchProgress(++done, toVerify.Count));
            }

            var match = exact is not null
                ? new PenFileMatch(file, MatchKind.Current, exact)
                : MatchByName(file, index);
            results.Add((match, contentId));
        }

        // The first file (by name) with a given content is the original, the others are duplicates.
        var seen = new HashSet<string>(StringComparer.Ordinal);
        return results
            .OrderBy(r => r.Match.File.Name, StringComparer.OrdinalIgnoreCase)
            .Select(r => r.ContentId is not null && !seen.Add(r.ContentId) ? r.Match with { Duplicate = true } : r.Match)
            .OrderBy(m => m.File.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static async Task<(IReadOnlyList<Book>? Books, string? ContentId)> VerifyAsync(
        string path, List<(BookFile File, Book Book)> candidates, CatalogIndex index, IPrefixReader reader,
        CancellationToken ct)
    {
        string? prefix = null, head = null;
        foreach (var (file, _) in candidates)
        {
            bool same;
            if (file.PrefixSha256 is not null)
            {
                prefix ??= await reader.HashPrefixAsync(path, PrefixSize, ct).ConfigureAwait(false);
                same = file.PrefixSha256 == prefix;
            }
            else if (file.HeadSha256 is not null)
            {
                // Catalog saved before prefixSha256 existed: fall back to the slower 1 MiB hash.
                head ??= await reader.HashPrefixAsync(path, HeadSize, ct).ConfigureAwait(false);
                same = file.HeadSha256 == head;
            }
            else
            {
                continue; // nothing to verify against
            }

            if (same)
            {
                var id = CatalogIndex.ContentId(file);
                return (index.BooksByContent[id], id);
            }
        }
        return (null, null);
    }

    private static PenFileMatch MatchByName(PenFile file, CatalogIndex index)
    {
        if (FileNameKey.Number(file.Name) is { } number && index.ByNumber.TryGetValue(number, out var byNumber))
            return new PenFileMatch(file, MatchKind.Older, byNumber);
        if (index.ByKey.TryGetValue(FileNameKey.Key(file.Name), out var byKey))
            return new PenFileMatch(file, MatchKind.Older, byKey);
        if (FileNameKey.LostLetterPattern(file.Name) is { } pattern)
        {
            var books = index.ByKey.Where(kv => pattern.IsMatch(kv.Key))
                .SelectMany(kv => kv.Value).DistinctBy(b => b.Id).ToList();
            if (books.Count > 0) return new PenFileMatch(file, MatchKind.Older, books);
        }
        return new PenFileMatch(file, MatchKind.Unknown, []);
    }

    private sealed class CatalogIndex
    {
        public Dictionary<long, List<(BookFile File, Book Book)>> BySize { get; } = [];
        public Dictionary<string, List<Book>> BooksByContent { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, List<Book>> ByNumber { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, List<Book>> ByKey { get; } = new(StringComparer.Ordinal);

        public static string ContentId(BookFile f) => f.Sha256 ?? "url:" + f.Url;

        public CatalogIndex(BookCatalog catalog)
        {
            foreach (var book in catalog.Books)
            {
                foreach (var file in book.Files)
                {
                    if (file.Size is { } size) Add(BySize, size, (file, book));
                    AddBook(BooksByContent, ContentId(file), book);
                    AddBook(ByKey, FileNameKey.Key(file.FileName), book);
                    // Some books have no number in the catalog, only in their file names.
                    if (FileNameKey.Number(file.FileName) is { } fileNumber) AddBook(ByNumber, fileNumber, book);
                }
                AddBook(ByKey, FileNameKey.Key(book.Title), book);
                if (book.Number is { } n) AddBook(ByNumber, n, book);
            }
            ByKey.Remove("");
        }

        private static void Add<TKey, TValue>(Dictionary<TKey, List<TValue>> map, TKey key, TValue value)
            where TKey : notnull
        {
            if (!map.TryGetValue(key, out var list)) map[key] = list = [];
            list.Add(value);
        }

        private static void AddBook(Dictionary<string, List<Book>> map, string key, Book book)
        {
            if (!map.TryGetValue(key, out var list)) map[key] = list = [];
            if (!list.Any(b => b.Id == book.Id)) list.Add(book);
        }
    }
}
