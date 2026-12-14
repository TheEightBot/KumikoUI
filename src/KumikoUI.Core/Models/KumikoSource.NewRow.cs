using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;

using KumikoUI.Core.Data;

namespace KumikoUI.Core.Models;

// The new-item row (#348): where it is shown, whether the collection can take an item, and what its cells show. The item
// being added belongs to the EditSession (EditSession.NewRow.cs); it is not in the collection and not a row of the view.
public sealed partial class KumikoSource
{
    private KumikoNewRowPosition _newRowPosition;
    private bool _isNewRowLocked;
    private readonly Dictionary<KumikoColumn, (object? Value, string Text)> _newRowText = new();
    private object? _newRowTextItem;
    private int _newRowTextStamp;

    /// <summary>
    /// Where the grid shows a row that adds an item in place. Default <see cref="KumikoNewRowPosition.None"/>: no such row.
    /// </summary>
    /// <remarks>
    /// The row is shown only while an item can be added: the items source is a writable, resizable
    /// <see cref="System.Collections.IList"/> (not a copy the grid made of another <see cref="System.Collections.IEnumerable"/>,
    /// an array, a read-only list, a remote source or a data view, whose rows only the view can create) and the grid is
    /// not read-only. It is not a row of the view: <see cref="RowCount"/>, the selection, export, search and summaries do not count it.
    /// Hiding it ends an item being added as leaving the row does. See <see cref="Editing.EditSession.BeginAddNew"/>.
    /// </remarks>
    public KumikoNewRowPosition NewRowPosition
    {
        get => _newRowPosition;
        set
        {
            if (_newRowPosition == value) return;
            VerifyAccess();
            if (value == KumikoNewRowPosition.None) NewRowHiding?.Invoke();
            _newRowPosition = value;
            NotifyRedraw();
        }
    }

    /// <summary>Raised before <see cref="NewRowPosition"/> becomes <see cref="KumikoNewRowPosition.None"/>.</summary>
    internal event Action? NewRowHiding;

    /// <summary>Whether the grid is read-only (<see cref="Kernel.KumikoGridEngine"/> keeps it in step), which hides the new-item row.</summary>
    internal bool IsNewRowLocked
    {
        get => _isNewRowLocked;
        set
        {
            if (_isNewRowLocked == value) return;
            _isNewRowLocked = value;
            if (_newRowPosition != KumikoNewRowPosition.None) NotifyRedraw();
        }
    }

    /// <summary>Whether the new-item row is shown now. Allocation-free.</summary>
    internal bool IsNewRowShown =>
        _newRowPosition != KumikoNewRowPosition.None && !_isNewRowLocked && !IsRemoteActive && !_sourceItemsAreCopy &&
        !_sourceItems.IsFixedSize && !_sourceItems.IsReadOnly &&
        // A data view: its rows can only be created in it (DataView.AddNew), so there is no item to fill in first
        _sourceItems is not ITypedList;

    /// <summary>The index of <paramref name="item"/> in the bound collection, searched from the end, or -1.</summary>
    internal int LastSourceIndexOf(object item)
    {
        for (int i = _sourceItems.Count - 1; i >= 0; i--)
        {
            if (ReferenceEquals(_sourceItems[i], item)) return i;
        }
        return -1;
    }

    /// <summary>
    /// A new item made with the parameterless constructor of the collection's item type (the T of its
    /// <see cref="IList{T}"/>, else the type of its first item); null when there is none or reflection is off.
    /// </summary>
    internal object? CreateNewItem()
    {
        object? item = KumikoAccessorRegistry.IsReflectionPropertyAccessSupported
            ? CreateByReflection(_sourceItems.GetType(), _sourceItems.Count > 0 ? _sourceItems[0]?.GetType() : null)
            : null;
        if (item == null)
        {
            System.Diagnostics.Trace.TraceWarning(
                "KumikoUI: no new item could be created; set NewItem in a handler of AddingNewItem.");
        }
        return item;
    }

    [RequiresUnreferencedCode("Calls the parameterless constructor of the item type, which may be trimmed.")]
    private static object? CreateByReflection(Type listType, Type? firstItemType)
    {
        Type? declared = null;
        foreach (var contract in listType.GetInterfaces())
        {
            if (contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IList<>))
                declared = contract.GetGenericArguments()[0];
        }
        foreach (var type in new[] { declared, firstItemType })
        {
            if (type is { IsClass: true, IsAbstract: false, ContainsGenericParameters: false } && type != typeof(object) &&
                type.GetConstructor(Type.EmptyTypes) is { } constructor)
                return constructor.Invoke(null);
        }
        return null;
    }

    /// <summary>
    /// The display text (and value) of a cell of the item being added, kept until <see cref="InvalidateNewRowText"/> or
    /// anything that makes the other cells' texts stale, so a frame of unchanged values allocates nothing.
    /// </summary>
    private string GetNewRowCellText(object item, KumikoColumn column, out object? value)
    {
        if (!ReferenceEquals(_newRowTextItem, item) || _newRowTextStamp != _textStamp)
        {
            _newRowText.Clear();
            _newRowTextItem = item;
            _newRowTextStamp = _textStamp;
        }
        if (!_newRowText.TryGetValue(column, out var entry))
        {
            var current = ReadColumnValue(item, column);
            _newRowText[column] = entry = (current, FormatCellValue(current, column));
        }
        value = entry.Value;
        return entry.Text;
    }

    /// <summary>The item being added changed, or there is none any more: its cells' texts are read again.</summary>
    internal void InvalidateNewRowText()
    {
        _newRowText.Clear();
        _newRowTextItem = null;
    }
}
