![KumikoUI](https://raw.githubusercontent.com/TheEightBot/KumikoUI/main/images/logo.png)

# KumikoUI.Maui

[![NuGet](https://img.shields.io/nuget/v/KumikoUI.Maui.svg)](https://www.nuget.org/packages/KumikoUI.Maui)
[![Downloads](https://img.shields.io/nuget/dt/KumikoUI.Maui.svg)](https://www.nuget.org/packages/KumikoUI.Maui)
[![License: MIT](https://img.shields.io/github/license/TheEightBot/KumikoUI.svg)](https://github.com/TheEightBot/KumikoUI/blob/main/LICENSE)

KumikoUI.Maui is a high-performance data grid control for .NET MAUI. The whole grid is drawn with SkiaSharp on one canvas, with no native cell controls, so it looks and behaves the same on every platform. It includes virtual scrolling, sorting, filtering, grouping, summaries, cell editing, frozen columns and rows, row drag and drop, theming and localization.

It targets .NET 10 on Android, iOS, Mac Catalyst and Windows. An automated device suite passes on an Android emulator, iPhone and iPad simulators and Mac Catalyst; the Windows head is built in CI but has not been run on a device yet ([MAUI verification notes](https://github.com/TheEightBot/KumikoUI/blob/main/docs/maui-verification.md)).

> **1.1.0-preview.2** is a prerelease of 1.1: API that is new since 1.0.0 can still change before 1.1.0. The current stable version is **1.0.2**; from 1.0.0 on, the public API follows the compatibility rules in the [versioning policy](https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md). Use the same version for every KumikoUI package. Release notes: [CHANGELOG](https://github.com/TheEightBot/KumikoUI/blob/main/CHANGELOG.md).
>
> New controls and hosts can ship in a stable release before their API is final. They are marked experimental: using one needs a one-line suppression of its `KUMIKOEXP` id, and its API can change in any minor release. See [experimental API](https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#experimental-api).

![KumikoUI data grid](https://raw.githubusercontent.com/TheEightBot/KumikoUI/main/images/main.png)

![Grouping](https://raw.githubusercontent.com/TheEightBot/KumikoUI/main/images/grouping.png)

## Which package do I install?

| You are building | Install |
|---|---|
| A .NET MAUI app | KumikoUI.Maui (this package) |
| An Uno Platform app | [KumikoUI.Uno](https://www.nuget.org/packages/KumikoUI.Uno) |
| Your own host, or rendering to an image | [KumikoUI.SkiaSharp](https://www.nuget.org/packages/KumikoUI.SkiaSharp) |
| Only the data model, with your own renderer | [KumikoUI.Core](https://www.nuget.org/packages/KumikoUI.Core) |

Installing KumikoUI.Maui brings in KumikoUI.Core and KumikoUI.SkiaSharp. All KumikoUI packages share one version.

## Quick start

Install the package in your MAUI app project:

```
dotnet add package KumikoUI.Maui
```

Register the grid in `MauiProgram.cs`. `UseKumikoUI()` also registers SkiaSharp.

```csharp
using KumikoUI.Maui;

public static MauiApp CreateMauiApp()
{
    var builder = MauiApp.CreateBuilder();
    builder
        .UseMauiApp<App>()
        .UseKumikoUI();

    return builder.Build();
}
```

Declare the grid and its columns in XAML:

```xml
<ContentPage xmlns="http://schemas.microsoft.com/dotnet/2021/maui"
             xmlns:x="http://schemas.microsoft.com/winfx/2009/xaml"
             xmlns:dg="clr-namespace:KumikoUI.Maui;assembly=KumikoUI.Maui"
             xmlns:core="clr-namespace:KumikoUI.Core.Models;assembly=KumikoUI.Core"
             x:Class="MyApp.MainPage">

    <dg:KumikoDataGrid ItemsSource="{Binding People}"
                       RowHeight="36"
                       HeaderHeight="40"
                       AllowSorting="True"
                       AllowFiltering="True">
        <core:KumikoColumn Header="Name" PropertyName="Name" Width="160" />
        <core:KumikoColumn Header="Age" PropertyName="Age" ColumnType="Numeric" Width="80" />
        <core:KumikoColumn Header="Active" PropertyName="IsActive" ColumnType="Boolean" Width="80" />
    </dg:KumikoDataGrid>
</ContentPage>
```

Provide the data. Marking the row type with `[KumikoGridItem]` generates reflection-free property access, which Native AOT and trimmed builds need.

```csharp
using System.Collections.ObjectModel;
using KumikoUI.Core.Data;

public partial class MainPage : ContentPage
{
    public ObservableCollection<Person> People { get; } = new()
    {
        new Person { Name = "Ada", Age = 36, IsActive = true },
        new Person { Name = "Grace", Age = 45, IsActive = false },
    };

    public MainPage()
    {
        InitializeComponent();
        BindingContext = this;
    }
}

[KumikoGridItem]
public class Person
{
    public string Name { get; set; } = "";
    public int Age { get; set; }
    public bool IsActive { get; set; }
}
```

`Columns` is the content property of `KumikoDataGrid`, so columns go directly inside the element. Other column types include `Date`, `ComboBox`, `Picker`, `Image` and `Template`.

On iOS and Mac Catalyst, current OS versions require apps to adopt the UIScene lifecycle. The [project README](https://github.com/TheEightBot/KumikoUI#readme) and `samples/SampleApp.Maui` show the setup.

## Tree grid (experimental)

`KumikoTreeGrid` shows hierarchical items with the data grid's columns, sorting, filtering, selection and editing. Set `ChildrenPath` when each item has a collection of children, or `IdPath` and `ParentIdPath` for a flat list:

```xml
<ContentPage xmlns="http://schemas.microsoft.com/dotnet/2021/maui"
             xmlns:x="http://schemas.microsoft.com/winfx/2009/xaml"
             xmlns:dg="clr-namespace:KumikoUI.Maui;assembly=KumikoUI.Maui"
             xmlns:core="clr-namespace:KumikoUI.Core.Models;assembly=KumikoUI.Core"
             x:Class="MyApp.FoldersPage">

    <dg:KumikoTreeGrid ItemsSource="{Binding Folders}" ChildrenPath="Children">
        <core:KumikoColumn Header="Name" PropertyName="Name" Width="240" />
        <core:KumikoColumn Header="Size" PropertyName="Size" ColumnType="Numeric" Width="100" />
    </dg:KumikoTreeGrid>
</ContentPage>
```

Its API can change in a minor release; accept that in the project file:

```xml
<PropertyGroup>
  <NoWarn>$(NoWarn);KUMIKOEXP002</NoWarn>
</PropertyGroup>
```

See [Tree Grid](https://github.com/TheEightBot/KumikoUI/blob/main/README.md#tree-grid-experimental) in the project README.

## Documentation

- [Project README](https://github.com/TheEightBot/KumikoUI#readme): column types, editing, validation, theming, fonts and more.
- [MAUI sample app](https://github.com/TheEightBot/KumikoUI/tree/main/samples/SampleApp.Maui).
- [MAUI verification notes](https://github.com/TheEightBot/KumikoUI/blob/main/docs/maui-verification.md): the device results.
- [Architecture](https://github.com/TheEightBot/KumikoUI/blob/main/docs/ARCHITECTURE.md) and [rendering](https://github.com/TheEightBot/KumikoUI/blob/main/docs/RENDERING.md).
- [Changelog](https://github.com/TheEightBot/KumikoUI/blob/main/CHANGELOG.md) and [versioning policy](https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md).
- [Report an issue](https://github.com/TheEightBot/KumikoUI/issues).

## License

MIT. See [LICENSE](https://github.com/TheEightBot/KumikoUI/blob/main/LICENSE).
