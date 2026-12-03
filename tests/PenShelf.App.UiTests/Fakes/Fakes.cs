using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using PenShelf.App.Services;
using PenShelf.Core.Pen;

namespace PenShelf.App.UiTests.Fakes;

/// <summary>Serves the test catalog, covers and book files; anything else is 404. No real network is used.</summary>
public sealed class FakeServer(TestCatalog catalog) : HttpMessageHandler
{
    public ConcurrentQueue<string> Requests { get; } = new();

    /// <summary>When set, book downloads never answer until they are cancelled, e.g. an upload running at exit.</summary>
    public bool HoldBooks { get; set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var url = request.RequestUri!.ToString();
        Requests.Enqueue(url);
        if (HoldBooks && url.EndsWith(".bnl", StringComparison.Ordinal))
            await Task.Delay(Timeout.Infinite, ct);

        HttpResponseMessage response;
        if (url == TestCatalog.Url)
        {
            response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(catalog.Json, Encoding.UTF8, "application/json"),
            };
        }
        else if (catalog.Resources.TryGetValue(url, out var resource))
        {
            var content = new ByteArrayContent(resource.Data);
            content.Headers.ContentType = new MediaTypeHeaderValue(resource.ContentType);
            content.Headers.ContentLength = resource.Data.Length;
            response = new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        }
        else
        {
            response = new HttpResponseMessage(HttpStatusCode.NotFound);
        }
        response.RequestMessage = request;
        return response;
    }
}

/// <summary>A pen simulated by a folder; the drive list decides whether it is "connected".</summary>
public sealed class FakePen
{
    public FakePen(string root)
    {
        Directory.CreateDirectory(root);
        Root = Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar;
    }

    public string Root { get; }
    public string DisplayName => $"{PenDetector.PenLabel} ({Root})";

    public FakePen WithFile(string name, byte[] data)
    {
        File.WriteAllBytes(Path.Combine(Root, name), data);
        return this;
    }

    public string PathOf(string name) => Path.Combine(Root, name);
}

/// <summary>Drive list the tests control: connecting and disconnecting pens without hardware.</summary>
public sealed class FakeDriveProvider : IDriveProvider
{
    private readonly List<FakePen> _pens = [];
    private readonly Lock _lock = new();

    public void Connect(FakePen pen)
    {
        lock (_lock) _pens.Add(pen);
    }

    public void Disconnect(FakePen pen)
    {
        lock (_lock) _pens.Remove(pen);
    }

    public IReadOnlyList<DriveSnapshot> GetDrives()
    {
        lock (_lock)
        {
            return _pens
                .Select(p => new DriveSnapshot(p.Root, PenDetector.PenLabel, DriveType.Removable, IsReady: true,
                    TotalBytes: 32L << 30, FreeBytes: 16L << 30))
                .ToList();
        }
    }
}

/// <summary>Records the pages the app asked to open instead of starting a browser.</summary>
public sealed class RecordingUrlLauncher : IUrlLauncher
{
    public List<string> Opened { get; } = [];

    public Task<bool> OpenAsync(string url)
    {
        Opened.Add(url);
        return Task.FromResult(true);
    }
}
