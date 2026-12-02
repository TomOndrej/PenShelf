using CommunityToolkit.Mvvm.ComponentModel;

namespace PenShelf.App.ViewModels;

public sealed class MainWindowViewModel(
    CatalogViewModel catalog, PenViewModel pen, TransferBarViewModel transfers, OverlayHost overlay)
    : ObservableObject
{
    public CatalogViewModel Catalog { get; } = catalog;
    public PenViewModel Pen { get; } = pen;
    public TransferBarViewModel Transfers { get; } = transfers;
    public OverlayHost Overlay { get; } = overlay;
}
