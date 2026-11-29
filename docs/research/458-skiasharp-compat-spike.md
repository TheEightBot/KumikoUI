# SkiaSharp version compatibility on Avalonia and Uno (spike #458)

KumikoUI pins one SkiaSharp version (`SkiaSharpVersion` 4.157.0, `Directory.Packages.props:17`). Does Avalonia (current stable 12.1.x, and 12.2.0) or Uno (the `Uno.Sdk` in `global.json`, 7.0.22) conflict with it at restore time or at run time, in the managed binding or in the native `libSkiaSharp`? And what should the Avalonia host milestone (milestone 9, `docs/suite/milestone-plan.md` section 2, "7 to 10. Host milestones", and the risk row in section 5) do about it?

- **Date:** 2026-11-29, at commit `a8d94bc` on `main`.
- **Machine:** Apple M4 Max, macOS 27.2 (Arm64), .NET SDK 10.0.403. Linux runs in the `mcr.microsoft.com/dotnet/sdk:10.0` container (Ubuntu 24.04.5) under OrbStack, on Arm64 natively and on x64 under emulation.
- **Spike code:** branch `spike/458-skiasharp-compat`, folder `spike/458-skiasharp/`. It is not part of the solution and is not meant to merge.
- **Labels:** **(inferred)** marks a conclusion drawn rather than observed or read in a source. **(unverified)** marks something that was not run. Every other statement comes from a command shown below, a package's `.nuspec`, this repository (cited as `path:line`), or a first-party source listed under [References](#references).

## Answer

- **Restore:** no conflict is reported. Restore and build of Avalonia 12.1.4 (and 12.2.0) with `KumikoUI.SkiaSharp` produce no NU1605, NU1608, NU1107 or any other NuGet warning. NuGet resolves the managed `SkiaSharp` to 4.157.0.
- **Managed binding:** no conflict observed. `Avalonia.Skia` 12.1.4 and 12.2.0 are compiled against `SkiaSharp` 3.119.0.0 and ran against the 4.157.0.0 assembly on macOS and Linux (raster rendering, Avalonia text, and a leased canvas drawn by KumikoUI).
- **Native library on Linux: a hard conflict.** `Avalonia.Skia` depends directly on `SkiaSharp.NativeAssets.Linux` 3.119.4 (and `HarfBuzzSharp.NativeAssets.Linux` 8.3.1.3 in 12.1.x). The managed `SkiaSharp` 4.157.0 does not depend on a Linux native package, so nothing lifts it: a Linux app gets the 4.157 managed binding with the 3.119 native library. SkiaSharp checks the native version on first use and throws. The exception is raised inside `Avalonia.Skia.PlatformRenderInterface`'s constructor, so **the whole Avalonia app fails to start on Linux**, not only the KumikoUI surface. This is silent at restore because the native package is a separate package ID with no version relation to `SkiaSharp`.
- **macOS and Windows:** no conflict at resolution. Avalonia pins no macOS or Windows native package, so `SkiaSharp` 4.157.0's own dependencies (`SkiaSharp.NativeAssets.macOS`/`.Win32` 4.157.0) win. macOS ran and passed. Windows was not run **(unverified)**.
- **The fix is cheap and already proven in this repository.** Referencing `SkiaSharp.NativeAssets.Linux` 4.157.0 (and `HarfBuzzSharp.NativeAssets.Linux` 14.4.0.200) lifts the natives, and the app runs on Linux Arm64 and x64. `KumikoUI.Uno` already does exactly this for Uno's desktop head (`src/KumikoUI.Uno/KumikoUI.Uno.csproj:88-106`).
- **Uno (Uno.Sdk 7.0.22 / Uno.WinUI 7.0.65):** no conflict. Uno 7 is itself on SkiaSharp 4 (4.156.0) and HarfBuzzSharp 14.4.0.100. The sample's desktop head resolves every SkiaSharp and HarfBuzzSharp package to KumikoUI's versions, builds, and draws the grid on Linux Arm64 and x64.

## Versions

### What each framework asks for

Read from the `.nuspec` files in the local NuGet cache (and, for Avalonia 12.1.6 and 12.2.0, from `https://api.nuget.org/v3-flatcontainer/avalonia.skia/<version>/avalonia.skia.nuspec`).

| Package | Depends on (Skia and HarfBuzz only) |
|---|---|
| `KumikoUI.SkiaSharp` 1.0.0 | `SkiaSharp` 4.157.0, `SkiaSharp.HarfBuzz` 4.157.0 |
| `SkiaSharp` 4.157.0 (`net10.0` group) | `SkiaSharp.NativeAssets.macOS` 4.157.0, `SkiaSharp.NativeAssets.Win32` 4.157.0. No Linux or WebAssembly native package |
| `SkiaSharp.HarfBuzz` 4.157.0 | `HarfBuzzSharp` 14.4.0.200, `SkiaSharp` 4.157.0 |
| `Avalonia.Skia` 12.1.4 (also 12.1.6) | `SkiaSharp` 3.119.4, `SkiaSharp.NativeAssets.Linux` 3.119.4, `SkiaSharp.NativeAssets.WebAssembly` 3.119.4, `HarfBuzzSharp` 8.3.1.3, `HarfBuzzSharp.NativeAssets.Linux` 8.3.1.3, `HarfBuzzSharp.NativeAssets.WebAssembly` 8.3.1.3 |
| `Avalonia.HarfBuzz` 12.1.4 | `HarfBuzzSharp` 8.3.1.3, `HarfBuzzSharp.NativeAssets.Linux` 8.3.1.3, `HarfBuzzSharp.NativeAssets.WebAssembly` 8.3.1.3 |
| `Avalonia.Skia` 12.2.0 (newest on nuget.org at the date above) | `SkiaSharp` 3.119.4, `SkiaSharp.NativeAssets.Linux` 3.119.4, `SkiaSharp.NativeAssets.WebAssembly` 3.119.4 |
| `Uno.Sdk` 7.0.22 | Default `SkiaSharpVersion` 4.156.0 (its `ReadMe.md` version table). For comparison, `Uno.Sdk` 6.5.31 defaults to 3.119.1 and 6.7.49 to 3.119.2 |
| `Uno.WinUI` 7.0.65 | `HarfBuzzSharp` 14.4.0.100 |
| `Uno.WinUI.Composition.Skia` 7.0.65 | `SkiaSharp` 4.156.0, `SkiaSharp.Skottie` 4.156.0 |
| `Uno.WinUI.Graphics2DSK` 7.0.65 | `SkiaSharp` 4.156.0 |

Newest stable SkiaSharp on nuget.org at the date above is 4.158.0; Avalonia has no release on SkiaSharp 4.

### What NuGet resolves

| App | `SkiaSharp` | `SkiaSharp.NativeAssets.Linux` | `.macOS` / `.Win32` | `.WebAssembly` | `HarfBuzzSharp` | `HarfBuzzSharp.NativeAssets.Linux` | Restore warnings |
|---|---|---|---|---|---|---|---|
| Avalonia 12.1.4 + `KumikoUI.SkiaSharp` 1.0.0 package | 4.157.0 | **3.119.4** | 4.157.0 | 3.119.4 | 14.4.0.200 | **8.3.1.3** | none |
| Avalonia 12.1.4 + `ProjectReference` to `src/KumikoUI.SkiaSharp` | 4.157.0 | **3.119.4** | 4.157.0 | 3.119.4 | 14.4.0.200 | **8.3.1.3** | none |
| Avalonia 12.2.0 + package | 4.157.0 | **3.119.4** | 4.157.0 | 3.119.4 | 14.4.0.200 | **8.3.1.3** | none |
| Avalonia 12.1.4 or 12.2.0 + package + `SkiaSharp.NativeAssets.Linux` 4.157.0 + `HarfBuzzSharp.NativeAssets.Linux` 14.4.0.200 | 4.157.0 | 4.157.0 | 4.157.0 | 3.119.4 | 14.4.0.200 | 14.4.0.200 | none |
| `samples/SampleApp.Uno`, `net10.0-desktop` (Uno.Sdk 7.0.22) | 4.157.0 | 4.157.0 | 4.157.0 | n/a | 14.4.0.200 | 14.4.0.200 | none |

The Uno desktop head also resolves `SkiaSharp.Skottie`, `SkiaSharp.SceneGraph` and `SkiaSharp.Resources` at 4.156.0 (from `Uno.WinUI.Composition.Skia`), and `SkiaSharp.Views.Uno.WinUI` at 4.157.0. Same major, same native library, so no conflict **(inferred; SkiaSharp's check accepts any native version in `[157.0, 158.0)`, see below)**.

Why NuGet picks these: the managed `SkiaSharp` is a cousin dependency (3.119.4 from Avalonia, 4.157.0 from KumikoUI), and NuGet takes the lowest version that satisfies every constraint, 4.157.0 ([NuGet dependency resolution](#ref-nuget-resolution), "Cousin dependencies"). That is an upgrade, so no NU1605. Nothing else in the graph constrains `SkiaSharp.NativeAssets.Linux`, so the only request, Avalonia's 3.119.4, is used. NuGet has no notion that a native package must match the managed one, so it cannot warn.

## Commands and outcomes

### Avalonia spike

`spike/458-skiasharp/AvaloniaSpike` is a .NET 10 console app with `Avalonia`, `Avalonia.Desktop`, `Avalonia.Headless`, `Avalonia.Themes.Fluent` and `Avalonia.Fonts.Inter`. A `Control` adds an `ICustomDrawOperation`. Its `Render` gets `ISkiaSharpApiLeaseFeature` from the `ImmediateDrawingContext`, leases the canvas, wraps `lease.SkCanvas` in KumikoUI's `SkiaDrawingContext`, and draws a red and a blue rectangle and the text `Kumiko 👍🏽`. The emoji modifier sequence goes through `GlyphShaper` (HarfBuzz) in `KumikoUI.SkiaSharp`. This is the drawing path the Avalonia docs show ([Avalonia custom rendering](#ref-avalonia-custom)). Below it an Avalonia `TextBlock` exercises Avalonia's own text stack.

Before Avalonia starts, the app prints the loaded `SkiaSharp` assembly version, the SkiaSharp version `Avalonia.Skia` and `KumikoUI.SkiaSharp` were compiled against, `SkiaSharpVersion.Native`, `SkiaSharpVersion.NativeMinimum`, `SkiaSharpVersion.CheckNativeLibraryCompatible(false)`, and whether a HarfBuzz buffer can be created. In `headless` mode it runs Avalonia.Headless with real Skia drawing (`UseHeadlessDrawing = false`), captures the frame with `CaptureRenderedFrame`, and checks pixels: red on the left, blue on the right, dark text pixels in the Kumiko text band and in the `TextBlock` band. Exit code 0 means every check passed.

The spike folder has its own empty `Directory.Build.props`/`.targets` and turns central package management off, so the repository's build settings do not apply to it. Project properties: `KumikoSource=Package|Project`, `AvaloniaVersion`, `KumikoFixLinux=true|skia-only`.

```sh
# macOS, from spike/458-skiasharp/AvaloniaSpike
dotnet restore -v n                       # no NuGet warnings
dotnet build                              # 0 errors; 2 CS0618 warnings in the spike's own code (Bitmap.Save overload)
dotnet list package --include-transitive  # versions in the table above
dotnet run --no-build -- headless <out-dir>
dotnet build -p:KumikoSource=Project      # ProjectReference variant; project.assets.json checked for the same versions
dotnet run --no-build -- headless <out-dir>

# Linux, from the repository root
docker run --rm -v "$PWD":/repo -w /repo mcr.microsoft.com/dotnet/sdk:10.0 \
  bash spike/458-skiasharp/run-linux.sh [-p:KumikoFixLinux=true] [-p:AvaloniaVersion=12.2.0]
# add --platform linux/amd64 or linux/arm64 to pick the architecture
```

`run-linux.sh` installs `fontconfig` and `fonts-dejavu-core`, copies the spike to `/tmp` so the container's `obj`/`bin` never mix with the host's, restores, lists the resolved Skia and HarfBuzz packages, builds, and runs headless. It uses the 1.0.0 package. The `ProjectReference` variant was run on macOS only; its resolved versions are identical (table above).

### Avalonia results

| OS | Variant | `SkiaSharpVersion.Native` / check | Result |
|---|---|---|---|
| macOS 27.2 Arm64 | 12.1.4, package | 157.0 / compatible | **Pass.** Lease feature present, 1 lease per frame, Kumiko rectangles and shaped emoji drawn, Avalonia text drawn |
| macOS 27.2 Arm64 | 12.1.4, `ProjectReference` | 157.0 / compatible | **Pass**, same pixels |
| Ubuntu 24.04 Arm64 | 12.1.4, package | check throws | **Fail at startup:** `InvalidOperationException: The version of the native libSkiaSharp library (119.0) is incompatible with this version of SkiaSharp. Supported versions of the native libSkiaSharp library are in the range [157.0, 158.0).` |
| Ubuntu 24.04 x64 (emulated) | 12.1.4, package | check throws | **Fail at startup**, same exception |
| Ubuntu 24.04 Arm64 | 12.2.0, package | check throws | **Fail at startup**, same exception. Stack: `SkiaSharpVersion.CheckNativeLibraryCompatible` ← `Avalonia.Skia.PlatformRenderInterface..ctor` ← `SkiaPlatform.Initialize` ← `UseSkia` |
| Ubuntu 24.04 Arm64 | 12.1.4, package, both Linux natives lifted | 157.0 / compatible | **Pass** |
| Ubuntu 24.04 x64 (emulated) | 12.1.4, package, both Linux natives lifted | 157.0 / compatible | **Pass** |
| Ubuntu 24.04 Arm64 | 12.2.0, package, both Linux natives lifted | 157.0 / compatible | **Pass** |
| Ubuntu 24.04 x64 (emulated) | 12.1.4, package, only `SkiaSharp.NativeAssets.Linux` lifted (HarfBuzz native left at 8.3.1.3) | 157.0 / compatible | **Pass** (see the HarfBuzz note) |
| Windows | any | — | **Not run (unverified)** |

On Linux the emoji drew as missing-glyph boxes because the container has no emoji font. That is a font-availability matter, not a version one: the same text shaped and drew in color on macOS.

**How SkiaSharp checks the native library.** On first use, the managed binding reads the native version and accepts only `[NativeMinimum.Major, NativeMinimum.Major + 1)`, throwing otherwise; for 4.157.0 that is `[157.0, 158.0)` ([SkiaSharpVersion.cs](#ref-skiasharp-version)). So any 4.157.x native passes and every 3.x native fails. It is a hard failure, not a warning.

**HarfBuzz.** With the HarfBuzz native left at 8.3.1.3 under the 14.4.0.200 managed binding, a HarfBuzz buffer was created and Avalonia's text drew. HarfBuzzSharp printed no version check **(inferred: it has none comparable to SkiaSharp's)**. Shaping an emoji sequence through `GlyphShaper` against the 8.3 native was not exercised, because there was no emoji font in the container **(unverified)**. A managed 14.x binding over an 8.x native is not a supported pairing **(inferred)**, so the host should lift this native too, as `KumikoUI.Uno` does.

**Real window on macOS.** `dotnet run -- desktop` (Avalonia.Native window, Metal) failed before any drawing with `Avalonia.Native was not able to start the RenderTimer. Native error code is: -6661`, and `screencapture` reported `could not create image from display`. The session that ran the spike had no access to a display **(inferred from both tools failing the same way)**. This is an environment limit, not a version finding. The GPU path was therefore not exercised on any OS **(unverified)**; see [Not verified](#not-verified).

### Uno

The repository already proves the Uno case, and the spike only records versions and adds a Linux run:

- `samples/SampleApp.Uno` takes `SkiaSharpVersion` from `Directory.Packages.props` for Uno's implicit SkiaSharp group and references the HarfBuzz natives per head (`samples/SampleApp.Uno/SampleApp.Uno.csproj:61-99`).
- `KumikoUI.Uno` references `SkiaSharp.NativeAssets.Linux` and `HarfBuzzSharp.NativeAssets.Linux` on the desktop head and the WebAssembly natives on the browser head (`src/KumikoUI.Uno/KumikoUI.Uno.csproj:88-115`).
- CI builds the sample's desktop head on macOS (`.github/workflows/ci.yml:465`, step "Build sample — desktop" at line 498). CI does not run it.

```sh
dotnet restore samples/SampleApp.Uno/SampleApp.Uno.csproj               # no NuGet warnings
# versions read from samples/SampleApp.Uno/obj/project.assets.json, target net10.0-desktop (table above)
dotnet build samples/SampleApp.Uno/SampleApp.Uno.csproj -f net10.0-desktop   # Debug; succeeded
docker run --rm [--platform linux/arm64|linux/amd64] -v "$PWD":/repo -w /repo \
  mcr.microsoft.com/dotnet/sdk:10.0 bash spike/458-skiasharp/run-uno-linux.sh
```

`run-uno-linux.sh` starts Xvfb, runs the built desktop head with `dotnet SampleApp.Uno.dll`, waits 25 seconds, and screenshots the display with `xwd`.

| OS | Result |
|---|---|
| Ubuntu 24.04 Arm64, X11 under Xvfb | **Pass.** App running after 25 s, no SkiaSharp exception in the log, the "All Components" grid drawn (headers, rows, summaries, totals) |
| Ubuntu 24.04 x64 (emulated), X11 under Xvfb | **Pass**, same |
| macOS desktop head | Built; not run, for the same display reason as Avalonia **(unverified)**. It resolves the same 4.157.0 macOS natives, so no mismatch is expected **(inferred)** |
| Windows (WinAppSDK and Skia desktop heads) | **Not run (unverified)** |

Two side observations, not acted on (this spike does not change shipping projects):

- Some comments describe Uno 6. `Directory.Packages.props:12` says Uno "would otherwise default to 3.x", and `src/KumikoUI.Uno/KumikoUI.Uno.csproj:88-105` says Uno's runtime packages pull `SkiaSharp.NativeAssets.Linux` at 3.x and the HarfBuzz Linux native at 8.3.x. With Uno.Sdk 7.0.22 the default is 4.156.0, and no Uno 7.0.65 package in the cache depends on a Linux native package **(inferred from the nuspecs listed above; the explicit references are still right, because they keep every head on exactly `SkiaSharpVersion`)**.
- A local `dotnet build -c Release -f net10.0-desktop` of the sample failed with `UNOB0019` (the DevServer package in an optimized build); Debug built. CI builds it in Release, so CI presumably sets something the local command did not **(unverified)**.

## Options for Avalonia

The conflict is in one place: Avalonia's direct dependency on 3.x Linux (and WebAssembly) natives, which nothing in KumikoUI's graph overrides.

| Option | What it means | Cost | Verdict |
|---|---|---|---|
| **A. `KumikoUI.Avalonia` references the natives at `SkiaSharpVersion`** | The host package depends on `SkiaSharp.NativeAssets.Linux` 4.157.0 and `HarfBuzzSharp.NativeAssets.Linux` 14.4.0.200, and on the WebAssembly natives if the browser target is in scope. They are cousins of Avalonia's 3.119.4/8.3.1.3, so NuGet picks the higher, with no downgrade warning. This is the `KumikoUI.Uno` pattern | Low: a few `PackageReference` lines, one CI job that runs the host on Linux, and a package-contents check. The real cost is that every Avalonia app using KumikoUI runs Avalonia's renderer on SkiaSharp 4, which Avalonia does not ship with. Third-party Avalonia libraries compiled against SkiaSharp 3 get the same binary compatibility question **(inferred)** | **Recommended.** Verified on Linux Arm64 and x64 and macOS for the raster path |
| B. Version range on `KumikoUI.SkiaSharp` (for example `[3.119.4, )`) | Let the app pick the major | Does not help. `KumikoUI.SkiaSharp` is compiled against the SkiaSharp 4 reference assembly, the MAUI and Uno hosts need 4, and with a range NuGet still picks the lowest version satisfying all constraints, which is 4.157.0 when MAUI or Uno is in the graph and 3.119.4 otherwise. The 3.119.4 case would need KumikoUI to compile and test against SkiaSharp 3 too. It does not touch the native packages at all | Rejected |
| C. Two SkiaSharp majors (a second package, for example built against SkiaSharp 3) | Ship a SkiaSharp 3 build of `KumikoUI.SkiaSharp` for Avalonia | High: NuGet cannot choose a dependency by host framework within one TFM (`net10.0`), so it needs a second package ID, `#if` around any API that differs, a second test matrix, and a second set of public API files. It also strands Avalonia users on SkiaSharp 3 fixes | Rejected unless option A fails on a GPU backend |
| D. Binding redirects | — | Not applicable: .NET 10 has no binding redirects, and the managed side already works (Avalonia.Skia compiled against 3.119.0.0 ran on 4.157.0.0). The failure is the native library, which no managed redirect touches | Not an option |
| E. Wait for Avalonia to move to SkiaSharp 4 | Design the host after Avalonia ships on SkiaSharp 4 | Unknown wait: 12.2.0, the newest release, is still on 3.119.4. Blocks milestone 9 | Not needed; revisit when Avalonia moves, then drop option A's explicit references |
| F. Document it and let apps add the natives | — | Near zero for KumikoUI, but every Linux app that forgets crashes at startup, in Avalonia's own initialization, with an error that does not mention KumikoUI | Rejected |

## Recommendation for the Avalonia host milestone

Design milestone 9 on SkiaSharp 4 with option A: `KumikoUI.Avalonia` depends on `KumikoUI.SkiaSharp` and also on `SkiaSharp.NativeAssets.Linux` and `HarfBuzzSharp.NativeAssets.Linux` at the repository's `SkiaSharpVersion` and HarfBuzzSharp version (plus the WebAssembly natives if the browser target is in scope), exactly as `KumikoUI.Uno` does for its desktop and browser heads. The drawing path itself is not a risk: a custom draw operation leasing the Skia canvas draws KumikoUI's `SkiaDrawingContext` correctly against Avalonia 12.1.4 and 12.2.0.

Fold these into the milestone's existing issues (`docs/suite/milestone-plan.md`, section 2, "7 to 10"):

1. **"Project, package, CI job and build recipe":** add the native references with a comment naming this spike; add a CI job that runs a headless Avalonia check on `ubuntu-latest` (the spike's `headless` mode is enough), since only a run catches this; and extend the package-contents check to assert the native dependency versions.
2. **"Base control on the host kit: Skia surface (software and GPU)":** verify the GPU backends with a real window on each OS: Metal on macOS, the Windows GPU path, and OpenGL or Vulkan on Linux. Only raster was run here, and the GPU path is where Avalonia's SkiaSharp 3-compiled code meets more of the SkiaSharp 4 API surface.
3. **"Verification pass and support matrix update":** record Windows, macOS and Linux from real windows, and Avalonia's browser and mobile targets separately.
4. Replace the risk row "SkiaSharp version conflict on Avalonia" (section 5) with: "Resolved by referencing the Linux and WebAssembly natives at `SkiaSharpVersion` (spike #458); revisit when Avalonia ships on SkiaSharp 4."

## Not verified

- **Windows**, for both Avalonia and Uno. Nothing was run there. Avalonia pins no Windows native package and `SkiaSharp.NativeAssets.Win32` resolves to 4.157.0, so no native mismatch is expected **(inferred)**. To verify: on Windows x64 and Arm64, run `dotnet run --project spike/458-skiasharp/AvaloniaSpike -- headless .` (exit code 0) and `-- desktop .` (a window appears; `avalonia-desktop-rtb.png` passes the pixel check), and run the Uno sample's desktop and WinAppSDK heads.
- **A real window and the GPU path** on any OS, for Avalonia: the session had no display, so the Metal (macOS), Windows GPU and Linux OpenGL or Vulkan backends were not exercised with SkiaSharp 4 under Avalonia.Skia 12. To verify: run the spike's `desktop` mode on each OS from an interactive session.
- **Avalonia on WebAssembly, Android and iOS.** The WebAssembly native is pinned by Avalonia at 3.119.4 too, so the same mismatch is expected there **(inferred)**; the mobile natives come from `SkiaSharp` 4.157.0's own TFM-specific dependencies, so no mismatch is expected **(inferred)**.
- **HarfBuzz 14.x managed over the 8.3 native** when shaping emoji through `GlyphShaper` (no emoji font in the container). Moot if the host lifts the HarfBuzz native, as recommended.
- **Uno on macOS and Windows** were not re-run in this spike.
- **Linux x64** ran under emulation on an Arm64 host, not on x64 hardware.

## References

- <a id="ref-nuget-resolution"></a>NuGet dependency resolution, "Dependency resolution rules": https://learn.microsoft.com/nuget/concepts/dependency-resolution
- <a id="ref-avalonia-custom"></a>Avalonia docs, custom rendering ("direct access to the SkiaSharp canvas" through `ICustomDrawOperation`, which "bypasses Avalonia's scene graph caching"): https://docs.avaloniaui.net/docs/graphics-animation/custom-rendering. The page's sample references `Avalonia.Skia` 11.2 and SkiaSharp 2.88 and does not state which SkiaSharp version Avalonia itself uses.
- <a id="ref-skiasharp-version"></a>SkiaSharp, `binding/SkiaSharp/SkiaSharpVersion.cs` (native version range and the exception text): https://github.com/mono/SkiaSharp/blob/main/binding/SkiaSharp/SkiaSharpVersion.cs
- Package metadata: the `.nuspec` files of `Avalonia.Skia`, `Avalonia.HarfBuzz`, `Avalonia.Desktop`, `SkiaSharp`, `SkiaSharp.HarfBuzz`, `Uno.WinUI`, `Uno.WinUI.Composition.Skia` and `Uno.WinUI.Graphics2DSK` at the versions in the tables, and `Uno.Sdk` 7.0.22 `ReadMe.md`; nuget.org version index: `https://api.nuget.org/v3-flatcontainer/<id>/index.json`.
