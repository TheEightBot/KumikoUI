# KumikoUI sample apps

Two apps show the same grid on both hosts:

| Sample | Host | Heads |
|---|---|---|
| `SampleApp.Maui` | .NET MAUI (`KumikoUI.Maui`) | iOS, Mac Catalyst, Android, Windows |
| `SampleApp.Uno` | Uno Platform (`KumikoUI.Uno`) | Desktop (Skia), WebAssembly, iOS, Android, Windows App SDK |

`samples/Shared` holds what both use: the fonts, the avatar images, `GroupingTheme.cs` (the Grouping page's style)
and `ShowcaseData.cs` (the rows, the cell and row styles, the validator and the event descriptions of the Styling
and Events pages). Every page exists in both apps with the same name and content.

## Prerequisites

.NET 10 SDK. MAUI needs the `maui` workload, and `dotnet workload install` for the heads you target (`android`,
`ios`, `maccatalyst`, `wasm-tools`). iOS and Mac Catalyst need macOS with Xcode. Windows heads build on Windows
only.

## Running the MAUI sample

From the repository root:

| Head | Command |
|---|---|
| Mac Catalyst | `dotnet build samples/SampleApp.Maui -f net10.0-maccatalyst -t:Run` |
| iOS Simulator | `dotnet build samples/SampleApp.Maui -f net10.0-ios -t:Run -p:_DeviceName=:v2:udid=<simulator UDID>` (`xcrun simctl list devices` lists the UDIDs) |
| Android (emulator or device) | `dotnet build samples/SampleApp.Maui -f net10.0-android -t:Run` |
| Windows | `dotnet build samples/SampleApp.Maui -f net10.0-windows10.0.19041.0 -t:Run` |

## Running the Uno sample

| Head | Command |
|---|---|
| Desktop | `dotnet run --project samples/SampleApp.Uno -f net10.0-desktop` |
| WebAssembly | `dotnet run --project samples/SampleApp.Uno -f net10.0-browserwasm` (serves a local URL; needs the `wasm-tools` workload) |
| iOS Simulator | `dotnet build samples/SampleApp.Uno -f net10.0-ios -t:Run -p:_DeviceName=:v2:udid=<simulator UDID>` |
| Android (emulator or device) | `dotnet build samples/SampleApp.Uno -f net10.0-android -t:Run` |
| Windows | `dotnet run --project samples/SampleApp.Uno -f net10.0-windows10.0.26100` |

A trimmed WebAssembly build, as shipped: `dotnet publish samples/SampleApp.Uno -f net10.0-browserwasm -c Release`.
`Platforms/WebAssembly/LinkerConfig.xml` explains why KumikoUI needs no linker entry: row types carry
`[KumikoGridItem]`, so the grid reads properties through generated accessors rather than reflection.

On Android the activities use `WindowSoftInputMode = AdjustResize`, so the soft keyboard shrinks the window and the
grid scrolls the edited cell into view (see [docs/TEXT-INPUT.md](../docs/TEXT-INPUT.md#android)).

## Pages and features

| Page (MAUI route / Uno item) | Shows | README section |
|---|---|---|
| **All Components** (`MainPage` / All Components) | Every column type, frozen columns and rows (the column menu and the line beside them freeze more columns), edit triggers and text selection, selection modes, table summaries, adding, removing and updating rows (live data), row drag and drop, themes, built-in or Material icons, context menu, saving and restoring the layout | Columns, Editing, Selection, Row Drag and Drop, Summaries, Theming, Icons, Live Data |
| **Grouping** (`GroupingPage`) | Nested groups, the always-visible grouping panel to drag headers to, hiding the grouped columns, filter popups, sorting, group summaries, sticky headers | Grouping, Sorting and Filtering, Summaries |
| **Large Data** (`LargeDataPage`) | 100,000 rows, load timings, the frame-time overlay, scrolling, an optional filter row and the filter panel, a background feed applied with `CrossThreadChanges="Marshal"` | Performance, Scrolling, Threading, Filter row, Filter panel |
| **Wrapped Text** (`WrappedTextPage`) | 100,000 rows with two wrapping columns in `RowHeightMode="Auto"`, `MaxRowHeight`, a `RowHeightResolver`, a jump to row 75,000, the frame-time overlay | Row height, Text wrapping |
| **Selection Column** (`SelectionColumnPage`) | `ShowSelectionColumn` with its tri-state check-all header, `SelectOnRowClick` for checkbox-only selection, the four selection modes | Selection column |
| **Theming** (`ThemingPage`) | Light, Dark, HighContrast, custom colors, `FollowSystemTheme`, and the system contrast and text size (`FollowSystemContrast`, `TextScaling`, `TextScale`) | Theming and Styling |
| **MVVM Actions** (`MvvmActionsPage`) | Action button columns bound to commands, per-column `EditTriggers`, `SelectedItem`, `SelectedItems` and `SelectionChangedCommand` | Action Button Columns, Selection in MVVM |
| **Custom Fonts** (`CustomFontsPage`) | Noto Sans JP headers, Material Icons columns, registered fonts | Custom Fonts |
| **Images** (`ImagesPage`) | `Image` columns from app assets, `ImageSource` or `BitmapImage` and web URLs over 10,000 rows, the bounded `ImageCache` | Images |
| **Styling** (`StylingPage`) | An image column, switching `KumikoStyle.IconProvider` between the built-in set and `KumikoFontIconProvider`, `CellStyleResolver`, `RowStyleResolver`, `AlternateRowBackground`, wrapped headers (`HeaderTextWrap`, `AutoHeaderHeight`) | Images, Icons, Per-cell and per-row styles, Text wrapping |
| **Auto Columns** (`AutoColumnsPage`) | Columns generated from `[KumikoGridItem]` models and their DataAnnotations attributes, `AutoGeneratingColumn`, switching the item type; `AnnotationValidation="On"` refuses edits that break the models' `[Required]`, `[StringLength]`, `[Range]`, `[RegularExpression]` and custom attributes | Generated columns, Validation attributes |
| **Events** (`EventsPage`) | A log of `CellTapped`, `HeaderTapped`, `ContextMenuRequested`, `RowDoubleTapped`, `CellValueChanged`, `ValidationFailed` and `SelectionChanged`; the four selection modes; a `CellValidator`; `KumikoLayoutState` save and restore; `Culture` and `Strings`; `ScrollSettings`; `ClipboardCopyIncludesHeaders` | Host Properties, Commands and Events, Selection, Validation, Localization, Scrolling, Saving and restoring the layout |
| **Quarterly Sales** (`QuarterlySalesPage`) | Two levels of `ColumnBands` over 100,000 rows with a frozen column: bands resized and dragged with their columns, a column in no band and one in the outer band only | Stacked column headers |
| **Dictionary Rows** (`DictionaryRowsPage`) | `Dictionary<string, object?>` and `ExpandoObject` rows read, sorted, filtered and edited by key with no accessor code; columns built by `KumikoColumnFactory.FromDictionaries`, with `ValueType` set so edits convert in empty cells; a key added at run time | Row sources |
| **Data Table** (`DataTablePage` / Data Table) | A `DataTable` bound through its `DataView` with `KumikoUI.Data`: columns from `KumikoDataTable.ColumnsFor`, rows added, deleted and edited in code, the view's own `Sort`, edits the table refuses (read-only, unique and non-null columns, text in a number column) and a column error for a negative quantity | Live Data (DataTable and DataView) |
| **Load More** (`LoadMorePage`) | Orders loaded in batches from a simulated server (`KumikoIncrementalCollection<T>`), Automatic and Manual modes, a failed request and its retry row, pull to refresh | Incremental Loading, Pull to refresh |
| **Remote Data** (`RemoteDataPage`) | A simulated server that sorts, filters, groups and totals 5,000 orders (`RemoteSource`), windows of rows, server groups that load their rows when expanded, a failed request that keeps the rows | Remote Data |
| **Paging** (`PagingPage`) | 1,234 orders in pages, local or from the simulated server, with the drawn pager or the app's own buttons, page and total summaries, a failed page and its retry | Paging |
| **Data Virtualization** (`VirtualDataPage`) | Two million orders behind a slow pretend API (`VirtualSource`): only the rows scrolled to are requested, sorting and filtering on the server, skeleton rows, a failed range loaded again | Data Virtualization, Skeleton rows |
| **Empty View** (`EmptyViewPage`) | The "no items" and "no rows match" texts, turning the empty view off and replacing its text | Empty View |
| **Filter Popup** (`FilterPopupPage`) | `FilterValuesLoading` relabels, reorders and hides values; `FilterPopupFactory` gives a column a popup of ranges | Customizing the filter popup |
| **Edit Form** (`EditFormPage`) | `EditMode` set to open a form built from the columns instead of a cell editor, forms opened from code, a validator and a read-only column in the form | Editing in a form |
| **Export** (`ExportPage`) | CSV, Excel and PDF export of the rows as shown, image export, printing, and the per-cell export callback (`ExportingCell`) | Exporting |
| **Swipe Actions** (`SwipeActionsPage`) | Leading and trailing swipe items bound to view model commands, with full swipe | Swipe row actions |
| **Favorites** (`FavoritesPage`) | Rows pinned to the top and bottom from view model lists and by a rule, over 100,000 rows | Pinned rows |
| **Row Details** (`RowDetailsPage`) | Panels under rows over 50,000 rows: the hidden columns, or a panel drawn by a custom renderer | Row details |
| **Tree Grid** (`TreeGridPage`) | `KumikoTreeGrid` (experimental) over child collections (`ChildrenPath`) and over a flat list of ids (`IdPath`, `ParentIdPath`, `RootParentId`), expand and collapse all, `ExpandToItem`, the node events, rows added and moved by changing the data, live updates, a tree of 100,100 items | Tree Grid |

## Checking the MAUI sample with DevFlow

`eng/devflow/verify.sh` drives the Mac Catalyst build page by page and takes a screenshot per step. See
[eng/devflow/README.md](../eng/devflow/README.md). It navigates by Shell route name, so keep the routes above
when you rename a page's title.
