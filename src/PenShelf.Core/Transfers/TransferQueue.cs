using System.Threading.Channels;
using PenShelf.Core.Catalog;
using PenShelf.Core.Library;
using PenShelf.Core.Pen;

namespace PenShelf.Core.Transfers;

public enum TransferState
{
    Queued,
    Downloading,
    Copying,
    Verifying,
    Done,
    Failed,
    Canceled,
}

public enum TransferError
{
    None,
    NoSpaceOnPen,
    NoSpaceLocal,
    NameConflict,
    Checksum,
    Download,
    PenGone,
    Other,
}

/// <summary>One "upload this book to this pen" request. Updated from the queue's worker thread.</summary>
public sealed class TransferJob
{
    private readonly CancellationTokenSource _cts = new();

    internal TransferJob(Book book, PenDrive pen)
    {
        Book = book;
        Pen = pen;
        TotalBytes = book.TotalSize;
    }

    public Book Book { get; }
    public PenDrive Pen { get; }
    public TransferState State { get; internal set; } = TransferState.Queued;
    /// <summary>Bytes done in the current phase (download or copy) out of <see cref="TotalBytes"/>.</summary>
    public long PhaseBytes { get; internal set; }
    public long TotalBytes { get; }
    /// <summary>True when every file was already on the pen and nothing had to be written.</summary>
    public bool AlreadyPresent { get; internal set; }
    public TransferError Error { get; internal set; }
    public Exception? Exception { get; internal set; }

    public bool IsFinished => State is TransferState.Done or TransferState.Failed or TransferState.Canceled;
    public bool IsRunning => !IsFinished && State != TransferState.Queued;

    internal CancellationToken Token => _cts.Token;

    public void Cancel() => _cts.Cancel();
}

/// <summary>
/// Runs uploads strictly one after another: neither the pen (slow USB flash) nor the download server
/// should be hit by parallel transfers.
/// </summary>
public sealed class TransferQueue : IAsyncDisposable
{
    private readonly IBookDownloader _downloader;
    private readonly IPenFileWriter _writer;
    private readonly Channel<TransferJob> _channel = Channel.CreateUnbounded<TransferJob>(new() { SingleReader = true });
    private readonly List<TransferJob> _pending = [];
    private readonly Lock _lock = new();
    private readonly Task _worker;

    public TransferQueue(IBookDownloader downloader, IPenFileWriter writer)
    {
        _downloader = downloader;
        _writer = writer;
        _worker = Task.Run(RunAsync);
    }

    /// <summary>Raised on the worker thread whenever a job changes state or progress.</summary>
    public event EventHandler<TransferJob>? JobChanged;

    /// <summary>Queued and running jobs, in order.</summary>
    public IReadOnlyList<TransferJob> Pending
    {
        get { lock (_lock) return _pending.ToList(); }
    }

    public bool IsPending(string bookId, string penRoot)
    {
        lock (_lock) return _pending.Any(j => j.Book.Id == bookId && j.Pen.Root == penRoot);
    }

    /// <summary>Adds a job; returns null when the same book is already waiting for the same pen.</summary>
    public TransferJob? Enqueue(Book book, PenDrive pen)
    {
        TransferJob job;
        lock (_lock)
        {
            if (_pending.Any(j => j.Book.Id == book.Id && j.Pen.Root == pen.Root)) return null;
            job = new TransferJob(book, pen);
            _pending.Add(job);
        }
        // Announce the queued job before the worker can pick it up, so observers see the states in order.
        JobChanged?.Invoke(this, job);
        _channel.Writer.TryWrite(job);
        return job;
    }

    public void CancelAll()
    {
        foreach (var job in Pending) job.Cancel();
    }

    private async Task RunAsync()
    {
        await foreach (var job in _channel.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            await ProcessAsync(job).ConfigureAwait(false);
            lock (_lock) _pending.Remove(job);
            JobChanged?.Invoke(this, job);
        }
    }

    private async Task ProcessAsync(TransferJob job)
    {
        var ct = job.Token;
        try
        {
            var written = false;
            foreach (var file in job.Book.Files)
            {
                ct.ThrowIfCancellationRequested();

                Set(job, TransferState.Downloading, 0);
                var local = await _downloader.GetAsync(file, Progress(job), ct).ConfigureAwait(false);

                Set(job, TransferState.Copying, 0);
                var outcome = await _writer.WriteAsync(job.Pen.Root, local, file, Progress(job),
                    () => Set(job, TransferState.Verifying, job.PhaseBytes), ct).ConfigureAwait(false);
                written |= outcome == WriteOutcome.Written;
            }
            job.AlreadyPresent = !written;
            job.State = TransferState.Done;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            job.State = TransferState.Canceled;
        }
        catch (Exception ex)
        {
            job.Exception = ex;
            job.Error = ex switch
            {
                InsufficientSpaceException { OnPen: true } => TransferError.NoSpaceOnPen,
                InsufficientSpaceException => TransferError.NoSpaceLocal,
                NameConflictException => TransferError.NameConflict,
                ChecksumMismatchException => TransferError.Checksum,
                DownloadFailedException => TransferError.Download,
                PenUnavailableException => TransferError.PenGone,
                _ => TransferError.Other,
            };
            job.State = TransferState.Failed;
        }
    }

    private void Set(TransferJob job, TransferState state, long bytes)
    {
        job.State = state;
        job.PhaseBytes = bytes;
        JobChanged?.Invoke(this, job);
    }

    // Synchronous progress (no SynchronizationContext capture): reported straight from the worker thread.
    private SyncProgress Progress(TransferJob job) => new(bytes =>
    {
        job.PhaseBytes = bytes;
        JobChanged?.Invoke(this, job);
    });

    public async ValueTask DisposeAsync()
    {
        CancelAll();
        _channel.Writer.TryComplete();
        await _worker.ConfigureAwait(false);
    }

    private sealed class SyncProgress(Action<long> report) : IProgress<long>
    {
        public void Report(long value) => report(value);
    }
}
