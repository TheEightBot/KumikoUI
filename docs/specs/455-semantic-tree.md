# Spec: control-neutral semantic tree

| | |
|---|---|
| Issue | [#455](https://github.com/TheEightBot/KumikoUI/issues/455) (Suite – Foundations, tracking issue #433) |
| Supersedes | The grid-only Core model and host adapter plan of [#79](79-accessibility-tree.md) (§5.1, §5.3, §6, §7, §11, §13, §15 of that spec). The rest of #79 stays as the detailed design of the datagrid's element source (§9 here). |
| Implemented by | #456 (Core model, grid element source, MAUI and Uno adapters) |
| Consumed by | #434 Tree grid, #435 Charts, #436 Scheduler, #437 Pivot grid, #438 Gantt; host adapters in #439 WPF, #440 WinUI, #441 Avalonia, #442 Blazor WebAssembly |
| Coordinates with | #459 experimental marking, #451 and #452 host kit base controls, #444 control engine contract, #445 popup and focus managers, #454 hierarchical row source, #108 cell selection, #109 stacked headers and merging |
| Research | [control-suite-expansion.md](../research/control-suite-expansion.md) B.1 to B.6, C.6 |
| Status | Draft for review |

## 1. Summary

Every KumikoUI control is drawn on one SkiaSharp canvas, so every platform sees a single opaque node per control. Spec #79 designed a per-cell semantic tree for the datagrid: Core describes rows, cells and headers as nodes, and one adapter per platform translates them. The suite adds five controls (tree grid, charts, scheduler, pivot grid, Gantt) and four hosts (WPF, WinUI, Avalonia, Blazor WebAssembly). Each would otherwise invent its own tree and its own adapters.

This spec splits #79's design into two layers that do not know about each other's controls:

1. **The semantic tree (Core, control-neutral).** `KumikoSemanticTree` owns node handles, change coalescing, flushing, throttling, listener gating and focus parity. It knows roles, states, properties and actions, not rows or columns.
2. **Element sources (one per control).** Each control implements `IKumikoElementSource`. It says which nodes exist, what they are called, where they are, what state they are in and what they can do. The datagrid's source is #79's design. Composite controls (Gantt, pivot grid, a chart with its data table) are built from smaller sources.

Host adapters consume only the tree, so one adapter per host serves every control. The tree is virtualized: only realized nodes exist, totals are always stated, and any item can be produced on demand.

Type and member names in this spec are proposals. Every new public type, and every member this spec adds to a shipped type, is marked `[Experimental("KUMIKOEXP001")]`, the kernel and host kit id of the [experimental API policy](../VERSIONING.md#experimental-api) (#459), and nothing in `PublicAPI.Shipped.txt` changes.

## 2. Why a new spec instead of rewriting #79

- #79 is a complete, reviewed design of the datagrid's semantics: its tree shape, indexing, names, states, actions, editors, popups and test plan are still correct. Rewriting it in place would mix the neutral model with grid detail and lose the review history of the grid decisions.
- The parts that change are the ones every control shares: the core types, the virtualization rules, the change pipeline and the host adapters. Those move here.
- #79 keeps its text. Its header points here, and a note at the top of its §5 says which sections are superseded. Where this spec and #79 disagree, this spec wins.

## 3. Current state

| Area | Today (`main`) | Gap |
|---|---|---|
| Core | `KumikoAnnouncements` builds hint and announcement text from `KumikoStrings` (current cell, sort, edit, validation, menus, search, empty view, load more, pull to refresh, deleting, selection, column chooser). | No nodes, bounds, states or actions. Strings are grid strings. |
| MAUI | `KumikoDataGrid.Accessibility.cs`: `SemanticProperties.Description/Hint` on the ContentView; the proxy `Entry` is out of the tree; `SemanticScreenReader.Announce` with a 250 ms current-cell coalescing timer. | One element per control. |
| Uno | `KumikoDataGrid.Accessibility.cs`: `KumikoDataGridAutomationPeer` (`DataGrid` control type, name, help text, `RaiseNotificationEvent`); proxy `TextBox` is `AccessibilityView.Raw`. The peer is created only when assistive technology asks. | The peer has no children and no patterns. |
| Uno upstream | Uno's accessibility status page lists Narrator on Win32 Skia, VoiceOver on macOS Skia, ARIA on WebAssembly and Orca (AT-SPI2) on Linux X11 as supported, and TalkBack and VoiceOver on the Skia mobile targets as work in progress. #79 listed Linux as planned; that has changed. | Uno Skia iOS and Android still wait for upstream. |
| New hosts | None exist (WPF, WinUI, Avalonia, Blazor WebAssembly). | Each needs an adapter (§8.4). |
| New controls | None exist. | Each needs an element source (§10). |

## 4. Goals and non-goals

### 4.1 Goals

- One Core model that every control's element source fills and every host's adapter reads. No adapter knows a control type. No element source knows a platform.
- Roles and properties sufficient for: grid and tree grid (counts, indices, headers, level, position in set, set size, expanded), calendar and time-slot grid, chart with a text summary and a data-table alternative, tabs, panes and splitters.
- Virtualization holds with assistive technology on: cost is proportional to realized nodes, never to the data size.
- No cost when no assistive technology is running: no tree, no subscriptions, no per-frame work.
- The #79 grid goals (§3.1 and the WCAG table in §3.2 of #79) hold unchanged for the datagrid, and the same bar applies to every new control before it leaves experimental (research decision "Accessibility").

### 4.2 WCAG 2.2 criteria the neutral model must make possible

| Criterion | What the model provides |
|---|---|
| 1.1.1 Non-text Content | `Name` and `Description` on every node; the chart summary and data-table alternative (§7.6) |
| 1.3.1 Info and Relationships | Roles, header association, level, position in set, set size, row and column indices, and `Controls`, `LabeledBy` and `Alternative` relations |
| 1.3.2 Meaningful Sequence | Children are returned in reading order (§6.3) |
| 1.4.1 Use of Color | States and descriptions carry what color shows (critical task, selected point, busy slot); themes add non-color encodings (#435) |
| 2.1.1 Keyboard | Every action is reachable through `Perform`, which runs the same Core path as keyboard input |
| 2.4.3, 2.4.7, 2.4.11 Focus | One focus point per control (§6.6), scrolled clear of frozen and pinned bands |
| 2.5.7 Dragging Movements | `MoveBackward`, `MoveForward`, `Grow` and `Shrink` actions for every drag (column reorder and resize, appointment move and resize, task bar move and resize, splitter, pivot field move) |
| 4.1.2 Name, Role, Value | Role, name, value and states on every node |
| 4.1.3 Status Messages | `IKumikoSemanticSink.Announce` routes control announcements through the host (§6.7) |

### 4.3 Non-goals

- **Text-range navigation inside editors** (UIA Text pattern, `UITextInput` reading). Editors expose value only, as in #79 §3.4.
- **Uno Skia iOS and Android.** Upstream work; tracked by #79's U1 and unchanged here.
- **Audio graphs and sonification.** Apple's chart descriptor is an optional extra on Apple platforms (§8.2); no cross-platform sonification is planned.
- **Docking and Windows Forms**, which are out of the suite.
- **Specifying each control's full tree.** Each control milestone writes its element source against this model; §10 gives the worked examples they start from.

## 5. Prior art: Broadside's accessibility bridge

Broadside, the maintainer's MIT-licensed PDF library, has a framework-neutral accessible tree that its viewer shells map onto platform APIs. The research decisions name it as prior art. What it does, read from its source:

- **Neutral tree in the engine.** `AccessibilityBridge` (`src/Broadside.Viewer/AccessibilityBridge.cs`) owns a tree of `AccessibleNode`s (document, pages, then each page's content) with a role, name, value, level, table row, column, span and header cells, and page bounds. Its glossary entry says the shell's side is the "automation peer" and the bridge's side is the tree; the two names are kept apart.
- **An element-provider seam.** `IAccessibleElementProvider` lets the annotation, link and form layers add non-content elements (role, bounds, name, value, states, source object) without the bridge knowing them.
- **Struct change records.** `AccessibilityChange` is a struct with a kind (focus changed, children changed, bounds changed) and a node, raised through one observer delegate, so raising it allocates nothing. Its `FollowsViewer` flag marks a focus change caused by scrolling, which a shell does not turn into a platform focus move. This is #79's "don't steal focus" rule in a smaller form.
- **Virtualized by unit.** A page's children exist once the page is loaded; navigation loads the pages it walks through.
- **Virtual peers.** The WPF, WinUI, Avalonia and Uno shells expose the tree as automation peers with no UI element behind them: a root peer for the view and a `NodePeer : AutomationPeer` per node, cached per node and created on first use, with children in reading order, bounds from the bridge, `SetFocus` and bring-into-view routed back to the bridge. The Avalonia shell's peer documents that the same peers reach UI Automation, AT-SPI and the macOS accessibility API.
- **Other shells.** The MAUI shell lays transparent, input-transparent views over the page, one per readable node, built a few milliseconds at a time between frames. The Blazor shell renders an ARIA DOM with roles, levels, table indices and states.

What this spec takes, and where it differs:

| Broadside | This spec | Why it differs |
|---|---|---|
| `AccessibilityBridge` | `KumikoSemanticTree` (§6.1) | Same job: owns focus, change delivery and node lookup. |
| `IAccessibleElementProvider` | `IKumikoElementSource` (§6.2) | Here every node comes from a source, not only the non-content ones, because no control has a document model the tree can read. |
| `AccessibilityChange` struct, one observer | `KumikoSemanticsChange` struct, coalesced per flush (§6.5) | A grid changes far more often than a page; changes are merged before adapters see them. |
| `FollowsViewer` | `KumikoChangeOrigin` (§6.5) | Origin also distinguishes keyboard, pointer, assistive technology, programmatic and data changes, which #79 §8 needs. |
| `AccessibleNode` is a class per node, built per page | `KumikoSemanticId` and `KumikoSemanticNode` are structs, produced on demand (§6.3) | A page has hundreds of nodes; a grid has millions of cells. Nodes cannot be objects. |
| Virtual peers on WPF, WinUI, Avalonia, Uno | Virtual peers on the same four, plus MAUI Windows (§8) | Same approach. |
| MAUI overlay views | Native containers on MAUI (UIKit container, Android explore-by-touch, WinUI peers) (§8.2) | Overlay views cost a MAUI view per node and re-layout on every scroll. #79 keeps an overlay only as a fallback if a native container cannot be attached (#79 §17). |
| Blazor ARIA DOM | ARIA mirror shared by Blazor and Uno WebAssembly (§8.5) | Same approach, one implementation for both web hosts. |

No Broadside code is ported by this spec. If #456 or a host milestone ports any, it is recorded in `THIRD-PARTY-NOTICES.md` (#460).

## 6. Core model

Namespace: `KumikoUI.Core.Accessibility`. Every public type and member gets XML docs (#54) and the experimental attribute with the id #459 assigns. `PublicAPI.Unshipped.txt` takes the entries.

```mermaid
flowchart LR
    subgraph Controls[Element sources]
        G[Datagrid source]
        T[Tree grid source]
        C[Chart source]
        S[Scheduler source]
        P[Pivot source]
        N[Gantt source<br/>composite]
    end
    subgraph Core[KumikoUI.Core.Accessibility]
        Tree[KumikoSemanticTree<br/>handles · flush · throttle · focus]
    end
    G & T & C & S & P & N --> Tree
    Tree --> UIA[UIA peers<br/>WinUI shared · WPF]
    Tree --> AV[Avalonia peers]
    Tree --> IOS[UIKit container]
    Tree --> AND[Android explore-by-touch]
    Tree --> ARIA[ARIA mirror<br/>Blazor · Uno WebAssembly]
```

### 6.1 The tree

```csharp
public sealed class KumikoSemanticTree : IDisposable
{
    public KumikoSemanticTree(IKumikoElementSource source);  // attaches the source (§6.2)

    public IKumikoElementSource Source { get; }
    public KumikoSemanticId Root { get; }
    public KumikoSemanticId Focused { get; }                 // §6.6
    public int Version { get; }                              // bumps on every published Structure change

    public bool TryGetNode(in KumikoSemanticId id, out KumikoSemanticNode node);
    public void GetChildren(in KumikoSemanticId parent, List<KumikoSemanticId> buffer);   // realized only, reading order
    public bool TryGetCollection(in KumikoSemanticId container, out KumikoCollectionInfo info);
    public KumikoSemanticId GetItem(in KumikoSemanticId container, int row, int column);  // any index (§7)
    public void GetHeaders(in KumikoSemanticId item, KumikoHeaderAxis axis, List<KumikoSemanticId> buffer);
    public void GetCustomActions(in KumikoSemanticId id, List<KumikoCustomAction> buffer);
    public KumikoSemanticId HitTest(float x, float y);       // control-surface DIPs

    public bool Perform(in KumikoSemanticId id, KumikoSemanticActions action, in KumikoSemanticActionArgs args = default);

    public int GetHandle(in KumikoSemanticId id);            // stable int per realized id (#79 §5.3 rules)
    public bool TryGetId(int handle, out KumikoSemanticId id);

    public bool HasListeners { get; set; }                   // set by the adapter (§6.5)
    public void Flush();                                     // publish merged changes
    public event KumikoSemanticsChangedHandler? Changed;
    public event KumikoAnnouncementHandler? Announcement;    // §6.7
}
```

- The tree is created by the host adapter the first time the platform asks for accessibility, exactly as #79 §4 describes for the grid provider. Controls nobody inspects pay nothing.
- The tree owns what #79 put in the grid provider and is not grid-specific: the handle map (#79 §5.3, "Integer handles"), dirty flags and flushing (#79 §7), throttling, listener gating and focus origin rules (#79 §8).
- Everything else is a call through to the source. The tree adds no meaning of its own.
- UI thread only (CORE-05). `Flush` runs after the frame, never inside `Render` (#79 §12).

### 6.2 Element sources

```csharp
public interface IKumikoElementSource
{
    KumikoSemanticId Root { get; }
    KumikoSemanticId Focused { get; }                    // the control's single focus point (§6.6)
    IEqualityComparer<object>? KeyComparer { get; }      // null = default equality; the grid passes RowKeyComparer

    void Attach(IKumikoSemanticSink? sink);              // null detaches; the source subscribes to nothing while detached

    bool TryGetNode(in KumikoSemanticId id, out KumikoSemanticNode node);
    void GetChildren(in KumikoSemanticId parent, List<KumikoSemanticId> buffer);
    bool TryGetCollection(in KumikoSemanticId container, out KumikoCollectionInfo info);
    KumikoSemanticId GetItem(in KumikoSemanticId container, int row, int column);
    void GetHeaders(in KumikoSemanticId item, KumikoHeaderAxis axis, List<KumikoSemanticId> buffer);
    void GetCustomActions(in KumikoSemanticId id, List<KumikoCustomAction> buffer);
    KumikoSemanticId HitTest(float x, float y);
    bool Perform(in KumikoSemanticId id, KumikoSemanticActions action, in KumikoSemanticActionArgs args);
}

public interface IKumikoSemanticSink
{
    void Invalidate(in KumikoSemanticsChange change);    // sets dirty state; never publishes synchronously
    void Announce(string message, KumikoAnnouncementPriority priority);
}
```

- **Attach is the on switch.** A source subscribes to its control's events only after `Attach(sink)` with a non-null sink. Until then it does nothing, which keeps the "no assistive technology, no cost" rule without each control re-implementing it.
- **Sources never publish.** They call `Invalidate`, which only sets flags. The tree merges and publishes on `Flush` (§6.5).
- **Composite sources.** `KumikoCompositeElementSource` (Core, public) mounts child sources at nodes of a parent source and namespaces their ids through `KumikoSemanticId.Part` (§6.3). The Gantt source is a composite of the tree-grid source, a timeline source and a splitter node. A chart with its data table is a composite of the plot source and a grid source. Drawn components (editors, popups, the column chooser, menus) are small sources mounted by the control that owns them, which replaces #79's `IKumikoSemanticElement` interface with the same contract every control uses.
- **Shared kernel input paths.** Actions run the same Core paths as pointer and keyboard input (#79 §5.8). Each control milestone adds the internal entry points its `Perform` calls, as #79 does for `KumikoInputController`.

### 6.3 Identity, nodes and reading order

```csharp
public readonly struct KumikoSemanticId : IEquatable<KumikoSemanticId>
{
    public KumikoSemanticRole Role { get; }
    public byte Part { get; }       // composite part (§6.2); 0 for a simple source
    public object? Key { get; }     // row key, series, appointment, resource, task … compared with the source's KeyComparer
    public object? SubKey { get; }  // column, axis, field … compared by reference
    public long Index { get; }      // point index, occurrence start ticks, slot ordinal, day number, band index …
    public bool IsEmpty { get; }
}
```

Each control documents its id scheme (§10). The rules every scheme follows:

- **Ids survive view changes.** Sort, filter, regroup, expand, scroll, zoom and navigation to another date range keep the ids of nodes that still exist. This is #79 §5.3's row-key rule generalized: ids are keyed by data identity, never by position.
- **No boxing on the hot path.** Value keys go in `Index` (a date is `DateOnly.DayNumber`; an occurrence is its start in ticks under its appointment's `Key`). `Key` and `SubKey` hold references the control already has.
- **Handles** follow #79 §5.3: one `int` per realized id, never reused while the tree lives, released when the id leaves realization.

```csharp
public readonly struct KumikoSemanticNode
{
    public KumikoSemanticId Id { get; init; }
    public KumikoSemanticId Parent { get; init; }
    public KumikoSemanticRole Role { get; init; }
    public string? Name { get; init; }
    public string? Value { get; init; }
    public string? Description { get; init; }
    public string? RoleDescription { get; init; }   // localized, for roles a platform lacks (§7.6, §7.7)
    public KumikoRect Bounds { get; init; }         // control-surface DIPs, clipped to the visible pane
    public KumikoSemanticStates States { get; init; }
    public KumikoSemanticActions Actions { get; init; }

    // Table and set position (-1 or 0 when not applicable)
    public int RowIndex { get; init; }              // absolute, 0-based, within the nearest Grid/TreeGrid/Calendar
    public int ColumnIndex { get; init; }
    public int RowSpan { get; init; }
    public int ColumnSpan { get; init; }
    public int Level { get; init; }                 // 1-based tree level or heading level
    public int PositionInSet { get; init; }         // 1-based among siblings
    public int SetSize { get; init; }
    public int ItemCount { get; init; }             // e.g. items under a group header

    // Sort, range, orientation
    public KumikoSortDirection SortDirection { get; init; }
    public int SortOrder { get; init; }
    public KumikoSemanticRange Range { get; init; } // splitter position, spin value, progress, axis range
    public KumikoOrientation Orientation { get; init; }

    // Relations
    public KumikoSemanticId Controls { get; init; }     // tab -> tab panel, splitter -> primary pane
    public KumikoSemanticId LabeledBy { get; init; }    // tab panel -> tab, task bar -> task row
    public KumikoSemanticId Alternative { get; init; }  // chart plot -> its data table (§7.6)
}

public readonly record struct KumikoSemanticRange(double Minimum, double Maximum, double Value, double SmallChange);
```

- `init` properties let the struct grow by addition without breaking callers.
- Strings are references to strings the control already caches (#79 §5.5). An on-demand query for an unrealized node may allocate.
- **Reading order** is the order `GetChildren` returns: visual order, frozen panes first, then scrolling panes, then right-frozen panes (#79 §5.4); for right-to-left layouts (#80), the order follows the mirrored visual order.

### 6.4 Roles, states and actions

```csharp
public enum KumikoSemanticRole : byte
{
    // Structure
    Group, Pane, Toolbar, Text, Heading, Image, Dialog,
    // Simple controls
    Button, ToggleButton, CheckBox, RadioButton, TextBox, ComboBox, SpinButton,
    List, ListItem, Menu, MenuItem,
    // Tabs and panes
    TabList, Tab, TabPanel, Splitter,
    // Tables
    Grid, TreeGrid, Calendar, HeaderRow, Row, ColumnHeader, RowHeader, Cell,
    // Graphics (WAI-ARIA Graphics Module)
    GraphicsDocument, GraphicsObject, GraphicsSymbol,
}
```

New roles are appended only. #79's grid-only roles map onto these (§10.1): a group header row is a `Row` with `Level` and `Expanded`, a summary row is a `Row` with a `RoleDescription`, a group panel chip is a `Button`, an editor is `TextBox`, `ComboBox` or `SpinButton`, a popup is a `Dialog` or `Menu`.

`KumikoSemanticStates` keeps #79 §5.1's flags and adds `Focusable`, `Pressed`, `Required` and `Modal`. `KumikoSemanticActions` keeps #79's flags and adds:

- `Grow` and `Shrink`: column width, splitter position, appointment and task duration (non-drag alternatives, 2.5.7; answers #79 open question 11).
- `ShowMenu`: opens a node's context menu (row menu #331, column menu).
- Anything else a control needs is a custom action: `KumikoCustomAction(int Id, string Label)` from `GetCustomActions`, performed with `KumikoSemanticActions.Custom` and the id in `KumikoSemanticActionArgs.CustomId`. Labels come from the control's strings.

`KumikoSemanticActionArgs` carries `Text` (for `SetValue`), `Number` (for range `SetValue`), `CustomId` and `Origin`.

### 6.5 Change notifications

```csharp
[Flags]
public enum KumikoSemanticsChangeKind : ushort
{
    None = 0, Structure = 1, Bounds = 2, State = 4, Value = 8, Focus = 16, Selection = 32, Name = 64, Collection = 128
}

public enum KumikoChangeOrigin : byte { Data, Keyboard, Pointer, AssistiveTechnology, Programmatic, Viewport }

public readonly struct KumikoSemanticsChange
{
    public KumikoSemanticsChangeKind Kind { get; }
    public KumikoSemanticId Node { get; }       // empty = the whole control
    public int FirstIndex { get; }              // dirty item range in the node's collection, -1 when unknown
    public int LastIndex { get; }
    public KumikoChangeOrigin Origin { get; }
}

public delegate void KumikoSemanticsChangedHandler(KumikoSemanticTree sender, in KumikoSemanticsChange change);
```

- `Collection` is new: a container's counts changed (rows loaded, a subtree expanded, a series added). Adapters update `RowCount`, `aria-rowcount` and `CollectionInfo` from it.
- `Viewport` is new as an origin. It replaces Broadside's `FollowsViewer`: a focus or structure change caused by scrolling, zooming or date navigation. Adapters never move platform focus for it.
- The flush, throttle and listener rules are #79 §7, applied to every control by the tree:
  - `Focus`, `Selection`, `State`, `Value` and `Name` go out on the next flush, never delayed.
  - `Structure` and `Bounds` during continuous scroll, pan or zoom go out at most once per 100 ms, with a trailing publish when motion stops.
  - Nothing is published while `HasListeners` is false. Each adapter sets it from its platform's signal (#79 §7, "Nothing is sent while no listener exists"; §8 per host).
  - Scroll is polled at flush time, not subscribed (#79 §7).

### 6.6 Focus

- **One focus point per control.** `IKumikoElementSource.Focused` is the grid's current cell, the tree grid's current row or cell, the chart's current point, the scheduler's current slot or appointment, the Gantt's current task, or an open editor, popup or menu. `KumikoSemanticTree.Focused` returns it.
- The focused node is always realized, even when scrolled away (§7).
- The origin rules in #79 §8 apply to every control: keyboard and programmatic moves drive platform focus; assistive-technology moves do not echo back; the reading cursor never moves the control's focus; `Viewport` origin never moves platform focus.
- **Keyboard proxy.** The hidden text proxy is never a node (#79 §8 rule 1). Whether the control root owns keyboard focus outside text edits (#79 §8 rule 2) is decided once for all controls by #456's Windows spike and implemented in the host kit base controls (#451, #452), not per control.

### 6.7 Announcements

`KumikoAnnouncements` stays the place where status text is composed (#79 §10). Controls deliver it through `IKumikoSemanticSink.Announce(message, priority)`; the tree raises `Announcement`, and the adapter maps it to the platform channel the hosts use today (`SemanticScreenReader.Announce` on MAUI, `RaiseNotificationEvent` on WinUI and Uno peers, an ARIA live region on the web). The host kit base controls own that mapping, so a new control writes no announcement plumbing. While the tree is active, a control does not announce what the focused node already speaks (#79 §10).

New controls add their strings to their own strings type, not to `KumikoStrings`, so the frozen grid strings stay grid strings. Names proposed: `KumikoChartStrings`, `KumikoSchedulerStrings`, `KumikoGanttStrings`, `KumikoPivotStrings`; tree-grid strings extend `KumikoStrings` because the tree grid shares the grid's source (#434).

## 7. Containers, collections and virtualization

### 7.1 Collection info

```csharp
public readonly struct KumikoCollectionInfo
{
    public int RowCount { get; init; }              // total rows in the container, realized or not
    public int ColumnCount { get; init; }
    public int HeaderRowCount { get; init; }        // header rows counted in RowCount (absolute index space, #79 §5.4)
    public int HeaderColumnCount { get; init; }     // row-header columns counted in ColumnCount
    public bool IsHierarchical { get; init; }
    public KumikoSelectionKind Selection { get; init; }   // None, Single, Multiple
    public KumikoTableOrder Order { get; init; }          // RowMajor, ColumnMajor, Indeterminate
}
```

Every `Grid`, `TreeGrid`, `Calendar` and `List` container returns collection info. A `GraphicsDocument` for a chart returns it for its data points (rows = points, columns = series) so platforms that read collections can report "point 4 of 12".

### 7.2 Virtualization rules

1. **Only realized nodes exist in `GetChildren`.** A source realizes what is visible, plus the focused node and its ancestors, plus bands that are always on screen (headers, legends, axis titles).
2. **Counts are totals.** `KumikoCollectionInfo` always states the full row and column counts, never the realized counts. A count that is not known yet (load on demand, #104) is reported as the known count with `Busy` on the container, and a `Collection` change is raised when it grows.
3. **Indices are absolute.** `RowIndex` and `ColumnIndex` are positions in the full container, in the absolute index space of #79 §5.4 (header rows first). Tree-grid rows use their position in the flattened visible order; collapsed descendants have no index.
4. **Anything can be produced on demand.** `GetItem(container, row, column)` and `TryGetNode` work for any valid index or id, realized or not. Platforms that ask for an off-screen item get one with `Offscreen` set (UIA `IGridProvider.GetItem`, UIKit `accessibilityDataTableCellElementForRow:column:`).
5. **Ids outlive realization.** An unrealized node keeps its id; its handle is released and a new one is assigned if it returns (#79 §5.3).
6. **Bounds are clipped.** A node's bounds are clipped to its pane. A node whose clipped bounds are empty is `Offscreen` and is not realized, except the focused node (#79 §5.6).
7. **Cost is bounded by the viewport.** Realizing a viewport allocates nothing in steady state (#79 §12). Data size never appears in the cost.

### 7.3 Per-control realization

| Control | Container | Realized | Totals stated |
|---|---|---|---|
| Datagrid | `Grid` (or `TreeGrid` while grouping, §11 Q6) | visible rows × visible columns, header row, summary rows, focused cell | rows (all bands), visible columns |
| Tree grid | `TreeGrid` | visible rows × visible columns, focused row and its ancestors | rows in the flattened visible order; set size per sibling group |
| Chart | `GraphicsDocument` | title, summary, axes, legend items, series; points inside the plot area up to a cap (§10.3) plus the focused point | points per series; series count |
| Chart data table | `Grid` | as a datagrid | all points |
| Scheduler | `Calendar` (month) or `Grid` (day, week, timeline) | visible days or visible slots, appointments that intersect them, focused slot or appointment | days or slots in the visible range; appointments per slot through `ItemCount` |
| Pivot grid | `Grid` | visible cells, visible row and column header cells (stacked headers included) | all row and column members at the current expansion |
| Gantt | composite | task table as the tree grid; bars for realized task rows; the splitter | as the tree grid |

## 8. Host adapters

### 8.1 What every adapter does

Every adapter is a translation and nothing else:

1. **Create the tree lazily**, when the platform first asks (peer creation, container query, node-info request, mirror activation).
2. **Map roles, states and properties** with the table in §8.6. Unknown future roles fall back to `Group` with the node's `RoleDescription`.
3. **Convert geometry** from control-surface DIPs to platform coordinates in one helper per platform (#79 §11.2 `KumikoUiaGeometry` is the model).
4. **Map actions** to platform actions and back through `Perform` with `Origin = AssistiveTechnology`.
5. **Map changes** to platform events, after the tree's merge and throttle.
6. **Set `HasListeners`** from the platform's signal.
7. **Cache platform objects** per id while realized, with a bounded overflow for objects the platform still holds (#79 §6).
8. **Never call platform accessibility APIs inside the render pass** (#79 §12).

Each adapter lives in the host kit (#451, #452 for MAUI and Uno; each new host milestone for its own), owned by the base control, so one adapter serves every control on that host.

### 8.2 .NET MAUI

| Platform | Mechanism | Notes |
|---|---|---|
| Windows | WinUI automation peers from the shared source set `src/Shared/Accessibility/WinUI` (#79 §11.2), owned by the canvas through a handler subclass | Same source as Uno WinAppSDK and native WinUI (§8.4). Listener signal: `AutomationPeer.ListenerExists`. |
| iOS | `UIAccessibilityContainer` on the SkiaSharp platform view (#79 §11.3), with a container type chosen from the root role: data table for `Grid`, `TreeGrid` and `Calendar`; semantic group otherwise | Tree level, position in set and set size have no UIKit element property (**unverified**; confirmed or refuted in #456), so they are folded into `AccessibilityValue` with the control's strings ("level 2, 3 of 5, expanded"). Charts additionally publish Apple's chart descriptor (`AXChartDescriptor`) on the container element, from the same nodes. Listener signal: VoiceOver or Switch Control running, or a container query in the last 10 s. |
| Mac Catalyst | The iOS adapter | Verified with VoiceOver on macOS, as #79 §11.3. |
| Android | `ExploreByTouchHelper` attached to the SkiaSharp view (#79 §11.4) | `CollectionInfo` with `hierarchical` from `IsHierarchical`; `CollectionItemInfo` from indices; `RangeInfo` for `Splitter` and `SpinButton`; class names per §8.6; tree level, tab selection and graphics roles folded into `StateDescription` and `ContentDescription`. Listener signal: `AccessibilityManager.isEnabled`. |

### 8.3 Uno Platform

| Target | Mechanism | Notes |
|---|---|---|
| Windows App SDK | Shared WinUI peers | As MAUI Windows. |
| Skia desktop: Win32, macOS, Linux X11 | Shared WinUI peers through Uno's peer bridge | Uno lists Narrator, VoiceOver and Orca as supported. Uno's handling of virtual peers (peers with no `UIElement`) is verified per head in #456 and gaps are filed upstream (#79 §11.2, W2). Linux is added to #79's plan because Uno now lists it as supported. |
| WebAssembly | Uno's semantic DOM from the shared peers, or the KumikoUI ARIA mirror (§8.5) | Decided by #79's B0 spike inside #456. If the mirror is chosen, it is the same mirror Blazor uses. |
| Skia iOS and Android | Name, hint and announcements only | Upstream "work in progress"; #79 U1 tracks it. |

### 8.4 Hosts not yet built

Each host milestone has an "Accessibility adapter for the semantic tree" issue (milestone plan §2, "7 to 10"). This section is the contract those issues implement.

**WinUI (#440).** The shared WinUI peer source set compiles into the native WinUI host unchanged; the owner element is the host's base control. Nothing WinUI-specific is added. The native host is also where `IItemContainerProvider` and `IVirtualizedItemProvider` are available without `#if HAS_UNO` (#79 §11.2).

**WPF (#439).**

- WPF's peers live in `System.Windows.Automation.Peers` and its providers in `System.Windows.Automation.Provider`. The member shapes mirror WinUI's (`OnCreateAutomationPeer`, `GetChildrenCore`, `GetPattern`, `RaiseAutomationEvent`, `RaisePropertyChangedEvent`, `ListenerExists`), per Microsoft's WPF custom-control automation guide.
- Proposal: the peer logic is written once as a source set compiled into both the WinUI and WPF hosts, with per-project global aliases for the two namespaces and `#if` for the differences (WPF peers return `List<AutomationPeer>` and use `PatternInterface` values that differ in a few members). If the differences prove larger than the shared part, WPF gets its own copy, as Broadside's WPF and WinUI shells do (§11, new question N2).
- The owner is the host's base control, a `FrameworkElementAutomationPeer`; children are virtual `AutomationPeer`s.
- Listener signal: `AutomationPeer.ListenerExists`.

**Avalonia (#441).**

- Avalonia uses automation peers; a custom control overrides `OnCreateAutomationPeer`, and the root peer derives from `ControlAutomationPeer`. Avalonia maps peers to UI Automation on Windows, NSAccessibility on macOS and AT-SPI2 on Linux (listed as full support), to UIAccessibility on iOS and AccessibilityNodeInfo on Android (supported), and to ARIA in the browser (partial), per Avalonia's accessibility documentation.
- Children are virtual peers (`AutomationPeer` subclasses with no control), as Broadside's Avalonia shell does: `GetOrCreateChildrenCore`, `TrySetParent`, `GetBoundingRectangleCore`, `SetFocusCore`, `BringIntoViewCore`, `GetHeadingLevelCore`.
- Which provider interfaces Avalonia offers for grid and table navigation (grid, grid item, table, table item, level and set position) is **unverified**. #441 starts with a spike; where a pattern is missing, the information is folded into name and help text, and the gap is recorded in the support matrix.
- One adapter covers every Avalonia target; the browser target's partial ARIA support is recorded as a caveat, not replaced by the KumikoUI mirror unless the spike shows it is needed.

**Blazor WebAssembly (#442).**

- The KumikoUI ARIA mirror (§8.5) over the canvas. Blazor has no automation-peer layer, so the mirror is the whole adapter.
- Proposal: the mirror is driven by one JavaScript interop call per flush with a compact payload, as #79 §11.5 specifies, rather than by Blazor's render tree. Broadside's Blazor shell renders through the render tree, which suits a page of static nodes; a grid re-publishes on every scroll and needs the diffed payload (§11, new question N3).
- Focus: the mirror's container holds DOM focus outside text edits and forwards keys into Core; during a text edit, the hidden input holds focus, labeled by the edited cell (#79 §11.5).
- Listener signal: the mirror is active (first keyboard focus, or the app opts in).

### 8.5 The ARIA mirror (Blazor and Uno WebAssembly)

#79 §11.5 Option B, generalized:

- A transparent DOM subtree positioned over the canvas, `pointer-events: none`, not `display: none`.
- Element per realized node, `id="kumiko-{controlId}-{handle}"`, role and attributes from §8.6.
- Containers carry `aria-rowcount` and `aria-colcount` with totals; rows and cells carry `aria-rowindex` and `aria-colindex` (1-based) from the node indices; tree-grid rows carry `aria-level`, `aria-posinset`, `aria-setsize` and `aria-expanded`.
- Focus through `aria-activedescendant` on the container.
- Announcements through one polite and one assertive live region per control.
- One JavaScript module, embedded in the package each web host ships, shared by Blazor and Uno.

### 8.6 Role mapping

UIA control types come from Microsoft's control-type pages and Core-AAM; ARIA roles from WAI-ARIA 1.2 and the Graphics Module; graphics mappings from Graphics-AAM. iOS and Android have fewer roles, so several map to traits plus text.

| Role | UIA (WinUI, WPF, Avalonia on Windows) | ARIA | UIKit | Android class name |
|---|---|---|---|---|
| Group | Group | `group` | element, no trait | `ViewGroup` |
| Pane | Pane | `region` (labeled) | container | `ViewGroup` |
| Toolbar | ToolBar | `toolbar` | container | `ViewGroup` |
| Text | Text | (text node) | static text trait | `TextView` |
| Heading | Text, heading level | `heading` + `aria-level` | header trait | `TextView`, heading |
| Image | Image, help text for long description | `img` | image trait | `ImageView` |
| Dialog | Window (modal) | `dialog` | container, modal view | `ViewGroup`, pane title |
| Button | Button, Invoke | `button` | button trait | `Button` |
| ToggleButton | Button, Toggle | `button` + `aria-pressed` | button trait, selected | `ToggleButton` |
| CheckBox | CheckBox, Toggle | `checkbox` | button trait + value | `CheckBox` |
| RadioButton | RadioButton, SelectionItem | `radio` | button trait, selected | `RadioButton` |
| TextBox | Edit, Value | `textbox` | value | `EditText` |
| ComboBox | ComboBox, ExpandCollapse, Selection | `combobox` | button trait + value | `Spinner` |
| SpinButton | Spinner, RangeValue | `spinbutton` | adjustable trait | `NumberPicker`, `RangeInfo` |
| List / ListItem | List / ListItem, Selection / SelectionItem | `listbox`, `option` (selectable) or `list`, `listitem` | container / element | `ListView` / `TextView` with `CollectionItemInfo` |
| Menu / MenuItem | Menu / MenuItem, Invoke | `menu`, `menuitem` | container / button trait | `ViewGroup` / `Button` |
| TabList | Tab, Selection | `tablist` | container, tab bar trait | `TabWidget` |
| Tab | TabItem, SelectionItem | `tab` + `aria-selected`, `aria-controls` | button trait, selected | `TabWidget` child, selected |
| TabPanel | Pane | `tabpanel` + `aria-labelledby` | container | `ViewGroup` |
| Splitter | Thumb, RangeValue (or Transform) | `separator` (focusable) + `aria-valuenow/min/max`, `aria-controls`, `aria-orientation` | adjustable trait | `SeekBar`, `RangeInfo` |
| Grid | DataGrid, Grid, Table, Selection, Scroll | `grid` | data-table container | `GridView`, `CollectionInfo` |
| TreeGrid | DataGrid (hierarchical), Grid, Table, Selection, Scroll | `treegrid` | data-table container | `GridView`, hierarchical `CollectionInfo` |
| Calendar | Calendar, Grid, Table, Selection, Scroll | `grid` labeled by month and year | data-table container | `GridView`, `CollectionInfo` |
| HeaderRow | Header | `row` in the header row group | element | — (headers carry `heading`) |
| Row | DataItem, SelectionItem; ExpandCollapse, level, position in set, size of set when hierarchical | `row` (+ `aria-level`, `aria-posinset`, `aria-setsize`, `aria-expanded` in `treegrid`) | element | `CollectionItemInfo` |
| ColumnHeader / RowHeader | HeaderItem | `columnheader` / `rowheader` | header trait | heading, `CollectionItemInfo` |
| Cell | DataItem or Custom (#79 open question 2), GridItem, TableItem | `gridcell` | data-table cell | `TextView`, `CollectionItemInfo` |
| GraphicsDocument | Document (Graphics-AAM); Image when the chart has no navigable children | `graphics-document` + `aria-roledescription` | container (plus chart descriptor) | `ViewGroup`, `ContentDescription` |
| GraphicsObject | Group (Graphics-AAM) | `graphics-object` + `aria-roledescription` | element | `ViewGroup` |
| GraphicsSymbol | Image (Graphics-AAM) | `graphics-symbol` + `aria-roledescription` | image trait | `ImageView` |

`RoleDescription` maps to UIA `LocalizedControlType`, ARIA `aria-roledescription`, a suffix on UIKit's label, and Android's `roleDescription` extra. It is used only where the platform role is too generic ("chart", "data point", "appointment", "task bar", "summary row"), never to rename a role the platform already has.

## 9. The datagrid as the first element source

#79 is the datagrid's element source design, with these changes:

| #79 section | Status |
|---|---|
| §1, §3, §4 principles | Kept; the provider becomes `KumikoGridElementSource : IKumikoElementSource` and the tree is `KumikoSemanticTree`. |
| §5.1 types | Superseded by §6 here. `IKumikoSemanticsProvider` and `KumikoGridSemantics` are not added. |
| §5.2 tree shape | Kept, with roles mapped as in §10.1. |
| §5.3 identity | Kept for grid ids (`Key` = row key, `SubKey` = column, `Index` = band index); handle map moves into the tree. |
| §5.4 indexing, §5.5 names, §5.6 bounds, §5.7 states, §5.8 actions | Kept. Column resize gets `Grow`/`Shrink` (#79 open question 11). |
| §6 virtualization | Generalized in §7 here; the per-platform table stays valid for the grid. |
| §7 change notifications | Trigger table kept; flushing, throttling and listener gating move into the tree. |
| §8 focus parity | Kept; applies to every control (§6.6). |
| §9 editors, popups | Kept; `IKumikoSemanticElement` becomes "a mounted element source" (§6.2). |
| §10 announcements | Kept; delivery goes through the sink (§6.7). |
| §11 adapters | Superseded by §8 here; the WinUI, UIKit, Android and ARIA details remain the reference for #456. |
| §12 performance | Kept; applies to every source. |
| §13 public API | Superseded by §12 here. |
| §14 testing | Kept for the grid; §13 here adds the neutral tests. |
| §15 staged delivery | C1 to B1 become the sub-issues of #456; host steps for WPF, WinUI, Avalonia and Blazor move to #439 to #442. |
| §16 open questions | Answered or assigned in §11 here. |

## 10. Worked examples

Each example names the id scheme, shows a realized tree for a concrete state, and shows the ARIA output a reader can check against the mirror (other platforms follow §8.6). Node names in angle brackets are the role; text after the colon is the name, then the value.

### 10.1 Datagrid

**State.** 10,000 orders, 6 visible columns (Order, Customer, Date, Status, Total, Paid), sorted by Date descending, rows 120 to 139 visible, current cell Customer in row 125. No grouping, one bottom summary row.

**Ids.** `Grid`: empty key. `ColumnHeader`: `SubKey` = column. `Row`: `Key` = item. `Cell`: `Key` = item, `SubKey` = column. Summary row: `Row` with `Index` = band index.

**Mapping from #79 roles.** Grid → `Grid` (or `TreeGrid` while grouping); HeaderRow → `HeaderRow`; ColumnHeader → `ColumnHeader`; Row → `Row`; Cell → `Cell`; GroupHeaderRow → `Row` with `Level`, `PositionInSet`, `SetSize`, `ItemCount`, `Expanded`/`Collapsed`; GroupSummaryRow and TableSummaryRow → `Row` with `RoleDescription` "summary row"; SummaryCell → `Cell`; CellButton → `Button`; GroupPanel → `Toolbar`; GroupPanelChip → `Button`; Editor → `TextBox`, `ComboBox` or `SpinButton`; Popup → `Dialog`; PopupItem → `ListItem`.

```
<Grid>: Orders                         RowCount 10,002 (header + 10,000 + summary), ColumnCount 6, Selection Multiple
├── <HeaderRow>                        RowIndex 0
│   ├── <ColumnHeader>: Order          ColumnIndex 0, Sortable
│   ├── <ColumnHeader>: Date           ColumnIndex 2, SortDirection Descending, SortOrder 1
│   └── …                              (6 headers)
├── <Row>: 10431                       RowIndex 121 (view row 120)
│   └── <Cell>: , 10431 … <Cell>: , Shipped   ColumnIndex 0…5
├── …                                  (20 realized rows)
├── <Row>: 10436  Selected             RowIndex 126
│   └── <Cell>: , Ada Lopez  Current   ColumnIndex 1   ← Focused
└── <Row> summary row                  RowIndex 10,001
    └── <Cell>: Total, 1,204,330.50    ColumnIndex 4
```

```html
<div role="grid" aria-label="Orders" aria-rowcount="10002" aria-colcount="6"
     aria-multiselectable="true" aria-activedescendant="kumiko-g1-87" tabindex="0">
  <div role="row" aria-rowindex="1">
    <div role="columnheader" aria-colindex="3" aria-sort="descending">Date</div> …
  </div>
  <div role="row" aria-rowindex="127" aria-selected="true">
    <div role="gridcell" id="kumiko-g1-87" aria-colindex="2">Ada Lopez</div> …
  </div>
  <div role="row" aria-rowindex="10002" aria-roledescription="summary row">
    <div role="gridcell" aria-colindex="5" aria-label="Total">1,204,330.50</div>
  </div>
</div>
```

UIA: `IGridProvider.RowCount` = 10,000 (body rows, #79 §5.4); `GetItem(9000, 4)` returns an off-screen cell peer on demand.

### 10.2 Tree grid

**State.** A file tree. Root folders `src` (expanded) and `docs` (collapsed); `src` has 3 children, the second, `Core`, is expanded with 40 children. 1,200 rows in the flattened visible order; rows 0 to 24 visible; current row `Core`.

**Ids.** As the datagrid; `Key` = node item. The hierarchy comes from the hierarchical row source (#454).

```
<TreeGrid>: Files                       RowCount 1,201 (header + 1,200), ColumnCount 3, IsHierarchical
├── <HeaderRow> … <ColumnHeader>: Name, Size, Modified
├── <Row>: src    Level 1, PositionInSet 1, SetSize 2, Expanded     RowIndex 1
├── <Row>: App    Level 2, PositionInSet 1, SetSize 3, Collapsed    RowIndex 2
├── <Row>: Core   Level 2, PositionInSet 2, SetSize 3, Expanded, Current   RowIndex 3   ← Focused
├── <Row>: Accessibility  Level 3, PositionInSet 1, SetSize 40      RowIndex 4
└── …
```

- Actions on rows: `Expand`, `Collapse`, `Select`, `Focus`, `ScrollIntoView`; `MoveBackward`/`MoveForward` and a custom "Move to parent" action when drag-reorder is enabled (2.5.7).
- `docs` is at `RowIndex` 1,200 and is produced on demand; its 300 collapsed descendants have no index and no node.
- Expanding `App` raises `Collection` (row count grows) and `Structure` on the tree grid, and `State` on `App`.

```html
<div role="treegrid" aria-label="Files" aria-rowcount="1201" aria-colcount="3">
  <div role="row" aria-rowindex="4" aria-level="2" aria-posinset="2" aria-setsize="3" aria-expanded="true">
    <div role="gridcell" aria-colindex="1">Core</div> …
  </div>
</div>
```

UIA: `DataItem` rows with ExpandCollapse and the level, position-in-set and size-of-set properties, inside a `DataGrid` (research B.1). Android: hierarchical `CollectionInfo`; level and position folded into `StateDescription`.

### 10.3 Charts

**State.** A column chart "Revenue by month", 2 series (2025, 2026) × 12 months, value axis 0 to 500 (thousands). Point navigation is on; current point 2026 / March.

**Ids.** `GraphicsDocument`: empty key. Axis: `GraphicsObject` with `SubKey` = axis. Series: `GraphicsObject` with `Key` = series. Point: `GraphicsSymbol` with `Key` = series, `Index` = point index. Legend item: `ToggleButton` with `Key` = series. Data table: a mounted grid source in `Part` 1.

```
<GraphicsDocument "chart">: Revenue by month
│   Description: "Column chart, 2 series, January to December. 2026 is above 2025 in every month except February. Highest: 2026 December, 480."
├── <GraphicsObject "axis">: Month, categories January to December
├── <GraphicsObject "axis">: Revenue (thousands), Range 0–500
├── <Toolbar>: Legend
│   ├── <ToggleButton>: 2025  Pressed (visible)
│   └── <ToggleButton>: 2026  Pressed
├── <GraphicsObject "series">: 2026, 12 points     PositionInSet 2, SetSize 2
│   ├── <GraphicsSymbol "data point">: March, 312   PositionInSet 3, SetSize 12, Current  ← Focused
│   └── …
├── <GraphicsObject "series">: 2025, 12 points
└── <Button>: Show data table          Controls → the data table
<Grid> (Part 1): Revenue by month, data table        RowCount 13, ColumnCount 3; Alternative of the document
```

- **Text summary.** The document's `Description` is the short summary; the data table is the long alternative (W3C complex-images tutorial). The control computes the summary from the data with its strings; the app can replace it.
- **Data-table alternative.** A real `Grid` (rows = categories, columns = series) from a grid element source over the series data. It is reachable as `Alternative` of the document and through the "Show data table" button, which reveals it visually too. It is the primary representation on platforms where graphics roles read poorly.
- **Point cap.** Large series realize at most a fixed number of points per series in the plot (proposal: 500, decimated in screen order), always including the focused point; keyboard and assistive-technology navigation walks every point by index on demand, so nothing is unreachable. The data table virtualizes like a grid.
- **Without point navigation** (a static chart), the document has no navigable children and maps to the UIA Image control type with the summary as help text, as Microsoft's Image guidance describes for charts.
- **Apple platforms** also publish a chart descriptor built from the same series.

```html
<div role="graphics-document" aria-roledescription="chart" aria-label="Revenue by month"
     aria-describedby="kumiko-c1-s" aria-details="kumiko-c1-table">
  <div role="graphics-object" aria-roledescription="series" aria-label="2026, 12 points">
    <div role="graphics-symbol" aria-roledescription="data point" aria-label="March, 312"
         aria-posinset="3" aria-setsize="12" id="kumiko-c1-41"></div> …
  </div>
</div>
<div role="grid" id="kumiko-c1-table" aria-label="Revenue by month, data table" aria-rowcount="13" aria-colcount="3"> … </div>
```

### 10.4 Scheduler

**State.** Week view, Monday 7 December to Sunday 13 December 2026, 30-minute slots from 08:00 to 18:00 visible (slots 16 to 35 of 48), view switcher Day / Week / Month with Week selected. Two appointments on Tuesday: "Design review" 10:00–11:30 and "1:1" 10:30–11:00 (overlapping). Current: the "Design review" appointment.

**Ids.** View switcher: `TabList`, `Tab` with `Index` = view kind. Time grid: `Grid` with `Index` = range start day number. Day header: `ColumnHeader` with `Index` = day number. Time label: `RowHeader` with `Index` = slot ordinal. Slot: `Cell` with `Key` = resource (or null), `Index` = slot start ticks. Appointment: `Button` with `Key` = appointment, `Index` = occurrence start ticks. Month view: `Calendar` with `Cell` `Index` = day number.

```
<Group "scheduler">: Team calendar
├── <Toolbar>: <Button>: Today, <Button>: Previous week, <Button>: Next week, <Text>: December 7 – 13, 2026
├── <TabList>: View
│   ├── <Tab>: Day          Controls → view panel
│   ├── <Tab>: Week  Selected
│   └── <Tab>: Month
└── <TabPanel>: Week        LabeledBy → Week tab
    └── <Grid "schedule">: Week of December 7   RowCount 49 (header + 48 slots), ColumnCount 8 (time column + 7 days), HeaderColumnCount 1
        ├── <HeaderRow>: <ColumnHeader>: Tuesday, December 8 …
        ├── <Row> RowIndex 21
        │   ├── <RowHeader>: 10:00
        │   └── <Cell>: Tuesday 10:00, 2 appointments   ColumnIndex 2, ItemCount 2
        │       └── <Button "appointment">: Design review, 10:00 to 11:30   RowSpan 3, Selected, Current  ← Focused
        │           Description: "Overlaps 1 appointment. Busy. Room 4."
        └── <Row> RowIndex 22 … <Cell>: Tuesday 10:30 … <Button "appointment">: 1:1, 10:30 to 11:00
```

- An appointment is a child of the cell where it starts and states its span with `RowSpan` (or `ColumnSpan` for multi-day and timeline views). Overlaps are stated in its description, because geometry alone does not convey them.
- Actions on appointments: `Activate` (raises the edit-requested event), `Select`, `MoveBackward`/`MoveForward` (one slot earlier or later), `Grow`/`Shrink` (duration by one slot), custom actions "Move to next day" and "Move to previous day" (2.5.7). On slots: `Activate` creates an appointment through the same path as a tap.
- The month view is a `Calendar` with day cells, matching the UIA Calendar control type (data grid, header items for weekdays, day items) and the W3C date-picker grid keys.
- Recurring occurrences get one node per occurrence; the id's `Index` keeps an occurrence's identity stable when the range scrolls.

```html
<div role="tablist" aria-label="View">
  <div role="tab" aria-selected="true" aria-controls="kumiko-s1-panel">Week</div> …
</div>
<div role="tabpanel" id="kumiko-s1-panel" aria-label="Week">
  <div role="grid" aria-roledescription="schedule" aria-rowcount="49" aria-colcount="8">
    <div role="row" aria-rowindex="22">
      <div role="rowheader" aria-colindex="1">10:00</div>
      <div role="gridcell" aria-colindex="3">
        <div role="button" aria-roledescription="appointment" aria-describedby="…">Design review, 10:00 to 11:30</div>
      </div>
    </div>
  </div>
</div>
```

### 10.5 Pivot grid

**State.** Rows: Region > Country (Europe expanded, Americas collapsed); columns: Year > Quarter (2026 expanded); values: Sum of Sales. Grand totals on. The field list is open.

**Ids.** `Grid`: empty key. Row header cell: `RowHeader` with `Key` = row member path. Column header cell: `ColumnHeader` with `Key` = column member path. Value cell: `Cell` with `Key` = row member path, `SubKey` = column member path. Field list: a mounted list source in `Part` 1; field: `ListItem` with `Key` = field.

```
<Grid "pivot table">: Sales by region and year   RowCount 9 (2 header rows + 7), ColumnCount 7 (2 row-header columns + 5)
│                                                HeaderRowCount 2, HeaderColumnCount 2, Order Indeterminate
├── <HeaderRow> RowIndex 0: <ColumnHeader>: 2026  ColumnSpan 4, Expanded … <ColumnHeader>: Grand total  RowSpan 2
├── <HeaderRow> RowIndex 1: <ColumnHeader>: Q1 … Q4
├── <Row> RowIndex 2
│   ├── <RowHeader>: Europe   Level 1, Expanded, RowSpan 3
│   ├── <RowHeader>: France   Level 2
│   └── <Cell>: , 1,240       ColumnIndex 2   headers: Europe, France, 2026, Q1
├── <Row> RowIndex 5: <RowHeader>: Europe total … 
├── <Row> RowIndex 6: <RowHeader>: Americas  Level 1, Collapsed
└── <Row> RowIndex 8: <RowHeader>: Grand total …
<List> (Part 1): Fields
├── <ListItem>: Region, in Rows, position 1    actions: MoveBackward, MoveForward, custom "Move to Columns", "Move to Values", "Remove"
└── …
```

- `GetHeaders(cell, Row)` returns every row header for a value cell (Europe, France) and `GetHeaders(cell, Column)` every column header (2026, Q1), which UIA's TableItem pattern exposes for cells with several headers. Spanned header cells report their anchor row and column (UIA GridItem).
- Expandable headers carry `Expanded`/`Collapsed` and `Expand`/`Collapse` actions. Expanding raises `Collection` and `Structure`.
- The field list's move actions are the non-drag alternative to dragging fields between areas (2.5.7).

```html
<div role="grid" aria-roledescription="pivot table" aria-rowcount="9" aria-colcount="7">
  <div role="row" aria-rowindex="1">
    <div role="columnheader" aria-colindex="3" aria-colspan="4" aria-expanded="true">2026</div> …
  </div>
  <div role="row" aria-rowindex="3">
    <div role="rowheader" aria-colindex="1" aria-rowspan="3" aria-expanded="true">Europe</div>
    <div role="rowheader" aria-colindex="2">France</div>
    <div role="gridcell" aria-colindex="3">1,240</div> …
  </div>
</div>
```

### 10.6 Gantt

**State.** 300 tasks in a tree; rows 0 to 19 visible; the task table on the left, the timeline on the right, a vertical splitter at 40%. Current task "Build kernel" (summary task "Foundations", 2 of 6), 40% complete, critical, depends on "Write spec" (finish to start).

**Ids.** Composite source: `Part` 0 is the tree-grid task table (ids as §10.2), `Part` 1 the timeline (bar: `GraphicsObject` with `Key` = task; link: `GraphicsSymbol` with `Key` = predecessor, `SubKey` = successor), `Part` 2 the splitter (`Splitter`, empty key).

```
<Group "Gantt chart">: Project plan
├── <Pane>: Tasks
│   └── <TreeGrid>: Tasks         RowCount 301, ColumnCount 4 (Name, Start, Finish, Complete)
│       └── <Row>: Build kernel   Level 2, PositionInSet 2, SetSize 6, Current  ← Focused
│           └── <Cell>: , Build kernel … <Cell>: , 40%
├── <Splitter>: Resize panes      Orientation Vertical, Range 0–100, Value 40, Controls → Tasks pane
└── <Pane>: Timeline
    └── <GraphicsDocument "timeline">: December 2026 to March 2027, weekly
        ├── <GraphicsObject "task bar">: Build kernel   LabeledBy → task row
        │   Description: "December 14 to January 8, 40% complete, critical. Depends on Write spec, finish to start."
        │   actions: MoveBackward, MoveForward (one time-scale unit), Grow, Shrink, SetValue (percent complete),
        │            custom "Go to predecessor", "Go to successor"
        └── …                     (bars for realized rows only)
```

- **The task table is the primary structure.** Reading and navigation go through the tree grid. The timeline adds the bars for the same realized rows, each labeled by its row, so a reader who moves into the timeline hears the same task.
- **Dependencies** are stated in the bar's description and reachable through the custom actions; link symbols exist only when focused through those actions, so they never flood the tree.
- **Critical path and progress** are stated as text, not only color (1.4.1).
- **The splitter** follows the W3C window-splitter pattern: focusable separator with value, minimum and maximum, controlling the primary pane, with `Grow`/`Shrink` and `SetValue` as actions. On phones the Gantt shows one pane at a time (milestone plan); the hidden pane's nodes are not realized and a `TabList` switches panes.
- **Shared vertical scroll.** Both panes realize the same rows, so a row and its bar enter and leave the tree together.

```html
<div role="group" aria-roledescription="Gantt chart" aria-label="Project plan">
  <div role="region" aria-label="Tasks" id="kumiko-n1-tasks"><div role="treegrid" aria-rowcount="301" aria-colcount="4"> … </div></div>
  <div role="separator" tabindex="-1" aria-orientation="vertical" aria-valuenow="40" aria-valuemin="0"
       aria-valuemax="100" aria-controls="kumiko-n1-tasks" aria-label="Resize panes"></div>
  <div role="region" aria-label="Timeline">
    <div role="graphics-document" aria-roledescription="timeline">
      <div role="graphics-object" aria-roledescription="task bar" aria-labelledby="kumiko-n1-row12" aria-describedby="…"></div>
    </div>
  </div>
</div>
```

## 11. Open questions

### 11.1 Questions from #79

| # | #79 question | Status | Answer or owner |
|---|---|---|---|
| 1 | Row names | **Answered** | The row's name is the text of the row-header column when one is designated (Q7), otherwise the first visible column. No selector delegate in the first release; one can be added later without breaking anything. |
| 2 | UIA cell control type: `Custom` with a localized "cell" type, or `DataItem` | **Deferred** | Owner: #456 (Windows spike, #79 W0). Evidence for the spike: Core-AAM maps `gridcell` to `DataItem` with localized type "item". |
| 3 | The reading cursor never moves the current cell | **Answered** | Yes, for every control (§6.6). #456's screen-reader walkthroughs confirm it with users before the Windows adapter closes. |
| 4 | Focus ownership outside text edits (grid vs proxy) | **Deferred** | Owner: #456 (Windows spike), implemented in the host kit base controls #451 and #452 so every control gets the same answer. |
| 5 | `ISelectionProvider.GetSelection` after Select All on 1,000,000 rows | **Answered** | Return at most the first 1,000 selected items in view order, produced on demand, and state the total in the container's item status ("1,000,000 rows selected"). The same cap applies to every control's selection. |
| 6 | Grouping as `treegrid` with levels, or a flat `grid` | **Answered** | `TreeGrid` while grouping is active, with group header rows carrying `Level`, `PositionInSet`, `SetSize` and `Expanded`; hierarchical `CollectionInfo` on Android. This matches the tree grid control, so both grids read alike. |
| 7 | A designatable row-header column | **Partly answered** | The model has a `RowHeader` role (the pivot grid and the scheduler need it). Adding `KumikoColumn.IsRowHeader` to the datagrid is a public API decision. Owner: maintainer. |
| 8 | iOS data table row 0: header in the row range or only through header elements | **Deferred** | Owner: #456 (iOS adapter step, #79 I1). |
| 9 | Link MAUI's iOS and Android adapters into `KumikoUI.Uno` for non-Skia mobile heads | **Answered** | No. Uno's mobile heads wait for upstream Skia accessibility (#79 U1). Revisit only if the Uno host gains a native-renderer mobile head. |
| 10 | Public or internal surface | **Answered** | Public, because new control assemblies (`KumikoUI.Charts`, `KumikoUI.Scheduling`, `KumikoUI.Gantt`) must implement element sources without `InternalsVisibleTo` (research D.3). Every type is marked experimental under `KUMIKOEXP001` (#459) and graduates with the first control that leaves experimental; the shipped API is not touched. |
| 11 | Non-drag column resize | **Answered** | Yes: `Grow` and `Shrink` actions on resizable column headers (one step = the keyboard resize step), with labels from `KumikoStrings`. The same actions serve splitters, appointments and task bars. |

### 11.2 New questions

| # | Question | Owner |
|---|---|---|
| N1 | ~~The accessibility diagnostic id, and whether members added to shipped types (`KumikoColumn`, `KumikoStrings`) are marked too~~ **Answered by #459:** `KUMIKOEXP001` (kernel and host kit), and members a family adds to a shipped type carry the attribute too | #459 |
| N2 | One UIA peer source set for WinUI and WPF with namespace aliases, or two copies | #439 (WPF host comes first) |
| N3 | Blazor mirror driven by interop payloads or by the render tree | #442 |
| N4 | Avalonia provider coverage for grid, table, level and set position | #441 (spike) |
| N5 | UIKit exposure of tree level, position in set and set size (folded into value text, or a platform property if one exists) | #456 |
| N6 | Chart point cap value, and whether the default chart representation on each platform is the graphics tree or the data table first | #435 |
| N7 | Appointment role: `Button` with role description inside a slot cell, or a different structure (for example a list of appointments per day) after screen-reader testing | #436 |
| N8 | Whether Gantt dependency links ever become navigable nodes beyond the custom actions | #438 |
| N9 | Pivot `KumikoTableOrder` for compact layout (row-major or indeterminate) | #437 |

## 12. Public API additions (proposal)

All new, all experimental, all in `PublicAPI.Unshipped.txt`:

| Area | Types and members |
|---|---|
| `KumikoUI.Core.Accessibility` | `KumikoSemanticTree`, `IKumikoElementSource`, `IKumikoSemanticSink`, `KumikoCompositeElementSource`, `KumikoSemanticId`, `KumikoSemanticNode`, `KumikoSemanticRange`, `KumikoSemanticRole`, `KumikoSemanticStates`, `KumikoSemanticActions`, `KumikoSemanticActionArgs`, `KumikoCustomAction`, `KumikoCollectionInfo`, `KumikoSelectionKind`, `KumikoTableOrder`, `KumikoHeaderAxis`, `KumikoOrientation`, `KumikoSemanticsChange`, `KumikoSemanticsChangeKind`, `KumikoChangeOrigin`, `KumikoSemanticsChangedHandler`, `KumikoAnnouncementHandler`, `KumikoAnnouncementPriority` |
| Datagrid (Core) | `KumikoGridElementSource`; #79 §13's additions to existing types (`KumikoColumn.AccessibleName`, `ICellRenderer.GetAccessibleText` as a default interface method, `KumikoStrings` members, `PopupManager.PopupOpened`), all additive |
| Hosts | `AccessibilityTreeMode` (`Auto`, `Off`) and a read-only `SemanticTree` on each host's base control, inherited by every control |
| New controls | Each control's element source and strings type, in its own package, added by its milestone |

Not added: #79's `IKumikoSemanticsProvider`, `KumikoGridSemantics`, `IKumikoSemanticElement` and `KumikoEditorKind` (replaced by roles).

## 13. Testing

- **Neutral tests** (`tests/KumikoUI.Core.Tests`, in #456): a fake element source drives the tree through every rule here: handle stability and release, change merging and origin, throttling during continuous motion, no publish without listeners, `Collection` changes, composite id namespacing, focus always realized, the zero-allocation steady state.
- **Tree dumps.** #79's `KumikoSemanticsTreeDump` becomes a neutral dump over any tree, so every control milestone adds snapshot tests for its worked example in §10 without new tooling.
- **Adapter conformance.** Each adapter runs one shared scenario set against the fake source on its host: role mapping (§8.6), counts and indices, focus parity, actions, events. A new host is not done until the set passes.
- **Per control.** Each control milestone adds its source tests and its manual screen-reader checklist rows to `docs/ACCESSIBILITY.md` (#79 §14.3).

## 14. Delivery

| Step | Where |
|---|---|
| This spec reviewed and merged | #455 |
| Core tree, neutral tests, grid element source, MAUI and Uno adapters (the #79 C1 to B1 steps) | #456, split into sub-issues when it starts |
| Tree grid source | #434 complete tier |
| Chart source with summary and data table | #435 MVP (the data-table alternative is an MVP exit criterion) |
| Scheduler source | #436 complete tier |
| Pivot source | #437 complete tier |
| Gantt composite source | #438 complete tier |
| WPF, WinUI, Avalonia, Blazor adapters | #439, #440, #441, #442 |

A control leaves experimental only when its element source is implemented and its checklist rows are signed off on every host it ships on (research decision "Accessibility", #459).

## 15. Risks

| Risk | Impact | Mitigation |
|---|---|---|
| The neutral model misses something a later control needs | API churn after the first control graduates | Experimental until a control graduates; roles, states, actions and node properties grow by addition; custom actions cover one-off needs |
| Graphics roles are poorly supported by some screen readers | Charts and Gantt timelines hard to read | Data-table alternative for charts; task table as the primary Gantt structure; per-reader checklists |
| Avalonia lacks grid and table providers | Grid structure not exposed on Avalonia | #441 spike first; fold into text; record in the support matrix |
| One adapter per host becomes a bottleneck as controls grow | Slow control milestones | Adapters map roles generically and never know control types; a new control needs no adapter change unless it adds a role |
| Composite sources complicate focus across parts | Focus lost between Gantt panes | One focus point per control (§6.6); composite helper routes focus; covered by neutral tests |

## 16. References

- Repository: [#79 spec](79-accessibility-tree.md); [research notes](../research/control-suite-expansion.md) B.1 to B.6, C.6, D.3; [milestone plan](../suite/milestone-plan.md); `src/KumikoUI.Maui/KumikoDataGrid.Accessibility.cs`; `src/KumikoUI.Uno/KumikoDataGrid.Accessibility.cs`; `src/KumikoUI.Core/Models/KumikoAnnouncements.cs`.
- Prior art: Broadside `src/Broadside.Viewer/AccessibilityBridge.cs`, `AccessibleNode.cs`, `IAccessibleElementProvider.cs`, `AccessibilityChange.cs`, and the `PdfViewAutomationPeer` of its WPF, WinUI, Avalonia and Uno viewers.
- W3C:
  - [WAI-ARIA 1.2](https://www.w3.org/TR/wai-aria-1.2/) ([row](https://www.w3.org/TR/wai-aria-1.2/#row), [treegrid](https://www.w3.org/TR/wai-aria-1.2/#treegrid));
  - [Core Accessibility API Mappings 1.2](https://www.w3.org/TR/core-aam-1.2/);
  - [WAI-ARIA Graphics Module](https://www.w3.org/TR/graphics-aria-1.0/) and [Graphics Accessibility API Mappings](https://www.w3.org/TR/graphics-aam-1.0/);
  - APG: [grid](https://www.w3.org/WAI/ARIA/apg/patterns/grid/), [treegrid](https://www.w3.org/WAI/ARIA/apg/patterns/treegrid/), [tabs](https://www.w3.org/WAI/ARIA/apg/patterns/tabs/), [window splitter](https://www.w3.org/WAI/ARIA/apg/patterns/windowsplitter/), [date picker dialog](https://www.w3.org/WAI/ARIA/apg/patterns/dialog-modal/examples/datepicker-dialog/);
  - [complex images tutorial](https://www.w3.org/WAI/tutorials/images/complex/); [WCAG 2.2](https://www.w3.org/TR/WCAG22/), [Understanding 2.5.7](https://www.w3.org/WAI/WCAG22/Understanding/dragging-movements.html).
- Microsoft Learn:
  - UI Automation: [Grid](https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-implementinggrid), [GridItem](https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-implementinggriditem), [Table](https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-implementingtable), [TableItem](https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-implementingtableitem) patterns; [DataGrid](https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-supportdatagridcontroltype), [DataItem](https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-supportdataitemcontroltype), [Calendar](https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-supportcalendarcontroltype), [Image](https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-supportimagecontroltype), [Tab](https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-supporttabcontroltype), [TabItem](https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-supporttabitemcontroltype), [Thumb](https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-supportthumbcontroltype) control types; [automation element properties](https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-automation-element-propids);
  - [WinUI custom automation peers](https://learn.microsoft.com/en-us/windows/apps/design/accessibility/custom-automation-peers); [WPF UI Automation of a custom control](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/controls/ui-automation-of-a-wpf-custom-control).
- Apple: [accessibility for custom containers](https://developer.apple.com/library/archive/documentation/UserExperience/Conceptual/iPhoneAccessibility/Making_Application_Accessible/Making_Application_Accessible.html); [UIAccessibilityContainerDataTable](https://developer.apple.com/documentation/uikit/uiaccessibilitycontainerdatatable); [AXChartDescriptor](https://developer.apple.com/documentation/accessibility/axchartdescriptor); [audio graphs](https://developer.apple.com/documentation/accessibility/audio-graphs).
- Android: [ExploreByTouchHelper](https://developer.android.com/reference/androidx/customview/widget/ExploreByTouchHelper); [AccessibilityNodeInfo.CollectionInfo](https://developer.android.com/reference/android/view/accessibility/AccessibilityNodeInfo.CollectionInfo).
- Avalonia: [accessibility](https://docs.avaloniaui.net/docs/app-development/accessibility).
- Uno Platform: [automation peers](https://platform.uno/docs/articles/features/accessibility/automation-peers.html); [accessibility status](https://platform.uno/docs/articles/features/accessibility/index.html).
