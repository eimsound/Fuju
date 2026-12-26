# Delivery

This part of the architecture covers how Fuju reaches an application. It describes the NuGet packages and how they are
built, the MSBuild project SDK `Fuju.Sdk` and how it chooses a platform, the native library packages, the `dotnet new`
template, the packaging command that turns a published executable into an artefact for each system, the publish
defaults and release optimisation, the design of the testing library `Fuju.Testing`, the licence and third-party
notices, and the end-to-end scripts that check all of it from outside the repository. It is part of the
[architecture document](../architecture.md), whose principles and coding rules apply here. The build files named below
are the specification; their header comments say more than this summary.

## Packages and Fuju.Sdk

### The packages

`dotnet pack` of a solution writes the framework's packages to `artifacts/package/release/`. Nothing is packable
unless its project says so (`IsPackable` is false in `Directory.Build.props`), so samples, tests and tools never pack.
`LicenceTests.TheFrameworkPackagesShareOneVersionAndCarryTheLicenceNoticesAndReadme` evaluates the solutions'
projects under `src/` and checks which ones pack.

| Package | Project | What it holds |
|---|---|---|
| `Fuju` | `src/Fuju` | The core assembly; the source generators and analyzers under `analyzers/dotnet/cs`; the core's build files (below), including `Fuju.ReleaseOptimisation.props` and `release-instruction-set-message.c` |
| `Fuju.Fluent` | `src/Fuju.Fluent` | Fluent Design 2: the Fluent tokens, the Fluent design and controls, and `Fuju.Fluent.targets` (the usings; in an application, a module initializer that installs the design before its code runs) |
| `Fuju.Apple` | `src/Fuju.Apple` | The macOS platform and its build files (direct binding, the `.app` packaging) |
| `Fuju.Windows` | `src/Fuju.Windows` | The Windows platform and its build files (direct binding, the executable's resources, packaging) |
| `Fuju.Linux` | `src/Fuju.Linux` | The Linux platform and its build files (direct binding, lld, the application id, the instruction-set message, the tarball and Flatpak packaging) |
| `Fuju.Android` | `src/Fuju.Android` | The Android platform and its build files (direct binding, the icon, the document types, the manifest's additions) |
| `Fuju.iOS` | `src/Fuju.iOS` | The iOS platform and its build files (direct binding, the window scenes, the icon, the document types) |
| `Fuju.Web` | `src/Fuju.Web` | The browser (WebAssembly) platform, its host page, JavaScript, default font and build files (the native link into `dotnet.native.wasm`, the static-site packaging) |
| `Fuju.Testing` | `src/Fuju.Testing` | The testing library (see "Fuju.Testing's design") and `Fuju.Testing.props` |
| `Fuju.Icons.Fluent` | `src/Fuju.Icons.Fluent` | Microsoft's Fluent UI System Icons as vector paths |
| `Fuju.Sdk` | `src/Fuju.Sdk` | The MSBuild project SDK: `Sdk/Sdk.props`, `Sdk/Sdk.targets`, `Sdk/Fuju.Platform.Selection.targets` and the generated `Sdk/Fuju.Sdk.Version.props`; no assembly |
| `Fuju.Templates` | `src/Fuju.Templates` | The `dotnet new fuju` template; no assembly |
| `Fuju.Native.<rid>` | `src/Fuju.Native` | Fuju's native library for one runtime identifier (`osx-arm64`, `win-x64`, `linux-x64`, `linux-arm64`, `android-arm64`, `android-x64`, `ios-arm64`, `iossimulator-arm64`, `browser-wasm`; see below); no assembly |

What every package has in common is in `src/Fuju.Pack.targets`, which the root `Directory.Build.targets` imports for
every packable project:

- **Metadata.** Authors, project and repository URLs (`github.com/eimsound/Fuju`), the copyright, the licence
  expression `Apache-2.0`, the commit the package was built from (`RepositoryCommit`), and release notes that link
  to the commits up to it. Each project gives its description, whose first sentence says what the package is for
  and whether an application references it itself, and its tags.
- **Root files.** `LICENSE`, `NOTICE`, `THIRD-PARTY-NOTICES` and a `README.md` written while packing from
  `src/Fuju.PackageReadme.md`, with the package's id and description filled in and the snippet comments left out
  (target `FujuWritePackageReadme`). It is the page nuget.org shows for every package: what Fuju is, its code and a
  screenshot, how an application starts, and which package is which. Its links are absolute and its image is on
  `raw.githubusercontent.com`, one of the hosts nuget.org shows images from. They point at the files of what was
  packed: the tag in `FujuSourceTag` (which the release workflow sets when a version tag started it), else the commit,
  else `main`, so a version's page shows that version's documentation.
- **Build files.** Everything in a project's `build/` directory ships under `buildTransitive/`, so that executables
  which reference the package directly or through another project import it. NuGet imports the file named after the
  package, which imports the others.

### Versions

The framework has one version, which applies only to projects under `src/` (`Directory.Build.props`): `0.1.0-dev`
for a local pack, `-p:VersionSuffix=preview.1` for a preview, `-p:FujuRelease=true` for a release (`0.1.0`).
Samples and tests keep the SDK's default version. `Fuju.Sdk` records the version it was packed with in
`Fuju.Sdk.Version.props`, so an application that names `Fuju.Sdk/<version>` references framework packages of the
same version. An application can override it with `FujuVersion`. See
`TheFrameworkPackagesShareOneVersionAndCarryTheLicenceNoticesAndReadme` and
`PublishDefaultsAndTheTestingSwitchComeFromTheFrameworksBuildFiles`.

### Symbols, source link and determinism

- **Symbols** ship as a `.snupkg` beside each package that has an assembly, with portable PDBs.
- **Deterministic paths** apply while packing (`_IsPacking`): paths in PDBs and compiled code start at `/_/` instead of the checkout's path (`PathMap`).
- **Source link** maps `/_/` to `https://raw.githubusercontent.com/eimsound/Fuju/<commit>/`, written by Fuju's own
  target (`FujuWriteSourceLink`). The SDK's own source link is off, because it needs git; Fuju's works from the commit given. The commit comes from `-p:FujuSourceRevisionId=…`, or
  from `git rev-parse HEAD` where the build runs in a git checkout. Without either, a package has no commit and no
  source link. `tools/delivery/e2e-macos.sh` checks that the symbols carry the source link (to a fixed revision, which
  it packs with); the release workflow checks that every package's symbols link to the commit it was packed from.
- **Determinism within one system.** The same commit packed from two checkouts on one machine gives a byte-identical
  `Fuju.dll`; `e2e-macos.sh` checks this. The checkout path must be a real path, not reached through a symbolic link.
- **Not across systems.** IL and metadata agree, but the SDK writes its generated sources and the documentation file
  with the system's line endings, which changes the PDB checksums and so the identity the assembly records. **The rule:** the packages of the platform-independent assemblies are packed on
  one system: the release workflow packs them on Linux x64, and on the other systems only platform packages and
  `Fuju.Native.<rid>` packages (the comment at the top of `src/Fuju.Pack.targets`; the `pack` job of
  `.github/workflows/release.yml`).

### Fuju.Sdk and platform selection

An application outside the repository starts its project with `<Project Sdk="Fuju.Sdk">` and pins the SDK's version
in `global.json` (`msbuild-sdks`). `Fuju.Sdk` is `Microsoft.NET.Sdk` (`Microsoft.NET.Sdk.WebAssembly` when the build
is for the browser: `FujuPlatform` `browser` or a `browser*` runtime identifier, where `browser-wasm` becomes the
runtime identifier if none is set) plus two things:

- **Defaults** (`Sdk/Sdk.props`, imported before the project, so the project can override each):
  `TargetFramework` `net11.0`, `OutputType` `WinExe` (a GUI-subsystem executable on Windows, the same as `Exe`
  elsewhere; `Exe` for the browser), `PublishAot` (false for the browser), invariant
  globalization, `UseSystemResourceKeys`, no event source, metrics or debugger support, and
  `AppleMinOSVersion` 27.0. Time zones are left as .NET has them: `InvariantTimezone` would make local time UTC.
  `Fuju.Platform.Selection.targets` adds what the platform the build is for needs: for Android and iOS, `Exe` in
  place of `WinExe`, `SupportedOSPlatformVersion` 30.0 (Android) or 27.0 (iOS), Native AOT in Release only, no
  Android resource designer, and none of the workloads' implicit usings (`Android.Widget`, `UIKit` and the like); for
  the browser, `Exe`, `WasmBuildNative` and, in Release, `RunAOTCompilation`.
- **Package references** (`Sdk/Sdk.targets`): `Fuju`, `Fuju.Fluent` (`FujuFluent=false` leaves it out), exactly one
  platform package, and `Fuju.Native.<rid>`, all at `FujuVersion`. An Android or iOS build without a runtime
  identifier references the native packages of every identifier in `RuntimeIdentifiers` (all of `android-arm64` and
  `android-x64`, or `ios-arm64` and `iossimulator-arm64`, when that is empty). `FujuPlatformPackage` (with `FujuPlatformPackageVersion`, which it requires) replaces Fuju's
  platform package with one built outside Fuju, for whatever platform the build is for; in a project that builds for
  several runtime identifiers, `FujuPlatformPackagePlatform` (`browser`, say) limits it to that platform, and the
  others keep Fuju's; a value that is not one of the six platform names stops the build. A version or platform set
  without the package draws a warning (FUJU1001, `docs/diagnostics.md`). `FujuReferencePackages=false` adds none; `FujuNativePackage=false` leaves out the native package (the
  application then must not draw SVG, and must set `FujuAccessibility=false`: otherwise the executable stops before it
  compiles, `_FujuCheckNativeLibrary` in `Fuju.targets`; the comment says it is not allowed on Linux, whose platform
  needs the library, but with accessibility off nothing checks it). A build
  for which no platform package exists stops with an error (`_FujuCheckSdkPlatform`).

**The platform rule** is the one the `[Main]` generator uses to choose the platform type
(`src/Fuju.Generators/EntryPoint`), written once in `src/Fuju.Sdk/Sdk/Fuju.Platform.Selection.targets`:
`FujuPlatform` if set (`macos`, `windows`, `linux`, `android`, `ios` or `browser`); else the runtime identifier
(`win*` Windows, `osx*` macOS, `linux-bionic*` and `android*` Android, `ios*` iOS, other `linux*` Linux, `browser*`
the web) or the target framework's platform (`-android`, `-ios`); else the system the build runs on. The same file is
imported by `src/Fuju.Platform.targets`, which applications inside the repository import and which adds a project
reference instead of a package reference. Either way an unsupported platform is a build error. Tests:
`ThePlatformFollowsTheEntryPointGeneratorsRule`, `PublishDefaultsAndTheTestingSwitchComeFromTheFrameworksBuildFiles`,
`TheSdkReferencesTheCoreFluentAndExactlyOnePlatformPackage`, `TheSdkConfiguresMobileTargets`,
`TheSdkConfiguresWebTarget`, `TheSdkAcceptsAThirdPartyPlatformPackageAndRequiresItsVersion`.

The choice is made in an SDK rather than in a package's build file because NuGet imports a package's build files only
after restore. An SDK is evaluated before restore, and restore evaluates the project with the same global properties
as the build that follows: `dotnet publish -r win-x64` restores the Windows package, and `dotnet run` on a Mac
restores the macOS one.

### The core's build files

`src/Fuju/build/` ships as the Fuju package's `buildTransitive/`. In the repository, `src/Fuju.Platform.targets` and
the root `Directory.Build.targets` import the same files.

- `Fuju.props` imports `Fuju.Generators.props`, which passes the generators the build properties they read.
- `Fuju.targets` links the native library, imports the publish defaults, sets the testing switch off outside test
  projects, turns the feature switch `Fuju.OpenFiles.IsSupported` on only where the project declares
  `FujuDocumentType` items (the kinds of file the application opens, which each platform's build file declares to
  its system), and defines the packaging command. It documents these properties:

| Property | Default | Effect |
|---|---|---|
| `FujuSvgText` | true | false links the native library's variant without resvg's `<text>` support (`<text>` is not drawn), about 1.2 to 1.4 MB smaller for an application that draws SVG (`native/README.md`) |
| `FujuAccessibility` | true | false sets the feature switch `Fuju.Accessibility.IsSupported` to a trimmed constant false: no semantic tree, no AccessKit, no platform adapters in the binary |
| `FujuColorGlyphs` | true | false sets the feature switch `Fuju.ColorGlyphs.IsSupported` to a trimmed constant false: no colour glyph cache and no colour rasteriser of any text system in the binary; emoji keep their advances but are blank (about 9 KB on macOS, 14 KB on Windows, 209 KB on Linux) |
| `FujuSceneRendering` | true | false sets the feature switch `Fuju.SceneRendering.IsSupported` to a trimmed constant false: windows paint exclusively through `IPaintSink`, and scene rendering (`Scene`, atlases, damage tracking, path tessellation) trims away |
| `FujuPackage` | | true packages after publishing (see "The packaging command") |

While `FujuAccessibility` is true, `FujuNativeRequired` defaults to true, so a build for macOS or Windows stops with
the `native/build.sh` command when the native library has not been built (`native/build/Fuju.Native.targets`,
target `FujuNativeCheck`). On Linux, Android and the web the library is always required. Outside the repository an
executable that requires the library and received no `Fuju.Native.<rid>` package for its runtime identifier stops
before it compiles (target `_FujuCheckNativeLibrary`), rather than failing only at the Native AOT link.

### `Fuju.Native.<rid>`

`src/Fuju.Native/Fuju.Native.csproj` packs `native/out/<target>/` (made by `native/build.sh`; see "The native library"
in the platforms document) as `Fuju.Native.<rid>`, together with `native/out/variants/<target>-notext/`, the build
files `native/build/Fuju.Native.targets`, `Fuju.Native.Archives.targets`, `link-shared.ps1`, and
`Fuju.Native.Package.targets` renamed to the
package's id.

- `dotnet pack src/Fuju.Native` packs the build machine's identifier; `-p:FujuNativeRid=linux-x64` packs another, if
  `native/out` has it. The project is not packable (and says so in the build output) when the library has not been
  built for the identifier. `dotnet pack` of a solution therefore packs only the build machine's identifier.
- **The package acts only for its own identifier.** Its build file reads the identifier from its own file name and
  imports `Fuju.Native.targets` only when the executable is built for that identifier: the build's runtime
  identifier, or the SDK's own when there is none, as under `dotnet run`. Packages for several identifiers can
  therefore be referenced together.
- **What it does.** Under Native AOT it links the archive statically (`DirectPInvoke fuju_native`,
  `NativeLibrary`, the system libraries of `linker-args.txt`), and the linker keeps only the functions the
  application calls. For JIT runs on the desktop it links the archive once into a shared library next to the program
  (`libfuju_native.dylib` with `clang` on macOS, `fuju_native.dll` through `link-shared.ps1` on Windows,
  `libfuju_native.so` with `cc` on Linux). On Android the package carries a prelinked `libfuju_native.so`, which goes
  into the APK (`AndroidNativeLibrary`); an iOS build without Native AOT links the archive into
  `libfuju_native.dylib`, which the bundle carries; for `browser-wasm` the archive is a `NativeFileReference` linked
  into `dotnet.native.wasm`.
- **The x64 baseline is checked when packing.** For `win-x64` and `linux-x64`, target `FujuCheckNativeInstructionSet`
  refuses to pack unless the `rustflags` line of every manifest (the main library and the `-notext` variant) contains
  `-Ctarget-cpu=x86-64-v3`. It refuses a library left over from an older build.
- Every application references the package of its identifier, because the core itself calls the library for SVG
  (through resvg), for AccessKit while accessibility is on, and on Linux for the image decoders, and the Linux,
  Android and web platforms call it for HarfRust (and Linux and Android for wgpu). The macOS and Windows libraries
  carry HarfRust too, with its colour glyph painting, for a platform package's HarfRust text system in a sink window
  beside the application's own; iOS's does not.

### Native archives in a component package

For a native function declared with `[LibraryImport("acme_codec")]`, put this in the component's
`build/<PackageId>.targets` and pack it as `buildTransitive/<PackageId>.targets` alongside an `out/` tree
at the root of the package.

```xml
<Project>
  <ItemGroup>
    <FujuNativeArchive Include="acme_codec" Root="$(MSBuildThisFileDirectory)../out" />
  </ItemGroup>
</Project>
```

`Include` is the module name used by managed imports on every system. Give each module a unique name and its
own root. `Root` names the directory **above** the target directories, with or without a trailing slash.
A relative path starts at the consuming project, so use `$(MSBuildThisFileDirectory)` for package files.
For example, the Linux x64 archive above goes in `out/x86_64-unknown-linux-gnu/libacme_codec.a`.

| Runtime identifier | Directory under `Root` | File for `acme_codec` |
|---|---|---|
| `linux-x64` | `x86_64-unknown-linux-gnu` | `libacme_codec.a` |
| `linux-arm64` | `aarch64-unknown-linux-gnu` | `libacme_codec.a` |
| `osx-arm64` | `aarch64-apple-darwin` | `libacme_codec.a` |
| `win-x64` | `x86_64-pc-windows-msvc` | `acme_codec.lib` |
| `ios-arm64` | `aarch64-apple-ios` | `libacme_codec.a` |
| `iossimulator-arm64` | `aarch64-apple-ios-sim` | `libacme_codec.a` |
| `android-arm64` | `aarch64-linux-android` | `libacme_codec.so` |
| `android-x64` | `x86_64-linux-android` | `libacme_codec.so` |
| `linux-bionic-arm64` | `aarch64-linux-android` | `libacme_codec.a` |
| `browser-wasm` | `wasm32-unknown-emscripten` | `acme_codec.a` |

An Android application built without a single runtime identifier collects the shared libraries for
each supported ABI in `RuntimeIdentifiers`. Each native package supplies its own root. Each component
supplies a common root with one directory per architecture. A desktop build with no runtime identifier
uses the portable SDK identifier, including when the SDK reports a distribution-specific host.

Optional item metadata applies to that module alone.

- `Variant="small"` selects `Root/variants/<target>-small/` in place of `Root/<target>/`.
- `Required="false"` omits a missing library. By default a missing file for a supported target stops the build.
  `BuildHint` adds instructions to that error. Condition the item on the systems where the component uses it.
- `WindowsExportPrefixes="acme_;codec_"` selects public symbols by literal, case-sensitive prefix for the JIT
  DLL. The default is the module name followed by an underscore, here `acme_codec_`.

Build archives with a C ABI, position-independent code where needed for a shared library, and separate functions
or sections so the Native AOT linker can discard unused code. Keep symbols unique across modules. Beside each
archive an optional `linker-args.txt` supplies one linker argument per line (for example `-lz` or
`-framework CoreMedia`). The arguments go to the module's shared link or to the final Native AOT or Emscripten
link. Android takes a prelinked shared object with its dependencies already resolved.

The `Fuju` and `Fuju.Native.<rid>` packages both carry `Fuju.Native.Archives.targets`. It runs once, after all
imports, so the component can come before or after either package. A project reference to the component requires
an explicit import of its targets in the consuming project. A desktop run or test without `-r` uses the SDK's
identifier. Each shared library has its own incremental link. The iOS workload embeds and signs each non-AOT
dylib. Native AOT gets `DirectPInvoke` and `NativeLibrary` for each module. The browser SDK takes the module
name from the `NativeFileReference` filename.

Fuju declares `fuju_native` through the same item. `FujuNativeDir`, `FujuNativeVariant`, `FujuSvgText`,
`FujuNativeEnabled` and `FujuNativeRequired` affect only that declaration. Where the platform permits omitting
Fuju's native package, the core still processes component archives. `FujuNativeShared=false` turns off desktop
JIT linking for all modules.

## The template

`src/Fuju.Templates` packs three templates (`dotnet new install Fuju.Templates`): `fuju` (`content/fuju`, a desktop
application), `fuju-mobile` (`content/fuju-mobile`, one project for the desktop, Android and, on macOS, iOS) and
`fuju-web` (`content/fuju-web`, a browser application). Each names its application `MyApp` in its sources
(`sourceName`), which `-n` replaces. While packing, `@FUJU_VERSION@` in each `.template.config/template.json` is
replaced by the package's version (target `FujuWriteTemplateJson`). The template writes that version into the new
application's `global.json` (as the `Fuju.Sdk` version) and into its test project (as the `Fuju.Testing` version).
An application therefore starts on the framework version of the template that created it
(`TheTemplatesUseThePackedVersionAndLeavePackageSourcesToTheApplication`).

`dotnet new fuju -n Hello` creates:

- `Hello/Hello.csproj` on `Fuju.Sdk`, with the SDK's main defaults written out where a reader sees them
  (`TargetFramework`, `OutputType` `WinExe`, `PublishAot`, `InvariantGlobalization`), and `Nullable`,
  `ImplicitUsings` and `TreatWarningsAsErrors`. It also sets what the packaged application shows: `Version` 1.0.0,
  `FujuAppName`, `FujuBundleIdentifier` `com.example.<name in lower case>` and `FujuIcon` `Assets/icon.png`. Its
  header comment lists the four commands: run, test, publish and package.
- `Hello/Counter.cs` (a component with test ids), `Hello/MainApp.cs` (the `[Main]` application) and
  `Hello/Assets/icon.png`.
- `Hello.Tests/` on `MSTest.Sdk`, with `PublishAot`, a reference to `Fuju.Testing` and four tests.
- `Hello.slnx`, and a `global.json` that pins the .NET SDK (11.0.100, `latestFeature`), `Fuju.Sdk`, `MSTest.Sdk` 4.5.3
  and the Microsoft.Testing.Platform runner.

`fuju-mobile` has the same files; its project targets `net11.0` and `net11.0-android` (and `net11.0-ios` on macOS),
with Native AOT in Release on the phones, and gives the phones `ApplicationId` from the bundle identifier. `fuju-web`
has no icon; its project sets `RuntimeIdentifier` `browser-wasm` before importing `Fuju.Sdk`'s `Sdk.props`, so that a
plain `dotnet build` builds for the browser.

The templates include only `content/` (`LicenceTests.TheTemplatesGiveTheApplicationNoLicenceFromTheFramework`).
`Fuju.Sdk` leaves the application's licence, copyright and readme to its author
(`TheSdkReferencesTheCoreFluentAndExactlyOnePlatformPackage`). `e2e-macos.sh` checks the generated `Hello/` application.

## The packaging command

```sh
dotnet publish -c Release -p:FujuPackage=true            # the artefact of the platform the build targets
dotnet publish -c Release -r win-x64 -p:FujuPackage=true
```

Target `FujuPackage` (`src/Fuju/build/Fuju.targets`) runs after `Publish`. It runs the targets that the platform's
build file appends to `FujuPackageDependsOn`, and then prints where each artefact is (the `FujuPackageOutput` items).
It stops when the platform has no packaging, or when `PublishAot` is not true (except for `browser-wasm`, which is
not published with Native AOT). The common properties are:

| Property | Default |
|---|---|
| `FujuPackageDir` | `package/` in the output directory |
| `FujuAppName` | `$(Product)` if set and different from the assembly name, else `$(AssemblyName)` |
| `FujuAppVersion` | `$(VersionPrefix)`, else `$(Version)` without its suffix |
| `FujuIcon` | none: a 1024 × 1024 PNG (the only form iOS and Android take), or a platform format (`.icns`, `.ico`, `.svg` on Linux) |

Each platform that packages appends its own target to `FujuPackageDependsOn` in its build file. That target reads
`$(PublishDir)`, writes under `$(FujuPackageDir)` and adds the artefact to `FujuPackageOutput`.

### macOS

`src/Fuju.Apple/build/Fuju.Apple.Packaging.targets`, target `FujuPackageMacApp`. It runs on macOS only, using
`codesign`, `ditto`, `hdiutil`, `sips`, `iconutil` and `plutil` from the system.

- **The bundle.** `<FujuAppName>.app` holds `Contents/MacOS/<executable>`, `Contents/PkgInfo`, an `.icns` (a PNG icon is
  resized to every size of an icon set with `sips` and converted with `iconutil`) and a generated `Info.plist`, checked
  with `plutil -lint`. The plist has the bundle id, name, version, `LSMinimumSystemVersion` (from `AppleMinOSVersion`,
  else 27.0), `NSHighResolutionCapable`, `NSSupportsAutomaticGraphicsSwitching` and `NSPrincipalClass`, the
  `CFBundleDocumentTypes` of the project's `FujuDocumentType` items (written by the core's task
  `FujuAppleDocumentTypes`, `src/Fuju/build/Fuju.DocumentTypes.cs`), plus the entries of `FujuInfoPlist`.
- **The name at run time.** `Fuju.Apple.targets` compiles `FujuAppName`, where the project sets it, into the
  executable as the runtime configuration option `Fuju.Apple.AppName`. The application menu's Quit item names the
  bundle's `CFBundleDisplayName` (else `CFBundleName`) when the program runs from an `.app`, else that option, else the
  process's name (`MacApplication.ApplicationName`).
- **The signature.** `codesign --force --options runtime` (hardened runtime). The identity is `FujuCodesignIdentity`,
  by default `-`, an ad-hoc signature, which identifies nothing but which Apple silicon requires before it runs
  anything. A real identity adds `--timestamp`. The signature is then verified with `codesign --verify --strict`.
- **The archive.** `FujuMacArchive`: `zip` (the default; made with `ditto`, which keeps the signature and can be
  notarised), `dmg`, `zip;dmg` or `none`.

### Windows

`src/Fuju.Windows/build/Fuju.Windows.Packaging.targets`.

- **Resources in every build** of an executable, not only when packaging, so that what runs under `dotnet run` behaves
  as what ships. **The manifest** is written by `FujuWriteWindowsManifest`, unless the project sets
  `ApplicationManifest` or `FujuWindowsManifest=false`. It declares `asInvoker`, the Windows 10 and 11
  `supportedOS`, per-monitor v2 DPI awareness and `longPathAware`, and no common-controls v6.
  **The version resource** comes from the assembly's attributes; where the project sets `FujuAppName` and leaves
  `AssemblyTitle` and `Product` at the SDK's default (the assembly name), both are `FujuAppName`, so that Windows shows
  that name for the running program (Task Manager, toasts). **The icon** is `FujuIcon`, unless the project sets
  `ApplicationIcon`; a PNG is converted to an `.ico` of 16 to 256 pixels by `Fuju.Windows.Icon.ps1`, through Windows
  PowerShell's System.Drawing. That conversion works only on Windows. Elsewhere, give an `.ico`. The manifest
  checks are in `WindowsGetsTheApplicationsDeclaredNameAndIdentifier` and `AWindowsLibraryGetsNoApplicationManifest`.
- **The identifier.** `Fuju.Windows.targets` compiles the identifier the application declares for the other systems
  (`FujuApplicationId`, else `FujuBundleIdentifier`) into the executable as the runtime configuration option
  `Fuju.Windows.ApplicationId`, which names its notifications, its registry key and its data folder; without either
  the program uses its own name (`WindowsGetsTheApplicationsDeclaredNameAndIdentifier`).
- **Packaging** (`FujuPackageWindowsExe`): the executable is copied to `FujuPackageDir` and signed with
  `FujuSignCommand` if one is given (`{0}` is replaced by its path). It is then zipped, unless `FujuWindowsArchive` is
  `none`.

### Linux

`src/Fuju.Linux/build/Fuju.Linux.Packaging.targets`, target `FujuPackageLinux`. It runs on Linux only, where the
executable is published; the icons, the desktop entry, the metainfo and the Flatpak manifest are written by MSBuild
tasks in `Fuju.Linux.Packaging.cs`, and the targets that write them (`FujuLinuxDesktopFiles`,
`FujuLinuxFlatpakManifest`) run on any system without the executable.

- **`<id>`** is `FujuApplicationId` (`Fuju.Linux.ApplicationId.targets`): a reverse-DNS name, by default
  `FujuBundleIdentifier` made valid, else `com.example.<assembly name>`, which must follow Flatpak's rules for
  application names or the build stops. It reaches the program as the runtime configuration option
  `Fuju.Linux.ApplicationId`, which the platform gives its windows as the Wayland `app_id` and the X11 `WM_CLASS`, so
  the entry's `StartupWMClass` matches the windows to the entry and its icon.
- **The tree.** `<FujuAppName>-<version>-<rid>/` is laid out as an installation prefix:
  - `bin/<executable>`;
  - `share/applications/<id>.desktop`;
  - `share/metainfo/<id>.metainfo.xml`, the AppStream metainfo that software centres read (`FujuAppSummary`,
    `FujuAppDescription`, `FujuAppLicense`, `FujuAppDeveloper`, `FujuAppUrl`, `FujuMetainfo` and the others the header
    of the targets lists);
  - the icon under `share/icons/hicolor/`.
- **The archive.** A tarball of `bin` and `share` (`FujuLinuxArchive`: `tar.gz` or `none`), with owner and group 0.
  `tar -xzf <file> -C ~/.local` installs it for one user, and `-C /usr/local` for everyone.
- **The Flatpak manifest** `<id>.json` (`FujuFlatpak`, default true) installs the tarball beside it (or the tree) on
  the freedesktop runtime (`FujuFlatpakRuntimeVersion`, default 26.08), with the finish-args a Fuju window needs
  (Wayland with X11 as the fallback, IPC, the GPU, and the accessibility bus while `FujuAccessibility` is on) plus
  `FujuFlatpakFinishArgs`.
- **The desktop entry** has `Name`, `Exec` (the executable without a directory, so the tree can be unpacked anywhere),
  `Icon`, `Categories` (`FujuLinuxCategories`, default `Utility;`), `MimeType` from the `FujuDocumentType` items'
  `MediaTypes` (with `%F` after the executable in `Exec`) and the extra lines of `FujuDesktopEntry`. An executable
  name containing `"`, `$`, `%`, `\`, `` ` `` or a control character is refused, because `Exec` cannot hold it.
  Where `desktop-file-validate` and `appstreamcli` are installed, the entry and the metainfo are checked with them:
  a problem in the entry or an error in the metainfo stops the build.
- **The icon.** A square PNG is resized to each of hicolor's sizes no larger than itself (16 to 512) into
  `<n>x<n>/apps/`; an SVG goes to `scalable/apps/`, and is rendered to the PNG sizes too where `rsvg-convert` is
  installed. Without `FujuIcon`, Fuju's default icon (`Fuju.Linux.DefaultIcon.svg`, with its rendering
  `Fuju.Linux.DefaultIcon.png`) is used. Tests: `LinuxPackagingTests`.

### The web

`src/Fuju.Web/build/Fuju.Web.targets`, target `FujuPackageWeb`. It copies the published `wwwroot` (which must hold
`index.html` and `_framework/`) into a static site `<FujuAppName>-<version>-browser-wasm/` under `FujuPackageDir`,
ready to be served as it is, and zips it unless `FujuWebArchive` is `none`.

### iOS and Android

No packaging target: the platform SDK builds and signs the `.app` or `.apk`. Fuju's build files give it the
application's identity (`ApplicationId` from `FujuBundleIdentifier` and `ApplicationTitle` from `FujuAppName`, unless
the project sets them), the icon and the declarations every Fuju application needs.

- **iOS** (`src/Fuju.iOS/build/Fuju.iOS.targets`). `Fuju.iOS.Scene.plist` is merged into `Info.plist`: the window scenes
  `FujuSceneDelegate` runs (several, one per window, where the system allows it), iPhone and iPad, every orientation and a launch screen. A PNG `FujuIcon` becomes the app
  icon of a generated asset catalog (`AppIcon`, one 1024 × 1024 image the system scales), unless the project sets
  `AppIcon` itself.
  The `FujuDocumentType` items become a partial app manifest (target `FujuIosDocumentTypes`, through
  `CollectAppManifestsDependsOn`): `CFBundleDocumentTypes`, `UTImportedTypeDeclarations` for kinds given only by
  extensions, and `LSSupportsOpeningDocumentsInPlace`.
- **Android** (`src/Fuju.Android/build/Fuju.Android.targets`). A PNG `FujuIcon` becomes the mipmap `fuju_icon` for the
  densest screens, which Android scales for the others, and `Fuju.Android.Icon.xml` makes it the application's icon in
  the manifest. `Fuju.Android.Queries.xml` makes the system's document pickers visible to the application, so that it
  can ask whether the device has them.
  The `FujuDocumentType` items' `MediaTypes` reach the entry-point generator as the property `_FujuDocumentMediaTypes`
  (target `_FujuAndroidDocumentTypes`, comma-separated because `;` starts a comment in the editorconfig the compiler
  reads). The generated activity then has `LaunchMode = SingleTask`, so that a file opened while the application runs
  comes to the running activity, and per media type one intent filter for `VIEW` and one for `SEND` and
  `SEND_MULTIPLE`.

## Release optimisation

**The rule.** Wherever a setting trades build time for run-time speed, a release publish takes it. `dotnet build`,
`dotnet run`, `dotnet watch` and Hot Reload stay fast, because every setting acts only in the Native AOT compilation
and link of a publish.

**Where it lives.**
- **`src/Fuju/build/Fuju.Publish.targets`** is the one place for publish defaults. It is imported after the project,
  where the runtime identifier is known even for a `dotnet publish` without `-r`; the SDK infers the identifier first,
  and `PublishDefaultsAndTheTestingSwitchComeFromTheFrameworksBuildFiles` checks this.
  - In the repository the root `Directory.Build.targets` imports it; from the package, `buildTransitive/Fuju.targets`
    does.
  - Each setting is applied only when the project has not set it, so an application overrides any of them.
  - It sets `OptimizationPreference=Speed`, and then imports `src/Fuju/build/Fuju.ReleaseOptimisation.props` as a whole (the Fuju
    package carries it as `buildTransitive/Fuju.ReleaseOptimisation.props`).
- **A new setting** goes in one property per line, with a
  condition on the runtime identifier where it applies to one target (the header of `Fuju.Publish.targets`).

**What is set**:

- **`OptimizationPreference=Speed`.**
- **`UseSizeOptimizedLinq=false`**, in Release only (with `PublishAot`, the SDK would otherwise also write the switch
  into Debug's `runtimeconfig.json`).
- **x86-64-v3 (AVX2, BMI1/2, FMA, LZCNT, MOVBE, F16C)** for `win-x64` and `linux-x64` Release publishes.
  - It is set in target `_FujuReleaseInstructionSet` rather than as a property, so that a `RuntimeIdentifier` set in
    the project file is seen.
  - Native AOT's default is x86-64-v2, and AVX and AVX2 are never dispatched at run time, so on v2 `Vector256` is not
    accelerated.
  - An application's own `IlcInstructionSet` wins. `X64ReleasePublishesHaveTheAvx2BaselineUnlessTheApplicationSetsAnother`
    checks the baseline and the override.
  - The Rust native library is built for the same baseline (`native/build.sh`), and `Fuju.Native.csproj` checks it when
    packing.
- **The start-up check on Windows.** On a processor without the baseline, the runtime fails fast before any managed
  code runs. A windowed program would then exit with 0xC0000602 and show nothing.
  - `src/Fuju/build/release-instruction-set-message.c` runs earlier, as a C initializer (`.CRT$XCU`). It repeats a subset of the
    runtime's own processor test, so it never warns on a processor the runtime accepts. On failure it shows a message
    box, only when the window station is visible, and then lets the runtime fail as before.
  - Target `_FujuInstructionSetMessage` compiles it with Native AOT's `cl.exe`, for `WinExe` win-x64 executables whose
    `IlcInstructionSet` is v3 or v4. `FujuInstructionSetMessage=false` leaves it out.
  - Console programs need nothing: the runtime prints its message to stderr.
  - On Linux, `Fuju.Linux`'s `instruction-set-message.c` (target `FujuLinuxInstructionSetMessage`,
    `InstructionSetMessage.targets`) does the same for every linux-x64 Native AOT executable with a v3 or v4 baseline:
    it runs as an initialiser, makes the same subset of the runtime's test, writes the message to stderr and, when a
    display server is named and stderr is not a terminal, shows it through a dialog or a notification of the desktop.
    `FujuInstructionSetMessage=false` leaves it out there too.
  - `e2e-windows.ps1` checks the baseline in the ILC arguments and the message object in the link.

Native linking is already at its strongest settings. The Rust library is built with `opt-level=3`, fat LTO and one
codegen unit (`native/Cargo.toml`; except AccessKit's AT-SPI side on Linux, its D-Bus stack and the async runtime that serves it, built for size). Metal shaders
are compiled with `-O3` (`src/Fuju.Apple/Metal/Shaders.targets`).

## Fuju.Testing's design

`Fuju.Testing` (`src/Fuju.Testing`) lets an application's tests mount components and windows without opening a system
window. It simulates input by intent (`Click`, `Type`, `Press`, `Drag`, `Tab` and the like) or as raw events
(`TestWindow`), finds nodes (`Find…`, `FindByTestId`, `FindByText`), controls time and asynchronous work, changes
the environment (appearance, theme mode, direction, size, scale, window focus) and captures pixels. The XML
documentation of `UITest` is its specification. The design rules:

- **Public API only.** It references the core and nothing else: no platform assembly, no test framework and no
  `InternalsVisibleTo`. Anything it needs from the core must be public, which is why the core has public testing
  surfaces: `Node.TestIdentifier` and `.TestId()`, `Node.IsHovered`, `IsPressed`, `IsFocusVisible`
  (`Node.Inspection.cs`), and `Background.PendingCount`. Test: `InternalsAccessTests.NothingAnApplicationUsesSeesTheCoresInternals`
  (`Fuju.Testing`, the platform assemblies and the other packages may not see the core's internals). It works with any
  test framework and under Native AOT.
- **Deterministic.** The thread that mounts is the UI thread until the test is disposed. Posted work (continuations,
  `Background` results, `Inbox` deliveries) runs only when the test runs it, in `RunUntilIdle`, which every action
  calls after delivering its events.
- **One test at a time.** The core has one UI thread per process and global state (the reactive scheduler,
  `AppTheme`), so mounting waits on a process-wide gate until the previous test is disposed, even when the test
  framework runs tests in parallel. `AppTheme`'s settings are restored at disposal.
- **Time is the test's.** Frame timestamps move only in `AdvanceTime` and `RunAnimations`, so animations stand still
  until the test moves time. `UITest.Time` is a `ManualTimeProvider` for code that takes a `TimeProvider`
  (`Resource.Create(..., timeProvider: ui.Time)`, `Task.Delay(delay, time)`). It starts at 2026-01-01 00:00 UTC, and
  its timers fire synchronously inside `Advance`, in order of their due times. `AdvanceTime` moves frames, delayed
  frames and this clock together. The core has no ambient clock that a test would have to replace.
- **The software renderer.** Captures are drawn by `SoftwareRenderer` (`Rendering/SoftwareRenderer.cs`,
  `Shading.cs`), a CPU port of `shaders/metal/Fuju.metal` and of the Metal renderer's pass structure.
  - It draws every primitive kind, rounded clips and layers. It evaluates each fragment at the pixel centre with the
    shader's float arithmetic, blends with `One, OneMinusSourceAlpha`, rounds each draw into an 8-bit target, and sizes
    intermediate targets in steps of 64, as Metal does.
  - It has no mipmaps.
  - It is created on the first capture and reads the textures `TestRenderer` keeps, so a window that is never captured
    costs no drawing. A steady frame allocates nothing.
  - **Any new primitive or shader change must be ported to it** (see "Adding a renderer primitive" in
    [contributing](../contributing.md)).
- **Capturing on a GPU.** `TestOptions.CreateRenderer` takes a platform's offscreen renderer
  (`MetalRenderer.CreateOffscreen`, `D3D11Renderer.CreateOffscreen`, `WgpuRenderer.CreateOffscreen`), and `TestOptions.TextSystem` takes a real text
  system. By default text comes from `TestTextSystem`, whose metrics are the same everywhere. `TestOptions.PaintsIntoSink` directs frames into `RecordingPaintSink` (exposed via `UITest.Sink`), and `TestOptions.NativeTextFields` equips `TestWindow` with `TestNativeTextField` fakes for testing native text field integration.
- **Reference images.** `AssertMatchesReference(name)` compares a capture with `References/<name>.png` next to the
  calling source file, with a tolerance of 1 per channel by default.
  - A missing reference is written and the comparison fails, so that a person looks at it before it is committed.
  - `FUJU_UPDATE_REFERENCES=1` rewrites every reference.
  - Failed comparisons write the capture and a difference image to `FUJU_TEST_OUTPUT`, or to
    `fuju-reference-failures` in the temporary directory.
  - Only references made with `TestTextSystem` and the software renderer are the same on every machine
    (`ImageComparison`).
- **The background-tracking switch.** `UITest.RunUntilIdle` waits for work started by `Background.Run` on
  the UI thread, including work whose caller has unmounted.
  - Counting happens only while the feature switch `Fuju.Background.TrackPending` (`Background.TrackingSwitch`,
    `src/Fuju/Async/Background.Tracking.cs`) is on.
  - `Fuju.Testing.props`, which the package imports into test projects, sets `FujuTesting=true` and turns the switch on.
  - Every other executable gets the switch as the trimmed constant false (`Fuju.targets`), so a published application
    carries no counting code.
  - `Background.PendingCount` reads the current dispatcher's counter. It increments at submission and
    decrements when the UI thread receives the result. A new event loop starts with its own count.
  - Test: `PublishDefaultsAndTheTestingSwitchComeFromTheFrameworksBuildFiles`.

The framework's own core tests use the same types: `tests/Fuju.Tests` drives `TestPlatform`, `TestWindow` and
`TestTextSystem` through its `Harness`. The platform test suites (`Fuju.Apple.Tests`, `Fuju.Windows.Tests`,
`Fuju.Linux.Tests`) keep their own offscreen platforms.

## Licence and notices

- **Fuju's licence.** Fuju is under the Apache License 2.0. `LICENSE` is the text as apache.org publishes it.
  `NOTICE` names the copyright holder. Source files carry no licence header.
- **Contributions** are licensed under the same terms, as section 5 of the licence says.
- **`THIRD-PARTY-NOTICES`** is generated by `tools/licenses/ThirdPartyNotices.cs`, run from the repository root:
  - `dotnet run --file tools/licenses/ThirdPartyNotices.cs` writes the file;
  - `-- --check` fails if the committed file differs;
  - `-- --self-test` checks the licence-expression rules.
- **Its inputs:**
  - `native/Cargo.lock`, with each crate's licence and licence files read from Cargo's registry sources
    (`cargo fetch --locked` in `native/` first; `build.sh` does it);
  - one file per other component in `tools/licenses/components/*.txt` (name, version, SPDX licence, source, section,
    the packages that contain it, the crates it covers, notice files to reproduce), among them the crates the Rust
    standard library is built from that are linked into the native library (`rust-std-*.txt`, from the pinned
    toolchain's `library/Cargo.lock`, with their licence files in `tools/licenses/texts/`);
  - licence texts in `tools/licenses/texts/` for components that ship none.
- **The allow-list** (in the generator, in order of preference): MIT, ISC, BSD-2-Clause, BSD-3-Clause, Zlib, 0BSD,
  MIT-0, Unlicense, CC0-1.0, BSL-1.0, Apache-2.0, Apache-2.0 WITH LLVM-exception, Unicode-3.0, LicenseRef-PngSuite.
  - An expression passes when one alternative of each OR is allowed and every part of each AND is. Where there is a
    choice, the first allowed alternative is the one reproduced.
  - Any NOTICE or COPYRIGHT file a crate ships is kept.
  - A copyleft or unknown licence stops the generator. So does a crate without a registry source that no component
    file claims, or a licence the generator cannot establish.
  - Widen the list only after the maintainers have agreed to the licence.
- **Staleness is a test failure.** The file ends with the sha256 of every input and of its own text, and
  `tests/Fuju.Packaging.Tests` recomputes them without cargo or Python, so the check runs offline, under Native AOT
  and on every system:
  - `LicenceTests.TheThirdPartyNoticesAreCurrent` catches stale inputs, hand edits and component files not yet
    included;
  - `TheFrameworkPackagesShareOneVersionAndCarryTheLicenceNoticesAndReadme` checks the licence expression,
    readme, copyright and root files of each packable project.
  - `e2e-macos.sh` runs `--check` and unzips every package to check its licence files and nuspec; `e2e-windows.ps1`
    checks every package's licence files and nuspec the same way. The release workflow checks that every package it
    publishes carries the commit's `LICENSE`, `NOTICE` and `THIRD-PARTY-NOTICES`.
- **When to regenerate:** after changing `native/Cargo.lock`, the Rust toolchain (`native/rust-toolchain.toml`: the
  standard library's crates and their versions) or adding third-party material (a component file).

## The end-to-end scripts

`tools/delivery/` checks delivery from outside the repository: a local feed of freshly packed packages, an
application made from the template in a temporary directory that restores only from that feed (and nuget.org for the
SDK's own packages), and nothing installed into the user's profile (the CLI's home and the NuGet cache are in the
temporary directory). The packages an application on the system uses are packed (the core, Fluent, the platform's
package, its native library, the SDK, the template and `Fuju.Testing`), with a fixed revision instead of the commit so
that an unchanged project is not built again; the release workflow packs and checks the whole set, with the commit
and its source link. In the desktop scripts, steps that do not depend on each other run at once and are reported
last. Each script prints one line per step and `E2E PASS`, or the failing step.

| Script | Runs | Checks |
|---|---|---|
| `sh tools/delivery/e2e-macos.sh [--keep]` | on macOS | Packs the packages an application on macOS uses. Checks the notices (`--check`), every package's licence files, the symbols' source link, and that the same commit packed from another path gives the same `Fuju.dll`. Installs the template and creates `Hello`, which must carry no licence. Builds it, tests it under the JIT and as a Native AOT executable, and checks that the publish defaults see the inferred runtime identifier. Publishes and packages it, then launches the bundle (`open -g`, a 480 × 320 window for about three seconds) and finds its window. Also: `dotnet run` opens its window, and a dmg |
| `powershell -NoProfile -File tools\delivery\e2e-windows.ps1 [-Keep]` | on Windows | Packs the packages an application on Windows uses; checks the licence; creates `Hello` from the template, builds it and checks that its generated `Main` runs in a single-threaded apartment; runs its tests under the JIT and as a Native AOT executable; publishes it and checks `--instruction-set:x86-64-v3` in the ILC arguments and the message object in the link; packages it and checks the zip, the version resource, the manifest (with `mt.exe`) and the icon. Then `first-frame.ps1` launches the packaged executable in the logged-on user's desktop session and checks its first frame; in session 0 the launch is skipped and the script says so. |
| `sh tools/delivery/e2e-linux.sh [--keep]` | on Linux | Packs the packages an application on Linux uses into a feed, and checks that `Fuju.Linux` carries its build files. Runs the template, build, and tests under the JIT and as a Native AOT executable. Publishes for the machine's identifier (linux-x64 or linux-arm64) and packages it: the tarball's files, the desktop entry and metainfo (`desktop-file-validate`, `appstreamcli`) and the Flatpak manifest (`flatpak-builder --show-manifest`). Unpacks the tarball into a prefix, checks the desktop entry, and launches the unpacked application on headless sway and on Xvfb, checking that its window reports the application id and its first frame. Also: `dotnet run` on sway, which loads `libfuju_native.so` linked from the package. Needs the native library built for the machine. |
| `sh tools/delivery/e2e-android.sh [--keep]` | on macOS or Linux, with `ANDROID_HOME` | Packs the packages an Android application uses, with `Fuju.Native.android-arm64`, and checks what they carry. Creates an application from `fuju-mobile`, builds a Debug APK and publishes a Release Native AOT APK, and checks that the APKs carry `libfuju_native.so` and its ELF dependencies without build paths. Needs the `-notext` variant of `native/out/aarch64-linux-android`. |
| `sh tools/delivery/e2e-ios.sh [--keep]` | on macOS, with Xcode | Packs the packages an iOS application uses, with `Fuju.Native.iossimulator-arm64` (and `Fuju.Native.ios-arm64` when `native/out/aarch64-apple-ios` is built), and checks what they carry. Creates an application from `fuju-mobile` and builds it for the Simulator as a Debug app and as a Release Native AOT app, which must carry no managed assembly; with `Fuju.Native.ios-arm64`, also links the Native AOT app for a device, unsigned. Checks the bundle's window scene, iPhone and iPad, and the icon from `FujuIcon`. Launches the Native AOT app in the booted Simulator, if one is booted. Needs `native/out/aarch64-apple-ios-sim`. |
| `sh tools/delivery/e2e-web.sh [--keep]` | on Linux or macOS, with the `wasm-tools` workload | Packs the packages a browser application uses, with `Fuju.Native.browser-wasm`, and checks what `Fuju.Web` and the native package carry and that `Fuju.Web`'s symbols link to the revision. Creates an application from `fuju-web`, runs its tests, publishes and packages it, and checks the static site and its zip. In headless Chromium (through Playwright) it checks the first frame with no console or page error, and, with a second application, that the browser's accessibility tree follows Fuju's focus and carries each control's role and state; without Playwright and Chromium those steps are skipped, unless `FUJU_E2E_REQUIRE_BROWSER=1`. Needs `native/out/wasm32-unknown-emscripten` and its `-notext` variant. |
