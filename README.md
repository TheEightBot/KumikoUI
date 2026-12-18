<p align="center">
  <img src="images/logo.svg" alt="KumikoUI logo" width="120" />
  <h1 align="center">KumikoUI DataGrid</h1>
  <p align="center">
    A canvas-drawn DataGrid for .NET MAUI and the Uno Platform: one SkiaSharp engine, the same grid on every head.
  </p>
  <p align="center">
    <a href="#getting-started">Getting Started</a> ·
    <a href="#columns">Columns</a> ·
    <a href="#sorting-and-filtering">Sorting &amp; Filtering</a> ·
    <a href="#grouping">Grouping</a> ·
    <a href="#editing">Editing</a> ·
    <a href="#theming-and-styling">Theming</a> ·
    <a href="#keyboard">Keyboard</a> ·
    <a href="#faq">FAQ</a>
  </p>
  <p align="center">
    <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet" />
    <img alt="SkiaSharp" src="https://img.shields.io/badge/SkiaSharp-4.159.0-ff6b6b" />
    <img alt="Hosts" src="https://img.shields.io/badge/hosts-.NET%20MAUI%20%7C%20Uno%20Platform-512BD4" />
    <img alt="Platforms" src="https://img.shields.io/badge/platforms-iOS%20%7C%20Android%20%7C%20macOS%20%7C%20Windows%20%7C%20Linux%20%7C%20WebAssembly-blue" />
    <img alt="License" src="https://img.shields.io/badge/license-MIT-green" />
    <a href="https://scorecard.dev/viewer/?uri=github.com/TheEightBot/KumikoUI"><img alt="OpenSSF Scorecard" src="https://api.scorecard.dev/projects/github.com/TheEightBot/KumikoUI/badge" /></a>
  </p>
  <p align="center">
    <a href="https://www.nuget.org/packages/KumikoUI.Maui"><img alt="KumikoUI.Maui on NuGet" src="https://img.shields.io/nuget/vpre/KumikoUI.Maui?label=KumikoUI.Maui&color=512BD4" /></a>
    <a href="https://www.nuget.org/packages/KumikoUI.Uno"><img alt="KumikoUI.Uno on NuGet" src="https://img.shields.io/nuget/vpre/KumikoUI.Uno?label=KumikoUI.Uno&color=512BD4" /></a>
    <a href="https://www.nuget.org/packages/KumikoUI.SkiaSharp"><img alt="KumikoUI.SkiaSharp on NuGet" src="https://img.shields.io/nuget/vpre/KumikoUI.SkiaSharp?label=KumikoUI.SkiaSharp&color=512BD4" /></a>
    <a href="https://www.nuget.org/packages/KumikoUI.Core"><img alt="KumikoUI.Core on NuGet" src="https://img.shields.io/nuget/vpre/KumikoUI.Core?label=KumikoUI.Core&color=512BD4" /></a>
  </p>
</p>

---

Each grid is one SkiaSharp canvas. Cells, headers, editors, the filter popup, pickers and the grouping panel are drawn by `KumikoUI.Core`, so a grid looks the same on every platform. The host controls add what a canvas can't do: a connection to the platform's text input (keyboard, soft keyboard and input methods), the platform's pointer and gesture events, and the mouse cursor. It scrolls by touch, mouse wheel, trackpad and keyboard, and draws overlay scroll bars that show while it scrolls; with a mouse they drag and page ([Scroll bars](#scroll-bars)).

<p align="center">
  <img src="images/main.png" alt="KumikoUI DataGrid showing every column type" width="100%" />
</p>

## Contents

- [Features](#features)
- [Packages](#packages)
- [Supported platforms](#supported-platforms)
- [Getting Started](#getting-started)
- [Columns](#columns)
- [Row Sources](#row-sources)
- [Action Button Columns](#action-button-columns)
- [Sorting and Filtering](#sorting-and-filtering)
- [Grouping](#grouping)
- [Summaries](#summaries)
- [Editing](#editing)
- [Validation](#validation)
- [Localization](#localization)
- [Selection](#selection)
- [Keyboard](#keyboard)
- [Exporting](#exporting)
- [Row Drag and Drop](#row-drag-and-drop)
- [Theming and Styling](#theming-and-styling)
- [Host Properties, Commands & Events](#host-properties-commands--events)
- [Custom Fonts](#custom-fonts)
- [Icons](#icons)
- [Scrolling](#scrolling)
- [Incremental Loading](#incremental-loading)
- [Remote Data](#remote-data)
- [Tree Grid](#tree-grid-experimental)
- [Paging](#paging)
- [Data Virtualization](#data-virtualization)
- [Empty View](#empty-view)
- [Performance](#performance)
- [Live Data](#live-data)
- [Native AOT and Trimming](#native-aot-and-trimming)
- [Accessibility](#accessibility)
- [FAQ](#faq)
- [Architecture](#architecture)
- [Sample Applications](#sample-applications)
- [Contributing](#contributing)
- [License](#license)

---

## Features

Items after *1.1:* are new in 1.1 and ship in the `1.1.0-preview.2` prerelease, not in the stable 1.0.x packages ([Packages](#packages)).

| Area | What you get |
|---|---|
| Hosts | `KumikoDataGrid` for .NET MAUI and for the Uno Platform, with the same properties, commands and events |
| Rendering | Only visible rows and columns are drawn; steady-state frames allocate nothing in the managed render loop; sorting, filtering and grouping of 10,000 rows or more run on a background thread ([Performance](#performance)) |
| Column types | Text, Numeric, Boolean (optionally three-state), Date, ComboBox, Picker, Image, ProgressBar, Template (custom renderers such as the built-in action buttons); *1.1:* Time, DateTime, Hyperlink, Sparkline |
| Column layout | Fixed, Star and Auto (fitted to content) sizing; headers fit unless you set a width; resize by dragging or double-click auto-fit; wrapping text cells; drag a header to reorder; freeze columns left or right and rows at the top; save and restore the layout as JSON; *1.1:* [stacked headers](#stacked-column-headers), generated and computed columns, a column chooser, freezing by the user, rows frozen at the bottom, saving and restoring the layout automatically |
| Sorting | Header tap cycles through a type-aware first direction, the opposite direction and none; Shift or Ctrl adds columns to a multi-column sort |
| Filtering | Filter popup per column with search, a value checklist, sort rows and OK / Cancel / Clear; programmatic predicate and column filters; *1.1:* condition and predefined filters in the popup, a customizable value list or a popup of your own, a [filter row](#filter-row) under the headers that filters as you type, a [filter panel](#filter-panel) that says what is filtered, with Clear All, filter expressions across columns, and grid-wide search with match highlighting, next / previous navigation and a drawn search panel ([Searching](#searching)) |
| Grouping | Nested groups, expand and collapse, sticky group headers, a grouping panel with chips; *1.1:* custom group headers, groups sorted by a summary, hiding the grouped columns |
| Summaries | Table (top or bottom, bottom pinned as a footer by default), group and caption summaries: Sum, Average, Count, Min, Max, Custom; *1.1:* StdDev, StdDevPop, Var, VarPop, DistinctCount, custom summary cells, summaries chosen at runtime |
| Editing | Text, numeric, date, combo box, picker and custom editors; edit triggers per grid and per column; typed conversion and validation with messages; *1.1:* input masks, validators and formatters on text editors, lookup drop-downs and auto-complete, per-cell read-only rules, editing a row as a whole, a new-item row, a form edit mode, validation attributes, deleting rows, [undo and redo](#undo-and-redo) |
| Selection | None, Single, Multiple, Extended; item-based, so it survives sort, filter and regrouping; MVVM-bindable; *1.1:* [cells and ranges of cells](#selecting-cells), a selection column, rules for which items can be selected |
| Rows | Drag and drop reorder by handle or by row; *1.1:* fixed or auto row height sized to wrapped text, with a per-row height resolver ([Row height](#row-height)), rows resized by dragging, pinned rows, details panels under rows ([Row details](#row-details)), swipe actions |
| Interaction | Hover and pressed feedback, short transitions (group expand and collapse, column drag), momentum presets for iOS, Android and desktop, optional haptics, and a context-menu event; every timing is listed in [docs/INTERACTION.md](docs/INTERACTION.md); *1.1:* a drawn [column menu](#column-menu) and [row menu](#row-menu), [tooltips](#tooltips) for truncated text, [remappable keys](#remapping-keys), [pointer enter and exit](#pointer-enter-and-exit) events for cells |
| Scrolling | Touch, wheel, trackpad and keyboard; `ScrollToRow`, `ScrollToItem` and `ScrollToColumn`; bindable `VerticalOffset` and `HorizontalOffset`; a `Scrolled` event; *1.1:* overlay scroll bars that fade, drag and page; optional content zoom with pinch and Ctrl/Cmd + wheel; pull to refresh |
| Clipboard | Ctrl/Cmd+C copies the selected rows as tab-separated text; copy, cut and paste work in editors; *1.1:* pasting into cells, cutting and clearing cells |
| Exporting | *1.1:* CSV, Excel (`KumikoUI.Export.Excel`), PDF and PNG image export, and printing ([Exporting](#exporting)) |
| Theming | Light, Dark and HighContrast presets, bindable, following the system light/dark setting by default; every color, font and size on `KumikoStyle`; per-cell and per-row style resolvers; *1.1:* [conditional formatting](#conditional-formatting), cell and row borders, following the system's contrast and text size |
| Icons | Every built-in glyph (sort arrows, filter buttons, chevrons, check marks, editor buttons) drawn by a replaceable icon provider: the built-in vector set, an icon font such as Material Icons, or your own drawing ([Icons](#icons)) |
| Localization | `KumikoStrings` for every built-in text, `Culture` for formatting, parsing and ordering; *1.1:* translations for 8 languages included |
| Accessibility | The grid is one element with a name, a hint and announcements; *1.1:* screen readers move through its headers, rows and cells, on by default where the platform allows ([Accessibility](#accessibility)) |
| Data | `ObservableCollection` and `INotifyPropertyChanged`, nested property paths, heterogeneous item types; *1.1:* dictionary, `ExpandoObject` and `DynamicObject` rows, `DataTable` and `DataView` (`KumikoUI.Data`), changes from other threads, [incremental loading](#incremental-loading), [remote data](#remote-data), [paging](#paging), [data virtualization](#data-virtualization), an [empty view](#empty-view), a drawn [busy indicator](#busy-indicator), [skeleton rows](#skeleton-rows) and [flashing changed values](#flashing-changed-values) |
| Tree grid | *1.1, experimental (`KUMIKOEXP002`):* `KumikoTreeGrid` shows hierarchical rows from child collections or a flat list of ids, with the grid's columns, sorting, filtering, selection and editing ([Tree Grid](#tree-grid-experimental)) |
| AOT | Packages are `IsAotCompatible`; source-generated accessors (`[KumikoGridItem]`) or per-column delegates |

---

## Packages

| Package | Contains | Install it when |
|---|---|---|
| [`KumikoUI.Maui`](https://www.nuget.org/packages/KumikoUI.Maui) | `KumikoDataGrid` for .NET MAUI, `UseKumikoUI()`, `MauiActionButtonDefinition` | you build a .NET MAUI app |
| [`KumikoUI.Uno`](https://www.nuget.org/packages/KumikoUI.Uno) | `KumikoDataGrid` for the Uno Platform (WinUI API), `UnoActionButtonDefinition`, `KumikoFonts` | you build an Uno Platform app |
| [`KumikoUI.SkiaSharp`](https://www.nuget.org/packages/KumikoUI.SkiaSharp) | `SkiaDrawingContext`, `SkiaResourceCache`, `SkiaFontRegistrar`; `KumikoPdfExporter`, `ExportToPdfAsync`, `KumikoImageExporter` (new in 1.1) | you host the engine on your own SkiaSharp surface, or export to PDF (the host packages reference it) |
| [`KumikoUI.Core`](https://www.nuget.org/packages/KumikoUI.Core) | Data, layout, rendering, input and editing engine; models and themes; the `[KumikoGridItem]` source generator | always (the other packages reference it); it has no UI framework or SkiaSharp dependency |
| [`KumikoUI.Export.Excel`](https://www.nuget.org/packages/KumikoUI.Export.Excel) | `KumikoXlsxExporter`, `ExportToExcelAsync` (new in 1.1) | you export the grid to Excel (`.xlsx`), see [Exporting](#exporting) |
| [`KumikoUI.Data`](https://www.nuget.org/packages/KumikoUI.Data) | `KumikoDataTable`, `KumikoDataRowViewAccessorProvider` (new in 1.1) | you show `DataTable` data (a `DataView`), see [DataTable and DataView](#datatable-and-dataview) |

All the packages share one version, and each depends on the exact version of the others. The current stable version is `1.0.2`; `1.1.0-preview.2` is the second preview of 1.1, installed with `--prerelease` or an explicit version ([release notes](docs/release/1.1.0-preview.2-release-notes.md)). This README describes 1.1. From 1.0.0 on, the public API follows the compatibility rules in [docs/VERSIONING.md](docs/VERSIONING.md): a breaking change waits for the next major. New controls and hosts can ship in a stable release before their API is final: they are marked experimental, using one needs a one-line suppression of its `KUMIKOEXP` id, and their API can change in any minor release ([experimental API](docs/VERSIONING.md#experimental-api)). Release notes are in the [CHANGELOG](CHANGELOG.md) and [docs/release/1.0.0-release-notes.md](docs/release/1.0.0-release-notes.md).

---

## Supported platforms

All packages target **.NET 10** and **SkiaSharp 4.159.0**.

The table below is the shipped datagrid. KumikoUI is growing into a control suite on more frameworks: the status of every control on every framework is in the [support matrix](docs/SUPPORT-MATRIX.md), and the plan is in the [roadmap](docs/ROADMAP.md).

| Package | Platform (target framework) | Minimum OS | App build host | Verification |
|---|---|---|---|---|
| KumikoUI.Core, KumikoUI.SkiaSharp | any .NET 10 runtime (`net10.0`) | — | any OS | Unit tests in CI |
| KumikoUI.Maui | iOS (`net10.0-ios`) | 17.0 | macOS (Xcode) | CI build; the 1.1.0-preview.2 device tests pass on iPhone and iPad simulators, as the 1.0 device suite did (iPhone 106 of 106, iPad 104 of 105, 1 skipped) |
| KumikoUI.Maui | Mac Catalyst (`net10.0-maccatalyst`) | 17.0 (macOS 14+) | macOS (Xcode) | CI build; the 1.1.0-preview.2 device tests pass, as the 1.0 device suite did (106 of 106 on macOS 27) |
| KumikoUI.Maui | Android (`net10.0-android`) | API 24 (Android 7.0) | any OS | CI build; the 1.1.0-preview.2 device tests pass on an Android emulator, as the 1.0 device suite did (106 of 106 on an Android 15 emulator, including the hardware (GPU) surface and Gboard composition); not yet run on a physical phone |
| KumikoUI.Maui | Windows (`net10.0-windows10.0.19041.0`) | 10.0.19041 | Windows | CI build only; not yet run on a device (#557) |
| KumikoUI.Uno | Desktop: Windows, macOS, Linux (`net10.0-desktop`) | as .NET 10 | any OS | CI build; the 1.1.0-preview.2 device tests pass on macOS; checked by hand with real input on macOS, Windows and Linux (X11) in the 1.0 passes, except IME composition with a real keyboard (#546) and, on Linux, the wheel and following the system theme. Screen readers: the grid is exposed through UI Automation on Windows, reaches VoiceOver on macOS only on the first page shown (#277, in Uno's macOS bridge), and is a plain panel on Linux AT-SPI (#287) |
| KumikoUI.Uno | WebAssembly (`net10.0-browserwasm`) | current evergreen browsers | any OS (`wasm-tools` workload) | CI build (trimmed publish); the 1.1.0-preview.2 device tests pass in Chrome; checked interactively in Chromium, including 100,000 rows |
| KumikoUI.Uno | iOS (`net10.0-ios`) | 17.0 | macOS (Xcode) | CI build; the 1.1.0-preview.2 device tests pass on an iPhone simulator |
| KumikoUI.Uno | Android (`net10.0-android`) | API 24 (Android 7.0) | any OS | CI build; the 1.1.0-preview.2 device tests pass on an Android emulator (one check intermittent); checked on an Android 15 emulator in the 1.0 pass, including Gboard composition; not yet run on a physical phone |
| KumikoUI.Uno | Windows App SDK (`net10.0-windows10.0.26100`) | 10.0.19041 | Windows | CI build; checked by hand in a Windows virtual machine on 2026-12-02 (1.0 code); the 1.1 previews have not been run on Windows (#557) |

"App build host" is where an app for that head can be built; the libraries themselves are compiled and packed for every head on Windows in CI. "CI build" means compiled and packed in CI. The 1.0 device results come from the verification passes of 2026-11-13 (both hosts), 2026-11-17 and 2026-12-01 to 2026-12-02 (Uno desktop and Windows App SDK) and are written up, with their known issues, in [docs/maui-verification.md](docs/maui-verification.md) and [docs/uno/verification.md](docs/uno/verification.md); the device tests of 1.1.0-preview.2 are in its [release notes](docs/release/1.1.0-preview.2-release-notes.md#testing). KumikoUI.Uno has no Mac Catalyst head: Uno serves macOS through the desktop head.

The open KumikoUI.Uno verification items are the macOS accessibility tree (#277), the Linux AT-SPI table role (#287) and IME composition on the desktop head with a real keyboard (#546). What 1.1 still needs checked before a stable release (Windows, screen readers used by a person, physical devices) is tracked in #557.

**Minimum OS versions** are defined once in `Directory.Build.props` (`KumikoMin*Version`) and apply to every library, sample and head. They are re-baselined at each .NET major release, and every change is called out as breaking in the [CHANGELOG](CHANGELOG.md).

---

## Getting Started

The grid, its columns and its options are the same on both hosts. What differs is the package, the startup code and the XAML namespace:

| | .NET MAUI | Uno Platform |
|---|---|---|
| Package | `KumikoUI.Maui` | `KumikoUI.Uno` |
| Startup | `builder.UseKumikoUI()` in `MauiProgram` (required: it registers SkiaSharp's MAUI handlers and passes `ConfigureFonts` aliases to the grid) | no startup call |
| App project | — | `<SkiaSharpVersion>4.159.0</SkiaSharpVersion>` and the `SkiaRenderer` Uno feature |
| Control namespace | `clr-namespace:KumikoUI.Maui;assembly=KumikoUI.Maui` | `using:KumikoUI.Uno` |
| Models namespace | `clr-namespace:KumikoUI.Core.Models;assembly=KumikoUI.Core` | `using:KumikoUI.Core.Models` |
| Two-way bindings | default for the selection properties | set `Mode=TwoWay` explicitly (WinUI bindings default to one-way) |
| Custom fonts | `ConfigureFonts` aliases, or `SkiaFontRegistrar` | `KumikoFonts` (wraps `SkiaFontRegistrar`) |

### .NET MAUI

1. Add the package (it brings in `KumikoUI.Core` and `KumikoUI.SkiaSharp`):

   ```shell
   dotnet add package KumikoUI.Maui
   ```

   The packages depend on each other at their exact version, so a mismatched set does not restore.

2. Register KumikoUI in `MauiProgram.cs`:

   <!-- snippet: maui -->
   ```csharp
   using KumikoUI.Maui;

   public static class MauiProgram
   {
       public static MauiApp CreateMauiApp()
       {
           var builder = MauiApp.CreateBuilder();
           builder
               .UseMauiApp<App>()
               .UseKumikoUI(); // registers the SkiaSharp handlers the grid's canvas needs

           return builder.Build();
       }
   }
   ```

   A `KumikoDataGrid` attached to a handler without this call throws an exception that says so. `UseSkiaKumikoUI()` from earlier versions was removed in 1.0; call `UseKumikoUI()`.

3. Declare the grid. The XAML is the same as on Uno once the `kumiko` and `core` prefixes are declared:

   ```xml
   <ContentPage xmlns="http://schemas.microsoft.com/dotnet/2021/maui"
                xmlns:x="http://schemas.microsoft.com/winfx/2009/xaml"
                xmlns:kumiko="clr-namespace:KumikoUI.Maui;assembly=KumikoUI.Maui"
                xmlns:core="clr-namespace:KumikoUI.Core.Models;assembly=KumikoUI.Core">

       <kumiko:KumikoDataGrid x:Name="kumiko"
                              ItemsSource="{Binding Employees}"
                              RowHeight="36"
                              HeaderHeight="40">
           <core:KumikoColumn Header="Name" PropertyName="Name" Width="180" />
           <core:KumikoColumn Header="Age" PropertyName="Age" Width="80"
                              ColumnType="Numeric" TextAlignment="Right" />
           <core:KumikoColumn Header="Active" PropertyName="IsActive" Width="80"
                              ColumnType="Boolean" />
       </kumiko:KumikoDataGrid>

   </ContentPage>
   ```

> **iOS and Mac Catalyst:** current Apple OS versions (macOS 27 and iOS 27 with the Xcode 27 toolchain) terminate an app at launch if it has not adopted the UIScene lifecycle. New .NET MAUI templates already include it: a `UIApplicationSceneManifest` in `Platforms/iOS/Info.plist` and `Platforms/MacCatalyst/Info.plist`, and a `SceneDelegate` class deriving from `MauiUISceneDelegate`. If your app was created from an older template, copy these from a fresh `dotnet new maui`. See `samples/SampleApp.Maui/Platforms` for a working setup.

### Uno Platform

1. Add the package:

   ```shell
   dotnet add package KumikoUI.Uno
   ```

2. In the app project, make Uno use the SkiaSharp major KumikoUI is built with, and turn on the SkiaSharp canvas (Uno.Sdk defaults to SkiaSharp 3.x, and the app must resolve one SkiaSharp major):

   <!-- snippet: skip project file fragment, not C# or XAML -->
   ```xml
   <PropertyGroup>
     <SkiaSharpVersion>4.159.0</SkiaSharpVersion>
     <UnoFeatures>
       SkiaRenderer;
     </UnoFeatures>
   </PropertyGroup>

   <!-- Windows App SDK head only: the SkiaRenderer feature does not add the WinUI SkiaSharp views -->
   <ItemGroup Condition="$(TargetFramework.Contains('-windows'))">
     <PackageReference Include="SkiaSharp.Views.WinUI" Version="4.159.0" />
   </ItemGroup>
   ```

   KumikoUI.Uno is built with Uno.Sdk 7 (`7.0.22` in `global.json`); SkiaSharp 4.159.0 needs Uno.Sdk 7. On Uno.Sdk 7.0.22 the app may also need explicit `HarfBuzzSharp.NativeAssets.*` references at 15.0.0.100 for its heads, because the SDK adds them at 14.4.0.100 and restore fails with NU1605. `samples/SampleApp.Uno/SampleApp.Uno.csproj` is a complete, working project file, these references included.

3. Declare the grid. Uno needs no startup call:

   ```xml
   <Page xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
         xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
         xmlns:kumiko="using:KumikoUI.Uno"
         xmlns:core="using:KumikoUI.Core.Models">

       <kumiko:KumikoDataGrid x:Name="kumiko"
                              ItemsSource="{Binding Employees}"
                              RowHeight="36"
                              HeaderHeight="40">
           <core:KumikoColumn Header="Name" PropertyName="Name" Width="{kumiko:KumikoFloat Value=180}" />
           <core:KumikoColumn Header="Age" PropertyName="Age" Width="{kumiko:KumikoFloat Value=80}"
                              ColumnType="Numeric" TextAlignment="Right" />
           <core:KumikoColumn Header="Active" PropertyName="IsActive" Width="{kumiko:KumikoFloat Value=80}"
                              ColumnType="Boolean" />
       </kumiko:KumikoDataGrid>

   </Page>
   ```

   `{kumiko:KumikoFloat Value=...}` sets the `float` sizes of Core objects such as `KumikoColumn.Width`. The Windows App SDK head's XAML parser cannot convert text to a `float` and fails to load the page with a plain `Width="180"`; the other heads accept either form. The markup extension (`KumikoFloatExtension`) is new in 1.1; on 1.0.x, set these values in code for that head, for example `column.Width = 180;` (#538). See [docs/uno/README.md](docs/uno/README.md#use-the-grid).

### Code samples in this README

From here on, XAML uses the `kumiko` prefix for the host's namespace (as above) plus `core` for `KumikoUI.Core.Models` and `render` for `KumikoUI.Core.Rendering`, so a snippet works on both hosts unless it says otherwise. C# snippets assume these `using` directives and a grid named `kumiko`:

<!-- snippet: usings -->
```csharp
using System.Collections.ObjectModel;
using System.Globalization;
using KumikoUI.Core.Components;
using KumikoUI.Core.Data;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Export;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Maui; // or KumikoUI.Uno
```

The grid can also be built in code:

```csharp
kumiko.Columns.Add(new KumikoColumn { Header = "Name", PropertyName = "Name", Width = 180 });
kumiko.Columns.Add(new KumikoColumn
{
    Header = "Salary",
    PropertyName = "Salary",
    ColumnType = KumikoColumnType.Numeric,
    Format = "C0",
    TextAlignment = KumikoTextAlignment.Right,
});
kumiko.ItemsSource = employees;
```

---

## Columns

Each column is a `KumikoColumn`. Its `ColumnType` picks the cell renderer and the editor.

| `ColumnType` | Cell | Editor | Notes |
|---|---|---|---|
| `Text` (default) | Text | `DrawnTextBox` | |
| `Numeric` | Formatted number | `DrawnTextBox` that accepts numbers only | Set `Format` (for example `"C0"`, `"N2"`) and usually `TextAlignment="Right"` |
| `Boolean` | Check box | none: toggled in place | Checked or unchecked; with `IsThreeState="True"` a tap, Space or Enter cycles unchecked, checked and indeterminate (`null`, drawn as a dash), and the property must be a `bool?` |
| `Date` | Formatted date | `DrawnDatePicker` (opens its calendar) | `DateTime`, `DateTimeOffset` and `DateOnly` values; the time of day of a value is kept, not edited |
| `Time` | Time of day (`t`, the culture's short time, unless `Format` is set) | `DrawnTimePicker` (hour, minute and AM/PM) | `TimeOnly`, `TimeSpan` within a day or the time part of a `DateTime`; see [Time and date-time columns](#time-and-date-time-columns) |
| `DateTime` | Date and time (`g`, the culture's short date and time, unless `Format` is set) | `DrawnDatePicker` with a time row | `DateTime` and `DateTimeOffset` values; see [Time and date-time columns](#time-and-date-time-columns) |
| `ComboBox` | Text | `DrawnComboBox` (opens its list) | Items from `EditorItems` or `EditorItemsString`; `EditorDisplayMemberPath` / `EditorValueMemberPath` or the selector delegates for objects; `EditorIsFilterable` makes the list searchable; `EditorDropdownColumns` and `EditorItemsProvider` make a multi-column or auto-complete lookup (see [Lookup columns](#lookup-columns-multi-column-drop-downs-and-auto-complete)) |
| `Picker` | Text | `DrawnScrollPicker` (scroll wheel) | Items from `EditorItems` or `EditorItemsString` |
| `Image` | Image, centered in a square | none | A URL, file or asset name, bytes, a stream or a host image source, loaded off the UI thread; see [Images](#images) |
| `ProgressBar` | Progress bar | none (read-only) | A number between `ProgressMinimum` (default 0) and `ProgressMaximum` (default 100); see [Progress bars](#progress-bars) |
| `Sparkline` | Line, column or win/loss chart | none (read-only) | A `double[]`, a list of numbers or any enumerable of numbers; see [Sparklines](#sparklines) |
| `Hyperlink` | Link-styled text | none | A URL, or text with `HyperlinkUriPath` or `HyperlinkUriSelector` naming the URL; see [Hyperlinks](#hyperlinks) |
| `Template` | `CustomCellRenderer` (text if none) | `EditorFactory`, `EditorDescriptor`, an `ICellEditorProvider` renderer, or a text box | For action buttons and your own renderers |

```xml
<core:KumikoColumn Header="Department" PropertyName="Department" Width="140"
                   ColumnType="ComboBox"
                   EditorItemsString="Engineering,Marketing,Sales,HR,Finance" />

<core:KumikoColumn Header="Salary" PropertyName="Salary" Width="120"
                   ColumnType="Numeric" Format="C0" TextAlignment="Right" />

<core:KumikoColumn Header="Id" PropertyName="Id"
                   IsReadOnly="True" AllowTabStop="False" />
```

Column settings can be changed from code at any time: `KumikoColumn` raises `PropertyChanged` and the grid repaints and lays out again without `Refresh()`. Sort and filter state (`SortDirection`, `SortOrder`, `ActiveFilter`) belongs to the data source and is read-only on the column. Other per-column switches: `IsVisible`, `AllowSorting`, `AllowFiltering`, `AllowResize`, `AllowReorder`, `AllowFreezing`, `CustomComparer`, `CellStyle` and `HeaderCellStyle` (a `KumikoCellStyle`).

### Computed and unbound columns

A column can show a value the item does not have as a property, declared in XAML: an `Expression` over the item's properties, a reusable `ValueComputer`, or `IsUnbound` storage the grid keeps per row. Give such a column a `Key`: it names the column in saved layouts, group descriptions and summary descriptions.

```xml
<core:KumikoColumn Header="Total" Key="Total" Expression="Quantity * UnitPrice"
                   ColumnType="Numeric" Format="C" TextAlignment="Right" />
<core:KumikoColumn Header="Customer" Key="Customer" Expression="FirstName + ' ' + LastName" />
<core:KumikoColumn Header="Stock" Key="Stock" Expression="OnHand &lt; 10 ? 'Reorder' : 'OK'" />
<core:KumikoColumn Header="Note" Key="Note" IsUnbound="True" />
```

An expression supports property paths (`Address.City`, or `[Address.City]` for a name that is also a keyword), numeric and quoted string literals, `true`, `false`, `null`, parentheses and, from highest to lowest precedence: unary `-` `!`/`not`; `*` `/` `%`; `+` `-`; `<` `<=` `>` `>=`; `==` `!=`; `&&`/`and`; `||`/`or`; `??`; `?:`. In XAML write `<` as `&lt;` and `&&` as `and`. Numbers of any type mix (exact `decimal` arithmetic unless an operand is floating-point), arithmetic with null gives null, `+` with a string concatenates, and dates subtract to a `TimeSpan`. The expression is parsed when it is set, so a syntax error throws `KumikoExpressionException` with the position while the page loads; it is evaluated by walking the parsed tree with properties read through the generated or registered accessors, so it works under Native AOT and full trimming. An error for one item (an unknown property, a type mismatch, a division by zero) is not thrown: the cell reads as null and `KumikoSource.UnboundValueRequested` reports it, and its handler may supply the value.

Computed and unbound columns sort, filter, group, summarize, search, copy and export like bound ones, including in background rebuilds. An expression cell refreshes when the item raises `PropertyChanged` for a property the expression reads, and a sort, filter or grouping by it is reapplied then; other property changes leave it alone. Expression columns are read-only unless a `ValueSetter` or a computer's write-back is set. The value sources take precedence in this order: `ValueAccessor`, `ValueComputer`, `Expression`, unbound storage, `PropertyName`.

A value computer implements `IKumikoValueComputer` and is typically a page resource (`ValueComputer="{StaticResource AgeFromBirthDate}"`); it may be called from a background build, so it must only read the item. Implement `CanSetValue` and `TrySetValue` to make it editable:

```csharp
public sealed class AgeFromBirthDate : IKumikoValueComputer
{
    public object? Compute(object item, KumikoColumn column) =>
        item is Person p ? (int)((DateTime.Today - p.BirthDate).TotalDays / 365.25) : null;
}

public sealed class Person
{
    public DateTime BirthDate { get; set; }
}
```

Unbound values are typed by the user (they are editable, converted by `ColumnType`, and raise `CellValueChanged`), kept by item reference, and survive sorting, filtering and regrouping. Read and write them from code to save them with your own data; a saved layout does not include them. Value-type items cannot hold unbound values. `UnboundValueRequested` with no `Error` asks for a row's first value, which is then stored.

```csharp
var note = kumiko.Columns.First(c => c.Key == "Note");
note.SetUnboundValue(employees[0], "Call back on Monday");
object? text = note.GetUnboundValue(employees[0]);

kumiko.DataSource.UnboundValueRequested += (sender, e) =>
{
    if (e.Error != null) e.Value = "n/a";   // an expression or computer that failed for this item
    else if (e.Column.Key == "Note") e.Value = ""; // the first value of an unbound cell
};
```

To show a table or group summary under a computed column, also set its `PropertyName` to a name (it is not read) and use that name in the `SummaryColumnDescription`.

### Generated columns

Set `AutoGenerateColumns` and the grid builds the columns from the properties of its items, so a quick screen needs no column list:

```xml
<kumiko:KumikoDataGrid ItemsSource="{Binding Orders}" AutoGenerateColumns="Auto" />
```

| `AutoGenerateColumns` | Columns |
|---|---|
| `None` (default) | Only the declared `Columns` |
| `Auto` | Generated when no column is declared |
| `Merge` | The declared columns, followed by a generated column for every property that no declared column binds |

The item type is the run-time type of the first non-null item. An empty collection generates nothing until its first item arrives, and items of another type replace the generated columns; declared columns are never touched. Generated columns are added to `Columns` with `IsAutoGenerated` set, so code, the [saved layout](#saving-and-restoring-the-layout) and the column settings treat them like declared ones.

The property type picks the column: `bool` a check box (three-state for `bool?`), numbers a right-aligned Numeric column, `DateTime` and `DateTimeOffset` a DateTime column, `DateOnly` a Date column, `TimeOnly` and `TimeSpan` a Time column, an enum a ComboBox with its values, and `string`, `char` and `Guid` a Text column. Collections, byte arrays and other classes and structs get no column. DataAnnotations attributes shape the result:

```csharp
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using KumikoUI.Core.Data;

[KumikoGridItem] // the metadata is generated at compile time: no reflection, safe for Native AOT
public class Order
{
    [Display(Name = "Order #", Order = 0)] // header, and shown first
    [Editable(false)]                       // read-only column ([ReadOnly(true)] or no setter does the same)
    public int Id { get; set; }

    [Display(Name = "Order date", ShortName = "Placed")] // the short name is the header
    [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]  // becomes KumikoColumn.Format
    public DateTime Placed { get; set; }

    [DisplayFormat(DataFormatString = "{0:C2}")]
    public decimal Total { get; set; }

    [Display(AutoGenerateField = false)] // no column ([Browsable(false)] does the same)
    public string InternalNotes { get; set; } = "";
}
```

`[Display(ResourceType = ...)]` reads the header from a resource class, in the current culture. `AutoGeneratingColumn` is raised for each column before it is added: change it, replace `e.Column`, or set `e.Cancel`. `AutoGeneratedColumns` is raised once afterwards, for example to apply a saved layout.

```csharp
kumiko.AutoGeneratingColumn += (sender, e) =>
{
    if (e.Metadata.PropertyName == "Id")
        e.Column.FreezeMode = ColumnFreezeMode.Left;
    else if (e.Metadata.PropertyType == typeof(string))
        e.Column.Width = 160;
};
kumiko.AutoGenerateColumns = KumikoAutoGenerateColumnsMode.Auto;
```

`KumikoColumnFactory.FromType(typeof(Order))` returns the same columns without a grid, to adjust them and add them yourself.

### Text wrapping

A Text, Numeric or Date cell shows one line and cuts it with an ellipsis; a line break in the value draws as a space. Set `TextWrap` on the column to `Word` or `Character` to wrap the text onto as many lines as fit the row height, with an ellipsis at the end of the last line when there is more. With the default `RowHeightMode="Fixed"` every row is `RowHeight` tall, so a wrapped cell shows as many lines as that holds; with `RowHeightMode="Auto"` each row grows to show all of its lines (see [Row height](#row-height)). The ellipsis never splits an emoji or a letter with combining marks.

```xml
<core:KumikoColumn Header="Notes" PropertyName="Notes" Width="220" TextWrap="Word" />
```

Column headers wrap too. `HeaderTextWrap` on the grid (or `KumikoStyle.HeaderTextWrap`) sets the mode for every header and `KumikoColumn.HeaderTextWrap` for one column. A wrapped header shows up to `KumikoStyle.HeaderMaxLines` lines (2 by default), as many as fit `HeaderHeight`. With `AutoHeaderHeight` the header row grows from `HeaderHeight` to fit the tallest of them, and shrinks back when the columns get wider; every pane has the same header height, and the filter row, the summaries and the rows move with it.

```xml
<kumiko:KumikoDataGrid ItemsSource="{Binding Orders}" HeaderTextWrap="Word" AutoHeaderHeight="True">
    <core:KumikoColumn Header="Expected delivery date" PropertyName="Due" Width="110" />
</kumiko:KumikoDataGrid>
```

A column that wraps its header can be as narrow as those lines allow without cutting the text, so auto-fit and columns without a `Width` use that width instead of the one-line width. The height leaves room for the sort arrow in every sortable header, so sorting does not move the rows. A header drawn by a `CustomHeaderRenderer` does not wrap or count, unless it derives from `TextHeaderCellRenderer`.

### Row height

`RowHeightMode` decides how tall data rows are. `Fixed` (the default) makes every row `RowHeight` tall. `Auto` makes each row as tall as its tallest wrapped cell (a column with `TextWrap`) plus `CellVerticalPadding` (6) above and below, never shorter than `MinRowHeight` (`NaN`, the default, means `RowHeight`) and never taller than `MaxRowHeight` (`NaN` means no limit; text that needs more ends with an ellipsis). Group headers, group summaries, table summaries and the header keep their fixed heights.

```xml
<kumiko:KumikoDataGrid ItemsSource="{Binding Tickets}"
                       RowHeightMode="Auto"
                       MaxRowHeight="160">
    <kumiko:KumikoDataGrid.Columns>
        <core:KumikoColumn Header="Title" PropertyName="Title" Width="160" />
        <core:KumikoColumn Header="Notes" PropertyName="Notes" Width="280" TextWrap="Word" />
    </kumiko:KumikoDataGrid.Columns>
</kumiko:KumikoDataGrid>
```

`RowHeightResolver` sets or adjusts the height of any data row, in either mode: return a height, or `null` for the height the mode gives the row. `context.MeasureContentHeight()` returns the row's `Auto` height, so a `Fixed` grid can size a few rows to their content, or an `Auto` grid can adjust the measurement. The resolver runs only while a frame is drawn, once per item (not every frame), so keep it fast and free of side effects.

```csharp
kumiko.RowHeightResolver = (in KumikoRowHeightContext context) =>
    context.DataItem is Employee { IsActive: false } ? 56 : null;
```

Rows are measured when they are first drawn, and the measured heights are kept per item, so sorting, filtering and grouping do not measure again. A row that has not been drawn yet is laid out at an estimate (the mean of the measured rows), so in `Auto` mode the scroll range settles as you scroll, while the rows on screen stay still. `ScrollToRow` and `ScrollToItem` to a row that was never drawn scroll at once and refine the offset on the next frame. A change an item reports through `PropertyChanged` re-measures its row; call `InvalidateRowHeight(item)` or `InvalidateRowHeights()` when the height depends on something the grid cannot see. The settings live on `KumikoStyle` (`RowHeightMode`, `MinRowHeight`, `MaxRowHeight`, `CellVerticalPadding`, `RowHeightResolver`), and the grid's properties survive a `Theme` or `GridStyle` change. A custom cell renderer takes part in `Auto` mode by implementing `IMeasurableCellRenderer`. The editor stays one line tall, drawn over the full height of the row.

`DataSource.SetRowHeight(item, height)` gives one row a height of its own, in either mode, and it wins over the resolver. `null` gives the row its usual height again, and `ClearRowHeightOverrides()` does so for every row. The height stays within `MinRowHeight` and `MaxRowHeight` and is never less than a line of text. It is kept by item, so it survives sorting, filtering and grouping, until the item leaves the source.

Set `AllowRowResize` to let the user do the same: drag the bottom edge of a row, or double-click it to fit the row to its content. A finger finds the edge only in the drag handle column (`ShowRowDragHandle`), because a drag on the cells scrolls. Dragging below the grid scrolls it while the row grows. Group headers and summary rows cannot be resized. `RowResized` reports each change once, when the user lets go:

```csharp
var heights = new Dictionary<int, float>();
kumiko.AllowRowResize = true;
kumiko.RowResized += (_, e) => heights[((Employee)e.DataItem).Id] = e.NewHeight; // save them under a key of the item
```

### Time and date-time columns

A `Time` column shows and edits a time of day: a `TimeOnly`, a `TimeSpan` of less than a day, or the time part of a `DateTime` (editing it changes the time and keeps the date). A `DateTime` column shows and edits a `DateTime` or `DateTimeOffset` with its time. Both are shown with `Format` (`t` and `g`, in the grid's culture, when it is not set), so a US grid reads 2:05 PM and a German one 14:05. A `TimeSpan` takes the time formats too (`t`, `HH:mm`, `h:mm tt`) as well as its own (`c`, `hh\:mm`).

```xml
<core:KumikoColumn Header="Start" PropertyName="Start" ColumnType="Time" TimeMinuteStep="15" />

<core:KumikoColumn Header="Logged" PropertyName="LoggedAt" Width="170" ColumnType="DateTime"
                   Format="yyyy-MM-dd HH:mm" Use24HourTime="True" />
```

- **Editing.** A `Time` cell opens a `DrawnTimePicker`: tap an hour, minute or AM/PM segment and step it with the up and down buttons, or use the keyboard: Up and Down step, Left and Right move between segments, digits type the time (`1`, `4`, `0`, `5` is 14:05), `:` moves to the minutes and `A` or `P` sets AM or PM. Typing a digit on a selected cell opens the editor with that digit typed. A `DateTime` cell opens the calendar of a `Date` cell with the picker's time row, and a time can also be typed into its text. Enter or a tap elsewhere commits, Escape cancels.
- **Hours.** `Use24HourTime` (`null`, the default, follows the culture: 24-hour unless its short time pattern has an AM/PM designator) chooses 12-hour or 24-hour time. `TimeMinuteStep` (1 to 30) is how far the arrows move the minutes, to the next multiple of it.
- **Seconds.** The editors change hours and minutes only. Seconds and fractions of the value survive an edit that does not change the time, such as picking another day, and are dropped once the hour or minute is changed.
- **Durations.** A `TimeSpan` of a day or more, or a negative one, is shown through `Format` but is not edited in a `Time` column.
- **Sorting.** A `Time` column sorts earliest first on the first tap and a `DateTime` column newest first, like a `Date` column; the filter popup's sort rows read "Sort Earliest to Latest" for time (`SortTimeAscending`, `SortTimeDescending` in `KumikoStrings`). A `TimeOnly` and a `TimeSpan` compare by value.
- **Filtering.** The `DateFilterOperator` conditions of a `FilterCondition` compare a `Date` column by day (as before), a `DateTime` column by date and time to the minute, and a `Time` column by time of day to the minute, whether the cell holds a `TimeOnly`, a `TimeSpan` or a `DateTime` (its date is ignored). A time condition's value is a `TimeOnly`, a `TimeSpan` or a `DateTime`, and is saved in the layout as `KumikoFilterValueKind.Time`.

### Progress bars

A `ProgressBar` column draws a number as a read-only bar. `ProgressMinimum` (0) and `ProgressMaximum` (100) are the values at the empty and full ends, `ProgressShowText` (true) draws the value over the bar formatted with `Format` (`N0` when unset), and `ProgressFillColor` sets the fill (default: the style's `AccentColor`). The column sorts and filters as numbers.

```xml
<core:KumikoColumn Header="Performance" PropertyName="Performance" Width="140"
                   ColumnType="ProgressBar" ProgressMaximum="100" Format="N0" />
```

For a per-value fill color or a different track, use a `Template` column with a `ProgressBarCellRenderer`:

```xml
<core:KumikoColumn Header="Performance" PropertyName="Performance" Width="140"
                   ColumnType="Template" IsReadOnly="True">
    <core:KumikoColumn.CustomCellRenderer>
        <render:ProgressBarCellRenderer Minimum="0" Maximum="100"
                                        TrackHeight="12" CornerRadius="6"
                                        ShowText="True" TextFormat="N0" />
    </core:KumikoColumn.CustomCellRenderer>
</core:KumikoColumn>
```

`FillColor` sets one fill color and `ColorSelector` picks it per value.

### Hyperlinks

A `Hyperlink` column draws its text like a link: `KumikoStyle.HyperlinkColor` (a blue; `HyperlinkHoverColor` under the pointer, the selection's text color in a selected row) with an underline (`HyperlinkUnderline`, default true), and the hand cursor over the text only, not the whole cell. A tap on the text, or Enter or Space on the current cell, raises `HyperlinkTapped` (and runs `HyperlinkTappedCommand` with the same arguments) and then opens the cell's URI through `UriLauncher`. Ctrl or Shift with the click only selects, and a tap beside the text selects the row as usual. The column sorts, filters, searches and copies as text and has no editor.

The URI is the cell's value (a `Uri`, or text that is an absolute URI), or the property named by `HyperlinkUriPath`, or `HyperlinkUriSelector`, which wins and needs no reflection. Text such as `name@example.com` or `+1 555 0100` is not converted: expose `mailto:` or `tel:` text through the path or the selector.

```xml
<kumiko:KumikoDataGrid ItemsSource="{Binding Companies}">
    <kumiko:KumikoDataGrid.Columns>
        <core:KumikoColumn Header="Website" PropertyName="Name" ColumnType="Hyperlink" HyperlinkUriPath="WebsiteUrl" />
    </kumiko:KumikoDataGrid.Columns>
</kumiko:KumikoDataGrid>
```

```csharp
// Keep the launch for yourself: the grid opens nothing when Handled is set
kumiko.HyperlinkTapped += (s, e) =>
{
    if (e.Uri?.Host == "intranet.example.com")
    {
        e.Handled = true;
        Console.WriteLine($"Opening {e.Uri} inside the app");
    }
};
kumiko.UriLauncher = null; // or turn launching off altogether: the event still fires
```

The grid only launches `http`, `https`, `mailto` and `tel` URIs; any other scheme raises the event with `Uri` set and is left to the app. The default launcher is the platform's (`Launcher.Default` on MAUI, `Windows.System.Launcher` on Uno); implement `IKumikoUriLauncher` to open links another way. A value that is not an absolute URI raises the event with a null `Uri`. The hyperlink color is part of the Dark and High Contrast themes.

### Sparklines

A `Sparkline` column draws a series of numbers as a small chart in the cell: `SparklineKind` is `Line` (the default), `Column` (a bar per value from the zero baseline) or `WinLoss` (bars of one height, up for a positive value, down for a negative one, none for zero). The cell's value is a `double[]` (or `float[]`, `int[]`, `long[]`, `decimal[]`), a list of numbers or any other enumerable of numbers; null draws nothing and `NaN` is a gap in a line and a missing bar. Arrays and lists are drawn without allocating; another enumerable allocates its enumerator for each cell drawn.

Each cell uses its own scale; set `SparklineMinimum` and `SparklineMaximum` to draw every row on one scale so the rows can be compared (values beyond the scale are clamped to the cell). `SparklineColor` and `SparklineNegativeColor` (for bars below zero and a line's lowest marker) override `KumikoStyle.SparklineColor` and `SparklineNegativeColor`, which the Dark and High Contrast themes set. `SparklineShowMarkers` marks a line's first, last, highest and lowest points. A series longer than twice the cell's width in pixels is thinned (every n-th value is drawn), so a narrow cell can miss a peak.

<!-- snippet: maui -->
```xml
<core:KumikoColumn Header="Trend" PropertyName="Trend" ColumnType="Sparkline" SparklineShowMarkers="True" />
<core:KumikoColumn Header="Profit" PropertyName="Monthly" ColumnType="Sparkline" SparklineKind="Column"
                   SparklineMinimum="-100" SparklineMaximum="100" SparklineColor="#2E8B57" SparklineNegativeColor="#CC1A1A" />
```

On Uno, colors come through `{kumiko:KumikoColor Value=...}`:

<!-- snippet: uno -->
```xml
<core:KumikoColumn Header="Trend" PropertyName="Trend" ColumnType="Sparkline" SparklineShowMarkers="True" />
<core:KumikoColumn Header="Results" PropertyName="Results" ColumnType="Sparkline" SparklineKind="WinLoss"
                   SparklineMinimum="-1" SparklineMaximum="1"
                   SparklineColor="{kumiko:KumikoColor Value='#2E8B57'}" SparklineNegativeColor="{kumiko:KumikoColor Value='#CC1A1A'}" />
```

The column is read-only, does not filter, search or total, and sorts only when you give it a `CustomComparer` (a header tap on it does nothing otherwise). It has no text, so an automatically sized column asks for 100 pixels. For copying, exporting and screen readers it has a text form: the number of values and the first, last, lowest and highest ("8 values, first 1, last 9, low 1, high 9"), formatted with the column's `Format` ("G5" when unset) in the grid's culture; the sentence is `KumikoStrings.SparklineDescription` and is translated in every shipped table. With `CellTooltipMode` set to `Always` (or a column `TooltipMode`) the tooltip shows the same text.

### Images

An `Image` column draws its value as a picture, fitted into a square centered in the cell. The grid loads and decodes the image off the UI thread, draws nothing while it loads, and redraws when it is ready. A value can be:

| Value | Loaded from |
|---|---|
| A URL (`string` or `Uri`) with `http`, `https`, `file` or `data` | The web (through one shared `HttpClient`), the file system, or the data URI itself |
| A file name or path | An absolute path; otherwise an app package file: on .NET MAUI a `MauiAsset` (for example under `Resources/Raw`) or a `MauiImage`; on Uno an `ms-appx:///` path (`Assets/Photos/a.png`) |
| `ImageSource` (.NET MAUI) | `FileImageSource`, `UriImageSource` and `StreamImageSource` |
| `Uri` with `ms-appx` or `ms-appdata`, or a `BitmapImage` with a `UriSource` (Uno) | The app package or app data, or the bitmap's URI |
| `byte[]`, `Stream`, `Func<Stream>` or `Func<CancellationToken, Task<Stream>>` | The encoded bytes (PNG, JPEG, WebP, GIF, BMP, ICO) |
| `SKImage` or `SKBitmap` | Drawn as it is; you own and dispose it |

```xml
<core:KumikoColumn Header="Photo" PropertyName="PhotoUrl" Width="60" ColumnType="Image" />
```

Each grid keeps the decoded images in its `ImageCache` (a `KumikoImageCache` from KumikoUI.SkiaSharp), keyed by the URL, file name or object, so rows showing the same picture share one image and scrolling back draws it without loading it again. The cache is bounded: it keeps at most `MaxCount` images (default 256) and `MaxBytes` of decoded pixels (default 64 MiB), disposes the least recently drawn image when it needs room, cancels the download of an image evicted before it arrives, and disposes everything when the grid is unloaded or disconnected from its handler. Images are decoded at most `MaxDecodedSize` pixels (default 256) on their longer side. Keep `MaxCount` above the number of image cells on screen:

```csharp
kumiko.ImageCache.MaxCount = 500;
kumiko.ImageCache.MaxBytes = 128L * 1024 * 1024;
kumiko.ImageCache.MaxDecodedSize = 128;
```

A value nothing can load, such as a `FontImageSource`, draws nothing and is reported once per type through `System.Diagnostics.Trace`, as is the first failed load of each kind. To load another kind of value, implement `IKumikoImageLoader`: `TryGetCacheKey` runs for every visible image cell on every frame, so it returns an object the value already holds without allocating, and `OpenAsync` runs on a worker thread:

<!-- snippet: shared -->
```csharp
public sealed record Photo(int Id);

public sealed class PhotoLoader : KumikoUI.SkiaSharp.IKumikoImageLoader
{
    public bool TryGetCacheKey(object source,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out object? key)
    {
        key = source as Photo; // a record: equal ids share one cached image
        return key is not null;
    }

    public Task<Stream?> OpenAsync(object key, CancellationToken cancellationToken) =>
        Task.FromResult<Stream?>(File.OpenRead(
            Path.Combine(AppContext.BaseDirectory, "photos", $"{((Photo)key).Id}.jpg")));
}
```

```csharp
kumiko.ImageCache.Loaders.Insert(0, new PhotoLoader());
```

`ImageCellRenderer.ImageResolver` maps a cell value to the value to load (for example an id to a URL). A custom cell renderer draws images the same way through `cell.ImageResolver`.

### Custom cell renderers

Implement `ICellRenderer` and set it as the column's `CustomCellRenderer`. The grid calls `Render` for every visible cell of the column on every frame, passing a `CellRenderContext` by reference:

| Member | Meaning |
|---|---|
| `Bounds` | The rectangle to draw in (the cell minus its horizontal padding) |
| `Row` | The visible row index |
| `Value`, `DisplayText` | The raw value, and its text formatted with the column's `Format` in the source's culture |
| `Column`, `Style` | The column and the grid style |
| `CellStyle` | The cell's effective style overrides (column style merged with the resolvers'), or `null` |
| `IsSelected` | Whether the row is selected |
| `Paints` | The grid's shared `PaintCache` (cell text, checkbox, grid line, selection paints and more) |
| `TextPaint`, `TextAlignment` | The paint and alignment for the cell's text, with the cell style's overrides applied |
| `ImageResolver` | The grid's image cache: `Resolve(value, out image)` returns `Ready` with an image for `ctx.DrawImage`, or `Pending` while it loads (see [Images](#images)) |

```csharp
public sealed class StatusDotRenderer : ICellRenderer
{
    // Created once and reused: only the color changes per cell
    private readonly KumikoPaint _dot = new() { IsAntiAlias = true };

    public void Render(IDrawingContext ctx, in CellRenderContext cell)
    {
        _dot.Color = cell.Value is true ? new KumikoColor(40, 167, 70) : new KumikoColor(220, 53, 69);
        var b = cell.Bounds;
        ctx.FillRoundRect(new KumikoRect(b.X, b.Y + b.Height / 2 - 5, 10, 10), 5, _dot);
        ctx.DrawTextInRect(cell.DisplayText, new KumikoRect(b.X + 16, b.Y, b.Width - 16, b.Height),
            cell.TextPaint, cell.TextAlignment, KumikoVerticalAlignment.Center);
    }
}
```

Keep `Render` free of allocations, as the built-in renderers are: draw with `cell.Paints` and `cell.TextPaint`, or with paints and fonts the renderer creates once, and don't create a `KumikoPaint`, `KumikoFont` or string per call. The context's `CellStyle`, `TextPaint` and `Paints` may be reused for the next cell, so read them during the call and don't keep or modify them.

A renderer that also implements `ICellEditorProvider` supplies the editor of its `Template` column; one that implements `IInteractiveCellRenderer` handles taps itself, as the action buttons do.

#### Custom header renderers

A header cell is the header text, the sort arrow, the filter icon and, when the column menu button is on, its button. To draw something else with the text (an icon before it, a unit or subtitle line, a "required" marker, a colored strip), implement `IHeaderCellRenderer` and set it as the column's `CustomHeaderRenderer`, or for every column without one as the grid's `HeaderCellRenderer`. A column's own renderer wins over the grid-wide one, which wins over the built-in `TextHeaderCellRenderer`. The grid calls `Render` for every visible header on every frame, passing a `HeaderCellRenderContext` by reference and clipping to its `Bounds`:

| Member | Meaning |
|---|---|
| `Bounds` | The rectangle to draw in: the header cell minus its padding and the room of the sort, filter and menu glyphs |
| `CellBounds` | The whole header cell |
| `Column`, `ColumnIndex` | The column and its index in the source's column list |
| `SortDirection`, `SortOrder`, `IsFiltered` | The column's sort and filter state |
| `Style`, `HeaderCellStyle` | The grid style, and the column's header style overrides or `null` |
| `Paints` | The grid's shared `PaintCache` |
| `TextPaint`, `TextAlignment` | The paint and alignment for the header text, with the column's `HeaderCellStyle` overrides applied |

<!-- snippet: shared -->
```csharp
public sealed class SubtitleHeaderRenderer : IHeaderCellRenderer
{
    // Created once and reused
    private readonly KumikoPaint _subtitle = new() { IsAntiAlias = true, Font = new KumikoFont("Default", 10) };

    public string Subtitle { get; set; } = "";

    public void Render(IDrawingContext ctx, in HeaderCellRenderContext context)
    {
        var b = context.Bounds;
        ctx.DrawTextInRect(context.Column.Header, new KumikoRect(b.X, b.Y + 4, b.Width, 18),
            context.TextPaint, context.TextAlignment, KumikoVerticalAlignment.Center);
        _subtitle.Color = context.TextPaint.Color.WithAlpha(160);
        ctx.DrawTextInRect(Subtitle, new KumikoRect(b.X, b.Y + 22, b.Width, 14),
            _subtitle, context.TextAlignment, KumikoVerticalAlignment.Center);
    }

    // The width the content needs, for header auto-fit; the grid adds the padding and the glyph space.
    public float? MeasureWidth(IDrawingContext ctx, in HeaderCellRenderContext context) =>
        Math.Max(ctx.MeasureText(context.Column.Header, context.TextPaint).Width,
            ctx.MeasureText(Subtitle, _subtitle).Width);
}
```

```csharp
var column = new KumikoColumn { Header = "Salary", PropertyName = "Salary" };
column.CustomHeaderRenderer = new SubtitleHeaderRenderer { Subtitle = "USD per year" };
```

- The grid keeps everything outside `Bounds`: the background, the hover and pressed feedback, the sort and filter glyphs, their hit regions and the resize grips, so sorting, filtering, resizing and reordering behave as with the text. The ghost of a dragged header is drawn through the same renderer.
- `MeasureWidth` returns the width the content needs, or `null` for the width of `Column.Header` in the header font. The grid adds the padding, the glyph space and a margin, and measures again only when the header text, the header font or the renderer changes. Its context has zero-width `Bounds`.
- `GetAccessibleText` returns the plain text for the accessibility tree, or `null` for `Column.Header`.
- Header interaction stays with the grid: a clickable glyph inside the content is not supported.
- Keep `Render` free of allocations, as for cell renderers; derive from `TextHeaderCellRenderer` to draw something around the text.

### Column sizing

| `SizeMode` | Behavior |
|---|---|
| `Fixed` (default) | The width set with `Width` |
| `Auto` | Fitted to its header and its widest cell (`ContentFitWidth`), within `MinWidth` and `MaxWidth`. Cells are sampled (the rows on screen plus the first and last 100 rows) on the first frame and again after the data or the view changes; scrolling alone never changes the width |
| `Star` | A weighted share (`StarWeight`, default `1`) of the width that Fixed and Auto columns leave, within `MinWidth` and `MaxWidth` |

```xml
<core:KumikoColumn Header="Notes" PropertyName="Notes" SizeMode="Star" StarWeight="2" />
```

**Headers fit unless you set a width.** A column whose `Width` was never set is at least wide enough to show its whole header (`KumikoColumn.HeaderFitWidth`): the header text in the header font, the header padding on both sides, room for the sort arrow when the column can be sorted and for the filter icon when it can be filtered, and a small margin. Fixed and Auto columns without a `Width` are `KumikoColumn.DefaultWidth` (120) or their header-fit width when that is wider; Star columns never shrink below it.

```xml
<!-- No Width: at least wide enough for "Customer Account Number" -->
<core:KumikoColumn Header="Customer Account Number" PropertyName="Account" />

<!-- Explicit Width: kept as set; the header is truncated with an ellipsis if it doesn't fit -->
<core:KumikoColumn Header="Customer Account Number" PropertyName="Account" Width="100" />

<!-- A smaller MaxWidth also wins over the header fit -->
<core:KumikoColumn Header="Customer Account Number" PropertyName="Account" MaxWidth="100" />
```

- Setting `Width` in code or XAML, dragging the column's resize grip, or auto-fitting it makes the width explicit (`HasExplicitWidth`); from then on a Fixed column keeps its width, even below the header-fit width.
- For Star and Auto columns `Width` is an output of layout. Dragging the resize grip of a Star or Auto column, or auto-fitting it, switches it to `Fixed` at the chosen width so the width persists; set `SizeMode` back to `Star` or `Auto` to share or measure it again.
- A Star column whose share is below its minimum (its `MinWidth` and header-fit width) or above its `MaxWidth` is held there, and the other Star columns share what is left. When the viewport is too narrow for every column's minimum, the grid scrolls horizontally instead of truncating headers.
- Header widths are measured once per header text and font and cached; changing a column's `Header`, its `HeaderCellStyle.Font` or the grid's `HeaderFont` measures it again.

**Fit every column at once.** `AutoFitColumns(scope, columns)` (both hosts; `KumikoRenderer.AutoFitColumns` in Core) fits every visible column, or only the ones you pass, to its header and its content in one redraw, and returns `false` before the grid has a size. The widths become explicit and a Star or Auto column switches to `Fixed`, as a double-click on a resize grip does, so they stay put and `GetLayoutState` saves them; unlike `SizeMode="Auto"` nothing moves afterwards, so call it again after loading data or changing the font. `KumikoAutoFitScope.Sampled` (the default) measures the rows on screen plus the first and last 100 rows, the same cells as the double-click, and costs the same on any number of rows. `KumikoAutoFitScope.AllRows` measures every data row of the view (group header and summary rows are skipped) through the cell text cache, so the text is what is drawn; it is one text measurement per cell, rows times columns (100,000 rows in 20 columns is two million), so for a large view use `await grid.AutoFitColumnsAsync(scope, columns, cancellationToken)`. It measures about 2,000 cells at a time and yields to the UI thread between chunks, then applies all the widths at once: a canceled fit leaves every width as it was, and if the view is rebuilt while measuring it restarts once and then gives up (it returns `false`). Call it on the UI thread. A Boolean, image, progress bar or selection column, or one with a custom cell renderer, fits its header only, and a column with wrapped text fits its longest line.

```csharp
using var cts = new CancellationTokenSource();
kumiko.ItemsSource = employees;
// after the first frame, so the grid has a size
kumiko.AutoFitColumns();                                                // the double-click widths, for every column
await kumiko.AutoFitColumnsAsync(KumikoAutoFitScope.AllRows, cancellationToken: cts.Token); // every row, kept responsive
```

### Resizing and hover cursors

Drag the right edge of a column header to resize the column, or double-click it to auto-fit the column to its header and its widest sampled cell (`AutoFitColumnRequested`, answered by `KumikoRenderer.AutoFitColumn`; see [Column sizing](#column-sizing) to fit every column in one call). The edge is a resize grip only when the column has `AllowResize` set (the default) and room to change (`MaxWidth` above `MinWidth`). `ColumnResized` reports a resize. The bottom edge of a row resizes the row when `AllowRowResize` is set ([Row height](#row-height)).

With a mouse, the cursor shows what a click does:

| Over | Cursor |
|---|---|
| A column resize grip, and for the whole of a resize drag | Left-right resize |
| The bottom edge of a row with `AllowRowResize`, and for the whole of that drag | Up-down resize |
| A filter icon, a group chevron, a grouping chip or its remove button, the row drag handle, an editable check box, an enabled action button | Hand |
| Anything else | Arrow |

`InputController.Cursor` holds the current cursor (`KumikoCursor`) and `InputController.CursorChanged` (an `EventHandler<KumikoCursor>`) reports changes. The Uno control applies it on the Windows, desktop and WebAssembly heads, and the MAUI control on Windows and Mac Catalyst; touch platforms ignore it. Moving the mouse with no button pressed never scrolls or selects.

### Reordering columns

Drag a column header sideways to move the column. A drag that starts on a header and moves more horizontally than vertically reorders instead of scrolling; set `AllowReorder="False"` on a column to keep it in place. The dragged header follows the pointer, and on release the column lands between the two columns on either side of the pointer: before the first column whose middle is right of it, or after the last one.

A column moves only within its own pane: left-frozen columns among the left-frozen ones, scrolling columns among the scrolling ones and right-frozen columns among the right-frozen ones. A drop over another pane or over the row drag handle lands at the near end of the column's own pane, and a scrolling column hidden under a frozen pane is never the target. To move a column to another pane, change its `FreezeMode`, or let the user do it ([Freezing by the user](#freezing-by-the-user)).

The grid moves the column in both `DataSource.Columns` and its own `Columns` collection, then raises `ColumnReordered`. `OldIndex` and `NewIndex` are positions in `Columns` (the definition order, hidden columns included): the column is removed at `OldIndex` and inserted at `NewIndex`, so `NewIndex` is its index after the move. The on-screen position is its display index: left-frozen columns first, then scrolling, then right-frozen columns, each in `Columns` order, without hidden ones (`DataSource.DisplayColumns`).

```csharp
kumiko.ColumnReordered += (_, e) =>
{
    // e.Column moved from Columns[e.OldIndex] to Columns[e.NewIndex]
    int onScreen = kumiko.DataSource.GetDisplayIndex(e.Column);
    Console.WriteLine($"{e.Column.Header} is now column {onScreen + 1} on screen");
};
```

Move a column in code by display index; the index is kept within the column's pane and `Columns` follows:

```csharp
var total = kumiko.Columns.First(c => c.PropertyName == "Total");
kumiko.DataSource.SetDisplayIndex(total, 0); // first in its pane
```

### Saving and restoring the layout

`GetLayoutState()` takes what the user can change: column order, width, visibility and freeze mode, the sort, the column filters, the filter expression and the grouping. `KumikoLayoutState.ToJson()` turns it into a string to keep in a file or in preferences (MAUI's `Preferences`, Uno's `ApplicationData.Current.LocalSettings`), and `ApplyLayoutState` puts it back:

```csharp
string layoutPath = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "orders-grid-layout.json");

// Save, for example when the page closes
File.WriteAllText(layoutPath, kumiko.GetLayoutState().ToJson());

// Restore, after the columns are set up
if (File.Exists(layoutPath))
    kumiko.ApplyLayoutState(KumikoLayoutState.FromJson(File.ReadAllText(layoutPath)));
```

The JSON comes from a System.Text.Json source generator, so it works with Native AOT and full trimming. `FromJson` ignores properties it does not know and throws a `JsonException` for text that is not a layout.

Columns are matched by name: `KumikoColumn.Key` when you set it, otherwise `PropertyName`. Give a column a `Key` when it has no property name (a template or action column) or when two columns show the same property; a column with neither is not saved. Saved layouts survive changes to the columns: a saved column the grid no longer has is ignored, and a column the layout does not mention keeps its place and settings. The sort, the grouping and the filter expression are replaced as a whole (a layout saved before filter expressions existed has none and leaves the current one in place). Restoring is one change (one rebuild); it raises the sort and filter events and `FilterExpressionChanged`. A predicate set with `DataSource.SetFilter` and delegates such as `GroupDescription.KeySelector` are not saved; a saved group whose property is already grouped by keeps your `GroupDescription` with its selectors. Without a host control, `KumikoLayoutState.Capture(source)` and `state.ApplyTo(source)` do the same on a `KumikoSource`.

By default a layout holds the columns and the grouping, as in version 1. Version 2 of the format can also hold which groups are expanded, the selection, the scroll position and the summary rows. Ask for them with `KumikoLayoutCaptureOptions`, when you save and again when you restore:

```csharp
var options = new KumikoLayoutCaptureOptions
{
    Parts = KumikoLayoutParts.All,                       // or a mix, such as Default | GroupExpansion | Scroll
    ItemKeySelector = item => ((Employee)item).Id.ToString() // a stable name for a row; needed for Selection and the scroll anchor
};

string layoutPath = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "orders-grid-layout.json");
File.WriteAllText(layoutPath, kumiko.GetLayoutState(options).ToJson());
kumiko.ApplyLayoutState(KumikoLayoutState.FromJson(File.ReadAllText(layoutPath)), options);
```

| Part (`KumikoLayoutParts`) | What is saved | On restore |
|---|---|---|
| `Columns`, `Grouping` (the default) | As above | As above |
| `GroupExpansion` | `DefaultGroupExpanded` and every group whose state differs from it, named by the keys of its path (`ExpandedGroups`), so nested groups work and keys of any type (numbers, dates, booleans, enums, text) come back as themselves | Replaces the expanded state before the one rebuild, so a background rebuild builds it straight away. Groups that no longer exist are ignored. Group keys made by a `GroupDescription.KeySelector` match only when the selector gives the same values |
| `Selection` | The selected items and the current cell, by `ItemKeySelector` key | Waits for the rebuild when it runs in the background. Keys that no item has, and items a filter hides, are dropped. Skipped, with one trace warning, when there is no selector |
| `Scroll` | `OffsetX`, `OffsetY` and, with a selector, the key of the first visible item | Goes through `ScrollToItem` and the scroller (the first visible item to the top, so variable row heights and changed data keep the same rows on screen), falling back to the offset, clamped to the content; works before the first layout pass |
| `Summaries` | The table and group summary rows: name, position or levels, title and each aggregate's property, type, format and label | Replaces the rows (the host's `TableSummaryRows` and `GroupSummaryRows` collections follow). A `Custom` aggregate function and a custom cell renderer are code: they are kept from the grid's row of the same name, and a `Custom` aggregate with none is left out |

A part is applied only when both the options ask for it and the layout holds it (`GetLayoutState` leaves the others `null`), so a layout saved by version 1 loads unchanged and `ApplyLayoutState(state)` without options behaves as before. Still not saved: the filter predicate, key and display text selectors, the caption summary, and the content of cells. `KumikoLayoutState.CurrentVersion` stays 1 (a shipped constant); `LatestVersion` is the version `GetLayoutState` writes.

#### Saving and restoring automatically

Set `LayoutStateKey` and the grid does the file or preferences glue for you (MAUI and Uno):

```xml
<kumiko:KumikoDataGrid ItemsSource="{Binding Orders}" LayoutStateKey="Orders.Grid" />
```

```csharp
// Optional: more than the columns and the grouping, a different store, a longer delay
kumiko.LayoutStateOptions = new KumikoLayoutCaptureOptions { Parts = KumikoLayoutParts.Default | KumikoLayoutParts.GroupExpansion };
kumiko.LayoutStateStore = null;                        // or your IKumikoLayoutStore; null uses the platform store
kumiko.LayoutSaveDelay = TimeSpan.FromSeconds(1);      // default 500 ms
kumiko.LayoutStateError += (_, e) => Console.WriteLine($"Layout {e.Operation} failed: {e.Error.Message}");

await kumiko.SaveLayoutStateAsync();                   // save now, for example before the app suspends
```

The grid restores the layout saved under the key once, when it is attached (MAUI: its handler connects; Uno: `Loaded`), before it draws its first frame, and from then on saves it after the user changes it. A change is a sort, filter, grouping, column order, width, visibility or freeze change, and, when `LayoutStateOptions` asks for the part, a change of the expanded groups, the selection, the scroll position or the summary rows. These arrive as the events the grid already raises; they are debounced, so a column resize drag or a scroll writes once, after it (the save happens once `LayoutSaveDelay` has passed without a change, and when the grid is removed from the page or `SaveLayoutStateAsync` is called). Applying the restored layout is not a change, makes no screen reader announcement and does not save. Changing `LayoutStateKey` saves a pending change under the old key and then restores the new one; null turns the feature off. Give every grid its own key.

A store is two methods, called on the UI thread and never waited for (a slow store cannot stall the grid, so make it genuinely asynchronous):

```csharp
public interface IKumikoLayoutStore
{
    ValueTask<string?> LoadAsync(string key, CancellationToken cancellationToken);
    ValueTask SaveAsync(string key, string json, CancellationToken cancellationToken);
}
```

If `LoadAsync` answers at once (the default stores do) the layout is back before the first frame. A store that answers later gets its layout applied when it does; the first frame then shows the default layout, and changes the user makes before that are not saved (so the saved layout is never overwritten by defaults). A corrupt or foreign saved value, a store that throws or faults, and a layout that cannot be applied are caught: the grid keeps its layout, raises `LayoutStateError` (`KumikoLayoutStateErrorEventArgs`: `Operation` Load, Restore or Save, the `Key` and the `Exception`) and saves again on the next change, which replaces a corrupt value.

The default stores:

| Host | Default store | Where it is not available |
|---|---|---|
| MAUI | `Preferences` (Android shared preferences, iOS and Mac Catalyst user defaults); on Windows a JSON file in `FileSystem.AppDataDirectory`, because a Windows settings value is limited to a few kilobytes | Nowhere on the supported heads; on a plain `net10.0` build (tests) `Preferences` is not implemented and the error is reported through `LayoutStateError` |
| Uno | `ApplicationData.Current.LocalSettings`, and a file in `ApplicationData.Current.LocalFolder` when the layout is longer than about 3800 characters (the 8 KB per value limit) | `ApplicationData` needs package identity on WinAppSDK: an unpackaged Windows app has none, so set `LayoutStateStore` there. Windows, desktop (Skia), Android, iOS and WebAssembly use Uno's own implementation of the same API |

Restoring needs the columns: add them before the grid is attached, or let them generate (a restore that finds no columns waits for them). The expansion, selection and scroll parts need the items, so bind `ItemsSource` before the grid is attached (or restore those parts yourself with `ApplyLayoutState` once the items arrive).

To keep only the view (sort, filters, grouping) in a view model instead, bind a [`KumikoViewState`](#keeping-the-view-in-the-view-model): its `ToLayoutState()` and `KumikoViewState.FromLayoutState(...)` use this JSON format, and `FromLayoutState` reads the view part of a whole layout from `GetLayoutState()`. With a `ViewState` bound, `ApplyLayoutState` also writes the restored sort, filters and grouping into it.

### Choosing columns

The column chooser is a drawn panel that lets the user show, hide and reorder the columns. It lists every column (hidden ones included) with a check box and a drag grip, in the order the grid draws its panes, and it has a search box, **Show all** and **Reset**. Changes apply at once and there is no OK or Cancel: **Reset** puts back the order and visibility the columns had when they were declared. It opens with `ShowColumnChooser()` (or `ShowColumnChooserCommand`, for a toolbar button), from the column menu's **Columns...** item, and optionally from a header right click or long press or a keyboard shortcut:

```csharp
// From a "Columns" button: opens at the top right of the rows (or pass the button's bounds to open below it)
kumiko.ShowColumnChooser();

// Optional entry points (both off by default)
kumiko.ColumnChooserOnHeaderContext = true; // a header right click or long press, when the column menu is off
kumiko.ColumnChooserShortcut = new KumikoShortcut(KumikoKey.C, InputModifiers.Control | InputModifiers.Alt);

// Every show, hide, freeze and move, by the user or in code: a good moment to save the layout
kumiko.ColumnsChanged += (_, e) =>
    Console.WriteLine($"{e.Kind} {e.Column?.Header}: {kumiko.GetLayoutState().ToJson().Length} bytes of layout");
```

A tap on a row toggles its column (the whole row is the target, as tall as a grid row), and dragging the grip moves the column. A column moves only within its pane, as a header drag does: a frozen column shows a pin, and a drop on another pane is refused. Hidden columns keep their place and can be moved too. While a search is active the grips are dimmed and the list cannot be reordered. The last visible column cannot be hidden, and neither can a column with `AllowHiding="False"`; `ShowInChooser="False"` leaves a column out of the list (a selection column never appears). A sorted or filtered column shows its sort or filter glyph, so a hidden column that still orders or filters the rows can be told apart; hiding a column keeps its sort and filter. Hiding the current cell's column moves the current cell to the nearest visible column, and an open edit is committed first.

The chooser works from the keyboard alone: it opens with the keyboard in the search box; Down moves into the list, where Up, Down, Home, End, PageUp and PageDown move, Space or Enter toggles, and Alt+Up or Alt+Down moves the column; Tab and Shift+Tab cycle the search box, the list, **Show all**, **Reset** and the close button; Escape clears the search, then closes. A screen reader hears the panel and its size when it opens, each column the keyboard reaches ("Salary, checked, 3 of 12"), and every change ("Salary hidden", "Salary moved to position 3 of 12", "Column layout reset"); the texts are `KumikoStrings` members (`ColumnChooserTitle`, `AnnounceColumnHidden` and so on).

The shortcut is off by default because Ctrl+Alt is AltGr on Windows, and AltGr+C types a character on some keyboard layouts. `KumikoShortcut` matches Control or Command, so the example is Command+Option+C on a Mac.

`DataSource.ColumnsChanged` (re-surfaced by the grid as `ColumnsChanged`) is raised for every visibility, freeze and order change, from the chooser, a header drag, the column menu or code, and once for a reset; inside `BeginUpdate` the changes are raised once at the end. In code, `DataSource.SetColumnVisible(column, visible)` applies the chooser's rules and returns false when it refuses, `DataSource.ResetColumnLayout()` is the **Reset** button, and `DataSource.MarkDefaultColumnLayout()` makes the current layout the one Reset restores. Restoring a saved layout with `ApplyLayoutState` does not change that default.

### Stacked column headers

Bands group neighboring columns under a shared header, in up to 8 levels. Add a `KumikoColumnBand` to the grid's `ColumnBands` for each one and set a column's `BandKey` to the `Key` of its innermost band; a band joins another through `ParentKey` (add the parent first). A column in fewer bands than others gets a taller header, and without bands the header does not change.

```xml
<kumiko:KumikoDataGrid ItemsSource="{Binding Sales}">
    <kumiko:KumikoDataGrid.ColumnBands>
        <core:KumikoColumnBand Key="sales" Header="Sales" />
        <core:KumikoColumnBand Key="q1" Header="Q1" ParentKey="sales" />
        <core:KumikoColumnBand Key="q2" Header="Q2" ParentKey="sales" />
    </kumiko:KumikoDataGrid.ColumnBands>
    <kumiko:KumikoDataGrid.Columns>
        <core:KumikoColumn Header="Region" PropertyName="Region" IsFrozen="True" />
        <core:KumikoColumn Header="North" PropertyName="Q1North" BandKey="q1" />
        <core:KumikoColumn Header="South" PropertyName="Q1South" BandKey="q1" />
        <core:KumikoColumn Header="North" PropertyName="Q2North" BandKey="q2" />
    </kumiko:KumikoDataGrid.Columns>
</kumiko:KumikoDataGrid>
```

- Dragging a band's right edge resizes its columns in proportion, within their minimum and maximum; a double-click fits them. `AllowResize="False"` on the band turns both off. Columns without a set width are at least wide enough, together, for the band's text.
- Dragging a band moves it with its columns among the bands and columns next to it in its parent (`AllowReorder`), and dragging a column moves it within its band. A band move raises `ColumnReordered` once, with `Band` and `ColumnCount` set.
- Sorting, filtering and the column menu stay on the columns' own headers. While the grid scrolls sideways, a band's text stays in the part of the band that is visible.
- Columns that share a band but are not next to each other, or are in different panes, get a band cell each. Code can cause that: `KumikoSource.ReorderColumn`, `SetColumns` and the column chooser are not limited to a band.
- The style's `BandHeaderHeight`, `BandHeaderBackgroundColor`, `BandHeaderTextColor`, `BandHeaderFont` and `BandHeaderBorderColor` set the look, and a band's `HeaderCellStyle` and `HeaderTextAlignment` override it. Exports contain the column headers, not the bands.

Bands are plain objects without change notifications: replace `ColumnBands` (or call `KumikoSource.SetColumnBands`) after changing the keys of a band already in use.

From top to bottom, a grid that shows everything has: the group panel, the column bands, the column headers, the filter row, the top summaries, the new-item row at the top, the rows pinned to the top, the frozen rows, the scrolling rows, the frozen and pinned rows at the bottom, the load-more row, the new-item row at the bottom, the bottom summaries, the filter panel and the pager. The summaries are fixed above the filter panel unless `PinBottomSummaryRows` is off.

### Frozen columns and rows

```xml
<!-- Pinned to the left -->
<core:KumikoColumn Header="Id" PropertyName="Id" IsFrozen="True" />

<!-- Pinned to the right -->
<core:KumikoColumn Header="Total" PropertyName="Total" FreezeMode="Right" />
```

On a narrow screen the frozen columns can take too much of the width. When the columns do not all fit and the frozen ones together are wider than `KumikoStyle.MaxFrozenColumnsWidthRatio` of the grid (two thirds by default, less the row drag handle), the grid unpins columns until they fit: right-frozen columns first, starting with the one next to the scrolling columns, then left-frozen columns from the rightmost. An unpinned column scrolls with the others in the same on-screen order and is pinned again when the grid is wide enough; its `FreezeMode` does not change. So the two panes never overlap and every column can be scrolled to, tapped and reached with the keyboard.

Setting `FreezeMode` keeps the column's place in `Columns`, so it can land in the middle of its new pane. `DataSource.SetColumnFreezeMode(column, mode)` also moves it beside the pane it came from: last of the left-frozen columns, first of the right-frozen ones, or, unfrozen, the nearest scrolling column. It is one `ColumnsChanged` and one repaint.

#### Freezing by the user

Set `AllowColumnFreezing` (off by default) to let the user freeze and unfreeze columns:

```xml
<kumiko:KumikoDataGrid ItemsSource="{Binding Orders}" AllowColumnFreezing="True" IsColumnMenuEnabled="True">
    <core:KumikoColumn Header="Order" PropertyName="Id" IsFrozen="True" AllowFreezing="False" />
    <core:KumikoColumn Header="Customer" PropertyName="Customer" />
    <core:KumikoColumn Header="Total" PropertyName="Total" />
</kumiko:KumikoDataGrid>
```

- The [column menu](#column-menu) gets **Freeze left**, **Freeze right** and **Unfreeze**, whichever apply to the column. An item is disabled when the frozen columns would take more than `MaxFrozenColumnsWidthRatio` of the grid.
- The line beside the frozen columns can be dragged over the rows, with a mouse, a pen or a finger. A line shows the column edge it will land on; every column up to there is frozen and the others are not. In the header, the same place still resizes the last frozen column. A grid with no frozen column has no line to drag: the menu freezes the first one.

`AllowFreezing="False"` on a column keeps its pane: the menu has no items for it, and the line stops at it. `ColumnFreezeChanged` reports each column the user changed, with its `OldMode` and `NewMode`, a screen reader hears the change, and [saved layouts](#saving-and-restoring-the-layout) keep it.

Pin the first rows so they stay visible while the rest scroll:

```xml
<kumiko:KumikoDataGrid FrozenRowCount="2" FrozenBottomRowCount="1" />
```

`FrozenBottomRowCount` keeps the last rows at the bottom the same way. Both go by position, so other rows freeze when the sort or the filter changes, and both do nothing while the grid is grouped.

### Pinned rows

Pinning keeps the rows of chosen *items* at the top or bottom, whatever the sort, the filter and the scroll position: favorites, drafts, the rows being compared. Bind the lists from the view model:

```xml
<kumiko:KumikoDataGrid ItemsSource="{Binding Quotes}"
                       PinnedTopItems="{Binding Favorites}"
                       PinnedBottomItems="{Binding Watched}" />
```

or pin from code, for example in a button column's or a row menu item's command:

```csharp
kumiko.Pin(employee, KumikoPinPosition.Top);
kumiko.Unpin(employee);
```

- **Lists.** The list order is the row order. An `ObservableCollection` is followed, and the grid writes `Pin`, `Unpin` and a dragged pinned row back to a list that can be changed. An item that is not in `ItemsSource` has no row until it is. Without bound lists, an item that leaves `ItemsSource` is unpinned; a bound list is yours and keeps it.
- **By rule.** `PinnedItemSelector` returns `Top`, `Bottom` or `None` for items in neither list. It runs when the view is rebuilt and for an item that raises `PropertyChanged`, so it must be fast and free of side effects (it runs on a worker thread for large lists). Its rows come after the listed ones, in the order of the sort.
- **Sort, filter, grouping.** The sort does not order listed rows. Filters do not hide pinned rows unless `FilterPinnedItems` is set. While grouping, pinned rows stand outside every group and do not count in group summaries. Table summaries cover the rows that pass the filters, pinned or not.
- **Layout.** From top to bottom: header, top summaries, rows pinned to the top, frozen rows, the scrolling rows, frozen bottom rows, rows pinned to the bottom, a pinned footer. When the rows do not fill the grid, the bottom ones sit right after the others. Nothing limits how many rows you pin; pin fewer than fit.
- **Drag.** With row drag on, a pinned row can be dragged among the rows pinned with it. A drop never pins or unpins.
- **Events.** `PinnedItemsChanged` reports both lists and what was added and removed. `DataSource.GetPinPosition(item)` and `GetRowPinPosition(row)` say what is pinned.

### Row details

A row can open a panel under its cells with whatever does not fit in columns: a note, an address, the columns you hid. Set `RowDetailsRenderer` to what draws the panel and add a `KumikoRowDetailsColumn` for the chevrons:

```xml
<kumiko:KumikoDataGrid ItemsSource="{Binding Employees}" RowDetailsHeightMode="Auto">
    <kumiko:KumikoDataGrid.RowDetailsRenderer>
        <render:KumikoFieldListRowDetails FieldColumns="2" />
    </kumiko:KumikoDataGrid.RowDetailsRenderer>
    <kumiko:KumikoDataGrid.Columns>
        <core:KumikoRowDetailsColumn />
        <core:KumikoColumn Header="Name" PropertyName="Name" Width="240" />
        <core:KumikoColumn Header="Department" PropertyName="Department" IsVisible="False" />
    </kumiko:KumikoDataGrid.Columns>
</kumiko:KumikoDataGrid>
```

`KumikoFieldListRowDetails` lists its `Columns`, or by default the grid's hidden ones, as labels and wrapped values. For anything else, implement `IKumikoRowDetailsRenderer` (`KumikoUI.Core.Rendering`), which draws on the grid's canvas like a cell renderer:

```csharp
public sealed class NotePanel : IKumikoRowDetailsRenderer
{
    private readonly KumikoPaint _paint = new() { Color = new KumikoColor(60, 60, 60) };

    public float Measure(IDrawingContext ctx, in KumikoRowDetailsContext context) =>
        24 + ctx.MeasureText(((Employee)context.DataItem).Level, _paint, context.Bounds.Width - 24, KumikoTextWrap.Word).Height;

    public void Render(IDrawingContext ctx, in KumikoRowDetailsContext context) =>
        ctx.DrawTextInRect(((Employee)context.DataItem).Level, context.Bounds.Inflate(-12, -12), _paint,
            KumikoTextAlignment.Left, KumikoVerticalAlignment.Top, clip: true, KumikoTextWrap.Word);
}
```

- **Opening.** `RowDetailsTriggers` combines `Toggle` (the chevron, and the keyboard: Alt+Down and Alt+Up, or Enter and Space on the chevron), `RowTap` (a tap on a row that is selected already) and `Selection` (the selected rows are the open ones). From code: `ExpandRowDetails(item)`, `CollapseRowDetails(item)`, `ToggleRowDetails(item)`, `ExpandAllRowDetails()`, `CollapseAllRowDetails()` and `IsRowDetailsExpanded(item)`. `AllowMultipleRowDetails="False"` keeps one open at a time, and `HasRowDetailsPredicate` says which items have details at all.
- **Height.** Every panel is `RowDetailsHeight` (120) tall, or with `RowDetailsHeightMode="Auto"` as tall as its renderer measures it, within `RowDetailsMinHeight` and `RowDetailsMaxHeight`. A panel is measured when it first shows and again when its item raises `PropertyChanged` or the grid's width changes; call `DataSource.RowDetails.InvalidateHeight(item)` for anything else.
- **Scrolling.** The panel is part of its row and as wide as the grid, whatever the horizontal scroll. Opening a row scrolls until its panel shows (`DataSource.RowDetails.ScrollIntoViewOnExpand`); a row that opens or closes above the visible ones does not move them.
- **State.** Open rows are remembered by item, so they stay open through sorting, filtering, grouping and edits, and are forgotten when the item leaves `ItemsSource`.
- **Events.** `RowDetailsExpanding` can cancel; `RowDetailsExpandedChanged` and `RowDetailsExpandedCommand` follow a change, for example to load what the panel shows.
- **Taps.** A tap on the panel does not select the row. Implement `IKumikoInteractiveRowDetailsRenderer` for buttons and links in it. Return the panel's text from `GetAccessibleText`, and the screen reader reads it when the panel opens.

---

## Row Sources

Rows do not need CLR properties. Rows held as `Dictionary<string, object?>`, `ExpandoObject` (JSON from an API, CSV imports, user-defined fields) or a `DynamicObject` property bag bind by key with no app code: a column's `PropertyName` names the key, and display, sorting, filtering, grouping, summaries and editing work as for properties.

| Row type | Read | Write |
|---|---|---|
| `IDictionary<string, object?>`: `Dictionary`, `ExpandoObject`, the concurrent and sorted dictionaries | yes | yes; writing a missing key adds it |
| `IReadOnlyDictionary<string, object?>` | yes | no |
| The non-generic `IDictionary` with string keys: `Hashtable`, `Dictionary<string, int>` and other boxed values | yes | yes |
| `DynamicObject` subclasses, through `TryGetMember` / `TrySetMember` | yes | when the row accepts it |

A key is matched exactly first, then ignoring case. A missing key reads as null. A dotted path reads through nested dictionaries (`"Address.City"`); a key that itself contains a dot needs a `ValueAccessor`. These accessors report `object`, so an edit converts to the type of the value the cell holds; set `KumikoColumn.ValueType` to choose the type, which also covers empty cells (a nullable type such as `int?` takes empty text as null, and invalid text is refused with the usual localized message):

<!-- snippet: maui -->
```xml
<core:KumikoColumn Header="Qty" PropertyName="Qty" ColumnType="Numeric" ValueType="{x:Type x:Int32}" />
```

When the keys are only known at run time, `KumikoColumnFactory.FromDictionaries` builds the columns: the union of the keys of the first 100 rows (`sampleSize`) in the order they are first seen, with the column type and alignment taken from each key's first non-null value, using the same mapping as [generated columns](#generated-columns):

```csharp
var rows = new ObservableCollection<object>
{
    new Dictionary<string, object?> { ["Product"] = "Bolt", ["Qty"] = 40, ["Price"] = 0.25m },
    new Dictionary<string, object?> { ["Product"] = "Nut", ["Qty"] = 12 },
};
foreach (var column in KumikoColumnFactory.FromDictionaries(rows))
{
    if (column.PropertyName == "Price")
        column.Format = "C2";
    kumiko.Columns.Add(column);
}
kumiko.ItemsSource = rows;
```

`ExpandoObject` raises `PropertyChanged`, so its cells update by themselves. Plain dictionaries raise nothing: after changing their entries in code, call `kumiko.DataSource.Refresh()`. A `DynamicObject`'s ordinary CLR properties win over its dynamic members while reflection can see them, as with `dynamic` in C#. Other `IDynamicMetaObjectProvider` objects, such as those of other dynamic languages, are not read: copy them into dictionaries or use `ValueAccessor`.

The dictionary and `DynamicObject` providers (`KumikoDictionaryAccessorProvider`, `KumikoDynamicObjectAccessorProvider`) are reflection-free and work under Native AOT and full trimming. They run after your own providers and before reflection (see [Native AOT and Trimming](#native-aot-and-trimming)), so a provider you register for a dictionary type wins. They are on by default; to bind a dictionary type's own properties (`Count`, `Keys`) instead of its entries, set the `KumikoDictionaryRowAccess` MSBuild property to `false` (the `KumikoUI.Core.IsDictionaryRowAccessSupported` runtime switch).

---

## Action Button Columns

Action button columns draw a row of pill buttons in every cell; the buttons share the cell's width equally. A button runs an `ICommand`, an `Action` callback, or both. This answers the most common question about the grid: how to put a button bound to a view model command in each row (#2).

An action column is a `Template` column whose `CustomCellRenderer` is an `ActionButtonsCellRenderer`. Set `PropertyName=""` so the whole row item is the cell value. The renderer is an *interactive cell* (`IInteractiveCellRenderer`): a tap runs the button under the finger directly, without opening an editor. A tap raises no `CellBeginEdit`, `CellEndEdit` or `CellValueChanged`, and no view change, and it works in a read-only column. `EditTriggers` does not apply to it.

- **`CanExecute`.** A button whose `Command.CanExecute(parameter)` is false is drawn disabled (the style's `ActionButtonDisabledBackgroundColor` and `ActionButtonDisabledTextColor`) and does nothing when tapped. The parameter is `CommandParameter`, or the row item when that is not set. The renderer listens to `CanExecuteChanged` and the grid redraws; the listener holds the renderer weakly, and `ActionButtonsCellRenderer.Dispose()` removes it. A button with only an `Action` is always enabled.
- **Keyboard.** Enter on the current action cell runs its first button when that button is enabled. Tab stops at the column like any other editable column; give it `AllowTabStop="False"` to skip it.
- **Safe commands.** A command may remove the row it was run for, even the last one.
- A column with its own `EditorFactory` or `EditorDescriptor` is not interactive: the editor wins.

### XAML with bound commands (.NET MAUI)

`MauiActionButtonDefinition` is a `BindableObject`, so every property, including `Command`, can be bound. It is not in the visual tree, so the grid hands it its own `BindingContext` (the page's view model, unless the grid sets another) and a plain `{Binding Path}` resolves against it; the grid redraws when a property of a definition changes. Its colors are MAUI `Color` values, like the grid's other color properties:

<!-- snippet: maui -->
```xml
<kumiko:KumikoDataGrid x:Name="actionsGrid" ItemsSource="{Binding Employees}">
    <core:KumikoColumn Header="Actions" PropertyName="" ColumnType="Template" Width="200"
                       AllowSorting="False" AllowFiltering="False">
        <core:KumikoColumn.CustomCellRenderer>
            <render:ActionButtonsCellRenderer>
                <render:ActionButtonsCellRenderer.Buttons>
                    <kumiko:MauiActionButtonDefinition
                        Label="Details"
                        BackgroundColor="#0D6EFD"
                        Command="{Binding ViewDetailsCommand}" />
                    <kumiko:MauiActionButtonDefinition
                        Label="Delete"
                        BackgroundColor="#DC3545"
                        Command="{Binding DeleteCommand}" />
                </render:ActionButtonsCellRenderer.Buttons>
            </render:ActionButtonsCellRenderer>
        </core:KumikoColumn.CustomCellRenderer>
    </core:KumikoColumn>
</kumiko:KumikoDataGrid>
```

### XAML with bound commands (Uno)

`UnoActionButtonDefinition` is a `DependencyObject`, so every property, including `Command`, can be bound. It is not in the visual tree, so it cannot inherit `DataContext`; the grid gives it its own `DataContext` (the page's view model unless the grid sets one), so a plain `{Binding}` works. Its colors are `Color` values, like the grid's other color properties:

<!-- snippet: uno -->
```xml
<kumiko:KumikoDataGrid x:Name="actionsGrid" ItemsSource="{Binding Employees}">
    <core:KumikoColumn Header="Actions" PropertyName="" ColumnType="Template" Width="200"
                       AllowSorting="False" AllowFiltering="False">
        <core:KumikoColumn.CustomCellRenderer>
            <render:ActionButtonsCellRenderer>
                <render:ActionButtonsCellRenderer.Buttons>
                    <kumiko:UnoActionButtonDefinition
                        Label="Details"
                        BackgroundColor="#FF0D6EFD"
                        Command="{Binding ViewDetailsCommand}" />
                    <kumiko:UnoActionButtonDefinition
                        Label="Delete"
                        BackgroundColor="#FFDC3545"
                        Command="{Binding DeleteCommand}" />
                </render:ActionButtonsCellRenderer.Buttons>
            </render:ActionButtonsCellRenderer>
        </core:KumikoColumn.CustomCellRenderer>
    </core:KumikoColumn>
</kumiko:KumikoDataGrid>
```

### Code (both hosts)

To build the buttons in code, use `ActionButtonDefinition` from `KumikoUI.Core` (it works on both hosts):

```csharp
var actionsColumn = new KumikoColumn
{
    Header = "Actions",
    PropertyName = "",              // the row item is the cell value
    ColumnType = KumikoColumnType.Template,
    Width = 200,
    AllowSorting = false,
    AllowFiltering = false,
    CustomCellRenderer = new ActionButtonsCellRenderer
    {
        Buttons =
        {
            new ActionButtonDefinition
            {
                Label = "Edit",
                BackgroundColor = new KumikoColor(13, 110, 253),
                Command = vm.EditCommand,     // the row item is the CommandParameter by default
            },
            new ActionButtonDefinition
            {
                Label = "Delete",
                BackgroundColor = new KumikoColor(220, 53, 69),
                Command = vm.DeleteCommand,   // CanExecute false draws it disabled
            },
        },
    },
};
kumiko.Columns.Add(actionsColumn);
```

| Button property | Type | Meaning |
|---|---|---|
| `Label` | `string` | Text on the button |
| `BackgroundColor` | `KumikoColor` | Pill color (`R,G,B`, `R,G,B,A`, `rgb()`, `rgba()`, `#RGB`, `#RRGGBB`, `#AARRGGBB` or a color name in XAML) |
| `TextColor` | `KumikoColor` | Label color (default: white) |
| `Command` | `ICommand?` | Executed on tap; the row item is the default parameter |
| `CommandParameter` | `object?` | Overrides the row item as the parameter |
| `Action` | `Action?` | Code-behind callback; runs in addition to `Command` when both are set |

`ActionButtonsCellRenderer` also has `CornerRadius` (default 5), `ButtonSpacing` (6) and `CellPadding` (4). To open the buttons as an editor instead, set `EditorFactory` to create a `DrawnActionButtons` with the same `Buttons` (`Bounds = context.Bounds`, `RowItem = context.Value`); that editor raises the edit events.

### Swipe row actions

On a phone, swiping a row to reveal a few actions is quicker than a menu and costs no column width. With `AllowSwiping` on, a finger that drags a data row sideways moves the row and uncovers drawn buttons beside it: `LeadingSwipeItems` at the start edge (swipe toward the end edge, to the right in a left-to-right layout) and `TrailingSwipeItems` at the end edge. The items are the same `IActionButtonDefinition`s as an action column's buttons (`MauiActionButtonDefinition`, `UnoActionButtonDefinition` or `ActionButtonDefinition`): a tap runs the item's `Command`, with the row's item as the parameter unless `CommandParameter` is set, then its `Action`. An item whose command cannot execute is drawn in the disabled colors and does nothing.

- **Opening and closing.** The row follows the finger, up to its items' width (`SwipeItemWidth`, 72 per item, at most the row's width) and a little past it. On release it opens when it is past half an item or was flung open, and closes otherwise. One row is open at a time. A tap on one of its items runs it and closes the row; a tap on its cells closes it without selecting; a press anywhere else, a scroll, or a change of the rows (a sort, a filter, rows added or removed) closes it. `CloseSwipe()` closes it from code. The row slides open and shut unless animations are off.
- **Full swipe.** With `FullSwipeMode` (`Leading`, `Trailing` or `Both`), dragging the row past 60% of its width and lifting runs the outermost item of that side (item 0, against the edge), which then takes all the uncovered space. With `EnableHaptics`, a short vibration marks the point.
- **Gestures.** Only a finger swipes; a mouse or pen drag works as before. A touch drag swipes when it moves more than twice as far sideways as up or down, toward a side that has items; any other drag scrolls. So a grid wider than its screen still scrolls sideways from the header row, by a pan that starts vertical or diagonal, by the wheel or trackpad and by the scroll bars. A long press before moving still drags the row (`AllowRowDragDrop`) or asks for the context menu. An open edit is committed before a row swipes (a refused commit keeps the editor, and the drag scrolls instead), and swiping never changes the selection.
- **Events.** `SwipeStarting` is raised before a row moves: set `Cancel` to keep that row from swiping (`DataItem`, `RowIndex` and `Direction` say which). `SwipeEnded` is raised once when the row closes again, with the item that ran in `InvokedItem`, or null when none did. A delete item runs the app's own command; have it call `kumiko.DeleteRows(new object[] { item })` (see [Deleting rows](#deleting-rows)) rather than remove the item itself, so `RowsDeleting`, and a confirmation in it, covers swipes the same way it covers the Delete key.
- **Reach them another way too.** A keyboard, a mouse and a screen reader cannot swipe, so offer every swipe action elsewhere as well: an action-button column on a wide screen, the context menu (`ContextMenuRequested`), or buttons that act on the selected row.

<!-- snippet: maui -->
```xml
<kumiko:KumikoDataGrid ItemsSource="{Binding Messages}" AllowSwiping="True" FullSwipeMode="Trailing">
    <kumiko:KumikoDataGrid.LeadingSwipeItems>
        <kumiko:MauiActionButtonDefinition Label="Flag" BackgroundColor="#FF9500" Command="{Binding FlagCommand}" />
    </kumiko:KumikoDataGrid.LeadingSwipeItems>
    <kumiko:KumikoDataGrid.TrailingSwipeItems>
        <kumiko:MauiActionButtonDefinition Label="Delete" BackgroundColor="#FF3B30" Command="{Binding DeleteCommand}" />
        <kumiko:MauiActionButtonDefinition Label="Archive" BackgroundColor="#007AFF" Command="{Binding ArchiveCommand}" />
    </kumiko:KumikoDataGrid.TrailingSwipeItems>
    <core:KumikoColumn Header="Subject" PropertyName="Subject" />
</kumiko:KumikoDataGrid>
```

As with action columns, the grid hands the definitions its `BindingContext` (MAUI) or `DataContext` (Uno), so the commands bind to the page's view model. On Uno, declare `kumiko:UnoActionButtonDefinition`s with `#AARRGGBB` colors:

<!-- snippet: uno -->
```xml
<kumiko:KumikoDataGrid ItemsSource="{Binding Messages}" AllowSwiping="True" FullSwipeMode="Trailing">
    <kumiko:KumikoDataGrid.TrailingSwipeItems>
        <kumiko:UnoActionButtonDefinition Label="Delete" BackgroundColor="#FFFF3B30" Command="{Binding DeleteCommand}" />
    </kumiko:KumikoDataGrid.TrailingSwipeItems>
    <core:KumikoColumn Header="Subject" PropertyName="Subject" />
</kumiko:KumikoDataGrid>
```

In code, on either host:

```csharp
kumiko.AllowSwiping = true;
kumiko.FullSwipeMode = KumikoFullSwipeMode.Trailing;
kumiko.TrailingSwipeItems.Add(new ActionButtonDefinition
{
    Label = "Delete",
    BackgroundColor = new KumikoColor(255, 59, 48),
    Command = vm.DeleteCommand,   // runs with the swiped row's item
});
kumiko.SwipeStarting += (_, e) => e.Cancel = e.DataItem is Employee { IsActive: false };
kumiko.SwipeEnded += (_, e) => Console.WriteLine(e.InvokedItem?.Label ?? "closed");
```

The same members are on `KumikoInputController` in Core (`HitRegion.SwipeItem` is the hit-test region of an uncovered item). Swipes follow the left-to-right layout for now; right-to-left mirroring comes with #349.

---

## Sorting and Filtering

### Sorting

Tap a column header to sort. The first tap depends on the column type: Boolean columns sort checked rows first and Date columns newest first (both `Descending`); text, numeric, ComboBox and Picker columns sort ascending. The next tap sorts the other way, and the third removes the sort. Set `KumikoColumn.InitialSortDirection` to choose a column's first direction; `KumikoColumn.FirstSortDirection` reports the one in effect.

Shift-tap or Ctrl-tap a header to add it to a multi-column sort (the header shows each column's place in the chain). Template and Image columns, and columns with neither a `PropertyName` nor a `ValueAccessor`, `ValueComputer`, `Expression` or `IsUnbound`, are not sortable unless you set `AllowSorting`.

Sort state belongs to the data source (a column's `SortDirection` and `SortOrder` are read-only):

```csharp
// One column:
kumiko.DataSource.SetSort(lastNameColumn, KumikoSortDirection.Ascending);

// Several: the order is the column's place in the chain (1 = primary).
kumiko.DataSource.SetSort(departmentColumn, KumikoSortDirection.Ascending, 1);
kumiko.DataSource.SetSort(lastNameColumn, KumikoSortDirection.Descending, 2);

// Remove one column from the sort, or clear it:
kumiko.DataSource.SetSort(departmentColumn, KumikoSortDirection.None);
kumiko.DataSource.ClearSort();
```

Batch changes so the view is rebuilt and repainted once. `BeginUpdate()` returns a scope that calls `EndUpdate()` when disposed; collection changes inside the batch are coalesced too:

```csharp
using (kumiko.DataSource.BeginUpdate())
{
    kumiko.DataSource.SetSort(lastNameColumn, KumikoSortDirection.Ascending);
    kumiko.DataSource.SetFilter(item => ((Employee)item).IsActive);
    kumiko.DataSource.AddGroupDescription(new GroupDescription("Department"));
}
```

Sorting, grouping, filtering and Min/Max summaries share one comparer (`KumikoSource.Comparer`) that never throws: nulls come first, numbers compare by value across numeric types, dates and times chronologically, other values of one type through `IComparable`, and anything else by its text. Sorting is stable. Text compares in the source's culture, ignoring case by default:

```csharp
kumiko.DataSource.Culture = CultureInfo.GetCultureInfo("de-DE"); // formatting, text order, parsing (default: current culture)
kumiko.DataSource.StringCompareOptions = CompareOptions.Ordinal;  // case-sensitive (default: IgnoreCase)
```

A column's `CustomComparer` replaces the comparer for that column's sort and grouping. `SortChanging` and `SortChanged` report sort changes, and `SortChangedCommand` runs on each one.

### Filtering

Each column header with `AllowFiltering` (the default) shows a filter icon. Tapping it opens the filter popup:

- two sort rows whose text follows the column type (A to Z, smallest to largest, newest to oldest, checked first), the first being the header's first-tap direction;
- on Text, ComboBox, Picker, Numeric, ProgressBar and Date columns, a **Values | Conditions** switch;
- **Values**: a search box that narrows the value list, **Select All** and **Deselect All**, and a checklist of the column's distinct values;
- **Conditions**: two conditions, each an operator and a value, joined by **And** or **Or**. Text columns offer contains, does not contain, equals, does not equal, begins with, ends with, is empty and is not empty; numeric columns equals, does not equal, greater than (or equal to) and less than (or equal to), with the number typed in the source's `Culture` (`1.234,5` in German); date columns on, not on, before, after, on or before and on or after, with a date picker that takes a typed date or opens a calendar. Is empty and Is not empty need no value, and a row without a value is left out;
- **OK** applies the column's filter, **Cancel** (or a tap outside the popup) closes it without changes, and **Clear** removes the whole filter.

OK applies both pages, combined with And: the checked values and the conditions. A page you did not change keeps what the filter had, so OK on Values keeps the conditions and OK on Conditions keeps the checked values, and the tab of the page not shown has a dot while it holds criteria. A value that does not parse keeps the popup open with the `EnterNumber` or `EnterDate` message. The popup opens on Conditions when the column's filter has a condition. Set `KumikoColumn.AllowConditionFilter` to false to show only the values for a column; Boolean, Image and Template columns have no Conditions page.

Shape the conditions per column with `KumikoColumn` settings. `AllowedFilterOperatorsString="Equals,StartsWith"` (or `AllowedTextFilterOperators`, `AllowedNumericFilterOperators`, `AllowedDateFilterOperators` from code) limits the operators the popup lists, in that order; `DefaultTextFilterOperator`, `DefaultNumericFilterOperator` and `DefaultDateFilterOperator` choose the operator a new condition starts with (`CreateDefaultFilterCondition()` builds one); and `FilterCompareOptions="None"` makes that column's conditions and value list case-sensitive while other columns keep the grid's `StringCompareOptions`. The operator lists restrict the popup only: a condition set from code with another operator still applies.

```xml
<core:KumikoColumn Header="Code" PropertyName="Code"
                   AllowedFilterOperatorsString="Equals,StartsWith"
                   DefaultTextFilterOperator="StartsWith"
                   FilterCompareOptions="None" />
```

The value list scrolls by drag, mouse wheel, its scrollbar, and Up/Down, Page Up/Page Down, Space, Enter and Escape. Tab and Shift+Tab move between the switch (Left/Right change the page), the search box or the operators and values, And/Or (Space switches) and the buttons; Enter applies, and Escape closes an open operator list or calendar before the popup, as does a tap outside it. The value boxes take text like the search box (input methods, the soft keyboard, the clipboard), and a screen reader hears the page, the operator and where Tab moved (with the grid's `AnnounceChanges` on). Filters on several columns combine. The filter icon is drawn in `FilterActiveIconColor` while the column has a filter.

From code, filter by predicate or per column:

```csharp
// Any rule over the item; combined with the column filters
kumiko.DataSource.SetFilter(item => ((Employee)item).Salary > 50_000m);

// A column filter: a set of display values and/or up to two conditions
var filter = new FilterDescription(departmentColumn)
{
    SelectedValues = new HashSet<string> { "Engineering", "Sales" },
};
kumiko.DataSource.SetColumnFilter(departmentColumn, filter);

// Two conditions, as the Conditions page shows them: last names that begin with "Mc" or "Mac"
kumiko.DataSource.SetColumnFilter(lastNameColumn, new FilterDescription(lastNameColumn)
{
    Condition1 = new FilterCondition { TextOperator = TextFilterOperator.StartsWith, Value = "Mc" },
    Condition2 = new FilterCondition { TextOperator = TextFilterOperator.StartsWith, Value = "Mac" },
    Combination = FilterCombination.Or,
});

// Only the value checklist for this column
departmentColumn.AllowConditionFilter = false;

// Remove filters
kumiko.DataSource.SetFilter(null);
kumiko.DataSource.ClearAllFilters();
```

`FilterChanging` and `FilterChanged` report filter changes, also those of `ClearAllFilters`: `FilterChanging` is raised for every filtered column first and can keep its filter, `FilterChanged` for every cleared one afterwards.

#### Filter row

`ShowFilterRow="True"` adds a row of filter cells under the column headers. Typing in a cell filters its column, 300 ms after the last keystroke (`FilterRowDelay`, a `TimeSpan`: `0:0:0.3` in XAML; zero filters on every keystroke) or at once with Enter. The symbol on the left of a cell is its operator (`*a*` contains, `a*` starts with, `≥` at least, and so on); tapping it lists the operators. A filtered cell has a clear button on its right.

```xml
<kumiko:KumikoDataGrid ItemsSource="{Binding Orders}" ShowFilterRow="True" />
```

What a cell takes depends on the column:

| Column | Filter cell |
|---|---|
| Text, Picker | Text with a text operator (contains, unless `DefaultTextFilterOperator` says otherwise) |
| Numeric, ProgressBar | A number in the grid's culture; it may start with an operator, as in `>= 1000` |
| Date | A date, typed or picked from the calendar |
| DateTime, Time | A typed date and time, or time, applied with Enter or when you leave the cell |
| ComboBox | One of the column's values, from a drop-down |
| Boolean | Checked rows, unchecked rows, or no filter, one after the other |
| Image, Template, Selection | None |

The row edits the same column filters as the popup, so it works with `SetColumnFilter`, `FilterChanging` (cancelable), saved layouts and `KumikoViewState`. A filter it cannot show as one condition is summarized ("3 values", "Custom filter") and stays until the user types in the cell. `KumikoColumn.ShowInFilterRow="False"` leaves a column's cell blank, as do `AllowFiltering` and (for text, number and date columns) `AllowConditionFilter` when off; `AllowedFilterOperatorsString` limits the operators. The row is a fixed part of the header: it does not scroll vertically, frozen columns keep their cells, and it is not exported or printed.

With the keyboard, Up on the first row or Ctrl/Cmd+Shift+F enters the filter row. Left, Right, Home, End, Tab and Shift+Tab move between its cells, typing, Enter or F2 edits one, Alt+Down lists the operators, Delete clears, and Down or Escape returns to the rows. While editing, Escape puts the previous filter back. A screen reader hears each cell's filter and the number of rows left after a change (with `AnnounceChanges` on).

#### Filter panel

`FilterPanelVisibility="WhenFiltered"` shows a bar at the bottom of the grid while anything is filtered, so nobody takes filtered rows for missing ones. It says what is filtered, for example "Department is Marketing, Sales and Salary > 50,000", and its **Clear all** button removes every filter. `Always` keeps the bar there and says "No filters" when there is none; the default is `Never`.

```xml
<kumiko:KumikoDataGrid ItemsSource="{Binding Orders}" FilterPanelVisibility="WhenFiltered" />
```

The text covers the column filters, the filter expression, the `SetFilter` predicate (as "Custom filter", since it has no description) and a search that hides rows (`SearchFiltersRows`). A value list names three values and counts the rest. It is one line, cut off with an ellipsis when it does not fit. `kumiko.DataSource.GetFilterSummary()` returns the same text for a label of your own.

Ctrl/Cmd+Shift+L does what the button does while the bar is shown. Both commit an open edit, raise `FilterPanelClearRequested` (set `Cancel` to keep the filters), clear the filters and a search that hides rows, and announce it to a screen reader. With `AllowFiltering` off the bar has no button. The bar takes its height (`FilterPanelHeight` of the style) from the rows, below the pinned summary rows.

#### Predefined filters

Filters the app knows in advance ("Over 100K", "Overdue") can be offered as one-tap toggles. Add `KumikoPredefinedFilter`s to a column's `PredefinedFilters`; the filter popup shows one check row per filter in a section above the value list (on the Values and Conditions pages), and nothing when the column defines none. A filter has a stable `Name`, the `Text` the popup shows (an app label, not localized by the grid), and a `Condition` (declarative, so it works from XAML), a `Predicate` on the cell value, or both (both must pass). A row passes the column filter when any checked predefined filter passes; the value list and the conditions must pass too. Toggling only changes the pending state: OK applies, Cancel discards, Clear unchecks everything. Tab reaches the section as one stop; Up and Down move between the rows and Space toggles the current one. The header's filter glyph shows while a defined filter is checked.

```xml
<core:KumikoColumn Header="Salary" PropertyName="Salary" ColumnType="Numeric">
    <core:KumikoColumn.PredefinedFilters>
        <core:KumikoPredefinedFilter Name="high" Text="Over 100K">
            <core:KumikoPredefinedFilter.Condition>
                <core:FilterCondition NumericOperator="GreaterThan" Value="100000" />
            </core:KumikoPredefinedFilter.Condition>
        </core:KumikoPredefinedFilter>
    </core:KumikoColumn.PredefinedFilters>
</core:KumikoColumn>
```

```csharp
var source = kumiko.DataSource;
var salaryColumn = source.Columns.First(c => c.PropertyName == "Salary");
salaryColumn.PredefinedFilters.Add(new KumikoPredefinedFilter
{
    Name = "low", Text = "Under 20K",
    Predicate = value => value is double d && d < 20_000, // reads only: it can run on a worker during a background build
});

// Or set it from code
source.SetColumnFilter(salaryColumn, new FilterDescription(salaryColumn)
{
    PredefinedFilterNames = new HashSet<string> { "high", "low" },
});
```

The checked names are `FilterDescription.PredefinedFilterNames`; a saved `KumikoLayoutState` keeps the names only (`KumikoFilterLayoutState.PredefinedFilters`), and the definitions come from the app. A name the column does not define is ignored. A background view build works on a copy of the checked filters, so the `Predicate` must not touch the UI or change data. The Filter Popup page of both sample apps shows three toggles on the Status column.

#### Customizing the filter popup

An app can change the popup's value list with `FilterValuesLoading` and replace the whole popup of one column with `FilterPopupFactory`.

`FilterValuesLoading` runs once each time a popup builds its Values list, after the column's distinct values are loaded and before they are sorted. `KumikoFilterValuesLoadingEventArgs.Values` holds `KumikoFilterValue`s (`Value` is what the filter holds, `DisplayText` is what the popup shows, searches and announces). Relabel, remove, add and reorder them; without a handler the list is what it was before. The list is sorted by display text (the blank entry first) unless the handler sets `KeepOrder`. The popup selects and filters by `Value`, so a relabeled entry ("NY" shown as "New York") filters correctly. An entry no row has can be added, and checking only such entries filters every row out. A bucketed entry ("Q1 2026" for many dates) needs a matching condition or a `SetFilter` predicate, because the value list compares display text.

```csharp
var stateNames = new Dictionary<string, string> { ["NY"] = "New York", ["WA"] = "Washington" };
kumiko.FilterValuesLoading += (_, e) =>
{
    if (e.Column.PropertyName != "State") return;
    foreach (var value in e.Values)
        if (stateNames.TryGetValue(value.Value, out var name))
            value.DisplayText = name; // listed and searched as "New York"; the filter holds "NY"
};
```

`KumikoColumn.FilterPopupFactory` replaces the content of one column's popup with a `DrawnComponent` of your own, or one of the drawn editors. It gets a `KumikoFilterPopupContext`: the `Column`, the `Source`, the grid's `Style` and the column's `ActiveFilter`. `Apply(filter)` sets the filter through `SetColumnFilter`, so `FilterChanging` and `FilterChanged` run, and closes the popup; `Apply(null)` clears it; `Close()` changes nothing.

```csharp
var amountColumn = new KumikoColumn { Header = "Amount", PropertyName = "Amount", ColumnType = KumikoColumnType.Numeric };
amountColumn.FilterPopupFactory = context =>
{
    // A box that keeps the rows of at least the typed amount
    var box = new DrawnTextBox { Bounds = new KumikoRect(0, 0, 160, 32) };
    box.Committed += (_, _) => context.Apply(double.TryParse(box.Text, out double least)
        ? new FilterDescription(context.Column)
        {
            Condition1 = new FilterCondition { NumericOperator = NumericFilterOperator.GreaterThanOrEqual, Value = least },
        }
        : null);
    return box;
};
kumiko.Columns.Add(amountColumn);
```

Give the component its size in `Bounds`. The grid places it below the header like the built-in popup, applies the theme to the drawn editors (a component of your own takes its colors and fonts from `Style`), and sends it every key first. Escape closes the popup when the component leaves it alone, as does a press outside, and no key reaches the grid behind it. A `DrawnTextBox`, or any component that implements `ITextInputSession`, gets input methods and the soft keyboard. Returning null shows the built-in popup, and calling `Apply` or `Close` inside the factory opens none. The column's predefined filters, sort rows and conditions belong to the built-in popup, so your component offers what it needs of them. A screen reader does not read into your component.

`FilterPopupShown` reports each popup after it opened, with the `Column` and the `Popup` (the `DrawnFilterPopup` or your component).

The Filter Popup page of both sample apps shows a relabeled State list, a reordered Status list and a popup of ranges for an Amount column.

#### Filter expressions across columns

Column filters each narrow the rows on their own. For "Region is West **or** Revenue over 1M", or "(Status is Open **and** Priority is High) **or** Owner is me", set a filter expression: a tree of groups (all of, any of, optionally negated) of conditions on columns. A row must pass it as well as the column filters and the predicate. Set it with the grid's `FilterExpression` property (bindable on MAUI, a dependency property on Uno, two-way) or `DataSource.SetFilterExpression`:

```csharp
// (Status is Open AND Priority over 2) OR Owner is me, and NOT Region is North
kumiko.FilterExpression = KumikoFilterExpression.And(
    KumikoFilterExpression.Or(
        KumikoFilterExpression.And(
            KumikoFilterExpression.Where("Status", new FilterCondition { TextOperator = TextFilterOperator.Equals, Value = "Open" }),
            KumikoFilterExpression.Where("Priority", new FilterCondition { NumericOperator = NumericFilterOperator.GreaterThan, Value = 2d })),
        KumikoFilterExpression.Where("Owner", new FilterCondition { TextOperator = TextFilterOperator.Equals, Value = "me" })),
    KumikoFilterExpression.Not(
        KumikoFilterExpression.Where("Region", new FilterCondition { TextOperator = TextFilterOperator.Equals, Value = "North" })));

// Change it: the grid holds a read-only copy, so edit a clone and set that
var edited = kumiko.FilterExpression!.Clone();
edited.Children.RemoveAt(1);
kumiko.FilterExpression = edited;

kumiko.FilterExpressionChanged += (_, e) => Console.WriteLine(e.NewExpression is null ? "cleared" : "changed");
kumiko.FilterExpression = null; // or DataSource.ClearAllFilters(), which clears it with the column filters
```

A condition names its column by `KumikoColumn.Key`, else `PropertyName` (as saved layouts do), and is evaluated by the column's type, with the operators and values of the filter popup's conditions; on a Boolean column it matches the cells equal to its `Value`. Columns are matched at every rebuild, so an expression set before the columns exist (generated ones, say) applies once they do; a condition on a column the grid does not have is inactive, and so is a group with no active conditions (an empty group keeps every row). The expression is not limited to columns that allow filtering. Unlike `SetFilter`, it is saved with the layout, it runs on the background worker for large sources, and only changes to the properties its columns read rebuild the view. Trees are at most `KumikoFilterExpression.MaxDepth` (16) levels deep. With a `RemoteSource` or `VirtualSource` the server has to filter by it: give the source the `FilterExpression` capability and translate `KumikoQuery.FilterExpression` (`GetPropertyName` turns a column key into its property); without it, setting an expression throws. A drawn editor for expressions is planned.

### Keeping the view in the view model

`ViewState` (both hosts) lets a view model own the sort, the column filters, a filter predicate and the grouping as a `KumikoViewState`. The grid applies it when it is bound and whenever it changes, and writes the user's changes (a header tap, the filter popup, a grouping panel chip) back into it. Because the state lives in the view model, a page that is built again after navigation, a tab switch or a rotation shows the same view, and the view model can change the sort without touching the control:

```csharp
public sealed class OrdersViewModel
{
    public ObservableCollection<Employee> Orders { get; } = new();

    // Bound to the grid's ViewState. Keep the view model (or just this object) alive across navigation.
    public KumikoViewState OrdersView { get; } = new();

    public void ShowTopEngineeringSalaries()
    {
        // One batch: the grid rebuilds once
        using (OrdersView.DeferChanges())
        {
            OrdersView.Sorts.Clear();
            OrdersView.Sorts.Add(new KumikoSortState("Salary", KumikoSortDirection.Descending));
            OrdersView.Filters.Add(KumikoColumnFilterState.FromValues("Department", new[] { "Engineering" }));
            OrdersView.Groups.Add(new GroupDescription("Level"));
        }
    }
}
```

```xml
<kumiko:KumikoDataGrid ItemsSource="{Binding Orders}"
                       ViewState="{Binding OrdersView, Mode=TwoWay}" />
```

- **Columns by name.** `KumikoSortState` and `KumikoColumnFilterState` name a column by `KumikoColumn.Key`, else `PropertyName` (the rule saved layouts use), so the view model never needs the column objects. An entry for a column the grid does not have is kept and ignored until the column appears (for example when columns are generated after the items arrive). `Sorts` is in priority order (first = primary). A filter is a `KumikoFilterLayoutState`, the shape a saved layout uses; `KumikoColumnFilterState.FromValues` and `FromCondition` build one from display values or from `FilterCondition`s.
- **One rebuild per change.** Each change to the state raises `Changed` and is applied as one rebuild (in the background above `BackgroundRebuildThreshold`); `DeferChanges()` groups several. Parts that already match are left alone, so an unchanged state costs nothing.
- **Write-back without loops.** A user change is written into the state once per rebuild and is not applied again. `SortChanging` and `FilterChanging` still run for the user's gestures, and a canceled change writes nothing. The grid changes the state's contents, never the `ViewState` property itself (MAUI binds it two-way by default).
- **Sharing.** Bind one state to several grids and a change in one reaches the others; `Version` tells each grid which change it already shows, so nothing ping-pongs.
- **Grouping.** While a state is bound, the grid's `GroupDescriptions` collection mirrors `KumikoViewState.Groups`, and a change to either reaches the other.
- **Not watched.** The grid observes the collections and `Predicate`, not the objects inside them: replace an entry to change it. Like `KumikoSource`, the state is used from the UI thread. Setting `ViewState` to null keeps the current view and stops following the state.
- **Saving it.** `ToLayoutState()` and `KumikoViewState.FromLayoutState(...)` (or `LoadLayoutState` on an existing state) use the saved-layout JSON format; the predicate and `GroupDescription` delegates are not saved. `FromLayoutState` also reads the view part of a whole grid layout from `GetLayoutState()`.

### Searching

`SearchText` searches every column at once: each cell whose display text contains it (the value formatted as the cell shows it, under the source's `Culture` and `StringCompareOptions`, so case is ignored by default) gets a highlight behind the matching characters, and the current cell's match a stronger one. By default every row stays; `SearchFiltersRows` also hides the rows with no match, combined with the column filters. `FindNext` and `FindPrevious` move the current cell from match to match in reading order (the columns in their on-screen order, as Tab moves), wrapping at the end, skipping group header and summary rows, expanding a collapsed group that holds the match and scrolling it into view.

```xml
<kumiko:KumikoDataGrid ItemsSource="{Binding Employees}"
                       SearchText="{Binding Query, Mode=TwoWay}"
                       SearchFiltersRows="False"
                       AllowSearchPanel="True" />
```

```csharp
kumiko.SearchText = "oslo";          // highlight every matching cell
kumiko.SearchFiltersRows = true;     // and hide the rows without one
kumiko.FindNext();                   // the current cell moves to the next match (FindPrevious: back)
int matches = kumiko.SearchMatchCount; // -1 while a large grid is still counting, or a server has more rows
kumiko.SearchChanged += (_, _) => Console.WriteLine($"{kumiko.SearchMatchCount} matches");

kumiko.ShowSearchPanel();            // the drawn search box; Ctrl/Cmd+F opens it when AllowSearchPanel is true
kumiko.CloseSearchPanel();           // closes it and clears the search
```

The drawn search panel sits at the top right of the data area: a search box, the position among the matches ("3 of 12"), previous and next buttons and a close button. It searches when the user pauses typing; Enter moves to the next match, Shift+Enter to the previous one, and Escape closes the panel and clears the search. Its box takes text like the filter popup's search box (input methods, the soft keyboard, the clipboard). A tap on the grid gives the keyboard back to the grid and leaves the panel open; Ctrl/Cmd+F returns to it. `AllowSearchPanel` is false by default, so Ctrl/Cmd+F stays with the page unless you turn it on.

Which columns are searched: every visible column with `AllowSearching` (true by default), except Boolean, Image, Template and ProgressBar columns and columns drawn by action buttons. The highlight colors are `SearchHighlightColor` and `SearchCurrentHighlightColor` on `KumikoStyle`; a custom cell renderer gets the match in `CellRenderContext.SearchMatchStart` and `SearchMatchLength` and can draw it with `TextCellRenderer.DrawSearchHighlight`. A wrapped cell is highlighted only while its text fits on one line. The panel's texts are `SearchPlaceholder`, `SearchMatchCount`, `SearchMatchTotal`, `SearchNoMatches` and `SearchCountPending` in `KumikoStrings`. The number of matches is counted after the search changes (on a background thread for 10,000 rows or more) and announced to a screen reader, as is each match `FindNext` moves to. The search is not part of the saved layout.

The same API is on `DataSource` (`SearchText`, `SearchFiltersRows`, `SearchMatchCount`, `SearchChanged`) and `InputController` (`FindNext`, `FindPrevious`, `ShowSearchPanel`, `CloseSearchPanel`, `AllowSearchPanel`) for a custom host.

---

## Grouping

Add `GroupDescription`s to group rows, outermost first. Groups can be nested and expanded or collapsed. While grouping is active, a panel above the header shows one chip per level (or always, with [`ShowGroupPanel`](#grouping-by-the-user)): tapping a chip flips that level's group order, and its remove button removes the level.

Declare grouping in XAML (both hosts); the collection is kept in sync with the data source and can change at runtime:

```xml
<kumiko:KumikoDataGrid ItemsSource="{Binding Employees}">
    <kumiko:KumikoDataGrid.GroupDescriptions>
        <core:GroupDescription PropertyName="Department" />
        <core:GroupDescription PropertyName="Level" />
    </kumiko:KumikoDataGrid.GroupDescriptions>
</kumiko:KumikoDataGrid>
```

or in code, through the collection or the data source:

```csharp
kumiko.GroupDescriptions.Add(new GroupDescription("Department"));
```

```csharp
kumiko.DataSource.AddGroupDescription(new GroupDescription("Level"));
kumiko.DataSource.ExpandAllGroups();
kumiko.DataSource.CollapseAllGroups();
kumiko.DataSource.ClearGroupDescriptions();
```

The grid's `GroupDescriptions` and `GroupSummaryRows` replace whatever grouping was set on `DataSource` directly, so use one or the other. With a bound [`ViewState`](#keeping-the-view-in-the-view-model), `GroupDescriptions` mirrors the state's `Groups`, and the grouping panel's chips (remove, reverse) write back into the state. `GroupDescription` also has `Header`, `KeySelector` (group by a computed key), `DisplayTextSelector`, `GroupSortDirection` and `SortBySummary` ([sort groups by a summary](#sort-groups-by-a-summary)). Groups are ordered by their key (1, 2, 10; dates chronologically) and expanded by default. `GroupExpanding` and `GroupExpandedChanged` report expand and collapse. Dragging a row doesn't reorder it while grouping is active.

### Hiding the grouped columns

A grouped column repeats in every row what its group header says. Set `ShowGroupedColumns="False"` and the grid hides a column while the rows are grouped by it, and shows it again when that grouping level goes, whether from code, the bound collection, a chip or a dropped header:

```xml
<kumiko:KumikoDataGrid ItemsSource="{Binding Employees}" ShowGroupedColumns="False">
    <kumiko:KumikoDataGrid.GroupDescriptions>
        <core:GroupDescription PropertyName="Department" />
    </kumiko:KumikoDataGrid.GroupDescriptions>
    <core:KumikoColumn Header="Name" PropertyName="Name" />
    <core:KumikoColumn Header="Department" PropertyName="Department" />
</kumiko:KumikoDataGrid>
```

The column's `IsVisible` does not change, so a saved layout keeps what the user chose; `KumikoColumn.IsShown` tells what the grid shows now. A column is hidden when its `PropertyName` is that of a grouping level, also when the level has a `KeySelector`: with one that groups dates by year, say, leave `ShowGroupedColumns` on to keep the dates in the rows. Copied rows and exports leave the hidden column out, as on screen, and the search skips it; `IncludeHiddenColumns` exports it. The column chooser lists it as checked and locked.

### Grouping by the user

`ShowGroupPanel="True"` keeps the grouping panel above the header, also while nothing is grouped, so users can group the rows themselves:

```xml
<kumiko:KumikoDataGrid ItemsSource="{Binding Orders}" ShowGroupPanel="True" />
```

- Dropping a column header on the panel groups by that column. A marker between the chips shows the level it gets; the header of a column that is grouped already moves its level. With a finger, hold the header first, as for a reorder.
- Dragging a chip within the panel changes the order of the levels, and dragging it out of the panel removes the level. Groups whose path changes are expanded or collapsed by default again.
- The [column menu](#column-menu) has the same actions without dragging: "Group by This Column" and "Ungroup".

`AllowGrouping="False"` on a column keeps the user from grouping by it, by dragging or from the menu. `AllowGroupingByDrag="False"` turns the drags off and leaves the panel with its chips. The grid's `GroupDescriptions` collection follows every change, and a screen reader hears it.

`GroupDropping` is raised before a dropped header groups. Set `Cancel` to refuse it, or complete the level, for example to group dates by month:

```csharp
kumiko.GroupDropping += (_, e) =>
{
    if (e.Column.PropertyName == "OrderDate")
        e.Group.KeySelector = value => value is DateTime day ? new DateTime(day.Year, day.Month, 1) : null;
};
```

In code, `DataSource.MoveGroupDescription(from, to)` moves a level, and `DataSource.GroupDescriptionsChanged` reports every change of the list.

### Sort groups by a summary

Groups sort by their key unless a level sorts by an aggregate over the group's rows: customers by total revenue, departments by head count. Set `SortBySummary` to a `SummaryColumnDescription` (only `PropertyName`, `SummaryType` and, for `Custom`, `CustomAggregate` are used; `Count` counts the group's rows and ignores the property):

```csharp
kumiko.GroupDescriptions.Add(new GroupDescription("Customer")
{
    SortBySummary = new SummaryColumnDescription("Revenue", SummaryType.Sum),
    GroupSortDirection = KumikoSortDirection.Descending, // largest total first
});
```

```xml
<kumiko:KumikoDataGrid.GroupDescriptions>
    <core:GroupDescription PropertyName="Customer" GroupSortDirection="Descending">
        <core:GroupDescription.SortBySummary>
            <core:SummaryColumnDescription PropertyName="Revenue" SummaryType="Sum" />
        </core:GroupDescription.SortBySummary>
    </core:GroupDescription>
</kumiko:KumikoDataGrid.GroupDescriptions>
```

The aggregate is computed like a visible summary (numbers numerically, dates chronologically, null values skipped) over the rows that pass the filters, then compared in `GroupSortDirection`. A tap on the level's chip in the grouping panel still flips that direction, so it turns "largest first" into "smallest first". Groups with equal values fall back to key order (in the same direction), then to first appearance. Nested levels sort independently. Changing the sort property of an item reorders the groups, and expanded state is kept. A `Custom` aggregate runs on a worker thread for a large source, so it must only read. The saved layout (`KumikoLayoutState`) keeps the property and type of the summary; a custom function is not saved.

### Sticky group headers

While a grouped grid scrolls, the header of the group the top rows belong to stays pinned at the top of the data area, so you always see which group you are in. With nested grouping, each level's header stacks below the one outside it. As the next group's header scrolls up, it pushes the pinned header out of the way.

A pinned header works like the real one: tapping it (or its chevron) expands or collapses that group, and collapsing it keeps the header where it was pinned. Keyboard navigation keeps the current row below the pinned headers. Sticky headers are on by default; to let group headers scroll away with their rows:

```csharp
var style = kumiko.GridStyle;
style.StickyGroupHeaders = false;
kumiko.GridStyle = style;
```

### Custom group headers

By default a group header reads "Header: Key (count)" followed by the caption summary, drawn as text. To draw more in it (a count badge, a colored key, a progress bar for the group), implement `IGroupHeaderRenderer`. The grid keeps the row background, the chevron and its tap, keyboard and screen-reader behavior; the renderer draws the part right of the chevron, clipped to `Bounds`. It runs for every visible and sticky header on every frame, with a `GroupHeaderRenderContext` passed by reference:

| Member | Meaning |
|---|---|
| `Bounds` | The rectangle to draw in: right of the chevron up to the row's right padding |
| `RowBounds`, `RowIndex` | The whole header row, and its visible row index |
| `IsPinned` | Whether the header is drawn as a sticky header over the rows |
| `Group` | The `GroupHeaderInfo`: `Level`, `Key`, `DisplayText`, `ItemCount`, `IsExpanded` and `GetCaptionValue(property, type)` for the raw caption aggregate |
| `Description` | The `GroupDescription` of the header's level |
| `Title`, `CountText`, `CaptionText` | The texts the default header draws: "Header: Key", " (n)" and the caption summary (`null` without one) |
| `Style`, `Paints` | The grid style and its shared paints, including `GroupHeaderText`, `GroupHeaderCount` and `CaptionSummaryText` |

Set a renderer for one group level with `GroupDescription.CustomHeaderRenderer`, or for every header that has none with the grid's `GroupHeaderRenderer` property (a bindable property on both hosts). The order is the level's renderer, then the grid's, then the built-in `TextGroupHeaderRenderer`, which a renderer can also call to draw the default text and then add to it:

```csharp
kumiko.GroupHeaderRenderer = new CountBadgeRenderer();
kumiko.GroupDescriptions.Add(new GroupDescription("Department") { CustomHeaderRenderer = new CountBadgeRenderer() });

public sealed class CountBadgeRenderer : IGroupHeaderRenderer
{
    // Created once and reused: only the color changes per header
    private readonly KumikoPaint _badge = new() { IsAntiAlias = true };

    public void Render(IDrawingContext ctx, in GroupHeaderRenderContext context)
    {
        var b = context.Bounds;
        _badge.Color = context.Style.AccentColor;
        float titleWidth = ctx.MeasureText(context.Title, context.Paints.GroupHeaderText).Width;
        ctx.DrawTextInRect(context.Title, b, context.Paints.GroupHeaderText,
            KumikoTextAlignment.Left, KumikoVerticalAlignment.Center);
        ctx.FillRoundRect(new KumikoRect(b.X + titleWidth + 8, b.Y + b.Height / 2 - 9, 36, 18), 9, _badge);
        ctx.DrawTextInRect(context.CountText, new KumikoRect(b.X + titleWidth + 8, b.Y, 36, b.Height),
            context.Paints.GroupHeaderCount, KumikoTextAlignment.Center, KumikoVerticalAlignment.Center);
    }
}
```

Keep `Render` free of allocations, as the built-in renderer is: draw with `context.Paints` or with paints and fonts the renderer creates once, and don't create a `KumikoPaint`, `KumikoFont` or string per call. The context's group, paints and texts may be replaced when the view is rebuilt, so read them during the call and don't keep them. A renderer gets no input; to react to taps use the grid's group events. `GetAccessibleText` is an optional member for the screen reader text of the header; the grid does not read it yet.

---

## Summaries

| Kind | Where | How |
|---|---|---|
| Table summary | One or more rows at the top or bottom of the grid | `TableSummaryRows` on the grid, or `DataSource.AddTableSummaryRow` |
| Group summary | A row after each group | `GroupSummaryRows` on the grid, or `DataSource.AddGroupSummaryRow` |
| Caption summary | Inside each group header | `DataSource.CaptionSummary` |

Summary types: `Sum`, `Average`, `Count`, `Min`, `Max`, `StdDev`, `StdDevPop`, `Var`, `VarPop`, `DistinctCount`, and `Custom` (with `SummaryColumnDescription.CustomAggregate`, which receives the values). `StdDev` and `Var` are the sample statistics (divide by n - 1, empty until two numbers are present); `StdDevPop` and `VarPop` divide by n (empty when there are no numbers). They are computed in one numerically stable streaming pass, as a `double` (a `decimal` is converted, so very large decimals lose precision), skipping nulls and anything that is not a number. `DistinctCount` is an `int`: the number of distinct non-null values of any type, with text compared by the source's `Culture` and `StringCompareOptions` the way grouping compares keys, so "ACME" and "acme" count once by default. Like Min and Max, these recompute from the rows when an item value changes, rather than adjusting in place. Each has a default label (`KumikoStrings.SummaryStdDev`, `SummaryStdDevPop`, `SummaryVar`, `SummaryVarPop`, `SummaryDistinctCount`); a Min or Max summary of a date column already gives the earliest or latest date, so use `Label = "Earliest: "` on it.

### Table summaries

```xml
<kumiko:KumikoDataGrid.TableSummaryRows>
    <core:TableSummaryRow Name="Totals" Position="Bottom" Title="Totals">
        <core:TableSummaryRow.Columns>
            <core:SummaryColumnDescription PropertyName="Salary" SummaryType="Sum" Format="C0" />
            <core:SummaryColumnDescription PropertyName="Id" SummaryType="Count" Label="Rows: " />
            <core:SummaryColumnDescription PropertyName="Salary" SummaryType="Average" Format="C0"
                                           Label="Avg: " />
        </core:TableSummaryRow.Columns>
    </core:TableSummaryRow>
</kumiko:KumikoDataGrid.TableSummaryRows>
```

**Bottom rows are pinned.** `Position="Bottom"` rows are drawn as a footer fixed to the bottom of the viewport while the data scrolls (`KumikoStyle.PinBottomSummaryRows`, default `true`). Taps on the footer don't reach the rows behind it, and keyboard navigation keeps the current row above it. To draw them after the last row instead, as a totals row that scrolls with the data:

```csharp
var style = kumiko.GridStyle;
style.PinBottomSummaryRows = false;
kumiko.GridStyle = style;
```

Several aggregates of one property share that property's cell, in declaration order (`Sum: $1,300  |  Avg: $163`); the summary row stays one line high, so make the column wide enough. A property with no column, or a hidden one, can still be aggregated, and property names match case-insensitively.

### Group summaries

```csharp
kumiko.DataSource.AddGroupSummaryRow(new GroupSummaryRow("Totals")
{
    Title = "Total",
    Levels = GroupSummaryLevels.All, // after every group level; Innermost (the default) only after the innermost
    Columns =
    {
        new SummaryColumnDescription { PropertyName = "Salary", SummaryType = SummaryType.Sum, Format = "C0" },
        new SummaryColumnDescription { PropertyName = "Salary", SummaryType = SummaryType.Average, Format = "C0", Label = "Avg: " },
    },
});
```

With `Levels = All` each group, outer or inner, gets a summary of all the rows beneath it.

### Caption summaries

```csharp
kumiko.DataSource.CaptionSummary = new CaptionSummaryDescription
{
    Columns = { new SummaryColumnDescription("Salary", SummaryType.Sum, "C0") },
};
```

### Custom summary cells

A summary value is drawn as text by default. To draw it yourself (a red negative total, a bar for a group's share, an icon next to a count), implement `ISummaryCellRenderer` and set it on a `SummaryColumnDescription` (`CustomCellRenderer`) or on the whole grid (`SummaryCellRenderer`, on `KumikoDataGrid`). A cell uses the first aggregate of its property that has a renderer, then the grid-wide renderer, then the built-in `TextSummaryCellRenderer`.

```csharp
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

public sealed class RedWhenNegative : ISummaryCellRenderer
{
    private readonly KumikoPaint _red = new() { Color = new KumikoColor(220, 38, 38), IsAntiAlias = true };

    public void Render(IDrawingContext ctx, in SummaryCellRenderContext context)
    {
        bool negative = context.RawValue is decimal d && d < 0;
        if (negative) _red.Font = context.TextPaint.Font;
        ctx.DrawTextInRect(context.DisplayText, context.Bounds, negative ? _red : context.TextPaint,
            context.TextAlignment, KumikoVerticalAlignment.Center);
    }
}

public static class SummaryCellSetup
{
    public static void Apply(KumikoDataGrid kumiko)
    {
        kumiko.DataSource.AddTableSummaryRow(new TableSummaryRow("Totals", SummaryPosition.Bottom)
        {
            Title = "Totals",
            Columns =
            {
                new SummaryColumnDescription("Salary", SummaryType.Sum, "C0") { CustomCellRenderer = new RedWhenNegative() },
            },
        });
    }
}
```

`Render` runs for every visible summary cell on every frame, so create paints once and reuse them; it must not allocate. The context gives the cell's `Bounds` (padded, clipped to the visible part of the column and never under the row's title), `CellBounds` (the whole column slot), `Kind` (`Table` or `Group`), `Group` (for a group summary row), `Summary` (`Values`, `RawValues` and `Aggregates`; filter `Aggregates` by `PropertyName` when several share the column), `DisplayText`, `RawValue`, `Style`, `Paints` (the summary paints `SummaryText`, `SummaryLabel`, `GroupSummaryText` and `GroupSummaryBackground` match the theme) and `TextAlignment`. Do not keep the context's objects between calls: a background rebuild replaces the `ComputedSummaryRow`. A cell drawn by a custom renderer is never moved to the text after the row's title, which the built-in text is when its column is narrower than 70 px. Caption summaries sit in the group header and are not summary cells. `GetAccessibleText` (default `null`, so `DisplayText`) is reserved for screen-reader support.

### Values

`Sum` and `Average` of `decimal` values are exact (a `decimal` result); integers and floating-point numbers give a `double`. Values that are not numbers (text, dates, booleans, nulls) are skipped. `Min` and `Max` use the grid's comparer. Summary values are formatted in `DataSource.Culture`. Read computed values with `DataSource.ComputedTopSummaries`, `ComputedBottomSummaries` and `GetGroupSummaries(groupPath)`: `Values` (text) and `RawValues` are keyed by property, and `Aggregates` / `GetRawValue(property, type)` give each aggregate when a property has several.

### Choosing summaries at runtime

A column's aggregates can be added and removed while the grid runs, by the app or by the user. `DataSource.SetColumnSummary(column, SummaryType.Average, true)` adds an aggregate to the editable table summary row (`DataSource.EditableSummaryRowName`, or the first bottom row, created when there is none) and shows it at once; `false` removes it, `ReplaceColumnSummaries(column, types)` and `ClearColumnSummaries(column)` change several as one step, and `HasColumnSummary` / `GetColumnSummaries` read the state. `DataSource.SummaryChanged` reports each change. `KumikoColumn.AllowedSummaries` (a `KumikoSummaryTypes` flag set) limits what a column offers; by default numbers offer every aggregate, dates `Count`, `Min`, `Max` and `DistinctCount`, other columns `Count` and `DistinctCount`, and a column without a `PropertyName` none (summaries find their column by property). The MAUI and Uno grids add a row that the data source creates to `TableSummaryRows`, so later edits of that collection keep it.

To let users choose, add the ready-made check items to the column menu from its opening event:

```csharp
kumiko.IsColumnMenuEnabled = true;
kumiko.ColumnMenuOpening += (_, e) =>
    { foreach (var item in KumikoSummaryMenu.CreateItems(kumiko.DataSource, e.Column)) e.Items.Add(item); };
```

Choices are not saved in `KumikoLayoutState` yet (#354), and applying a layout leaves them in place. A built-in "Summaries" entry in the header menu is planned.


---

## Editing

### Edit triggers

`EditTriggers` chooses which gestures and keys open the editor. The default is `DoubleTap`, `F2Key` and `Typing`.

```xml
<kumiko:KumikoDataGrid EditTriggers="DoubleTap,F2Key,Typing"
                       EditTextSelectionMode="SelectAll"
                       DismissKeyboardOnEnter="True" />
```

| `EditTrigger` | Opens the editor on |
|---|---|
| `SingleTap` | A tap on the cell |
| `DoubleTap` | A double-tap |
| `LongPress` | A long press |
| `F2Key` | F2, or Enter outside an edit |
| `Typing` | A typed character, which replaces the cell's text |
| `None` | Nothing: the column can't be edited by gesture or key, but isn't read-only |

`EditTextSelectionMode` is `SelectAll` (default) or `CursorAtEnd`. `DismissKeyboardOnEnter` (default `true`) ends editing on Enter; when false, Enter commits and opens the editor of the cell below.

### Per-column edit triggers

A column's `EditTriggers` overrides the grid's (#6); `null`, the default, inherits it:

```xml
<kumiko:KumikoDataGrid EditTriggers="DoubleTap,F2Key,Typing">
    <!-- Single tap, F2 or typing -->
    <core:KumikoColumn Header="Name" PropertyName="Name" EditTriggers="SingleTap,F2Key,Typing" />

    <!-- Double-tap or F2 only: no accidental typing edits -->
    <core:KumikoColumn Header="Department" PropertyName="Department" ColumnType="ComboBox"
                       EditorItemsString="Engineering,Marketing,Finance,HR"
                       EditTriggers="DoubleTap,F2Key" />

    <!-- Keyboard only -->
    <core:KumikoColumn Header="Salary" PropertyName="Salary" ColumnType="Numeric" Format="C0"
                       EditTriggers="F2Key" />
</kumiko:KumikoDataGrid>
```

Read-only columns (`IsReadOnly="True"`) never open an editor or toggle.

### Read-only cells

Whether a cell may be edited often depends on its row. `CellReadOnlyResolver` (a host property, also on `EditSession`) is called with the row's item and the column, and returns true for a cell that must not be edited:

```csharp
kumiko.CellReadOnlyResolver = (item, column) =>
    item is Employee { IsActive: false } && column.PropertyName is "Salary" or "Department";

kumiko.GridStyle.ReadOnlyCellStyle = new KumikoCellStyle { TextColor = KumikoColor.Gray }; // optional
```

A cell is editable only when neither the grid's `IsReadOnly`, nor the column's, nor the resolver locks it (`EditSession.IsCellReadOnly(item, column)` is the combined answer). No edit path gets around it: taps, F2, Enter, typing, Tab, check boxes, the row menu's Edit and the fields of an [edit form](#editing-in-a-form). Tab skips the locked cells; when the next 50 rows have nothing to edit, it moves to the next row instead of searching on. `ReadOnlyCellStyle` draws locked cells differently, under the cell resolver's and the column's own style and over the row resolver's, and a screen reader hears "read only" on them. The resolver is asked at each edit attempt, so it follows the item without further calls, and for every visible cell on every frame once a `ReadOnlyCellStyle` is set: keep it cheap. It does not disable action buttons, does not keep a row from being deleted, and does not close an editor that is already open.

### Input masks, validators and formatters

The editor of a Text or Numeric column can take a fixed format (#376). `EditorMask` is a small pattern language: `#` is a digit, `A` a letter, `*` any character, `\` makes the next character a literal (`\#` is a '#'), and every other character is a literal. The editor inserts the literals itself while the user types, pastes or commits an input-method composition (`555` then `1` is `555-1` in `###-####`), drops characters that do not fit the next position, and Backspace over a literal deletes the input character before it. While editing, unfilled positions are drawn with `EditorMaskPromptChar` (default `_`) in the placeholder color; the prompt is drawing only and never part of the text.

```xml
<core:KumikoColumn Header="Phone" PropertyName="Phone" EditorMask="(###) ###-####" />
<core:KumikoColumn Header="Part" PropertyName="Part" EditorMask="AA-####" EditorMaskPromptChar="." />
```

The stored value is the typed characters without the literals (`5551234567`), so a numeric property receives its digits; set `EditorMaskIncludesLiterals="True"` to store `(555) 123-4567` instead. A masked value with unfilled positions fails validation with `KumikoStrings.EnterCompleteValue` ("Enter a complete value.") before it is converted, and an emptied editor clears the cell. A stored value opens laid out by the mask, and a character typed to open the editor goes through the mask too. A mask of only `#` asks the soft keyboard for numbers (`DrawnTextBox.PrefersNumericKeyboard`).

`EditorMaxLength` limits the text (0, the default, is unlimited), `EditorInputValidator` (`Func<string, bool>`) receives the text each insertion, paste or committed composition would leave (with a mask, including its literals) and refuses the input by returning false, and `EditorOutputFormatter` (`Func<string, string>`) rewrites the text when the editor loses focus. A Template column declared with a `TextEditorDescriptor` takes `Mask` and `MaxLength` the same way. Regular expression masks are not supported.

### Boolean cells

A Boolean cell toggles in place:

- a tap on the check box toggles it; a tap elsewhere in the cell only selects, unless the column has the `SingleTap` trigger;
- a double-tap toggles once (the second tap toggles with the `DoubleTap` trigger only when the first didn't);
- a long press toggles with the `LongPress` trigger, and Space, Enter or F2 toggle the current Boolean cell;
- a read-only column, or one with `EditTriggers="None"`, never toggles.

A toggle goes through the same validation as an edit. With `IsThreeState="True"` a toggle cycles unchecked, checked and indeterminate (a `null` value, drawn as a dash) instead of flipping between two states.

### Editor behavior

While a cell is being edited, the open editor sees every key first. In an open ComboBox dropdown, Up/Down (and Page Up/Down, Home, End) move the selection, Enter picks the item and commits it, Escape closes the dropdown and restores the value it opened with, and a typed letter jumps to the next item starting with it, or narrows the list when the column sets `EditorIsFilterable`. The dropdown scrolls by drag, mouse wheel and scrollbar. A key the editor does not use goes to the grid's edit keys (Enter, Escape, Tab and the arrows commit or cancel as above) and otherwise stops there: typing never restarts the edit, and Space never toggles the row's selection inside an editor.

The Picker's scroll wheel coasts and snaps, and confirms an item on Enter, on a tap on the centered item, or when it settles on one.

The date picker and the numeric up/down are culture-aware and accept typed entry, validated through the edit session. The calendar follows the culture's first day of the week, month and day names and date order; the date shows in the culture's short date format. Held +/- buttons and the arrow keys repeat with acceleration, and minimum and maximum limits are enforced (disabled days draw dimmed).

Editors draw with the grid's cell font (or the column's `CellStyle` font). ComboBox dropdowns, calendars and the filter popup open above the cell when there is no room below, and slide into the viewport; a dropdown shrinks and scrolls in a short grid.

### Lookup columns: multi-column drop-downs and auto-complete

A ComboBox column can show several texts per choice ("ACME-001 | Acme Corp | Seattle") with `EditorDropdownColumns`: the drop-down draws a header row and one cell per column for each item, and typing in a filterable editor (`EditorIsFilterable`) matches every column whose `IsSearchable` is true (the default), using the grid's culture and case rules. A column reads its text with `MemberPath` (through the accessor registry, so `[KumikoGridItem]` types stay trimming-safe) or the reflection-free `Selector`; `Width` of zero or less shares the width the others leave. The drop-down is as wide as the cell, or as its columns (`DrawnComboBox.DropdownMinWidth`) when that is wider, within the viewport. The cell still shows the item's display text, and the header row is never highlighted or picked. A screen reader hears the highlighted item's texts with their headers ("Code: ACME-001, Name: Acme Corp", `KumikoStrings.ComboBoxColumnText`).

<!-- snippet: maui -->
```xml
<core:KumikoColumn xmlns:components="clr-namespace:KumikoUI.Core.Components;assembly=KumikoUI.Core"
                   Header="Customer" PropertyName="CustomerId" ColumnType="ComboBox"
                   EditorValueMemberPath="Id" EditorDisplayMemberPath="Name" EditorIsFilterable="True">
  <core:KumikoColumn.EditorDropdownColumns>
    <components:DrawnComboBoxColumn Header="Code" MemberPath="Code" Width="80" />
    <components:DrawnComboBoxColumn Header="Name" MemberPath="Name" Width="0" />
    <components:DrawnComboBoxColumn Header="City" MemberPath="City" Width="100" IsSearchable="False" />
  </core:KumikoColumn.EditorDropdownColumns>
</core:KumikoColumn>
```

In Uno the `components` prefix is `using:KumikoUI.Core.Components`; the rest is the same. In code, add `DrawnComboBoxColumn`s to `EditorDropdownColumns`.

A lookup too large to load up front (thousands of products, a server-side customer search) sets `EditorItemsProvider` instead: an asynchronous search called with the typed text once typing pauses for `EditorSearchDelay` (250 ms) and the text has `EditorMinimumSearchLength` characters (1; 0 also searches when the editor opens). Its results replace the list, read with the same member paths, selectors and drop-down columns. Typing again or ending the edit cancels the search's token, and an answer that is no longer the latest is dropped, so a slow reply never replaces a newer one. The search is started on the UI thread and its results come back to it through the UI thread's `SynchronizationContext` (MAUI and Uno, WebAssembly included), so do the slow work asynchronously. The list shows "Searching..." while it waits and "No matches" when nothing was found or the provider failed (`KumikoStrings.ComboBoxSearching`, `ComboBoxNoMatches`; the exception is written to `Trace`).

```csharp
var customers = new List<string> { "Acme Corp", "Globex", "Initech" };
var customer = kumiko.Columns.First(c => c.PropertyName == "Customer");
customer.EditorItemsProvider = async (text, cancellationToken) =>
{
    await Task.Delay(200, cancellationToken); // a server call in a real app
    return customers.Where(c => c.Contains(text, StringComparison.CurrentCultureIgnoreCase)).ToList();
};
```

The cell's value survives opening the editor although it is not among the results yet: the editor shows it and commits it unchanged until the user picks an item. Enter with typed text and no item to pick keeps the editor open with an error border; with `EditorAllowsFreeText` the typed text is committed instead (converted to the property type), unless it equals an item's display text, which commits that item's value.

### Committing and canceling

- **Enter**: commit and move down.
- **Tab / Shift+Tab**: commit and move to the next or previous tab stop; past the last (or before the first), commit and let focus leave the grid.
- **Escape**: cancel and restore the original value.
- Tapping another cell, sorting, filtering, toggling a group or starting a drag commits first; when the value is refused, the gesture is ignored and the editor stays open with its message.

An open edit belongs to its item and column, not a row number. If rows move underneath it (a collection change, a sort or a filter from code), the commit still writes to that item; if the item is filtered out, collapsed or removed, the edit is canceled. The editor follows its cell while the grid scrolls and hides while the cell is out of view.

`CellBeginEdit`, `CellEndEdit` and `CellValueChanged` report an edit; `CellValueChanged` is raised after `CellEndEdit`, and only for a value that was written.

### Editing a row as a whole

By default every cell commits on its own. With `EditCommitUnit="Row"` the edited cells of a row are kept or discarded together, so a rule can look at several of them:

```xml
<kumiko:KumikoDataGrid ItemsSource="{Binding Employees}" EditCommitUnit="Row" />
```

```csharp
kumiko.RowValidating += (_, e) =>
{
    if (e.DataItem is Employee { IsActive: true, Salary: <= 0 })
    {
        e.Result = CellValidationResult.Error("An active employee needs a salary");
        e.ErrorColumn = kumiko.Columns.First(c => c.PropertyName == "Salary");
    }
};
kumiko.RowEditEnded += (_, e) =>
    Console.WriteLine(e.Committed ? $"Save {e.DataItem}: {e.Changes.Count} changes" : "Taken back");
```

The first value written to an item opens the row edit; a bar in `EditingRowIndicatorColor` marks the row. Cells are still converted, checked and written one by one, with their events, so the item holds the new values when `RowValidating` runs. The row commits when the current cell moves to another row (by key, tap or code), on Ctrl/Cmd+Enter, on `CommitRowEdit()`, before the grid sorts, filters, groups or deletes other rows, when `ItemsSource` is replaced, and, with `CommitRowEditOnFocusLoss` (the default), when the keyboard focus leaves the grid (not on iOS and Mac Catalyst, where the grid is not told). Tab stays in the row up to its last tab stop. A refused row stays in edit: the current cell moves to `ErrorColumn` (the last changed cell when null) with the message, and the key, tap or sort that asked for the commit does not happen. A warning is shown once and accepted by the next commit.

Escape with no open editor, or `CancelRowEdit()`, takes every change back; Escape in an open editor still cancels that cell only. An item that implements `IEditableObject` (a `DataRowView` does) gets one `BeginEdit` and one `EndEdit` or `CancelEdit` per row, and an `EndEdit` that throws refuses the row with its message; other items get the old values written back. `CellValueChanged` is raised per cell while the row is still open and not for a cancel, so save in `RowEditEnded` (or `RowEditEndedCommand`) instead.

A sort from code moves the row and the edit follows it. When the row leaves the view (a filter from code, a collapsed group), the edit commits, or is taken back if the row is refused; when the item is removed from the collection, or the row is deleted, it is taken back. Making the grid read-only takes it back too. `RowValidating` and `RowEditEnded` are also raised when an [edit form](#editing-in-a-form) saves, in either mode.

### Adding rows in the grid

`NewRowPosition` shows a row that adds an item in place, after the last row (`Bottom`) or fixed above the first one (`Top`):

```xml
<kumiko:KumikoDataGrid ItemsSource="{Binding Employees}" NewRowPosition="Bottom" />
```

```csharp
kumiko.AddingNewItem += (_, e) => e.NewItem = new Employee { Department = "Sales", IsActive = true };
kumiko.NewItemCommitted += (_, e) => Console.WriteLine($"Store {e.DataItem}, at {e.SourceIndex}");
```

A tap on the row, or Enter, F2, Space or typing with the keyboard on it, raises `AddingNewItem` for the item and its initial values; without a handler the grid calls the parameterless constructor of the collection's item type (through reflection, so set `NewItem` under Native AOT and full trimming). The first editable cell opens, and Enter or Tab goes on to the next one; Space or a tap toggles a check box. The item is a [row edit](#editing-a-row-as-a-whole) of its own in either `EditCommitUnit`, and **is not in the collection** until the row commits: after Enter or Tab on the last cell, on Ctrl/Cmd+Enter or `CommitRowEdit()`, or on leaving the row. Then `RowValidating` runs (its `RowIndex` is -1), the item is added once to the end of `ItemsSource`, `RowEditEnded` and `NewItemCommitted` (and `NewItemCommittedCommand`) are raised, the new row takes its place in the sort order, and the keyboard is on the new-item row again. A refused item stays in the row with its message. Escape with no open editor, or `CancelRowEdit()`, drops the item, and so does leaving the row before anything was entered. `BeginAddNew()` starts an item from a button.

With the keyboard, Down from the last row or Ctrl/Cmd+End reaches a bottom row, and Up from the first row or Ctrl/Cmd+Home a top one. The row is not a row of the view: it is not counted, selected, exported, searched or summarized. It is hidden while nothing can be added: in a read-only grid, and when `ItemsSource` is not a writable, resizable `IList` (an array, a read-only collection, a query, a [remote source](#remote-data), a `DataView`, which must create its rows itself). With `EditMode="Form"` it opens a form for the new record instead.

### Editing in a form

On a phone, editing a wide record cell by cell is slow. With `EditMode="Form"` the edit triggers (a double tap, Enter, F2, typing, the row menu's Edit) open the current row's record in a form built from the columns instead of a cell editor: one labeled native editor per visible column, then Cancel and Save. On MAUI the form is a modal page pushed with the grid's `Navigation` (so the grid must be in a page of a window); on Uno it is a `ContentDialog` in the grid's `XamlRoot`. Boolean cells still toggle in place.

```xml
<kumiko:KumikoDataGrid ItemsSource="{Binding Employees}" EditMode="Form" />
```

`ShowEditForm(item)` and `ShowNewItemForm(newItem)` open the form from code in either mode. A new record is added to the end of `ItemsSource` only when the form saves, so `ItemsSource` must be a list the grid can change (an `ObservableCollection<T>` or a `List<T>`).

```csharp
kumiko.ShowEditForm(employee);                                    // edit a record
kumiko.ShowNewItemForm(new Employee { Department = "Sales" });    // add one, with your defaults

kumiko.EditFormClosed += (_, e) =>
    Console.WriteLine(e.Committed ? $"Saved {e.Form.DataItem}" : "Canceled");
```

The fields come from the visible columns, in on-screen order: text and template columns get a text box, numeric columns a number box, Boolean columns a check box (three-state ones a three-way choice on MAUI), date, date-time and time columns native pickers, and combo box and picker columns a list of their `EditorItems`. Image, progress bar, selection and action-button columns are left out. A field is read-only when its column or the grid is, or when its property has no setter. Save converts every changed field in the grid's `Culture`, runs the grid's `CellValidator` (with the record's row, or -1 for a new one) and writes all of them as one change: one view rebuild, `IEditableObject.BeginEdit`/`EndEdit` around it when the record implements it, then the record's own validation (`IDataErrorInfo`, `INotifyDataErrorInfo`) and `RowValidating`. A refused field shows its message under the editor and nothing is written; a warning is shown once and accepted on a second Save. After a save `CellValueChanged` is raised once per changed field, so code that saves on that event saves form edits too. Cancel writes nothing. In the form, Tab moves between fields, Return in a text field (MAUI) or Enter (Uno) saves, Escape (Uno) or the Android back button cancels; the first editable field takes the focus, every editor carries its field's label for screen readers, and "Saved" or the first error is announced. The titles and buttons come from `KumikoStrings` (`EditFormTitle`, `EditFormNewTitle`, `EditFormSave`, `EditFormCancel`).

The form is a host-neutral model, `KumikoEditForm` (`Item`, `IsNewItem`, `Fields`, `TryCommit`, `Cancel`, `SaveCommand`, `CancelCommand`); each `KumikoEditFormField` has `Label`, `Kind`, `IsReadOnly`, the pending `Value` (and `Text`, `SelectedChoiceIndex`, `Choices`) and `Error`. To lay the fields out yourself, set `EditFormTemplate`: its content replaces the generated fields, with the form as its `BindingContext` (MAUI) or `DataContext` (Uno), and the page or dialog keeps its title and buttons. To show your own UI instead (a side panel, a Shell route), handle `EditFormOpening`, set `Handled` and commit or cancel `e.Form` yourself; `Cancel` shows no form at all.

```csharp
kumiko.EditFormOpening += (_, e) =>
{
    e.Handled = true;                                  // the app shows its own UI for e.Form
    e.Form.GetField("Name")!.Text = "Prefilled";
    if (!e.Form.TryCommit(out var invalid))           // later, from your Save button
        Console.WriteLine($"{invalid[0].Label}: {invalid[0].Error}");
};
```

### Undo and redo

With `IsUndoEnabled` the grid remembers committed cell edits, and Ctrl/Cmd+Z takes them back:

```csharp
kumiko.IsUndoEnabled = true;

using (kumiko.EditSession.UndoStack.BeginGroup("Discount")) // several edits, one step
{
    // edits committed here, and changes given to UndoStack.Record, undo together
}

kumiko.Undo();
kumiko.Redo();
```

A step is one committed cell or check box, one saved [edit form](#editing-in-a-form) or, with `EditCommitUnit="Row"`, one [row](#editing-a-row-as-a-whole). Steps refer to the item and the column, so they still work after sorting, filtering or grouping; the restored cell becomes current and scrolls into view. Ctrl/Cmd+Y or Ctrl/Cmd+Shift+Z redoes, until a new edit is made; while a text editor is open, the keys undo its typing instead. `Undo()`, `Redo()`, `UndoCommand` and `RedoCommand` are for toolbar buttons, with `CanUndo` and `CanRedo`, and `MaxUndoDepth` (100) limits the history. `CellValueChanged` is raised for each restored cell, with its `Item`, so an app that saves on that event saves it; `RowValidating` and `RowEditEnded` are not raised.

A cell is left alone when its item or column is gone, when it is read-only now or when something else changed it since the edit, and on redo also when validation refuses the value. `EditSession.UndoStack.Applied` reports the changed and the skipped cells with the reason. Adding and deleting rows is not undone. `UndoStack.Record` adds changes your code has already written to the items. The history holds on to the items in it, and is cleared when `ItemsSource` is replaced, when the collection raises a reset (a `DataView` does when its sort or filter changes), and when the grid is detached.

### Deleting rows

Set `AllowDeleting` and the Delete key removes the selected rows from `ItemsSource` (on a Mac keyboard the key labeled Delete arrives as Backspace, so Command+Backspace does the same; plain Backspace never deletes rows). The key works while no editor is open, in a grid that is not read-only, and with at least one selected row: with no selection it stays with the page. `DeleteSelectedRows()` does the same from code or a button, whatever `AllowDeleting` says, and `DeleteRows(items)` removes given items, selected or not (a swipe item's or a row button's one row), through the same flow.

```csharp
kumiko.AllowDeleting = true;                 // the Delete key (Command+Backspace on a Mac)

kumiko.RowsDeleting += (_, e) =>             // before anything is removed
{
    Console.WriteLine($"Deleting {e.Items.Count} rows ({e.Trigger})"); // e.Items: the data items, in view order
    if (e.Items.Count > 100) e.Cancel = true;                          // Cancel keeps the rows
};
kumiko.RowsDeleted += (_, e) => Console.WriteLine($"{e.Result}");      // Removed, or why not

bool deleted = kumiko.DeleteSelectedRows();  // from a button or a menu: the same flow and events
```

The flow is: an open edit is committed first (a refused commit stops the delete), `RowsDeleting` is raised, the items are removed from the bound collection in one go (`KumikoSource.RemoveItems`, one view rebuild however many rows), and `RowsDeleted` is raised. Afterwards the current cell moves to the row that took the first deleted row's place (or the new last row), in the same column, and that row becomes the selection, so pressing Delete again keeps working. Sorting, filtering and grouping make no difference: items are removed from the collection, not by row number, and group header and summary rows are never deleted. Deleting needs an `ItemsSource` the grid can change, an `ObservableCollection<T>` or a `List<T>`; with an array, a read-only list or a plain `IEnumerable` nothing is removed and `RowsDeleted.Result` is `NotSupportedSource`. There is no undo. A deletion is announced to a screen reader ("3 rows deleted", `KumikoStrings.AnnounceRowsDeleted` and `AnnounceRowDeleted`).

`RowsDeleting` is synchronous, so it cannot wait for a dialog. To confirm, cancel the event, ask, and remove the items yourself:

```csharp
kumiko.RowsDeleting += async (_, e) =>
{
    e.Cancel = true;                          // set before the first await
    var items = e.Items;
    if (await ConfirmAsync($"Delete {items.Count} rows?"))
        kumiko.DataSource.RemoveItems(items); // the same removal, in one rebuild

    static Task<bool> ConfirmAsync(string question) => Task.FromResult(true); // show your dialog here
};
```

In MVVM bind `RowsDeletingCommand`: it is executed with the `KumikoRowsDeletingEventArgs` as its parameter before your `RowsDeleting` handlers, and can set `Cancel` like they can.

```xml
<kumiko:KumikoDataGrid ItemsSource="{Binding Employees}"
                       AllowDeleting="True"
                       RowsDeletingCommand="{Binding ConfirmDeleteCommand}" />
```

### Custom editors

For a `Template` column, an `EditorDescriptor` describes the editor:

```csharp
var rating = new KumikoColumn
{
    Header = "Rating",
    PropertyName = "Rating",
    ColumnType = KumikoColumnType.Template,
    EditorDescriptor = new NumericUpDownEditorDescriptor { Minimum = 0, Maximum = 10, Step = 1 },
};
```

To create the editor yourself, set `EditorFactory`. Its `CellEditorContext` carries the value, the cell bounds, the grid's culture and the character typed to open the edit (`InitialCharacter`, null for a double-tap or F2):

```csharp
var notes = new KumikoColumn
{
    Header = "Notes",
    PropertyName = "Notes",
    ColumnType = KumikoColumnType.Template,
    EditorFactory = context => new DrawnTextBox
    {
        Bounds = context.Bounds,
        Text = context.InitialCharacter?.ToString() ?? context.Value?.ToString() ?? "",
        MaxLength = 200,
    },
};
```

A reusable editor is an `EditorDescriptor` subclass. It overrides `CreateEditor(CellEditorContext)`, the same context `EditorFactory` gets; a renderer that implements `ICellEditorProvider` implements the same method:

```csharp
public sealed class UpperCaseEditorDescriptor : EditorDescriptor
{
    public override DrawnComponent? CreateEditor(CellEditorContext context) => new DrawnTextBox
    {
        Bounds = context.Bounds,
        Text = (context.InitialCharacter?.ToString() ?? context.Value?.ToString() ?? "").ToUpperInvariant(),
    };
}
```

The precedence is `EditorFactory`, then `EditorDescriptor`, then a `CustomCellRenderer` that implements `ICellEditorProvider`, then a text box. Upgrading from `1.0.0-preview.1` or earlier, which had the `(value, bounds)` shapes: replace `CustomEditorFactory = (value, bounds) => ...` with `EditorFactory = context => ...`, read `context.Value` and `context.Bounds`, and override or implement `CreateEditor(CellEditorContext)` in place of `CreateEditor(object?, KumikoRect)` (see the [changelog](CHANGELOG.md)).

A custom editor's value is committed when it implements `IValueEditor` (`Value`, `HasValue`, `IsDirty`); all built-in editors do.

---

## Validation

An edit is written only when the user changed the value. Opening an editor and leaving it never touches the cell: a combo box or picker whose cell value isn't in its list opens with nothing selected, and a date picker opens empty on an empty cell and keeps the cell's time of day when a new date is picked.

When a changed value is committed (Enter, Tab, leaving the cell), it goes through these steps:

1. **Conversion** to the property's type, in `DataSource.Culture`: every numeric type (whole numbers only for integer types, and in range), `decimal` at full precision, `bool`, `char`, `Guid`, enums (by name, or by a defined number), `DateTime`, `DateTimeOffset`, `DateOnly`, `TimeOnly`, `TimeSpan`, `string`, and the nullable form of each. Blank text clears a nullable property and is an error for a non-nullable one. Text that doesn't convert is an error ("Enter a number.", "Enter a whole number.", "Enter a valid date.", ...). The conversion is `KumikoValueConverter.TryConvert`, which you can call yourself.
2. **The grid's validator**, `CellValidator` (a host property, also on `EditSession`), with the converted value.
3. **The property's validation attributes**, with `AnnotationValidation="On"` (see [Validation attributes](#validation-attributes)).
4. **The write.** A setter that throws is an error, and its exception message is shown.
5. **The item's own validation.** `IDataErrorInfo` and `INotifyDataErrorInfo` are checked with the new value in place; an error writes the original value back.

```csharp
kumiko.CellValidator = (row, column, value) => value switch
{
    int quantity when quantity > 100 => CellValidationResult.Error("At most 100."),
    int quantity when quantity > 50 => CellValidationResult.Warning("That's a large order."),
    _ => CellValidationResult.Valid,
};

kumiko.ValidationFailed += (_, e) =>
    Console.WriteLine($"{e.Column.Header}: {e.Message} ({e.Severity}, committed: {e.Committed})");
```

| Result | Editor | Item | `ValidationFailed` |
|---|---|---|---|
| Error | stays open, with a red outline, an icon and the message under the cell | unchanged | raised, `Committed = false` |
| Warning, first commit | stays open, with an orange outline and the message | unchanged | raised, `Committed = false` |
| Warning, same value committed again | closes | written | raised, `Committed = true` |
| Info (`Severity = ValidationSeverity.Info`) | closes | written | raised, `Committed = true` |

Changing the value in the editor clears the message. While a value is refused, the gestures that would end the edit (sorting, filtering, grouping, a tap or long press on another cell, Tab, Enter, the navigation keys) are ignored and the editor stays focused. The editor shows numbers and dates in the grid's culture (`3,5` under `de-DE`), so the text parses back to the same value. `DataSource.SetCellValue` converts the same way and returns whether the value was written.

### Validation attributes

Models that already declare their rules with `System.ComponentModel.DataAnnotations` attributes need not restate them in a `CellValidator`. Set `AnnotationValidation` (`KumikoAnnotationValidation`, a host property, also on `EditSession`) to `On`, and a commit or a check box toggle is refused, before the item is written, when a validation attribute of the edited property rejects the converted value: `[Required]`, `[Range]`, `[StringLength]`, `[RegularExpression]`, `[EmailAddress]` and the others, and your own `ValidationAttribute` subclasses. The default is `Off`, so models that carry attributes for another framework behave as before.

```csharp
using System.ComponentModel.DataAnnotations;
using KumikoUI.Core.Data;

[KumikoGridItem]
public class Order
{
    [Required(ErrorMessage = "Enter the customer's name.")]
    [StringLength(20)]
    public string Customer { get; set; } = "";

    [Range(1, 99)]
    [Display(Name = "Quantity ordered")] // "The field Quantity ordered must be between 1 and 99."
    public int Quantity { get; set; }
}
```

```xml
<kumiko:KumikoDataGrid ItemsSource="{Binding Orders}" AnnotationValidation="On" />
```

- **Messages** come from the attribute: its `ErrorMessage`, its resource-based message (`ErrorMessageResourceType` and `ErrorMessageResourceName`), or the framework's default message, formatted with the display name from `[Display(Name = ...)]` (read from its `ResourceType` in the current culture) or the property name. A refused value is shown and reported like any other error (`CurrentValidation`, `ValidationFailed`, the screen reader announcement), and `Required` runs first.
- **Order.** The check runs after `CellValidator` and before the write, so an invalid value never reaches the item (unlike the item's own validation, nothing is written back). A toggle is refused the same way, with `CellEndEdit` reporting `Committed = false`.
- **Scope.** Only property attributes are checked. For a nested path (`Address.City`) the rules of the last segment run on the object that declares it. Columns written through `ValueSetter` are not checked. Class-level rules (`IValidatableObject`, a class `[CustomValidation]`) are not part of cell validation.
- **Native AOT and trimming.** For `[KumikoGridItem]` types the source generator emits code that constructs each attribute with its arguments and calls `ValidationAttribute.GetValidationResult` with a `ValidationContext` that names the property, so no attribute is read through reflection. An attribute whose constructor requires unreferenced code (`[MaxLength]`, `[MinLength]`, `[Length]`, `[Compare]`, `[Range(typeof(...), ...)]`) is checked only while reflection property access is supported, and the generator says so (`KUMIKO004`, info); one it cannot construct (an attribute type the generated code cannot name) is reported as `KUMIKO003` and not checked. Other types are validated through reflection while it is supported; with it off, their attributes are ignored and a warning is traced once per type. A hand-written `IKumikoAccessorProvider` states the rules with the `KumikoPropertyAccessor` constructor that takes an `IKumikoPropertyValidator` (for example a `KumikoAnnotationValidator`); passing null there means "no rules".

---

## Localization

KumikoUI ships a table of its own text (labels, filter popup, validation messages and screen-reader announcements) for eight languages: German (`de`), Spanish (`es`), French (`fr`), Italian (`it`), Japanese (`ja`), Korean (`ko`), Brazilian Portuguese (`pt-BR`) and Simplified Chinese (`zh-Hans`). Any other culture gets English. Pick a table with `KumikoStrings.ForCulture`, which falls back through the parent cultures (`de-AT` uses `de`), or let the data source follow its culture:

```csharp
// One language, chosen by you
kumiko.DataSource.Strings = KumikoStrings.ForCulture(CultureInfo.GetCultureInfo("ja-JP"));

// Strings follows Culture (CurrentUICulture while Culture is null), until you assign Strings
kumiko.DataSource.UseCultureStrings = true;
kumiko.DataSource.Culture = CultureInfo.GetCultureInfo("fr-FR");
```

`UseCultureStrings` is off by default, so an app that already sets `Culture` keeps its text until it opts in. `KumikoStrings.AvailableCultures` lists the shipped names. The translations are machine drafts that still need a native-speaker review, so check the ones you show; a table is a record, so `KumikoStrings.ForCulture(culture) with { FilterOk = "Go" }` corrects one string. The sample apps' Events page has a language picker. To add or fix a language, see [Contributing a translation](CONTRIBUTING.md#contributing-a-translation).

Two settings on the data source localize the grid:

```csharp
var source = kumiko.DataSource;

// Numbers, dates, text order, and the date picker's month names, day names and AM/PM
source.Culture = CultureInfo.GetCultureInfo("de-DE");

// Every piece of text the grid draws or reports on its own
source.Strings = KumikoStrings.Default with
{
    GroupPanelLabel = "Gruppiert nach:",
    BlankGroupText = "(Leer)",
    SummarySum = "Summe: ",
    FilterSelectAll = "Alle auswählen",
    FilterOk = "Übernehmen",
    FilterCancel = "Abbrechen",
    FilterConditionsTab = "Bedingungen",
    FilterTextStartsWith = "Beginnt mit",
    SortTextAscending = "A bis Z sortieren",
    SortNumericAscending = "Aufsteigend sortieren",
    EnterNumber = "Geben Sie eine Zahl ein.",
};
```

`KumikoStrings` is a record: start from `KumikoStrings.Default` (English) and replace what you need. It covers the filter panel and its summary (`FilterPanel...`; the phrases put the column at `{0}` and the value at `{1}`), the grouping panel label and the group for empty values, the default summary labels, the filter popup (including its type-aware sort rows, its `FilterValuesTab` and `FilterConditionsTab`, `FilterAnd`, `FilterOr`, `FilterValuePlaceholder` and one string per condition operator: `FilterText*`, `FilterNumber*` and `FilterDate*`), the search panel, the empty view (`EmptyViewNoItems` and `EmptyViewNoMatches`), the PDF export's "(continued)" and page footer (`ExportGroupContinued`, `ExportPageFooter`, `ExportPageFooterWithoutCount`), the default print job name (`PrintJobName`) and the validation messages. A message with `{0}` is a format string; keep the placeholder. Setting `Strings` or `Culture` rebuilds the view, so group headers and summaries follow.

---

## Selection

```xml
<kumiko:KumikoDataGrid GridSelectionMode="Multiple" />
```

| `KumikoSelectionMode` | Behavior |
|---|---|
| `None` | Nothing is selected; the current cell still moves |
| `Single` | One item at a time |
| `Multiple` | Each tap toggles the item |
| `Extended` (default) | A tap selects one item, Shift extends a range, Ctrl toggles |

Selection is by row and tracks **items**, not row numbers: after a sort, filter, regroup or collection change the same items stay selected (items that are filtered out or removed leave the selection), and the current cell stays on its item and column. Group header and summary rows are never selected. To select cells instead of rows, see [Selecting cells](#selecting-cells).

A tap on the empty part of the rows area (below the last row or right of the last column) commits an open edit and clears the selection and the current cell. Set `ClearSelectionOnEmptyAreaTap="False"` to keep them.

### Selection in code

```csharp
var selection = kumiko.Selection;
IReadOnlySet<object> items = selection.SelectedItems; // the selected data items
IReadOnlySet<int> rows = selection.SelectedRows;      // their visible rows right now
object? current = selection.CurrentItem;              // the current cell's item

selection.Select(employee);   // or Deselect(employee)
selection.SelectRange(0, 9);  // visible rows 0 to 9 (data rows only)
selection.SelectAll();
selection.Clear();

selection.SelectionChanged += (_, e) =>
{
    // e.AddedItems, e.RemovedItems, e.SelectedRows, e.CurrentCell
};
```

### Choosing what can be selected

`CanSelectItem` gets a row's item and returns false for one that must never be selected, such as an inactive record:

```csharp
kumiko.CanSelectItem = item => ((Employee)item).IsActive;

employee.IsActive = false;
kumiko.RefreshSelectability(); // the rule's answer changed: drop the rows it rejects now
```

The rule holds for every way to select: taps, Ctrl and Shift, the keyboard, Ctrl+A, the selection column, `Selection` methods and bindings. A range or a select-all takes the rows it can and skips the rest. The current cell can still rest on such a row, so it can be read, copied from and edited: a tap or an arrow key moves there and leaves the selection as it was. In a selection column its box is drawn dimmed, a screen reader hears it as disabled and is not offered to select the row, and the header box is checked when every row that can be selected is. A row menu opened on it clears the selection, so Copy and Delete never act on rows elsewhere. An item your view model adds to a bound `SelectedItems` list is removed from the list again.

To refuse a particular change instead, handle `SelectionChanging` (or bind `SelectionChangingCommand`, which gets the same arguments) and set `Cancel`:

```csharp
kumiko.SelectionChanging += (_, e) =>
{
    // e.AddedItems, e.RemovedItems, e.Reason (Pointer, Keyboard, SelectAll, Programmatic or Binding)
    if (kumiko.Selection.SelectedItems.Count + e.AddedItems.Count - e.RemovedItems.Count > 10)
        e.Cancel = true;
};
```

A canceled change raises no `SelectionChanged` and leaves the bound properties as they were; a bound list is put back. The event is not raised for items that leave the selection because they left the view (filtered out or removed), and the selection cannot be changed from inside a handler.

### Selecting cells

Set `GridSelectionUnit` to select cells, one at a time or as ranges, as a spreadsheet does:

```xml
<kumiko:KumikoDataGrid GridSelectionUnit="Cell" />
```

| `KumikoSelectionUnit` | What is selected |
|---|---|
| `Row` (default) | Whole rows, as described above |
| `Cell` | Cells and ranges of cells |
| `RowOrCell` | The same, for grids where whole rows matter too: fully selected rows are highlighted over the full width, Space toggles a row, and with `AllowDeleting` on the Delete key deletes rows while nothing but whole rows is selected |

`GridSelectionMode` still says how much: one cell (`Single`), a toggle per tap (`Multiple`) or ranges (`Extended`). In `Extended` mode:

- A click selects a cell. Drag, or Shift-click, selects a range; Ctrl (Cmd) starts another one, and Ctrl-clicking a selected cell takes it out. Dragging past an edge scrolls.
- With a finger, long-press a cell and drag; a drag without the long press scrolls as always. With `AllowRowDragDrop` on, the long press drags the row instead.
- A click on a row's drag handle selects the row, and on the corner above the handles everything. `HeaderClickAction="SelectColumn"` makes a click on a column header select the column instead of sorting it.
- Shift with the arrows, Home, End, Page Up and Page Down extends the range; Ctrl (Cmd) with an arrow goes to the first or last row or column. Ctrl+Space widens the range to its whole columns, Shift+Space to its whole rows, and Ctrl/Cmd+A selects everything.

The selected cells are filled with `SelectionColor`, and the range that keys and drags change has an outline (`SelectionBorderColor`, `SelectionBorderWidth`).

A range is a rectangle on the screen, across frozen panes and group rows alike (group rows hold no cells). It stays on its items and columns: after a sort, a filter or a regroup the same cells are selected, in as many rectangles as that takes, and cells whose row or column is hidden or removed leave the selection. Whole columns and select-all take in rows that arrive later. Only the rectangles are stored, so selecting everything in a grid with a million rows costs nothing.

```csharp
var selection = kumiko.Selection;
selection.SelectRange(new CellPosition(0, 1), new CellPosition(9, 3)); // visible row, index into Columns
selection.AddRange(KumikoCellRange.EntireDisplayColumns(2, 2));               // ranges count columns as displayed
selection.SelectColumns(kumiko.Columns[0], kumiko.Columns[0], KumikoSelectionOperation.Add); // a whole column, kept beside the rest
selection.SetSelectedRanges(new[] { new KumikoCellRange(0, 4, 0, 0) }); // top row, bottom row, first and last column

KumikoCellSelection cells = kumiko.CellSelection;
long count = cells.CellCount;
foreach (KumikoCellInfo cell in cells.EnumerateCells()) { /* cell.DataItem, cell.Column */ }
```

`CellSelection` on the grid is a read-only bindable property that gets a new snapshot whenever the cells change. `SelectedItem`, `SelectedItems` and `SelectedRows` hold the rows whose cells are all selected, and so do layouts and `KumikoExportRows.Selected`. `SelectionChanged` is raised for every change of the cells, with the new `CellSelection` in its arguments and empty item lists when no whole row came or went; `SelectionChanging` can cancel it. `CanSelectItem` holds for cells too: a range passes over the rows it rejects.

### Selection in MVVM

Both hosts expose the selection as bindable properties:

```xml
<kumiko:KumikoDataGrid ItemsSource="{Binding Employees}"
                       SelectedItem="{Binding SelectedEmployee, Mode=TwoWay}"
                       SelectedItems="{Binding SelectedEmployees, Mode=OneWay}"
                       SelectedIndex="{Binding SelectedRow, Mode=TwoWay}"
                       SelectionChangedCommand="{Binding SelectionChangedCommand}" />
```

| Property / event | Meaning |
|---|---|
| `SelectedItem` (two-way) | The primary selected item: the current cell's item while it is selected, otherwise the item selected last; null when nothing is selected. Setting it selects only that item and moves the current cell to it. |
| `SelectedItems` (`IList`) | The selected items. By default an `ObservableCollection<object>` the grid owns and keeps in sync. Bind your own list to have the grid select its items and keep it updated; if it implements `INotifyCollectionChanged`, adding or removing items selects and deselects in the grid. Set null to go back to the owned collection. |
| `SelectedIndex` (two-way) | The visible row of `SelectedItem`, or -1; it follows the item through sort and filter. Setting it selects the item at that row. |
| `CurrentCell` (two-way) | The keyboard-focus cell as a `CellPosition` (visible row and column). |
| `SelectionChanged` | `KumikoSelectionChangedEventArgs` with `AddedItems` and `RemovedItems`; the properties above are already up to date. |
| `SelectionChangedCommand` | Executed on every selection change with `SelectionChangedCommandParameter`, or the event arguments when that is null. |

Setting `SelectedItem` to an item that is not visible, or any value in `None` mode, leaves the selection empty. A change made on one side is applied to the other without echoing back, so two-way bindings do not loop.

### Selection column

`Multiple` mode needs no modifier keys but gives no visible sign of what is selected, and `Extended` needs Ctrl and Shift, which a phone or tablet does not have. A selection column adds a narrow column of row check boxes, with a tri-state check-all box in its header: the touch way to select several rows.

```xml
<kumiko:KumikoDataGrid ShowSelectionColumn="True" GridSelectionMode="Extended" />
```

`ShowSelectionColumn` (default false) makes the grid add a column it owns as the first column and remove it again when you set the property back; it adds the column again when `Columns` is replaced or cleared, and it does nothing when `Columns` already holds a `KumikoSelectionColumn` you declared. To place the column yourself, or to set its freeze mode, declare it like any other column:

```csharp
kumiko.Columns.Insert(0, new KumikoSelectionColumn());
```

A `KumikoSelectionColumn` is 44 pixels wide (a touch-sized target), pinned to the left, read-only and centered, with no sorting, filtering, searching, resizing or reordering; Tab skips it. The whole cell is the target, not only the drawn box. It is left out of copy and of the saved layout, and it never shows a header menu button, filter icon or sort glyph.

| `KumikoSelectionMode` | A row's box | Header box |
|---|---|---|
| `None` | Drawn dimmed; a tap does nothing | Hidden |
| `Single` | Checking a row replaces the selection; unchecking clears it | Hidden |
| `Multiple` | Toggles that row, others stay | Shown |
| `Extended` | Toggles that row, others stay (no Ctrl needed) | Shown |

Shift-click on a box applies the clicked row's new state to every data row from the last toggled row; group rows are skipped. A click on the box commits an open edit first and never starts an edit, a row drag or a column drag. Space on a current cell in the selection column toggles its row, and Shift+Space range-toggles; the Left arrow can move onto the column.

The header box shows `Selection.CheckAllState`: unchecked when no row is selected, checked when every row of the view is, and the indeterminate dash otherwise. A click selects every row (when none or some are selected) or clears the selection (when all are, keeping the current cell). "Every row" means the data rows of the current view: rows a filter hides and rows inside collapsed groups are not counted (`KumikoSource.DataRowCount`), and with incremental loading it covers the loaded rows.

For checkbox-only selection, turn off selecting by tapping a row. A tap on a row then only moves the current cell, and the boxes are the way to select with a pointer (the keyboard still selects):

```csharp
kumiko.SelectOnRowClick = false;
```

Screen readers get the box names from `KumikoStrings.SelectRow` and `SelectAllRows` with a state (`CheckStateChecked`, `CheckStateUnchecked`, `CheckStateMixed`). A header toggle is announced as `AllRowsSelected` ("All 120 rows selected") or `SelectionCleared`. The selection column is drawn with the style's check box paints, so themes need no new members.

---

## Keyboard

### What each key does

The keys are handled in `KumikoUI.Core`, the same way on every host. Which keys reach the grid depends on the host and platform; see [Keys per platform](#keys-per-platform).

| Key | Outside an edit | While editing |
|---|---|---|
| Arrow keys | Move the current cell (Shift extends the selection). When [cells are selected](#selecting-cells), Ctrl (Cmd) goes to the first or last row or column. On a group header, Right expands and Left collapses | Move the caret; a key the editor doesn't use commits and moves |
| Right, Left in a `KumikoTreeGrid` | In the expander column, Right expands a collapsed row and Left collapses an expanded one; otherwise they move one cell. Left in the first cell of a row moves to the parent row | As above |
| Home / End | First / last cell in the row; with Ctrl, first / last cell in the grid | Caret to the start / end |
| Page Up / Page Down | Move one page of rows | Commit and move |
| Ctrl+Page Up / Ctrl+Page Down | Previous or next page, with [paging](#paging) | Commit and change the page |
| Alt+Home / Alt+End | First or last page, with [paging](#paging) | Commit and change the page |
| Tab / Shift+Tab | Next / previous tab stop, opening its editor when the column's triggers allow; past the last (first) one, the key is left to the page so focus moves on | Commit and move to the next / previous tab stop |
| Ctrl/Cmd+Enter | Commit the [row edit](#editing-a-row-as-a-whole) that is open (`EditCommitUnit="Row"`) | Commit the cell and the row, staying on the cell (`EditCommitUnit="Row"`) |
| Enter | Run the first action button of an action cell, toggle a Boolean cell, toggle a group header, or open the editor (`F2Key` trigger); otherwise left to the page | Commit and move down (and keep editing when `DismissKeyboardOnEnter` is false) |
| F2 | Toggle a Boolean cell or open the editor (`F2Key` trigger) | |
| Escape | Take back the open [row edit](#editing-a-row-as-a-whole); otherwise clear the selection and the current cell; with nothing to clear, left to the page | Cancel the edit |
| Space | Toggle a Boolean cell, toggle a group header, or toggle the current row's selection. When [cells are selected](#selecting-cells), Ctrl+Space selects whole columns and Shift+Space whole rows | Types a space |
| Ctrl+A | Select all rows; every cell when [cells are selected](#selecting-cells) (Cmd+A too) | Select all text |
| Delete, Cmd+Backspace on Apple keyboards | Delete the selected rows when `AllowDeleting` is true, after `RowsDeleting` (see [Deleting rows](#deleting-rows)); while cells are selected, empty them instead ([Cutting and clearing cells](#cutting-and-clearing-cells)); otherwise left to the page | Delete the character after the caret |
| Ctrl/Cmd+C | Copy the selected rows or cells (see [Copying rows](#copying-rows)) | Copy the selected text |
| Ctrl/Cmd+X | Cut the selected cells (see [Cutting and clearing cells](#cutting-and-clearing-cells)); while rows are selected, left to the page | Cut |
| Ctrl/Cmd+V | Paste into the cells when `AllowPasting` is true (see [Pasting cells](#pasting-cells)); otherwise left to the page | Paste |
| Ctrl/Cmd+Z | Undo the last committed edit (with `IsUndoEnabled`, see [Undo and redo](#undo-and-redo)); with nothing to undo, left to the page | Undo typing |
| Ctrl/Cmd+Y, Ctrl/Cmd+Shift+Z | Redo the last undone edit (with `IsUndoEnabled`) | Redo typing |
| Menu key, Shift+F10 | Open the column menu of the current cell's column (with `IsColumnMenuEnabled`, see [Column menu](#column-menu)); otherwise left to the page | |
| Ctrl/Cmd+F | Open the search panel, or return to it, when `AllowSearchPanel` is true; otherwise left to the page ([Searching](#searching)) | Commit the edit and open the search panel (when `AllowSearchPanel` is true) |
| Ctrl/Cmd+Shift+F | Go to the [filter row](#filter-row) when it is shown; otherwise left to the page | Commit the edit and go to the filter row |
| Ctrl/Cmd+Shift+L | Clear every filter while the [filter panel](#filter-panel) is shown and something is filtered; otherwise left to the page | Commit the edit and clear every filter |
| Ctrl+Z, Ctrl+Shift+Z, Ctrl+Y | | Undo, redo (a word at a time) |
| Alt+Down / Alt+Up | Open / close the [details](#row-details) of the current row; with Ctrl/Cmd, of every row (when row details are on) | |
| A character | Open the editor with that character (`Typing` trigger) | Type it |

Tab stops at every visible column that isn't read-only, whatever its type, unless the column sets `AllowTabStop="False"`. Tab and Shift+Tab never trap focus: with no current cell, or no further tab stop, the grid leaves the key unhandled and the host moves focus to the next control. The current cell is always scrolled fully into view, clear of the grouping panel, header, top summaries, frozen rows and columns, sticky group headers and the pinned footer. The filter popup and the column menu handle their own keys while they are open: in the menu, Up and Down move over the enabled items, Home and End go to the first and the last, a letter goes to the next item starting with it, Enter or Space chooses, and Escape, Tab or the Menu key closes it. The search panel handles its own keys while it has the keyboard (Enter and Shift+Enter: next and previous match; Escape: close).

### Remapping keys

Outside an edit, the keys above are a table: `KeyBindings` (on the grid and on `KumikoInputController`) maps a `KumikoShortcut` (a `KumikoKey` and its `InputModifiers`) to a `KumikoKeyCommand`. `KumikoKeyBindings.CreateDefault()` is the table the grid starts with, and behaves exactly as the fixed keys always did. A lookup is exact, so Shift+Enter and Enter are two entries (the default table lists every Shift, Control, Alt and Meta combination the grid ever accepted for a key); a change names only the combination it changes.

```csharp
// Enter moves right instead of opening the editor
kumiko.KeyBindings[new KumikoShortcut(KumikoKey.Enter, InputModifiers.None)] = KumikoKeyCommand.MoveRight;

// Escape no longer clears the selection: the key is left to the page
kumiko.KeyBindings.Remove(new KumikoShortcut(KumikoKey.Escape, InputModifiers.None));

// Ctrl+D selects all rows (letters, digits and F1 to F12 are keys too)
kumiko.KeyBindings[new KumikoShortcut(KumikoKey.D, InputModifiers.Control)] = KumikoKeyCommand.SelectAll;
```

A shortcut bound to `KumikoKeyCommand.None` does nothing and is never used for typing; a shortcut that is not in the table is not a grid command, and a character typed with it still opens the editor (`Typing` trigger). `Remove` and `None` both leave the key unhandled, so the page can use it. A letter or a digit reaches the grid as a key only with Ctrl (Cmd on Apple keyboards) held; F1 to F12 always do. The commands and the keys do the same thing as before: `Activate` is Enter, `BeginEdit` F2, `ToggleSelection` Space, `DeleteRows` Delete (it still needs `AllowDeleting`), `OpenContextMenu` the Menu key.

The shortcuts of the features you turn on are commands too: `Undo` and `Redo`, `CommitRow`, `ClearFilters` and `FocusFilterRow`, the edges of the cells (`MoveFirstRow`, `MoveLastColumn`, …), `SelectRows`, `SelectColumns` and `SelectAllCells`, `ExpandRowDetails` and its counterparts, and `NextPage`, `PreviousPage`, `FirstPage` and `LastPage`. While such a feature is off its command does what the key did without it (Ctrl+Page Down, `NextPage`, is then `MovePageDown`). `CommitRow`, `ClearFilters`, `FocusFilterRow` and the paging commands also work during an edit when their shortcut has Ctrl, Cmd or Alt. The new-item row, the filter row, the column headers, the grouping chips and a tree's Left and Right go by the same table: a key bound to `MoveDown` is Down there as well.

`GridKeyDown` (and, on both hosts, `GridKeyDownCommand`) is raised for every key press, after an open popup had its chance and before the cell editor and the grid: `KumikoGridKeyEventArgs` has the `Key`, `Character`, `Modifiers`, `IsEditing`, `CurrentCell` and the `Command` the grid would run (`None` for an unbound key and while editing). Set `Handled` to take the key: the grid and the editor never see it, and the host reports it handled. The arguments are one reused instance, so read them during the event. On Uno it is a separate event from `UIElement.KeyDown` and `UIElement.PreviewKeyDown`, which keep working on the grid. The editor's own keys (caret movement and the Enter, Escape and Tab rules of an open edit) are not remappable; intercept them in `GridKeyDown`. Take care when removing navigation keys: without them the grid can be unusable without a pointer. Remapping changes no screen-reader announcement. The Events page of both sample apps logs `GridKeyDown` and binds Ctrl+D.

### Keys on the column headers

Set `AllowHeaderKeyboardNavigation` (off by default) to let the keyboard reach the column headers and the [grouping panel](#grouping-by-the-user), so sorting, filtering and the header's menu need no pointer:

```csharp
kumiko.AllowHeaderKeyboardNavigation = true;
```

| Key | In the rows | On a column header | On a grouping chip |
|---|---|---|---|
| Ctrl/Cmd+Up, or Up on the first row | Go to the header of the current column (Up goes to the [filter row](#filter-row) first when it is shown) | Go to the grouping panel, when the grid is grouped | |
| Down | | Go to the filter row when it is shown, otherwise back to the rows | Go to the current column's header |
| Escape | | Back to the current cell | Back to the current cell |
| Left, Right, Home, End | | Previous, next, first, last header on screen, scrolled into view | Previous, next, first, last level |
| Enter, Space | | Sort, as a click does; with Ctrl/Cmd or Shift, add to the sort. On a selection column, check or clear every row | Reverse the level's sort |
| Alt+Down | Open the filter popup of the current column | Open the filter popup; the header has the keyboard again when it closes | |
| Menu key, Shift+F10 | Raise `ContextMenuRequested` for the current cell, then open the grid's own menu | The same for the header | |
| Ctrl/Cmd+Left, Ctrl/Cmd+Right | | Move the column within its pane and band (`AllowReorder`), raising `ColumnReordered` | Move the level |
| Delete, Backspace | | | Remove the level |
| Tab, Shift+Tab | | Go on from the current cell, as in the rows | The same |

The focused header is outlined like the current cell, whose place and the selection do not change. `ContextMenuRequested` raised by a key has `Trigger` `KumikoContextTrigger.Keyboard` and the bottom left corner of the cell or header as its position. A screen reader hears the header's name, its sort and whether it is filtered (with `AnnounceChanges` on). `InputController.FocusArea`, `FocusedHeader` and `FocusAreaChanged` tell where the keyboard is, and `FocusColumnHeader` moves it there in code.

### Keys per platform

Each host captures the keyboard through a native input view, and that decides which keys arrive: a hidden `TextBox` on Uno, a `UITextInput` responder on MAUI for iOS and Mac Catalyst, an input view on MAUI for Android, and the grid's own platform view on MAUI for Windows. This table is derived from the host code (`KumikoUI.Uno/Input/InputMapping.cs`, `KumikoUI.Maui/KeyInputResponder.cs`, `KumikoUI.Maui/AndroidTextInputMapper.cs` and `KumikoUI.Maui/Input/WindowsKeyInput.cs`); the device results are in [docs/maui-verification.md](docs/maui-verification.md) and [docs/uno/verification.md](docs/uno/verification.md).

| Key | Uno, every head (hardware keyboard) | MAUI on iOS and Mac Catalyst | MAUI on Android (hardware keyboard) | MAUI on Windows |
|---|---|---|---|---|
| Characters, Space, Backspace, Enter | Yes | Yes | Yes | Yes |
| Arrow keys (with Shift) | Yes | Yes | Yes | Yes |
| Home, End, Page Up, Page Down | Yes | Yes | Yes | Yes |
| Tab, Shift+Tab | Yes | Yes | Yes; past the last tab stop Android moves focus on | Yes |
| Escape, F2, Delete | Yes | Yes | Yes | Yes |
| Cmd+Backspace (delete rows, clear cells) | Yes, with Cmd (Windows key on Windows) | Yes, with Cmd; claimed only while no editor is open and there are rows to delete (`AllowDeleting`) or cells to clear | No | No |
| Ctrl+A, editor undo / redo | Yes; Cmd works as Ctrl on macOS, iOS and WebAssembly | Yes, with Cmd | Yes (Ctrl or Meta) | Yes |
| Ctrl/Cmd+C, X, V | Yes | Yes | Yes | Yes |
| Menu key, Shift+F10 | Yes | Yes (a keyboard with a Menu key, or Shift+F10) | Yes (the Menu key, or Shift+F10) | Yes |
| Ctrl/Cmd+F (search panel) | Yes | Yes, with Cmd; claimed only while `AllowSearchPanel` is true or the panel is open | Yes (Ctrl or Meta) | Yes |
| Ctrl/Cmd+Shift+F (filter row) | Yes | Yes, with Cmd; claimed only while the row is shown | Yes (Ctrl or Meta) | Yes |
| Arrows with Ctrl/Cmd or Alt (column headers, edges of the cells, row details) | Yes | Yes, with Cmd and Option; claimed ahead of the text system only while the grid uses one of the three and nothing edits text | Yes (Ctrl or Meta) | Yes |
| Ctrl/Cmd+Shift+L (clear filters) | Yes | Yes, with Cmd; claimed only while the filter panel has something to clear | Yes (Ctrl or Meta) | Yes |
| F1 to F12, and other letters and digits with Ctrl/Cmd (for `KeyBindings` and `GridKeyDown`) | Yes | Yes, with Cmd or Control (Control with A, C, V, X, Y or Z is left to the text system; with the keys above, use Cmd); what nothing handles goes on to the app | Yes (Ctrl or Meta) | Yes |

On Android and iOS, a tap in the grid gives it keyboard focus, so a hardware keyboard navigates it without opening an editor. The software keyboard appears only while a cell editor, a filter row cell or the filter popup's search box is open. On iOS a grid that is read-only or disabled does not take the focus, and scrolling never does.

The MAUI control drives the editors through `ITextInputSession` on every platform: a native text-input client (`UITextInput`) on iOS and Mac Catalyst, an `InputConnection` on Android, and the Windows text services (`CoreTextEditContext`) on Windows. So input-method composition (Japanese, Chinese, Korean, Gboard word suggestions), the emoji keyboard, dictation, voice and swipe input reach the editor whole. On Windows the text services compose in place where the system offers them to desktop apps; elsewhere, characters and text committed by an input method's own window arrive through WinUI's `CharacterReceived`, and Ctrl+Alt (AltGr) types characters, not shortcuts. The Uno host does the same through the composition events of its hidden text box (`KumikoTextInputAdapter`): input-method composition (Japanese, Chinese, Korean, dead keys) reaches the editor as marked text and is committed when it ends. Composition has been exercised with Gboard on Android; on WebAssembly and iOS it is covered by unit tests only, because no composing input method could be driven there ([docs/TEXT-INPUT.md](docs/TEXT-INPUT.md)).

To keep the edited cell visible above the soft keyboard on Android, set the activity's `WindowSoftInputMode` ([docs/TEXT-INPUT.md](docs/TEXT-INPUT.md#android)).

### Tooltips

Text that does not fit its cell or header can show in full in a tooltip, drawn by the grid itself (so it looks the same on every head) over the cells and under any popup. It is off by default.

```xml
<kumiko:KumikoDataGrid CellTooltipMode="WhenTruncated" HeaderTooltipMode="WhenTruncated" TooltipDelay="0:0:0.6" ShowTooltipOnLongPress="True" />
```

`CellTooltipMode` and `HeaderTooltipMode` are `Never` (the default), `WhenTruncated` (only when the text is cut off: wider than the cell, or more lines than the row shows in a wrapping column, or wider than the header's room) or `Always`. The tooltip shows after a mouse or pen has rested on the cell for `TooltipDelay` (600 ms by default), wraps at `KumikoStyle.TooltipMaxWidth`, and stays inside the viewport. A press, a key, the wheel or a scroll, an open popup or an edit on the cell hides it, and Escape closes it before it clears the selection. A finger does not hover; with `ShowTooltipOnLongPress` a long press shows it in place of the context menu and lifting the finger hides it.

A column can override the grid and give other text:

```csharp
var column = kumiko.Columns[0];
column.TooltipMode = KumikoTooltipMode.Always;                       // overrides CellTooltipMode for this column
column.TooltipSelector = item => ((Employee)item).Level;                // the tooltip text; null or empty shows none
column.HeaderTooltip = "Net of returns";                             // the header's tooltip, instead of its text
kumiko.TooltipOpening += (s, e) => { if (e.RowIndex == 0) e.Cancel = true; };   // or replace e.Text
```

`KumikoStyle.TooltipBackgroundColor`, `TooltipTextColor`, `TooltipFont` and `TooltipMaxWidth` style it; the built-in themes set the colors.

### Copying rows

Ctrl/Cmd+C copies the selected rows to the clipboard as tab-separated text that Excel and other spreadsheets paste into cells: one line per row, the visible columns in their on-screen order, values formatted as the cells show them. Set `ClipboardCopyIncludesHeaders` to start the text with a row of column headers. Copy, cut, paste and select-all also work inside cell editors and the filter popup's search box. A cut deletes the text only after the clipboard accepted it. The on-screen keyboard has no Ctrl key, so for touch turn on the [row menu](#row-menu): a long press on a row offers Copy and Copy with headers. Copy with headers always writes the header row, whatever `ClipboardCopyIncludesHeaders` says, and both produce the text Ctrl/Cmd+C would.

When [cells are selected](#selecting-cells), the selected cells are copied as one block, group rows and the selection column left out. Several ranges are copied together when they cover the same columns or the same rows; otherwise only the last range is.

`Clipboard` (an `IKumikoClipboard`) defaults to the platform clipboard; assign another implementation to redirect copy and paste, or `null` to turn them off:

```csharp
kumiko.ClipboardCopyIncludesHeaders = true;
```

Copied text is what the cells show, so a spreadsheet can run a cell whose text starts with `=`, `+`, `-` or `@` as a formula. Where the rows hold text from people you do not trust, set `ClipboardCopyFormulaInjection` to `Prefix`: such text gets a leading apostrophe, numbers and dates stay as they are, and pasting back into the grid still brings the original.

### Pasting cells

Set `AllowPasting` and Ctrl/Cmd+V, while no editor is open, writes a block copied from a spreadsheet, another grid or this one into the cells. `PasteAsync()` does the same from a button, whatever `AllowPasting` says; its cancellation token ends the wait for a clipboard that answers late.

```csharp
kumiko.AllowPasting = true;
bool pasted = await kumiko.PasteAsync();
```

- One value fills every [selected cell](#selecting-cells); while rows are selected it fills the current column of the selected rows.
- A block is repeated over a selected range whose size is a multiple of its own. Otherwise it is written from the top left of the range, or from the current cell, down the rows and right along the columns as displayed, and what does not fit is cut off. Several ranges take only a single value.
- Group rows, and rows that `CanSelectItem` rejects, are passed over. Read-only cells, and cells whose `CellBeginEdit` you cancel, keep their values.

Each value is converted and validated like an edit, in the grid's culture, before anything is written; a combo box or picker column takes an entry's label or its value, and a number may carry the currency or percent sign, or the unit, that its column's `Format` writes (`$1,234.50`, `12.3%`).

What the grid copied itself comes back without loss: it keeps the values of its last copy and writes those, with every digit and time of day the text does not show, as long as the clipboard holds that text. A text column gets the text that was shown. The header line of such a copy is left out; in text from elsewhere the first line is data.

With `PasteErrorBehavior="AbortAll"` (the default) one refused value stops the whole paste and opens that cell's editor with the message. With `SkipInvalid` the other cells are written. All of them are written as one change of the view, with a `CellValueChanged` for each, on the UI thread: half a million cells take about half a second on a desktop, and a paste into more than a million is refused.

`CellsPasting` shows every target cell with its converted value or error before the write, and can change or cancel the paste. `CellsPasted` lists what changed, which is what you need to undo it:

```csharp
kumiko.CellsPasting += (_, e) =>
{
    foreach (KumikoPendingCell cell in e.Cells)
        if (cell.Column.PropertyName == "Code" && cell.Value is string code) cell.Value = code.ToUpperInvariant();
};
kumiko.CellsPasted += (_, e) =>
{
    foreach (KumikoCellChange change in e.Changes) { /* change.DataItem, change.Column, change.OldValue, change.NewValue */ }
};
```

In a browser, reading the clipboard can need the user's permission and answers later; the paste is dropped when the selection, the view or an edit changed in the meantime.

### Cutting and clearing cells

While [cells are selected](#selecting-cells) in an editable grid, the Delete key empties them and Ctrl/Cmd+X copies and then empties them. Set `AllowCellClearing="False"` to leave both keys to the page; `ClearSelectedCells()` and `CutSelection()` do the same from code whatever it says. A cell gets null, or 0 or false where its property takes no null, unless its column says otherwise:

```csharp
kumiko.Columns[2].ClearValue = "n/a";
```

Like a paste, the change is validated first (`PasteErrorBehavior` decides about refused values), leaves read-only cells alone, is one change of the view with a `CellValueChanged` per cell, and is refused above a million cells. `CellsClearing` can change or cancel it, and `CellsCleared` lists the old values for an undo. A cut empties exactly the cells that were copied, and nothing when the clipboard did not take the text; a clipboard of your own that learns this later (a browser's) implements `IKumikoClipboard.SetTextAsync`. A cell that a paste could not bring back, because the validation refuses the value it has now or the value changed since the copy, keeps its value (`SkippedCells` lists it).

---

## Exporting

To capture what the grid looks like rather than its data, see [Exporting an image](#exporting-an-image).

`KumikoSource` exports what the grid shows to CSV with one call. The exporter writes to any `Stream` (it never closes it, and the stream need not be seekable), so the app decides where the bytes go: a file the user picks, a share sheet, an HTTP response. Call it on the UI thread: the rows are copied there, and the values are then read and written on a thread-pool thread, with cancellation and progress:

```csharp
string path = Path.Combine(Path.GetTempPath(), "employees.csv");
using var cancellation = new CancellationTokenSource();
var progress = new Progress<KumikoExportProgress>(p => Console.WriteLine($"{p.RowsWritten} of {p.TotalRows}"));
await using var file = File.Create(path);
await kumiko.DataSource.ExportToCsvAsync(file, progress: progress, cancellationToken: cancellation.Token);
```

By default the export writes the filtered rows in the grid's sort order (rows of collapsed groups included), the visible columns in pane order (left-frozen, scrolling, right-frozen), a header row, the group headers and the group and table summaries, as display text in the grid's culture: `KumikoSource.Culture`, else the current culture. `KumikoExportOptions` changes what is written:

```csharp
var options = new KumikoExportOptions
{
    Rows = KumikoExportRows.Selected,                        // Filtered (default), Visible, Selected, All
    Selection = KumikoExportSelection.FromSelection(kumiko.Selection),
    ColumnFilter = column => column.PropertyName != "Salary",
    GroupLayout = KumikoExportGroupLayout.Columns,           // Rows (default), Columns, None
    ValueMode = KumikoExportValueMode.RawValue,              // invariant, round-trippable text
};
string csv = kumiko.DataSource.ExportToCsvString(options, new KumikoCsvOptions { Delimiter = ';' });
```

`KumikoCsvOptions` sets the delimiter (or the culture's list separator), the line ending, the encoding and byte order mark (UTF-8 with a BOM by default, which Excel needs to read non-ASCII text), quoting and the text for `null`. Text that a spreadsheet would run as a formula (a string starting with `=`, `+`, `-`, `@`, a tab or a carriage return) gets a leading apostrophe; numbers, dates and headers are never altered, and `FormulaInjection = KumikoFormulaInjection.None` turns it off. [docs/EXPORT.md](docs/EXPORT.md) has the full guide: every option, how the rows, columns, groups and summaries are chosen, saving through the MAUI and Uno pickers, the format-neutral `IKumikoExporter` and `KumikoExportSnapshot` that other formats build on, and performance notes. Both sample apps have an Export page.

For Excel, add the `KumikoUI.Export.Excel` package. It writes an `.xlsx` workbook with typed cells (numbers, dates and booleans Excel can sort and sum, in the number formats the columns' `Format` maps to), the grid's column widths, a bold, frozen header row with filter buttons and groups as collapsible row outlines, streamed row by row with no third-party dependency (trimming and Native AOT safe):

```csharp
using KumikoUI.Export.Excel;

string workbookPath = Path.Combine(Path.GetTempPath(), "employees.xlsx");
await using var workbook = File.Create(workbookPath);
await kumiko.DataSource.ExportToExcelAsync(workbook, xlsx: new KumikoXlsxOptions
{
    SheetName = "Employees",
    UseGridColors = true,             // header, group and summary rows in the grid's colors
    Style = kumiko.GridStyle,
});
```

The same `KumikoExportOptions` choose the rows and columns. A `Format` Excel cannot express is written as the grid's text, so the sheet never shows a different value than the grid; Excel's row and column limits are checked before anything is written. See [docs/EXPORT.md](docs/EXPORT.md#excel).

For a document to print, mail or archive, `KumikoUI.SkiaSharp` (already referenced by both hosts) writes a paginated PDF through SkiaSharp's PDF backend, drawing text with the same fonts, fallback and emoji shaping as the screen and embedding the fonts used as subsets:

```csharp
using KumikoUI.SkiaSharp.Export;

string pdfPath = Path.Combine(Path.GetTempPath(), "employees.pdf");
await using var document = File.Create(pdfPath);
await kumiko.DataSource.ExportToPdfAsync(document, pdf: new KumikoPdfOptions
{
    PageSize = KumikoPageSize.Letter,                  // A4 (default), Letter, Legal, Custom(width, height)
    Header = "{title} - {date}",                       // the footer defaults to "Page {page} of {pages}"
    Metadata = new KumikoPdfMetadata { Title = "Employees" },
    Style = KumikoPdfStyle.FromGridStyle(kumiko.GridStyle),
});
```

The column header repeats on every page, and a group that runs onto the next page repeats its header with "(continued)" (`KumikoStrings.ExportGroupContinued`). Wide grids turn the page to landscape and shrink to fit (`ColumnFitting`: `ShrinkToFit`, `SplitColumns` with repeated key columns, or `Fixed`); `WrapText` grows rows to fit their text. Embedding a font redistributes it, so check its license. Save the file with MAUI's `FileSaver` or Uno's `FileSavePicker` as for CSV. See [docs/EXPORT.md](docs/EXPORT.md#pdf).

For per-cell control, `KumikoExportOptions.ExportingCell` is called for every cell of every kind of row just before a format writes it: change `Value` or `Text` (mask an account number, write "N/A" for an empty value), set `Skip` to leave the cell empty, or set `Style`. With `ApplyCellStyles = true`, the grid's own colors travel into the Excel and PDF files: pass `kumiko.GridStyle.CellStyleResolver` and `RowStyleResolver` as `CellStyleResolver` and `RowStyleResolver` and the background, text color, font and alignment of each cell are written (CSV ignores styles). The callback and the resolvers run where the values are read, a pool thread unless `ReadOnCallerThread` is set, so a callback that touches UI state must set it. See [docs/EXPORT.md](docs/EXPORT.md#per-cell-control-and-styles).

To print, `PrintAsync` on either host writes the same PDF to a temporary file, opens the platform's print dialog for it and deletes the file afterwards (on success, cancellation and failure):

```csharp
using KumikoUI.Core.Export;
using KumikoUI.SkiaSharp.Export;

if (kumiko.CanPrint)
{
    KumikoPrintResult result = await kumiko.PrintAsync(pdf: new KumikoPdfOptions
    {
        Metadata = new KumikoPdfMetadata { Title = "Pick list" }, // also the job name in the print queue
    });
    // Printed, Canceled (the user closed the dialog), NotSupported or Failed
}
```

iOS and Mac Catalyst print through `UIPrintInteractionController`, Android through `PrintManager`, Windows (MAUI and the Uno WinAppSDK head) through WinUI printing with each page rasterized, and the Uno WebAssembly head through the browser's print dialog. The Uno desktop head has no print API common to its systems: `CanPrint` is false there and `PrintAsync` returns `NotSupported` rather than throwing, unless you assign your own `IKumikoPrintService` to `PrintService`. Both hosts also have a `PrintCommand` for a toolbar button. See [docs/EXPORT.md](docs/EXPORT.md#printing).

### Exporting an image

To paste what the grid shows into a chat, an email or a bug report, render it to a PNG with `ExportToImageAsync` on the grid (#402). Unlike the CSV, Excel and PDF exports, which write the data, this draws the grid itself, through the renderer the screen uses, so colors, fonts, conditional formatting, borders and images are what the user sees.

```csharp
using KumikoUI.SkiaSharp.Export;

string path = Path.Combine(Path.GetTempPath(), "grid.png");
await using var file = File.Create(path);
await kumiko.ExportToImageAsync(file, new KumikoImageExportOptions
{
    Scope = KumikoImageExportScope.RowRange, FirstRow = 20, RowCount = 15, // header and rows 20 to 34
    Scale = 2,                                                              // twice the logical size, for a sharp image
});
```

`Scope` is `Viewport` (the default: the control's size at its scroll offsets), `AllRows` (the group panel, header, top summaries, every row, bottom summaries and all visible columns, no scrolling) or `RowRange` (header, top summaries, the rows, pinned bottom summaries; frozen and pinned rows stay at the top and the bottom as they do on screen). Header bands, the filter row, the new-item row, the filter panel and open row details are in the image when the grid shows them; the pager, scroll bars, popups and an open editor never are, and `ZoomFactor` does not change the size (use `Scale`). With no options, the image is the viewport at the display's density. `IncludeSelection` draws the selection and the current cell; by default nothing is selected in the image. `MaxPixelSize` (16384 on a side) and `MaxPixels` (40 million) make a request that is too big, such as 100,000 rows with `AllRows`, throw an `ArgumentException` before anything is drawn or written. Call it on the UI thread: the image is drawn there and the PNG is encoded on a pool thread. The stream is not closed and need not be seekable. The export leaves the grid unchanged (no selection, focus or scroll change, no announcement), and cells whose images, or rows, have not finished loading draw their placeholder; the export starts no load. Custom renderers, the empty view and the header settings of the grid are used as on screen.

Without a control, `KumikoImageExporter.ExportToImageAsync(source, style, stream, options, imageResolver)` does the same from a `KumikoSource` and a `KumikoStyle`; the options then carry the viewport (`ViewportWidth`, `ViewportHeight`, `OffsetX`, `OffsetY`) and the `SelectionModel`, `CellReadOnlyResolver` and `Renderer` (whose custom renderers are used) that the control fills in. Saving or sharing the file is up to the app (the sample app's Export page shares it).

---

## Row Drag and Drop

Rows can be reordered by dragging. Both switches are bindable on the grid, `RowReordered` reports a move, and `RowReorderRejected` reports a drop the grid refused:

```xml
<kumiko:KumikoDataGrid ShowRowDragHandle="True" AllowRowDragDrop="False" />
```

- **Drag handle** (`ShowRowDragHandle`): a handle column on each row; a vertical drag that starts on a handle moves the row. `KumikoStyle.RowDragHandlePosition` puts it on the `Left` (default) or `Right`, and `RowDragHandleWidth` sets its width.
- **Whole row** (`AllowRowDragDrop`): on touch, a swipe on a row scrolls the grid and a long press starts the drag (a column whose edit triggers include `LongPress` edits on a long press instead). With a mouse or pen, a mostly vertical drag past a few pixels starts it. The handle starts on a small movement in any direction, on every device.
- **Autoscroll:** dragging within `ScrollSettings.AutoScrollEdgeSize` (40) of the top or bottom of the scrolling rows scrolls the grid, faster toward the edge up to `AutoScrollMaxSpeed` (1,200 px/s).

A drop moves the item in `ItemsSource`, and the view is rebuilt. Rows move within their group: a drop that would cross groups is refused. A drop is also refused while a sort is active (the sort would put the row back) and when `ItemsSource` is not a writable, resizable `IList` (an array, for example). A refused drop changes nothing and raises `RowReorderRejected`, whose `Result` says why (`KumikoReorderResult`: `NotSupportedSorted`, `NotSupportedSource`, `NotSupportedAcrossGroups` or `OutOfRange`). `RowReordered` is raised once, after a move that happened.

```csharp
kumiko.RowReordered += (_, e) =>
    Console.WriteLine($"{e.DataItem} moved from row {e.OldIndex} to row {e.NewIndex}");

kumiko.RowReorderRejected += (_, e) =>
    Console.WriteLine($"Row {e.OldIndex} was not moved: {e.Result}");
```

When you reorder in code, `DataSource.ReorderRow` returns the same `KumikoReorderResult`.

---

## Theming and Styling

### Built-in themes

```csharp
kumiko.Theme = KumikoThemeMode.Dark; // Light (default), Dark or HighContrast
```

`Theme` replaces `GridStyle` with `KumikoTheme.Create(mode)`. `Theme`, `GridStyle` and `ScrollSettings` are bindable on both hosts, so XAML can set or bind them:

```xml
<kumiko:KumikoDataGrid Theme="Dark" />
```

On .NET MAUI the theme can follow the app's theme binding:

<!-- snippet: maui -->
```xml
<kumiko:KumikoDataGrid Theme="{AppThemeBinding Light=Light, Dark=Dark}" />
```

**Following the system theme.** `FollowSystemTheme` is on by default until you set `Theme` or `GridStyle`: the grid then shows the Light or Dark preset to match the operating system or app theme, and switches when it changes, so a default grid is dark in a dark app. Assigning `Theme` or `GridStyle` turns following off, unless you also set `FollowSystemTheme` yourself.

**Following the system's contrast and text size.** While the grid follows the system theme, it shows the `HighContrast` preset when the operating system asks for higher contrast, and goes back when it stops; set `FollowSystemContrast` false to keep Light or Dark. A grid with its own `Theme` or `GridStyle` is never switched.

Text size is opt-in: with `TextScaling="FollowSystem"` the fonts and the heights of rows, the header, summaries and the group panel are multiplied by the system's text size, on top of `TextScale`, a factor of your own (it works without `TextScaling` too). `EffectiveTextScale` is the result, kept within 0.5 to 3. Your `KumikoStyle` is not modified: the grid draws with a copy made by `KumikoStyle.CreateScaled`, so `GridStyle`, `RowHeight` and the other properties keep the unscaled values, and a `RowHeightResolver` works in them. The fonts of column, row and cell styles scale too; column widths, paddings and icons in cells do not, so call `AutoFitColumns()` if the text no longer fits. Popups grow with the text as far as they fit the grid, and calendars up to 150%.

```xml
<kumiko:KumikoDataGrid TextScaling="FollowSystem" TextScale="1.1" />
```

| Platform | Contrast | Text size |
|---|---|---|
| Windows (MAUI, Uno) | Contrast themes | Text size |
| iOS | Increase Contrast | Larger Text (Dynamic Type) |
| Mac Catalyst (MAUI) | Increase Contrast | Not supported: macOS gives most Catalyst apps the default size |
| Android, MAUI | Not supported | Font size |
| Android, Uno | High contrast text | Font size |
| Browser (Uno) | `prefers-contrast: more` and `forced-colors` | The font size of the page's root element over 16 px, read when the grid loads |
| Uno desktop on macOS and Linux | What Uno reports | What Uno reports |

Changes while the app runs apply at once, except where the table says otherwise. Where a system has no such setting, nothing happens.

### Custom style

Every color, font, size and line width is a property of `KumikoStyle`. Change the style and assign it back, which repaints the grid and re-applies the host properties you set explicitly (see [Precedence](#precedence-explicit-properties-versus-style-and-theme)):

```csharp
var style = KumikoTheme.Create(KumikoThemeMode.Light); // or kumiko.GridStyle

style.BackgroundColor = new KumikoColor(242, 242, 247);
style.AlternateRowColor = new KumikoColor(230, 230, 237);
style.HeaderBackgroundColor = new KumikoColor(51, 102, 204);
style.HeaderTextColor = KumikoColor.White;
style.SelectionColor = new KumikoColor(51, 102, 204, 60);
style.GridLineColor = new KumikoColor(204, 204, 204);
style.FrozenColumnDividerColor = new KumikoColor(102, 102, 102);

style.HeaderFont = new KumikoFont("Default", 14, bold: true);
style.CellFont = new KumikoFont("Default", 13);

style.ShowHorizontalGridLines = true;
style.ShowVerticalGridLines = false;

kumiko.GridStyle = style;
```

`KumikoColor` takes bytes (`R`, `G`, `B` and an optional `A`) and has named colors such as `White`, `Black` and `Transparent`. In XAML, a `KumikoColor` property accepts `R,G,B`, `R,G,B,A`, `rgb(220, 53, 69)`, `rgba(220, 53, 69, 0.5)` (CSS notation: channels 0 to 255, alpha last as 0 to 1 or a percentage such as `50%`, case and spaces ignored), `#RGB`, `#ARGB`, `#RRGGBB`, `#AARRGGBB` (alpha first, as in XAML and MAUI), any CSS color name (`Orange`, `CornflowerBlue`, `SlateGray`, ... in any case) and `Transparent`; text it cannot read throws a `FormatException` that names it. `KumikoFont` is a value (a `readonly record struct`): two fonts with the same content are equal, and you change one with `with` (`style.CellFont = style.CellFont with { Size = 16 }`). It has `Family` (`"Default"` is the platform font, or a family you registered, see [Custom Fonts](#custom-fonts)), `Size`, `IsBold` and `IsItalic`.

### Per-cell and per-row styles

`CellStyleResolver` and `RowStyleResolver` on the style return overrides for one cell or row at draw time:

```csharp
var style = kumiko.GridStyle;
style.CellStyleResolver = (item, column) =>
    column.PropertyName == "Salary" && item is Employee e && e.Salary > 100_000m
        ? new KumikoCellStyle { TextColor = new KumikoColor(204, 26, 26), Font = new KumikoFont("Default", 13, bold: true) }
        : null;
style.RowStyleResolver = item =>
    item is Employee { IsActive: false } ? new KumikoRowStyle { TextColor = KumikoColor.Gray } : null;
kumiko.GridStyle = style;
```

`KumikoCellStyle` has `BackgroundColor`, `TextColor`, `Font`, `Padding` and `TextAlignment`; `KumikoRowStyle` has `BackgroundColor`, `TextColor` and `Font` (a row's height comes from `RowHeightMode` and `RowHeightResolver`, see [Row height](#row-height)). Every member is nullable, and null means "no override". A cell's style is composed from the cell resolver, then the column's [format rules](#conditional-formatting), then the column's `CellStyle`, then `ReadOnlyCellStyle` for a [read-only cell](#read-only-cells), then the row resolver's text color and font, then the grid style; the row resolver's background is drawn behind unselected rows. Resolvers run for every visible cell on every frame, so return cached instances rather than allocating new ones where you can.

**Borders (#400).** Both style types also take a border: `BorderColor` (null draws none), `BorderWidth` (pixels, default 1) and `BorderSides` (`KumikoBorderSides`, flags `Left`, `Top`, `Right`, `Bottom`, `All`; default `All`). It is drawn inside the cell (or the row's cells), above the grid lines and under the current cell's border, so it is useful for a box around a cell that needs review, a thick line under a total row, a separator after every fifth row or a left accent bar on flagged rows. A row's `Left` and `Right` are the ends of the whole row, also with frozen columns. A column's `HeaderCellStyle` border outlines its header cell. The members merge like the others: the cell resolver's, then the column's.

<!-- snippet: maui -->
```xml
<core:KumikoColumn Header="Total" PropertyName="Total" ColumnType="Numeric">
    <core:KumikoColumn.CellStyle>
        <core:KumikoCellStyle BorderColor="#CC1A1A" BorderWidth="2" BorderSides="Left,Bottom" />
    </core:KumikoColumn.CellStyle>
</core:KumikoColumn>
```

On Uno a color in XAML comes through `{kumiko:KumikoColor Value=...}` (Uno's XAML parser does not use the `KumikoColor` converter):

<!-- snippet: uno -->
```xml
<core:KumikoColumn Header="Total" PropertyName="Total" ColumnType="Numeric">
    <core:KumikoColumn.CellStyle>
        <core:KumikoCellStyle BorderColor="{kumiko:KumikoColor Value='#CC1A1A'}" BorderWidth="2" BorderSides="Left,Bottom" />
    </core:KumikoColumn.CellStyle>
</core:KumikoColumn>
```

```csharp
var style = kumiko.GridStyle;
style.RowStyleResolver = item => item is Employee { Level: "Total" }
    ? new KumikoRowStyle { BorderColor = KumikoColor.Black, BorderWidth = 2, BorderSides = KumikoBorderSides.Top }
    : null;
style.CellStyleResolver = (item, column) => column.PropertyName == "Salary" && item is Employee { Level: "Review" }
    ? new KumikoCellStyle { BorderColor = new KumikoColor(204, 26, 26) }
    : null;
```

### Conditional formatting

Rules, color scales, data bars and icon sets are declared once per column in `KumikoColumn.FormatRules`, in XAML or in code, and need no `CellStyleResolver` lambda (#369):

<!-- snippet: maui -->
```xml
<core:KumikoColumn Header="Salary" PropertyName="Salary" ColumnType="Numeric">
    <core:KumikoColumn.FormatRules>
        <core:KumikoValueRule Operator="Greater" Value="100000">
            <core:KumikoValueRule.Style><core:KumikoCellStyle TextColor="#CC1A1A" /></core:KumikoValueRule.Style>
        </core:KumikoValueRule>
        <core:KumikoColorScaleRule MinColor="#F8696B" MidColor="#FFEB84" MaxColor="#63BE7B" />
    </core:KumikoColumn.FormatRules>
</core:KumikoColumn>
```

On Uno, the same with `KumikoColor` markup extensions:

<!-- snippet: uno -->
```xml
<core:KumikoColumn Header="Salary" PropertyName="Salary" ColumnType="Numeric">
    <core:KumikoColumn.FormatRules>
        <core:KumikoValueRule Operator="Greater" Value="100000">
            <core:KumikoValueRule.Style><core:KumikoCellStyle TextColor="{kumiko:KumikoColor Value='#CC1A1A'}" /></core:KumikoValueRule.Style>
        </core:KumikoValueRule>
        <core:KumikoColorScaleRule MinColor="{kumiko:KumikoColor Value='#F8696B'}" MidColor="{kumiko:KumikoColor Value='#FFEB84'}" MaxColor="{kumiko:KumikoColor Value='#63BE7B'}" />
    </core:KumikoColumn.FormatRules>
</core:KumikoColumn>
```

| Rule | What it does |
|---|---|
| `KumikoValueRule` | Applies its `Style` (any `KumikoCellStyle` member: colors, font, padding, alignment, border) to the cells whose value matches `Operator` (`Equal`, `NotEqual`, `Less`, `LessOrEqual`, `Greater`, `GreaterOrEqual`, `Between`, `Contains`, `StartsWith`, `EndsWith`, `IsBlank`, `IsNotBlank`) against `Value` (and `Value2` for `Between`, both ends included), or whose value `Predicate` accepts (code only; it wins over the operator). A `Value` written as text in XAML is converted to the cell's type once (numbers, dates, times, booleans, enums), with the invariant culture; text operators compare the cell's display text with the grid's culture, ignoring case. `ApplyToRow` styles the whole row (background, text color, font, border) instead of the cell |
| `KumikoColorScaleRule` | Colors the background of numeric cells from `MinColor` through the optional `MidColor` to `MaxColor`, between the column's lowest and highest value in the view (or `Minimum` and `Maximum`) |
| `KumikoDataBarRule` | Draws a `FillColor` bar behind the text, as long as the value's place between the lowest and the highest value |
| `KumikoIconSetRule` | Draws a three-level icon (`Arrows3`, `Circles3`, `Flags3`) in front of the text; `Thresholds` (default 33 and 67) are percentages of the range, `ShowValue` false leaves out the text. The level is also announced to screen readers after the cell's text ("Low", "Medium" or "High", in the grid's language) |

Rules run in order for each cell; the first rule that sets a style member wins it, and `StopIfTrue` ends the evaluation for the cell once that rule applied. Cells that are not numbers get no scale, bar or icon. The style of a cell, strongest first: `CellStyleResolver`, the column's rules, the column's `CellStyle`, `ReadOnlyCellStyle` for a cell that `CellReadOnlyResolver` locks, the row's style (`RowStyleResolver`, then the `ApplyToRow` rules), the grid's style. A rule's background is drawn like a resolver's: over the row's own background, selection included, so a selected cell with a rule background shows the rule's color; text color rules apply to selected cells too. Automatic row heights and tooltip truncation measure a cell with the font and padding its value rules set; `ApplyToRow` rules are not part of a measurement. A high-contrast theme can set `KumikoStyle.DisableConditionalColors` to turn scales and bars off while value rules and icons stay.

The lowest and highest value of a column that has a scale, bar or icon set without explicit bounds is computed over the rows of the view once whenever the content changed (a new view, a collection or item change), never per frame, and the frames in between read the stored numbers. A column without such a rule is never scanned. Evaluation allocates nothing per cell. Conditional formatting is not exported (the Excel export keeps the column's static styles) and does not apply to group header, summary and table summary rows.

### KumikoStyle reference

Every settable member of `KumikoStyle` (`KumikoUI.Core.Models`), with its value in the Light theme (the default). `KumikoTheme.CreateDark()` and `CreateHighContrast()` change the colors. Sizes are in device-independent pixels. `Version` (read-only) counts changes; the renderer rebuilds its paints only when the style instance or its `Version` changes.

| Sizing | Type | Light | Meaning |
|---|---|---|---|
| `HeaderHeight` | `float` | 40 | Height of the header row (also the grid's `HeaderHeight`) |
| `AutoHeaderHeight` | `bool` | false | Grow the header row to fit its wrapped text (also the grid's `AutoHeaderHeight`; see [Text wrapping](#text-wrapping)) |
| `HeaderTextWrap`, `HeaderMaxLines` | `KumikoTextWrap`, `int` | `None`, 2 | How header text wraps (also the grid's `HeaderTextWrap`), and the most lines it shows |
| `RowHeight` | `float` | 36 | Height of each data row in `Fixed` mode, and of group header and group summary rows (also the grid's `RowHeight`) |
| `CellPadding` | `float` | 8 | Horizontal padding inside data cells |
| `RowHeightMode` | `KumikoRowHeightMode` | `Fixed` | `Fixed` rows or `Auto` rows sized to their wrapped cells ([Row height](#row-height)) |
| `MinRowHeight`, `MaxRowHeight` | `float?` | null | `Auto` mode: the shortest (null: `RowHeight`) and tallest (null: no limit) a data row is |
| `CellVerticalPadding` | `float` | 6 | `Auto` mode: space above and below a row's tallest cell |
| `RowHeightResolver` | `KumikoRowHeightResolver?` | null | Sets or adjusts a data row's height in either mode |
| `AllowRowResize` | `bool` | false | Drag the bottom edge of a row to resize it (also the grid's `AllowRowResize`) |
| `RowResizeGripHeight`, `TouchRowResizeGripHeight` | `float` | 8, 20 | Height of that edge's grip for a mouse or pen, and for a finger |

| Colors | Type | Light | Meaning |
|---|---|---|---|
| `BackgroundColor` | `KumikoColor` | White | Background of the grid canvas |
| `HeaderBackgroundColor` | `KumikoColor` | 230, 230, 230 | Background of the header row |
| `HeaderTextColor` | `KumikoColor` | Black | Header text |
| `CellTextColor` | `KumikoColor` | 30, 30, 30 | Data cell text |
| `GridLineColor` | `KumikoColor` | 220, 220, 220 | Horizontal and vertical grid lines |
| `CheckBoxBorderColor` | `KumikoColor?` | `null` (`GridLineColor`) | Outline of a Boolean cell's check box |
| `SelectionColor` | `KumikoColor` | 0, 120, 215, 60 | Fill of selected rows |
| `SelectionTextColor` | `KumikoColor` | 255, 255, 255 | Text of selected cells, for custom renderers. Not used by the built-in drawing |
| `FocusedRowColor` | `KumikoColor` | 0, 120, 215, 30 | Highlight of the current row |
| `AlternateRowColor` | `KumikoColor` | 245, 245, 245 | Background of every second row |
| `SortIndicatorColor` | `KumikoColor` | 100, 100, 100 | Sort arrow in the header |
| `SelectionBorderColor` | `KumikoColor?` | null | Outline of the active range when cells are selected; null uses `CurrentCellBorderColor` |
| `SelectionBorderWidth` | `float` | 1 | Width of that outline; 0 draws none |
| `CurrentCellBorderColor` | `KumikoColor` | 0, 120, 215 | Border of the current cell |
| `CurrentCellBorderWidth` | `float` | 2 | Width of the current cell border |
| `TooltipBackgroundColor`, `TooltipTextColor` | `KumikoColor` | `(50, 50, 50)`, white | Background and text of the drawn tooltip ([Tooltips](#tooltips)) |
| `TooltipFont` | `KumikoFont` | `Default 12` | Font of the tooltip text |
| `TooltipMaxWidth` | `float` | 320 | Widest a tooltip gets before its text wraps (never wider than the viewport) |
| `ValueFlashColor` | `KumikoColor` | 0, 120, 215, 90 | Flash of a cell whose value changed (`KumikoColumn.ValueFlash` `Changed`, and `UpDown` for values that are not numbers); the alpha is the strength at the start ([Flashing changed values](#flashing-changed-values)) |
| `ValueFlashUpColor`, `ValueFlashDownColor` | `KumikoColor` | translucent green, translucent red | Flash of a number that rose or fell (`UpDown`) |
| `ValueFlashDuration` | `TimeSpan` | 600 ms | How long a flash takes to fade out; 0 or less shows none |
| `DisableConditionalColors` | `bool` | false | Turns color scales and data bars off (value rules and icon sets stay); on in the high-contrast theme ([Conditional formatting](#conditional-formatting)) |
| `AccentColor` | `KumikoColor` | 0, 120, 215 | Accent for interactive elements such as check marks |
| `SearchHighlightColor` | `KumikoColor` | 255, 214, 0, 110 | Behind the text that matches the grid-wide search ([Searching](#searching)) |
| `SearchCurrentHighlightColor` | `KumikoColor` | 255, 140, 0, 170 | Behind the search match in the current cell |

| Fonts | Type | Light | Meaning |
|---|---|---|---|
| `HeaderFont` | `KumikoFont` | 14, bold | Header text |
| `CellFont` | `KumikoFont` | 13 | Data cell text |

| Header | Type | Light | Meaning |
|---|---|---|---|
| `HeaderBorderColor` | `KumikoColor` | 200, 200, 200 | Line below the header row |
| `HeaderPadding` | `float` | 8 | Padding inside header cells (instead of `CellPadding`) |
| `BandHeaderHeight` | `float` | 32 | Height of each row of [bands](#stacked-column-headers) above the column headers |
| `BandHeaderBackgroundColor`, `BandHeaderTextColor` | `KumikoColor` | 230, 230, 230 and Black | Background and text of a band's header |
| `BandHeaderFont` | `KumikoFont` | 14, bold | Text of a band's header |
| `BandHeaderBorderColor` | `KumikoColor` | 200, 200, 200 | Lines beside and below a band's header |

| Grid lines and alternate rows | Type | Light | Meaning |
|---|---|---|---|
| `GridLineWidth` | `float` | 1 | Width of grid lines |
| `ShowHorizontalGridLines` | `bool` | true | Lines between rows |
| `ShowVerticalGridLines` | `bool` | true | Lines between columns |
| `AlternateRowBackground` | `bool` | true | Shade every second row with `AlternateRowColor` |

| Frozen columns and rows | Type | Light | Meaning |
|---|---|---|---|
| `FrozenColumnDividerColor` | `KumikoColor` | 180, 180, 180 | Divider between left-frozen and scrolling columns |
| `FrozenColumnDividerWidth` | `float` | 2 | Width of that divider |
| `FrozenColumnBackgroundColor` | `KumikoColor` | 250, 250, 250 | Background of left-frozen cells |
| `RightFrozenColumnDividerColor` | `KumikoColor` | 180, 180, 180 | Divider between scrolling and right-frozen columns |
| `RightFrozenColumnDividerWidth` | `float` | 2 | Width of that divider |
| `RightFrozenColumnBackgroundColor` | `KumikoColor` | 250, 250, 250 | Background of right-frozen cells |
| `MaxFrozenColumnsWidthRatio` | `float` | 0.667 (two thirds) | Largest share of the width the frozen columns keep when the grid scrolls; beyond it columns are unpinned (see [Frozen columns and rows](#frozen-columns-and-rows)) |
| `FrozenRowDividerColor` | `KumikoColor` | 180, 180, 180 | Divider below frozen rows |
| `FrozenRowDividerWidth` | `float` | 2 | Width of that divider |
| `FrozenRowBackgroundColor` | `KumikoColor` | 250, 250, 250 | Background of frozen rows |
| `PinnedRowBackgroundColor` | `KumikoColor` | 250, 250, 250 | Background of [pinned rows](#pinned-rows) |
| `PinnedRowDividerColor` | `KumikoColor` | 180, 180, 180 | Divider between pinned and frozen rows, and above rows pinned to the bottom |
| `PinnedRowDividerWidth` | `float` | 2 | Width of that divider |
| `RowDetailsBackgroundColor` | `KumikoColor` | 247, 248, 250 | Background of a [details panel](#row-details) |
| `RowDetailsBorderColor` | `KumikoColor` | 200, 200, 200 | Line below a details panel |
| `RowDetailsIndicatorColor` | `KumikoColor` | 0, 120, 215 | Bar at the left edge of a details panel |

| Filter | Type | Light | Meaning |
|---|---|---|---|
| `FilterIconColor` | `KumikoColor` | 140, 140, 140 | Filter icon in headers |
| `FilterActiveIconColor` | `KumikoColor` | 0, 120, 215 | Filter icon of a column with an active filter |

| Grouping | Type | Light | Meaning |
|---|---|---|---|
| `GroupHeaderBackgroundColor` | `KumikoColor` | 240, 240, 240 | Background of group header rows |
| `GroupHeaderTextColor` | `KumikoColor` | 40, 40, 40 | Group header text, including the item count and caption summary |
| `GroupHeaderCountColor` | `KumikoColor` | 120, 120, 120 | Item count in group headers. Not used by the built-in drawing |
| `GroupChevronColor` | `KumikoColor` | 80, 80, 80 | Expand and collapse chevron |
| `GroupChevronBackgroundColor` | `KumikoColor` | 220, 225, 235 | Background behind the chevron |
| `GroupHeaderFont` | `KumikoFont` | 13, bold | Group header text, including the item count and caption summary |
| `GroupCountFont` | `KumikoFont` | 12 | Item count in group headers. Not used by the built-in drawing |
| `GroupIndentWidth` | `float` | 24 | Indent per grouping level |
| `GroupChevronSize` | `float` | 14 | Size of the chevron |
| `StickyGroupHeaders` | `bool` | true | Pin the current groups' headers at the top while their rows scroll ([Sticky group headers](#sticky-group-headers)) |
| `ShowGroupPanel` | `bool` | false | Always show the grouping panel, so headers can be dropped on it (also the grid's `ShowGroupPanel`; see [Grouping by the user](#grouping-by-the-user)) |
| `GroupPanelHeight` | `float` | 40 | Height of the grouping panel |
| `GroupPanelBackgroundColor` | `KumikoColor` | 248, 249, 252 | Background of the grouping panel |
| `GroupPanelTextColor` | `KumikoColor` | 100, 105, 115 | Text in the grouping panel |
| `GroupPanelLabelColor` | `KumikoColor` | 130, 135, 145 | The panel's label ("Grouped by:") |
| `GroupPanelLabelFont` | `KumikoFont` | 11 | The panel's label |
| `GroupPanelFont` | `KumikoFont` | 12, bold | Chip labels |
| `GroupPanelChipBackgroundColor` | `KumikoColor` | 230, 235, 245 | Chip background |
| `GroupPanelChipBorderColor` | `KumikoColor` | 180, 190, 210 | Chip border |
| `GroupPanelChipAccentColor` | `KumikoColor` | 60, 120, 215 | Chip accent and sort arrow |
| `GroupPanelChipTextColor` | `KumikoColor` | 40, 45, 55 | Chip text |
| `GroupPanelChipRemoveColor` | `KumikoColor` | 140, 145, 155 | Chip remove button |

| Action buttons | Type | Light | Meaning |
|---|---|---|---|
| `ActionButtonDisabledBackgroundColor` | `KumikoColor` | 222, 226, 230 | Background of a button whose command can't execute |
| `ActionButtonDisabledTextColor` | `KumikoColor` | 134, 142, 150 | Label of a button whose command can't execute |

| Summaries | Type | Light | Meaning |
|---|---|---|---|
| `SummaryRowBackgroundColor` | `KumikoColor` | 235, 240, 248 | Background of table summary rows |
| `SummaryRowTextColor` | `KumikoColor` | 30, 30, 30 | Table summary values |
| `SummaryRowFont` | `KumikoFont` | 13, bold | Table summary values |
| `SummaryRowLabelColor` | `KumikoColor` | 100, 100, 100 | Table summary labels and titles |
| `SummaryRowLabelFont` | `KumikoFont` | 12 | Table summary labels. Not used by the built-in drawing |
| `SummaryRowHeight` | `float` | 36 | Height of table summary rows |
| `SummaryRowBorderColor` | `KumikoColor` | 200, 200, 200 | Border of table summary rows |
| `PinBottomSummaryRows` | `bool` | true | Pin `Position=Bottom` table summary rows as a footer; false draws them after the last row |
| `GroupSummaryRowBackgroundColor` | `KumikoColor` | 242, 245, 250 | Background of group summary rows |
| `GroupSummaryRowTextColor` | `KumikoColor` | 50, 50, 50 | Group summary values |
| `GroupSummaryRowFont` | `KumikoFont` | 12, bold | Group summary values |
| `CaptionSummaryTextColor` | `KumikoColor` | 100, 100, 100 | Caption summaries in group headers. Not used by the built-in drawing (they use the group header's color) |
| `CaptionSummaryFont` | `KumikoFont` | 11 | Caption summaries in group headers. Not used by the built-in drawing (they use the group header's font) |

| Row drag and drop | Type | Light | Meaning |
|---|---|---|---|
| `AllowRowDragDrop` | `bool` | false | Drag a row from any cell (also the grid's `AllowRowDragDrop`) |
| `ShowRowDragHandle` | `bool` | false | Show a drag handle on each row (also the grid's `ShowRowDragHandle`) |
| `RowDragHandlePosition` | `DragHandlePosition` | Left | Side of the drag handle column |
| `RowDragHandleWidth` | `float` | 32 | Width of the drag handle column |
| `RowDragHandleColor` | `KumikoColor` | 160, 160, 160 | Drag handle glyph |
| `RowDragHandleBackgroundColor` | `KumikoColor` | 248, 248, 248 | Background of the drag handle column |
| `RowDragHandleHeaderBackgroundColor` | `KumikoColor` | 235, 235, 235 | Background of the drag handle column's header |
| `RowDragOverlayColor` | `KumikoColor` | 255, 255, 255, 200 | Overlay on the row being dragged |
| `RowDragBorderColor` | `KumikoColor` | 0, 120, 215 | Border around the row being dragged |
| `RowDropIndicatorColor` | `KumikoColor` | 0, 120, 215 | Line marking the drop position |
| `RowDropIndicatorWidth` | `float` | 2 | Width of that line |

| Scroll bars | Type | Light | Meaning |
|---|---|---|---|
| `VerticalScrollBarVisibility` | `KumikoScrollBarVisibility` | `Auto` | When the vertical scroll bar is drawn (also the grid's `VerticalScrollBarVisibility`; see [Scroll bars](#scroll-bars)) |
| `HorizontalScrollBarVisibility` | `KumikoScrollBarVisibility` | `Auto` | When the horizontal scroll bar is drawn (also the grid's `HorizontalScrollBarVisibility`) |
| `ScrollBarThickness` | `float` | 4 | Thumb thickness at rest and while a finger scrolls |
| `ScrollBarExpandedThickness` | `float` | 10 | Bar thickness while a mouse or pen hovers or drags it, and the width of the band it can press |
| `ScrollBarMinThumbLength` | `float` | 32 | Shortest thumb |
| `ScrollBarThumbColor` | `KumikoColor` | 0, 0, 0, 110 | Thumb; a fading bar scales its alpha (white on Dark, cyan on HighContrast) |
| `ScrollBarTrackColor` | `KumikoColor` | 0, 0, 0, 20 | Track, drawn only while the bar is expanded |
| `RefreshIndicatorColor` | `KumikoColor?` | null (`AccentColor`) | The pull-to-refresh arrow and spinner ([Pull to refresh](#pull-to-refresh)); yellow on HighContrast |
| `RefreshIndicatorBackgroundColor` | `KumikoColor` | white | The pull-to-refresh indicator's disc (58, 58, 62 on Dark, black on HighContrast) |
| `NewRowBackgroundColor`, `NewRowTextColor` | `KumikoColor?` | null (`BackgroundColor`, `EmptyViewTextColor`) | The new-item row and its text ([Adding rows in the grid](#adding-rows-in-the-grid)) |
| `EditingRowIndicatorColor` | `KumikoColor?` | null (`AccentColor`) | The bar at the leading edge of the row in edit ([Editing a row as a whole](#editing-a-row-as-a-whole)); yellow on HighContrast |

| Empty view | Type | Light | Meaning |
|---|---|---|---|
| `ShowEmptyView` | `bool` | true | Draw the message while the view has no rows (also the grid's `ShowEmptyView`; see [Empty View](#empty-view)) |
| `EmptyViewTextColor` | `KumikoColor` | 110, 110, 110 | The message's color (150 on Dark, white on HighContrast) |
| `EmptyViewFont` | `KumikoFont?` | null | The message's font; null uses `CellFont` |
| `ShowFilterRow` | `bool` | false | Show the filter row under the column headers (also the grid's `ShowFilterRow`; see [Filter row](#filter-row)) |
| `FilterRowHeight` | `float` | 36 | Height of the filter row |
| `FilterRowBackgroundColor`, `FilterRowTextColor`, `FilterRowPlaceholderColor` | `KumikoColor` | theme surface, text and secondary text | The filter row's background, its values, and its operators and placeholder |
| `FilterPanelVisibility` | `KumikoFilterPanelVisibility` | `Never` | When the filter panel is shown: `Never`, `WhenFiltered` or `Always` (also the grid's `FilterPanelVisibility`; see [Filter panel](#filter-panel)) |
| `FilterPanelHeight` | `float` | 32 | Height of the filter panel |
| `FilterPanelBackgroundColor`, `FilterPanelTextColor` | `KumikoColor` | theme surface variant and text | The filter panel's background and text; its button uses `AccentColor` |
| `FilterPanelFont` | `KumikoFont` | 12 | The filter panel's text and button |

| Busy indicator | Type | Light | Meaning |
|---|---|---|---|
| `BusyIndicatorKind` | `KumikoBusyIndicatorKind` | `Bar` | `Bar`, a thin indeterminate bar under the header, or `Overlay`, a scrim over the rows with a spinner (see [Busy indicator](#busy-indicator)) |
| `BusyIndicatorColor` | `KumikoColor` | 0, 120, 215 | The bar's sweep and the spinner (lighter blue on Dark, yellow on HighContrast) |
| `BusyOverlayColor` | `KumikoColor` | 255, 255, 255, 160 | The `Overlay` scrim (dark on Dark and HighContrast); the bar ignores it |

| Skeleton rows | Type | Light | Meaning |
|---|---|---|---|
| `SkeletonColor` | `KumikoColor` | 220, 220, 220 | The bars of [skeleton rows](#skeleton-rows) (the theme's border color) |
| `SkeletonHighlightColor` | `KumikoColor` | 237, 237, 237 | What they pulse to (halfway to the background) |
| `SkeletonCornerRadius` | `float` | 4 | Their corner radius |
| `PlaceholderRowColor` | `KumikoColor` | 220, 220, 220 | The plain bars of unloaded [virtual rows](#data-virtualization) while skeleton rows are off |

| Icons | Type | Light | Meaning |
|---|---|---|---|
| `IconProvider` | `IKumikoIconProvider` | `KumikoIconProvider.Default` | Draws every built-in glyph of the grid and of its editors and filter popup (see [Icons](#icons)); never null |

| Conditional styles | Type | Light | Meaning |
|---|---|---|---|
| `CellStyleResolver` | `Func<object, KumikoColumn, KumikoCellStyle?>?` | null | Per-cell overrides from the row item and column |
| `RowStyleResolver` | `Func<object, KumikoRowStyle?>?` | null | Per-row overrides from the row item |
| `ReadOnlyCellStyle` | `KumikoCellStyle?` | null | Cells that `CellReadOnlyResolver` locks ([Read-only cells](#read-only-cells)) |

---

## Host Properties, Commands & Events

Everything below exists on both hosts with the same name and default: `KumikoUI.Maui.KumikoDataGrid` (bindable properties) and `KumikoUI.Uno.KumikoDataGrid` (dependency properties). On Uno, set `Mode=TwoWay` explicitly where a binding should write back. Color properties use each host's color type (`Microsoft.Maui.Graphics.Color` on MAUI, `Windows.UI.Color` on Uno) and map to `KumikoColor`.

### Properties

| Property | Type | Default | Meaning |
|---|---|---|---|
| `ItemsSource` | `IEnumerable` | null | The rows; an `INotifyCollectionChanged` source is followed. |
| `Columns` | `ObservableCollection<KumikoColumn>` | empty | Column definitions (the XAML content property). Never null. |
| `ColumnBands` | `ObservableCollection<KumikoColumnBand>` | empty | The bands over the column headers ([Stacked column headers](#stacked-column-headers)). Never null. |
| `AutoGenerateColumns` | `KumikoAutoGenerateColumnsMode` | `None` | Build columns from the item properties: `Auto` when none is declared, `Merge` for unbound properties ([Generated columns](#generated-columns)). |
| `TableSummaryRows` | `ObservableCollection<TableSummaryRow>` | empty | Table summary rows. |
| `GroupDescriptions` | `ObservableCollection<GroupDescription>` | empty | Grouping, outermost first; synced to `DataSource`. |
| `ViewState` | `KumikoViewState?` | null | The sort, filters, predicate and grouping owned by a view model; applied by the grid and written back on user changes ([Keeping the view in the view model](#keeping-the-view-in-the-view-model)). |
| `GroupSummaryRows` | `ObservableCollection<GroupSummaryRow>` | empty | Summary rows after each group; synced to `DataSource`. |
| `GridSelectionMode` | `KumikoSelectionMode` | `Extended` | None, Single, Multiple or Extended. |
| `GridSelectionUnit` | `KumikoSelectionUnit` | `Row` | Row, Cell or RowOrCell ([Selecting cells](#selecting-cells)). |
| `CellSelection` | `KumikoCellSelection` | empty | The selected cells; read-only. |
| `HeaderClickAction` | `KumikoHeaderClickAction` | `Sort` | What a click on a header does when cells are selected: Sort or SelectColumn. |
| `SelectedItem`, `SelectedItems`, `SelectedIndex`, `CurrentCell` | see [Selection in MVVM](#selection-in-mvvm) | | Selection state. |
| `ClearSelectionOnEmptyAreaTap` | `bool` | true | A tap below the last row or right of the last column clears the selection. |
| `ShowSelectionColumn` | `bool` | false | Adds a column of row check boxes with a check-all header as the first column ([Selection column](#selection-column)). |
| `CanSelectItem` | `Func<object, bool>` | null | Decides which items can be selected ([Choosing what can be selected](#choosing-what-can-be-selected)); null allows every row. |
| `SelectOnRowClick` | `bool` | true | False: a tap on a row only moves the current cell; check boxes and the keyboard select. |
| `FrozenRowCount`, `FrozenBottomRowCount` | `int` | 0 | Top and bottom rows frozen while scrolling. |
| `PinnedTopItems`, `PinnedBottomItems` | `IList?` | null | Items whose rows stay at the top or bottom ([Pinned rows](#pinned-rows)); also `Pin(item, position)`, `Unpin(item)` and the `PinnedItemsChanged` event. |
| `PinnedItemSelector` | `Func<object, KumikoPinPosition>?` | null | Pins items by rule. |
| `FilterPinnedItems` | `bool` | false | Whether filters also hide pinned rows. |
| `RowDetailsRenderer` | `IKumikoRowDetailsRenderer?` | null | Draws the panel of open rows ([Row details](#row-details)); null turns them off. |
| `RowDetailsTriggers` | `KumikoRowDetailsTriggers` | `Toggle` | What opens and closes details: `Toggle`, `RowTap`, `Selection`. |
| `RowDetailsHeightMode`, `RowDetailsHeight`, `RowDetailsMinHeight`, `RowDetailsMaxHeight` | see [Row details](#row-details) | `Fixed`, 120, NaN, NaN | Panels of one height, or measured. |
| `AllowMultipleRowDetails` | `bool` | true | Whether several rows can be open. |
| `HasRowDetailsPredicate` | `Func<object, bool>?` | null | Which items have details. |
| `RowHeight`, `HeaderHeight` | `double` | 36, 40 | Row and header heights. |
| `RowHeightMode`, `MinRowHeight`, `MaxRowHeight`, `CellVerticalPadding`, `RowHeightResolver` | see [Row height](#row-height) | `Fixed`, NaN, NaN, 6, null | Variable and auto row height; `InvalidateRowHeights()` and `InvalidateRowHeight(item)` re-measure. |
| `EditTriggers` | `EditTrigger` | `Default` (DoubleTap, F2Key, Typing) | Gestures and keys that start editing. |
| `EditTextSelectionMode` | `EditTextSelectionMode` | `SelectAll` | Text selection when editing starts. |
| `DismissKeyboardOnEnter` | `bool` | true | Enter ends editing; false keeps editing on the next row. |
| `CellValidator` | `Func<int, int, object?, CellValidationResult>` | null | Validates a converted value before it is written (row, column, value). |
| `AnnotationValidation` | `KumikoAnnotationValidation` | `Off` | `On` checks commits and toggles against the property's DataAnnotations validation attributes ([Validation attributes](#validation-attributes)). |
| `ShowHorizontalGridLines` | `bool?` | null (style: on) | Lines between rows. |
| `ShowVerticalGridLines` | `bool?` | null (style: on) | Lines between columns. |
| `AlternateRowBackground` | `Color?` | null (style) | Color of alternate rows; setting it also turns shading on. |
| `AllowRowDragDrop` | `bool?` | null (style: off) | Drag a row from any cell. |
| `AllowRowResize` | `bool?` | null (style: off) | Drag the bottom edge of a row to resize it ([Row height](#row-height)). |
| `ShowRowDragHandle` | `bool?` | null (style: off) | Drag handle on each row. |
| `ShowEmptyView` | `bool?` | null (style: on) | Draw the empty-state message while the view has no rows ([Empty View](#empty-view)). |
| `EmptyViewText` | `string?` | null (strings) | Replaces `KumikoStrings.EmptyViewNoItems` and `EmptyViewNoMatches`. |
| `EmptyViewRenderer` | `IKumikoEmptyViewRenderer?` | null (centered text) | Draws the empty view instead of the built-in text. |
| `VerticalScrollBarVisibility`, `HorizontalScrollBarVisibility` | `KumikoScrollBarVisibility` | `Auto` | When each scroll bar is drawn ([Scroll bars](#scroll-bars)); once set, wins over the style and theme. |
| `ShowFrameStats` | `bool` | false | Frame-time overlay ([Performance](#performance)). |
| `GridDescription` | `string?` | null ("Data grid") | Accessible name; null uses `KumikoStrings.AccessibleGridName` ([Accessibility](#accessibility)). |
| `GridHint` | `string?` | null (computed) | Accessible hint; null describes the row and column counts and the current cell. |
| `AnnounceChanges` | `bool` | true | Announce the current cell, sort changes, edits and validation errors to a screen reader. |
| `AccessibilityTreeMode` | `KumikoAccessibilityTreeMode` | `Auto` | Whether a screen reader can move through the headers, rows and cells, where the platform supports it; `Off` keeps the grid one element. See [Accessibility](#accessibility). |
| `Theme` | `KumikoThemeMode` | `Light` | Built-in theme; bindable. |
| `GridStyle` | `KumikoStyle` | the Light style | The full style; bindable. |
| `FollowSystemTheme` | `bool` | true until a theme or style is set | Follow the system light/dark setting at run time ([Built-in themes](#built-in-themes)). |
| `FollowSystemContrast` | `bool` | true | Show the high contrast preset while the operating system asks for higher contrast, if the grid follows the system theme ([Built-in themes](#built-in-themes)). |
| `TextScaling`, `TextScale` | `KumikoTextScaling`, `double` | `None`, 1 | Follow the system's text size, and a factor of your own ([Built-in themes](#built-in-themes)). |
| `EffectiveTextScale` | `double` (read-only) | 1 | The factor the text is drawn at. |
| `ScrollSettings` | `ScrollSettings` | defaults | Scrolling and inertia ([Scrolling](#scrolling)); bindable. |
| `VerticalOffset`, `HorizontalOffset` | `double` | 0 | The scroll offsets; two-way ([Scrolling](#scrolling)). |
| `ZoomFactor` | `double` | 1 | Magnifies the grid's whole content; two-way ([Zoom](#zoom)). |
| `MinZoom`, `MaxZoom` | `double` | 0.5, 3 | The limits of `ZoomFactor`. |
| `AllowZoomGestures` | `bool` | false | Zoom with a pinch and with Ctrl or Command and the wheel ([Zoom](#zoom)). |
| `IsPullToRefreshEnabled`, `IsRefreshing`, `RefreshCommand`, `RefreshCommandParameter` | `bool`, `bool`, `ICommand?`, `object?` | false, false, null, null | Pull to refresh; `IsRefreshing` is two-way, and a pull also raises `Refreshing` ([Pull to refresh](#pull-to-refresh)). |
| `Clipboard` | `IKumikoClipboard?` | the platform clipboard | Used for copy, cut and paste; null turns them off ([Copying rows](#copying-rows)). |
| `AllowPasting` | `bool` | false | Ctrl/Cmd+V writes tab-separated text into the cells ([Pasting cells](#pasting-cells)). |
| `PasteErrorBehavior` | `KumikoPasteErrorBehavior` | `AbortAll` | Whether one refused value stops a paste or a clearing (AbortAll) or only its cell (SkipInvalid). |
| `AllowCellClearing` | `bool` | true | While cells are selected, the Delete key empties them and Ctrl/Cmd+X cuts them ([Cutting and clearing cells](#cutting-and-clearing-cells)). |
| `ClipboardCopyIncludesHeaders` | `bool` | false | Ctrl/Cmd+C starts the copied text with the column headers. |
| `ClipboardCopyFormulaInjection` | `KumikoFormulaInjection` | `None` | Whether copied text that a spreadsheet would run as a formula gets a leading apostrophe (`Prefix`). |
| `RenderMode` | `KumikoRenderMode` | `Auto` | The drawing surface; `ActiveRenderMode` reports the one in use. MAUI: `Auto` rasterizes on the GPU (`SKGLView`) on Android and Mac Catalyst and on the CPU (`SKCanvasView`) on iOS and Windows; `Hardware` (the GPU view) and `Software` ask for one. Uno: `Auto` draws through Uno's GPU-backed `SKCanvasElement` on the Skia-rendered heads and through `SKXamlCanvas` elsewhere; `Hardware` and `Software` ask for one. |
| `IsReadOnly` | `bool` | false | True refuses every edit, Boolean toggle and Tab stop; combines with `KumikoColumn.IsReadOnly`. |
| `CellReadOnlyResolver` | `Func<object, KumikoColumn, bool>?` | null | True for a cell that must not be edited ([Read-only cells](#read-only-cells)); bindable. |
| `EditCommitUnit`, `CommitRowEditOnFocusLoss`, `RowEditEndedCommand` | `KumikoEditCommitUnit`, `bool`, `ICommand?` | `Cell`, true, null | Keep or discard the edited cells of a row together ([Editing a row as a whole](#editing-a-row-as-a-whole)); bindable. |
| `NewRowPosition`, `NewItemCommittedCommand` | `KumikoNewRowPosition`, `ICommand?` | `None`, null | The row that adds an item in place ([Adding rows in the grid](#adding-rows-in-the-grid)); bindable. |
| `IsUndoEnabled`, `MaxUndoDepth` | `bool`, `int` | false, 100 | Undo and redo of committed edits ([Undo and redo](#undo-and-redo)); bindable. `CanUndo`, `CanRedo`, `UndoCommand` and `RedoCommand` are read-only. |
| `AllowSorting`, `AllowFiltering` | `bool` | true | False stops header-tap sorting, or hides and disables the header filter icons; a grid-level false wins over the column's setting. |
| `IsColumnMenuEnabled` | `bool` | false | The grid's own column menu on a header right click or long press, the header menu button and the Menu key ([Column menu](#column-menu)). |
| `ShowColumnMenuButton` | `bool` | false | A menu button (three dots) in every header that opens the column menu with a tap; shown while `IsColumnMenuEnabled` is on. |
| `ColumnChooserOnHeaderContext`, `ColumnChooserShortcut` | `bool`, `KumikoShortcut?` | false, null | Open the column chooser from a header right click or long press, or a key ([Choosing columns](#choosing-columns)). |
| `SearchText` | `string` | empty | The grid-wide search; two-way, it follows the search panel ([Searching](#searching)). |
| `SearchFiltersRows` | `bool` | false | The search also hides the rows with no match. |
| `AllowSearchPanel` | `bool` | false | Ctrl/Cmd+F opens the drawn search panel. |
| `ShowFilterRow` | `bool?` | null (style: off) | Show the [filter row](#filter-row) under the column headers. |
| `FilterRowDelay` | `TimeSpan` | 300 ms | How long the filter row waits after the last keystroke before filtering. |
| `FilterPanelVisibility` | `KumikoFilterPanelVisibility?` | null (style: `Never`) | When the [filter panel](#filter-panel) is shown. |
| `ShowGroupPanel` | `bool?` | null (style: off) | Always show the [grouping panel](#grouping-by-the-user), so the user can drop column headers on it. |
| `HeaderTextWrap`, `AutoHeaderHeight` | `KumikoTextWrap?`, `bool?` | null (style: `None`, off) | [Wrap header text](#text-wrapping), and grow the header row to fit it. |
| `ShowGroupedColumns` | `bool` | true | False hides a column while the rows are grouped by it ([Hiding the grouped columns](#hiding-the-grouped-columns)). |
| `AllowGroupingByDrag` | `bool` | true | The user can group, reorder levels and remove them by dragging while `ShowGroupPanel` is on. |
| `AllowHeaderKeyboardNavigation` | `bool` | false | The keyboard can reach the column headers and the grouping panel ([Keys on the column headers](#keys-on-the-column-headers)). |
| `AllowColumnFreezing` | `bool` | false | The user can freeze and unfreeze columns from the column menu and by dragging the line beside the frozen columns ([Freezing by the user](#freezing-by-the-user)). |
| `AllowSwiping`, `FullSwipeMode`, `SwipeItemWidth` | `bool`, `KumikoFullSwipeMode`, `double` | false, `None`, 72 | A finger swipes a row to reveal `LeadingSwipeItems` and `TrailingSwipeItems` ([Swipe row actions](#swipe-row-actions)). |

Methods: `ScrollToRow`, `ScrollToItem`, `ScrollToColumn` ([Scrolling](#scrolling)), `ShowColumnMenu(column)` ([Column menu](#column-menu)), `FindNext`, `FindPrevious`, `ShowSearchPanel` and `CloseSearchPanel` ([Searching](#searching)), `ShowColumnChooser`, `CloseColumnChooser` and `IsColumnChooserOpen` ([Choosing columns](#choosing-columns)), `GetLayoutState`, `ApplyLayoutState` and `SaveLayoutStateAsync` ([Saving and restoring the layout](#saving-and-restoring-the-layout)) and `SetCellRenderer(KumikoColumnType, ICellRenderer)`, which replaces the built-in renderer for every column of a type. Read-only members give access to the engine: `DataSource` (`KumikoSource`: data, sort, filter, grouping, summaries, culture, strings), `Selection` (`KumikoSelectionModel`), `EditSession` and `InputController` (`KumikoInputController`).

### Commands

Each command is executed with the event arguments as its parameter (`SelectionChangedCommand` uses `SelectionChangedCommandParameter` when it is set).

| Command | Parameter | Executed when |
|---|---|---|
| `RowTappedCommand` | `RowTappedEventArgs` | A row was tapped. |
| `CellTappedCommand` | `KumikoCellTappedEventArgs` | A data cell was tapped (primary button or a finger). |
| `HeaderTappedCommand` | `KumikoHeaderTappedEventArgs` | A column header was tapped, after it sorted. |
| `ContextMenuRequestedCommand` | `KumikoContextRequestedEventArgs` | The user asked for a context menu ([Context menus](#context-menus)). |
| `CellValueChangedCommand` | `CellValueChangedEventArgs` | An edit changed a cell value. |
| `SortChangedCommand` | `SortColumnsChangedEventArgs` | The sort changed. |
| `SelectionChangingCommand` | `KumikoSelectionChangingEventArgs` | The selection is about to change; set `Cancel` to keep it. |
| `SelectionChangedCommand` | `KumikoSelectionChangedEventArgs` | The selection changed. |
| `RowDetailsExpandedCommand` | `KumikoRowDetailsChangedEventArgs` | The details of a row opened or closed. |

`ShowColumnChooserCommand` is a read-only command of the grid itself, for a button to bind to: it opens the column chooser.

### Events

`RowTapped`, `RowDoubleTapped`, `CellTapped`, `HeaderTapped`, `CellPointerEntered`, `CellPointerExited`, `ContextMenuRequested`, `ColumnMenuOpening`, `CellBeginEdit`, `CellEndEdit`, `CellValueChanged`, `ValidationFailed`, `SortChanging`, `SortChanged`, `FilterChanging`, `FilterChanged`, `FilterPanelClearRequested`, `GroupDropping`, `FilterValuesLoading`, `FilterPopupShown`, `ViewChanged`, `GroupExpanding`, `GroupExpandedChanged`, `SearchChanged`, `RowReordered`, `RowReorderRejected`, `RowResized`, `ColumnReordered`, `ColumnResized`, `ColumnFreezeChanged`, `ColumnsChanged`, `ColumnChooserOpened`, `ColumnChooserClosed`, `Scrolled`, `ZoomChanged`, `SelectionChanging`, `SelectionChanged`, `CellsPasting`, `CellsPasted`, `CellsClearing`, `CellsCleared`, `AutoGeneratingColumn` and `AutoGeneratedColumns` ([Generated columns](#generated-columns)). Most of them forward to the matching events on `DataSource`, `InputController`, `EditSession` and `Selection` (`ColumnReordered` is raised by the grid once it has moved the column), which stay available for anything not listed (for example `ScrollState.ScrollChanged` through a custom host, or `InputController.CursorChanged`).

`DataSource.ViewChanged` reports every change of the view once, with its kind (`Redraw`, `Rebuild`, `Insert`, `Remove`); `MapRow(oldRow)` follows a row from before the change to after it, and `GetViewRow(item)` finds an item's row.

### Pointer enter and exit

`CellPointerEntered` and `CellPointerExited` report what a mouse or pen pointer hovers: a data cell, a header (also over its filter icon and menu button), a group row or a summary row. `KumikoCellPointerEventArgs` has the `Region`, `RowIndex` (-1 for a header), `ColumnIndex` and `Column` (-1 and null for a row that spans the grid), the row's `DataItem` (null for a header and the rows that are not data rows), the pointer's `X` and `Y` in viewport coordinates and its `DeviceType`. Moving onto another cell raises `CellPointerExited` for the old one and then `CellPointerEntered` for the new one; moving inside one cell raises nothing and allocates nothing. `HoveredHit` reads what the pointer is over (`KumikoHitTestResult.Empty` when it is over nothing).

```csharp
kumiko.CellPointerEntered += (s, e) =>
{
    if (e.DataItem is Employee employee) Console.WriteLine($"{employee.Name}, {e.Column?.Header}");
};
kumiko.CellPointerExited += (s, e) => Console.WriteLine("left");
```

`CellPointerExited` is also raised when the pointer leaves the grid, when a popup takes it and when the grid is disabled. A finger never hovers, so touch raises nothing (a pen does hover). Tracking pauses while a button is held (a drag, a resize or a pan) and resumes at the release. The target is re-checked on every pointer move and after a wheel scroll; a rebuild of the rows under a still pointer, and inertial or programmatic scrolling, are noticed at the pointer's next move. Hover must never be the only way to reach an action: keyboards and screen readers do not hover, and nothing is announced.

### Context menus

Only the primary mouse button (or a finger) selects, sorts, scrolls, drags and edits. A right click, and a long press with a finger or a pen, raise `ContextMenuRequested` instead (`InputController.ContextRequested` in Core) with what is under the point: `Region` (a cell, a header, a group row, the empty area), `RowIndex`, `ColumnIndex`, `Column`, `DataItem`, the position `X`/`Y` relative to the grid, `IsHeader` and `Trigger` (`SecondaryButton` or `LongPress`). A right click raises it when the button is released and never sorts, drags or edits; a long press raises it unless it starts a row drag (`AllowRowDragDrop` on touch, or the drag handle) or the cell edits on a long press (the `LongPress` edit trigger), and lifting the finger afterwards does not tap. On a column header that can be reordered, a touch long press waits instead: moving the finger starts the column drag, and lifting it with no movement raises the event then. A middle click does nothing.

On a data row the grid updates the selection first, as file managers and spreadsheets do: a row that is not selected becomes the selection, a row that is already selected keeps the whole selection (so a menu can act on every selected row), and the current cell moves to the cell under the point. An open edit on another cell is committed first; a right click inside the open editor, inside a popup, or one that closes a popup raises nothing.

```csharp
kumiko.ContextMenuRequested += (sender, e) =>
{
    if (e.IsHeader)
        Console.WriteLine($"Column menu for {e.Column?.Header}");
    else if (e.DataItem is Employee employee)
        Console.WriteLine($"Row menu for {employee.Name}, {kumiko.Selection.SelectedItems.Count} selected ({e.Trigger})");
};
```

On Uno, open a `MenuFlyout` at the pointer:

<!-- snippet: uno -->
```csharp
kumiko.ContextMenuRequested += (sender, e) =>
{
    var menu = new Microsoft.UI.Xaml.Controls.MenuFlyout();
    menu.Items.Add(new Microsoft.UI.Xaml.Controls.MenuFlyoutItem { Text = e.IsHeader ? "Clear sort" : "Delete row" });
    menu.ShowAt(kumiko, new Microsoft.UI.Xaml.Controls.Primitives.FlyoutShowOptions
    {
        Position = new Windows.Foundation.Point(e.X, e.Y),
    });
};
```

MAUI cannot open a native menu at a point, so the sample app turns on the grid's drawn menus, which open at the pointer on every platform: the [column menu](#column-menu) for column headers and the [row menu](#row-menu) for rows (an action sheet, `DisplayActionSheetAsync`, answers the empty area). Right clicks are reported on Windows, Mac Catalyst and iPad (with a mouse or trackpad), and Android (with a mouse); `CellTapped` and `HeaderTapped` report primary taps with the column and the position.

### Column menu

Set `IsColumnMenuEnabled` and a right click or a long press on a column header opens the grid's own menu, drawn like the rest of the grid, so it looks the same on every platform and opens at the pointer: sort ascending and descending (with the type-aware labels of the filter popup, the current direction checked), clear sort, filter (opens the column's filter popup), group by this column or ungroup, freeze and unfreeze (with `AllowColumnFreezing`), hide, auto-fit width, and **Columns...**, which opens the [column chooser](#choosing-columns). Items follow the grid and the column: no sort items without `AllowSorting`, no filter item without `AllowFiltering`, no grouping item for a column without a `PropertyName`, no auto-fit for a column that cannot be resized, and hide is disabled for the last visible column. `ShowColumnMenuButton` adds a three-dot button to every header (left of the filter icon) that opens the menu with a tap, and the Menu key or Shift+F10 opens it for the current cell's column with its first item highlighted. `ShowColumnMenu(column)` opens it in code. The texts come from `KumikoStrings` (`ColumnMenuClearSort`, `ColumnMenuFilter`, `ColumnMenuGroupBy` and so on), and a screen reader hears the menu's name and item count when it opens and each item the keyboard moves to.

A right click or a long press raises `ContextMenuRequested` first. The menu opens only when no handler set `e.Handled`, so an app that already shows its own header menu from that event sets it (for headers) before turning `IsColumnMenuEnabled` on:

```csharp
kumiko.IsColumnMenuEnabled = true;
kumiko.ShowColumnMenuButton = true;
kumiko.ContextMenuRequested += (sender, e) =>
{
    if (!e.IsHeader)
        e.Handled = true; // rows get the app's own menu; headers get the built-in one
};
```

`ColumnMenuOpening` runs just before the menu opens, with the column and its items (`DrawnMenuItem`): remove, reorder or change them, add your own (an `Action`, or a `Command` with a `CommandParameter`; `IsEnabled`, `IsChecked`, `Icon`), or set `Cancel`. The default items have the stable keys in `KumikoColumnMenuItems`:

```csharp
kumiko.ColumnMenuOpening += (sender, e) =>
{
    // No hiding of the first column, and an item of the app's own at the end
    if (e.ColumnIndex == 0)
    {
        for (int i = e.Items.Count - 1; i >= 0; i--)
            if (e.Items[i].Key == KumikoColumnMenuItems.Hide) e.Items.RemoveAt(i);
    }
    e.Items.Add(DrawnMenuItem.Separator());
    e.Items.Add(new DrawnMenuItem("ClearAllSorts", "Clear All Sorts", () => kumiko.DataSource.ClearSort()));
};
```

While the menu is open it takes the keyboard (see [What each key does](#what-each-key-does)); a click or a tap outside it closes it without doing anything else, and a finger drag scrolls a menu taller than the grid. An item the menu chose runs after the menu closed, so an item can open another popup (as Filter does).

### Row menu

Set `IsRowMenuEnabled` and a right click, or a long press with a finger or a pen, on a data cell, a row's drag handle or a group header row opens the grid's own menu, drawn like the rest of the grid and opening at the pointer. On a data row it holds, in this order and as far as the grid allows: **Copy** and **Copy with headers** (disabled without a clipboard, see [Copying rows](#copying-rows)); **Cut** and **Clear contents**, while cells are selected and `AllowCellClearing` is on; **Edit**, which opens the editor of the cell you clicked (hidden for a read-only column or grid, a column whose edit triggers are `None`, and cells that are not edited, such as progress bars, selection boxes and action buttons); **Delete**, with `AllowDeleting` on in a writable grid, which runs the same path as the Delete key, `RowsDeleting` included, and reads "Delete 3 rows" when several are selected; the items of `LeadingSwipeItems` and `TrailingSwipeItems`, so swipe actions are reachable with a keyboard, a mouse and a screen reader; and the app's own `RowMenuItems`. A group header row offers **Expand all groups** and **Collapse all groups**. Every item acts on the selection, which the click already updated (a row that is not selected becomes the selection; a selected row keeps the whole selection).

The right click or long press raises `ContextMenuRequested` first, and the menu opens only when no handler set `e.Handled`. The Menu key or Shift+F10 opens it for the current row, with the first item highlighted; with `IsColumnMenuEnabled` on too, the key opens the row menu while a row is current and the column menu otherwise. On a touch row where a long press starts a row drag (`AllowRowDragDrop`, or the drag handle), lift the finger without moving to open the menu; moving drags the row as before.

The app's items follow a separator. In XAML declare `RowMenuItems` as `MauiRowMenuItem`s (MAUI) or `UnoRowMenuItem`s (Uno) with `Text`, `Command`, `CommandParameter` and `IsEnabled`: like swipe items, they get the grid's `BindingContext` (MAUI) or `DataContext` (Uno), so commands bind to the page's view model. A command's parameter is the row's data item (null on a group header row) unless the item sets `CommandParameter`, and an item is disabled while its command cannot execute. In code, `InputController.RowMenuItems` takes `DrawnMenuItem`s.

<!-- snippet: maui -->
```xml
<kumiko:KumikoDataGrid ItemsSource="{Binding Employees}" IsRowMenuEnabled="True">
    <kumiko:KumikoDataGrid.RowMenuItems>
        <kumiko:MauiRowMenuItem Text="Duplicate" Command="{Binding DuplicateCommand}" />
        <kumiko:MauiRowMenuItem Text="Give a 5% raise" Command="{Binding RaiseCommand}" />
    </kumiko:KumikoDataGrid.RowMenuItems>
    <core:KumikoColumn Header="Name" PropertyName="Name" />
</kumiko:KumikoDataGrid>
```

<!-- snippet: uno -->
```xml
<kumiko:KumikoDataGrid ItemsSource="{Binding Employees}" IsRowMenuEnabled="True">
    <kumiko:KumikoDataGrid.RowMenuItems>
        <kumiko:UnoRowMenuItem Text="Duplicate" Command="{Binding DuplicateCommand}" />
    </kumiko:KumikoDataGrid.RowMenuItems>
    <core:KumikoColumn Header="Name" PropertyName="Name" />
</kumiko:KumikoDataGrid>
``` `RowMenuOpening` runs last with the row (`DataItem`, null on a group header row; `RowIndex`, `Column`, `Region`) and the final items, which it can remove, reorder or add to, or it can set `Cancel`. The default items have the stable keys in `KumikoRowMenuItems`, and the swipe items start with `KumikoRowMenuItems.SwipeItemKeyPrefix`.

```csharp
kumiko.IsRowMenuEnabled = true;
kumiko.AllowDeleting = true;
kumiko.InputController.RowMenuItems.Add(new DrawnMenuItem("Refresh", "Refresh the list", () => kumiko.DataSource.Refresh()));
kumiko.RowMenuOpening += (sender, e) =>
{
    // Rows of one employee only: the app's own item for them, and no Edit on the first row
    if (e.DataItem is not Employee employee) return;
    if (e.RowIndex == 0)
    {
        for (int i = e.Items.Count - 1; i >= 0; i--)
            if (e.Items[i].Key == KumikoRowMenuItems.Edit) e.Items.RemoveAt(i);
    }
    e.Items.Add(new DrawnMenuItem("Mail", $"Email {employee.Name}", () => Console.WriteLine($"Email {employee.Name}")));
};
```

The texts come from `KumikoStrings` (`RowMenuCopy`, `RowMenuCopyWithHeaders`, `RowMenuEdit`, `RowMenuDelete`, `RowMenuDeleteRows`, `RowMenuExpandAllGroups`, `RowMenuCollapseAllGroups`), and a screen reader hears "Row menu, 5 items" when it opens, each item the keyboard moves to, and "3 rows copied" after a copy. An app that shows its own menu for some rows from `ContextMenuRequested` sets `e.Handled` for them and leaves the rest to the built-in menu.

### Precedence: explicit properties versus style and theme

From highest to lowest: the explicit properties below, together with `RowHeight` and `HeaderHeight`; then whichever of `Theme` or `GridStyle` was assigned last; then the system theme, while `FollowSystemTheme` is on. The order of attributes in XAML does not matter. Assigning `GridStyle` or `ScrollSettings` null resets it to the preset or the default settings. Reading `GridStyle` gives the style the grid shows: the one you assigned, or the preset of the theme that replaced it.

`ShowHorizontalGridLines`, `ShowVerticalGridLines`, `AlternateRowBackground`, `AllowRowDragDrop`, `AllowRowResize`, `ShowRowDragHandle`, `ShowEmptyView`, `ShowFilterRow`, `FilterPanelVisibility`, `ShowGroupPanel`, `HeaderTextWrap` and `AutoHeaderHeight` are nullable. Null leaves the value to `GridStyle` and `Theme`; a value overrides it. Setting one writes it into the current style immediately, and assigning `GridStyle` or `Theme` afterwards re-applies every explicit value to the new style, so an explicit property wins over the theme in either order. Setting a property back to null stops overriding but doesn't restore the earlier value until the next style or theme assignment. `VerticalScrollBarVisibility` and `HorizontalScrollBarVisibility` are not nullable (default `Auto`); once set, they override the style the same way.

### Repainting

`Invalidate()` repaints the grid from its current state without rebuilding the view, and is safe to call from any thread. Use it after changing something the grid can't observe, such as a property of a style object you hold. `DataSource.Refresh()` rebuilds the view; it is needed only when data changed behind the grid's back.

---

## Custom Fonts

The grid draws text with SkiaSharp, not with the platform's text views. It looks a `KumikoFont` family up in `SkiaFontRegistrar` (`KumikoUI.SkiaSharp`) first and then asks SkiaSharp's system font manager, so a font registered only with MAUI (`ConfigureFonts`) or bundled for WinUI isn't guaranteed to be found. Register the typeface with `SkiaFontRegistrar` under a family name, then use that name in a `KumikoFont`. This is the fix for two problems seen on Android (#5): Japanese, Chinese or Korean text drawn garbled or as boxes, and icon-font glyphs drawn as the wrong characters, because the system font manager doesn't give SkiaSharp those typefaces.

The library ships no fonts; your app supplies them.

### .NET MAUI

Put the font files in `Resources/Raw/` (the project template's `MauiAsset` item exposes them under their file name) and register them with `KumikoFonts` when the app starts, before the first grid draws:

<!-- snippet: maui members=Microsoft.Maui.Controls.Application -->
```csharp
private static void RegisterFonts()
{
    // Not awaited: it completes quickly and never throws for a font problem.
    _ = KumikoFonts.RegisterFromAppPackageAsync(new[]
    {
        ("NotoSansJP", "NotoSansJP-Regular.ttf"),
        ("MaterialIcons", "MaterialIcons-Regular.ttf"),
    });
}
```

Call `RegisterFonts()` from the `App` constructor.

Fonts you add with `ConfigureFonts` are bridged into the grid renderer by `UseKumikoUI()`, so they need no extra call.

### Uno Platform

Put the font files in the app project as `Content` (for example `Assets/Fonts/*.ttf`) and register them with `KumikoFonts` in `App.OnLaunched`, before the window is activated:

<!-- snippet: uno members=Microsoft.UI.Xaml.Application -->
```csharp
protected override async void OnLaunched(LaunchActivatedEventArgs args)
{
    await KumikoFonts.RegisterFromAppPackageAsync(new[]
    {
        ("NotoSansJP", "ms-appx:///Assets/Fonts/NotoSansJP-Regular.ttf"),
        ("MaterialIcons", "ms-appx:///Assets/Fonts/MaterialIcons-Regular.ttf"),
    });

    // ... create and activate the window
}
```

`RegisterFromAppPackageAsync` (the same on both hosts) is asynchronous and never throws for a font problem: a missing or unreadable font is written with `Trace.TraceWarning`, raises `KumikoFonts.RegistrationFailed` (`KumikoFontRegistrationFailedEventArgs`: `Family`, `Source`, `Exception`) and the grid uses the default font. Subscribe to `RegistrationFailed` before registering to log failures in Release builds. `KumikoFonts.RegisterFromStream(family, stream)` registers a stream you opened yourself and does throw on an unreadable font.

Fonts added with `ConfigureFonts` also reach the grid once `UseKumikoUI()` is called, so a font alias from `fonts.AddFont("MyFont.ttf", "MyAlias")` can be used as a `KumikoFont` family directly; registering with `SkiaFontRegistrar` is needed only for fonts that `ConfigureFonts` doesn't cover.

### Using registered fonts

```csharp
var style = kumiko.GridStyle;
style.HeaderFont = new KumikoFont("NotoSansJP", 14, bold: true);
style.CellFont = new KumikoFont("NotoSansJP", 13);
kumiko.GridStyle = style;
```

For an icon font, store the glyph's code point as the cell value and draw it with a renderer that uses the icon family:

<!-- snippet: shared -->
```csharp
public sealed class IconFontCellRenderer(string fontFamily, float fontSize) : ICellRenderer
{
    // Created once and reused: only the color changes per cell
    private readonly KumikoPaint _paint = new() { Font = new KumikoFont(fontFamily, fontSize), IsAntiAlias = true };

    public void Render(IDrawingContext ctx, in CellRenderContext cell)
    {
        if (string.IsNullOrEmpty(cell.DisplayText)) return;

        _paint.Color = cell.Style.CellTextColor;
        ctx.DrawTextInRect(cell.DisplayText, cell.Bounds, _paint,
            KumikoTextAlignment.Center, KumikoVerticalAlignment.Center);
    }
}
```

```csharp
kumiko.Columns.Add(new KumikoColumn
{
    Header = "Status",
    PropertyName = "StatusIcon",   // for example "\uE876", the Material Icons check mark
    Width = 60,
    IsReadOnly = true,
    CustomCellRenderer = new IconFontCellRenderer("MaterialIcons", 22f),
});
```

**Bold and italic.** A family can hold several faces. Register the bold or italic file under the same family name with a `SKFontStyle`, and bold or italic text uses the closest registered face. When the closest face lacks the style (a bold font with only a regular face registered), the text is emboldened or slanted synthetically.

**Fallback fonts.** Text that the requested font has no glyph for (emoji, CJK, symbols) is drawn glyph by glyph with a fallback font: first the families you list with `SetFallbackFamilies`, in order, then the platform font manager's own choice. An emoji sequence or a letter with combining marks is never split between two fonts, and an emoji sequence (a skin tone, a family, a flag) is drawn as the one glyph the emoji font has for it.

```csharp
using KumikoUI.SkiaSharp;
using SkiaSharp;

public static class FontSetup
{
    public static void Register(System.IO.Stream regular, System.IO.Stream bold, System.IO.Stream emoji)
    {
        SkiaFontRegistrar.RegisterTypefaceFromStream("NotoSansJP", regular);
        SkiaFontRegistrar.RegisterTypefaceFromStream("NotoSansJP", bold, SKFontStyle.Bold);
        SkiaFontRegistrar.RegisterTypefaceFromStream("NotoEmoji", emoji);

        SkiaFontRegistrar.SetFallbackFamilies("NotoSansJP", "NotoEmoji");
    }
}
```

| `SkiaFontRegistrar` member | Description |
|---|---|
| `RegisterTypefaceFromStream(family, stream)` | Creates a typeface from a stream and registers it; the registrar owns it and disposes it when the family is replaced, unregistered or cleared. The stream may be disposed after the call. |
| `RegisterTypeface(family, typeface)` | Registers an `SKTypeface` you keep ownership of. |
| `RegisterTypefaceFromStream(family, stream, style)`, `RegisterTypeface(family, typeface, style)` | Registers one face of a family for a `SKFontStyle` (bold, italic, ...). |
| `SetFallbackFamilies(params string[])` | Sets `FallbackFamilies`, the families tried, in order, for characters the requested font can't draw. |
| `TryGetTypeface(family, out typeface)` | Looks up a registered family (an overload takes a `SKFontStyle`). |
| `IsRegistered(typeface)` | Whether a typeface is registered under any family. |
| `Unregister(family)` | Removes one family. |
| `Clear()` | Removes every registration and the fallback families. |
| `Version` | Incremented by every change. |

All members are thread-safe, and changes are safe while grids are alive: every grid drops the affected family before anything is disposed. A family name the platform can't resolve falls back to the default font in the same weight and slant, and is logged once through `Trace.TraceWarning`.

---

## Icons

Every glyph the grid draws comes from one replaceable icon provider, `KumikoStyle.IconProvider` (`KumikoUI.Core.Rendering`): the group header chevrons, the sort arrows (headers, grouping chips and the filter popup), the filter button and its active state, the grouping chips' remove button and separator, the row drag grip, the check marks of boolean cells, check boxes and the filter popup, the combo box's dropdown arrow, the numeric editor's plus and minus, and the date picker's calendar button, month arrows and time arrows. Each slot is a `KumikoIcon` value. Glyph colors still come from the style (`SortIndicatorColor`, `FilterActiveIconColor`, `GroupChevronColor`, ...), so icons follow the theme; the provider decides the shape. Taps hit the same slots whatever is drawn in them.

**Built-in set.** `KumikoIconProvider.Default` draws each icon as filled polygons and joined strokes scaled to its slot. It is the default.

**Icon fonts.** `KumikoFontIconProvider` draws each icon as a glyph of an icon font, in the icon's color, centered in its slot. Register the font first (see [Custom Fonts](#custom-fonts)), then map icons to code points. `CreateMaterialIcons` returns a provider with every icon mapped for [Material Icons](https://fonts.google.com/icons) (`MaterialIcons-Regular.ttf`, Apache License 2.0, shipped by your app):

```csharp
var style = kumiko.GridStyle;
style.IconProvider = KumikoFontIconProvider.CreateMaterialIcons("MaterialIcons");
kumiko.GridStyle = style;
```

For another font, map the icons you want; icons without a code point are drawn by `Fallback`, the built-in set unless you change it. `Scale` sets the glyph size relative to its slot, for fonts that leave a margin around each glyph:

```csharp
var icons = new KumikoFontIconProvider("MyIcons") { Scale = 1.2f }
    .SetGlyph(KumikoIcon.SortAscending, 0xE900)
    .SetGlyph(KumikoIcon.SortDescending, 0xE901)
    .SetGlyph(KumikoIcon.Filter, 0xE902)
    .SetGlyph(KumikoIcon.FilterActive, 0xE903);

var style = kumiko.GridStyle;
style.IconProvider = icons;
kumiko.GridStyle = style;
```

**Your own drawing.** Implement `IKumikoIconProvider` (one method, `DrawIcon(ctx, icon, bounds, paint)`), or derive from `KumikoIconProvider` and override `DrawIcon` to replace a few icons and keep the rest:

<!-- snippet: shared -->
```csharp
public sealed class RoundCheckIcons : KumikoIconProvider
{
    // Reused every frame: DrawIcon runs for each visible glyph and should not allocate
    private readonly KumikoPaint _dot = new() { IsAntiAlias = true };

    public override void DrawIcon(IDrawingContext ctx, KumikoIcon icon, KumikoRect bounds, KumikoPaint paint)
    {
        if (icon != KumikoIcon.Check)
        {
            base.DrawIcon(ctx, icon, bounds, paint);
            return;
        }

        // A filled dot instead of a tick, in the check mark's color
        float size = Math.Min(bounds.Width, bounds.Height) * 0.5f;
        _dot.Color = paint.Color;
        ctx.FillRoundRect(new KumikoRect(bounds.X + (bounds.Width - size) / 2, bounds.Y + (bounds.Height - size) / 2, size, size),
            size / 2, _dot);
    }
}
```

```csharp
var style = kumiko.GridStyle;
style.IconProvider = new RoundCheckIcons();
kumiko.GridStyle = style;
```

`bounds` is the slot: draw the glyph centered in it and scaled to it. `paint` carries the glyph's color and, for line glyphs, the line weight the slot asks for; read it, don't change or keep it. A drawn component used outside a grid (a `DrawnCheckBox`, `DrawnComboBox`, ...) has its own `IconProvider` property; the grid sets it from the style on the editors and popups it opens.

| `KumikoIcon` | Where | Built-in glyph |
|---|---|---|
| `GroupExpanded`, `GroupCollapsed` | Group header rows | Triangle down, triangle right |
| `SortAscending`, `SortDescending` | Column header, grouping chip, filter popup sort rows | Triangle up, triangle down |
| `Filter`, `FilterActive` | Column header filter button, without and with a filter | Funnel outline, solid funnel |
| `Remove` | Grouping chip remove button | × |
| `GroupSeparator` | Between grouping chips | Chevron right |
| `DragHandle` | Row drag handle | Six dots |
| `Check`, `Indeterminate` | Boolean cells, the filter popup's value list | Tick, dash |
| `DropDown`, `DropDownOpen` | `DrawnComboBox` | Triangle down, triangle up |
| `Increment`, `Decrement` | `DrawnNumericUpDown` | Plus, minus |
| `Calendar` | `DrawnDatePicker` field | Calendar page |
| `CalendarPrevious`, `CalendarNext` | `DrawnDatePicker` month navigation | Chevron left, chevron right |
| `SpinUp`, `SpinDown` | `DrawnDatePicker` time picker | Chevron up, chevron down |

The **All Components** page of both samples switches between the built-in set and Material Icons.

---

## Scrolling

The grid scrolls with touch drags (with inertia after a fling), the mouse wheel and trackpad, and the keyboard. Only the rows and columns in the viewport are drawn. `ScrollSettings` tunes scrolling:

```csharp
kumiko.ScrollSettings = new ScrollSettings
{
    Friction = 0.95f,            // share of the fling speed kept every 16 ms (lower stops sooner; default 0.92)
    WheelScrollMultiplier = 5f,  // row heights per wheel step (default 3)
    EnableInertia = true,        // fling after a touch drag (default true)
};
```

| `ScrollSettings` member | Default | Meaning |
|---|---|---|
| `Friction` | 0.92 | Share of the fling speed kept every 16 ms, 0..1; lower stops sooner. Scaled by the actual frame time, so a fling behaves the same at any refresh rate |
| `MinVelocity` | 0.5 | Speed (px/s) below which a fling stops |
| `MaxVelocity` | 8000 | Highest fling speed (px/s) |
| `FlingThresholdMultiplier` | 10 | A release must exceed `MinVelocity` times this to fling |
| `VelocitySmoothing` | 0.3 | Smoothing of the tracked velocity, 0..1 (higher is smoother but slower to respond) |
| `WheelScrollMultiplier` | 3 | Row heights scrolled per unit of wheel movement the platform reports |
| `EnableInertia` | true | Whether a release flings |
| `FlingHoldCutoffMs` | 100 | A finger that rests this long before release does not fling |
| `AutoScrollEdgeSize`, `AutoScrollMaxSpeed` | 40, 1200 | Autoscroll during a row drag ([Row Drag and Drop](#row-drag-and-drop)) |

With `AllowSwiping` on, a mostly sideways touch drag on a row swipes it rather than scrolling ([Swipe row actions](#swipe-row-actions)). A drag that starts on a column header and moves sideways reorders the column rather than scrolling, and with `AllowRowDragDrop` a long press on touch (a mostly vertical drag with a mouse) on a cell moves the row. Trackpads scroll by pixels, Shift plus the wheel scrolls horizontally, and once the grid reaches its end the wheel scrolls the page instead. `IsEnabled="False"` stops all input.

### Scroll bars

The grid draws a vertical scroll bar at the right edge of the scrolling rows (below the header, the top summaries and the frozen rows, above a pinned summary footer) and a horizontal one at the bottom of the rows, across the scrolling columns between the frozen panes. A bar shows only while its content overflows, and its thumb is as long as the share of the content on screen (at least `ScrollBarMinThumbLength`). `VerticalScrollBarVisibility` and `HorizontalScrollBarVisibility` choose when each is drawn:

| `KumikoScrollBarVisibility` | Behavior |
|---|---|
| `Auto` (default) | An overlay that appears while the grid scrolls (a pan, a fling, the wheel, the keyboard or code) and while a mouse rests over the bar's edge, stays for a second, then fades out. With animations off (`KumikoStyle.EnableAnimations`, or the platform's reduced-motion setting) it hides without fading. |
| `Always` | Drawn whenever the content overflows. |
| `Never` | Not drawn; the edge belongs to the cells. |

With a mouse or a pen, resting over a bar widens it from `ScrollBarThickness` (4) to `ScrollBarExpandedThickness` (10) over its track. Dragging the thumb scrolls in proportion; pressing the track pages one screen toward the pointer and repeats while held, until the thumb reaches the pointer. A press on a bar never selects, pans or drags a row. A finger pans through the bars, which are a position indicator on touch. The bars lie over the cells at the edge, not over the header, so column resize grips stay reachable. Screen readers and the keyboard scroll as before; the bars are visual only.

```xml
<kumiko:KumikoDataGrid VerticalScrollBarVisibility="Always"
                       HorizontalScrollBarVisibility="Never" />
```

```csharp
kumiko.VerticalScrollBarVisibility = KumikoScrollBarVisibility.Always;
kumiko.GridStyle.ScrollBarThumbColor = new KumikoColor(0, 120, 215, 160);
kumiko.GridStyle.ScrollBarExpandedThickness = 12;
```

Set on the grid, the visibility survives a `Theme` or `GridStyle` change; the sizes and colors are style members ([KumikoStyle reference](#kumikostyle-reference)). Every timing is in [docs/INTERACTION.md](docs/INTERACTION.md).

### Zoom

`ZoomFactor` magnifies everything the grid draws: rows, headers, text, editors, popups and scroll bars. Text stays sharp, because it is drawn at the larger size rather than stretched. `AllowZoomGestures` (off by default) lets the user zoom with a two-finger or trackpad pinch, and with the wheel while Ctrl or Command is held (10% per notch). The content under the fingers or the pointer stays there.

```xml
<kumiko:KumikoDataGrid AllowZoomGestures="True"
                       MinZoom="0.75" MaxZoom="2"
                       ZoomFactor="{Binding Zoom, Mode=TwoWay}" />
```

- `MinZoom` (0.5) and `MaxZoom` (3) limit both the gestures and the property, which then reads the limited value. `ZoomChanged` is raised after every change.
- Row heights, column widths, style sizes, `VerticalOffset`, `HorizontalOffset` and the sizes in `Scrolled` stay in unzoomed units. The `X` and `Y` of pointer events and the anchor of `ShowColumnChooser` are positions in the control.
- Star columns fit the width again at each zoom, and frozen columns that no longer fit are unpinned as on a narrow screen ([Frozen columns and rows](#frozen-columns-and-rows)).
- With the gestures on, a second finger ends a pan and starts a pinch; with them off it is ignored, and Ctrl with the wheel scrolls. A row, column or resize drag in progress is not interrupted by either.
- The zoom is not part of the saved layout; bind `ZoomFactor` to keep it.

### Programmatic scrolling

`ScrollToRow`, `ScrollToItem` and `ScrollToColumn` scroll the grid from code. Each takes a `KumikoScrollPosition` (`Nearest`, the default, `Start`, `Center` or `End`), respects the header, summaries, frozen rows and sticky group headers, clamps to the scrollable range, and returns false when the target does not exist. `ScrollToItem` expands collapsed groups on the way unless you pass `expandGroups: false`.

```csharp
kumiko.ScrollToRow(500, KumikoScrollPosition.Center);
kumiko.ScrollToItem(employees[^1], KumikoScrollPosition.End);
kumiko.ScrollToColumn(2);

kumiko.Scrolled += (_, e) =>
{
    if (e.OffsetY + e.ViewportHeight >= e.ContentHeight - 200)
        Console.WriteLine("Near the end: load more rows");
};
```

`VerticalOffset` and `HorizontalOffset` are two-way properties that follow every scroll and scroll the grid when set. Scrolling before the grid has its first layout is applied once it has a size. With `RowHeightMode="Auto"`, a scroll to a row that was never drawn is refined on the next frame, once the rows around it are measured (one more `Scrolled`).

### Pull to refresh

With `IsPullToRefreshEnabled`, a finger or a pen pulled down from the top of the rows draws a refresh indicator that slides out from under the header (and the grouping panel); the rows stay where they are. Released past the threshold (64 px of indicator travel; it follows the finger at half its speed), the grid sets `IsRefreshing` to true, raises `Refreshing` and executes `RefreshCommand` with `RefreshCommandParameter`. The indicator then holds below the header with a spinner until the app sets `IsRefreshing` back to false, and slides away. Released short of the threshold it slides back and nothing happens. Crossing the threshold asks for a haptic tick (with `EnableHaptics`).

```xml
<kumiko:KumikoDataGrid IsPullToRefreshEnabled="True"
                       IsRefreshing="{Binding IsLoading, Mode=TwoWay}"
                       RefreshCommand="{Binding ReloadCommand}" />
```

`IsRefreshing` is two-way (on Uno, bind it with `Mode=TwoWay`): the command reloads the data and then sets its bound property to false, on the UI thread. Only a pan that starts with the grid scrolled to the top and moves mostly down pulls. A pan that starts lower and reaches the top, a fling, the wheel, a trackpad and a mouse drag scroll as before; sideways pans, column and row drags and an open editor keep their gestures. While refreshing, input stays enabled and another pull is ignored. With incremental loading, call `ResetLoadMore()` after reloading so the next batches load afresh. Wrap the grid in neither a `RefreshView` nor a `RefreshContainer`: the grid scrolls itself, so they cannot tell when it is at the top.

Screen reader users cannot pull, and neither can mouse users: offer the refresh another way too (a button, a menu item, a key). Setting `IsRefreshing` in code shows the same indicator without raising `Refreshing` or executing the command, and the grid announces "Refreshing" and "Updated" (`KumikoStrings.AnnounceRefreshing` and `AnnounceRefreshed`) however the refresh started:

```csharp
// A refresh button: the same indicator, no gesture
kumiko.IsRefreshing = true;   // shows the indicator and announces "Refreshing"
await Task.Delay(1000);       // reload the data here
kumiko.ResetLoadMore();       // with incremental loading: load on demand afresh
kumiko.IsRefreshing = false;  // the indicator slides away and the grid announces "Updated"
```

The arrow and the spinner use `KumikoStyle.RefreshIndicatorColor` (the theme's `AccentColor` when null) on a disc of `RefreshIndicatorBackgroundColor`. With animations off (`KumikoStyle.EnableAnimations`, or the platform's reduced-motion setting) the indicator moves at once and the spinner stands still, and the grid requests no frames for it. The threshold is `InputController.PullToRefreshThreshold`; the timings are in [docs/INTERACTION.md](docs/INTERACTION.md).

---

## Incremental Loading

A grid bound to a large remote list can load rows on demand: when the user scrolls near the end of the loaded rows, the
grid asks for the next batch, draws a loading row after the last row while it waits, and appends the batch without
moving the rows on screen. A failed batch shows its error with a **Retry** button instead of trying again on every
scroll. One batch runs at a time, and replacing or resetting the items cancels it.

The easiest source is `KumikoIncrementalCollection<T>`, an `ObservableCollection<T>` that fetches pages with a
function you give it and appends each page with one notification:

```csharp
var http = new HttpClient { BaseAddress = new Uri("https://example.com/") };

kumiko.ItemsSource = new KumikoIncrementalCollection<Employee>(FetchPageAsync);

// Loads up to `count` employees after the first `start`. Returning fewer than `count` ends the data.
async Task<IReadOnlyList<Employee>> FetchPageAsync(int start, int count, CancellationToken cancellationToken)
{
    using var stream = await http.GetStreamAsync($"api/employees?skip={start}&take={count}", cancellationToken);
    return await System.Text.Json.JsonSerializer.DeserializeAsync<List<Employee>>(stream, cancellationToken: cancellationToken)
        ?? new List<Employee>();
}
```

Any collection can load more by implementing `IKumikoIncrementalSource` (`HasMoreItems` and
`LoadMoreItemsAsync(count, cancellationToken)`), or a separate object can do it through the `IncrementalSource`
property. `LoadMoreItemsAsync` is called on the UI thread and must append to the bound collection on the UI thread:
await your I/O without `ConfigureAwait(false)`, then add the items. Appending them with one multi-item `Add`
notification (as `KumikoIncrementalCollection<T>.AddRange` does) costs the grid one view change. Raise
`PropertyChanged` for `HasMoreItems` when more items become available after the end, and the grid loads again.

```csharp
public sealed class OrderLoader(ObservableCollection<Employee> items) : IKumikoIncrementalSource
{
    public bool HasMoreItems { get; private set; } = true;

    public async Task<int> LoadMoreItemsAsync(int count, CancellationToken cancellationToken)
    {
        await Task.Delay(500, cancellationToken); // the request
        for (int i = 0; i < count; i++) items.Add(new Employee { Id = items.Count });
        HasMoreItems = items.Count < 1_000;
        return count;
    }
}
```

### With a view model command

Without an incremental source the grid adapts `LoadMoreCommand`, like a `RefreshView`: its `CanExecute` says whether
more rows exist, the grid sets `IsLoadingMore` to true and executes it, and the view model appends the rows, then
sets `IsLoadingMore` back to false, or sets `LoadMoreErrorText` when the request failed. Bind both two-way.

```xml
<kumiko:KumikoDataGrid ItemsSource="{Binding Orders}"
                       LoadMoreCommand="{Binding LoadMoreCommand}"
                       IsLoadingMore="{Binding IsLoadingMore, Mode=TwoWay}"
                       LoadMoreErrorText="{Binding LoadMoreError, Mode=TwoWay}"
                       LoadMoreMode="Automatic"
                       LoadMoreThreshold="10"
                       LoadMoreBatchSize="50" />
```

On Uno, an `ItemsSource` that implements WinUI's `ISupportIncrementalLoading` (such as the Windows Community
Toolkit's `IncrementalLoadingCollection`) is used as well: `LoadMoreBatchSize` is passed as the page count, and a
canceled batch cancels its `IAsyncOperation`. WinUI's `DataFetchSize` maps to `LoadMoreBatchSize`, and its
`IncrementalLoadingThreshold` (viewports) to `LoadMoreThreshold` (rows: about that many viewports times the rows on
screen). When several sources are present, the first wins: `IncrementalSource`, an `ItemsSource` that implements
`IKumikoIncrementalSource`, an `ISupportIncrementalLoading` `ItemsSource` (Uno), then `LoadMoreCommand`.

### Properties, events and methods

| Member | Default | Meaning |
|---|---|---|
| `IncrementalSource` | null | The object that loads more items, taking precedence over the items and the command |
| `LoadMoreCommand`, `LoadMoreCommandParameter` | null | The view model command and its parameter (above) |
| `LoadMoreMode` | `Automatic` | `Automatic` loads near the end; `Manual` draws a **Load more** row after the last row that loads when tapped; `None` loads only from code |
| `LoadMoreThreshold` | -1 | Rows left after the last row on screen when the next batch is requested; 0 when the last row comes into view, -1 one viewport ahead. Unlike `CollectionView.RemainingItemsThreshold`, -1 does not turn loading off: use `LoadMoreMode="None"` |
| `LoadMoreBatchSize` | 0 | Items asked for per batch; 0 asks for twice the rows on screen, at least 20 |
| `IsLoadingMore` | false | Two-way: whether a batch is loading |
| `LoadMoreErrorText` | null | Two-way: the error row's message; null shows `KumikoStrings.LoadMoreFailed` |
| `LoadMoreState` | `Idle` | Read-only: `Idle`, `Loading`, `Failed` or `Completed` (no more items) |
| `LoadMoreRequested` | | Before a batch: its `Count`, `Trigger` (`NearEnd`, `Keyboard`, `Tap`, `Programmatic`) and `CancellationToken` |
| `LoadMoreCompleted` | | After a batch: `ItemsLoaded`, `RowsAdded`, `State`, `Error`; a handler can set `ErrorText` for a failed batch |
| `LoadMoreAsync(cancellationToken)` | | Loads the next batch now in any mode (or retries); joins a batch already loading |
| `ResetLoadMore()` | | Cancels a batch, clears a failure or the end of the data, and evaluates again |

```csharp
kumiko.LoadMoreCompleted += (_, e) =>
{
    if (e.Error is HttpRequestException) e.ErrorText = "No connection. Check your network and tap Retry.";
};
```

The same state machine is `kumiko.DataSource.IncrementalLoading` (a `KumikoIncrementalLoader`) for code that works
with a `KumikoSource` directly.

### The load-more row

The row after the last row shows three animated dots and "Loading more..." while a batch loads (static when the
platform asks for reduced motion), **Load more** in Manual mode, and the error with a **Retry** button after a failure.
It is not a row of the data: it is never selected and is not counted in the rows. A tap anywhere on a Load more or
error row loads or retries; with the keyboard, Down, Page Down or Ctrl+End on the last row does the same. The grid
announces a batch the user started at once, an automatic batch still loading after a second, the rows each batch
added, the end of the data and a failure (see [Accessibility](#accessibility)). Its look comes from `KumikoStyle`
(`LoadMoreRowHeight`, `LoadMoreRowBackgroundColor`, `LoadMoreTextColor`, `LoadMoreFont`, `LoadMoreIndicatorColor`,
`LoadMoreErrorTextColor`; unset ones follow the row height, background, cell text, cell font and accent color), its
texts from `KumikoStrings` (`LoadMoreLoading`, `LoadMoreButton`, `LoadMoreFailed`, `LoadMoreRetry` and the
`AnnounceLoadMore*` strings).

### Sorting, filtering and totals

Client-side sorting, filtering, grouping and summaries apply to the rows loaded so far: a new batch is sorted among
them, and totals count only loaded rows. A filter that hides a whole batch stops automatic loading until the user
scrolls down or changes the filter, so a filter that matches nothing does not download everything. When a sort or
filter must apply to the whole remote data, re-query: handle `DataSource.SortColumnsChanging` or `FilterChanging`
(set `Cancel` to keep the grid from sorting the loaded rows), then replace `ItemsSource`, clear the collection, or
call `ResetLoadMore()` after changing the query in place.

```csharp
kumiko.DataSource.SortColumnsChanging += (_, e) =>
{
    e.Cancel = true; // the server sorts
    kumiko.ItemsSource = new KumikoIncrementalCollection<Employee>((start, count, ct) =>
        Task.FromResult<IReadOnlyList<Employee>>(new List<Employee>())); // a new query for the new order
};
```

To scroll to an item that may not be loaded yet, load until it appears:

```csharp
var target = employees[^1];
while (kumiko.DataSource.IndexOfItem(target) < 0 && kumiko.LoadMoreState != KumikoLoadMoreState.Completed)
    if (await kumiko.LoadMoreAsync() == 0) break;
kumiko.ScrollToItem(target, KumikoScrollPosition.Center);
```

---

## Remote Data

When the data lives on a server (a REST API, OData, SQL behind a service), set `RemoteSource` instead of
`ItemsSource`. The grid then sends a request whenever its sort, filters, grouping or row window change, and shows the
rows the server returns. The server sorts, filters, groups and totals the whole query; the grid holds only the rows it
asked for.

`KumikoRemoteSource` turns a lambda into a source. Each `KumikoRemoteRequest` carries the `Query` (`Sorts`,
`Filters`, `FilterExpression`, `SearchText`, `Groups`), the window (`Skip`, `Take`) and what to return:

```csharp
var http = new HttpClient { BaseAddress = new Uri("https://example.com/") };

kumiko.RemoteSource = new KumikoRemoteSource(
    KumikoRemoteCapabilities.Sort | KumikoRemoteCapabilities.Filter | KumikoRemoteCapabilities.TotalCount,
    async (request, cancellationToken) =>
    {
        // Map the grid's query to the API's own: sort keys name columns, GetPropertyName gives their property.
        string orderBy = string.Join(",", request.Query.Sorts.Select(s =>
            request.Query.GetPropertyName(s.ColumnKey) + (s.Direction == KumikoSortDirection.Descending ? " desc" : "")));
        string? department = request.Query.FindFilter("Department")?.SelectedValues?.FirstOrDefault();

        string url = $"api/employees?skip={request.Skip}&take={request.Take}&orderBy={Uri.EscapeDataString(orderBy)}" +
                     (department == null ? "" : $"&department={Uri.EscapeDataString(department)}");
        using var stream = await http.GetStreamAsync(url, cancellationToken);
        var page = await System.Text.Json.JsonSerializer.DeserializeAsync<EmployeePage>(stream, cancellationToken: cancellationToken);
        return new KumikoRemoteResult { Items = page?.Items ?? new List<Employee>(), TotalCount = page?.Total };
    });

record EmployeePage(List<Employee> Items, int Total);
```

How it behaves:

- **One request per change.** A sort, a filter or a grouping change sends one request; changes made in one
  `BeginUpdate` batch, or in one turn of the UI thread, send one between them. A newer request cancels the older one
  through its token, and a result that arrives late is ignored. Results are applied on the UI thread.
- **Failures keep the rows.** A failed request leaves the rows on screen, sets `RemoteState` to `Failed` and raises
  `RemoteQueryFailed`; `ReloadRemoteAsync()` sends the query again (a retry, or after the data changed on the server).
- **The window.** `RemoteWindowSize` (default 200) is how many rows a request asks for. `DataSource.Remote.SetWindow(start, size)`
  moves it; a query change goes back to the first row. `DataSource.Remote.TotalCount` is the
  server's row count. For pages with a pager, set `PageSize` ([Paging](#paging)), which replaces the window.
- **What runs where.** `Capabilities` says what the server does. The parts it does not do are done by the grid over the
  rows it received: a source with no capability still shows sorted, filtered and grouped rows, of the window only.
  With `Filter`, a filter predicate (`DataSource.SetFilter`) cannot be sent, so setting one throws; with `Group`, so
  does a group description with a `KeySelector`. A [filter expression](#filter-expressions-across-columns) and a search that hides rows
  (`SearchFiltersRows`) are never applied to the loaded window: with the `FilterExpression` and `Search` capabilities
  they are sent as `Query.FilterExpression` and `Query.SearchText` and a change reloads. Without them setting an
  expression throws, and the search only marks matches in the loaded rows. `SearchMatchCount` is -1 while the server has
  rows that are not loaded. Column filters travel as the grid's own `FilterDescription` objects:
  map their `Column.PropertyName`, `SelectedValues` and conditions to the server's query.
- **Items.** While `RemoteSource` is set the `ItemsSource` is kept aside and comes back when it is cleared. Incremental
  loading is off meanwhile. Selection and the current cell follow items, so they survive a reload only when the server
  returns the same instances. Editing writes to the item and requests nothing.
- **Every request is a query.** For an app that loads its own data, `DataSource.QueryChanged` (with `GetQuery()`) is
  the same hook without a remote source: raised once after a sort, filter, filter expression, filtering search or
  grouping change.

### Server totals and groups

With `Summaries` the server computes the table summaries over the whole query: each request lists the
`SummaryColumnDescription`s it wants in `Summaries`, and the result returns their values keyed by
`KumikoRemoteResult.SummaryKey(propertyName, type)` (`"Total:Sum"`). With `Group` the server groups as well: a
request whose `ReturnsGroups` is true returns `Groups`, one `KumikoRemoteGroup(key, count)` with its `Summaries` per group, and
the grid draws them as group headers with the server's counts, captions and group summaries. A group's rows (or its
child groups) are requested only when it is expanded, with its keys in `GroupPath`; collapsed groups load nothing, so
call `DataSource.CollapseAllGroups()` before grouping a large table.

```csharp
kumiko.RemoteSource = new KumikoRemoteSource(
    KumikoRemoteCapabilities.Sort | KumikoRemoteCapabilities.Group | KumikoRemoteCapabilities.Summaries,
    (request, cancellationToken) =>
    {
        IEnumerable<Employee> rows = employees; // stands in for the server's table
        for (int level = 0; level < request.GroupLevel; level++)
        {
            object? key = request.GroupPath![level];
            rows = rows.Where(e => Equals(e.Department, key)); // one group level: Department
        }
        var matched = rows.ToList();
        if (request.ReturnsGroups)
        {
            return Task.FromResult(new KumikoRemoteResult
            {
                Groups = matched.GroupBy(e => e.Department).Select(g => new KumikoRemoteGroup(g.Key, g.Count())
                {
                    Summaries = new Dictionary<string, object?> { [KumikoRemoteResult.SummaryKey("Salary", SummaryType.Sum)] = g.Sum(e => e.Salary) },
                }).ToList(),
            });
        }
        return Task.FromResult(new KumikoRemoteResult { Items = matched.Skip(request.Skip).Take(request.Take).ToList() });
    });
```

A filter's value list shows the values of the loaded rows; a source that also implements
`IKumikoDistinctValuesSource` (or a `KumikoRemoteSource` given a distinct-values delegate) can list every value on the
server: the filter popup asks for it, and `DataSource.Remote.GetDistinctValuesAsync(column)` returns it. It answers with a
`KumikoDistinctValuesResult`: the raw `Values`, each with its own `Text` or shown in the column's format
(`KumikoDistinctValuesResult.FromValues(values)`), and `IsTruncated` when it stopped at a limit, which the popup says
below its list (`KumikoStrings.FilterValuesTruncated`). The grid announces "Loading rows.", the row count and
failures to screen readers (`KumikoStrings.AnnounceRemoteLoading`, `AnnounceRemoteLoaded`, `RemoteLoadFailed`,
`AnnounceRemoteLoadFailed`). To scroll through a very large table with rows on demand, use the same source as a
[virtual source](#data-virtualization).

| Member | Default | Meaning |
|---|---|---|
| `RemoteSource` | null | The server that runs the query (`IKumikoRemoteSource`) |
| `RemoteWindowSize` | 200 | Rows per request, at the top level and per expanded server group |
| `RemoteState` | `Idle` | Read-only: `Idle`, `Loading` or `Failed` |
| `RemoteQueryFailed` | | A request failed: its `Request` and `Error`; a handler can set `ErrorText` |
| `ReloadRemoteAsync(cancellationToken)` | | Sends the current query again; the token ends the wait and cancels the request |

The same is `kumiko.DataSource.Remote` (a `KumikoRemoteView`) for code that works with a `KumikoSource` directly.

---

## Tree Grid (experimental)

`KumikoTreeGrid` shows items that have parents and children, one row per visible node. It is a control of its own on both hosts, built on the same engine as the data grid: columns, sorting, filtering, search, selection, editing, themes and frozen columns work the same way.

```xml
<kumiko:KumikoTreeGrid ItemsSource="{Binding Folders}" ChildrenPath="Children" IsExpandedByDefault="True">
    <kumiko:KumikoTreeGrid.Columns>
        <core:KumikoColumn Header="Name" PropertyName="Name" Width="240" />
        <core:KumikoColumn Header="Size" PropertyName="Size" ColumnType="Numeric" TextAlignment="Right" />
    </kumiko:KumikoTreeGrid.Columns>
</kumiko:KumikoTreeGrid>
```

Say how items are related in one of three ways:

| Data | Set |
|---|---|
| Each item has a collection of children; `ItemsSource` holds the roots | `ChildrenPath` |
| A flat list in which each item names its parent | `IdPath` and `ParentIdPath`, and `RootParentId` when roots have a parent id other than null, such as `0` |
| Anything else (delegates, an id comparer) | `HierarchyBinding`, a `KumikoHierarchyBinding` made in code; it wins over the paths |

A flat list of people who each name a manager, with 0 for nobody:

```xml
<kumiko:KumikoTreeGrid ItemsSource="{Binding Employees}" IdPath="Id" ParentIdPath="ManagerId" RootParentId="0" IsExpandedByDefault="True">
    <kumiko:KumikoTreeGrid.Columns>
        <core:KumikoColumn Header="Name" PropertyName="Name" Width="240" />
        <core:KumikoColumn Header="Title" PropertyName="Title" Width="160" />
    </kumiko:KumikoTreeGrid.Columns>
</kumiko:KumikoTreeGrid>
```

The Tree Grid page of both [sample apps](samples/README.md) shows the two shapes, with live changes and a tree of 100,100 items.

Paths are read through the [accessors](#native-aot-and-trimming) generated for a type marked `[KumikoGridItem]`, so they work under Native AOT and full trimming. Changes of observable collections at any level, of a replaced child collection and of a parent id update the rows; they must happen on the UI thread. An item whose parent is missing becomes a root.

### Expander column

The first visible column shows the levels: indentation, a chevron on rows that have children, then the cell. A tap on the chevron expands or collapses the row; a tap elsewhere selects it.

| Property | Default | |
|---|---|---|
| `ExpanderColumn` | `null`: the first visible column | Another column of `Columns` |
| `IndentWidth` | `NaN`: `GridStyle.GroupIndentWidth` (24) | Indentation per level |
| `MaxIndentLevel` | 10 | Deeper rows are not indented further |

The chevrons are the `GroupExpanded` and `GroupCollapsed` icons of the [icon provider](#icons), `GroupChevronSize` large.

### Expanding and collapsing

`Expand(item)`, `Collapse(item)`, `ExpandAll()`, `CollapseAll()` and `IsExpanded(item)` work by item. `ExpandToItem(item)` expands the item's ancestors and scrolls to it. They return whether the node has the state asked for.

`NodeExpanding` and `NodeCollapsing` come before a change and can cancel it; `NodeExpanded` and `NodeCollapsed` come after it. `NodeExpanding` is also the place to load children on demand into the node's collection, as long as the node already has a child, which is what shows its chevron. `ExpandAll` and `CollapseAll` raise none of them. Collapsing commits an open edit first; when the value is refused, the node stays expanded.

### Sorting and filtering a tree

A sort, by one column or several, orders the children of each parent; rows never leave their parent. A filter (a column's, an expression, `SearchFiltersRows`) keeps a row that matches and the parents that lead to it; a parent that does not match itself is drawn in muted italics. Summaries count the matches only. With `ExpandToMatches="True"` a filter also expands the way to its matches, and the expansion from before comes back when the filter is cleared. Large trees sort and filter on a worker, like the data grid (`BackgroundRebuildThreshold`).

The keys are the data grid's, with Left and Right for the levels: see [Keyboard](#keyboard).

### Saving the expansion of a tree

`GetLayoutState`, `ApplyLayoutState` and `LayoutStateKey` work as on the data grid ([Saved layouts](#saving-and-restoring-automatically)). The part `GroupExpansion` holds which nodes are expanded, by the name `ItemKeySelector` gives each item, in the layout's `DefaultGroupExpanded` and `ExpandedGroups`; without a selector it is left out. Give the tree its own `LayoutStateKey`: a flat grid's layout sets the same two properties, so it would expand or collapse the whole tree. Bind the items before the layout is applied: a key that no bound item has is dropped. For a tree grid named `tree`:

```csharp
tree.LayoutStateOptions = new KumikoLayoutCaptureOptions
{
    Parts = KumikoLayoutParts.Default | KumikoLayoutParts.GroupExpansion,
    ItemKeySelector = item => ((Employee)item).Id.ToString()
};
tree.LayoutStateKey = "Folders";
```

A tree is never grouped: it has no grouping properties, and adding a group to its `DataSource` throws an `InvalidOperationException`. To group the roots, make the group the root level of the data. Rows are not dragged, deleted or loaded from a remote source through the control; change the collections instead.

The filter row and filter panel, column bands, header wrapping, column freezing, cell selection, paste and clear, read-only cells, row edits, undo, row heights and details, tooltips, skeleton rows and zoom have the same properties and events as on `KumikoDataGrid`. The new-item row, pinned items, row dragging, paging, and virtual, remote and incremental sources are not available for a hierarchy: the control has no properties for them, and paging or a virtual source set on its `DataSource` is refused with an exception.

The API is experimental and can change in a minor release. Using it reports `KUMIKOEXP002` until the project suppresses it, and in an Uno app that uses it in XAML also `KUMIKOEXP001`, from the binding code Uno generates for `HierarchyBinding`; see [Experimental API](docs/VERSIONING.md#experimental-api).

## Paging

Set `PageSize` to show the rows one page at a time, with a pager drawn below them. It works on local items and on a
server's:

```csharp
kumiko.PageSize = 50;
```

- **Local items.** The filter and the sort run over every item, then the grid keeps one page of the result. Grouping
  groups the rows of the page, and a group header counts those rows.
- **A server.** With a [`RemoteSource`](#remote-data) the grid asks for one page per request (`Skip` and `Take` are the
  page's). While it loads, the old page stays on screen, dimmed under a thin moving bar, and `IsPageLoading` is true; a
  newer page cancels the older request. When a page fails the rows stay, `PageLoadFailed` is raised, and the pager shows
  the message with a Retry button. A source that cannot tell a total (`TotalCount`) gets first, previous and next only.
  The source's own grouping is not used while paging: the page is grouped locally. The filter popup lists the values of
  the loaded page and says so, unless the source can list every value (`IKumikoDistinctValuesSource`).

The pager shows the first, previous, next and last page, the page numbers around the current one, a page-size menu
(`PageSizeOptions`) and the rows on screen ("51-100 of 1,234"). Below 480 pixels it shows "Page 3 of 25" in place of the
numbers. From the keyboard, Ctrl+Page Down and Ctrl+Page Up change the page, Alt+Home and Alt+End go to the first and the
last, and Tab from the last cell moves to the pager, where the arrow keys pick a button and Enter presses it. A screen
reader hears the new page and its rows.

A sort or a filter goes back to the first page (`DataSource.Paging.ResetPageOnQueryChange`), and a new page size keeps
the first row on screen. Another page starts at its top, with the current cell on its first row. A page change commits an
open edit first; a value that is refused keeps the page, as does a `PageChanging` handler that sets `Cancel`. The
selection follows items, so rows selected on one page are no longer selected after moving to another.

For a pager of your own, hide the drawn one and bind to the properties:

```csharp
kumiko.PagerPosition = KumikoPagerPosition.None;
kumiko.PageChanged += (_, e) =>
    Console.WriteLine($"Page {e.PageIndex + 1} of {e.PageCount}, {e.RowsOnPage} rows");

kumiko.NextPage();
kumiko.GoToPage(4);
```

| Member | Default | Meaning |
|---|---|---|
| `PageSize` | 0 | Items per page; 0 turns paging off. Two-way: the page-size menu sets it |
| `PageIndex` | 0 | The page shown, from 0. Two-way; an index set before the items arrive is kept for them |
| `PageCount`, `TotalItemCount` | 0 | Read-only; -1 while a server has not told its total |
| `IsPageLoading` | false | Read-only: a server page is being loaded |
| `PageSizeOptions` | 10, 25, 50, 100 | The sizes in the pager's menu; fewer than two hide it |
| `PagerPosition` | `Bottom` | `Bottom` or `None` |
| `PageChanging`, `PageChanged`, `PageLoadFailed`, `PageChangedCommand` | | Before and after a page change, and a failed server page |
| `GoToPage(index)`, `NextPage()`, `PreviousPage()` | | Change the page; return whether it changes |

`KumikoStyle.PagerHeight` (40), `PagerBackgroundColor`, `PagerTextColor`, `PagerAccentColor`, `PagerErrorTextColor` and
`PagerFont` style it; the colors follow the theme when not set.

What else changes while paging is on:

- **Summaries.** Table summaries cover every page. A row with `Scope = KumikoSummaryScope.Page` covers the page shown.
- **Loading more.** Paging and [incremental loading](#incremental-loading) are exclusive: the grid's load-more sources are
  inactive while `PageSize` is above 0. On a `KumikoSource` of your own, setting both `Paging.PageSize` and
  `IncrementalSource` throws.
- **Export** writes every page of local items; with a server, the loaded page.
- **Search** finds and highlights matches on the page shown.
- **Dragging rows** to reorder them is off, and `ReorderRow` returns `NotSupportedPaged`.

In Core it is all `KumikoSource.Paging` (a `KumikoPager`), and `DrawnPager` draws the bar over one, so a custom control
can show it anywhere.

---

## Data Virtualization

A table with millions of rows behind an API can be scrolled like a local list. Set `VirtualSource` and the grid asks for
the number of rows, so the scroll extent is right at once, and then only for the rows on and next to the screen. Rows that
are still to come show a placeholder bar per cell.

<!-- snippet: shared -->
```csharp
public sealed class EmployeeTable : IKumikoVirtualSource
{
    public Task<int> GetCountAsync(KumikoQuery query, CancellationToken cancellationToken) =>
        Task.FromResult(2_000_000); // ask the server, with query.Filters

    public Task<IReadOnlyList<object>> GetRangeAsync(
        int start, int count, KumikoQuery query, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<object>>( // ask the server, with query.Sorts and query.Filters
            Enumerable.Range(start, count).Select(i => (object)new Employee { Name = $"Employee {i}" }).ToList());
}
```

```csharp
kumiko.VirtualSource = new EmployeeTable();
kumiko.RangeLoadFailed += (_, e) => Console.WriteLine($"Rows {e.Start} to {e.Start + e.Count - 1}: {e.Error.Message}");

kumiko.ScrollToRow(1_499_999);   // requests the rows there, nothing in between
kumiko.InvalidateRange(0, 100);  // these rows changed, or failed: load them again
```

A server written for [`RemoteSource`](#remote-data) works too, when it can tell its `TotalCount`:
`kumiko.VirtualSource = new KumikoRemoteVirtualSource(server)`. The count, the server's table summaries and the first rows
then come with one request.

- **Requests** are for whole pages of `VirtualPageSize` rows. They wait until the scroll rests for `VirtualScrollDebounce`,
  so a fling asks only for where it ends, and a request whose rows have left the screen is canceled. Moving on to the next
  page asks for the one after it as well (`VirtualPrefetchPages`).
- **Memory** holds `VirtualMaxCachedPages` pages; the ones not shown for the longest time are dropped and requested again
  when they come back.
- **Sorting and filtering** are sent with the query, which drops the rows, the selection and the current cell and reads the
  count again. Grouping is off. A filter predicate cannot be sent, so
  setting one throws; a filter expression or a search that hides rows is sent only through a `KumikoRemoteVirtualSource`
  whose server has the `FilterExpression` or `Search` capability.
- **Failures** raise `RangeLoadFailed` and are announced. The rows keep their placeholders until `InvalidateRange` or until
  the user scrolls back to them. A `Count` of 0 means that the row count could not be read; `DataSource.Refresh()` asks for
  it again.
- **Rows that are not loaded** can hold the current cell, so the keyboard moves through them, but they cannot be selected
  or edited, and a tap on one raises no row event. A screen reader hears "Loading", then the value once it is there.
  `DataSource.IsRowLoaded(row)` tells; `DataSource.GetItem(row)` returns `KumikoSource.PlaceholderItem` for them. Ctrl+A
  selects the loaded rows, and a selected row stays selected when it is dropped and loaded again.
- **Over the loaded rows only**: export, printing and copying, and the values the filter popup lists (it says so), unless
  the source also implements `IKumikoDistinctValuesSource`. Search does not look into a virtual source. Table summaries
  come from a `KumikoRemoteVirtualSource` with the `Summaries` capability and are blank otherwise.
- **Row heights** are all `RowHeight`; automatic heights would need every row.
- **One way to load at a time.** While a virtual source is set, setting `PageSize`, `IncrementalSource` or `RemoteSource`
  throws `InvalidOperationException`, and the other way around. `ItemsSource` is kept aside and comes back when
  `VirtualSource` is cleared.
- **Edits.** A row with an open editor, row edit or edit form keeps its item until the edit ends: it is not dropped when it is
  scrolled far away, and a reload of its rows waits until `CellValueChanged` and `RowEditEnded` were handled. Save in
  those handlers; one that saves in the background calls `InvalidateRange` when it is done. A sort, a filter or anything
  else that takes the row away commits the edit first, or cancels it when its value is refused. A form is saved, or
  canceled when nothing was changed; one with a refused field stays open with what was typed and says that it can no
  longer be saved (`KumikoStrings.EditFormRowGone`).

| Member | Default | Meaning |
|---|---|---|
| `VirtualSource` | null | The table (`IKumikoVirtualSource`) |
| `VirtualPageSize` | 100 | Rows per request |
| `VirtualMaxCachedPages` | 50 | Pages kept in memory |
| `VirtualPrefetchPages` | 1 | Pages loaded ahead in the direction of the scroll |
| `VirtualScrollDebounce` | 80 ms | How long the scroll rests before rows are requested |
| `RangeLoadFailed` | | A range could not be loaded: `Start`, `Count`, `Error`; a handler can set `ErrorText` |
| `InvalidateRange(start, count)` | | Loads rows again |

`KumikoStyle.PlaceholderRowColor` colors the placeholder bars; with `ShowSkeletonRows` they are pulsing [skeleton rows](#skeleton-rows). Scroll positions are `float` pixels: beyond about 16 million
pixels (some 450,000 rows of the default height) the content moves in steps of 2 to 8 pixels instead of 1.

In Core it is `KumikoSource.VirtualSource`, `Virtualization` (the options), `IsRowLoaded`, `InvalidateRange` and
`RangeLoadFailed`.

---

## Empty View

While the view has no rows, the grid draws a message centered in the data area (below the header, the grouping panel and the top summaries, above a pinned footer, across the full viewport width), so users can tell an empty collection from a filter that hides everything. The header stays drawn and interactive, so the filter icon can still clear a filter. The text depends on why there are no rows:

| Situation | Text (`KumikoStrings`) |
|---|---|
| The bound collection has no items | `EmptyViewNoItems`: "No items to show" |
| The collection has items, and a column filter, `SetFilter` or a row-filtering search (`SearchFiltersRows`) hides every one | `EmptyViewNoMatches`: "No rows match the current filters" |

```csharp
// Replace both texts with one of your own
kumiko.EmptyViewText = "Nothing here yet";

// Or localize the two strings like the rest of the grid's texts
kumiko.DataSource.Strings = KumikoStrings.Default with
{
    EmptyViewNoItems = "Keine Einträge",
    EmptyViewNoMatches = "Keine Zeile passt zu den Filtern",
};

// Turn the empty view off; null goes back to the style's value
kumiko.ShowEmptyView = false;
```

`ShowEmptyView` defaults to on, so a grid that had no rows in 1.0 now shows the message; set it to `false` to keep the blank area. Like the other style settings it survives a `Theme` or `GridStyle` change. The text's look comes from `KumikoStyle` (`EmptyViewTextColor`, a muted color in each built-in theme, and `EmptyViewFont`, which defaults to `CellFont`). `KumikoSource.ItemCount` (the non-null items of the bound collection, whatever the filters hide) and `IsFiltered` (a column filter, a predicate or a row-filtering search is active) let an app make the same distinction.

The message is not drawn while a load-more row occupies the data area (the first batch of [incremental loading](#incremental-loading) is loading, or a "Load more" button or an error shows), nor while a background rebuild that started from a view with rows is still pending, so the message does not flash, nor while the grid is [busy](#busy-indicator). A tap on the area still clears the selection, as a tap on any empty area does.

To draw something else, implement `IKumikoEmptyViewRenderer` and set `EmptyViewRenderer`. It gets the data area, why there are no rows and the text the built-in view would draw. As with a cell renderer, `Render` runs on every frame while the view is empty: create paints once and reuse them.

```csharp
kumiko.EmptyViewRenderer = new IllustratedEmptyView();

public sealed class IllustratedEmptyView : IKumikoEmptyViewRenderer
{
    private readonly KumikoPaint _text = new() { IsAntiAlias = true };

    public void Render(IDrawingContext ctx, in KumikoEmptyViewContext context)
    {
        _text.Color = context.Style.EmptyViewTextColor;
        _text.Font = new KumikoFont("Default", 16, bold: context.Kind == KumikoEmptyViewKind.NoMatches);
        ctx.DrawTextInRect(context.Text, context.Bounds, _text, KumikoTextAlignment.Center, KumikoVerticalAlignment.Center);
    }
}
```

Screen readers: while the view is empty, the grid's hint (unless `GridHint` is set) is the empty text instead of the row and column counts, and the text is announced once when a filter or a search change empties a view that had rows (`AnnounceChanges`). A renderer that draws other words returns them from `GetAccessibleText`.

---

## Performance

### What the grid does for you

- **Virtualized drawing.** Only visible rows and columns are drawn.
- **Allocation-free frames.** Once the visible data has been drawn, redrawing it allocates nothing in the managed render loop: paints are rebuilt only when the style changes (`KumikoStyle.Version`), each drawn cell's value and text are cached per row and column, and the built-in renderers reuse their paints. CI enforces this with `RenderAllocationTests`.
- **Native object reuse.** Each grid keeps one `SkiaResourceCache` of `SKPaint`, `SKFont` and `SKTypeface` objects for its lifetime, so steady-state frames create no native Skia objects.
- **Incremental collection changes.** Adding or removing one item of an `ObservableCollection` while no sort, filter or grouping is active updates the view without rebuilding it.
- **Live summaries.** When an item changes a property that only table summaries use, Sum, Average and Count follow the change without reading the other rows, and Min, Max and Custom are recomputed without re-sorting, re-filtering or regrouping. 100 such changes on 100,000 rows take a few milliseconds in total.

### What to do in your app

- **Keep custom renderers and style resolvers allocation-free.** They run for every visible cell on every frame; create paints, fonts and styles once and reuse them.
- **Batch changes.** Wrap several sort, filter or grouping changes, or a loop of collection changes under an active sort or grouping, in `using (DataSource.BeginUpdate()) { ... }` to rebuild once.
- **Know when a change rebuilds the view.** A sort, filter or grouping change rebuilds the whole view. From 10,000 rows up the rebuild runs on a worker and the UI thread only swaps the result in ([Threading](#threading)); below that it runs on the UI thread, and is short. Measure on your target devices with your own data.
- **Make collection and property changes on the UI thread.** The grid throws for a change raised on any other thread, unless `CrossThreadChanges` is `Marshal` ([Threading](#threading)).
- **Implement `INotifyPropertyChanged`** so the grid re-reads only the changed cells, or call `DataSource.Refresh()` after changing items that don't.
- **Use generated accessors** (`[KumikoGridItem]`) or column delegates for large data; see [Native AOT and Trimming](#native-aot-and-trimming).

### Measured numbers

Measured with BenchmarkDotNet (`bench/KumikoUI.Benchmarks`) on an Apple M4 Max, macOS 27.2, .NET 10.0.14, Release build, 2026-11-10 (sort, filter, grouping and live-update rows 2026-11-13). Frame figures are the managed render loop into a no-op drawing context, so they leave out SkiaSharp's own drawing time; the 100,000-row figures are one view rebuild, measured on the calling thread, except the live-update row. In a grid that rebuild runs on a worker (from 10,000 rows), so what the UI thread pays is the call, a copy of the item references and the swap, about 1 ms even for a sort of a million rows (`BackgroundRebuildTests`, `bench/README.md`).

| Operation | Time | Allocated |
|---|---:|---:|
| Render a 30 × 10 visible grid (steady state) | 2.9 µs | 0 B |
| Same, with sort, filter, grouping, summaries, a frozen column and the drag handle | 6.3 µs | 0 B |
| Render while scrolling (one new row per frame) | 3.7 µs | 501 B |
| Sort 100K rows (int / string / date column) | 24 / 57 / 173 ms | 3.4 / 1.1 / 3.4 MB |
| Filter 100K rows (text contains / numeric) | 2.2 / 1.4 ms | 1.3 KB / 2.3 MB |
| Group 100K rows by 1 / 2 levels, with summaries | 21 / 42 ms | 10.3 / 10.4 MB |
| Add or remove one item of an `ObservableCollection` of 100K rows | 128 µs | 432 B |
| 100 `PropertyChanged` of a summed property, 100K rows with a Sum summary | 24 µs | 100 KB |

These figures don't include drawing on a device, so this README makes no frame-rate claim. To see what a device does, turn on `ShowFrameStats` (off by default; the Large Data page of both samples has a switch): the grid draws its render time, frames per second and bytes allocated per frame in its top-right corner. The budgets each operation is held to and how to rerun the benchmarks are in [bench/README.md](bench/README.md).

### Custom hosts

To host the engine on your own SkiaSharp surface, keep one `SkiaResourceCache` per control and pass it to each frame's `SkiaDrawingContext`:

```csharp
using KumikoUI.SkiaSharp;
using SkiaSharp;

public sealed class MyGridSurface : IDisposable
{
    private readonly SkiaResourceCache _resources = new(); // one per control

    public void Paint(SKCanvas canvas, Action<IDrawingContext> draw)
    {
        using var ctx = _resources.CreateContext(canvas); // reused every frame; disposing ends the frame and keeps the cache
        draw(ctx);
    }

    public void Dispose() => _resources.Dispose();
}
```

The busy indicator is part of the renderer: set `KumikoRenderer.IsBusy` to draw it (the MAUI and Uno grids drive it from their `IsBusy` and from `KumikoSource.ViewUpdatePendingChanged`; a custom host does the same itself). While `KumikoRenderer.IsBusyIndicatorAnimating` is true after a frame, request another frame about every 33 ms; stop when it is false. [Skeleton rows](#skeleton-rows) work the same with `KumikoRenderer.IsSkeletonAnimating`, about every 100 ms.

```csharp
using KumikoUI.Core;
using KumikoUI.Core.Models;

public sealed class MyBusyHost
{
    private readonly KumikoRenderer _renderer = new();

    public void Follow(KumikoSource source)
    {
        // Show the indicator while a background rebuild is pending (add your own delay to avoid a flash)
        source.ViewUpdatePendingChanged += (_, _) => _renderer.IsBusy = source.IsViewUpdatePending;
    }

    // After each frame: ask for the next one only while the indicator moves
    public bool NeedsAnotherFrame => _renderer.IsBusyIndicatorAnimating;
}
```

---

## Live Data

The grid follows the standard .NET change notifications.

```csharp
var employees = new ObservableCollection<Employee>(initialList);
kumiko.ItemsSource = employees;

employees.Add(new Employee { Name = "Alice" }); // the grid updates
employees.RemoveAt(3);
```

Items added or removed honor the active sort, filters and grouping. Items may be of mixed runtime types (for example `Dog` and `Cat` in a `List<Animal>`): each column's property is resolved per item type, and an item without that property shows an empty cell. `null` entries never become rows.

Cell values update when the item implements `INotifyPropertyChanged`:

```csharp
using System.ComponentModel;

public class Employee : INotifyPropertyChanged
{
    private decimal _salary;

    public string Name { get; set; } = "";

    public decimal Salary
    {
        get => _salary;
        set { _salary = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Salary))); }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
```

A change to a property that a sort, column filter or grouping uses re-sorts, re-filters or regroups; a change to a property that only table summaries use updates the summaries in place (Sum, Average and Count in constant time); any other change only repaints that cell. With a `SetFilter` predicate set, every change re-filters, since the predicate may read any property. A `null` or empty property name means every property changed. Items that don't implement `INotifyPropertyChanged` show changes made outside the grid after `DataSource.Refresh()`; values written through the grid always show.

`PropertyName` accepts dotted paths:

```xml
<core:KumikoColumn Header="City" PropertyName="Address.City" Width="120" />
```

Only the row item is observed: for a sorted, filtered, grouped or summarized `Address.City` to update when the address changes, the item must raise `PropertyChanged` for `Address` (or with an empty name). A `null` value part-way along the path reads as an empty cell, and an edit to it is ignored.

A collection that raises `IBindingList.ListChanged` instead of `INotifyCollectionChanged`, such as `BindingList<T>` or a `DataView`, is observed through that event: added, deleted, changed and moved items and resets appear in the grid. When a collection raises both, the grid listens to `INotifyCollectionChanged` only, and a change that arrives both as `ListChanged` and as the item's own `PropertyChanged` is handled once.

### DataTable and DataView

`DataTable` data needs the `KumikoUI.Data` package (KumikoUI.Core does not reference `System.Data`). Register its accessor once at startup, bind a `DataView` (a `DataTable` is not a list) and take the columns from the table's schema or declare them with the column names as `PropertyName`:

```csharp
using System.Data;
using KumikoUI.Data;

KumikoDataTable.Use(); // once, at startup

var table = new DataTable("Orders");
table.Columns.Add("Customer", typeof(string));
table.Columns.Add("Qty", typeof(int));
table.Rows.Add("Alice", 3);

foreach (var column in KumikoDataTable.ColumnsFor(table))
    kumiko.Columns.Add(column);
kumiko.ItemsSource = table.DefaultView; // or new DataView(table) { Sort = "Qty DESC" }

table.Rows.Add("Bob", 1); // appears at once
```

Cells read, sort, filter, group, summarize and edit like properties. `DBNull` shows as an empty cell. An edit is converted to the column's `DataType` in the table's `Locale` (blank text stores `DBNull`) and committed to the row; when the table refuses it (a read-only column, a null where `AllowDBNull` is false, a unique or foreign-key constraint, text that does not convert) the row keeps its value and the table's message is the cell's error. Column errors set with `DataRow.SetColumnError` show as validation errors. `ColumnsFor` maps `Caption` to the header, the `DataType` to the column type and number format (`N0`, `N2`), a nullable `bool` to a three-state check box, `ReadOnly` and computed columns to read-only columns and `MappingType.Hidden` to a hidden column, and skips `byte[]` columns.

The selection and the current cell follow the `DataRowView` objects, which a `DataView` keeps while their rows stay in the table, also when its `Sort` or `RowFilter` changes; rows that leave the view leave the selection, and `Clear` followed by a reload starts a new selection. Row drag and drop and generated columns (`AutoGenerateColumns`) do not apply to a `DataView`. Under trimming and Native AOT the package publishes without warnings; `DataView.RowFilter` and computed columns are marked `RequiresUnreferencedCode` by `System.Data` itself.

### Threading

The grid's data source belongs to the UI thread: the thread that assigned `ItemsSource` (more precisely, that last called `DataSource.SetItems` or `Attach`). Add, remove and replace items, raise `PropertyChanged` and call `DataSource` methods on that thread. A change raised on any other thread, such as `employees.Add(...)` inside `Task.Run`, throws an `InvalidOperationException` to the code that made it, before the grid reads anything; the grid then re-reads the collection on the UI thread so it shows what the collection holds. Code that runs under the UI thread's `SynchronizationContext` (an `await` continuation that resumes there) counts as the UI thread.

Do the slow work in the background and post only the change to the UI thread, with `MainThread.BeginInvokeOnMainThread` (MAUI), `DispatcherQueue.TryEnqueue` (Uno), or the UI thread's `SynchronizationContext`:

```csharp
var ui = SynchronizationContext.Current!; // captured on the UI thread

_ = Task.Run(() =>
{
    var hire = new Employee { Name = "Dana" }; // background work
    ui.Post(_ => employees.Add(hire), null);   // the change itself, on the UI thread
});
```

For many changes at once, post one callback that makes them inside `using (kumiko.DataSource.BeginUpdate()) { ... }`, or build a new collection in the background and assign it to `ItemsSource` on the UI thread.

**Accepting changes from a background feed.** For data that arrives on background threads at a high rate (a socket, a message bus, a polling loop), set `CrossThreadChanges` to `Marshal` (on the grid, or `DataSource.CrossThreadChanges`). A collection change or `PropertyChanged` raised on another thread then no longer throws: the grid notes it and, at most once per `CrossThreadUpdateInterval` (100 ms by default), copies the items on the UI thread and rebuilds the view from the copy, so a burst of changes costs one rebuild. Between updates the grid draws, hit-tests and selects from its copy, never from the collection that is being changed.

```csharp
var feedLock = new object();
kumiko.CollectionSyncRoot = feedLock;                         // the lock your background code holds
kumiko.CrossThreadChanges = KumikoCrossThreadChanges.Marshal;
kumiko.ItemsSource = employees;

_ = Task.Run(async () =>
{
    using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(20));
    while (await timer.WaitForNextTickAsync())
    {
        var hire = new Employee { Name = "Dana" };            // background work
        lock (feedLock)
        {
            employees.Add(hire);                              // the change itself, on this thread
            if (employees.Count > 5_000) employees.RemoveAt(0);
        }
    }
});
```

What to know before using it:

- **Hold `CollectionSyncRoot` while you change the collection.** The grid takes the same lock while it copies the items, and while it removes or moves items itself (row deletion, row drag). `List<T>` and `ObservableCollection<T>` are not thread-safe: without the lock a copy taken during a change can miss or repeat items (the grid then copies again at the next update).
- **Values can be torn.** The grid reads item properties on the UI thread while your thread may be writing them. A value wider than a machine word, such as a `decimal`, a `DateTime` on a 32-bit device or a large struct, can be read half written. The grid cannot prevent this; set such properties before the item is added, or under your own lock that the getter takes too.
- **Every off-thread change is a full rebuild** (no incremental insert or removal), once per interval, in the background for large sources. Selection, the current cell and an open edit follow their items; there is no extra screen-reader announcement. Changes made on the UI thread are handled as before.
- An item added from another thread is observed for `PropertyChanged` from the next update on.
- The update is posted to the UI thread's `SynchronizationContext`, or to the grid's dispatcher when there is none. A `KumikoSource` without either (a headless test) applies pending changes on the next `DataSource.Refresh()`.
- The default, `Reject`, keeps the rule above: posting your own changes to the UI thread stays the simplest and most predictable model.

**Large sources rebuild in the background.** From `DataSource.BackgroundRebuildThreshold` items up (10,000 in the MAUI and Uno grids; a `KumikoSource` you create stays synchronous), sorting, filtering, grouping and summaries run on a worker. Requests made in one UI turn start one rebuild, and a newer one cancels a running one. The grid keeps drawing the current rows until the new view is swapped in on the UI thread (`ViewChanged`, then `ViewUpdated`); selection, the current cell and an open edit follow their items. `DataSource.IsViewUpdatePending` tells whether a rebuild is under way, and `await DataSource.WhenViewUpdatedAsync()` waits for the new order. While a rebuild runs, the worker reads item properties and calls your comparers, filter predicate, group selectors and custom aggregates, so these must only read.

`DataSource.ViewUpdatePendingChanged` is raised on the UI thread each time `IsViewUpdatePending` changes: once when a rebuild is requested and once when its view is in (or a synchronous rebuild replaced it). A rebuild that is still pending after `BusyIndicatorDelay` shows the grid's [busy indicator](#busy-indicator) by itself.

### Busy indicator

The grid draws a themed indicator over its rows while it is busy, instead of an `ActivityIndicator` laid over the canvas that ignores the theme and covers the header. It is busy when the app sets `IsBusy`, and, with `ShowBusyDuringViewUpdate` (on by default), when a background rebuild (a sort, filter or grouping of a large source), or the first load of an empty [incrementally loaded](#incremental-loading) grid, has lasted `BusyIndicatorDelay` (300 ms by default), so a rebuild that finishes sooner never flashes it. `IsBusy` shows it at once. The indicator does not block input: scrolling, selection and editing keep working against the current rows. A batch loaded by the load-more row shows that row's own indicator, not this one.

`KumikoStyle.BusyIndicatorKind` picks the look. `Bar` (the default) is a 3 px indeterminate bar at the top of the data area, under the header, the grouping panel and the top summaries, so the rows stay readable. `Overlay` is a translucent scrim over the data area (the header, the grouping panel and a pinned footer stay visible) with a spinner centered in it. `BusyIndicatorColor` and `BusyOverlayColor` are set by the themes. With `EnableAnimations` off, or when the platform asks for reduced motion, the bar and the spinner are drawn still, and the grid requests no frames for them. While the indicator animates the grid repaints about every 33 ms, and it stops when the indicator goes. The grid announces `KumikoStrings.AnnounceBusy` ("Loading") once when it becomes busy (see [Accessibility](#accessibility)).

```xml
<kumiko:KumikoDataGrid x:Name="kumiko"
                       IsBusy="{Binding IsLoading}"
                       BusyIndicatorDelay="0:0:0.5"
                       ShowBusyDuringViewUpdate="True" />
```

```csharp
using KumikoUI.Core.Models;

var style = kumiko.GridStyle;
style.BusyIndicatorKind = KumikoBusyIndicatorKind.Overlay;
kumiko.GridStyle = style; // assigning the edited style repaints
```

### Flashing changed values

Set `KumikoColumn.ValueFlash` to `Changed` or `UpDown` to flash a cell briefly when an item changes the value it shows (#399). The items must implement `INotifyPropertyChanged`; only cells on screen flash, so scrolling never shows stale flashes, and a value the grid's own editor wrote does not flash.

```xml
<core:KumikoColumn Header="Price" PropertyName="Price" ColumnType="Numeric" ValueFlash="UpDown" />
```

`Changed` flashes with `KumikoStyle.ValueFlashColor`; `UpDown` flashes a number green (`ValueFlashUpColor`) when it rose and red (`ValueFlashDownColor`) when it fell, and anything else like `Changed`. The flash fades out over `ValueFlashDuration` (600), is drawn over the cell's background and under its content, follows the item when the change moves its row (sort, group) and restarts on a repeat change. At most 256 cells flash at once; beyond that the oldest end early. Nothing flashes when animations are off (`KumikoStyle.EnableAnimations` or the host's reduced-motion setting), and a flash is visual only: it adds no screen reader announcement, and color is not the only cue since the new text is read as before. Rendering allocates nothing, with or without flashes running.

### Skeleton rows

During the first load a grid with no rows can show the shape of the rows to come instead: one rounded bar per cell, aligned like the column and pulsing slowly. Turn on `ShowSkeletonRows`, and set `IsLoading` while the app fetches its data:

```csharp
kumiko.ShowSkeletonRows = true;
kumiko.IsLoading = true;
kumiko.ItemsSource = await Task.FromResult(employees); // your own request
kumiko.IsLoading = false;
```

They fill the data area only while there are no rows. A [`VirtualSource`](#data-virtualization) or a [`RemoteSource`](#remote-data) that has not answered yet shows them without `IsLoading`, and the rows a virtual source has not loaded are drawn as skeletons too. The empty view waits while the first rows are loading, with or without skeletons. The bars stand still under the platform's reduced-motion setting or with `KumikoStyle.EnableAnimations` false. A screen reader hears "Loading" once (`KumikoStrings.AnnounceLoading`); skeleton rows cannot be tapped or selected.

---

## Native AOT and Trimming

All KumikoUI packages are marked `IsAotCompatible` and build with no trimming or Native AOT analyzer warnings. The grid reads and writes the item properties named by `PropertyName` through, in order:

1. **Column delegates**: `ValueAccessor` and `ValueSetter` on `KumikoColumn` (and `EditorDisplaySelector` / `EditorValueSelector` for ComboBox items). A `ValueComputer` is called directly too, and an `Expression` reads its properties through tiers 2 to 4, with no runtime code generation (see [Computed and unbound columns](#computed-and-unbound-columns)).
2. **Generated accessors** for types marked `[KumikoGridItem]` (`KumikoUI.Core.Data`). The `KumikoUI.Core` package includes the source generator, which registers the accessors when the assembly loads.
3. **Registered providers**: `KumikoAccessorRegistry.Register(type, provider)` or `AddProvider(provider)` with your own `IKumikoAccessorProvider`.
4. **Built-in row providers** for dictionary, `ExpandoObject` and `DynamicObject` rows ([Row Sources](#row-sources)), which need no reflection. `DynamicObject` rows are read without the dynamic language runtime, but the framework marks the `DynamicObject` constructor as needing dynamic code, so a Native AOT app that defines its own `DynamicObject` row type sees `IL3050` there and suppresses it for that type.
5. **Reflection**, for everything else. It is turned off automatically for `PublishAot=true` and `TrimMode=full`, because those publishes remove the metadata it reads; partial trimming (the .NET MAUI default) keeps it on. Set the `KumikoReflectionPropertyAccess` MSBuild property to `true` or `false` to override.

With reflection off, a property that no tier can serve reads as `null`, edits to it are ignored, and a warning naming the type and property is traced once.

[Generated columns](#generated-columns) follow the same rule: `[KumikoGridItem]` also emits the list of properties with their DataAnnotations attributes, read at compile time, and `KumikoColumnMetadataRegistry.Register(type, provider)` takes your own `IKumikoColumnMetadataProvider`. Without either, and with reflection off, a type generates no columns and a warning is traced once. [Validation attributes](#validation-attributes) work the same way: the generator emits each property's validators, so `AnnotationValidation` needs no reflection either.

```csharp
using KumikoUI.Core.Data;
using KumikoUI.Core.Models;

[KumikoGridItem] // generated accessors for Name, Age and Address
public class Customer
{
    public string Name { get; set; } = "";
    public int Age { get; set; }
    public Address? Address { get; set; }
}

[KumikoGridItem] // mark every type a path walks through ("Address.City")
public class Address
{
    public string City { get; set; } = "";
}

public static class CustomerColumns
{
    // Or per column, without attributes
    public static KumikoColumn Bonus() => new()
    {
        Header = "Bonus",
        PropertyName = "Bonus", // still names the column for summaries and grouping
        ValueAccessor = item => ((Customer)item).Age * 10m,
    };
}
```

CI publishes a Native AOT console smoke app (Linux, Windows and macOS) and the MAUI sample with Native AOT (iOS and Mac Catalyst), and the Uno WebAssembly sample trimmed. The sample row types use `[KumikoGridItem]` accessors.

The generator reports `KUMIKO001` for generic types and `KUMIKO002` for types it can't reference (private, protected or file-local); use delegates or a provider for those. `KUMIKO003` (warning) names a validation attribute it cannot construct, and `KUMIKO004` (info) one that is checked only while reflection is on. Generated and delegate reads are measured in `bench/KumikoUI.Benchmarks` (`PropertyAccessBenchmarks`).

---

## Accessibility

This is the current state, not the goal. The 1.0 target and the plan are in [docs/release/roadmap-to-1.0.md](docs/release/roadmap-to-1.0.md) (track L); what comes next for accessibility is in the [suite roadmap](docs/ROADMAP.md).

- **What a screen reader can read.** The grid is drawn on a canvas, so it describes its headers, rows, cells, editors and popups to the platform itself ([docs/ACCESSIBILITY.md](docs/ACCESSIBILITY.md)). Where a platform takes that description, a screen reader moves through the cells, hears the column header, the row and column, the selection, the sort and the level of a group, and can sort, select, expand and edit. Elsewhere the grid is one element with a name, a hint and announcements. Set `AccessibilityTreeMode` to `Off` for one element everywhere.

  | Host | Rows and cells | One element |
  |---|---|---|
  | KumikoUI.Uno | Windows (WinAppSDK and desktop), Android, iOS | macOS, Linux and WebAssembly: Uno 7.0 builds its accessibility tree there from XAML elements only |
  | KumikoUI.Maui | Android, iOS, Mac Catalyst, Windows | Windows with `RenderMode` set to `Hardware` |

  The automated tests check the elements, their words, the actions and the events. The platform parts have not been tried with a screen reader yet, so test with Narrator, TalkBack or VoiceOver before relying on them.
  - **MAUI:** the grid is in the accessibility tree with `GridDescription` (default: the localizable `KumikoStrings.AccessibleGridName`, "Data grid") as its semantic description and `GridHint` (default: a hint with the row and column counts and the current cell) as its hint (while the view has no rows and the empty view is on, the empty text instead). On iOS and Mac Catalyst, while the cells are shown, the grid is a container: VoiceOver reads its description when it enters, but not its hint.
  - **Uno:** the grid has a UI Automation peer with the DataGrid control type. Its name comes from `GridDescription` or `KumikoStrings.AccessibleGridName`, and its help text from `GridHint` or a computed description of the rows and columns. With the rows and cells shown, the peer also has the Grid, Table, Selection and Scroll patterns. The peer shows up in the accessibility trees of WebAssembly (as a `role="grid"` element), Android and the Windows desktop head (UI Automation). On the macOS desktop head it is there only on the page the app opens with: Uno 6.7's macOS bridge loses the whole window's tree after a navigation, and in Debug builds that use Hot Design. The Linux desktop head (X11) had no AT-SPI bridge in Uno 6.7; Uno 7.0.65 adds one, and the grid appears in the AT-SPI tree as a single `panel` with its name and a static description, with no table, selection or action interfaces, so Orca will not navigate it as a grid yet ([docs/uno/verification.md](docs/uno/verification.md), F4 and F12). The device verification passes inspected these accessibility trees but did not drive a screen reader on any host, so test with VoiceOver, TalkBack or Narrator before relying on it.
  - **Announcements.** With `AnnounceChanges` on (the default), both hosts announce the current cell (unless a screen reader moves through the cells with it and says it itself), sort changes, edit start and end, validation errors, the number of search matches and each match the search moves to, and the [column menu](#column-menu) (its name and item count when it opens, then each item the keyboard moves to) to a running screen reader, and "Loading" (`AnnounceBusy`) once when the [busy indicator](#busy-indicator) turns on. Column numbers count visible columns in on-screen order. The texts are `KumikoStrings` properties, so they localize with the rest of the grid.
- **Keyboard.** The grid can be used without a pointer on Uno and on MAUI for every platform, and never traps Tab. See [Keys per platform](#keys-per-platform).
- **Hidden input fields.** Most hosts keep an invisible native view to receive keyboard input: on MAUI, a `KeyInputResponder` on Apple platforms and an input view on Android (on Windows the grid itself takes the keyboard focus); on Uno, a `TextBox`. It is kept out of the accessibility tree and takes no pointer input.
- **Right-to-left layout is not supported yet.** Under a right-to-left ancestor (`FlowDirection`) the grid still draws left to right instead of mirroring; mirrored layout is tracked in #349 (spec #80).
- **Contrast and text size.** While the grid follows the system theme, it switches to the high-contrast preset (`KumikoThemeMode.HighContrast`) when the operating system asks for higher contrast. It follows the operating system's text size when you set `TextScaling` to `FollowSystem`. [Built-in themes](#built-in-themes) lists what each platform supports.

---

## FAQ

**How do I put a button in each row that runs a view model command?**
Use an action button column ([Action Button Columns](#action-button-columns)). On MAUI, `MauiActionButtonDefinition` binds `Command` in XAML; on Uno, `UnoActionButtonDefinition` does the same (the grid supplies its `DataContext`). A tap runs the command without opening an editor, whatever the grid's `EditTriggers` (#2, #6).

**Japanese text or icon glyphs show up as boxes or the wrong characters on Android.**
The grid draws text with SkiaSharp, which doesn't see fonts registered with MAUI or WinUI, and Android's font manager doesn't give it CJK or icon typefaces. Register the font with `SkiaFontRegistrar` (MAUI) or `KumikoFonts` (Uno) and use its family name in `KumikoFont` ([Custom Fonts](#custom-fonts), #5).

**Can one column edit on a single tap while the others need a double-tap?**
Yes: set `EditTriggers` on that column; it overrides the grid's ([Per-column edit triggers](#per-column-edit-triggers), #6).

**I unchecked values in the filter popup and closed it, but nothing was filtered.**
The popup applies its checklist on **OK**. **Cancel** and a tap outside the popup discard the changes; **Clear** removes the column's filter.

**How do I make the whole grid read-only, or turn off sorting or filtering?**
Set `IsReadOnly`, `AllowSorting` or `AllowFiltering` to `False` on the grid. They combine with the `KumikoColumn` properties of the same names, and a grid-level `False` wins.

**The soft keyboard covers the cell I'm editing on Android.**
The grid places its input view over the edited cell. If the keyboard still covers the cell, the grid scrolls it above the keyboard. A cell in the last rows can only move as far as the grid can scroll, so let the window make room: set `WindowSoftInputMode` to `adjustResize` or `adjustPan` ([docs/TEXT-INPUT.md](docs/TEXT-INPUT.md#android)).

**My Uno app fails to load SkiaSharp, or draws nothing.**
Set `<SkiaSharpVersion>4.159.0</SkiaSharpVersion>` in the app project and enable the `SkiaRenderer` Uno feature: Uno.Sdk defaults to SkiaSharp 3.x, and the app must resolve the same major as KumikoUI. On the Windows App SDK head, also reference `SkiaSharp.Views.WinUI` ([Uno Platform](#uno-platform)).

**My iOS or Mac Catalyst app terminates at launch.**
Adopt the UIScene lifecycle; see the note under [.NET MAUI](#net-maui).

**My column headers are cut off.**
Headers fit their column unless the column has an explicit `Width` (or a `MaxWidth` that is smaller). Remove the `Width`, or make it wider ([Column sizing](#column-sizing)).

**Edits I make to items in code don't show.**
Implement `INotifyPropertyChanged` on the items, or call `DataSource.Refresh()` after changing them ([Live Data](#live-data)).

**Can I bind `Theme` or `GridStyle`? Does the grid follow dark mode?**
Yes: `Theme`, `GridStyle` and `ScrollSettings` are bindable, including `Theme="{AppThemeBinding Light=Light, Dark=Dark}"` on MAUI. Until you set a theme or style, `FollowSystemTheme` makes the grid follow the system light/dark setting ([Built-in themes](#built-in-themes), [Precedence](#precedence-explicit-properties-versus-style-and-theme)).

**Does the grid support right-to-left languages?**
Text in Arabic or Hebrew is drawn, but the grid layout is not mirrored: it draws left to right under a right-to-left `FlowDirection`. Full right-to-left layout is not part of 1.0 or the 1.1 previews (#349).

**How do I keep the column order, widths and sort between sessions?**
Save `GetLayoutState().ToJson()` and restore it with `ApplyLayoutState(KumikoLayoutState.FromJson(json))` ([Saving and restoring the layout](#saving-and-restoring-the-layout)), or set `LayoutStateKey` and let the grid do it ([automatically](#saving-and-restoring-automatically)). A user's column drag also moves the column in the grid's `Columns` collection.

**Can I update the collection from a background thread?**
Not by default. Make collection and item changes on the UI thread: a change raised on another thread throws `InvalidOperationException`. Do the work in the background and post the change to the UI thread, or, from 1.1, set `CrossThreadChanges` to `Marshal` for a background feed ([Threading](#threading)).

---

## Architecture

```
KumikoUI.Core (net10.0): data, layout, rendering, input, editing; no UI framework or SkiaSharp dependency
       ↑
KumikoUI.SkiaSharp (net10.0): IDrawingContext on an SKCanvas, resource cache, font registry
       ↑                                   ↑
KumikoUI.Maui (.NET MAUI)            KumikoUI.Uno (Uno Platform / WinUI)
KumikoDataGrid on an SKGLView        KumikoDataGrid on an SKCanvasElement
(or an SKCanvasView, see RenderMode) (or an SKXamlCanvas, see RenderMode)
```

All drawing goes through the `IDrawingContext` abstraction, so Core has no dependency on MAUI, WinUI or SkiaSharp. The two host controls are thin: they forward pointer, wheel and keyboard input to `KumikoInputController`, step inertial scrolling from the platform's frame callback, redraw at caret blink transitions, and paint by calling `KumikoRenderer.Render`.

| Class | Responsibility |
|---|---|
| `KumikoRenderer` | Draws a frame: rows, grid lines, headers, frozen panes, summaries, group overlays, drag overlays, the editor and popups |
| `KumikoSource` | Data: sorting, filtering, grouping, summaries, culture and strings, change notifications |
| `KumikoLayoutEngine` | Column widths (Fixed, Star, Auto, header fit) and visible ranges |
| `KumikoHitTester` | Maps a point to a `HitRegion` (cell, header, resize grip, filter icon, group chevron, chip, summary row, ...) |
| `KumikoInputController` | Routes pointer and keyboard input to selection, editing, sorting, resizing, reordering and drag |
| `KumikoSelectionModel` | Item-based selection and the current cell |
| `EditSession` | Edit lifecycle: begin, convert, validate, commit, cancel |
| `CellEditorFactory` | Creates the drawn editor for a column type |
| `PaintCache` | The paints the grid draws with, rebuilt only when the style changes |
| `InertialScroller` | Fling deceleration (`ScrollSettings`) |
| `PopupManager` (experimental, `KUMIKOEXP001`) | Popup z-order and input priority (filter popup, combo box, date picker) |
| `SkiaDrawingContext`, `SkiaResourceCache` | The SkiaSharp drawing context and its per-control cache |
| `KumikoDataGrid` (MAUI, Uno) | The host controls |

See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) and [docs/RENDERING.md](docs/RENDERING.md) for contributor detail, and the [Uno user guide](docs/uno/README.md) for the Uno host.

Every interaction timing and threshold (double tap, long press, drag and pan thresholds, touch target sizes, momentum presets, transition durations) is listed in [docs/INTERACTION.md](docs/INTERACTION.md).

---

## Sample Applications

Both samples have the same pages (`samples/README.md` has the run commands and a map from each feature to its page):

| Page | What it shows |
|---|---|
| **All Components** | Every column type, frozen columns and rows, edit triggers, selection modes, summaries, adding and removing rows, theme switching, built-in or Material Icons glyphs |
| **Grouping** | Nested groups, the grouping panel, filter popups, group summaries |
| **Large Data** | 100,000 rows, load timings and the frame-time overlay switch |
| **Wrapped Text** | 100,000 rows with two wrapping columns in `RowHeightMode="Auto"`, `MaxRowHeight`, a `RowHeightResolver`, rows that can be resized and a jump to a row far down, with the frame-time overlay |
| **Theming** | Light, Dark and HighContrast, and custom colors |
| **MVVM Actions** | Action button columns bound to view model commands, per-column `EditTriggers`, MVVM selection |
| **Custom Fonts** | Japanese headers with Noto Sans JP, and icon columns with Material Icons |
| **Images** | Image columns from app assets, `ImageSource`s or `BitmapImage`s and web URLs over 10,000 rows, with the bounded `ImageCache` |
| **Styling** | An image column, switching the icon set (`KumikoStyle.IconProvider`), per-cell and per-row styles (`CellStyleResolver`, `RowStyleResolver`), `AlternateRowBackground`, and wrapped headers (`HeaderTextWrap`, `AutoHeaderHeight`) |
| **Events** | `CellTapped`, `HeaderTapped`, `ContextMenuRequested` and the other events in a log, the selection modes, a `CellValidator`, and saving and restoring the layout |
| **Load More** | Orders loaded in batches from a simulated server (`KumikoIncrementalCollection<T>`), Automatic and Manual modes, a failed request and its retry row, sorting and totals over the loaded rows |
| **Remote Data** | A simulated server that sorts, filters, groups and totals 5,000 orders (`RemoteSource`, `KumikoRemoteSource`), paging through row windows, server groups that load their rows when expanded, a failed request that keeps the rows, and Reload |
| **Paging** | 1,234 orders in pages, local or from the simulated server, with the drawn pager or the app's own buttons, page and total summaries, and a failed page with its Retry |
| **Data Virtualization** | Two million orders behind a slow pretend API (`VirtualSource`): jump anywhere, sort and filter on the server, skeleton rows or plain placeholders, and a failed range loaded again |
| **Data Table** | A `DataTable` bound through its `DataView` (`KumikoUI.Data`): columns from `ColumnsFor`, rows added and deleted in code, the view's own sort and filter, and edits the table refuses |
| **Favorites** | Rows pinned to the top and bottom from view model lists and by a rule, over 100,000 rows |
| **Row Details** | Panels under rows: the hidden columns, or a note drawn by a custom renderer, opened by chevron, tap or keyboard |
| **Selection Column** | A column of row check boxes with a tri-state check-all header, items that cannot be selected, and the selection modes |
| **Auto Columns** | Columns generated from `[KumikoGridItem]` models and their DataAnnotations attributes, with validation attributes checked on edit |
| **Dictionary Rows** | `Dictionary<string, object?>` and `ExpandoObject` rows read, sorted, filtered and edited by key |
| **Quarterly Sales** | Two levels of stacked column headers (`ColumnBands`) over 100,000 rows with a frozen column |
| **Empty View** | The message drawn while no rows show, for an empty collection and for a filter that hides every row |
| **Filter Popup** | A relabeled and reordered value list (`FilterValuesLoading`) and a popup of ranges of your own (`FilterPopupFactory`) |
| **Edit Form** | Rows edited in a form built from the columns instead of in the cells (`EditMode`) |
| **Export** | CSV, Excel, PDF and image export, printing, and the per-cell export callback |
| **Swipe Actions** | Leading and trailing swipe items bound to view model commands, with full swipe |
| **Tree Grid** | `KumikoTreeGrid` (experimental) over child collections and over a flat list of ids, with live changes and a tree of 100,100 items |

- `samples/SampleApp.Maui`: .NET MAUI (iOS, Mac Catalyst, Android, Windows).
- `samples/SampleApp.Uno`: Uno Platform (desktop, WebAssembly, iOS, Android, Windows App SDK).

<table>
  <tr>
    <td align="center" width="50%">
      <img src="images/main.png" alt="All Components page" />
      <br/><sub><b>All Components</b></sub>
    </td>
    <td align="center" width="50%">
      <img src="images/grouping.png" alt="Grouping page" />
      <br/><sub><b>Grouping</b></sub>
    </td>
  </tr>
  <tr>
    <td align="center" width="50%">
      <img src="images/dark_mode.png" alt="Dark theme" />
      <br/><sub><b>Dark theme</b></sub>
    </td>
    <td align="center" width="50%">
      <img src="images/large_data.gif" alt="Scrolling 100,000 rows" />
      <br/><sub><b>Large Data</b></sub>
    </td>
  </tr>
</table>

---

## Contributing

Contributions are welcome. Please open an issue before a large pull request so we can discuss the approach.

1. Fork the repository and create your branch from `main`.
2. Install the pinned toolchain and build as described in [CONTRIBUTING.md](CONTRIBUTING.md).
3. Run the tests: `dotnet test tests/KumikoUI.Core.Tests` (and the test project of each package you changed, such as `tests/KumikoUI.Uno.Tests` for Uno changes; [CONTRIBUTING.md](CONTRIBUTING.md#build-and-test) lists them).
4. Submit a pull request with a clear description of the change.

---

## License

MIT; see [LICENSE](LICENSE).
