using CommunityToolkit.Mvvm.ComponentModel;

namespace PenShelf.App.ViewModels;

public sealed class MainWindowViewModel(CatalogViewModel catalog) : ObservableObject
{
    public CatalogViewModel Catalog { get; } = catalog;
}
