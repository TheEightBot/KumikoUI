using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core.Accessibility;

/// <summary>What a node of a <see cref="KumikoSemanticTree"/> is. Each host adapter maps a role to its platform's control type; an adapter that does not know a role treats it as <see cref="Group"/>.</summary>
/// <remarks>New roles are appended; the numbers of existing ones do not change.</remarks>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
[SuppressMessage("Design", "CA1028:Enum Storage should be Int32",
    Justification = "Stored in the id, node and change structs, which adapters produce and copy for every realized element.")]
public enum KumikoSemanticRole : byte
{
    /// <summary>A container without a more specific role.</summary>
    Group,

    /// <summary>A region of a control, such as one side of a splitter.</summary>
    Pane,

    /// <summary>A row of commands, such as the grid's group panel.</summary>
    Toolbar,

    /// <summary>Static text.</summary>
    Text,

    /// <summary>A heading; its <see cref="KumikoSemanticNode.Level"/> is the heading level.</summary>
    Heading,

    /// <summary>A picture.</summary>
    Image,

    /// <summary>A popup or dialog that holds other elements.</summary>
    Dialog,

    /// <summary>A push button.</summary>
    Button,

    /// <summary>A button that stays pressed.</summary>
    ToggleButton,

    /// <summary>A check box.</summary>
    CheckBox,

    /// <summary>One of a set of exclusive options.</summary>
    RadioButton,

    /// <summary>A text editor.</summary>
    TextBox,

    /// <summary>An editor with a list to choose from.</summary>
    ComboBox,

    /// <summary>An editor whose value is stepped up and down.</summary>
    SpinButton,

    /// <summary>A list of items.</summary>
    List,

    /// <summary>An item of a <see cref="List"/> or of a popup's value list.</summary>
    ListItem,

    /// <summary>A menu.</summary>
    Menu,

    /// <summary>A menu command.</summary>
    MenuItem,

    /// <summary>The strip of tabs.</summary>
    TabList,

    /// <summary>One tab.</summary>
    Tab,

    /// <summary>The content a tab shows.</summary>
    TabPanel,

    /// <summary>A draggable divider between two panes.</summary>
    Splitter,

    /// <summary>A table of rows and cells.</summary>
    Grid,

    /// <summary>A table whose rows form a hierarchy.</summary>
    TreeGrid,

    /// <summary>A table of days or time slots.</summary>
    Calendar,

    /// <summary>The row that holds the column headers.</summary>
    HeaderRow,

    /// <summary>A row of a table.</summary>
    Row,

    /// <summary>The header of a column.</summary>
    ColumnHeader,

    /// <summary>The header of a row.</summary>
    RowHeader,

    /// <summary>A cell of a table.</summary>
    Cell,

    /// <summary>A chart or another picture with a structure.</summary>
    GraphicsDocument,

    /// <summary>A part of a picture that holds other parts, such as a chart series.</summary>
    GraphicsObject,

    /// <summary>A single mark in a picture, such as a data point.</summary>
    GraphicsSymbol,

    /// <summary>Text that opens an address.</summary>
    Link,
}
