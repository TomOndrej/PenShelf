using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PenShelf.App.ViewModels;

namespace PenShelf.App.Views;

public partial class MainWindow : Window
{
    private OverlayHost? _overlay;
    private FocusTarget? _beforePanel;
    private FocusTarget? _beforeDialog;

    public MainWindow() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_overlay is not null) _overlay.PropertyChanged -= OnOverlayChanged;
        _overlay = (DataContext as MainWindowViewModel)?.Overlay;
        if (_overlay is not null) _overlay.PropertyChanged += OnOverlayChanged;
    }

    /// <summary>
    /// Overlays act as modal dialogs for the keyboard (WCAG 2.4.3 Focus Order): opening one moves the focus into it,
    /// closing it returns the focus to where the user was, so a keyboard or screen reader user is never left
    /// behind the dimmed panels.
    /// </summary>
    private void OnOverlayChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_overlay is not { } overlay) return;
        switch (e.PropertyName)
        {
            case nameof(OverlayHost.Panel) when overlay.HasPanel:
                // Switching from one panel to another keeps the place to return to.
                _beforePanel ??= FocusTarget.Capture(this);
                AfterLayout(() => FocusFirst(OverlayPanelLayer));
                break;
            case nameof(OverlayHost.Panel):
                var panelReturn = _beforePanel;
                _beforePanel = null;
                AfterLayout(() => panelReturn?.Restore());
                break;
            case nameof(OverlayHost.Dialog) when overlay.HasDialog:
                _beforeDialog ??= FocusTarget.Capture(this);
                AfterLayout(() => FocusFirst(OverlayDialogLayer));
                break;
            case nameof(OverlayHost.Dialog):
                var dialogReturn = _beforeDialog;
                _beforeDialog = null;
                AfterLayout(() =>
                {
                    if (dialogReturn?.Restore() == true) return;
                    if (overlay.HasPanel) FocusFirst(OverlayPanelLayer);
                    else _beforePanel?.Restore();
                });
                break;
        }
    }

    /// <summary>Runs once the visibility change has been laid out, so the new controls can take the focus.</summary>
    private static void AfterLayout(Action action) => Dispatcher.UIThread.Post(action, DispatcherPriority.Loaded);

    /// <summary>Focuses the default button of the layer (the safe choice in a confirmation), else its first control.</summary>
    private static void FocusFirst(Control layer)
    {
        var candidates = layer.GetVisualDescendants().OfType<Control>()
            .Where(c => c.Focusable && c.IsTabStop && c.IsEffectivelyVisible && c.IsEffectivelyEnabled)
            .ToList();
        var target = candidates.OfType<Button>().FirstOrDefault(b => b.IsDefault) ?? candidates.FirstOrDefault();
        target?.Focus(NavigationMethod.Tab);
    }

    /// <summary>The focused control before an overlay opened, plus the list it is in, in case the row is gone.</summary>
    private sealed record FocusTarget(Control Control, ListBox? List)
    {
        public static FocusTarget? Capture(TopLevel top) =>
            top.FocusManager?.GetFocusedElement() is Control c
                ? new FocusTarget(c, c.FindAncestorOfType<ListBox>(includeSelf: true))
                : null;

        public bool Restore()
        {
            foreach (var target in new Control?[] { Control, List })
            {
                if (target is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } && target.IsAttachedToVisualTree()
                    && target.Focus(NavigationMethod.Tab))
                    return true;
            }
            return false;
        }
    }
}
