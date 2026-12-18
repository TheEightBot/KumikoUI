# Versioning and support policy

## One version for all packages

KumikoUI.Core, KumikoUI.SkiaSharp, KumikoUI.Maui, KumikoUI.Uno, KumikoUI.Export.Excel and KumikoUI.Data (both new in 1.1) are released together and always share the same version. Use the same version of every KumikoUI package in an app. Versions come from git tags (see [CONTRIBUTING.md](../CONTRIBUTING.md#versions-and-releases)).

## Semantic Versioning

KumikoUI follows [Semantic Versioning 2.0.0](https://semver.org/spec/v2.0.0.html): `MAJOR.MINOR.PATCH[-prerelease]`.

| Change | Before 1.0 (`0.y.z`) | From 1.0 |
|---|---|---|
| Breaking change to public API or documented behavior | minor (`0.2.0` → `0.3.0`) | major |
| New feature, backward compatible | minor or patch | minor |
| Bug fix, backward compatible | patch | patch |
| Raised minimum OS, .NET or SkiaSharp major | minor | major |

Before 1.0 the API is still settling: breaking changes can land in any minor release and are always listed under **Changed** with a **Breaking:** prefix in the [CHANGELOG](../CHANGELOG.md).

Prerelease versions (`0.2.0-alpha.0.8`, `1.0.0-preview.1`, `1.1.0-preview.1`, `1.1.0-preview.2`) carry no compatibility promise. A `-preview.N` package is a candidate for its stable version, not a stable API: public API, documented behavior and package dependencies can change between previews and the stable version they lead to. The "From 1.0" column above applies to stable versions, starting with `1.0.0` (2026-11-25). Changes between previews are listed in the [CHANGELOG](../CHANGELOG.md) (breaking ones with the **Breaking:** prefix), but a preview is not held to the deprecation rules below. Install a preview explicitly (`--prerelease` or `--version`); NuGet does not pick one when a stable version exists.

## What counts as public API

- Every public type and member in the packages, including XAML-settable properties and events.
- Documented behavior: defaults, event order, rendering and input semantics described in the README or XML docs.
- The supported platforms and minimum versions in the README.

Not covered: members marked internal or experimental (see [Experimental API](#experimental-api)), sample code, and pixel-exact rendering output (anti-aliasing can change with SkiaSharp updates).

From 1.0, the public surface is tracked with API analyzers and package validation, so an unintended breaking change fails the build.

## Experimental API

New controls and new hosts ship inside stable minor releases before their API is final: the packages are versioned in lockstep, so a control cannot be a prerelease while the data grid in the same package is stable. Until it graduates, such API is marked experimental and is not covered by the compatibility promise above.

### How API is marked

Every public type of a control family, and every public member a family adds to an existing stable type, carries [`ExperimentalAttribute`](https://learn.microsoft.com/dotnet/api/system.diagnostics.codeanalysis.experimentalattribute) with the family's diagnostic id:

```csharp
[Experimental("KUMIKOEXP003", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public class KumikoChart { }
```

Members of a marked type are experimental with it. The C# compiler reports the id as an error wherever an app uses experimental API, with a link to the id below, until the app suppresses it ([experimental attribute](https://learn.microsoft.com/dotnet/csharp/language-reference/attributes/general#experimental-attributes)). Stable API never exposes an experimental type in its signatures, so an app that uses only stable API never needs a suppression.

Two kinds of member cannot be experimental on a stable type, because code that does not use the family names them anyway: a serializable property (a source-generated `JsonSerializerContext` reads every one) and an enum value (an exhaustive `switch` lists them all). A family reuses existing properties there, or adds the value as stable API. `tests/KumikoUI.Data.Tests/AppCompatibilityTests.cs` compiles such code without a suppression.

### Diagnostic ids

One id per control family or host. An id is retired when its family graduates and is never reused.

| Id | Family | Graduates when |
|---|---|---|
| <a id="KUMIKOEXP001"></a>`KUMIKOEXP001` | Control kernel and host kit: the public contracts a control is built on (engine contract, popup and focus managers, theme tokens, gesture recognizer, viewport, drawing companion interface, semantic accessibility tree) | In the minor release in which the first control built on it graduates |
| <a id="KUMIKOEXP002"></a>`KUMIKOEXP002` | Tree grid (`KumikoTreeGrid` and its types) | Its complete tier is done and the semantic accessibility tree is implemented for it |
| <a id="KUMIKOEXP003"></a>`KUMIKOEXP003` | Charts (`KumikoUI.Charts` and the chart controls) | The same |
| <a id="KUMIKOEXP004"></a>`KUMIKOEXP004` | Scheduler (`KumikoUI.Scheduling` and the scheduler controls) | The same |
| <a id="KUMIKOEXP005"></a>`KUMIKOEXP005` | Pivot grid | The same |
| <a id="KUMIKOEXP006"></a>`KUMIKOEXP006` | Gantt (`KumikoUI.Gantt` and the Gantt controls) | The same |
| <a id="KUMIKOEXP101"></a>`KUMIKOEXP101` | WPF host | Its milestone's verification pass and accessibility adapter are done |
| <a id="KUMIKOEXP102"></a>`KUMIKOEXP102` | WinUI host | The same |
| <a id="KUMIKOEXP103"></a>`KUMIKOEXP103` | Avalonia host | The same |
| <a id="KUMIKOEXP104"></a>`KUMIKOEXP104` | Blazor WebAssembly host | The same |

The complete tier of each control is listed on its milestone's tracking issue ([roadmap](ROADMAP.md)); the semantic tree is specified in `docs/specs`. A control that runs on a host which is itself experimental is used under both ids there. A new family gets the next free id in this table in the pull request that adds its first public type.

### Using experimental API in an app

Suppress the family's id for the project, in the `.csproj`:

```xml
<PropertyGroup>
  <NoWarn>$(NoWarn);KUMIKOEXP003</NoWarn>
</PropertyGroup>
```

or around the code that uses it:

```csharp
#pragma warning disable KUMIKOEXP003 // KumikoChart is experimental
var chart = new KumikoChart();
#pragma warning restore KUMIKOEXP003
```

`eng/ExperimentalApiCheck/Fixture/App` is a compiled example, and CI checks that it fails without the suppression.

### What can change

Experimental API can change or be removed in any minor or patch release, without an `[Obsolete]` cycle. Each such change is listed in the [CHANGELOG](../CHANGELOG.md) under **Changed** with an **Experimental:** prefix and the id. Graduation removes the attribute in a minor release and is listed under **Changed**; from then on the family's API follows the rules above like any other.

### How the build treats it

- **Public API files.** The public API analyzer writes experimental members with the id in front, `[KUMIKOEXP003]KumikoUI.Charts.KumikoChart.Title.get -> string!`, in `PublicAPI.Unshipped.txt`, and they move to `PublicAPI.Shipped.txt` at a release like any other line. A `Shipped` line that starts with a `KUMIKOEXP` id may be changed or removed by hand when that API changes; any other `Shipped` line may not (CONTRIBUTING.md).
- **Package validation** compares each package with the last stable release and does not exempt experimental API: changing an experimental member that has shipped fails the pack. Record the change with `dotnet pack /p:GenerateCompatibilitySuppressionFile=true` and check in the generated `CompatibilitySuppressions.xml`. CI then runs `eng/ExperimentalApiCheck`, which fails when a baseline suppression in that file targets API that is not marked experimental in the baseline package, so the file cannot hide a break of stable API.
- **Proof.** The `Check experimental API rule` CI job runs `eng/ExperimentalApiCheck/Fixture/verify.sh`: it packs a throwaway library at 1.0.0 and 1.1.0 with a changed experimental member and shows that the pack fails without the suppression, passes with it, that the check accepts that suppression and rejects one for a stable member, and that an app needs the suppression above.

## Deprecation

From 1.0, a public API is removed only after it has been marked `[Obsolete]` with a message pointing to the replacement for at least one minor release; removal happens in the next major. Behavior changes that cannot be deprecated are called out in the CHANGELOG and, where possible, kept behind an opt-in setting for one minor release.

## Support window

- **.NET:** each KumikoUI major targets the current .NET LTS release (currently .NET 10, supported until November 2028). When .NET moves to a new LTS, the next KumikoUI major moves with it; the previous major gets security fixes for six months.
- **Minimum OS versions** are re-baselined at each .NET major release; see the README's "Supported platforms".
- **Fixes:** bug and security fixes ship in the latest minor of the current major, currently `1.0.x` (see [SECURITY.md](../SECURITY.md)). Before 1.0.0 (the `0.x` releases and the `1.0.0-preview.N` prereleases), only the latest release was supported, and those versions get no more fixes.
- **SkiaSharp, .NET MAUI and Uno Platform:** KumikoUI moves to new majors of its dependencies in its own minor (before 1.0) or major (from 1.0) releases, and states the required versions in the CHANGELOG.
