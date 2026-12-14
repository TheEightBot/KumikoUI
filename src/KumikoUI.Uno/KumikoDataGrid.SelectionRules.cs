using System.Windows.Input;
using KumikoUI.Core.Models;
using Microsoft.UI.Xaml;

namespace KumikoUI.Uno;

/// <summary>
/// Selection rules (#357): <see cref="CanSelectItem"/> keeps rows out of the selection, and
/// <see cref="SelectionChanging"/> (or <see cref="SelectionChangingCommand"/>) can cancel a change before it happens.
/// The rules live in Core's <see cref="KumikoSelectionModel"/>; this file is the bindable surface.
/// </summary>
public partial class KumikoDataGrid
{
    private EventHandler<KumikoSelectionChangingEventArgs>? _selectionChanging;
    private bool _followsSelectionChanging;

    // ── CanSelectItem ──

    /// <summary>Identifies the <see cref="CanSelectItem"/> dependency property.</summary>
    public static readonly DependencyProperty CanSelectItemProperty =
        DependencyProperty.Register(
            nameof(CanSelectItem), typeof(Func<object, bool>), typeof(KumikoDataGrid),
            new PropertyMetadata(null, (d, e) =>
            {
                var view = (KumikoDataGrid)d;
                view._selection.CanSelectItem = (Func<object, bool>?)e.NewValue;
                view.Invalidate();
            }));

    /// <summary>
    /// Decides which items can be selected: it gets a row's item and returns <c>false</c> for one that must never be
    /// selected, by the user, by code or by a binding. <c>null</c> (the default) lets every row be selected. A tap or a
    /// key still moves the current cell to such a row. Setting it drops selected items it rejects; after the state it
    /// reads changed, call <see cref="RefreshSelectability"/>. See <see cref="KumikoSelectionModel.CanSelectItem"/>.
    /// </summary>
    public Func<object, bool>? CanSelectItem
    {
        get => (Func<object, bool>?)GetValue(CanSelectItemProperty);
        set => SetValue(CanSelectItemProperty, value);
    }

    /// <summary>
    /// Asks <see cref="CanSelectItem"/> again about the selected items, drops those it now rejects (one
    /// <see cref="SelectionChanged"/>) and redraws, so a selection column shows which boxes are disabled.
    /// </summary>
    public void RefreshSelectability()
    {
        _selection.RefreshSelectability();
        Invalidate();
    }

    // ── SelectionChanging ──

    /// <summary>
    /// Raised before the selection changes, from the user, from code or from a binding, with the items that would be
    /// added and removed. Set <see cref="KumikoSelectionChangingEventArgs.Cancel"/> to keep the selection:
    /// <see cref="SelectionChanged"/> is then not raised and the bound properties keep their values. See
    /// <see cref="KumikoSelectionModel.SelectionChanging"/> for the changes that cannot be canceled.
    /// </summary>
    public event EventHandler<KumikoSelectionChangingEventArgs>? SelectionChanging
    {
        add
        {
            _selectionChanging += value;
            FollowSelectionChanging();
        }
        remove
        {
            _selectionChanging -= value;
            FollowSelectionChanging();
        }
    }

    /// <summary>Identifies the <see cref="SelectionChangingCommand"/> dependency property.</summary>
    public static readonly DependencyProperty SelectionChangingCommandProperty =
        DependencyProperty.Register(
            nameof(SelectionChangingCommand), typeof(ICommand), typeof(KumikoDataGrid),
            new PropertyMetadata(null, (d, _) => ((KumikoDataGrid)d).FollowSelectionChanging()));

    /// <summary>
    /// Executed, with the <see cref="KumikoSelectionChangingEventArgs"/> as its parameter, before the selection changes
    /// and before the <see cref="SelectionChanging"/> handlers run: the command can set
    /// <see cref="KumikoSelectionChangingEventArgs.Cancel"/> to keep the selection. Skipped when its <c>CanExecute</c>
    /// says no.
    /// </summary>
    public ICommand? SelectionChangingCommand
    {
        get => (ICommand?)GetValue(SelectionChangingCommandProperty);
        set => SetValue(SelectionChangingCommandProperty, value);
    }

    /// <summary>
    /// Listens to the model only while someone wants the event: without a listener the model does no extra work.
    /// </summary>
    private void FollowSelectionChanging()
    {
        bool wanted = _selectionChanging != null || SelectionChangingCommand != null;
        if (wanted == _followsSelectionChanging) return;
        _followsSelectionChanging = wanted;
        if (wanted) _selection.SelectionChanging += OnSelectionChanging;
        else _selection.SelectionChanging -= OnSelectionChanging;
    }

    private void OnSelectionChanging(object? sender, KumikoSelectionChangingEventArgs e)
    {
        var command = SelectionChangingCommand;
        if (command != null && command.CanExecute(e)) command.Execute(e);
        _selectionChanging?.Invoke(this, e);
    }
}
