using System.Globalization;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PenShelf.App.Localization;
using PenShelf.Core;
using PenShelf.Core.Pen;

namespace PenShelf.App.ViewModels;

public enum PenPanelState
{
    NoPen,
    Loading,
    Loaded,
    Error,
}

public sealed partial class PenViewModel : ObservableObject
{
    private readonly PenWatcher _watcher;
    private int _loadVersion;

    public PenViewModel(PenWatcher watcher)
    {
        _watcher = watcher;
        _watcher.PensChanged += (_, pens) => Dispatcher.UIThread.Post(() => HandlePensChanged(pens));
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMultiplePens))]
    public partial IReadOnlyList<PenDrive> Pens { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PenTitle))]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    public partial PenDrive? SelectedPen { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<PenFileViewModel> Files { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLoading), nameof(IsLoaded))]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    public partial PenPanelState State { get; private set; } = PenPanelState.NoPen;

    /// <summary>Centered message for the empty, disconnected and error states.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string? Message { get; private set; } = Loc.Get("PenNotConnected");

    [ObservableProperty]
    public partial string CapacityText { get; private set; } = "";

    [ObservableProperty]
    public partial double UsedPercent { get; private set; }

    [ObservableProperty]
    public partial string StatusText { get; private set; } = "";

    public bool HasMultiplePens => Pens.Count > 1;
    public bool IsLoading => State == PenPanelState.Loading;
    public bool IsLoaded => State == PenPanelState.Loaded;
    public bool HasMessage => Message is not null;
    public string PenTitle => SelectedPen?.DisplayName ?? "";

    private void HandlePensChanged(IReadOnlyList<PenDrive> pens)
    {
        Pens = pens;
        // Keep the current pen selected if it is still connected, otherwise pick the first one (or none).
        SelectedPen = pens.FirstOrDefault(p => p.Root == SelectedPen?.Root) ?? pens.FirstOrDefault();
    }

    partial void OnSelectedPenChanged(PenDrive? oldValue, PenDrive? newValue)
    {
        if (newValue is null)
        {
            ShowNoPen();
            return;
        }
        if (oldValue?.Key != newValue.Key || State is PenPanelState.NoPen or PenPanelState.Error)
            _ = LoadAsync(newValue);
    }

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    private Task RefreshAsync() => SelectedPen is { } pen ? LoadAsync(pen) : Task.CompletedTask;

    private bool CanRefresh() => SelectedPen is not null && State != PenPanelState.Loading;

    private async Task LoadAsync(PenDrive pen)
    {
        var version = ++_loadVersion;
        State = PenPanelState.Loading;
        Message = null;
        StatusText = Loc.Get("PenLoading");

        try
        {
            var content = await PenContentReader.ReadAsync(pen);
            if (version != _loadVersion) return; // a newer load or a disconnect superseded this one

            var comparer = StringComparer.Create(CultureInfo.GetCultureInfo("cs-CZ"), ignoreCase: true);
            Files = content.Files.OrderBy(f => f.Name, comparer).Select(f => new PenFileViewModel(f)).ToList();

            var culture = CultureInfo.CurrentCulture;
            CapacityText = Loc.Format("PenFreeSpace",
                SizeFormat.Auto(content.FreeBytes, culture), SizeFormat.Auto(content.TotalBytes, culture));
            UsedPercent = content.TotalBytes > 0 ? 100.0 * content.UsedBytes / content.TotalBytes : 0;

            var status = Loc.Format("PenFilesSummary", Files.Count, SizeFormat.Auto(content.BooksBytes, culture));
            StatusText = content.UpdateFilePresent ? $"{status} · {Loc.Get("PenUpdatePending")}" : status;
            Message = Files.Count == 0 ? Loc.Get("PenNoBooks") : null;
            State = PenPanelState.Loaded;
        }
        catch (PenUnavailableException)
        {
            if (version != _loadVersion) return;
            Files = [];
            StatusText = "";
            Message = Loc.Get("PenDisconnected");
            State = PenPanelState.Error;
            // The pen most likely vanished; let the watcher notice without waiting for the next tick.
            _ = _watcher.CheckNowAsync();
        }
    }

    private void ShowNoPen()
    {
        _loadVersion++;
        Files = [];
        CapacityText = "";
        UsedPercent = 0;
        StatusText = "";
        Message = Loc.Get("PenNotConnected");
        State = PenPanelState.NoPen;
    }
}
