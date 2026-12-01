using System.Collections;
using KumikoUI.Core.Components;

namespace KumikoUI.Core.Models;

// The ComboBox editor's multi-column drop-down and auto-complete (#377). Like the other Editor* settings, these are read
// when the editor opens and raise no notification.
public partial class KumikoColumn
{
    private readonly List<DrawnComboBoxColumn> _editorDropdownColumns = new();

    /// <summary>
    /// The columns of a <see cref="KumikoColumnType.ComboBox"/> editor's drop-down (<see cref="DrawnComboBox.DropdownColumns"/>):
    /// when it has any, the drop-down shows a header row and one cell per column for each item, so a lookup can show
    /// "code, name, city" for each choice, and typing in a filterable editor (<see cref="EditorIsFilterable"/>) matches
    /// every searchable column. The cell and the closed editor still show the item's display text
    /// (<see cref="EditorDisplayMemberPath"/>).
    /// </summary>
    /// <example>
    /// <code language="xml"><![CDATA[
    /// <core:KumikoColumn Header="Customer" PropertyName="CustomerId" ColumnType="ComboBox"
    ///                    EditorValueMemberPath="Id" EditorDisplayMemberPath="Name" EditorIsFilterable="True">
    ///   <core:KumikoColumn.EditorDropdownColumns>
    ///     <components:DrawnComboBoxColumn Header="Code" MemberPath="Code" Width="80" />
    ///     <components:DrawnComboBoxColumn Header="Name" MemberPath="Name" Width="0" />
    ///     <components:DrawnComboBoxColumn Header="City" MemberPath="City" Width="100" />
    ///   </core:KumikoColumn.EditorDropdownColumns>
    /// </core:KumikoColumn>
    /// ]]></code>
    /// </example>
    public IList<DrawnComboBoxColumn> EditorDropdownColumns => _editorDropdownColumns;

    /// <summary>
    /// Looks up a <see cref="KumikoColumnType.ComboBox"/> editor's items for the typed text, for an auto-complete
    /// editor over a lookup too large to load up front (a server-side search): see
    /// <see cref="DrawnComboBox.ItemsProvider"/>. Called on the UI thread with the text and a token that typing again
    /// or ending the edit cancels; the results are read with <see cref="EditorDisplayMemberPath"/>,
    /// <see cref="EditorValueMemberPath"/> and their selectors. <see cref="EditorItems"/>, when set too, is the list
    /// shown before the first search. The cell's value stays the editor's value until the user picks an item, even
    /// when it is not among the results.
    /// </summary>
    public Func<string, CancellationToken, Task<IEnumerable>>? EditorItemsProvider { get; set; }

    /// <summary>
    /// The fewest typed characters that start an <see cref="EditorItemsProvider"/> search
    /// (<see cref="DrawnComboBox.MinimumSearchLength"/>). Default: 1.
    /// </summary>
    public int EditorMinimumSearchLength { get; set; } = 1;

    /// <summary>
    /// How long typing must pause before an <see cref="EditorItemsProvider"/> search starts
    /// (<see cref="DrawnComboBox.SearchDelay"/>). Default: 250 milliseconds.
    /// </summary>
    public TimeSpan EditorSearchDelay { get; set; } = TimeSpan.FromMilliseconds(250);

    /// <summary>
    /// Whether a <see cref="KumikoColumnType.ComboBox"/> editor commits typed text that matches no item
    /// (<see cref="DrawnComboBox.AllowsFreeText"/>): the text is written to the cell, converted to the property type.
    /// When false (the default), Enter with typed text and no match keeps the editor open with an error border.
    /// Typing needs a searchable editor: <see cref="EditorIsFilterable"/> or <see cref="EditorItemsProvider"/>.
    /// </summary>
    public bool EditorAllowsFreeText { get; set; }
}
