using System.Net;
using System.Net.Http.Headers;
using System.Text;
using PenShelf.Core;
using PenShelf.Core.Catalog;

namespace PenShelf.Core.Tests;

public sealed class CatalogClientTests : IDisposable
{
    private static readonly Uri Url = new("https://example.test/catalog.json");
    private static readonly string SampleJson =
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "catalog.sample.json"));

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "penshelf-tests-" + Guid.NewGuid().ToString("N"));
    private readonly AppPaths _paths;

    public CatalogClientTests() => _paths = new AppPaths(_dir);

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    private CatalogClient Client(StubHandler handler) => new(new HttpClient(handler), _paths, Url);

    [Fact]
    public async Task Updated_SavesCatalogAndEtag()
    {
        var handler = new StubHandler(_ => Ok(SampleJson, "\"v1\""));
        var result = await Client(handler).RefreshAsync();

        Assert.Equal(RefreshStatus.Updated, result.Status);
        Assert.Equal(2, result.Catalog!.Books.Count);
        Assert.True(File.Exists(_paths.CatalogFile));
        Assert.Equal("\"v1\"", File.ReadAllText(_paths.CatalogEtagFile));
    }

    [Fact]
    public async Task NotModified_ReturnsCacheAndSendsEtag()
    {
        await Client(new StubHandler(_ => Ok(SampleJson, "\"v1\""))).RefreshAsync();

        HttpRequestMessage? seen = null;
        var result = await Client(new StubHandler(r =>
        {
            seen = r;
            return new HttpResponseMessage(HttpStatusCode.NotModified);
        })).RefreshAsync();

        Assert.Equal(RefreshStatus.NotModified, result.Status);
        Assert.Equal(2, result.Catalog!.Books.Count);
        Assert.Contains(seen!.Headers.IfNoneMatch, t => t.Tag == "\"v1\"");
    }

    [Fact]
    public async Task NetworkError_WithCache_IsOffline()
    {
        await Client(new StubHandler(_ => Ok(SampleJson, null))).RefreshAsync();

        var result = await Client(new StubHandler(_ => throw new HttpRequestException("no network"))).RefreshAsync();

        Assert.Equal(RefreshStatus.Offline, result.Status);
        Assert.NotNull(result.Catalog);
        Assert.Equal("no network", result.Error);
    }

    [Fact]
    public async Task NetworkError_WithoutCache_Fails()
    {
        var result = await Client(new StubHandler(_ => throw new HttpRequestException("no network"))).RefreshAsync();

        Assert.Equal(RefreshStatus.Failed, result.Status);
        Assert.Null(result.Catalog);
    }

    [Fact]
    public async Task InvalidDownload_KeepsPreviousCache()
    {
        await Client(new StubHandler(_ => Ok(SampleJson, null))).RefreshAsync();

        var result = await Client(new StubHandler(_ => Ok("""{"schemaVersion":2,"books":[]}""", null))).RefreshAsync();

        Assert.Equal(RefreshStatus.Offline, result.Status);
        Assert.Equal(2, result.Catalog!.Books.Count);
        Assert.Equal(2, BookCatalog.Parse(File.ReadAllText(_paths.CatalogFile)).Books.Count);
    }

    [Fact]
    public void Parse_ReadsRealCatalogFields()
    {
        var catalog = BookCatalog.Parse(SampleJson);
        var book = catalog.Books.Single(b => b.Id == "velka-kniha-her");

        Assert.Equal("Velká kniha her", book.Title);
        Assert.Equal("3810", book.Number);
        Assert.Equal(100233728, book.TotalSize);
        Assert.StartsWith("6bc10950", book.Files[0].Sha256);
        Assert.Matches("^[0-9a-f]{64}$", book.Files[0].PrefixSha256);
        Assert.NotNull(book.CoverUrl);
        Assert.Null(catalog.Books.Single(b => b.Id == "doprava").Number);
    }

    private static HttpResponseMessage Ok(string json, string? etag)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
        if (etag is not null) response.Headers.ETag = EntityTagHeaderValue.Parse(etag);
        return response;
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(respond(request));
    }
}
