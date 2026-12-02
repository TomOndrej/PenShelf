using CommunityToolkit.Mvvm.ComponentModel;

namespace PenShelf.App.ViewModels;

public sealed class MainWindowViewModel(CatalogViewModel catalog, PenViewModel pen) : ObservableObject
{
    public CatalogViewModel Catalog { get; } = catalog;
    public PenViewModel Pen { get; } = pen;
}
