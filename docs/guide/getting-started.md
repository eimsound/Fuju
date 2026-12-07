# Getting started

This page takes you from nothing to a running, tested and published application: getting Fuju's packages,
creating an application from the template, running it, testing it and publishing it. Read [What Fuju
is](what-is-fuju.md) first if you have not decided whether Fuju fits.

## What you need

- The **.NET 11 SDK** (the repository pins 11.0.100 in `global.json`).
- On **macOS** (macOS 27, Apple silicon): Xcode with its Metal toolchain (`xcodebuild -downloadComponent
  MetalToolchain`), because the macOS platform compiles its shaders when it is built.
- On **Windows** (Windows 11 on an x64 processor with AVX2): the Visual Studio C++ build tools, which Native AOT
  needs to link an executable; to build Fuju's own packages, also the Windows SDK (its shader compiler, `fxc`).
- On **Linux** (x64 with AVX2, or arm64): clang and lld, which Native AOT needs to link, and the Wayland or X11
  client libraries to run.
- For an application that also builds for phones, the .NET `android` workload (with the Android SDK) and, on macOS,
  the `ios` workload (with Xcode); for one that runs in a browser, the `wasm-tools` workload.
- To build the packages yourself instead of taking them from nuget.org (see below): the **Rust toolchain** the
  repository pins (`native/rust-toolchain.toml`). Fuju's native library is built by `native/build.sh`.

## Getting the packages

Fuju's packages are on nuget.org, as previews. Install the template from there and go on to [Creating an
application](#creating-an-application):

```sh
dotnet new install Fuju.Templates
```

The rest of this section is for building the packages yourself, for a change of your own in Fuju: you build them from
a clone of the repository and use the directory they are written to as a package source. First build the native
library for the system you will build applications on:

```sh
sh native/build.sh aarch64-apple-darwin        # for macOS (about a minute)
sh native/build.sh x86_64-pc-windows-msvc      # for Windows x64
sh native/build.sh aarch64-unknown-linux-gnu   # for Linux arm64 (x86_64-unknown-linux-gnu for x64)
```

The result is in `native/out/<target>/`, where the build looks for it (or set the property `FujuNativeDir`). Then pack, on the system itself:

| System | Command | Packages it writes |
|---|---|---|
| macOS | `dotnet pack Fuju.slnx -c Release` | `Fuju`, `Fuju.Fluent`, `Fuju.Apple`, `Fuju.Web`, `Fuju.Native.osx-arm64`, `Fuju.Icons.Fluent`, `Fuju.Testing`, `Fuju.Sdk`, `Fuju.Templates` |
| Windows | `dotnet pack Fuju.Windows.slnx -c Release` | the same, with `Fuju.Windows` and `Fuju.Native.win-x64` in place of `Fuju.Apple` and `Fuju.Native.osx-arm64` |
| Linux | `dotnet pack Fuju.Linux.slnx -c Release` | the same, with `Fuju.Linux` and `Fuju.Native.linux-arm64` (or `linux-x64`) |

The packages go to `artifacts/package/release/` (on Windows `artifacts\package\release\`), version `0.1.0-dev`.
`Fuju` is the core and `Fuju.Fluent` the Fluent design and its controls; `Fuju.Apple`, `Fuju.Windows`, `Fuju.Linux`
and `Fuju.Web` are platforms; `Fuju.Native.<runtime>` is the native library for one target, packed only when
`native/build.sh` has built it; `Fuju.Sdk` is the project SDK an application uses, which picks the platform package
of the system it builds for (or a platform package built outside Fuju that `FujuPlatformPackage` names, with
`FujuPlatformPackageVersion`, listed in the header of `src/Fuju.Sdk/Sdk/Sdk.targets`). `Fuju.iOS` and `Fuju.Android` are packed from `Fuju.iOS.slnx` and `Fuju.Android.slnx`,
with their workloads ([the contributor's guide](../contributing.md)).

Then tell NuGet about the directory. The template does not write a `nuget.config`, so write one in the directory in
which you will run `dotnet new` (the application directory it creates is below it, and NuGet looks for the file in
every parent directory). It takes Fuju's packages from the directory and everything else from nuget.org; replace
`/path/to/Fuju` with the absolute path of your clone, and keep the clone where it is, because the package source and
the installed template point into it:

```xml
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="fuju" value="/path/to/Fuju/artifacts/package/release" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="fuju"><package pattern="Fuju" /><package pattern="Fuju.*" /></packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
```

(on Windows the value is a Windows path, `C:\path\to\Fuju\artifacts\package\release`), and install the template:

```sh
dotnet new install /path/to/Fuju/artifacts/package/release/Fuju.Templates.0.1.0-dev.nupkg
```

These steps, and everything below up to a packaged application, are what the end-to-end scripts do in a temporary
directory: `tools/delivery/e2e-macos.sh` on macOS, `tools/delivery/e2e-windows.ps1` on Windows and
`tools/delivery/e2e-linux.sh` on Linux.

## Creating an application

Work in a directory whose path goes through no symbolic link. On macOS `/tmp` is a link to `/private/tmp`: in a
solution under it, NuGet can lose what the test project gets through its reference to the application, Fuju's
native library among it, and the build stops with an error saying that the native library did not reach the
project. Use a directory in your home, or `/private/tmp` itself.

```sh
dotnet new fuju -n Hello
cd Hello
```

`fuju` makes a desktop application. `dotnet new fuju-mobile` makes one that also builds for Android and iOS (its
project targets `net11.0`, `net11.0-android` and, on macOS, `net11.0-ios`), and `dotnet new fuju-web` one that runs in a
browser; both have the same first component and a test project like this one's. This page follows `fuju`, which creates a solution with two projects:

| Path | What it is |
|---|---|
| `Hello.slnx` | The solution. |
| `Hello/Hello.csproj` | The application. Its SDK is `Fuju.Sdk`, which references Fuju and the platform package of the system you build for. |
| `Hello/Counter.cs` | The first component: a count and two buttons. |
| `Hello/MainApp.cs` | The application class, marked `[Main]`, which opens the main window. |
| `Hello/Assets/icon.png` | The icon the packaged application shows. |
| `Hello.Tests/` | An MSTest project that tests the component with `Fuju.Testing`, without opening a window. |
| `global.json` | Pins the SDK and the version of `Fuju.Sdk`. |

The application's project file shows the defaults it relies on:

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

(The template replaces `MyApp` with your name, and `fujuappbundle` with it in lower case.) `OutputType` is `WinExe`
for every Fuju application: on Windows it makes a program without a console window, and elsewhere it is the same as
`Exe`.

## The first component

A *component* is a class that derives from `Component` and builds a piece of the interface in its `Build()`
method. Its *state* is properties marked `[State]`. This one shows a count and two buttons:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/GettingStarted/Counter.cs#component -->
```csharp
public sealed partial class Counter : Component
{
    [State] public partial int Count { get; set; }

    protected override Node Build() =>
        Column(
            Text(() => $"Clicked {Count} times").FontSize(24).TestId("count"),
            Row(
                Button("-", () => Count--),
                Button("+", () => Count++).TestId("increment")
            ).Gap(8)
        ).Padding(16).Gap(12);
}
```
<!-- endsnippet -->

- `Column`, `Row`, `Text` and `Button` are *factories*: static methods that create *nodes*, the objects the window
  shows. `Column`, `Row` and `Text` are the core's (`Fuju.UI`, imported with `using static Fuju.UI;`); `Button` and
  the other Fluent controls are Fuju.Fluent's (`Fuju.Fluent.FluentUI`), which the package imports for the project
  itself.
- `.FontSize(24)`, `.Gap(8)` and `.Padding(16)` are *modifiers*: extension methods that set a property of the node
  and return it, so they chain.
- `Text(() => $"Clicked {Count} times")` takes a lambda, not a string. Fuju runs it once, notes that it read
  `Count`, and runs it again whenever `Count` changes, putting the new text into the same node. This is the
  whole mechanism; [the mental model](mental-model.md) explains why it matters how you write it.
- `.TestId("count")` names the node for tests (and for the system's UI automation tools).
- The class is `partial` because the source generator writes the body of the `[State]` property.

The application class says which window to open first:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/GettingStarted/Counter.cs#app -->
```csharp
[Main]
public sealed class CounterApp : App
{
    protected override Window MainWindow() => Window("Counter", new Size(480, 320), () => new Counter());
}
```
<!-- endsnippet -->

`[Main]` makes the source generator write the program's entry point for the system you build for. There is
exactly one `[Main]` class per application. [Windows, popups and materials](windows.md) describes `Window` and
opening more windows.

## Running it

```sh
dotnet run --project Hello          # build and open the window
dotnet watch --project Hello        # the same, with Hot Reload: edits to Build() apply while it runs
```

The window opens with the counter; close it, or press Control+C in the terminal, to end the program.
`dotnet run` uses the ordinary .NET runtime (the JIT), which starts quickly and supports Hot Reload; see
[Hot Reload](hot-reload.md) for what survives an edit. The published application uses Native AOT, below; the
code behaves the same in both.

## Testing it

`Fuju.Testing` mounts a component in a window that is never shown, with a software renderer and a text system
that draw the same pixels on every machine, and lets a test act as a user does and say what the window should
then show:

The template's `Hello.Tests/CounterTests.cs` is much like this (it also audits the window and checks one pixel of a captured image):

<!-- snippet: tests/Fuju.Docs.Tests/Guide/GettingStarted/CounterTests.cs#test -->
```csharp
using Fuju;
using Fuju.Testing;

namespace GettingStarted.Tests;

[TestClass]
public sealed class CounterTests
{
    [TestMethod]
    public void ClickingPlusCountsUp()
    {
        using var ui = UITest.Mount(() => new Counter());

        ui.Click("increment");                  // by the test identifier the component gave the button
        ui.Click(ui.FindByText("+"));           // or by what it shows

        ui.Expect("count").HasText("Clicked 2 times");
    }

    [TestMethod]
    public void TheApplicationOpensOnTheCounter()
    {
        UITest.Run(new CounterApp(), ui =>
        {
            ui.Click(ui.FindByText("-"));
            ui.Expect("count").HasText("Clicked -1 times");
        });
    }
}
```
<!-- endsnippet -->

```sh
dotnet test                                     # in the solution directory
dotnet publish Hello.Tests -c Release           # the same tests as a Native AOT executable, which is the form that ships
```

Then run the executable: `./Hello.Tests/bin/Release/net11.0/osx-arm64/publish/Hello.Tests` on macOS,
`.\Hello.Tests\bin\Release\net11.0\win-x64\publish\Hello.Tests.exe` on Windows,
`./Hello.Tests/bin/Release/net11.0/linux-arm64/publish/Hello.Tests` (or `linux-x64`) on Linux.

Native AOT publishing prints notes from the system linker (on macOS about modules built with `-gmodules`, a missing
module cache, and the symbol `_GCContractDescriptorWKSPointerData`); they are not errors. [Testing](testing.md) covers the rest: keyboard and text input, time and animation, asynchronous work, themes and
right-to-left layout, and comparing captured pixels with reference images.

## Publishing it

```sh
dotnet publish Hello -c Release                        # one Native AOT executable
dotnet publish Hello -c Release -p:FujuPackage=true    # the artefact to ship
```

The executable is `Hello/bin/Release/net11.0/<runtime>/publish/Hello` (`Hello.exe` on Windows). On x64 it
requires a processor with AVX2. With `FujuPackage=true` you also get, in `Hello/bin/Release/net11.0/<runtime>/package/`:

| System | What is in `package/` |
|---|---|
| macOS | `Hello.app`, signed ad hoc, and `Hello-1.0.0-osx-arm64.zip` (`-p:FujuMacArchive=dmg` for a disk image instead) |
| Windows | `Hello.exe` with its manifest, version resource and icon, and `Hello-1.0.0-win-x64.zip` |
| Linux | `Hello-1.0.0-linux-arm64.tar.gz` (or `linux-x64`), holding `bin/Hello`, `share/applications/com.example.hello.desktop`, its AppStream metainfo and the icon under `share/icons/hicolor`; a user installs it with `tar -xzf Hello-1.0.0-linux-arm64.tar.gz -C ~/.local`. Beside it, `com.example.hello.json`, a Flatpak manifest that builds from the tarball |

[Publishing and size](publishing.md) covers signing, the release settings and what
each feature adds to the size.

## The whole program

This is everything the counter needs, in one file:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/GettingStarted/Counter.cs#whole -->
```csharp
using Fuju;
using static Fuju.UI;

namespace GettingStarted;

public sealed partial class Counter : Component
{
    [State] public partial int Count { get; set; }

    protected override Node Build() =>
        Column(
            Text(() => $"Clicked {Count} times").FontSize(24).TestId("count"),
            Row(
                Button("-", () => Count--),
                Button("+", () => Count++).TestId("increment")
            ).Gap(8)
        ).Padding(16).Gap(12);
}

[Main]
public sealed class CounterApp : App
{
    protected override Window MainWindow() => Window("Counter", new Size(480, 320), () => new Counter());
}
```
<!-- endsnippet -->

Next: [The mental model](mental-model.md). It is short, and it is the page that saves you the most time.
