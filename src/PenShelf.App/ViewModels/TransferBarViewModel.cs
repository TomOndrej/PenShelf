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
    private static readonly TimeSpan UndoMessageTime = TimeSpan.FromSeconds(10);

    private readonly TransferQueue _queue;
    private readonly ConcurrentQueue<TransferJob> _finished = new();
    private readonly DispatcherTimer _hideTimer;
    private int _refreshScheduled;
    private TransferJob? _active;
    /// <summary>The finished job <see cref="Message"/> describes.</summary>
    private TransferJob? _messageJob;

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
            if (!IsError) DismissMessage();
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

    /// <summary>The finished delete or update the "Undo" button reverts; null when there is nothing to undo.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanUndo))]
    [NotifyCanExecuteChangedFor(nameof(UndoCommand))]
    public partial TransferJob? UndoJob { get; private set; }

    public bool CanUndo => UndoJob is not null;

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
        _messageJob = null;
        IsError = false;
        UndoJob = null;
    }

    /// <summary>Rebuilds the progress and result texts after a language change; timers and Undo stay as they are.</summary>
    public void RefreshTexts()
    {
        if (_messageJob is { } job && Message is not null) Message = ResultText(job);
        Refresh();
    }

    /// <summary>
    /// Reverts a delete (restores the backup) or an update (removes the new version, restores the old one).
    /// The queue runs the steps in order, and the removed new version gets a backup of its own.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo()
    {
        if (UndoJob is not { } job) return;
        DismissMessage();
        if (job.Book is { } book)
            foreach (var file in book.Files)
                _queue.EnqueueDelete(job.Pen, new PenFileRef(file.FileName, book.Title), file.Size ?? 0);
        foreach (var backup in job.Backups)
            _queue.EnqueueRestore(job.Pen, backup);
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

        ActiveTitle = job.Title;
        var percent = job.TotalBytes > 0 ? Math.Min(100, 100.0 * job.PhaseBytes / job.TotalBytes) : 0;
        UpdateSpeed(job);
        IsIndeterminate = job.State is TransferState.Verifying or TransferState.Deleting;
        Percent = percent;
        PhaseText = job.State switch
        {
            TransferState.Downloading => Loc.Format("TransferDownloading", (int)percent) + _speed,
            TransferState.Copying when job.Kind == TransferKind.Restore =>
                Loc.Format("TransferRestoring", (int)percent) + _speed,
            TransferState.Copying => Loc.Format("TransferCopying", (int)percent) + _speed,
            TransferState.Verifying => Loc.Get("TransferVerifying"),
            TransferState.BackingUp => Loc.Format("TransferBackingUp", (int)percent) + _speed,
            TransferState.Deleting => Loc.Get("TransferDeleting"),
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
        _speed = $" · {SizeFormat.Rounded(Math.Max(0, bytesPerSecond), Loc.Culture)}/s";
        _sample = (job, job.State, job.PhaseBytes, now);
    }

    private void ShowResult(TransferJob job)
    {
        IsError = job.State == TransferState.Failed;
        _messageJob = job;
        Message = ResultText(job);
        UndoJob = job.CanUndo ? job : null;
        _hideTimer.Stop();
        _hideTimer.Interval = CanUndo ? UndoMessageTime : SuccessMessageTime;
        if (!IsError) _hideTimer.Start(); // errors stay until dismissed
    }

    private static string ResultText(TransferJob job)
    {
        var title = job.Title;
        return (job.State, job.Kind) switch
        {
            (TransferState.Done, _) when job.AlreadyPresent => Loc.Format("TransferAlreadyPresent", title),
            (TransferState.Done, TransferKind.Delete) => Loc.Format("TransferDeleted", title),
            (TransferState.Done, TransferKind.Restore) => Loc.Format("TransferRestored", title),
            (TransferState.Done, _) when job.Backups.Count > 0 => Loc.Format("TransferUpdated", title),
            (TransferState.Done, _) => Loc.Format("TransferDone", title),
            (TransferState.Canceled, _) => Loc.Format("TransferCanceled", title),
            (_, TransferKind.Delete) => Loc.Format("TransferDeleteFailed", title, ErrorText(job)),
            (_, TransferKind.Restore) => Loc.Format("TransferRestoreFailed", title, ErrorText(job)),
            _ => Loc.Format("TransferFailed", title, ErrorText(job)),
        };
    }

    private static string ErrorText(TransferJob job)
    {
        var culture = Loc.Culture;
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
