using System.Collections.Concurrent;
using System.Globalization;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PenShelf.App.Localization;
using PenShelf.Core;
using PenShelf.Core.Transfers;

namespace PenShelf.App.ViewModels;

/// <summary>Bottom bar: progress of the running upload, queue length and the result of the last one.</summary>
public sealed partial class TransferBarViewModel : ObservableObject
{
    private static readonly TimeSpan SuccessMessageTime = TimeSpan.FromSeconds(5);

    private readonly TransferQueue _queue;
    private readonly ConcurrentQueue<TransferJob> _finished = new();
    private readonly DispatcherTimer _hideTimer;
    private int _refreshScheduled;
    private TransferJob? _active;

    // Speed sample of the running phase.
    private (TransferJob? Job, TransferState State, long Bytes, DateTime At) _sample;
    private string _speed = "";

    public TransferBarViewModel(TransferQueue queue)
    {
        _queue = queue;
        _hideTimer = new DispatcherTimer { Interval = SuccessMessageTime };
        _hideTimer.Tick += (_, _) =>
        {
            _hideTimer.Stop();
            if (!IsError) Message = null;
        };
        _queue.JobChanged += (_, job) =>
        {
            if (job.IsFinished) _finished.Enqueue(job);
            // Progress arrives every few KB; coalesce into one UI refresh at a time.
            if (Interlocked.Exchange(ref _refreshScheduled, 1) == 0)
                Dispatcher.UIThread.Post(Refresh, DispatcherPriority.Background);
        };
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActive), nameof(IsVisible))]
    [NotifyCanExecuteChangedFor(nameof(CancelCurrentCommand))]
    public partial string? ActiveTitle { get; private set; }

    [ObservableProperty] public partial string PhaseText { get; private set; } = "";
    [ObservableProperty] public partial double Percent { get; private set; }
    [ObservableProperty] public partial bool IsIndeterminate { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasQueue))]
    [NotifyCanExecuteChangedFor(nameof(CancelAllCommand))]
    public partial int QueuedCount { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage), nameof(IsVisible))]
    public partial string? Message { get; private set; }

    [ObservableProperty] public partial bool IsError { get; private set; }

    public bool HasActive => ActiveTitle is not null;
    public bool HasQueue => QueuedCount > 0;
    public bool HasMessage => Message is not null;
    public bool IsVisible => HasActive || HasMessage;
    public string QueueText => Loc.Format("TransferQueuedMore", QueuedCount);

    [RelayCommand(CanExecute = nameof(HasActive))]
    private void CancelCurrent() => _active?.Cancel();

    [RelayCommand(CanExecute = nameof(HasQueue))]
    private void CancelAll() => _queue.CancelAll();

    [RelayCommand]
    private void DismissMessage()
    {
        Message = null;
        IsError = false;
    }

    private void Refresh()
    {
        Interlocked.Exchange(ref _refreshScheduled, 0);

        while (_finished.TryDequeue(out var done)) ShowResult(done);

        var pending = _queue.Pending;
        _active = pending.FirstOrDefault(j => j.IsRunning);
        QueuedCount = pending.Count(j => j.State == TransferState.Queued);
        OnPropertyChanged(nameof(QueueText));

        if (_active is not { } job)
        {
            ActiveTitle = null;
            return;
        }

        ActiveTitle = job.Book.Title;
        var percent = job.TotalBytes > 0 ? Math.Min(100, 100.0 * job.PhaseBytes / job.TotalBytes) : 0;
        UpdateSpeed(job);
        IsIndeterminate = job.State == TransferState.Verifying;
        Percent = percent;
        PhaseText = job.State switch
        {
            TransferState.Downloading => Loc.Format("TransferDownloading", (int)percent) + _speed,
            TransferState.Copying => Loc.Format("TransferCopying", (int)percent) + _speed,
            TransferState.Verifying => Loc.Get("TransferVerifying"),
            _ => "",
        };
    }

    private void UpdateSpeed(TransferJob job)
    {
        var now = DateTime.UtcNow;
        if (_sample.Job != job || _sample.State != job.State)
        {
            _sample = (job, job.State, job.PhaseBytes, now);
            _speed = "";
            return;
        }
        var seconds = (now - _sample.At).TotalSeconds;
        if (seconds < 1) return;
        var bytesPerSecond = (long)((job.PhaseBytes - _sample.Bytes) / seconds);
        _speed = $" · {SizeFormat.Rounded(Math.Max(0, bytesPerSecond), CultureInfo.CurrentCulture)}/s";
        _sample = (job, job.State, job.PhaseBytes, now);
    }

    private void ShowResult(TransferJob job)
    {
        var title = job.Book.Title;
        IsError = job.State == TransferState.Failed;
        Message = job.State switch
        {
            TransferState.Done when job.AlreadyPresent => Loc.Format("TransferAlreadyPresent", title),
            TransferState.Done => Loc.Format("TransferDone", title),
            TransferState.Canceled => Loc.Format("TransferCanceled", title),
            _ => Loc.Format("TransferFailed", title, ErrorText(job)),
        };
        _hideTimer.Stop();
        if (!IsError) _hideTimer.Start(); // errors stay until dismissed
    }

    private static string ErrorText(TransferJob job)
    {
        var culture = CultureInfo.CurrentCulture;
        return job.Error switch
        {
            TransferError.NoSpaceOnPen when job.Exception is InsufficientSpaceException s =>
                Loc.Format("ErrorNoSpace", SizeFormat.Auto(s.Required, culture), SizeFormat.Auto(s.Available, culture)),
            TransferError.NoSpaceLocal => Loc.Get("ErrorLocalSpace"),
            TransferError.NameConflict when job.Exception is NameConflictException n => Loc.Format("ErrorNameConflict", n.FileName),
            TransferError.Checksum => Loc.Get("ErrorChecksum"),
            TransferError.Download => Loc.Get("ErrorDownload"),
            TransferError.PenGone => Loc.Get("ErrorPenGone"),
            _ => Loc.Format("ErrorOther", job.Exception?.Message),
        };
    }
}
