# Architecture Overview

This document describes the architecture of KumikoUI DataGrid (the canvas-drawn DataGrid for .NET MAUI and the Uno Platform, rendered with SkiaSharp) for contributors and maintainers. It describes the code as it is: when it and the code differ, the code wins, and `dotnet run --project eng/DocsIdentifiers -c Release` fails on a type, member or file this document names that no longer exists. For the frame itself see [RENDERING.md](RENDERING.md); for input timings see [INTERACTION.md](INTERACTION.md); for text input and input methods see [TEXT-INPUT.md](TEXT-INPUT.md); for using the Uno host see the [Uno user guide](uno/README.md).

## Project Structure

```
KumikoUI/
├── src/
│   ├── KumikoUI.Core/            # Platform-independent engine (net10.0), no UI framework or SkiaSharp
│   │   ├── KumikoRenderer.cs     #   The frame: RenderFrame and its passes
│   │   ├── Components/           #   Drawn UI controls (editors, popups), focus and popup managers, event args
│   │   ├── Accessibility/        #   The accessibility tree: the control-neutral model and the grid's elements
│   │   ├── Data/                 #   Property accessors: registry, reflection factory, [KumikoGridItem] attribute, value converter
│   │   ├── Editing/              #   Cell editing: EditSession, CellEditorFactory, EditorDescriptors, validation
│   │   ├── Export/               #   Format-neutral export (snapshot, options, exporting cell), CSV, the print service contract
│   │   ├── Hierarchy/            #   KumikoHierarchySource and its binding: the rows of the tree grid
│   │   ├── Input/                #   KumikoInputController, KumikoHitTester, InteractionGeometry, scrolling physics, key and pointer types
│   │   ├── Kernel/               #   The control engine contract (IKumikoControlEngine, IKumikoEngineHost) and the grid engine
│   │   ├── Layout/               #   Column widths and visible ranges, frozen panes, sticky group headers, keyboard avoidance
│   │   ├── Models/               #   KumikoSource, columns, styles and themes, selection, scroll state, summaries, layout state
│   │   ├── Rendering/            #   IDrawingContext, cell renderers, PaintCache, text layout, value types, icons
│   │   └── buildTransitive/      #   MSBuild targets that deliver the source generator as an analyzer
│   ├── KumikoUI.SkiaSharp/       # SkiaSharp backend (net10.0): SkiaDrawingContext, SkiaResourceCache, fonts, images
│   │   └── Export/               #   PDF and PNG image export
│   ├── KumikoUI.Export.Excel/    # Excel (.xlsx) export (net10.0), depends only on Core
│   ├── KumikoUI.Data/            # DataTable and DataView rows (net10.0), depends only on Core
│   ├── KumikoUI.Maui/            # .NET MAUI host (net10.0-ios / -android / -maccatalyst, and -windows10.0.19041.0 on Windows)
│   │   ├── Accessibility/        #   TalkBack and VoiceOver adapters of the accessibility tree
│   │   ├── Hosting/              #   The host kit's base control (KumikoControlHost) and KumikoDrawnView
│   │   ├── Input/                #   Windows key and text-services helpers
│   │   ├── Rendering/            #   Surfaces (SKGLView / SKCanvasView), frame scheduler and clock, caret blink
│   │   └── KumikoDataGrid.*.cs   #   The control, one partial file per concern, plus the per-platform text input
│   ├── KumikoUI.Uno/             # Uno Platform host (net10.0, -desktop, -browserwasm, -ios, -android, and -windows10.0.26100 on Windows)
│   │   ├── Hosting/              #   The host kit's base control (KumikoControlHost) and KumikoDrawnView
│   │   ├── Input/                #   Pointer, gesture and key mapping, text-input adapter and proxy
│   │   ├── Printing/             #   The WebAssembly print service
│   │   ├── Rendering/            #   Surfaces (SKCanvasElement / SKXamlCanvas), frame scheduler, caret blink
│   │   └── KumikoDataGrid.*.cs   #   The control, one partial file per concern
│   ├── KumikoUI.Hosting/         # Platform-free host pieces compiled into every host (not a package): frame scheduler, caret blink, tap and long-press tracking, multi-pointer input, system accessibility settings
│   ├── Shared/                   # Platform code compiled into both hosts (not a package): WinUI automation peers, print services
│   └── KumikoUI.SourceGenerators/ # [KumikoGridItem] incremental generator (netstandard2.0), packed inside KumikoUI.Core
├── samples/
│   ├── SampleApp.Maui/           # Demo application, MAUI
│   ├── SampleApp.Uno/            # Demo application, Uno (desktop, WebAssembly, iOS, Android, Windows)
│   └── Shared/                   # Fonts, images and data both samples use
├── tests/
│   ├── KumikoUI.Core.Tests/            # Core engine and rendering through recording contexts
│   ├── KumikoUI.SkiaSharp.Tests/       # SkiaDrawingContext on a real surface, goldens, emoji, allocations, PDF and image export
│   ├── KumikoUI.Export.Excel.Tests/    # The .xlsx writer
│   ├── KumikoUI.Data.Tests/            # DataTable and DataView rows
│   ├── KumikoUI.Maui.Tests/            # Platform-independent MAUI host logic
│   ├── KumikoUI.Uno.Tests/             # Platform-independent Uno host logic (Uno.Sdk, desktop head)
│   ├── KumikoUI.SourceGenerators.Tests/ # The generator, with Roslyn
│   ├── Shared/                         # Host kit tests each host's test project compiles
│   └── KumikoUI.Docs.Snippets.Maui / .Uno / .Shared  # Compiled README snippets (generated by eng/DocsSnippets)
├── eng/                          # Build tools: TypeNameCheck, DocsSnippets, DocsIdentifiers; devflow (MAUI device checks); coverage ratchet
├── bench/                        # BenchmarkDotNet benchmarks
└── docs/                         # This documentation
```

## Dependency Graph

```
KumikoUI.Core (net10.0, no external dependencies)
       ↑
KumikoUI.SkiaSharp (net10.0 → SkiaSharp, SkiaSharp.HarfBuzz)
       ↑                              ↑
KumikoUI.Maui                    KumikoUI.Uno
(net10.0-ios/-android/           (net10.0-desktop/-browserwasm/-ios/-android/
 -maccatalyst/-windows →          -windows → Uno.WinUI + SkiaSharp.Views for Uno)
 MAUI + SkiaSharp.Views.Maui.Controls)

KumikoUI.SourceGenerators (netstandard2.0, Roslyn) ── analyzer inside the KumikoUI.Core package

KumikoUI.Export.Excel, KumikoUI.Data (net10.0 → KumikoUI.Core only)
```

Six packages ship: `KumikoUI.Core` (with the generator), `KumikoUI.SkiaSharp`, `KumikoUI.Maui`, `KumikoUI.Uno`, and the optional `KumikoUI.Export.Excel` and `KumikoUI.Data` (since 1.1.0-preview.1), all at one version. The two hosts never reference each other.

**KumikoUI.Core** has no dependency on any rendering or UI framework. All rendering operations go through the `IDrawingContext` abstraction, making the core portable to any backend (SkiaSharp, Direct2D, CoreGraphics, HTML Canvas, etc.).

## Key Classes

### Core Infrastructure

| Class | Responsibility |
|-------|---------------|
| `KumikoRenderer` | Orchestrates the frame: layout, the pane passes, overlays, editor and popups (`RenderFrame`) |
| `KumikoSource` | Data management: filtering, sorting, grouping, summaries, change observation, display-text cache |
| `KumikoLayoutEngine` | Column width computation (Auto/Star/Fixed, header fit), visible row and column ranges |
| `KumikoGridGeometry` | The fixed bands above the rows (grouping panel, header bands, column headers, filter row, top summaries), computed in one place for the renderer, the hit tester, the input controller, the scroller and the popups; also the height pinned below the rows (bottom summaries and the filter panel) |
| `FrozenPanes`, `PinnedGroupHeaders`, `KumikoScroller` | Which frozen columns stay pinned, sticky group headers, scroll-to-row and column offsets |
| `KumikoRowLayout` (internal) | Where every row is vertically, owned by the `KumikoSource` (`RowLayout`): row top, row height, the row at a y, the total and frozen heights. The renderer, hit tester, input controller, row drag geometry, sticky headers and `KumikoScroller` all ask it, so they agree with variable row heights (#320) |
| `KumikoHitTester` | Resolves pointer coordinates to a `HitRegion`, with the geometry the renderer drew |
| `InteractionGeometry`, `RenderedHitRegions` | Hit and draw sizes both sides share; the regions a frame measured (grouping chips) |
| `PaintCache` | The `KumikoPaint` objects the grid draws with, rebuilt from `KumikoStyle` only when the style changes |
| `ScrollState` | Scroll offsets, viewport and content size, `BottomInset` for the on-screen keyboard |

### Input & Selection

| Class | Responsibility |
|-------|---------------|
| `KumikoInputController` | Routes pointer and keyboard events to selection, editing, sorting, resizing, reordering, drag and popups; raises `NeedsRedraw`, `CursorChanged`, `HapticFeedbackRequested` |
| `KumikoSelectionModel` | Item-based row selection or ranges of cells (`KumikoSelectionUnit`), current cell, Single/Multiple/Extended modes, navigation. Cells are stored as a short list of `KumikoCellRange` rectangles, resolved on demand into disjoint row bands (`CellSelectionState`) and moved with their items when the view changes; nothing is stored per cell |
| `DrawnFocusManager` | Single-component focus model with Tab cycling (public since #445) |
| `PopupManager` | Popup lifecycle, z-order, input priority routing (public since #445) |
| `InertialScroller`, `ScrollSettings` | Physics-based scroll deceleration, normalized by frame time; momentum presets |
| `InteractionAnimations`, `InteractionFeedback` (internal) | Hover and pressed state, row and column pick-up, drop and group-slide transitions |
| `ITextInputSession` | What a text editor offers a host's native text-input object (see TEXT-INPUT.md) |

### Editing

| Class | Responsibility |
|-------|---------------|
| `EditSession` | Cell edit lifecycle: begin, validate, commit, cancel; places and draws the editor |
| `CellEditorFactory` | Creates the appropriate `DrawnComponent` editor for each column type, applies theme and font |
| `EditorDescriptor` | XAML-declarable editor configuration (for example `NumericUpDownEditorDescriptor`) |
| `KumikoUndoStack` | Committed cell, row, form, paste and clear edits for undo and redo, by item (`EditSession.UndoStack`, #363) |

### Rendering Abstractions

| Class | Responsibility |
|-------|---------------|
| `IDrawingContext` | Platform-independent API: rectangles, lines, polygons, text, images, clipping |
| `SkiaDrawingContext` | `SKCanvas` implementation; a thin per-frame wrapper handed out by `SkiaResourceCache.CreateContext` |
| `SkiaResourceCache` | Per-control, bounded cache of `SKPaint` / `SKFont` / `SKTypeface`, text measurements and run layouts, reused across frames |
| `SkiaFontRegistrar` | Registered and fallback font families, shared by every cache |
| `KumikoImageCache` | Bounded cache of decoded images for image cells, loaded through `IKumikoImageLoader` |
| `ICellRenderer` | Per-column-type cell content renderer (Text, Boolean, Image, ProgressBar, ActionButtons); receives a `CellRenderContext` |
| `KumikoColor` / `KumikoFont` / `KumikoPaint` / `KumikoRect` | Platform-independent value types |

### Hosts

| Class | Responsibility |
|-------|---------------|
| `KumikoDataGrid` (MAUI) | `ContentView` over a `KumikoControlHost` that draws its `KumikoGridEngine`; owns the grid's bindable properties, the per-platform text input, keyboard avoidance and the accessibility semantics |
| `KumikoControlHost` (MAUI) | The MAUI host kit's base control (#451): the `SKGLView` or `SKCanvasView` surface (`KumikoRenderMode`), the platform frame loop, caret blink, touch, mouse, pen, wheel, hover and secondary-click translation (every pointer forwarded with its id), the platform cursor, haptics, the clipboard and the reduced-motion setting; it is the engine's `IKumikoEngineHost` and drives any `IKumikoControlEngine`. `KumikoDrawnView` hosts any engine on it |
| `KumikoUIHostingExtensions` | `builder.UseKumikoUI()`: SkiaSharp, the canvas handler and font registration (MAUI only; Uno needs none), in `KumikoUIHostingExtensions.cs` |
| `KumikoDataGrid` (Uno) | `UserControl` over a `KumikoControlHost` that draws its `KumikoGridEngine`; owns the grid's dependency properties, the keyboard, the hidden `TextBox` text-input proxy, keyboard avoidance and the automation peer |
| `KumikoControlHost` (Uno) | The Uno host kit's base control (#452): the `SKCanvasElement` or `SKXamlCanvas` surface, the `CompositionTarget.Rendering` frame loop, caret blink, DPI tracking, the owner's routed pointer, wheel and holding events (every pointer forwarded with its id), the cursor, haptics, the clipboard and reduced motion; the engine's `IKumikoEngineHost`. `KumikoDrawnView` hosts any engine on it |
| `KumikoTreeGrid` (MAUI, Uno) | A public control of its own over a private `KumikoDataGrid`, which it uses as its drawing and input surface; declares the hierarchy properties and a chosen set of forwarded ones (see "Tree Grid") |
| `KumikoFonts` | Registers app fonts with `SkiaFontRegistrar` (MAUI and Uno each have one) |
| `KumikoFrameScheduler` | Platform-free frame loop state machine, compiled once into every host from `src/KumikoUI.Hosting` (see "Host kit") |

## Control Kernel

The suite's controls share one contract between a drawn control and its host, in `src/KumikoUI.Core/Kernel`, so a second control is not a copy of the grid's frame and input plumbing.

| Type | Role |
|------|------|
| `IKumikoControlEngine` | What every control implements: `Render` a frame into an `IDrawingContext` at the control's logical size, `HandlePointer` and `HandleKey`, `Tick` time-based work once per frame and report `NeedsFrames`, and expose `ActiveTextInput`, `Cursor`, `BackgroundColor` and `IsEnabled`. `Attach` and `Detach` connect it to one host at a time. |
| `IKumikoEngineHost` | What an engine may ask of its host: `InvalidateFrame` (any thread), `RequestFrames` (call `Tick` each frame until it returns false), `SetCursor`, `PerformHaptic`, `RequestKeyboardFocus`, `TextInputChanged` and the `Clipboard`. |
| `KumikoGridEngine` | The datagrid as an engine: composes a `KumikoRenderer`, a `KumikoInputController` and the shared state (source, scroll, selection, edit session, style), forwards their redraw, cursor, haptic and focus events to the host while attached, and reports when the active text input changes. The renderer and controller keep their public signatures; the grid's own feature events (column reorder, auto-fit, menus, taps) stay on the controller. |
| `PopupManager` | A control's popup stack (public since #445): placement next to an anchor, flipped and clamped to `Viewport`, z-ordered drawing with a shadow, pointer and key priority over the control below (`HandlePointer` and `HandleKey` first), capture of a press inside a popup, and dismissal by a press outside (modeless popups stay). The grid's is `KumikoInputController.PopupManager`. |
| `DrawnFocusManager` | Drawn focus among a control's `DrawnComponent`s: one focused at a time, tab order, key and pointer dispatch, `FocusChanged`. |
| `KumikoPointerFeedback<TTarget>` | Hover and pressed feedback keyed on the control's own targets; each change reports whether a redraw is needed. The grid's `InteractionFeedback` derives from it, keyed on its hit regions. |
| `KumikoTransition` | One eased transition advanced from `Tick`, with the ease-out curve the grid's transitions use. |
| `PaintMemo` | Paints memoized by value, so a component that draws every frame allocates none; `DrawnComponent.Paints` gives each component one. |

**Accessibility tree** (#456). A control describes what it draws through one `IKumikoElementSource`, and the host delivers it to the platform from a `KumikoSemanticTree`. The grid's is `KumikoGridElementSource`, which reads the shared layout helpers and acts through the input controller. The hosts deliver it as automation peers shared by the WinUI hosts (`src/Shared/Accessibility/WinUI`), Android virtual views and UIKit elements (`src/KumikoUI.Maui/Accessibility`). See [ACCESSIBILITY.md](ACCESSIBILITY.md).

**Layering rule for new controls.** A control's engine lives in Core (or in its own control package, which depends only on Core) and implements `IKumikoControlEngine`. It never references a host type, a UI framework or SkiaSharp: everything it needs from the platform goes through `IKumikoEngineHost`, and everything it draws goes through `IDrawingContext`. A host owns the surface, the frame loop, platform input normalized to `KumikoPointerEventArgs` and `KumikoKeyEventArgs`, native text input over `ITextInputSession`, the clipboard, haptics, the cursor and the accessibility bridge, and drives any engine through the contract; it adds no per-control frame or input code. Every member is called on the UI thread except `IKumikoEngineHost.InvalidateFrame`, and the steady-state `Render` and `Tick` allocate nothing.

The test project has a host with no UI framework (`FakeEngineHost`) that drives `KumikoGridEngine` and a minimal colored-surface control through the contract alone (`tests/KumikoUI.Core.Tests/Kernel`).

## Host kit

The pieces of a host that need no platform type are written once, in `src/KumikoUI.Hosting`, and compiled into every host (#450): `KumikoFrameScheduler` (when the platform frame callback runs, redraw coalescing, the measured frame step), `KumikoCaretBlink` (the caret's blink transitions), `KumikoTapTracker` (double tap), `KumikoLongPressTracker` (long press, behind an `ILongPressTimer` each host implements on its own dispatcher) and `KumikoMultiPointerInput` (every pointer as a complete sequence, for an engine whose `AcceptsMultiplePointers` is true, #448). Each host lists the folder in its project file (`<Compile Include="../KumikoUI.Hosting/**/*.cs" />`), so the types are internal to each host assembly.

**Why a shared source folder and not Core.** These are host concerns: a control's engine never uses them, so they do not belong in Core's public API, and making them internal to Core would need an `InternalsVisibleTo` grant for every host package, the coupling the suite is removing. A source folder gives one source of truth with no new public API and no friendship, and every future host (WPF, WinUI, Avalonia, Blazor WebAssembly) adds the same line to its project file.

**Base control, MAUI** (#451). `KumikoControlHost` in `src/KumikoUI.Maui/Hosting` is the part of a MAUI control that does not depend on what it draws: the surface, the frame loop, pointer translation, cursor, haptics, clipboard and reduced motion, implementing `IKumikoEngineHost` for any engine. A control composes one rather than deriving from it (a public control cannot derive from an internal class) and answers its questions through `IKumikoControlHostOwner`: what a press means for keyboard focus, where a caret can blink, whether a drag is in progress, haptics on or off. `KumikoDataGrid` holds a host over a `KumikoGridEngine`; `KumikoDrawnView` is the minimal control over any engine and is how the next control family starts on MAUI. The grid's native text input (iOS and Mac Catalyst, Android, Windows), on-screen keyboard avoidance and accessibility semantics stay in the grid: they place an editor over a cell and speak grid concepts, and move to the host kit when a second control needs text input.

**Base control, Uno** (#452). The Uno host kit has the same shape in `src/KumikoUI.Uno/Hosting`: `KumikoControlHost` subscribes the owner's routed pointer events and captures through it, and hands cursor changes back to the owner (`UIElement.ProtectedCursor` is protected). The grid keeps its keyboard handling, the hidden `TextBox` proxy, keyboard avoidance and the automation peer.

**Tests.** `tests/Shared/Hosting` holds the tests of these pieces and `KeyMappingTable`, the key mapping every host must agree on (navigation and editing keys, F2, the context-menu keys and the Ctrl letter shortcuts). Each host's test project compiles that folder and runs it against its own copy, plus a `KeyMappingTableTests` that maps the table's keys to its platform codes (Windows virtual keys and Android key codes on MAUI, `VirtualKey` on Uno). Key identifiers are typed end to end: every mapper turns a platform key code into `KumikoKey`, never a key name. Apple keyboards arrive as `UIKeyCommand`s, which compile only for iOS and Mac Catalyst and are not in the table.

## Tree Grid

`KumikoTreeGrid` (#461; experimental, `KUMIKOEXP002`, since 1.1.0-preview.2) shows hierarchical rows on the engine of the datagrid. The question its design answers is how one engine serves both controls without a copy of it and without a tree mode in the datagrid's public API.

**The seam is the published view.** The renderer, the hit tester, the selection, the edit session and the exporters read rows from the `KumikoSource` view: a list of `FlatViewRow`s that name items by index. Grouping already fills that list with something other than the plain items. A tree fills it too: one `Data` row per visible node. Everything that reads the view then works on a tree unchanged, because to it a node is a data row with an item.

```
ItemsSource ─► KumikoHierarchySource ─► ViewBuilder.BuildTree ─► ViewSnapshot (Data rows) ─► renderer, input, selection, editing
               (nodes, expansion,       (the source's own sort     + TreeViewData (the node
                incremental changes)     and filters, worker or     behind each item)
                                         synchronous)
```

| Piece | Role |
|---|---|
| `KumikoHierarchySource` (hosted) | Owns the nodes, the expansion state and the observation of child collections. Hosted by a source (`IHierarchyHost`), it leaves sorting, filtering and scheduling to it and tells it what changed. Standalone use is unchanged. |
| `KumikoSource.HierarchyBinding` (internal) | Turns a source into a tree. `SetItems` then hands the items to the hierarchy; the view's item list becomes every node's item in pre-order, so cell caches, search, summaries and row heights index nodes like items. |
| `ViewBuilder.BuildTree` | A full build: nodes, per-sibling sort, filter with ancestors, flattening, summaries. Runs where every view is built, so a large tree sorts and filters on the worker, with the same cancellation and publishing rules. |
| `KumikoSource.Tree.cs` | Between builds: expanding a node splices its rows into the view, and a change of a child collection updates the nodes it touches. Both raise the same `Insert`, `Remove` or `Rebuild` notifications as any other change, as small as possible, so selection, scroll anchoring and row heights follow as they do for the datagrid. |
| `TreeGridHierarchy` | Resolves the controls' path properties to one `KumikoHierarchyBinding`, the same on every host. |

**What stays out of the public API.** Every tree member of `KumikoSource` is internal; a `KumikoDataGrid` cannot become a tree. What the two features share by nature is decided in one place: a source shows groups or a hierarchy, never both ([decision](specs/469-tree-grid-grouping.md)). Reordering and removing rows through the source, marshaling changes from other threads and remote sources are refused for a tree, because their meaning at a nested level is not defined yet.

**The expander column** is the one thing a tree draws that a flat grid does not. `TreeExpander` is its only geometry: how far a level is indented, where the chevron is, and what is left of the cell. `KumikoRenderer.Tree.cs` draws with it; the hit tester (`HitRegion.TreeExpander`), the editor's bounds, check boxes and interactive renderers, wrapped-text measurement and auto-fit take the same numbers. For every other column, and for a flat source, the inset is 0. `KumikoInputController.Tree.cs` toggles nodes for the pointer and for the hosts, and commits an open edit before rows disappear, as for a group.

**The host control composes a private `KumikoDataGrid`.** It does not derive from it, so the grid's grouping, row-drag and loading members do not appear on it, and the control is not a mode of the grid. It does not hold a `KumikoControlHost` directly either: the surface, frame loop and pointer input are in that kit, but native text input, keyboard avoidance and accessibility still live in the grid's partial classes, and a second copy of those is exactly what the suite avoids. When they move into the kit, the tree grid can drop the private grid without a public change. `KumikoTreeGrid.Forwarded.cs` declares the properties both controls share, each with one line, and keeps the two in step in both directions.

**Compared with a subclass or a second engine.** Deriving from `KumikoDataGrid` would publish every member a tree must refuse. A second source or renderer would have to repeat editing, selection, virtualization, freezing, export and search, and then follow every later change to them.

## Drawn Components

Every visual control inside the grid is custom-drawn on the SkiaSharp canvas: no native UIKit, AppKit, or WinUI controls are used. Eleven components are public; three are internal.

| Component | Purpose |
|-----------|---------|
| `DrawnTextBox` | Single-line text editor with caret, selection, undo, input-method composition (`ITextInputSession`) |
| `DrawnComboBox` | Filterable dropdown with keyboard navigation, optional multi-column drop-down and asynchronous auto-complete |
| `DrawnDatePicker` | Calendar popup with month navigation and optional time picker |
| `DrawnTimePicker` | Hour, minute and AM/PM segments, for `Time` columns |
| `DrawnNumericUpDown` | [−] value [+] with auto-repeat and keyboard shortcuts |
| `DrawnScrollPicker` | Mobile-style scroll wheel with physics-based snapping |
| `DrawnFilterPopup` | Excel-style filter with search, checkboxes, conditions and sort options |
| `DrawnMenu` | The column menu and the row menu, opened at the pointer |
| `DrawnColumnChooser` | The column chooser panel: visibility, order, search |
| `DrawnPager` | The pager bar below the rows while paging is on |
| `DrawnActionButtons` | The buttons of an action button column |
| `DrawnCheckBox` (internal) | Three-state checkbox (checked/unchecked/indeterminate) |
| `DrawnProgressBar` (internal) | Read-only bar or interactive slider with drag thumb |
| `DrawnSearchPanel` (internal) | The modeless search panel (search box, "3 of 12", previous, next, close) |

All derive from `DrawnComponent` (`Components/DrawnComponent.cs`), which defines the drawing, pointer, key, focus and animation hooks and the `ValueChanged` / `EditCompleted` signals. Focus among them and their popup stack belong to `DrawnFocusManager` and `PopupManager` (see [Control Kernel](#control-kernel)).

## Architectural Patterns

### Zero Native Controls
Every UI element is drawn directly on the SkiaSharp canvas. This ensures pixel-perfect consistency across platforms and avoids the complexity of native control lifecycle management.

### Clean Rendering Abstraction
`IDrawingContext` isolates all drawing from SkiaSharp. Adding a new backend requires only implementing this interface and providing a host view.

### 3-Pass Frozen Column Rendering
Scrollable, left-frozen, and right-frozen columns are each rendered in separate clip regions with identical draw call sequences (`DrawPaneRows`, `DrawHeader`, `DrawSortIndicators`, `DrawFilterIcons`, `DrawFixedRows`), in `KumikoRenderer.RenderFrame`. This maintains correct z-ordering while keeping the code DRY. `FrozenPanes.Resolve` unpins frozen columns that do not fit the viewport, and the layout engine, scroller, hit tester and input controller all read the resulting per-column pane.

### Zero-Allocation Frames
A steady-state frame allocates no managed memory: `PaintCache` rebuilds paints only on a style change, `KumikoSource` caches each drawn cell's display text, `KumikoLayoutEngine` has `Populate*` list variants, hit testing returns a value (`KumikoHitInfo`), drawn components memoize paints (`PaintMemo`), and the SkiaSharp context is reused (`SkiaResourceCache.CreateContext`) over cached native objects, text measurements and text blobs. `RenderAllocationTests` (through a no-op context) and `SkiaAllocationTests` (through a real surface) assert 0 bytes, and `PerformanceBudgetTests` holds the timing budgets.

### Property Accessors
`KumikoAccessorRegistry` resolves a column's dotted property path (for example `"Address.City"`) to `KumikoPropertyAccessor` segments cached per `(type, path)`. A type marked `[KumikoGridItem]` gets generated, reflection-free accessors (`KumikoUI.SourceGenerators`); any other type gets accessors compiled from `Expression.Property` chains by `ReflectionAccessorFactory`, which Native AOT and trimming cannot rely on. A column can also set `ValueAccessor` and `ValueSetter` itself.

### Popup Input Priority System
`PopupManager` (owned by `KumikoInputController`) intercepts all input before the grid. A hit on a popup is consumed. A press outside a popup dismisses all popups but does **not** consume the event, so the grid still processes the click. `KumikoRenderer.RenderFrame` draws the popups last.

### Theme Tokens

The suite's colors, fonts and metrics are defined once, in `KumikoThemeTokens` (#447): `Surface`, `SurfaceVariant`, `Text`, `TextSecondary`, `Accent`, `Border`, `Selection`, `Focus` and `Error`, with `BorderWidth`, `FocusWidth`, `Padding`, `Font` and `HeadingFont`, in a `Light`, `Dark` and `HighContrast` variant (`KumikoThemeTokens.For` picks one from a `KumikoThemeMode`). `KumikoStyle`'s defaults are the light tokens, `KumikoTheme.Create` builds each theme with `KumikoStyle.ApplyTokens` and adds only the grid-specific colors (alternate rows, frozen panes, group rows, summaries), and `KumikoStyle.FromTokens` builds a style from any token set, so `KumikoThemeTokens.Light with { Accent = brand }` re-brands the grid. The built-in variants keep the exact 1.0 colors, which `ThemeGoldenTests` pins down. The hosts' system theme follow is unchanged: it still picks a `KumikoThemeMode` and calls `KumikoTheme.Create`.

**Guidance for new controls.** A control's style starts from the tokens: read `Surface`, `Text`, `Accent`, `Border`, `Focus` and the rest, and derive the control's own colors from them; never hard-code a color in a control. A control-specific color that no token covers is a member of that control's style, with its default computed from a token. The high-contrast variant's text, secondary text and error reach 4.5:1 against its surface and its accent, border and focus 3:1 (`KumikoThemeTokens.ContrastRatio`, `KumikoThemeTokensTests`); a control that composes its own colors from them keeps those ratios.

### Cascading Style Resolution
`KumikoCellStyle` has nullable properties with `Merge(primary, fallback)`. Resolution order:
1. Per-cell dynamic style (`KumikoStyle.CellStyleResolver`, with `RowStyleResolver` for rows)
2. Column `KumikoCellStyle`
3. Grid defaults from `KumikoStyle`

On the hosts, explicit style properties (`RowHeight`, `ShowHorizontalGridLines`, ...) are held in `KumikoStyleOptions` and re-applied over whatever theme or style is current, and `FollowSystemTheme` picks the theme from the app. The operating system's contrast and text size reach a host through `ISystemAccessibilitySettings` and the shared `SystemAccessibilityFollower` (`src/KumikoUI.Hosting`). The text scale belongs to `KumikoGridEngine`: it keeps the app's style and draws a copy from `KumikoStyle.CreateScaled`, made again only when the style's `Version`, the instance or the scale changes, so the engine's `Style` is always the one to lay out, hit test and draw with.

### O(1) Incremental Updates
`KumikoSource.TryIncrementalUpdate` handles simple `INotifyCollectionChanged` Add/Remove operations without a full rebuild (`RebuildCore`) when no sort, filter, group, or summary transforms are active.

A `PropertyChanged` of a property that only table summaries use rebuilds nothing (#69): Sum, Average and Count keep each visible row's value and apply the change in O(1); Min, Max and Custom are recomputed over the visible rows without re-filtering, re-sorting or regrouping. Inside `BeginUpdate`, a collection change that needs a rebuild only marks the view stale, so a batch rebuilds once (when the returned `KumikoUpdateScope` is disposed, or at the first row read).

### Background View Rebuilds
Client paging (#345) is a stage of the same build, after the filter and the sort and before the grouping (`ViewBuilder.Paging.cs`): the snapshot keeps the sorted rows of every page (`AllIndices`) and `ViewIndices` is the slice on screen, so a page change only re-slices, regroups and recomputes the page-scoped summaries. Server paging is the remote view with the window set to the page. `KumikoPager` (`KumikoSource.Paging`) holds the page state for both. The bar is a band below the rows: `PagerLayout` is the one place that computes its height, and puts it in the `ScrollState`, whose `ViewportHeight` then ends above the pager for the renderer, hit tester, scroller and input controller alike (`SurfaceHeight` is the whole height, for popups and the background).

Data virtualization (#360) replaces the build: with a `VirtualSource` the snapshot is an identity view of the source's row count (`ViewSnapshot.Virtual`, `VirtualCount`) with no list per row, and `GetItem` reads the page cache (`VirtualRowCache`), which answers `PlaceholderItem` for a row that is not there. `IsNonDataRow` is true for such a row, so selection, editing, copying and export skip it like a group header; code that needs a real group header asks `IsGroupRow`. The renderer reports the rows of each frame to the cache (`ObserveVirtualRows`), which returns at once while the pages on screen are the same and otherwise plans its requests after the frame. A page that arrives raises a redraw, not a structural change; a new count or a query change does rebuild. Row keys of unloaded rows are `VirtualRowKey` (row and query generation), so the current cell keeps its place by position until the query changes. Skeleton rows (#390) are the same bars with another paint: `BeginPlaceholderFrame` picks the color once per frame from the clock, and `DrawFirstLoadSkeleton` fills the panes while `IsFirstLoad` holds.

From `KumikoSource.BackgroundRebuildThreshold` items (hosts set `KumikoSource.DefaultBackgroundRebuildThreshold`, 10,000; a source you create stays synchronous), a rebuild for a sort, filter, grouping or summary change runs on a worker (`KumikoSource.Background.cs`, `ViewBuilder`). It works from a snapshot of the items and the settings, and produces a `ViewSnapshot` (the visible rows, group structure and summaries). The finished snapshot is swapped in on the source's thread through its captured `SynchronizationContext`, raising `ViewChanged` (`KumikoViewChangeKind.Rebuild`) and then `ViewUpdated`. Until then every read answers from the current view, so reads never block and never see a half-built view; selection and the current cell are tracked by item, so they follow into the new order. Requests made in one turn of the UI thread start one build, a newer request cancels a running one, and after two cancellations in a row a running build is allowed to finish. `IsViewUpdatePending` and `WhenViewUpdatedAsync` expose the state. Delegates that run on the worker (accessors, comparers, predicates, key and aggregate selectors) must only read.

### Thread affinity
A `KumikoSource` belongs to the thread that called `SetItems` or `Attach` (the UI thread). Collection changes, item `PropertyChanged` and calls from any other thread throw `InvalidOperationException` before the view is touched; the source then resyncs on its own thread through the captured `SynchronizationContext` (or on the next `Refresh`). The view is therefore only ever read and written on the UI thread (or by a background build from its own snapshot), and the hosts repaint from `ViewChanged` and `ViewUpdated`.

### Physics-Based Scrolling
`InertialScroller` tracks velocity with an exponential moving average and decays it by `ScrollSettings.Friction` per 16 ms, integrated over the measured frame interval, so a fling travels the same distance at 60 and 120 Hz. `KumikoMomentumPreset` (Default, Ios, Android, Desktop) picks the feel per platform.

### Platform Keyboard Convergence
The platform input mechanisms converge on the same Core types: command keys become `KumikoKeyEventArgs` → `KumikoInputController.HandleKey`, and text and input-method composition go to the open editor's `ITextInputSession`:
- **iOS/Mac Catalyst (MAUI)**: `KeyInputResponder` (UIView with `UIKeyCommand` + `UITextInput`): text and composition go through `AppleTextInputBridge`; navigation keys go to `HandleKey`
- **Android (MAUI)**: `KumikoTextInputView` with a `KumikoInputConnection` over `AndroidTextInputMapper`; hardware keys go to `HandleKey`
- **Windows (MAUI)**: the grid's platform view: WinUI `PreviewKeyDown`/`CharacterReceived` through `WindowsKeyInput`, and a `CoreTextEditContext` adapter (`TextEditContextState`) for the open text editor
- **Uno, every head**: a hidden `TextBox` mirrors the editor's text; `KumikoTextInputAdapter` replays its `TextChanging` and composition events on the `ITextInputSession`, and its `KeyDown` sends command keys to `HandleKey` (`InputMapping` maps `VirtualKey` to `KumikoKey`)

Core's `KumikoKeyboardAvoidance` computes how much of the grid an on-screen keyboard covers; both hosts feed it and set `ScrollState.BottomInset`.

### Content Zoom
The grid's `ZoomFactor` (#412) is a view transform in `KumikoGridEngine`: the frame is drawn through one `IVectorDrawingContext.Scale` in a viewport of the control's size divided by the factor, and pointer positions are divided by it on the way in. The renderer, the input controller, hit testing and the text and layout caches work in unzoomed grid units and do not know about it. A host converts only what it measures in its own units: the native text input it lays over an editor, the part an on-screen keyboard covers, and an anchor passed to the column chooser.

### Virtual Scrolling
Only visible rows and columns are computed and drawn. `KumikoLayoutEngine.GetVisibleRowRangeWithOffset` gives the row range from the scroll offset, the row layout, header, summaries and the rows that do not scroll; the `PopulateVisible*` methods give the column ranges per pane.

Rows that do not scroll are the two ends of the view: `KumikoSource.FixedTopRowCount` (pinned to the top, then `FrozenRowCount`) and `FixedBottomRowCount` (`FrozenBottomRowCount`, then pinned to the bottom). `ViewBuilder` takes the items of `PinnedTopItems`, `PinnedBottomItems` and `PinnedItemSelector` out of the filtered rows and puts them at the ends, outside every group, so a pinned item has exactly one row and selection, editing and row heights need nothing special. `KumikoRowLayout.GetRowY(row, dataTop, scroll, style)` with `GetRowHeight(row, style)` is the one answer to where a row is on screen; `GetRowAtY` is its inverse. `KumikoHitTester` resolves a point on the fixed rows before anything beneath them.

Row geometry goes through `KumikoRowLayout`. With `RowHeightMode.Fixed` and no `RowHeightResolver` it is the uniform arithmetic (`row * RowHeight`) and keeps no per-row state. Otherwise it keeps per-row heights in two Fenwick trees (the sum of the measured heights and the count of rows not measured yet, which use an estimate: the mean of the measured rows), so row to y and y to row are O(log n) and changing the estimate is O(1). Heights are measured only inside `KumikoRenderer.Render` (`KumikoRenderer.RowHeights.cs`), for the rows about to be drawn, once per item, content version and column-width signature, and cached per item so they survive sorting, filtering and grouping. The source notifies the layout of rebuilds, single-row inserts and removes, and item changes; queries outside a frame never measure. Group header and group summary rows stay `RowHeight` tall. An open details panel (#341) adds to the height of its row: with rows of one height only the open rows are stored. A height set for one item (`KumikoSource.SetRowHeight`, #403) is stored the same way and replaces the height of its cells. A panel that opens or closes, or a height that is set, above the first visible row moves the scroll offset by the same amount in the next frame. The design is in [spec #102](specs/102-variable-row-height.md).

### Grouped Flat View
Hierarchical group data is flattened into the view's list of `FlatViewRow`, with `FlatRowKind` (Data, GroupHeader, GroupSummary). Group paths are `GroupKeyPath` composite keys. Expansion state is tracked per group; `PinnedGroupHeaders` computes the sticky headers for the scroll offset.

### HitTest Region System
The `HitRegion` values (None, Cell, HeaderCell, HeaderResizeGrip, HeaderFilterIcon, RowDragHandle, EmptyArea, GroupHeaderRow, GroupChevron, GroupPanelChip, GroupPanelChipRemove, GroupSummaryRow, TableSummaryRow) and the ones added later (scroll bars, menu button, load-more row, swipe item, the filter row and filter panel, header bands, the new-item row, row details, the pager, `RowResizeGrip`, `FrozenDivider`, `SelectAllCorner`, and `TreeExpander`, the chevron of a tree grid row) are resolved across the three column panes by `KumikoHitTester.HitTest`. The public overload returns a `KumikoHitTestResult`; `HitTestCore` returns the allocation-free `KumikoHitInfo` used on every hover move. Target sizes widen for a finger (`KumikoPointerDeviceType.Touch`), and frozen panes, frozen rows, sticky group headers and the pinned footer are resolved as the renderer draws them.

### Host Surfaces and the Frame Loop
Both hosts draw into a private `KumikoSurface` / `IKumikoSurface` chosen from `RenderMode`, coalesce every redraw request through `KumikoFrameScheduler` and run a platform frame callback (`CADisplayLink`, `Choreographer`, `CompositionTarget.Rendering`) only while a fling, an autoscroll, an editor animation or a deferred redraw needs it. See [RENDERING.md](RENDERING.md#surfaces-and-frame-loop).
