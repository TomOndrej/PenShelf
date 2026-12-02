using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace PenShelf.App.Views;

/// <summary>
/// Keyboard support for the book lists, attached with <c>views:ListKeyboard.IsEnabled="True"</c>:
/// <list type="bullet">
/// <item>The context menu key and Shift+F10 open the menu of the focused row. The menu sits on the row content,
/// which never sees the request raised by the focused row container; Avalonia does not map Shift+F10 at all.</item>
/// <item>Focusing a control inside a row (Tab onto a row button) selects the row, so the keys of the list act on
/// the row the user is on.</item>
/// <item>When the focus is lost with the list (the pen list hides while it reloads, e.g. after deleting the focused
/// row), it comes back to the row now at the same position once the list is shown again.</item>
/// </list>
/// </summary>
public static class ListKeyboard
{
    public static readonly AttachedProperty<bool> IsEnabledProperty =
        AvaloniaProperty.RegisterAttached<ListBox, bool>("IsEnabled", typeof(ListKeyboard));

    /// <summary>Row index to return the focus to, set when the focus disappeared together with the list.</summary>
    private static readonly AttachedProperty<int?> PendingIndexProperty =
        AvaloniaProperty.RegisterAttached<ListBox, int?>("PendingIndex", typeof(ListKeyboard));

    static ListKeyboard() =>
        IsEnabledProperty.Changed.AddClassHandler<ListBox>((list, e) =>
        {
            if (e.NewValue is true)
            {
                list.ContextRequested += OnContextRequested;
                list.KeyDown += OnKeyDown;
                list.GotFocus += OnGotFocus;
                list.PropertyChanged += OnListPropertyChanged;
            }
            else
            {
                list.ContextRequested -= OnContextRequested;
                list.KeyDown -= OnKeyDown;
                list.GotFocus -= OnGotFocus;
                list.PropertyChanged -= OnListPropertyChanged;
            }
        });

    public static bool GetIsEnabled(ListBox list) => list.GetValue(IsEnabledProperty);
    public static void SetIsEnabled(ListBox list, bool value) => list.SetValue(IsEnabledProperty, value);

    private static void OnContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        // A right click is raised on the row content and handled there; only the keyboard request reaches this.
        if (!e.Handled && e.Source is ListBoxItem row) e.Handled = OpenMenu(row);
    }

    private static void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (!e.Handled && e.Key == Key.F10 && e.KeyModifiers == KeyModifiers.Shift && e.Source is ListBoxItem row)
            e.Handled = OpenMenu(row);
    }

    private static void OnGotFocus(object? sender, FocusChangedEventArgs e)
    {
        if (sender is ListBox list && e.Source is Visual source && source is not ListBoxItem
            && source.FindAncestorOfType<ListBoxItem>() is { } row && list.IndexFromContainer(row) is var index and >= 0)
            list.SelectedIndex = index;
    }

    private static bool OpenMenu(ListBoxItem row)
    {
        var owner = row.GetVisualDescendants().OfType<Control>().FirstOrDefault(c => c.ContextMenu is not null);
        if (owner?.ContextMenu is not { } menu) return false;
        if (!menu.IsOpen) menu.Open(owner);
        return true;
    }

    private static void OnListPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (sender is not ListBox list) return;
        if (e.Property == InputElement.IsKeyboardFocusWithinProperty && e.NewValue is false)
        {
            // Only when the focus went nowhere: moving it elsewhere on purpose must not pull it back later.
            var index = Math.Max(list.SelectedIndex, 0);
            Dispatcher.UIThread.Post(() =>
            {
                if (FocusedVisual(list) is null) list.SetValue(PendingIndexProperty, index);
            }, DispatcherPriority.Loaded);
        }
        else if (e.Property == ItemsControl.ItemsSourceProperty || e.Property == Visual.IsVisibleProperty)
        {
            if (list.IsKeyboardFocusWithin) list.SetValue(PendingIndexProperty, Math.Max(list.SelectedIndex, 0));
            Dispatcher.UIThread.Post(() => RestoreFocus(list), DispatcherPriority.Loaded);
        }
    }

    private static Visual? FocusedVisual(Visual anchor) =>
        TopLevel.GetTopLevel(anchor)?.FocusManager?.GetFocusedElement() is Visual v
        && v.IsAttachedToVisualTree() && v.IsEffectivelyVisible
            ? v
            : null;

    private static void RestoreFocus(ListBox list)
    {
        if (list.GetValue(PendingIndexProperty) is not { } index || !list.IsEffectivelyVisible) return;
        list.ClearValue(PendingIndexProperty);
        if (FocusedVisual(list) is not null) return;

        if (list.ItemCount > 0)
        {
            list.SelectedIndex = Math.Min(index, list.ItemCount - 1);
            list.ScrollIntoView(list.SelectedIndex);
            if (list.ContainerFromIndex(list.SelectedIndex) is { } row && row.Focus(NavigationMethod.Directional)) return;
        }
        list.Focus(NavigationMethod.Directional);
    }
}
