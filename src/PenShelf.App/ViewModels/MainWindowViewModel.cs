using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PenShelf.App.ViewModels;

public sealed partial class MainWindowViewModel(
    CatalogViewModel catalog, PenViewModel pen, TransferBarViewModel transfers, OverlayHost overlay,
    Action reportProblem)
    : ObservableObject
{
    public CatalogViewModel Catalog { get; } = catalog;
    public PenViewModel Pen { get; } = pen;
    public TransferBarViewModel Transfers { get; } = transfers;
    public OverlayHost Overlay { get; } = overlay;

    /// <summary>Opens the panel with the problem report and the link to GitHub issues.</summary>
    [RelayCommand]
    private void ReportProblem() => reportProblem();

    /// <summary>F5: reloads the catalog and the pen content, whichever can be reloaded right now.</summary>
    [RelayCommand]
    private void RefreshAll()
    {
        if (Catalog.RefreshCommand.CanExecute(null)) Catalog.RefreshCommand.Execute(null);
        if (Pen.RefreshCommand.CanExecute(null)) Pen.RefreshCommand.Execute(null);
    }
}
