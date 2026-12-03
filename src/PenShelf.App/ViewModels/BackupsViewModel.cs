using System.Globalization;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PenShelf.App.Localization;
using PenShelf.Core;
using PenShelf.Core.Backups;

namespace PenShelf.App.ViewModels;

/// <summary>The "Backups" panel: local copies of deleted and replaced pen files, with restore and delete.</summary>
public sealed partial class BackupsViewModel : ObservableObject
{
    private readonly BackupStore _store;
    private readonly PenViewModel _pen;
    private readonly OverlayHost _overlay;

    public BackupsViewModel(BackupStore store, PenViewModel pen, OverlayHost overlay)
    {
        _store = store;
        _pen = pen;
        _overlay = overlay;
        _store.Changed += (_, _) => Dispatcher.UIThread.Post(Reload);
        _pen.Changed += (_, _) => RefreshRestore();
        Reload();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasItems), nameof(IsEmpty))]
    public partial IReadOnlyList<BackupItemViewModel> Items { get; private set; } = [];

    /// <summary>The row selected in the list; target of the Delete and Ctrl+R keys.</summary>
    [ObservableProperty]
    public partial BackupItemViewModel? SelectedItem { get; set; }

    [RelayCommand]
    private void RestoreSelected()
    {
        if (SelectedItem?.RestoreCommand is { } cmd && cmd.CanExecute(null)) cmd.Execute(null);
    }

    [RelayCommand]
    private Task DeleteSelectedAsync() =>
        SelectedItem?.DeleteCommand is { } cmd && cmd.CanExecute(null) ? cmd.ExecuteAsync(null) : Task.CompletedTask;

    public bool HasItems => Items.Count > 0;
    public bool IsEmpty => Items.Count == 0;

    /// <summary>Shown instead of the restore target when no pen is connected.</summary>
    public string? RestoreHint => _pen.CanRestore ? null : Loc.Get("RestoreNoPen");
    public bool HasRestoreHint => RestoreHint is not null;

    [RelayCommand]
    private void Close() => _overlay.ClosePanel();

    internal bool CanRestore => _pen.CanRestore;

    internal void Restore(BackupItemViewModel item) => _pen.Restore(item.Entry);

    internal async Task DeleteAsync(BackupItemViewModel item)
    {
        if (await _overlay.ConfirmAsync(Loc.Get("DeleteBackupConfirmTitle"),
                Loc.Format("DeleteBackupConfirmText", item.Title), Loc.Get("DeleteBackup")))
            _store.Delete(item.Entry.Id);
    }

    /// <summary>Rebuilds the texts after a language change.</summary>
    public void RefreshTexts()
    {
        OnPropertyChanged(nameof(RestoreHint));
        OnPropertyChanged(nameof(HasRestoreHint));
        foreach (var item in Items) item.RefreshTexts();
    }

    private void Reload() => Items = _store.List().Select(e => new BackupItemViewModel(e, this)).ToList();

    private void RefreshRestore()
    {
        OnPropertyChanged(nameof(RestoreHint));
        OnPropertyChanged(nameof(HasRestoreHint));
        foreach (var item in Items) item.RestoreCommand.NotifyCanExecuteChanged();
    }
}

public sealed partial class BackupItemViewModel(BackupEntry entry, BackupsViewModel owner) : ObservableObject
{
    public BackupEntry Entry { get; } = entry;
    public string Title => Entry.Title;

    /// <summary>What a screen reader announces for the row.</summary>
    public string AccessibleName => AccessibleText.Join(Title, Details);

    /// <summary>Names of the row buttons, so that each says which backup it acts on.</summary>
    public string RestoreName => Loc.Format("A11yRestoreBackup", Title);
    public string DeleteName => Loc.Format("A11yDeleteBackup", Title);

    public string Details
    {
        get
        {
            var culture = Loc.Culture;
            var parts = new List<string>
            {
                Loc.Get(Entry.Reason == BackupReason.Replaced ? "BackupReasonReplaced" : "BackupReasonDeleted"),
                Entry.CreatedAt.LocalDateTime.ToString("g", culture),
            };
            if (!string.IsNullOrEmpty(Entry.PenLabel)) parts.Add(Loc.Format("BackupFromPen", Entry.PenLabel));
            parts.Add(Entry.FileName);
            parts.Add(SizeFormat.Rounded(Entry.Size, culture));
            return string.Join(" · ", parts);
        }
    }

    internal void RefreshTexts()
    {
        OnPropertyChanged(nameof(Details));
        OnPropertyChanged(nameof(AccessibleName));
        OnPropertyChanged(nameof(RestoreName));
        OnPropertyChanged(nameof(DeleteName));
    }

    [RelayCommand(CanExecute = nameof(CanRestore))]
    private void Restore() => owner.Restore(this);

    private bool CanRestore() => owner.CanRestore;

    [RelayCommand]
    private Task DeleteAsync() => owner.DeleteAsync(this);
}
