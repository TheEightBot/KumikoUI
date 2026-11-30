# Moving shipped types behind type forwards: spike notes (#457)

Can a public type that shipped in `KumikoUI.Core` 1.0.0 move to a new assembly, with `[TypeForwardedTo]` left in Core, in a 1.x minor release, and still pass package validation against the 1.0.0 baseline without suppressions? The answer decides whether the package split planned in [control-suite-expansion.md](control-suite-expansion.md) (D.3, D.4, open question 4 and unverified item 10) can start in 1.1 or has to wait for 2.0.

- **Date:** 2026-11-29, from `main` at `a8d94bc`.
- **Prototype:** branch `spike/457-type-forwards` (one commit on top of `a8d94bc`). It is a throwaway and must not be merged.
- **Machine:** macOS 27.2.1 on Apple silicon (`osx-arm64`), .NET SDK 10.0.403, `Microsoft.CodeAnalysis.PublicApiAnalyzers` 5.6.0, baseline `KumikoUI.Core` 1.0.0 from nuget.org.
- **Labels:** **(inferred)** marks a conclusion drawn rather than observed. **(unverified)** marks something this spike did not run. Everything else was run, and the commands and trimmed output are below.

## Summary

**Yes.** With two shipped types moved and forwarded, `dotnet pack` of `KumikoUI.Core` passes package validation against 1.0.0 with no `CompatibilitySuppressions.xml`, both when the new assembly is its own package and when it is shipped inside the Core package. The same move without the forwards fails with `CP0001`, so the check is real. A library compiled against 1.0.0 keeps working, unchanged, against the new Core under JIT, full trimming and Native AOT, and the source generator still finds the moved attribute. There are no trimming or AOT warnings.

The cost is in the details, not in compatibility:

- **The public API files change.** The analyzer wants the moved entries removed from Core with `*REMOVED*` lines and re-added in a "forwarded" form, and wants the types recorded again in the new assembly's own files.
- **A type can move only with everything it depends on.** The new assembly sits below Core and cannot reference it, so a moved type's XML doc `cref`s to Core types had to become plain text. For real kernel types, which call into Core, this is the hard part **(inferred)**.
- **Anything that builds a compilation from `KumikoUI.Core.dll` alone breaks** until it also references the new assembly. The repository's own generator tests failed this way (9 of 10). NuGet consumers are not affected, because restore brings in both assemblies.

**Recommendation:** the split can land in a 1.x minor; it does not need 2.0. Conditions are listed under [Recommendation](#recommendation).

## Setup

### Choice of types

Two leaf types moved from `KumikoUI.Core` to `spike/KumikoUI.Kernel.Spike` (assembly and package `KumikoUI.Kernel.Spike`). Namespaces stayed the same.

| Type | Why this one |
|---|---|
| `KumikoUI.Core.Models.KumikoSortDirection` (enum) | No dependencies. 1.0.0 members that stay in Core use it in their signatures (`KumikoColumn.SortDirection`, `KumikoSource.SetSort`, `GroupDescription.GroupSortDirection` and others, 16 entries in `PublicAPI.Shipped.txt`). This tests whether ApiCompat matches a signature that now names a type in another assembly. |
| `KumikoUI.Core.Data.KumikoGridItemAttribute` (sealed attribute) | No dependencies. The `[KumikoGridItem]` source generator finds it by metadata name (`KumikoGridItemGenerator.cs:21`), so it tests the generator and reflection over an attribute that moved. |

### Changes on the spike branch

| File | Change |
|---|---|
| `spike/KumikoUI.Kernel.Spike/KumikoUI.Kernel.Spike.csproj` | New project with the same settings as Core: `IsAotCompatible`, `GenerateDocumentationFile`, `KumikoTrackPublicApi`, `latest-recommended`, `EnablePackageValidation`. `PackageValidationBaselineVersion` is set to empty, because a new package has no 1.0.0 to compare with and the repository-wide value in `Directory.Build.props` would make pack fail to restore one. |
| `spike/KumikoUI.Kernel.Spike/Models/KumikoSortDirection.cs`, `Data/KumikoGridItemAttribute.cs` | Moved with `git mv`. The attribute's `<see cref>`s to `KumikoAccessorRegistry`, `KumikoColumn.ValueAccessor` and `IKumikoAccessorProvider` became `<c>` text, because the kernel cannot reference Core and an unresolved `cref` is an error here (CS1574, `Directory.Build.targets`). |
| `src/KumikoUI.Core/TypeForwards.cs` | `[assembly: TypeForwardedTo(typeof(...))]` for both types. |
| `src/KumikoUI.Core/KumikoUI.Core.csproj` | Variant A (default): `ProjectReference` to the kernel, which becomes a package dependency. Variant B (`-p:KumikoSpikeEmbedKernel=true`): the reference is `PrivateAssets="all"` and the kernel DLL and XML are packed into Core's `lib/net10.0`. |
| `src/KumikoUI.Core/PublicAPI.Unshipped.txt`, `spike/KumikoUI.Kernel.Spike/PublicAPI.*.txt` | See [Public API analyzer](#public-api-analyzer). |
| `tests/KumikoUI.SourceGenerators.Tests/KumikoGridItemGeneratorTests.cs` | Adds the kernel assembly to the test compilation's references. See [Source generator](#source-generator). |
| `spike/compat/` | `LegacyLib` (a class library compiled against `KumikoUI.Core` 1.0.0 from nuget.org), `CompatApp` (a console app that references `LegacyLib.dll` as a binary and `KumikoUI.Core` as a package of a chosen version) and `run.sh`, which runs every compatibility case below. The folder has its own `Directory.Build.*`, `Directory.Packages.props` and `nuget.config` so the apps consume packages the way an app outside the repository does. |

## Public API analyzer

The analyzer's errors are build errors in this repository (RS0016 and RS0017, `Directory.Build.targets`). What it asked for, in order:

1. **New kernel project, empty files:** RS0016 for all six symbols (`KumikoGridItemAttribute`, its constructor, `KumikoSortDirection` and its three members). Fixed by copying the six lines from Core's `PublicAPI.Shipped.txt` into the kernel's `PublicAPI.Shipped.txt`, since they shipped in 1.0.0. The analyzer accepts them in either kernel file.
2. **Core without the types (with or without the forwards):** RS0017 for the same six lines in Core's `PublicAPI.Shipped.txt`:

   ```text
   src/KumikoUI.Core/PublicAPI.Shipped.txt(1415,1): error RS0017: Symbol 'KumikoUI.Core.Models.KumikoSortDirection' is part of the declared API, but is either not public or could not be found
   ```

3. **Core with the forwards:** also RS0016 for each forwarded symbol, in a form with a suffix:

   ```text
   src/KumikoUI.Core/TypeForwards.cs(5,12): error RS0016: Symbol 'KumikoUI.Core.Models.KumikoSortDirection (forwarded, contained in KumikoUI.Kernel.Spike)' is not part of the declared public API
   ```

Both were resolved without touching the frozen `PublicAPI.Shipped.txt`, by appending to Core's `PublicAPI.Unshipped.txt`:

```text
*REMOVED*KumikoUI.Core.Models.KumikoSortDirection
*REMOVED*KumikoUI.Core.Models.KumikoSortDirection.Ascending = 1 -> KumikoUI.Core.Models.KumikoSortDirection
...
KumikoUI.Core.Models.KumikoSortDirection (forwarded, contained in KumikoUI.Kernel.Spike)
KumikoUI.Core.Models.KumikoSortDirection.Ascending = 1 -> KumikoUI.Core.Models.KumikoSortDirection (forwarded, contained in KumikoUI.Kernel.Spike)
...
```

(six `*REMOVED*` lines and six forwarded lines in all). After that, Core builds with no warnings. The 1.0.0-era entries that name `KumikoSortDirection` in other members' signatures (`KumikoColumn.SortDirection.get -> KumikoUI.Core.Models.KumikoSortDirection` and so on) did not change: the analyzer writes type names without the assembly.

At release, the forwarded lines move to Shipped and the `*REMOVED*` lines and their Shipped counterparts are deleted, as CONTRIBUTING.md already describes for other entries **(inferred; not run)**. Note that the `*REMOVED*` lines read like a removal to a reviewer even though nothing is removed for consumers. The CHANGELOG entry should say so.

## Package validation

Package validation runs in `dotnet pack` (`EnablePackageValidation` in `KumikoUI.Core.csproj`, baseline `1.0.0` from `Directory.Build.props`). The SDK skips it when its semaphore file is up to date, so before every run below where the inputs had not changed, `src/KumikoUI.Core/obj/Release/net10.0/Microsoft.NET.ApiCompat.ValidatePackage.semaphore` was deleted and the log was checked for the `RunPackageValidation` output.

### Negative control: move without forwards

```sh
# TypeForwards.cs moved out of the project; analyzer off so the build gets as far as pack
dotnet pack src/KumikoUI.Core/KumikoUI.Core.csproj -c Release -o $S/out/neg -p:KumikoTrackPublicApi=false
```

```text
error CP0001: Type 'KumikoUI.Core.Data.KumikoGridItemAttribute' exists on [Baseline] lib/net10.0/KumikoUI.Core.dll but not on lib/net10.0/KumikoUI.Core.dll
error CP0001: Type 'KumikoUI.Core.Models.KumikoSortDirection' exists on [Baseline] lib/net10.0/KumikoUI.Core.dll but not on lib/net10.0/KumikoUI.Core.dll
```

Exit code 1. Validation sees the move.

### Variant A: kernel as a separate package

```sh
dotnet pack spike/KumikoUI.Kernel.Spike/KumikoUI.Kernel.Spike.csproj -c Release -o $S/out/A
dotnet pack src/KumikoUI.Core/KumikoUI.Core.csproj -c Release -o $S/out/A -v:n
```

```text
RunPackageValidation:
  APICompat ran successfully without finding any breaking changes.
Build succeeded.
    0 Warning(s)
    0 Error(s)
```

The Core package contains `lib/net10.0/KumikoUI.Core.dll` and depends on the kernel at an exact version, because the repository's `KumikoPinSiblingPackageVersions` target (`Directory.Build.targets`) applies to it as it does to the other siblings:

```xml
<dependency id="KumikoUI.Kernel.Spike" version="[1.0.1-alpha.0.28]" exclude="Build,Analyzers" />
```

The kernel package validated too (no baseline, so only its own consistency checks). `KumikoUI.SkiaSharp`, packed against the spike Core, also printed `APICompat ran successfully without finding any breaking changes.` against its own 1.0.0 baseline. The MAUI and Uno packages were not packed **(unverified)**; their public API does not name either moved type (0 entries in their `PublicAPI` files).

### Variant B: kernel DLL inside the Core package

```sh
dotnet pack src/KumikoUI.Core/KumikoUI.Core.csproj -c Release -o $S/out/B -p:KumikoSpikeEmbedKernel=true -v:n
```

```text
APICompat ran successfully without finding any breaking changes.
```

The package has `lib/net10.0/KumikoUI.Core.dll` and `lib/net10.0/KumikoUI.Kernel.Spike.dll` and no dependencies. Both variants validate the same way. Variant B is only useful as a stage before the kernel gets its own package, and moving the DLL from one package to another later was not tested **(unverified)**.

### Strict mode

```sh
dotnet pack src/KumikoUI.Core/KumikoUI.Core.csproj -c Release -o $S/out/strict -p:EnableStrictModeForBaselineValidation=true
```

Strict mode also reports additions, so it fails on this branch because of the 1.1 work already on `main` (70 `CP0001`, 430 `CP0002`, one `CP0008` on `TextCellRenderer`, one `CP0009` on `KumikoColumn`). None of the 502 errors names `KumikoSortDirection` or `KumikoGridItemAttribute`, so strict mode treats the forwarded types as unchanged too. The repository does not use strict mode; this was only a second check.

## Binary compatibility

`LegacyLib` is compiled against `KumikoUI.Core` 1.0.0 and has `[KumikoGridItem]` on a public `Order` class, so the 1.0.0 generator emits accessors into `LegacyLib.dll` (`__KumikoAccessors_LegacyLib_Order` in its metadata). Its public methods take and return `KumikoSortDirection`, sort through `KumikoSource` and read `KumikoColumn.SortDirection`. `CompatApp` calls them, uses both types itself, and sorts its own `[KumikoGridItem]` row. It prints where each type is defined and exits non-zero on any failed check. Every case is in `spike/compat/run.sh`:

```sh
spike/compat/run.sh <repo> <scratch>
```

Restores for the spike package used `-p:KumikoCoreVersion=1.0.1-alpha.0.28 -p:RestoreAdditionalProjectSources=$S/out/<A|B> -p:RestorePackagesPath=$S/pkgs-<A|B>`, so the two variants (same version number) never share a package cache.

Output of a passing run (variant A, Native AOT):

```text
KumikoSortDirection is defined in: KumikoUI.Kernel.Spike
KumikoGridItemAttribute is defined in: KumikoUI.Kernel.Spike
KumikoUI.Core loaded: 1.0.0.0
PASS  1.0.0-compiled method with the moved enum in its signature
PASS  1.0.0-compiled code sorts through KumikoSource and reads KumikoColumn.SortDirection
PASS  typeof(KumikoGridItemAttribute) from 1.0.0 metadata is the same runtime type
PASS  the attribute applied in 1.0.0-compiled code is found by reflection
PASS  the app finds the attribute on the 1.0.0-compiled type
PASS  app-compiled sort with the moved enum
PASS  app-compiled [KumikoGridItem] row sorts through its generated accessors
Reflection property access supported: False
All checks passed.
```

`KumikoUI.Core loaded: 1.0.0.0` is the assembly version, which MinVer keeps at `major.0.0.0` for every 1.x build. The forward in Core names the kernel at `1.0.0.0` the same way.

### DLL swap without a restore

`CompatApp` and `LegacyLib` built against 1.0.0, then the spike `KumikoUI.Core.dll` and `KumikoUI.Kernel.Spike.dll` copied over the output:

```text
Unhandled exception. System.IO.FileNotFoundException: Could not load file or assembly 'KumikoUI.Kernel.Spike, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null'. The system cannot find the file specified.
```

Exit code 134. The app's `CompatApp.deps.json` does not list the new assembly, so the host does not load it from the app folder. With `CompatApp.deps.json` removed, all checks pass and both types report `KumikoUI.Kernel.Spike`. This is what the forward promises (the [type forwarding](https://learn.microsoft.com/dotnet/standard/assembly/type-forwarding) page describes dropping in the new assembly "and its companion assembly"); an app that updates through NuGet gets a matching `deps.json`, as the next rows show.

## Source generator, trimming and Native AOT

| Case | Result |
|---|---|
| 1.0.0 app and 1.0.0 library, DLLs swapped, `deps.json` unchanged | Fails: `FileNotFoundException` for `KumikoUI.Kernel.Spike` |
| 1.0.0 app and 1.0.0 library, DLLs swapped, `deps.json` removed | All checks pass |
| App restored against spike Core, variant A, JIT | All checks pass |
| Same, `PublishTrimmed=true`, `TrimMode=full`, self-contained `osx-arm64` | All checks pass; reflection fallback off; 0 IL warnings |
| Same, `PublishAot=true`, `osx-arm64` | All checks pass; reflection fallback off; 0 IL warnings |
| App restored against spike Core, variant B: JIT, trimmed, Native AOT | All checks pass in all three; 0 IL warnings |
| Control: 1.0.0 only, `PublishAot=true` | All checks pass |
| `eng/AotSmoke` on the spike branch (project references, `TreatWarningsAsErrors`), `dotnet publish -c Release -r osx-arm64` | Publishes with 0 IL warnings; prints `AOT smoke OK: 51 visible rows, 8+ distinct colors in the frame.` |
| `tests/KumikoUI.Core.Tests` | 4,361 passed, 5 skipped, 0 failed |
| `tests/KumikoUI.SourceGenerators.Tests`, unchanged | 9 of 10 failed, see below |
| `tests/KumikoUI.SourceGenerators.Tests`, kernel added to the test's references | 10 of 10 passed |
| `eng/DocsIdentifiers` | `0 problems` |

With the reflection fallback off (trimmed and AOT rows), the sorts can only work through generated accessors, so they show that accessors generated by the 1.0.0 generator in `LegacyLib.dll` and by the spike generator in `CompatApp` both register and bind.

### Source generator

The generator matches `[KumikoGridItem]` by its metadata name, not by its assembly, so it works unchanged when the attribute is forwarded. That holds as long as the compilation can resolve the forward. The generator tests build a compilation from the runtime's `System.*` assemblies plus `typeof(KumikoAccessorRegistry).Assembly.Location` only. That compilation sees a forward to an assembly it does not have:

```text
(19,2): error CS0246: The type or namespace name 'KumikoGridItemAttribute' could not be found
Failed!  - Failed:     9, Passed:     1, Skipped:     0, Total:    10
```

Adding `MetadataReference.CreateFromFile(typeof(KumikoGridItemAttribute).Assembly.Location)` fixes it. The same applies to anyone who references `KumikoUI.Core.dll` by file path instead of through the package **(inferred)**: after the split they need the new DLL as well. That is a build-time change for them, not a runtime break, but it belongs in the release notes.

### Toolchain note (not caused by the spike)

On this machine every `PublishAot` publish, including a new `dotnet new console` app, failed to link with `ld: library 'ssl' not found` and then `ld: library 'brotlienc' not found`. That comes from the locally installed SDK, not from KumikoUI. Setting `LIBRARY_PATH=/opt/homebrew/opt/openssl@3/lib:/opt/homebrew/lib` fixed the link and left only `ld` warnings about the dylibs' macOS deployment target. CI's macOS AOT job uses the official SDK and is not affected **(inferred)**.

## Results

| Question | Result |
|---|---|
| Package validation against 1.0.0, kernel as its own package | Passes, no suppressions |
| Package validation against 1.0.0, kernel inside the Core package | Passes, no suppressions |
| Same move without the forwards | Fails with `CP0001` for both types (control) |
| Members that stay in Core and name the moved enum | Not reported, in default or strict mode |
| Library compiled against 1.0.0, run against the new Core | Works under JIT, full trimming and Native AOT, once restore or `deps.json` includes the new assembly |
| Source generator | Works; compilations must reference the new assembly |
| Trimming and Native AOT analyzer warnings | None |
| `PublicAPI.Shipped.txt` of Core | Unchanged until the next release; changes go in `PublicAPI.Unshipped.txt` as `*REMOVED*` plus "forwarded" lines |
| Sibling version pin | The new dependency is pinned to the exact version, like the other KumikoUI packages |

## Recommendation

**Split in a 1.x minor; do not wait for 2.0 for this reason.** Moving shipped types behind type forwards passes package validation against 1.0.0 without suppressions and keeps binary compatibility, so under `docs/VERSIONING.md` it is not a breaking change. Conditions:

1. **Move closed sets of types.** The new lower assembly cannot reference Core, so a type moves only together with every type it uses, and XML doc `cref`s from moved types to Core types have to go. This is easy for enums, attributes and value types and hard for the kernel types C.1 names, which call into the grid engine **(inferred)**. Do a dependency inventory before choosing what moves in 1.1.
2. **Keep namespaces.** The forwards keep the full type name; a type that moves and is renamed or changes namespace is still a break.
3. **Ship the new assembly as its own package that Core depends on** (variant A), pinned to the exact version like the other siblings. Variant B validates too but leaves a second move for later.
4. **Record the move in the public API files** as above, and say in the CHANGELOG that the types moved, are forwarded, and that apps referencing `KumikoUI.Core.dll` by file need the new DLL as well. It is not a **Breaking:** entry.
5. **Update the tooling that lists KumikoUI assemblies:** the generator test references (done on the spike branch), the `eng/TypeNameCheck` invocations in CI (it reads the assemblies it is given, so the moved types would no longer be checked from Core alone) **(inferred)**, the publish workflow's package list, and `InternalsVisibleTo` grants if any moved type needs Core internals.
6. **Re-run this check on Windows** for the MAUI and Uno packages before release, since they are only validated in full there (CONTRIBUTING.md) **(unverified here)**.

Forwards are permanent in practice: an app compiled against 1.0.0 resolves the types through Core for as long as it runs on 1.x. They can be dropped only at 2.0, with a **Breaking:** entry.

## Unverified items

| # | Item | How to settle it |
|---|---|---|
| 1 | Packing and validating `KumikoUI.Maui` and `KumikoUI.Uno` against the spike Core. | Pack on Windows, as CI does. |
| 2 | Moving a type that depends on other Core types, or on Core internals. | Repeat the spike with a real kernel candidate once C.1 names one. |
| 3 | Moving the kernel DLL from the Core package (variant B) into its own package in a later release. | Pack both releases and update an app across them. |
| 4 | Moving the forwarded lines from Unshipped to Shipped at release. | Run `eng/update-public-api.sh` or the manual steps in CONTRIBUTING.md on the spike branch. |
| 5 | Windows and Linux runtime results; only `osx-arm64` was run. | CI's AOT smoke matrix runs `linux-x64`, `win-x64` and `osx-arm64`. |

## References

- Type forwarding in the common language runtime: https://learn.microsoft.com/dotnet/standard/assembly/type-forwarding
- `TypeForwardedToAttribute`: https://learn.microsoft.com/dotnet/api/system.runtime.compilerservices.typeforwardedtoattribute
- Baseline package validator: https://learn.microsoft.com/dotnet/fundamentals/apicompat/package-validation/baseline-version-validator
- Package validation diagnostic IDs (`CP0001`, `CP0002`, suppressions): https://learn.microsoft.com/dotnet/fundamentals/apicompat/diagnostic-ids
- Public API analyzer help (linked from RS0016 and RS0017): https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/PublicApiAnalyzers/PublicApiAnalyzers.Help.md
- Repository: `docs/VERSIONING.md`, `CONTRIBUTING.md` (package validation), `Directory.Build.props`, `Directory.Build.targets`, `src/KumikoUI.Core/KumikoUI.Core.csproj`, `src/KumikoUI.SourceGenerators/KumikoGridItemGenerator.cs`, `docs/research/control-suite-expansion.md` (D.3, D.4, unverified item 10).
