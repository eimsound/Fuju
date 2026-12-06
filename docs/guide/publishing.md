# Publishing and size

This page covers what turns your project into something you can give to users: the Native AOT executable, the
packaging command for each system, and the optimisation a release build gets. It assumes you have an application made from the template, as in
[Getting started](getting-started.md).

## One executable, compiled ahead of time

A Fuju application ships as one native executable compiled ahead of time (.NET's Native AOT): no .NET runtime to
install, no JIT, no assemblies next to it. Run this in the application's project directory:

```sh
dotnet publish -c Release
```

The executable is `bin/Release/net11.0/<rid>/publish/<AssemblyName>` (`.exe` on Windows), where `<rid>` is the
runtime identifier of the machine you publish on. Native AOT does not compile for another desktop operating
system, so publish for macOS on a Mac, for Windows on Windows and for Linux on Linux; an iOS application is published
on a Mac. Fuju's native library is built for
`osx-arm64`, `win-x64`, `linux-x64` and `linux-arm64` on the desktop, `ios-arm64` and `iossimulator-arm64`,
`android-arm64` and `android-x64`, and `browser-wasm`, so those are the targets an application can publish for.
An iOS or Android application (the `fuju-mobile` template) is published with its workload as that system's
application, compiled with Native AOT in Release; a browser application (the `fuju-web` template) is a static site
whose .NET code is compiled ahead of time to WebAssembly in Release.

`dotnet build`, `dotnet run`, `dotnet test` and `dotnet watch` run on the JIT, build fast and keep
[Hot Reload](hot-reload.md). Packaging and the release optimisation below happen only when you publish in Release;
the runtime features and the accessibility switch further down apply to every build, so that what you run in
development behaves as what ships.

## The project file

The template's project file holds everything an application sets. `Fuju.Sdk` (the MSBuild SDK named in the first
line, with its version in `global.json`) references Fuju, Fuju.Fluent (the Fluent design and controls; set
`FujuFluent` to `false` for an application that draws in the core's plain design or a design of its own), the platform
package of the system you build for and Fuju's native library, and supplies the defaults described further down.

<!-- snippet: src/Fuju.Templates/content/fuju/MyApp/MyApp.csproj -->
```xml
<Project Sdk="Fuju.Sdk">

  <!--
    A Fuju application. Fuju.Sdk (its version is in global.json) references Fuju, Fuju.Fluent (the Fluent design and
    controls) and the platform package of the system the build targets, and holds the defaults written out below.

      dotnet run                                    in this directory: run it (dotnet watch for Hot Reload)
      dotnet test                                   in the solution directory: run the tests
      dotnet publish -c Release                     one Native AOT executable
      dotnet publish -c Release -p:FujuPackage=true the artefact to ship: a .app bundle and its zip on macOS,
                                                    the executable and its zip on Windows, a tarball with
                                                    the executable, desktop entry and icon on Linux
  -->

  <PropertyGroup>
    <TargetFramework>net11.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>

    <!-- A windowed program, published as one Native AOT executable, trimmed, without culture data. -->
    <OutputType>WinExe</OutputType>
    <PublishAot>true</PublishAot>
    <InvariantGlobalization>true</InvariantGlobalization>

    <!-- What the packaged application shows. -->
    <Version>1.0.0</Version>
    <FujuAppName>MyApp</FujuAppName>
    <FujuBundleIdentifier>com.example.fujuappbundle</FujuBundleIdentifier>
    <FujuIcon>Assets/icon.png</FujuIcon>
  </PropertyGroup>

</Project>
```
<!-- endsnippet -->

The template replaces `MyApp` with the name you gave `dotnet new fuju -n`, and `fujuappbundle` with that name in lower
case. The properties that describe the application to users:

| Property | What it is | Default when not set |
|---|---|---|
| `FujuAppName` | The name users see: the bundle's name and the application menu's ("Quit <name>") on macOS, the executable's file description and product name on Windows (Task Manager and notifications show it), the archive's name on macOS and Windows, the archive's and the desktop entry's `Name` on Linux, where tray icons' titles and notifications carry it too | `Product` if set, else the assembly name; the application menu, the file description and on Linux the tray icon's title and notifications then show the executable's name |
| `Version` | The version; the numeric part (`1.2.3` of `1.2.3-beta`) goes into the bundle or executable | 1.0.0 |
| `FujuAppVersion` | Overrides the numeric version written into the artefact | `VersionPrefix`, else `Version` without its suffix |
| `FujuBundleIdentifier` | macOS's `CFBundleIdentifier`, which identifies the application to the system (preferences, permissions, notarisation), and the default of the Linux application id. It names what the application keeps on each system ([settings](desktop-integration.md#settings), remembered window placements): the preferences domain on macOS, the registry key `HKCU\Software\<id>`, the folder `%LOCALAPPDATA%\<id>` and the notifications' registration on Windows, `$XDG_CONFIG_HOME/<id>` and `$XDG_STATE_HOME/<id>` on Linux, and the application's own container on iOS and data directory on Android (its bundle identifier and package name); on Windows and Linux `FujuApplicationId` comes first when it is set. Set it to a reverse domain name you own | `com.example.<AssemblyName>` |
| `FujuIcon` | The application icon: a 1024 x 1024 PNG (on iOS and Android, only that), or an `.icns` (macOS), `.ico` (Windows) or `.svg` (Linux) | none |

The kinds of file the application opens are `FujuDocumentType` items of the project file (see
[Opening files with the application](desktop-integration.md#opening-files-with-the-application)). Each system's
declaration is written from them: `CFBundleDocumentTypes` in the macOS bundle's and the iOS application's
`Info.plist` (and on iOS `UTImportedTypeDeclarations` and `LSSupportsOpeningDocumentsInPlace`), `MimeType` and `%F` in
the Linux desktop entry, `intent-filter`s on the Android activity; Windows registers nothing.

`Copyright`, `Company`, `Product` and `AssemblyTitle` go into the Windows version resource and, for `Copyright`, the
macOS bundle. `Product` and `AssemblyTitle` are `FujuAppName` unless you set them. Fuju puts no licence of its own into your application.

## Packaging

The executable alone is what you run; what you give to users is a packaged artefact. Add `-p:FujuPackage=true`:

```sh
dotnet publish -c Release -p:FujuPackage=true
```

The artefacts are written to `bin/Release/net11.0/<rid>/package/` (`FujuPackageDir` moves them), and the command
prints their paths.

| System | What you get | Signing | Not done by Fuju |
|---|---|---|---|
| macOS | `<FujuAppName>.app` and `<FujuAppName>-<version>-<rid>.zip`; with `-p:FujuMacArchive=dmg` a disk image instead (`zip;dmg` for both, `none` for neither) | Ad-hoc with the hardened runtime by default; `FujuCodesignIdentity` names a real identity | Notarisation |
| Windows | `<AssemblyName>.exe` and `<FujuAppName>-<version>-<rid>.zip` (`FujuWindowsArchive=none` for no zip) | None by default; `FujuSignCommand` runs your signing command | MSIX or any installer |
| Linux | A directory tree in the layout of an installation prefix (`bin/`, a desktop entry, AppStream metainfo, the icon), `<FujuAppName>-<version>-<rid>.tar.gz` of it (`FujuLinuxArchive=none` for no tarball), and `<id>.json`, a Flatpak manifest that builds from it (`FujuFlatpak=false` for none) | — | Building the Flatpak, distribution packages (deb, rpm, Snap) |
| The web | `<FujuAppName>-<version>-browser-wasm/`, the static site, and its `.zip` (`FujuWebArchive=none` for no zip) | — | Hosting it |

On iOS and Android the workload's own publishing makes the application (the iOS SDK's `.app`, the Android SDK's
`.apk`), with `FujuAppName`, `FujuBundleIdentifier` and `FujuIcon` as its title, identifier and icon;
`FujuPackage=true` stops there with an error.

### macOS

The bundle holds the executable in `Contents/MacOS`, an `Info.plist` (name, identifier, version, minimum system
macOS 27, high resolution), the icon converted to `.icns` when you give a PNG, and `PkgInfo`. It is signed with
`codesign` and the signature verified before it is archived. Packaging runs only on macOS, with tools that ship with
the system (`codesign`, `ditto`, `hdiutil`, `sips`, `iconutil`).

- **Signing.** Without `FujuCodesignIdentity` the bundle gets an ad-hoc signature (`-`), which Apple silicon requires
  for anything to run and which identifies nobody: a user who downloads it is told that macOS cannot check it. To
  ship, sign with a Developer ID Application identity from your Apple developer account:
  `-p:FujuCodesignIdentity="Developer ID Application: Your Name (TEAMID)"`. A real identity also gets a secure
  timestamp. `FujuCodesignEntitlements` names an entitlements file; a Native AOT executable needs no JIT entitlement.
- **Notarisation** is not a step of the packaging command. After signing with a Developer ID, submit the zip or dmg
  with `xcrun notarytool submit` and staple the ticket with `xcrun stapler staple`.
- The `FujuDocumentType` items become `CFBundleDocumentTypes`: `LSItemContentTypes` where a kind gives
  `ContentTypes`, else `CFBundleTypeExtensions` and `CFBundleTypeMIMETypes`.
- `FujuAppCategory` sets `LSApplicationCategoryType` (for example `public.app-category.productivity`), and
  `FujuInfoPlist` names a file of extra key and value elements to insert into the generated `Info.plist`.

The full list is in the header of `src/Fuju.Apple/build/Fuju.Apple.Packaging.targets`.

### Windows

The executable is the artefact: one `.exe`. Every build of it (not only packaging, so that `dotnet run` behaves like
what ships) embeds:

- a manifest that runs it as the invoking user and declares Windows 10 and 11, per-monitor DPI awareness (v2) and
  long paths; `FujuWindowsManifest=false` embeds none, and a project's own `ApplicationManifest` wins. Windows 11 is
  the supported system; on Windows 10 the executable starts and runs without what needs Windows 11
  ([Windows 10](what-is-fuju.md#windows-10));
- a version resource from the assembly's attributes, whose file description and product name are `FujuAppName`;
- the icon from `FujuIcon`: an `.ico` as it is, or a PNG converted to an `.ico` of 16 to 256 pixels (the conversion
  needs Windows).

`FujuSignCommand` is run on the packaged executable before it is zipped, with `{0}` replaced by its path, for
example `signtool sign /fd SHA256 /a /tr http://timestamp.example /td SHA256 {0}`. Without an Authenticode
signature, SmartScreen warns users the first time they start it. There is no MSIX package: it needs a trusted
signing certificate to install, and the project has none to test it with.

The full list is in the header of `src/Fuju.Windows/build/Fuju.Windows.Packaging.targets`.

### Linux

The package directory holds `<FujuAppName>-<version>-<rid>/` with `bin/<executable>`,
`share/applications/<id>.desktop`, `share/metainfo/<id>.metainfo.xml` (AppStream, for software centres) and the icon
under `share/icons/hicolor/`, and beside it `<id>.json`, a Flatpak manifest. `<id>` is the application id,
`FujuApplicationId`: a reverse-DNS name, by default `FujuBundleIdentifier` made valid for Flatpak, else
`com.example.<AssemblyName>`; a build with an id Flatpak would refuse stops with an error. It is also what the windows
report to the desktop (Wayland's app_id, X11's WM_CLASS), so the shell matches the windows to the entry and its
icon. Unpacking the tarball into a prefix installs it: `tar -xzf <file> -C ~/.local` for one user (with
`~/.local/bin` on `PATH`), `-C /usr/local` for everyone.

- `FujuIcon` is a square PNG, resized to every icon size no larger than itself (16 to 512 pixels; the template's
  1024 x 1024 PNG gives them all), or an SVG; without it, Fuju's default icon.
- `FujuLinuxCategories` sets the desktop entry's `Categories` (default `Utility;`), and `FujuDesktopEntry` names a
  file of extra lines for it (`Actions=…`). The `FujuDocumentType` items give it `MimeType` and an `Exec` with `%F`.
- `FujuAppSummary` (default: the project's `Description`), `FujuAppDescription`, `FujuAppLicense`,
  `FujuAppDeveloper` and `FujuAppUrl` fill the metainfo, and `FujuMetainfo` names a file of extra elements for it.
  Where `desktop-file-validate` and `appstreamcli` are installed, the build checks the desktop entry and the metainfo
  with them.
- The Flatpak manifest builds the application on the freedesktop runtime (`FujuFlatpakRuntimeVersion`) from the
  tarball, with the permissions a Fuju window needs; `FujuFlatpakFinishArgs` adds more. `flatpak-builder` builds it.
- The executable needs the glibc of the machine it was published on, or a later one.

Packaging runs only on Linux. The full list is in the header of
`src/Fuju.Linux/build/Fuju.Linux.Packaging.targets`.

## How a release build is optimised

When you publish in Release, Fuju sets the options below. Each is set only if your project has not set it, so your
project file wins. They come from `src/Fuju/build/Fuju.Publish.targets` and `Fuju.ReleaseOptimisation.props` beside it, which it
imports.

The rule behind them: where speed and size trade off, Fuju takes speed, and where build time buys run-time speed,
it takes that too, however slow publishing becomes.

| Setting | Value | Effect |
|---|---|---|
| `OptimizationPreference` | `Speed` | It also links the garbage collector's vectorised sort |
| `UseSizeOptimizedLinq` | `false` | LINQ in your code gets its specialised iterators; nothing changes for an application without LINQ |
| `IlcInstructionSet` (win-x64, linux-x64) | `x86-64-v3` | See below |

Profile-guided optimisation is not used: the .NET 11.0.0 Native AOT packages ship no profile, so the switch does
nothing; and collecting
your own profile needs `dotnet-pgo`, which has no released build.

### x64 processors need AVX2

On Windows and Linux on x64, release builds are compiled for x86-64-v3: the processor must have AVX2, BMI1 and BMI2,
FMA, LZCNT, MOVBE and F16C. Fuju's native library is compiled for the same level. .NET's own default is x86-64-v2,
and above it .NET does not switch to AVX2 at run time, so without this the base library's vectorised code never
uses it. Apple silicon builds are not affected.

The cost: on a processor without AVX2 the program does not start. The .NET runtime checks the processor before any
of your code runs.

| | What the user sees |
|---|---|
| Windows, a windowed program (`WinExe`) | A message box, "Processor not supported", then the program ends. `FujuInstructionSetMessage=false` leaves the box out; the program then ends silently with exit code 0xC0000602 |
| Windows, a console program | .NET's message "The current CPU is missing one or more of the required instruction sets" on standard error |
| Linux | A message on standard error, then .NET's, exit code 134. Started from a desktop (standard error not a terminal), the message is also shown in a dialog (`kdialog` or `zenity`) or, without either, a notification. `FujuInstructionSetMessage=false` leaves Fuju's message out, leaving .NET's alone |

Windows 11 supports some processors without AVX2 (Intel lists Celeron and Pentium models without AVX). To run on
them, set the older level in your project file, and lose the speed above:

```xml
<IlcInstructionSet>x86-64-v2</IlcInstructionSet>
```

## Runtime features an application turns off

`Fuju.Sdk` turns off the parts of the .NET runtime that a Fuju application does not need; none of them trades speed
for size. They are in `src/Fuju.Sdk/Sdk/Sdk.props`; set any of them in your project file to turn it back on.

| Property | Fuju.Sdk's value | Turn it back on when |
|---|---|---|
| `InvariantGlobalization` | `true` | You format or compare text by culture (dates in the user's language, culture-aware sorting) |
| `UseSystemResourceKeys` | `true` | You want .NET's full exception messages instead of resource keys |
| `EventSourceSupport` | `false` | You trace with EventSource or `dotnet-trace` |
| `MetricsSupport` | `false` | You publish `System.Diagnostics.Metrics` |
| `DebuggerSupport` | `false` | You attach a debugger to a published build |

Time zones are not among them. `InvariantTimezone=true` stops .NET from reading the system's time zones: local time
(`DateTime.Now`, `TimeZoneInfo.Local`, `ToLocalTime`) is then UTC wherever the user is, and looking up a zone by name
fails. It saves nothing in an application that never asks for local time. In one that does, it removes the code that reads the system's time-zone data, and every time
the application shows is UTC. Leave it off unless the application shows no local time at all.

Two more are yours to decide; Fuju works correctly either way:

- **Stack traces.** `<StackTraceSupport>false</StackTraceSupport>` removes the data that names methods in an
  exception's stack trace. Exceptions still work; their stack traces no longer say where they happened.
- **Accessibility.** `<FujuAccessibility>false</FujuAccessibility>` removes the accessibility tree and AccessKit.
  Screen readers and other assistive technologies then see an
  empty window, so turn it off only for an application nobody needs to reach that way.

## How to keep an application small

Most of what an application carries is decided by the features it uses. A few constructs in your own code
pull in large parts of the runtime that you might not expect. Fuju's analyzers check for them only in Fuju's own
assemblies, so in your code nothing warns you.

**A tracked value of an enum type.** A function that returns an enum (`Func<CursorShape>`, `Func<Align>`) makes
Native AOT keep .NET's enum formatting and reflection data, about 83 KB, the first time an application has one.
Where the value only switches between two cases, every modifier that takes an enum has a form that takes a condition
and the two values, and costs nothing:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Publishing/Cursor.cs#cursor-enum -->
```csharp
Text("Drag me").Cursor(() => Dragging ? CursorShape.Grabbing : CursorShape.Grab)   // a Func<CursorShape>
```
<!-- endsnippet -->

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Publishing/Cursor.cs#cursor-condition -->
```csharp
Text("Drag me").Cursor(() => Dragging, CursorShape.Grabbing, CursorShape.Grab)     // a Func<bool>
```
<!-- endsnippet -->

Both behave the same. The other modifiers that take an enum (`AlignItems`, `AlignSelf`, `Justify`, `Direction`,
`Orientation`, `Wrap`, `TextAlign`, `Stretch`, `Theme` and your own `[Modifier]` methods over an enum) have the same
three tracked forms, the condition form generated beside the function and `Signal<T>` forms, which cost the 83 KB:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Publishing/Cursor.cs#align-condition -->
```csharp
Column(Text("A"), Text("B")).AlignItems(() => Compact, Align.Start, Align.Stretch)   // a Func<bool>
```
<!-- endsnippet -->

Use the fixed value where the value does not change, the condition form for two cases, and the function form only for
more than two. Your own `Func<T>` or
`Action<T>` over an enum, a `TimeSpan` (about 83 KB) or a `DateTime` (about 349 KB) has the same effect, as do a
`Dictionary` keyed by an enum and `List<TEnum>.Contains`.

**The first `Task`.** The first asynchronous handler, `await` or `Task` brings in .NET's task machinery and thread
pool: about 250 KB. Every later async handler, image load or file picker shares it. Nothing in Fuju or .NET removes
it, so it is the price of the first `await`.

**`HttpClient`.** Fetching anything over HTTP, including `ImageSource.FromUri`, links .NET's `HttpClient`: about
3.9 MB on macOS and 3.6 MB on Windows. Only an application that calls it pays.

**SVG `<text>`.** SVG documents are drawn completely by default, `<text>` elements included, which carries a text
layout engine of about 1.2 MB (macOS) to 1.4 MB (Windows) in every application that draws SVG. If your SVG files
contain no text (icons usually do not), leave it out:

```xml
<FujuSvgText>false</FujuSvgText>
```

`<text>` elements are then not drawn. An application that draws no SVG carries none of this either way.

**Colour emoji.** Every application that shows text draws emoji in colour by default (see
[Text](text.md#emoji-and-colour-fonts)). The colour glyph cache and drawing cost the counter about 9 KB on macOS and
14 KB on Windows; on Linux, where Fuju composites the colour fonts itself (COLR paint graphs, PNG strikes), about
209 KB including 46 KB of native code. An application that shows
no emoji can leave it all out:

```xml
<FujuColorGlyphs>false</FujuColorGlyphs>
```

Emoji then keep their place in the layout but are blank. The switch is the feature switch
`Fuju.ColorGlyphs.IsSupported` (`src/Fuju/build/Fuju.targets`).

**A `ValueTuple` holding a reference in a delegate.** `List<(string, int)>.Sort(comparison)`,
`string.Create(length, (text, start), …)` and any lambda that takes or returns such a tuple keep .NET's run-time
type loader: about 315 KB. A named struct instead of the tuple costs nothing.

**Smaller ones:** `double.Parse` or `float.Parse` (about 33 KB), a cast to `IReadOnlyList<T>` in place of an array
or `List<T>`.

To find what your own build carries, publish with `-p:IlcGenerateMstatFile=true`, which makes Native AOT write a
`.mstat` file (a binary record of every method, type and data blob it compiled, with their sizes) into
`obj/Release/net11.0/<rid>/native/`.

Next: [Hot Reload](hot-reload.md), [Troubleshooting](troubleshooting.md).
