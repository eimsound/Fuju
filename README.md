# Fuju

Fuju is a UI framework for writing desktop applications in C#. It draws every window itself on the GPU, looks like
Fluent Design 2 (WinUI 3, Windows 11) on every system, and publishes each application as one Native AOT executable
that depends only on the system's own libraries. It targets .NET 11 and C# 15, and runs on macOS, Windows and Linux.

Every node of the interface is created once. A component's `Build()` runs once, when it is shown; afterwards, when
state changes, only the small lambdas that read that state run again, and they write the new value into the node
that shows it. There is no virtual tree and nothing is compared:

<!-- snippet: samples/Counter/Counter.cs -->
```csharp
using Fuju;
using static Fuju.UI;

namespace CounterSample;

sealed partial class Counter : Component
{
    [State] public partial int Count { get; set; }

    protected override Node Build() =>
        Column(
            Text(() => $"Clicked {Count} times").FontSize(24),
            Row(
                Button("-", () => Count--),
                Button("+", () => Count++)
            ).Gap(8),
            Show(() => Count >= 10, () => Text("That is plenty").Color(Color.Hex(0xD08030)))
        ).Padding(16).Gap(12);
}

// The entry point (Main, which creates the platform the build targets and calls App.Run) is generated.
[Main]
sealed class CounterApp : App
{
    protected override Window MainWindow() => Window("Counter", () => new Counter());
}
```
<!-- endsnippet -->

This is the whole of `samples/Counter`: the program's `Main` is generated from `[Main]`.

**Status:** in development. Not published on nuget.org: you build the packages from this repository
([Getting started](docs/guide/getting-started.md)). The three desktop systems are the primary target; `Fuju.Web` is an
experimental browser backend. What is planned and not built is in the [roadmap](ROADMAP.md). Licensed under the
[Apache License 2.0](LICENSE).

## What works on each system

Everything below is on `main`. The guide's [What Fuju is](docs/guide/what-is-fuju.md#what-works-on-each-system)
has the full table.

| | macOS | Windows | Linux |
|---|---|---|---|
| Versions | macOS 27, Apple silicon | Windows 11, x64 with AVX2; Windows 10 starts, [without what needs Windows 11](docs/guide/what-is-fuju.md#windows-10) | Wayland or X11, the glibc the executable was published with, or later; x64 with AVX2, or arm64 |
| Windows, input, input methods | AppKit | Win32, IMM32 | Wayland (text-input-v3), X11 (IBus) |
| Rendering | Metal | Direct3D 11 | wgpu: Vulkan, or OpenGL ES |
| Text | Core Text | DirectWrite | fontconfig, HarfRust, Fuju's rasteriser (no hinting) |
| Images, SVG, icons | ImageIO; resvg; Fluent icons | WIC; resvg; Fluent icons | Fuju's PNG decoder and Rust decoders; resvg; Fluent icons |
| Every control, popups, more windows, title bars | Yes | Yes | Yes; Wayland does not allow placing windows or keeping them on top |
| System materials | macOS materials | Mica, Acrylic | A compositor blur where offered, else a solid colour |
| File dialogs, drag and drop | Yes | Yes | Desktop portal; Wayland data devices and X11 XDND |
| Accessibility | AccessKit | AccessKit (UI Automation) | AccessKit (AT-SPI), started only when an assistive technology runs |
| Packaging | `.app` and zip or dmg | executable and zip | install tree and `.tar.gz` with a desktop entry |

## Documentation

- **[The guide](docs/guide/README.md)** for people who build applications: [what Fuju is](docs/guide/what-is-fuju.md),
  [getting started](docs/guide/getting-started.md), [the mental model](docs/guide/mental-model.md) (read this one
  first if you know React, SwiftUI, Compose, WPF or Avalonia), state, layout, styling, text, every control, animation,
  windows, async, desktop integration, images and icons, accessibility, testing, publishing and size, Hot Reload and
  troubleshooting. Every code example in it compiles and is run by a test.
- **[The API reference](docs/reference/README.md)**, generated from the assemblies and their XML documentation.
- **[The architecture](docs/architecture.md)**: the design every change must follow, split by area under
  [`docs/architecture/`](docs/architecture/).
- **[The contributor's guide](docs/contributing.md)**: building, testing on each system (macOS, Windows,
  Linux), adding a control or a renderer primitive, and which rules are
  checked by tools.
- **[The diagnostics](docs/diagnostics.md)** the analyzers report.

## Repository layout

| Path | Contents |
|---|---|
| `src/Fuju` | The platform-independent core: state, nodes, layout, input, styling, themes and designs, the controls every design needs (menus, flyouts, tooltips, text fields, tables, trees) in a plain look, text, graphics, images, accessibility, and the platform, renderer and text contracts |
| `src/Fuju.Fluent` | Fluent Design 2: the Fluent tokens, the Fluent design and the Fluent controls; the default look of an application |
| `src/Fuju.Apple`, `src/Fuju.Windows`, `src/Fuju.Linux`, `src/Fuju.Web` | The platforms: windowing, input, renderer, text system, images, desktop integration (plus the experimental browser backend in `Fuju.Web`, outside the default desktop solutions) |
| `src/Fuju.Icons.Fluent` | Microsoft's Fluent UI System Icons, generated |
| `src/Fuju.Testing` | The testing library for applications |
| `src/Fuju.Generators` | The source generators and analyzers |
| `src/Fuju.Sdk`, `src/Fuju.Templates`, `src/Fuju.Native` | The project SDK, the `dotnet new fuju` template, the native library's packages |
| `native` | The native library of Rust dependencies (`native/README.md`) |
| `shaders` | The Metal, HLSL and WGSL shaders (`shaders/metal/PORTING.md` is the porting note) |
| `samples` | `Counter`; `Tour` (text, fields, a list, images, a popup and a second window); `Gallery` (every built-in control and API page) |
| `tests` | The test projects, including `Fuju.Docs.Tests` (the guide's examples) |
| `tools` | The generators of tables, icons and notices |
| `docs` | The guide, the API reference, the architecture, the contributor's guide and diagnostics |

## Building and testing

On a Mac (macOS 27, the .NET 11 SDK, Xcode with its Metal toolchain):

```sh
dotnet test --project tests/Fuju.Tests
dotnet run --project samples/Counter
```

Windows is built on Windows (`Fuju.Windows.slnx`), and Linux on Linux (`Fuju.Linux.slnx`). [The contributor's guide](docs/contributing.md) covers all three, the Native AOT test executables
and the native library.

## Contributing and licence

Contributions are accepted under the Apache License 2.0; [the contributor's guide](docs/contributing.md) says how.
Fuju is licensed under the [Apache License, Version 2.0](LICENSE); see also [NOTICE](NOTICE). The third-party
components it contains or is built from, and their licences, are listed in [THIRD-PARTY-NOTICES](THIRD-PARTY-NOTICES).
