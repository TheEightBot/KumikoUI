# The accessibility tree

KumikoUI controls draw everything on a canvas, so the platform sees one native element. The accessibility tree describes what is drawn: rows, cells, headers, the open editor, popups. One control describes itself once, in Core; each host delivers that description through its platform's own accessibility API.

The design is in [specs/455-semantic-tree.md](specs/455-semantic-tree.md) (the model) and [specs/79-accessibility-tree.md](specs/79-accessibility-tree.md) (the grid and the platforms). This page says how the code is laid out and how to add a control. The types are experimental ([KUMIKOEXP001](VERSIONING.md#KUMIKOEXP001)).

## The pieces

All in `KumikoUI.Core.Accessibility`. None of them knows a grid, except the last.

| Type | Role |
|---|---|
| `KumikoSemanticId` | Names an element by its role and its data (an item, an item and a column), never by its position. It stays the same when the control is sorted, filtered or scrolled. |
| `KumikoSemanticNode` | One element as it is now: role, name, value, description, bounds, states, the actions it offers, row and column, level, position in set and set size, sort, range. |
| `IKumikoElementSource` | What a control implements: children, nodes, items by position, headers, hit test, actions. It is asked, it never pushes. |
| `IKumikoSemanticSink` | Where a source reports that something changed. |
| `KumikoSemanticTree` | What a host reads. It adds integer handles, merges changes, publishes them after a frame and holds back those that only follow a scroll (one per 100 ms, the last one always). |
| `KumikoCompositeElementSource` | Puts one source inside an element of another, so a control can host another control. |
| `KumikoGridElementSource` | The datagrid as elements. |

## What it costs

A host creates the tree when the platform first asks for accessibility. Without a tree there is no subscription and no work per frame. With a tree but no assistive technology running (`HasListeners` is false), a flush returns at once. Reading the whole visible tree again while scrolling allocates nothing. `KumikoSemanticsAllocationTests` checks all three.

## Rules for a source

- **Realized elements only.** Children are what is on screen, the focused element with its ancestors, and fixed bands. Counts are always the totals, and `GetItem` and `TryGetNode` answer for an element that is scrolled away.
- **One focus.** `Focused` is the innermost thing that has the keyboard: the current cell, the open editor, an item of a popup. Every change of it carries an origin. A host moves the platform's focus for a keyboard or pointer change, never for a scroll or for what the assistive technology asked itself.
- **Actions are the control's own.** `Perform` takes the same path as the tap or key: the same gates, the same commit of an open edit, the same events. An action the element does not offer now is not in its `Actions`.
- **Texts are composed once.** A name that has to be formatted is kept until its inputs change.
- **All words come from `KumikoStrings`.**

A tree control needs nothing extra: its root has the role `TreeGrid`, its rows carry `Level`, `PositionInSet`, `SetSize` and `Expanded` or `Collapsed`, and the actions `Expand` and `Collapse`.

## The grid's elements

- Rows are numbered from the header row (0), through the top summary rows and the body, to the bottom summary rows. Columns are numbered as on screen; hidden ones are not counted.
- A group header is a row with a level, a position among its siblings and one cell across all columns. While the grid is grouped its role is `TreeGrid`; its id does not change.
- A cell's value is its display text. A custom cell renderer can say something else with `ICellRenderer.GetAccessibleText`; header, group header and summary renderers have the same method. `KumikoColumn.AccessibleName` names a column whose header is a symbol or an abbreviation.
- The open editor is a child of its cell. Popups are children of the grid; the filter popup, the menus, the search panel, the column chooser and an open drop-down describe their items. An app's own editor or popup is one element without items.
- The bands around the rows are children of the grid in drawing order: the group panel, the header row, the filter row, the new-item row, the filter panel and the pager. They have no row number. A column band is not an element; it is part of the header row.
- A row of a hierarchy has its level, its position among its siblings and their number, and expands and collapses; so does the cell with the expander. A hyperlink cell has a link as its child.
- With cell selection the selected cells are selected, not their rows.
- A row that `CanSelectItem` rejects is not selectable and has no action to select it; its box in a selection column is disabled. The function is asked about a row when the row or its box is read, never about the whole source, and an exception it throws reaches the reader as it reaches a caller of the selection.
- The rows of a virtual source are all counted. One that is not loaded says `KumikoStrings.RowLoading`, and reading it does not load it.
- Bounds and points are in the control's units, `ZoomFactor` included.

## The hosts

Every grid has `AccessibilityTreeMode` (`Auto` or `Off`) and the experimental `GetSemanticTree()`, which returns null until an assistive technology has asked for it. `Auto` is the default, so the per-cell tree is on in every grid since 1.1.0-preview.2 wherever the platform can show it; `Off` keeps the grid one element, as in 1.0.

### UI Automation

`src/Shared/Accessibility/WinUI` is one set of automation peers for every WinUI host, compiled into KumikoUI.Uno and the Windows build of KumikoUI.Maui.

| Type | Role |
|---|---|
| `KumikoSemanticPeers` | Keeps a peer per element id (the realized ones and the last 256 others), publishes after a frame and turns the tree's changes into automation events. |
| `KumikoNodePeer` | The peer of any element. It holds the id and asks the tree; role, states and actions decide the control type and the patterns. |
| `KumikoTablePatterns` | Grid, Table, Selection and Scroll of a table. Rows are counted without the header row, so a summary row above the body is row 0. |
| `IKumikoPeerHost` | What the peers need from the control. The control's own peer implements it; in MAUI that is the peer of the canvas (`KumikoAccessibleCanvas`). |

Three rules are particular to it. A selection of more than 1,000 rows is returned cut off, with the total in the grid's item status. A focus event is raised only while the grid has the keyboard, and not for a move the client made itself. Whether the tree is in use is asked of `AutomationPeer.ListenerExists` after each frame; while it is, the grid does not announce the current cell.

Uno shows peers without an element on Windows, Android and iOS. Its macOS, Linux and WebAssembly bridges build their tree from XAML elements and never ask a peer for its children (checked in Uno 7.0.65), so `KumikoDataGrid.ShowsVirtualPeers` is false there and the grid stays as it was.

### Touch screen readers

`src/KumikoUI.Maui/Accessibility` has the MAUI adapters. TalkBack and VoiceOver read a flat list, so rows are not elements of their own: what a row can do (select, move, open its menu) is offered on its cells.

| Type | Role |
|---|---|
| `KumikoSpokenElements` | The flat list in reading order, and for each element its label, value, states in words, hint and menu of actions. While a modal popup is open, only the popup. |
| `KumikoSemanticsAdapter` | Makes the tree on first use, publishes after a frame, and decides when the reading position moves. |
| `KumikoExploreByTouchAdapter` | Android: virtual views of the canvas, numbered with the tree's handles. |
| `KumikoAccessibilityContainer` | iOS and Mac Catalyst: a data table on the canvas, with a pooled element per id. |

Activating an element is a tap on it. A cell becomes current first, and activating it again edits it. The reading position moves with the keyboard, and with code only while it is already in the control. A partly hidden element is scrolled into view when it is read. Only when the reading position moved does the grid skip its own announcement of the current cell.

Another drawn control gets all of this by implementing `IKumikoSemanticsOwner` and making the adapter for its canvas, as `KumikoDataGrid.AccessibilityTree.cs` does.
