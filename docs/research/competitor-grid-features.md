# Data grid feature gaps: research notes

Which data grid features do other commercial .NET data grids commonly ship that KumikoUI does not support yet? This document lists each one as a concrete, issue-ready gap, so the maintainer can pick features for the next release and turn them into GitHub issues.

- **Date:** 2026-11-26, at commit `4c2be0e` (`main`). Rewritten on 2026-11-29 without product names (#472): the per-product marks were replaced by counts.
- **Products compared:** five commercial .NET data grid product lines that cover .NET MAUI, WinUI or WPF, and Blazor. Not every product line has a native MAUI grid; one documents only a Blazor grid hosted in a MAUI Blazor Hybrid app, which counts as partial here. They are not named, by project rule (CONTRIBUTING.md).
- **KumikoUI side:** `KumikoDataGrid` on MAUI and Uno as of `main` (`1.0.0-preview.1` plus Unreleased). Sources: `README.md`, `CHANGELOG.md`, `docs/specs/*`, and the `PublicAPI.Unshipped.txt` files. A few points were confirmed by grepping `src`; those are named in the row.
- **Method:** feature catalogs of the five product lines were researched on 2026-11-25/26 from their own docs, API references, official samples and product pages, between 279 and 352 rows each. A separate inventory of KumikoUI `main` was taken the same day. The catalogs are working notes and are not committed. `docs/release-readiness/07-external-research.md` (October 2026) was used as a cross-check only.
- **Tracking issues:** every gap is a GitHub issue in the [1.1 – Grid feature gaps](https://github.com/TheEightBot/KumikoUI/milestone/6) milestone (#315 to #412), linked from its row below. The issues were opened in order of expected value and use, which is not the same as the counting rule in the summary: the issue order also weighs the high-impact items listed after the summary table and the dependencies between gaps. Lower issue numbers rank higher, and the `priority:` labels follow the same order. Corrections to the KumikoUI status found while writing the issues are recorded in the issues, not here.
- **Labels:** **(inferred)** marks a judgment of mine rather than a fact read in a source. Every rank tie-break by impact, every size and every release bucket is inferred. Every other statement is tied to the product catalogs or to a KumikoUI source named in the row.

## How to read the tables

**Other grids with it** counts, out of the five product lines, how many document the feature as built in on **MAUI**, on **desktop** (the stronger of WinUI and WPF) and on **Blazor**. **(+N partial)** after the MAUI count is the number of product lines with only partial MAUI evidence: a KB article, an official sample, a workaround, a pairing with a separate control, an API-reference entry with no feature topic, a claim on a product page or in release notes only, or the hosted Blazor grid. A count does not prove the others lack the feature; it counts documentation (see [Caveats](#5-caveats)).

**KumikoUI status:** **Absent** (nothing public), **Partial** (some of it exists; the cell says what is missing), **Spec-only #NNN** (designed in `docs/specs`, not implemented; the spec issues are closed as "spec delivered" and no implementation issue is open).

**Size (inferred):** **S** = one component or hook, days. **M** = several components or a new drawn surface, one to three weeks. **L** = architectural, or multi-week with prerequisites.

**Bucket (inferred):** **next** = next minor release, **later** = a later 1.x release, **skip** = probably skip.

---

## 1. Summary

The 24 most important gaps, ranked by these rules:

1. The number of product lines that ship the feature **natively on MAUI**.
2. Ties are broken by the number with **partial MAUI evidence**.
3. Then by the number with it on **desktop plus Blazor**, counting built-in only.
4. Then by user impact for a mobile and desktop grid **(inferred)**.

| Rank | ID | Feature | On MAUI (of five) | Elsewhere (built in) | KumikoUI status | Size (inferred) | Bucket (inferred) |
|---|---|---|---|---|---|---|---|
| 1 | [DAT-01](#dat-01) ([#315](https://github.com/TheEightBot/KumikoUI/issues/315)) | Auto-generated columns | 4 (+1 partial) | desktop 5, Blazor 4 | Absent (column factories only in #107) | M | next |
| 2 | [COL-01](#col-01) ([#337](https://github.com/TheEightBot/KumikoUI/issues/337)) | Host-native cell templates (`DataTemplate` in cells) | 3 (+1 partial) | desktop 5, Blazor 5 | Absent (drawn renderers only) | L | later |
| 3 | [FLT-03](#flt-03) ([#317](https://github.com/TheEightBot/KumikoUI/issues/317)) | Search panel with match highlighting | 3 (+2 partial) | desktop 4, Blazor 5 | Absent | M | next |
| 4 | [LOD-01](#lod-01) ([#318](https://github.com/TheEightBot/KumikoUI/issues/318)) | Incremental "load more" on scroll | 3 (+1 partial) | desktop 4, Blazor 5 | Spec-only #104 | M | next |
| 5 | [EXP-02](#exp-02) ([#324](https://github.com/TheEightBot/KumikoUI/issues/324)) | Excel (XLSX) export | 3 (+2 partial) | desktop 5, Blazor 4 | Spec-only #105 | L | later |
| 6 | [GRP-02](#grp-02) ([#332](https://github.com/TheEightBot/KumikoUI/issues/332)) | Custom group header rendering | 3 (+1 partial) | desktop 5, Blazor 4 | Partial (style properties only) | S | next |
| 7 | [COL-03](#col-03) ([#322](https://github.com/TheEightBot/KumikoUI/issues/322)) | Time and DateTime columns | 3 (+2 partial) | desktop 5, Blazor 3 | Absent | S | next |
| 8 | [COL-02](#col-02) ([#333](https://github.com/TheEightBot/KumikoUI/issues/333)) | Custom header cell rendering | 3 (+2 partial) | desktop 3, Blazor 4 | Absent | S | next |
| 9 | [HIE-02](#hie-02) ([#339](https://github.com/TheEightBot/KumikoUI/issues/339)) | Tree grid (self-referencing or nested data) | 3 (+1 partial) | desktop 5, Blazor 5 | Absent, not specced | L | later |
| 10 | [SEL-01](#sel-01) ([#336](https://github.com/TheEightBot/KumikoUI/issues/336)) | Cell and range selection | 3 (+1 partial) | desktop 5, Blazor 4 | Spec-only #108 | L | later |
| 11 | [SUM-02](#sum-02) ([#334](https://github.com/TheEightBot/KumikoUI/issues/334)) | Custom summary cell rendering | 3 (+1 partial) | desktop 4, Blazor 4 | Partial (`Format`, `Label` only) | S | next |
| 12 | [ROW-01](#row-01) ([#320](https://github.com/TheEightBot/KumikoUI/issues/320)) | Variable / auto row height | 3 (+1 partial) | desktop 4, Blazor 2 | Spec-only #102 | L | next |
| 13 | [LOD-02](#lod-02) ([#330](https://github.com/TheEightBot/KumikoUI/issues/330)) | Pull-to-refresh | 3 | desktop 0, Blazor 0 | Absent | M | next |
| 14 | [FLT-01](#flt-01) ([#325](https://github.com/TheEightBot/KumikoUI/issues/325)) | Condition filters in the filter popup | 2 (+3 partial) | desktop 5, Blazor 5 | Partial (code-only conditions) | M | next |
| 15 | [ROW-05](#row-05) ([#328](https://github.com/TheEightBot/KumikoUI/issues/328)) | Delete rows from the UI | 2 (+3 partial) | desktop 5, Blazor 5 | Absent | S | next |
| 16 | [EXP-03](#exp-03) ([#340](https://github.com/TheEightBot/KumikoUI/issues/340)) | PDF export | 2 (+3 partial) | desktop 4, Blazor 4 | Spec-only #105 | M | later |
| 17 | [FLT-02](#flt-02) ([#343](https://github.com/TheEightBot/KumikoUI/issues/343)) | Filter row | 2 (+1 partial) | desktop 5, Blazor 5 | Absent | M | later |
| 18 | [ROW-02](#row-02) ([#341](https://github.com/TheEightBot/KumikoUI/issues/341)) | Row details | 2 (+1 partial) | desktop 4, Blazor 5 | Spec-only #103 | L | later |
| 19 | [EXP-01](#exp-01) ([#323](https://github.com/TheEightBot/KumikoUI/issues/323)) | CSV export | 2 (+2 partial) | desktop 3, Blazor 5 | Spec-only #105 | S | next |
| 20 | [KEY-01](#key-01) ([#342](https://github.com/TheEightBot/KumikoUI/issues/342)) | Custom key bindings | 2 (+2 partial) | desktop 3, Blazor 2 | Absent | S | next |
| 21 | [HDR-01](#hdr-01) ([#346](https://github.com/TheEightBot/KumikoUI/issues/346)) | Stacked (multi-level) column headers | 2 (+1 partial) | desktop 5, Blazor 5 | Spec-only #109 B | L | later |
| 22 | [GRP-01](#grp-01) ([#347](https://github.com/TheEightBot/KumikoUI/issues/347)) | Drag a column header to group | 2 (+1 partial) | desktop 5, Blazor 4 | Partial (panel only after grouping exists) | M | later |
| 23 | [MRG-01](#mrg-01) ([#355](https://github.com/TheEightBot/KumikoUI/issues/355)) | Cell merging | 2 (+1 partial) | desktop 5, Blazor 3 | Spec-only #109 C | M | later |
| 24 | [ROW-06](#row-06) ([#326](https://github.com/TheEightBot/KumikoUI/issues/326)) | Empty-state ("no rows") view | 2 (+1 partial) | desktop 1, Blazor 3 | Absent | S | next |

Next by the same rule: [FLT-05](#flt-05) and [SEL-03](#sel-03) (tied with rank 24 and placed after it on impact), [HDR-02](#hdr-02), then the gaps with two native MAUI product lines and no partial ones, such as [TCH-01](#tch-01), [LOD-03](#lod-03), [DAT-02](#dat-02) and [DAT-03](#dat-03).

**High-impact gaps that the counting rule ranks lower (inferred).** The rule rewards breadth on MAUI. These items matter more than their rank suggests:

- [A11Y-01](#a11y-01): a per-cell accessibility tree (spec #79). This is a compliance requirement, not a parity item. No product line documents it natively on MAUI, but four of the five document it on desktop or Blazor.
- [LOD-06](#lod-06): drawn scrollbars. KumikoUI draws none, while every native-scroller grid gets platform scrollbars implicitly. This hurts desktop, Uno WebAssembly and Mac Catalyst most.
- [TCH-01](#tch-01): swipe row actions. Two product lines ship them on MAUI. They are a core mobile list idiom.
- [SEL-02](#sel-02): a checkbox selection column (spec #106). This is the usual touch alternative to Ctrl/Shift multi-select.
- [CTX-01](#ctx-01) and [CTX-02](#ctx-02): built-in drawn menus. MAUI cannot open a native menu at a point, so today every app builds its own. These menus would also give touch users copy, hide-column and group.
- [A11Y-02](#a11y-02): right-to-left layout (spec #80). Without it, Arabic and Hebrew apps cannot use the grid.

---

## 2. Full gap list by category

Each row's issue scope is one sentence that can open a GitHub issue as written. The product documentation each count rests on is in the working catalogs, not here.



### 1. Data binding and sources

| ID | Feature: what it is | Other grids with it (of five) | KumikoUI status | Issue scope | Size / bucket (inferred) |
|---|---|---|---|---|---|
| <a id="dat-01"></a>DAT-01 ([#315](https://github.com/TheEightBot/KumikoUI/issues/315)) | **Auto-generated columns**: build columns from the item type's properties, with a hook to customize or cancel each one and DataAnnotations display attributes | MAUI 4 (+1 partial), desktop 5, Blazor 4 | Absent: columns are always declared in `Columns`; column factories exist only in spec #107 Track B | Add `AutoGenerateColumns` (Off, On, Merge with declared columns) that maps property types to `KumikoColumnType`, honors `[Display]`/`[DisplayFormat]`/`[Editable]`, raises a cancelable `AutoGeneratingColumn` event, and stays AOT-safe by emitting column metadata from the `[KumikoGridItem]` source generator | M / next |
| <a id="dat-02"></a>DAT-02 ([#362](https://github.com/TheEightBot/KumikoUI/issues/362)) | **DataTable / DataView rows** | MAUI 2, desktop 4, Blazor 3 | Spec-only #107 Track B (`DataTable` in an opt-in `KumikoUI.Data` package, `IBindingList` adapter) | Implement #107 Track B's `DataTable`/`DataView` provider with typed columns (`KumikoColumn.ValueType`) and live `ListChanged` updates in an opt-in package | M / later |
| <a id="dat-03"></a>DAT-03 ([#361](https://github.com/TheEightBot/KumikoUI/issues/361)) | **Dynamic rows**: `ExpandoObject`, `DynamicObject`, dictionaries | MAUI 2, desktop 2, Blazor 3 | Spec-only #107 Track B; today an app writes an `IKumikoAccessorProvider` | Ship the #107 dictionary/`ExpandoObject`/`DynamicObject` accessor providers in Core so a dynamic row binds by key with no app code | S / later |
| <a id="dat-04"></a>DAT-04 ([#359](https://github.com/TheEightBot/KumikoUI/issues/359)) | **Server-side data operations**: sort, filter, group and windowing pushed to a remote query (OData, REST, database) | MAUI 1 (+1 partial), desktop 3, Blazor 5 | Absent: all data is in memory. #107 Track A's `IKumikoPagedSource`/`KumikoPageRequest` carries sort and filter for paging only | Define a remote view contract that receives sort, filter, group and row-window requests and returns rows plus totals, then build #107 paging and [LOD-04](#lod-04) on it | L / later |
| <a id="dat-05"></a>DAT-05 ([#393](https://github.com/TheEightBot/KumikoUI/issues/393)) | **External view layer**: the grid adopts sort/filter/group state owned by a collection view in the view model | MAUI 3, desktop 4, Blazor 1 | Absent: sort, filter and grouping state live only inside `KumikoSource` | Let a view model own a bindable view-state object (sort, filter and group descriptions) that the grid reads and writes, so view state survives page recreation and can be shared | M / later |
| <a id="dat-06"></a>DAT-06 ([#410](https://github.com/TheEightBot/KumikoUI/issues/410)) | **Cross-thread collection updates**: the grid marshals `CollectionChanged` from background threads | MAUI 0, desktop 2, Blazor 0 | Absent by design: a change raised off the UI thread throws (README "Threading") | Optionally accept off-thread changes by queueing them to the UI dispatcher with a throttle interval | M / skip (inferred: deliberate threading model) |

### 2. Column types and templates

| ID | Feature: what it is | Other grids with it (of five) | KumikoUI status | Issue scope | Size / bucket (inferred) |
|---|---|---|---|---|---|
| <a id="col-01"></a>COL-01 ([#337](https://github.com/TheEightBot/KumikoUI/issues/337)) | **Host-native cell templates**: arbitrary MAUI/Uno controls in cells through a `DataTemplate` | MAUI 3 (+1 partial), desktop 5, Blazor 5 | Absent by design: every cell is drawn; `ICellRenderer`/`CustomCellRenderer` is the drawn equivalent | Let a column host a MAUI/Uno `DataTemplate` for visible cells through a pooled native overlay layer kept in sync with scrolling and frozen panes, sharing plumbing with #103 stage 2's hosted `RowDetailsTemplate` | L / later |
| <a id="col-02"></a>COL-02 ([#333](https://github.com/TheEightBot/KumikoUI/issues/333)) | **Custom header cell rendering**: header templates or custom header content | MAUI 3 (+2 partial), desktop 3, Blazor 4 | Absent: the header is drawn text plus sort and filter glyphs; `HeaderCellStyle` sets font, colors, padding and alignment only | Add `KumikoColumn.HeaderRenderer` (an `IHeaderCellRenderer` drawing through `IDrawingContext`), while the grid keeps drawing the sort and filter glyphs and their hit regions | S / next |
| <a id="col-03"></a>COL-03 ([#322](https://github.com/TheEightBot/KumikoUI/issues/322)) | **Time and DateTime columns** with a time picker | MAUI 3 (+2 partial), desktop 5, Blazor 3 | Absent: `KumikoColumnType.Date` only. `DrawnDatePicker.ShowTimePicker` exists, but no column uses it | Add `Time` (`TimeSpan`/`TimeOnly`) and `DateTime` column types with editors built on `DrawnDatePicker.ShowTimePicker`, culture-aware formats, and time operators in `DateFilterOperator` | S / next |
| <a id="col-04"></a>COL-04 ([#375](https://github.com/TheEightBot/KumikoUI/issues/375)) | **Hyperlink column** | MAUI 1 (+2 partial), desktop 4, Blazor 0 | Absent (route today: a custom renderer) | Add a `Hyperlink` column type that draws link-styled text and either opens the URI through a pluggable launcher or raises `HyperlinkTapped`, with Enter/Space activation | S / later |
| <a id="col-05"></a>COL-05 ([#376](https://github.com/TheEightBot/KumikoUI/issues/376)) | **Masked input column** | MAUI 0, desktop 4, Blazor 2 | Partial: `DrawnTextBox.InputMask`, `InputValidator` and `OutputFormatter` exist but are reachable only through `EditorFactory` | Expose `KumikoColumn.EditorMask` (plus validator and formatter) wired to `DrawnTextBox.InputMask` for Text and Numeric columns | S / later |
| <a id="col-06"></a>COL-06 ([#377](https://github.com/TheEightBot/KumikoUI/issues/377)) | **Multi-column combo and auto-complete editors** | MAUI 2, desktop 3, Blazor 0 | Partial: `DrawnComboBox` with `EditorIsFilterable`; one display member, a static item list | Add a multi-column drop-down mode to `DrawnComboBox` (several display columns, search across them) and an async auto-complete items provider | M / later |
| <a id="col-07"></a>COL-07 ([#378](https://github.com/TheEightBot/KumikoUI/issues/378)) | **Declarative unbound / expression column** | MAUI 2, desktop 4, Blazor 2 | Partial: `KumikoColumn.ValueAccessor` computes a value per item, but only from code and read-only | Allow unbound columns declared in XAML with an expression or a bindable computation, and optional per-item storage for edited unbound values | M / later |
| <a id="col-08"></a>COL-08 ([#379](https://github.com/TheEightBot/KumikoUI/issues/379)) | **Header text wrapping** | MAUI 1 (+1 partial), desktop 2, Blazor 0 | Absent: `KumikoColumn.TextWrap` applies to cells only (no header wrap code in `src`); headers ellipsize | Add `HeaderTextWrap` (word or character, max lines) and grow the header height to fit the tallest header | S / later |

### 3. Column sizing, resize, reorder, hide, column chooser

| ID | Feature: what it is | Other grids with it (of five) | KumikoUI status | Issue scope | Size / bucket (inferred) |
|---|---|---|---|---|---|
| <a id="csz-01"></a>CSZ-01 ([#335](https://github.com/TheEightBot/KumikoUI/issues/335)) | **Column chooser UI** | MAUI 1 (+2 partial), desktop 4, Blazor 4 | Spec-only #106 (drawn popup with visibility checkboxes, drag grip, search, Reset; `ShowColumnChooser()`) | Implement the #106 column chooser and open it from the header menu ([CTX-01](#ctx-01)) and from code | M / next |
| <a id="csz-02"></a>CSZ-02 ([#380](https://github.com/TheEightBot/KumikoUI/issues/380)) | **Grid-wide best fit**: fit every column to its content in one call, optionally async | MAUI 1 (+3 partial), desktop 2, Blazor 4 | Partial: `SizeMode=Auto` samples content and double-click auto-fits one column (`KumikoRenderer.AutoFitColumn`); there is no grid-wide command | Add `AutoFitAllColumns()` with a scope (visible rows or all rows) and an async variant for large sources | S / later |

### 4. Frozen / pinned columns and rows

| ID | Feature: what it is | Other grids with it (of five) | KumikoUI status | Issue scope | Size / bucket (inferred) |
|---|---|---|---|---|---|
| <a id="frz-01"></a>FRZ-01 ([#356](https://github.com/TheEightBot/KumikoUI/issues/356)) | **Frozen bottom rows and item-pinned rows** | MAUI 1 (+2 partial), desktop 4, Blazor 1 | Partial: `FrozenRowCount` freezes the first N rows of the view only. Item pinning is spec-only #109 part A | Implement #109 part A (pin chosen items to the top or bottom regardless of sort and filter) and add `FrozenBottomRowCount` | M / later |
| <a id="frz-02"></a>FRZ-02 ([#381](https://github.com/TheEightBot/KumikoUI/issues/381)) | **End-user freeze and unfreeze**: a header menu item, a pin icon, or dragging the frozen divider | MAUI 0 (+1 partial), desktop 3, Blazor 3 | Absent: `KumikoColumn.FreezeMode` is set from code only | Let users pin and unpin a column from the header menu ([CTX-01](#ctx-01)) and by dragging the frozen divider, raising `ColumnFreezeChanged` | S / later |

### 5. Stacked / multi-row / banded headers

| ID | Feature: what it is | Other grids with it (of five) | KumikoUI status | Issue scope | Size / bucket (inferred) |
|---|---|---|---|---|---|
| <a id="hdr-01"></a>HDR-01 ([#346](https://github.com/TheEightBot/KumikoUI/issues/346)) | **Stacked (multi-level) column headers** | MAUI 2 (+1 partial), desktop 5, Blazor 5 | Spec-only #109 part B (`KumikoColumnBand` tree, one band row per level, reorder constrained to bands) | Implement #109 part B, including band-aware resize and reorder and band rows in export ([EXP-04](#exp-04)) | L / later |
| <a id="hdr-02"></a>HDR-02 ([#391](https://github.com/TheEightBot/KumikoUI/issues/391)) | **Multi-row record layout**: one record drawn over two or more lines, with column and row spans | MAUI 2 (+1 partial), desktop 2, Blazor 1 | Absent, not in any spec | Add a layout where each record spans several sub-rows with per-column `Row`/`RowSpan`/`ColumnSpan`, so wide records fit a phone screen | L / later (needs #102) |
| <a id="hdr-03"></a>HDR-03 ([#366](https://github.com/TheEightBot/KumikoUI/issues/366)) | **Adaptive narrow-screen layout**: stacked card rows, or columns hidden by priority below a width | MAUI 0 (+1 partial), desktop 1, Blazor 2 | Partial: only `KumikoStyle.MaxFrozenColumnsWidthRatio` unpins frozen panes on narrow screens | Add a width breakpoint that switches to a stacked label/value card per record, plus `KumikoColumn.Priority` to drop low-priority columns first | L / later |

### 6. Row features

| ID | Feature: what it is | Other grids with it (of five) | KumikoUI status | Issue scope | Size / bucket (inferred) |
|---|---|---|---|---|---|
| <a id="row-01"></a>ROW-01 ([#320](https://github.com/TheEightBot/KumikoUI/issues/320)) | **Variable / auto row height** | MAUI 3 (+1 partial), desktop 4, Blazor 2 | Spec-only #102 (`Fixed`/`Auto` modes, `RowHeightResolver`, `KumikoRowLayout` on a Fenwick tree); README says it is tracked in #102 | Implement #102. It unblocks row details (#103), wrapped text taller than one line, and [HDR-02](#hdr-02) | L / next (inferred: it unblocks several other gaps) |
| <a id="row-02"></a>ROW-02 ([#341](https://github.com/TheEightBot/KumikoUI/issues/341)) | **Row details**: an expandable area under a row, with a toggle column | MAUI 2 (+1 partial), desktop 4, Blazor 5 | Spec-only #103 (drawn `IKumikoRowDetailsRenderer` first, hosted `RowDetailsTemplate` second; blocked by #102) | Implement #103 stage 1 (drawn details renderer, toggle glyph, expand API and events) after #102 | L / later |
| <a id="row-03"></a>ROW-03 ([#383](https://github.com/TheEightBot/KumikoUI/issues/383)) | **Row header / indicator column**: current-row, editing and error glyphs, optional row numbers | MAUI 1 (+2 partial), desktop 5, Blazor 1 | Absent: the drag-handle column is the only row-side chrome | Add an optional frozen row-header column that draws current, editing and error glyphs and optional row numbers, and selects the row on tap | S / later |
| <a id="row-04"></a>ROW-04 ([#348](https://github.com/TheEightBot/KumikoUI/issues/348)) | **In-grid add-new row**: a "tap to add" placeholder row | MAUI 1 (+1 partial), desktop 5, Blazor 5 | Absent: apps add to `ItemsSource` themselves | Add `NewRowPosition` (None, Top, Bottom). Tapping the placeholder creates an item through an `AddingNewItem` factory event, starts editing, and commits it to an `IList` source | M / later |
| <a id="row-05"></a>ROW-05 ([#328](https://github.com/TheEightBot/KumikoUI/issues/328)) | **Delete rows from the UI**: Delete key, command, confirmation | MAUI 2 (+3 partial), desktop 5, Blazor 5 | Absent: `KumikoKey.Delete` is handled only inside editors; apps delete through `ContextMenuRequested` or an action button | Add `AllowDeleting`: the Delete key and a `DeleteSelectedRows()` command remove the selected items from an `IList` source, after a cancelable `RowsDeleting` event that apps can use for confirmation | S / next |
| <a id="row-06"></a>ROW-06 ([#326](https://github.com/TheEightBot/KumikoUI/issues/326)) | **Empty-state view**: a message or template when there are no rows | MAUI 2 (+1 partial), desktop 1, Blazor 3 | Absent: no API | Draw a configurable empty-state message when the view has no rows, with separate `KumikoStrings` text for "no data" and "no rows match the filter" and an optional custom renderer | S / next |
| <a id="row-07"></a>ROW-07 ([#403](https://github.com/TheEightBot/KumikoUI/issues/403)) | **Interactive row resizing** | MAUI 1 (+1 partial), desktop 2, Blazor 0 | Absent (needs #102) | After #102, let users drag a row's bottom edge (mouse and touch grip) to set that row's height, raising `RowResized` | S / later |
| <a id="row-08"></a>ROW-08 ([#404](https://github.com/TheEightBot/KumikoUI/issues/404)) | **Unbound rows**: app-defined rows with computed values at fixed positions | MAUI 1, desktop 1, Blazor 0 | Absent: summary rows are the only rows not backed by items | Allow app-defined rows above or below the data or the summaries, with a per-cell value callback and their own style | M / later |
| <a id="row-09"></a>ROW-09 ([#358](https://github.com/TheEightBot/KumikoUI/issues/358)) | **Conditional read-only rows and cells** | MAUI 0 (+4 partial), desktop 4, Blazor 2 | Partial: `IsReadOnly` at grid and column level; per row only by setting `CellBeginEditEventArgs.Cancel` in code | Add an `IsCellReadOnly(item, column)` resolver honored by every edit trigger, the Boolean toggle and paste, with a read-only style hook | S / later |

### 7. Sorting

| ID | Feature: what it is | Other grids with it (of five) | KumikoUI status | Issue scope | Size / bucket (inferred) |
|---|---|---|---|---|---|
| <a id="srt-01"></a>SRT-01 ([#405](https://github.com/TheEightBot/KumikoUI/issues/405)) | **Sort groups by a summary value** | MAUI 0, desktop 3, Blazor 0 | Absent: groups sort by key only (`GroupDescription.GroupSortDirection`) | Add `GroupDescription.SortBySummary` (summary column plus aggregate) so groups order by an aggregate, ascending or descending | S / later |

### 8. Filtering and search

| ID | Feature: what it is | Other grids with it (of five) | KumikoUI status | Issue scope | Size / bucket (inferred) |
|---|---|---|---|---|---|
| <a id="flt-01"></a>FLT-01 ([#325](https://github.com/TheEightBot/KumikoUI/issues/325)) | **Condition filters in the filter popup**: an operator plus a value per column type, two conditions with AND/OR | MAUI 2 (+3 partial), desktop 5, Blazor 5 | Partial: `FilterCondition`, `TextFilterOperator`, `NumericFilterOperator`, `DateFilterOperator` and `FilterCombination` work from code; `DrawnFilterPopup` shows only the value checklist | Add a conditions section to `DrawnFilterPopup` (operator picker, type-aware value editor, second condition with AND/OR) that reads and writes `FilterDescription.Condition1/Condition2` | M / next |
| <a id="flt-02"></a>FLT-02 ([#343](https://github.com/TheEightBot/KumikoUI/issues/343)) | **Filter row**: inline filter editors under the header | MAUI 2 (+1 partial), desktop 5, Blazor 5 | Absent | Add `ShowFilterRow`: a drawn row under the header with a type-aware editor and operator glyph per column, applying `FilterDescription` conditions as the user types (debounced) | M / later |
| <a id="flt-03"></a>FLT-03 ([#317](https://github.com/TheEightBot/KumikoUI/issues/317)) | **Search panel**: grid-wide search as you type, with match highlighting, next/previous navigation, and an optional filter to matching rows | MAUI 3 (+2 partial), desktop 4, Blazor 5 | Absent | Add grid-wide search (`SearchText`, an optional drawn search box on Ctrl/Cmd+F) that highlights matches in visible cells, moves to the next or previous match, can filter to matching rows, and can be limited to chosen columns | M / next |
| <a id="flt-04"></a>FLT-04 ([#408](https://github.com/TheEightBot/KumikoUI/issues/408)) | **Filter builder**: a cross-column expression editor with nested AND/OR groups | MAUI 0 (+1 partial), desktop 4, Blazor 2 | Absent: arbitrary predicates only through `SetFilter(Func<object,bool>)` in code | Add a drawn filter-builder popup that edits a tree of `FilterCondition` groups across columns, and persist it in `KumikoLayoutState` | L / later |
| <a id="flt-05"></a>FLT-05 ([#353](https://github.com/TheEightBot/KumikoUI/issues/353)) | **Filter popup customization**: change the distinct-value list or replace the popup content per column | MAUI 2 (+1 partial), desktop 2, Blazor 2 | Partial: `FilterPopupOpened` is a plain `EventHandler`, and `KumikoSource.GetUniqueColumnValues` cannot be overridden | Raise a `FilterValuesLoading` event that lets the app replace, reorder or relabel the distinct values, and let a column supply custom popup content | S / later |
| <a id="flt-06"></a>FLT-06 ([#374](https://github.com/TheEightBot/KumikoUI/issues/374)) | **Filter panel**: a bar that shows the active filter and clears it | MAUI 0 (+1 partial), desktop 2, Blazor 2 | Absent: only the header filter glyphs show that a filter is active | Add an optional drawn status bar that summarizes active filters and search, with a Clear All button | S / later |
| <a id="flt-07"></a>FLT-07 ([#373](https://github.com/TheEightBot/KumikoUI/issues/373)) | **Operator restrictions and defaults**: allowed operators, the default operator, case sensitivity per column | MAUI 0 (+1 partial), desktop 2, Blazor 1 | Absent: `StringCompareOptions` is grid-wide | Add per-column `AllowedFilterOperators`, `DefaultFilterOperator` and a case-sensitivity option, used by [FLT-01](#flt-01) and [FLT-02](#flt-02) | S / later |
| <a id="flt-08"></a>FLT-08 ([#409](https://github.com/TheEightBot/KumikoUI/issues/409)) | **Predefined filters**: named, app-defined filters offered as chips or checkboxes | MAUI 1, desktop 1, Blazor 0 | Absent | Allow app-defined named filters shown at the top of the filter popup (or in [FLT-06](#flt-06)'s bar) as toggle chips | S / later |

### 9. Grouping

| ID | Feature: what it is | Other grids with it (of five) | KumikoUI status | Issue scope | Size / bucket (inferred) |
|---|---|---|---|---|---|
| <a id="grp-01"></a>GRP-01 ([#347](https://github.com/TheEightBot/KumikoUI/issues/347)) | **Drag a column header to group**: a group panel that is always available | MAUI 2 (+1 partial), desktop 5, Blazor 4 | Partial: the group panel appears only while grouping is active (chips flip order or remove a level); there is no header-to-panel drop | Add `ShowGroupPanel` (always visible, with a "drag a column here" hint), drop a dragged header onto it to group, drag chips to reorder levels, and add per-column `AllowGrouping` | M / later |
| <a id="grp-02"></a>GRP-02 ([#332](https://github.com/TheEightBot/KumikoUI/issues/332)) | **Custom group header rendering** | MAUI 3 (+1 partial), desktop 5, Blazor 4 | Partial: drawn and styled through `KumikoStyle.GroupHeader*`; text through `DisplayTextSelector` and caption summaries; no custom drawing | Add an `IGroupHeaderRenderer` (grid-wide or per `GroupDescription`) that draws group header content with access to the key, level, item count and caption summaries | S / next |
| <a id="grp-03"></a>GRP-03 ([#382](https://github.com/TheEightBot/KumikoUI/issues/382)) | **Hide grouped columns** while they are grouping keys | MAUI 2, desktop 3, Blazor 2 | Absent: no such option in `src` | Add `ShowGroupedColumns` (default true); when false, columns that are grouping keys are hidden from the data area and restored when ungrouped | S / later |
| <a id="grp-04"></a>GRP-04 ([#406](https://github.com/TheEightBot/KumikoUI/issues/406)) | **Select all rows in a group** | MAUI 0 (+1 partial), desktop 1, Blazor 1 | Absent | Add a group-header checkbox (with [SEL-02](#sel-02)) and `SelectGroup(groupPath)` that selects or deselects every item in the group | S / later |

### 10. Aggregates and summaries

| ID | Feature: what it is | Other grids with it (of five) | KumikoUI status | Issue scope | Size / bucket (inferred) |
|---|---|---|---|---|---|
| <a id="sum-01"></a>SUM-01 ([#388](https://github.com/TheEightBot/KumikoUI/issues/388)) | **Summaries over the selection** | MAUI 0 (+1 partial), desktop 2, Blazor 1 | Absent | Add `SummaryScope.Selection` so a summary row aggregates only the selected rows (and cell ranges after #108) and updates on `SelectionChanged` | S / later |
| <a id="sum-02"></a>SUM-02 ([#334](https://github.com/TheEightBot/KumikoUI/issues/334)) | **Custom summary cell rendering**: templates or renderers for table, group and caption summaries | MAUI 3 (+1 partial), desktop 4, Blazor 4 | Partial: `SummaryColumnDescription.Format` and `Label` only | Add an `ISummaryCellRenderer` hook (grid-wide or per `SummaryColumnDescription`) for table, group-footer and caption summary cells | S / next |
| <a id="sum-03"></a>SUM-03 ([#389](https://github.com/TheEightBot/KumikoUI/issues/389)) | **More built-in aggregates**: standard deviation, variance, earliest/latest date | MAUI 0 (+2 partial), desktop 0, Blazor 1 | Partial: Sum, Average, Count, Min, Max, plus `CustomAggregate` | Add `StdDev`, `StdDevPop`, `Var`, `VarPop`, `Earliest`, `Latest` and `DistinctCount` to `SummaryType` | S / later |
| <a id="sum-04"></a>SUM-04 ([#407](https://github.com/TheEightBot/KumikoUI/issues/407)) | **Runtime summary editor**: the end user picks aggregates per column | MAUI 0, desktop 1, Blazor 0 | Absent | Add a "Summaries" item to the header menu ([CTX-01](#ctx-01)) that toggles aggregates for that column in a chosen summary row | S / later |

### 11. Selection

| ID | Feature: what it is | Other grids with it (of five) | KumikoUI status | Issue scope | Size / bucket (inferred) |
|---|---|---|---|---|---|
| <a id="sel-01"></a>SEL-01 ([#336](https://github.com/TheEightBot/KumikoUI/issues/336)) | **Cell and range selection**: rectangular ranges, multi-range, drag-select with autoscroll, Shift/Ctrl+arrow extension | MAUI 3 (+1 partial), desktop 5, Blazor 4 | Spec-only #108 (`KumikoSelectionUnit` Row/Cell/RowOrCell, ranges, drag select, range copy); README says it is planned for 1.x | Implement #108, including range copy through `KumikoTsvFormatter` | L / later (spec ready) |
| <a id="sel-02"></a>SEL-02 ([#321](https://github.com/TheEightBot/KumikoUI/issues/321)) | **Checkbox selection column** with a select-all header | MAUI 1 (+2 partial), desktop 4, Blazor 4 | Spec-only #106 (`KumikoSelectionColumn`) | Implement the #106 selection column with a tri-state select-all header bound to `KumikoSelectionModel` | S / next (inferred: the touch path to multi-select) |
| <a id="sel-03"></a>SEL-03 ([#372](https://github.com/TheEightBot/KumikoUI/issues/372)) | **Column selection** | MAUI 2 (+1 partial), desktop 3, Blazor 1 | Spec-only #108 (opt-in column-header click, Ctrl+Space) | Deliver #108's column selection (header click, Ctrl+Space) as part of [SEL-01](#sel-01) | S / later |
| <a id="sel-04"></a>SEL-04 ([#357](https://github.com/TheEightBot/KumikoUI/issues/357)) | **Per-row selectability** | MAUI 1 (+1 partial), desktop 1, Blazor 2 | Absent: no selection-changing cancel or row predicate in the public API | Add a `CanSelectItem` predicate (or a cancelable `SelectionChanging`) honored by tap, keyboard, range, select-all and the selection column | S / later |

### 12. Editing

| ID | Feature: what it is | Other grids with it (of five) | KumikoUI status | Issue scope | Size / bucket (inferred) |
|---|---|---|---|---|---|
| <a id="edt-01"></a>EDT-01 ([#364](https://github.com/TheEightBot/KumikoUI/issues/364)) | **Popup / form editing**: edit or add a record in a form generated from the columns | MAUI 1 (+2 partial), desktop 2, Blazor 4 | Absent (the MAUI sample's `EmployeeDetailsPage` is app code) | Add a form edit mode that opens a host-native MAUI/Uno form for the current item, with editors generated from the columns, Save/Cancel, validation, and the same path for new items | L / later |
| <a id="edt-02"></a>EDT-02 ([#351](https://github.com/TheEightBot/KumikoUI/issues/351)) | **Row-level editing**: `IEditableObject` transactions, row validation, cancel the whole row | MAUI 1 (+2 partial), desktop 4, Blazor 4 | Absent: edits commit per cell | Wrap a row's edits in `IEditableObject.BeginEdit/EndEdit/CancelEdit`, add a `RowValidating` hook for cross-field rules, and make Esc on a row cancel all of its pending cell changes | M / later |
| <a id="edt-03"></a>EDT-03 ([#392](https://github.com/TheEightBot/KumikoUI/issues/392)) | **Batch editing**: stage edits, adds and deletes with dirty markers, then save or discard all | MAUI 1 (+1 partial), desktop 1, Blazor 3 | Absent | Add a pending-changes mode in which edits, adds and deletes are staged with dirty-cell markers and applied or reverted by `SaveChanges()`/`DiscardChanges()` | L / later |
| <a id="edt-04"></a>EDT-04 ([#363](https://github.com/TheEightBot/KumikoUI/issues/363)) | **Undo/redo of committed edits** | MAUI 1 (+1 partial), desktop 1, Blazor 2 | Partial: undo exists inside an open `DrawnTextBox` only. Spec #108 leaves a grid undo stack to "a later grid feature" | Record committed cell edits (and later paste and delete) in an undo stack; Ctrl/Cmd+Z/Y and `Undo()`/`Redo()` restore values through `SetCellValue` | M / later |
| <a id="edt-05"></a>EDT-05 ([#352](https://github.com/TheEightBot/KumikoUI/issues/352)) | **DataAnnotations validation** (`[Required]`, `[Range]` and similar attributes) | MAUI 1 (+3 partial), desktop 4, Blazor 4 | Absent: `CellValidator`, `IDataErrorInfo` and `INotifyDataErrorInfo` are supported; no `DataAnnotations` reference exists in `src` | Evaluate `System.ComponentModel.DataAnnotations` attributes on commit, opt-in and trimming-safe (attribute metadata emitted by the source generator), and report through `ValidationState` | M / later |

### 13. Clipboard

| ID | Feature: what it is | Other grids with it (of five) | KumikoUI status | Issue scope | Size / bucket (inferred) |
|---|---|---|---|---|---|
| <a id="clp-01"></a>CLP-01 ([#350](https://github.com/TheEightBot/KumikoUI/issues/350)) | **Paste into the grid** (Ctrl/Cmd+V, data from Excel) | MAUI 1 (+2 partial), desktop 5, Blazor 3 | Spec-only: designed in #108 section 10 as a separate, optional stage. Today paste works only inside an open editor | Implement #108's paste stage: parse TSV, write it into the current cell or range through `SetCellValue` with conversion and validation, and raise a cancelable `Pasting` event | M / later |
| <a id="clp-02"></a>CLP-02 ([#387](https://github.com/TheEightBot/KumikoUI/issues/387)) | **Cut, and clearing cells with Delete** | MAUI 1 (+1 partial), desktop 3, Blazor 2 | Absent: #108 lists cut and Delete-key clearing as non-goals | Add Ctrl/Cmd+X (copy, then clear editable cells) and Delete-key clearing for cell ranges once [SEL-01](#sel-01) lands, both undoable with EDT-04 | S / later |

### 14. Keyboard navigation

| ID | Feature: what it is | Other grids with it (of five) | KumikoUI status | Issue scope | Size / bucket (inferred) |
|---|---|---|---|---|---|
| <a id="key-01"></a>KEY-01 ([#342](https://github.com/TheEightBot/KumikoUI/issues/342)) | **Custom key bindings**: remap or disable built-in keys | MAUI 2 (+2 partial), desktop 3, Blazor 2 | Absent: no public key-binding API | Add a key-binding map (gesture to grid command) and a cancelable `PreviewKeyDown`, so apps can remap, add or disable keys | S / next |
| <a id="key-02"></a>KEY-02 ([#370](https://github.com/TheEightBot/KumikoUI/issues/370)) | **Keyboard access to headers and chrome**: focus headers, the group panel and summaries; sort, filter and open menus by key | MAUI 0 (+1 partial), desktop 0, Blazor 3 | Absent (inferred from the inventory: keyboard support covers body cells and group rows) | Make header cells keyboard-focusable (for example Ctrl+Up from the body), with keys to sort, open the filter popup and open the header menu, announced to screen readers | M / later |

### 15. Paging

| ID | Feature: what it is | Other grids with it (of five) | KumikoUI status | Issue scope | Size / bucket (inferred) |
|---|---|---|---|---|---|
| <a id="pag-01"></a>PAG-01 ([#345](https://github.com/TheEightBot/KumikoUI/issues/345)) | **Paging with a pager UI** (client and server) | MAUI 1 (+3 partial), desktop 3, Blazor 5 | Spec-only #107 Track A (`KumikoPager`, `DrawnPager`, `IKumikoPagedSource`, `KumikoPageRequest`; mutually exclusive with load-more) | Implement #107 Track A: client paging over the view, the drawn pager, and the server-paged source contract | M / later |

### 16. Virtualization, incremental loading, pull-to-refresh

| ID | Feature: what it is | Other grids with it (of five) | KumikoUI status | Issue scope | Size / bucket (inferred) |
|---|---|---|---|---|---|
| <a id="lod-01"></a>LOD-01 ([#318](https://github.com/TheEightBot/KumikoUI/issues/318)) | **Incremental "load more"**: automatic on scroll, or a load-more row | MAUI 3 (+1 partial), desktop 4, Blazor 5 | Spec-only #104 (`IKumikoIncrementalSource`, `KumikoIncrementalLoader`, load-more row with retry, `LoadMoreCommand`, `LoadMoreThreshold`); today's workaround is the `Scrolled` event | Implement #104 | M / next |
| <a id="lod-02"></a>LOD-02 ([#330](https://github.com/TheEightBot/KumikoUI/issues/330)) | **Pull-to-refresh** | MAUI 3, desktop 0, Blazor 0 | Absent: no API; wrapping the grid in a host refresh view is untested | Add `IsPullToRefreshEnabled`, a two-way `IsRefreshing` and a `RefreshCommand`, with a drawn pull indicator on touch hosts that does not conflict with inertial scrolling | M / next |
| <a id="lod-03"></a>LOD-03 ([#327](https://github.com/TheEightBot/KumikoUI/issues/327)) | **Busy / loading indicator** | MAUI 2, desktop 3, Blazor 3 | Absent | Add `IsBusy`, which draws a themed progress overlay; set it automatically during background rebuilds (`IsViewUpdatePending`) and incremental loads | S / next |
| <a id="lod-04"></a>LOD-04 ([#360](https://github.com/TheEightBot/KumikoUI/issues/360)) | **Data virtualization**: fetch rows by index on demand when the total is known | MAUI 1 (+2 partial), desktop 4, Blazor 3 | Absent: all data is in memory | Add a virtual source (`Count` plus async `GetRange(start, count)`) whose rows draw as placeholders until loaded, with a page cache and cancellation as the user scrolls | L / later |
| <a id="lod-05"></a>LOD-05 ([#390](https://github.com/TheEightBot/KumikoUI/issues/390)) | **Skeleton (placeholder) rows** while data loads | MAUI 0, desktop 2, Blazor 3 | Absent | Draw animated skeleton rows for unloaded rows in [LOD-04](#lod-04) and during the first load | S / later |
| <a id="lod-06"></a>LOD-06 ([#316](https://github.com/TheEightBot/KumikoUI/issues/316)) | **Scrollbars**: visible, draggable scroll thumbs (plus scroll tips and annotations on some desktops) | MAUI 1 (+1 partial), desktop 2, Blazor 0 | Absent: the grid draws no scrollbars (README FAQ); only the combo drop-down and the filter list draw one | Draw vertical and horizontal scrollbars: thin overlay thumbs on touch that fade, draggable thumbs with track paging on pointer hosts, and a visibility setting | M / next (inferred: desktop and WebAssembly usability) |

The counts for LOD-06 understate presence: grids built on native scroll viewers get platform scrollbars without a doc topic, so the catalogs rarely recorded them **(inferred)**.

### 17. Hierarchy, master-detail, tree grid

| ID | Feature: what it is | Other grids with it (of five) | KumikoUI status | Issue scope | Size / bucket (inferred) |
|---|---|---|---|---|---|
| <a id="hie-01"></a>HIE-01 ([#365](https://github.com/TheEightBot/KumikoUI/issues/365)) | **Master-detail / hierarchical child grids** (a nested grid or a child band per row) | MAUI 1 (+3 partial), desktop 5, Blazor 5 | Spec-only #103 stage 2: a hosted `RowDetailsTemplate` is the only way to nest a grid; there is no child-band design | After #103, add a drawn child-band mode (child columns and rows from a relation path, own header and sort) so details stay on the canvas | L / later |
| <a id="hie-02"></a>HIE-02 ([#339](https://github.com/TheEightBot/KumikoUI/issues/339)) | **Tree grid**: self-referencing (`Key`/`ParentKey`) or nested children, an expander column, load on demand | MAUI 3 (+1 partial), desktop 5, Blazor 5 | Absent, not in any spec (grouping is the only expandable structure) | Add a tree mode: `ChildrenPath` or `KeyPath`/`ParentKeyPath`, an indented expander column, expand/collapse API and events, async child loading, and sort and filter that keep ancestors | L / later |

### 18. Cell merging and spanning

| ID | Feature: what it is | Other grids with it (of five) | KumikoUI status | Issue scope | Size / bucket (inferred) |
|---|---|---|---|---|---|
| <a id="mrg-01"></a>MRG-01 ([#355](https://github.com/TheEightBot/KumikoUI/issues/355)) | **Cell merging**: merge equal adjacent values, or custom ranges | MAUI 2 (+1 partial), desktop 5, Blazor 3 | Spec-only #109 part C (`KumikoColumn.CellMergeMode`, `KumikoCellMergeResolver`) | Implement #109 part C, including merged ranges in export ([EXP-04](#exp-04)) | M / later |

### 19. Conditional formatting, styling and theming

| ID | Feature: what it is | Other grids with it (of five) | KumikoUI status | Issue scope | Size / bucket (inferred) |
|---|---|---|---|---|---|
| <a id="sty-01"></a>STY-01 ([#369](https://github.com/TheEightBot/KumikoUI/issues/369)) | **Declarative conditional-formatting rules**, with data bars, color scales and icon sets | MAUI 0, desktop 1, Blazor 0 | Partial: `CellStyleResolver`/`RowStyleResolver` callbacks in code; the ProgressBar column acts as a data bar; no color scales or icon sets | Add XAML-declarable rule objects (a value condition mapped to a `KumikoCellStyle`) plus drawn color-scale and icon-set cell decorations | M / later |
| <a id="sty-02"></a>STY-02 ([#399](https://github.com/TheEightBot/KumikoUI/issues/399)) | **Value-change flash**: briefly highlight cells whose value changed | MAUI 0 (+1 partial), desktop 2, Blazor 0 | Absent (live INPC updates repaint the cell without animation) | Animate a cell background for a short time when its value changes through `INotifyPropertyChanged`, with optional up and down colors for numbers, on the existing animation clock | S / later |
| <a id="sty-03"></a>STY-03 ([#384](https://github.com/TheEightBot/KumikoUI/issues/384)) | **Density presets** (compact, standard, comfortable) | MAUI 0 (+1 partial), desktop 1, Blazor 3 | Partial: row height, padding and fonts are set one by one through `KumikoStyle` | Add a `Density` option that scales row height, header height, padding and touch targets together | S / later |
| <a id="sty-04"></a>STY-04 ([#400](https://github.com/TheEightBot/KumikoUI/issues/400)) | **Per-cell borders** | MAUI 1 (+1 partial), desktop 2, Blazor 0 | Absent: grid lines are grid-wide | Add border color, width and sides to `KumikoCellStyle` and `KumikoRowStyle` | S / later |

### 20. Export

| ID | Feature: what it is | Other grids with it (of five) | KumikoUI status | Issue scope | Size / bucket (inferred) |
|---|---|---|---|---|---|
| <a id="exp-01"></a>EXP-01 ([#323](https://github.com/TheEightBot/KumikoUI/issues/323)) | **CSV export** | MAUI 2 (+2 partial), desktop 3, Blazor 5 | Spec-only #105 (Core, RFC 4180, formula-injection protection, streamed, sharing `KumikoTsvFormatter`) | Implement #105's CSV exporter and the shared export snapshot and options it needs | S / next |
| <a id="exp-02"></a>EXP-02 ([#324](https://github.com/TheEightBot/KumikoUI/issues/324)) | **Excel (XLSX) export** | MAUI 3 (+2 partial), desktop 5, Blazor 4 | Spec-only #105 (optional package, typed cells and formats; the spec recommends a hand-written streaming writer) | Implement #105's XLSX package (typed cells, number formats, column widths, frozen header, autofilter, group outline levels) | L / later |
| <a id="exp-03"></a>EXP-03 ([#340](https://github.com/TheEightBot/KumikoUI/issues/340)) | **PDF export** | MAUI 2 (+3 partial), desktop 4, Blazor 4 | Spec-only #105 (in `KumikoUI.SkiaSharp` via `SKDocument`, paginated, repeated header) | Implement #105's PDF exporter | M / later |
| <a id="exp-04"></a>EXP-04 ([#385](https://github.com/TheEightBot/KumikoUI/issues/385)) | **Per-cell export customization and styled output**: an event per exported cell, grid and conditional styles carried into the file | MAUI 2, desktop 4, Blazor 3 | Partial in spec #105: it already covers row scope (Filtered, Visible, Selected, All), explicit or hidden columns, group layout, summaries, progress and cancellation; it has no per-cell callback, and XLSX styling is limited to header fills and alignment | Add an `ExportingCell` callback (change the value, text or style, or skip the cell) and an option to carry `CellStyleResolver` output into XLSX and PDF | S / later |
| <a id="exp-05"></a>EXP-05 ([#402](https://github.com/TheEightBot/KumikoUI/issues/402)) | **Image (PNG) snapshot export** | MAUI 1, desktop 1, Blazor 0 | Absent, not in spec #105 (its non-goals exclude a pixel-exact capture) | Add `ExportToImageAsync` that renders the grid, or a row range, through `KumikoRenderer` into an `SKSurface` and encodes PNG | S / later (inferred: cheap because rendering is already Skia) |

### 21. Printing

| ID | Feature: what it is | Other grids with it (of five) | KumikoUI status | Issue scope | Size / bucket (inferred) |
|---|---|---|---|---|---|
| <a id="prt-01"></a>PRT-01 ([#386](https://github.com/TheEightBot/KumikoUI/issues/386)) | **Printing** (with preview on desktop) | MAUI 0 (+1 partial), desktop 4, Blazor 1 | Absent, not specced; #105 lists print preview as a non-goal and names PDF as the route | Add a `PrintAsync()` helper that hands the #105 PDF to the platform print service on each host (iOS/Mac Catalyst, Android, Windows; Uno WebAssembly through the browser) | M / later (after EXP-03) |

### 22. Context menu

| ID | Feature: what it is | Other grids with it (of five) | KumikoUI status | Issue scope | Size / bucket (inferred) |
|---|---|---|---|---|---|
| <a id="ctx-01"></a>CTX-01 ([#319](https://github.com/TheEightBot/KumikoUI/issues/319)) | **Built-in header (column) menu**: sort, filter, group, hide, freeze, auto-fit, chooser | MAUI 1 (+2 partial), desktop 4, Blazor 5 | Partial: `ContextMenuRequested` reports header hits; there is no menu. MAUI cannot open a native menu at a point, so the sample uses an action sheet | Add a drawn popup-menu component and a default header menu (sort ascending, descending, clear; filter; group by; hide; freeze; auto-fit; columns) with a `ColumnMenuOpening` hook to add or remove items | M / next (inferred: one component unlocks several touch gaps) |
| <a id="ctx-02"></a>CTX-02 ([#331](https://github.com/TheEightBot/KumikoUI/issues/331)) | **Built-in row/cell menu**: copy, copy with headers, edit, delete, custom items | MAUI 1 (+2 partial), desktop 4, Blazor 4 | Partial: event only (`ContextMenuRequested`, `KumikoContextTrigger.SecondaryButton`/`LongPress`); copy needs a keyboard shortcut | Ship a default drawn row menu on [CTX-01](#ctx-01)'s component, opened by right-click or long press, with item customization; it gives touch users copy | S / next |

### 23. Tooltips

| ID | Feature: what it is | Other grids with it (of five) | KumikoUI status | Issue scope | Size / bucket (inferred) |
|---|---|---|---|---|---|
| <a id="tip-01"></a>TIP-01 ([#344](https://github.com/TheEightBot/KumikoUI/issues/344)) | **Cell and header tooltips**: full text of truncated content, custom text | MAUI 1, desktop 3, Blazor 1 | Absent: no tooltip code in `src`; truncated text shows an ellipsis only | Draw a tooltip with the full text of a truncated cell or header on pointer hover (after a delay) or long press, with a per-column `TooltipSelector` | S / later |

### 24. Drag and drop

| ID | Feature: what it is | Other grids with it (of five) | KumikoUI status | Issue scope | Size / bucket (inferred) |
|---|---|---|---|---|---|
| <a id="dnd-01"></a>DND-01 ([#395](https://github.com/TheEightBot/KumikoUI/issues/395)) | **Drag rows out of the grid**: to another grid, another control or another app | MAUI 0 (+2 partial), desktop 3, Blazor 4 | Absent: row drag reorders within one grid only | Add drag-out through the host drag-and-drop APIs (a data package with the items and TSV) and drop-in from another `KumikoDataGrid`, with `RowDragStarting`/`RowsDropped` events | L / later |
| <a id="dnd-02"></a>DND-02 ([#371](https://github.com/TheEightBot/KumikoUI/issues/371)) | **Drag several selected rows at once** | MAUI 1, desktop 2, Blazor 3 | Absent: `RowReorderedEventArgs` carries one `DataItem` | Let a row drag carry every selected row, keep their relative order on drop, and report all of them in `RowReordered` | M / later |
| <a id="dnd-03"></a>DND-03 ([#396](https://github.com/TheEightBot/KumikoUI/issues/396)) | **Drag rows between groups** (the drop changes the group key) | MAUI 2, desktop 1, Blazor 0 | Absent by design: `KumikoReorderResult.NotSupportedAcrossGroups` | Allow a drop into another group when the group key is writable, by setting the key through the column setter and recomputing group summaries | M / later |

### 25. State persistence

| ID | Feature: what it is | Other grids with it (of five) | KumikoUI status | Issue scope | Size / bucket (inferred) |
|---|---|---|---|---|---|
| <a id="sta-01"></a>STA-01 ([#354](https://github.com/TheEightBot/KumikoUI/issues/354)) | **Fuller saved state**: expanded groups, selection, scroll position, summaries | MAUI 1 (+2 partial), desktop 3, Blazor 4 | Partial: `KumikoLayoutState` saves columns, sort, column filters and grouping; README says predicate filters, group selectors, expanded groups, selection, scroll position and summaries are not saved | Add opt-in sections to `KumikoLayoutState` (version 2) for expanded group paths, selected item keys, scroll offsets and summary rows | S / later |
| <a id="sta-02"></a>STA-02 ([#411](https://github.com/TheEightBot/KumikoUI/issues/411)) | **Automatic persistence**: the grid saves and restores itself through a storage provider | MAUI 0, desktop 0, Blazor 2 | Absent (the app writes the JSON) | Add an optional `LayoutStateStore` (key plus storage interface) that saves on change and restores on load | S / skip (inferred: a few lines of app code) |

### 26. Accessibility, RTL and localization

| ID | Feature: what it is | Other grids with it (of five) | KumikoUI status | Issue scope | Size / bucket (inferred) |
|---|---|---|---|---|---|
| <a id="a11y-01"></a>A11Y-01 ([#338](https://github.com/TheEightBot/KumikoUI/issues/338)) | **Per-cell accessibility tree**: screen readers move through headers, rows and cells | MAUI 0 (+3 partial), desktop 2, Blazor 4 | Spec-only #79 (`IKumikoSemanticsProvider`; WinUI `IGridProvider`/`ITableProvider`, iOS `UIAccessibilityContainer`, Android `ExploreByTouchHelper`, WASM ARIA). Today the grid is one element with announcements | Implement #79 on each host, starting with WinUI and WebAssembly where Uno already has an automation peer | L / later (inferred: pull forward if compliance is a release goal) |
| <a id="a11y-02"></a>A11Y-02 ([#349](https://github.com/TheEightBot/KumikoUI/issues/349)) | **Right-to-left layout**: mirrored columns, frozen panes and glyphs | MAUI 0 (+3 partial), desktop 1, Blazor 3 | Spec-only #80 (the canvas is forced left-to-right under RTL ancestors, #228); complex-script shaping is spec-only #111 | Implement #80 mirroring, and #111 HarfBuzz shaping so Arabic and Hebrew text draws correctly | L / later |
| <a id="a11y-03"></a>A11Y-03 ([#367](https://github.com/TheEightBot/KumikoUI/issues/367)) | **OS high-contrast and text-size adaptation** | MAUI 0 (+1 partial), desktop 1, Blazor 2 | Partial: a HighContrast theme exists but is not selected automatically; fonts ignore the OS text size (README "Accessibility") | Follow the OS high-contrast setting (as `FollowSystemTheme` does for dark mode) and scale fonts and row heights with the OS text-size setting | M / later |
| <a id="a11y-04"></a>A11Y-04 ([#368](https://github.com/TheEightBot/KumikoUI/issues/368)) | **Shipped translations** of the built-in strings | MAUI 0 (+1 partial), desktop 2, Blazor 0 | Partial: every string is localizable through `KumikoStrings`, but only English ships | Ship `KumikoStrings` presets for the most requested languages, selected from `KumikoSource.Culture` | S / later |

### 27. Touch gestures

| ID | Feature: what it is | Other grids with it (of five) | KumikoUI status | Issue scope | Size / bucket (inferred) |
|---|---|---|---|---|---|
| <a id="tch-01"></a>TCH-01 ([#329](https://github.com/TheEightBot/KumikoUI/issues/329)) | **Swipe row actions**: leading and trailing swipe items, full swipe | MAUI 2, desktop 0, Blazor 0 | Absent: no swipe API in Core | Add `LeadingSwipeItems`/`TrailingSwipeItems` (drawn buttons with commands), full-swipe execution, and gesture arbitration with horizontal scrolling and row drag | M / next (inferred: core mobile idiom) |
| <a id="tch-02"></a>TCH-02 ([#398](https://github.com/TheEightBot/KumikoUI/issues/398)) | **Directional scroll lock and scroll modes** | MAUI 2, desktop 0, Blazor 0 | Absent: `ScrollSettings` has no axis-lock or over-scroll option | Add `ScrollSettings.AxisLock` (lock to the dominant axis of a pan) and an over-scroll/bounce option | S / later |
| <a id="tch-03"></a>TCH-03 ([#412](https://github.com/TheEightBot/KumikoUI/issues/412)) | **Pinch or Ctrl+wheel zoom** of grid content | MAUI 0 (+1 partial), desktop 1, Blazor 0 | Absent | Scale fonts, row heights and column widths with pinch and Ctrl+wheel, within limits | M / skip (inferred: OS zoom and A11Y-03 cover most of the need) |
| <a id="tch-04"></a>TCH-04 ([#397](https://github.com/TheEightBot/KumikoUI/issues/397)) | **Pointer hover events** for cells and rows | MAUI 2, desktop 1, Blazor 0 | Partial: a hover overlay is drawn (`HoverOverlayColor`), but there is no hover event | Raise `CellPointerEntered`/`CellPointerExited` with the hit-test result on pointer hosts | S / later |

### 28. Performance features

No separate gaps. Data virtualization ([LOD-04](#lod-04)) and server-side operations ([DAT-04](#dat-04)) are the only performance features of the other grids that KumikoUI lacks. See [Where KumikoUI is ahead](#3-where-kumikoui-is-ahead).

### 29. Charts and sparklines in cells

| ID | Feature: what it is | Other grids with it (of five) | KumikoUI status | Issue scope | Size / bucket (inferred) |
|---|---|---|---|---|---|
| <a id="cht-01"></a>CHT-01 ([#401](https://github.com/TheEightBot/KumikoUI/issues/401)) | **Sparkline / mini-chart cells** | MAUI 0 (+3 partial), desktop 0, Blazor 2 | Absent: the ProgressBar column is the only graphical cell; anything else needs a custom `ICellRenderer` | Add a drawn `Sparkline` column type (line, column, win/loss) that reads an `IEnumerable<double>` value, using `IDrawingContext` | S / later (inferred: none of the other grids has a built-in type, so it would differentiate cheaply) |

### 30. Other

| ID | Feature: what it is | Other grids with it (of five) | KumikoUI status | Issue scope | Size / bucket (inferred) |
|---|---|---|---|---|---|
| <a id="oth-01"></a>OTH-01 ([#394](https://github.com/TheEightBot/KumikoUI/issues/394)) | **Overridable command framework**: built-in actions exposed as commands that apps can invoke or replace | MAUI 2, desktop 3, Blazor 0 | Partial: commands mirror events (`RowTappedCommand`, `SortChangedCommand`, `CellValueChangedCommand`, and others), but built-in actions such as sort, filter, edit, expand and copy cannot be intercepted or invoked as commands | Expose built-in grid actions as named commands that apps can execute from code and override (run custom logic, then optionally call the default) | M / later |

---

## 3. Where KumikoUI is ahead

These are features KumikoUI has today that most of the five product lines do not document on MAUI.

- **Uno Platform.** KumikoUI's MAUI and Uno controls expose the same members. None of the five product lines documents a released Uno grid; one has only alpha or beta trial packages with no documentation.
- **Touch column resize and reorder.** On MAUI, other grids' resize is often desktop-only or absent from their member lists. KumikoUI has a 24 px touch resize grip and long-press header reorder (Uno Android reorder is still open, #276).
- **Keyboard navigation on every platform with a hardware keyboard.** Other grids document MAUI keyboard support for Windows and Mac Catalyst only, or not at all.
- **Row drag-and-drop reorder.** Two of the five document it on MAUI; one more has it in its API reference only.
- **Clipboard copy.** Only one of the five documents clipboard support on MAUI.
- **Layout persistence** (versioned, AOT-safe JSON). One of the five documents it on MAUI; one more claims it only on a product page.
- **Sticky group headers.** Not documented on MAUI by any of the five; one has frozen group captions on desktop only.
- **Right-frozen columns, multi-level grouping and group footers on MAUI.** Other MAUI grids commonly freeze left only, or group one level with no group footers.
- **Action-button and image columns on MAUI.** Several MAUI grids have neither a command column nor an image column, or offer swipe items instead.
- **Screen-reader announcements.** These cover the current cell, sort, edit and validation. Other grids document at most an `AutomationId` on MAUI. This is not a per-cell tree ([A11Y-01](#a11y-01)).
- **Narrow-screen frozen-pane unpinning** (`MaxFrozenColumnsWidthRatio`). No catalog records an equivalent **(inferred: absence of evidence)**.
- **Background (off-UI-thread) sort, filter, group and summaries, with an allocation-free render loop enforced in CI.** No MAUI grid documents an equivalent; the closest desktop feature is a server mode **(inferred: absence of evidence)**.

## 4. Out of scope / probably skip

| Item | Why skip (inferred) |
|---|---|
| AI features: natural-language assistant, semantic search, AI templates, anomaly and duplicate detection, predictive entry, AI coding-agent skills | Ties a rendering library to an LLM service. Better served by app code over the existing filter, sort and selection APIs |
| Pivot grid | A separate product with its own engine (now planned as its own suite control, see [ROADMAP](../ROADMAP.md)) |
| Card view, carousel, 3D flow views | Separate view types; [HDR-03](#hdr-03)'s stacked card layout covers the mobile need |
| Spreadsheet-style grids: unbound cell grid, fill handle/AutoFill, Excel import, formula integration | Off mission: KumikoUI is a data-bound grid, not a spreadsheet |
| Transposed grid (items as columns) | Niche layout |
| Built-in grid toolbar | Apps compose toolbars from host controls bound to grid APIs |
| Word, RTF, HTML/MHT, TXT and XPS export | Low demand once CSV, XLSX and PDF ship. HTML could reuse the CSV pipeline later |
| Inking and pen support | Niche desktop input |
| Data-source walkthroughs: XML, DataSet relations, WCF, EF, gRPC | App data-layer concerns; [DAT-02](#dat-02) and [DAT-04](#dat-04) cover the grid side |
| Design-time tooling and visual designers | IDE investment outside the library |
| Blazor-in-MAUI hosting | A different stack |
| Platform visual effects (glass materials) | A platform visual trend; themes can approximate it |
| Scrollbar annotations, runtime conditional-formatting manager, data navigator, legacy UI test framework support | Desktop-legacy features |
| Regular-expression filter, imperial era dates, Xamarin.Forms migration guides | Niche or not applicable |

## 5. Caveats

- **"Not documented" is not "absent".** Every count records what a product line's docs, API reference, samples or product pages show. A missing count means the researcher found no documentation, not that the feature cannot be built. Counts in [LOD-06](#lod-06) (scrollbars) are the clearest under-count.
- **Desktop counts merge WinUI and WPF.** A desktop count can mean WPF only, which is common. The catalogs keep the per-platform detail.
- **Documentation depth differs.** One product line has no native MAUI grid (its MAUI marks are the hosted Blazor grid, counted as partial). Another has thin MAUI docs, so many of its marks are API-reference or product-page claims, counted as partial, and two of those claims contradict its API. Another's WinUI suite is discontinued and was checked at table-of-contents level only, so its desktop marks are effectively WPF. Another documents MAUI export only through KB articles that build files by hand, counted as partial. Another has two drifting documentation trees.
- **Cross-check with `docs/release-readiness/07-external-research.md` (October 2026).** Several gaps it ranked have since shipped and are not listed here: column reorder, a validation UI, built-in string localization, clipboard copy, `ScrollTo*`, the context-request event and multi-aggregate summaries. It also counted tree grids, search-as-you-type and tooltips as rare (0 or 1 of 7 products). The newer catalogs find them on MAUI in three of the five product lines (tree grid and search; tooltips in one). The difference comes from wider doc coverage, not from new releases **(inferred)**.
- **KumikoUI status** comes from `main` at `4c2be0e`. "Spec-only" designs are drafts awaiting review. Their GitHub issues (#79, #80, #102 to #111) are closed as "spec delivered", and no implementation issue exists yet. A few statuses were confirmed by grepping `src`: no `DataAnnotations` use, no header text wrapping, no grouped-column hiding, no selection-changing cancel, a single `DataItem` in `RowReorderedEventArgs`, and no scroll axis lock. Each is named in its row.
- **Ranking, sizes and buckets are judgments (inferred).** Ranking counts product lines, not market share.

## 6. References

**KumikoUI sources** (at `4c2be0e`):

- `README.md` (Performance, Live Data, Threading, Keyboard, Context menus, Saving and restoring the layout, Accessibility, FAQ) and `CHANGELOG.md` (Unreleased, 1.0.0-preview.1)
- `src/KumikoUI.Core/PublicAPI.Unshipped.txt`, `src/KumikoUI.Maui/PublicAPI.Unshipped.txt`, `src/KumikoUI.Uno/PublicAPI.Unshipped.txt`, `src/KumikoUI.SkiaSharp/PublicAPI.Unshipped.txt`
- Specs: `docs/specs/79-accessibility-tree.md`, `80-right-to-left.md`, `102-variable-row-height.md`, `103-row-details.md`, `104-incremental-loading.md`, `105-export.md`, `106-column-chooser-and-select-column.md`, `107-paging-and-row-sources.md`, `108-cell-selection.md`, `109-pinning-stacked-headers-merging.md`, `111-harfbuzz-shaping.md`
- Earlier comparison: `docs/release-readiness/07-external-research.md` (sections 1.2 and 1.3)
- GitHub references: #276 (open: Uno Android touch column reorder), #228 (the canvas forced left-to-right under RTL ancestors)
