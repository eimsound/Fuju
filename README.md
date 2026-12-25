# Fuju

Fuju is a UI framework for desktop applications in C#. It draws every window itself on the GPU, in the look of
Fluent Design 2, and publishes each application as one Native AOT executable that depends only on the system's own
libraries. It targets .NET 11 and runs on macOS, Windows and Linux, and on iOS, Android and the web (below).

A component's `Build()` runs once, when it is shown. When state changes, only the small lambdas that read that state
run again, and they write the new value into the node that shows it: there is no virtual tree and nothing is
compared.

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

The [Gallery](samples/Gallery) shows every control and capability beside the code that produces it; run it from a clone
with `dotnet run --project samples/Gallery/Gallery`.

![The Fuju Gallery on macOS: its home page of controls to try: buttons, choices, a slider, text fields, a list, an info bar, icons and menus](docs/images/gallery.png)

## Where it runs

| | macOS | Windows | Linux |
|---|---|---|---|
| Systems | macOS 27, Apple silicon | Windows 11, x64 with AVX2 | Wayland or X11; x64 with AVX2, or arm64 |
| Windows and input | AppKit | Win32 | Wayland, X11 |
| Rendering | Metal | Direct3D 11 | wgpu: Vulkan or OpenGL ES |
| Text | Core Text | DirectWrite | fontconfig, HarfRust |
| Accessibility | AccessKit | AccessKit (UI Automation) | AccessKit (AT-SPI) |
| Packaging | `.app`, zip or dmg | executable and zip | `.tar.gz` with a desktop entry, Flatpak manifest |

iOS and Android run Fuju applications made from the `fuju-mobile` template, less completely than the desktop
([details](docs/guide/what-is-fuju.md#ios-and-android)), and a browser runs one made from the `fuju-web` template
([details](docs/guide/what-is-fuju.md#the-web)).

## Getting started

The packages are published on nuget.org as `Fuju`, `Fuju.Fluent`, `Fuju.Apple`, `Fuju.Windows`, `Fuju.Linux`,
`Fuju.iOS`, `Fuju.Android`, `Fuju.Web`, `Fuju.Native.<runtime>`, `Fuju.Testing`, `Fuju.Icons.Fluent`, `Fuju.Sdk` and
`Fuju.Templates`. An application uses
the project SDK `Fuju.Sdk`, which picks the platform of the system it is built for, and starts from the template:

```sh
dotnet new install Fuju.Templates
dotnet new fuju -n Hello
dotnet run --project Hello/Hello
```

[Getting started](docs/guide/getting-started.md) goes from there to a tested and published application.

## Awesome Fuju

Projects around Fuju, each in its own repository and built on Fuju's public API.

| Project | What it adds |
|---|---|
| [Fuju.Toolkit](https://github.com/eimsound/Fuju.Toolkit) | Extension components, a package each: a code editor, rich text, charts, Markdown, glass surfaces and more |
| [Fuju.Material](https://github.com/eimsound/Fuju.Material) | A Material 3 Expressive design system and controls, in place of the Fluent ones |
| [Fuju.WebView](https://github.com/eimsound/Fuju.WebView) | Web content in Fuju windows, on each system's own browser engine |
| [Fuju.WebView.WPE](https://github.com/eimsound/Fuju.WebView.WPE) | WPE WebKit carried with the application, for Fuju.WebView on Linux |
| [Fuju.Collaboration](https://github.com/eimsound/Fuju.Collaboration) | Shared application state for several participants, each with an independent view |
| [Tryanks.Fuju.Web](https://github.com/Tryanks/Fuju.Web) | A third-party browser platform that draws with the DOM rather than a canvas, and serves a desktop application to browsers |

## Read more

- [The guide](docs/guide/README.md): [what Fuju is](docs/guide/what-is-fuju.md), [the mental
  model](docs/guide/mental-model.md), state, layout, styling, text, the controls, windows, testing, publishing and
  more. Every example in it is compiled and run by a test.
- [The API reference](docs/reference/README.md).
- [The roadmap](ROADMAP.md): what is planned and not built.
- [Contributing](docs/contributing.md): building and testing Fuju itself, and [the architecture](docs/architecture.md)
  every change follows.

## Licence

Fuju is licensed under the [Apache License, Version 2.0](LICENSE); see also [NOTICE](NOTICE). The third-party
components it contains or is built from are listed in [THIRD-PARTY-NOTICES](THIRD-PARTY-NOTICES).
