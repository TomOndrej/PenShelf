namespace PenShelf.Core.Pen;

/// <summary>Polls mounted drives and reports when Albi pens are connected or disconnected.</summary>
public sealed class PenWatcher(IDriveProvider drives, TimeSpan interval) : IAsyncDisposable
{
    private readonly CancellationTokenSource _cts = new();
    private readonly SemaphoreSlim _checkLock = new(1, 1);
    private Task? _loop;

    /// <summary>Raised on a background thread whenever the set of connected pens changes.</summary>
    public event EventHandler<IReadOnlyList<PenDrive>>? PensChanged;

    public IReadOnlyList<PenDrive> Current { get; private set; } = [];

    // Run off the caller's (UI) synchronization context so that disposing from the UI thread cannot deadlock.
    public void Start() => _loop ??= Task.Run(() => RunAsync(_cts.Token));

    /// <summary>Checks the drives right away (e.g. after a read failed because the pen disappeared).</summary>
    public async Task CheckNowAsync()
    {
        await _checkLock.WaitAsync().ConfigureAwait(false);
        try
        {
            // DriveInfo calls can block on slow or disappearing devices, so keep them off the caller's thread.
            var found = await Task.Run(() => PenDetector.Detect(drives)).ConfigureAwait(false);
            if (found.Select(p => p.Key).SequenceEqual(Current.Select(p => p.Key))) return;
            Current = found;
            PensChanged?.Invoke(this, found);
        }
        finally
        {
            _checkLock.Release();
        }
    }

    private async Task RunAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(interval);
        do
        {
            try
            {
                await CheckNowAsync().ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Transient device errors: try again on the next tick.
            }
        } while (await WaitAsync(timer, ct).ConfigureAwait(false));
    }

    private static async Task<bool> WaitAsync(PeriodicTimer timer, CancellationToken ct)
    {
        try
        {
            return await timer.WaitForNextTickAsync(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _cts.CancelAsync().ConfigureAwait(false);
        if (_loop is not null) await _loop.ConfigureAwait(false);
        _cts.Dispose();
        _checkLock.Dispose();
    }
}
