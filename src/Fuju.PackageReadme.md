# {PackageId}

{Description}

## What Fuju is

Fuju is a UI framework for applications in C#. It draws every window itself on the GPU, in the look of Fluent Design 2,
and publishes each application as one Native AOT executable that depends only on the system's own libraries. It runs
on macOS, Windows and Linux; iOS, Android and the browser run Fuju applications too.

A component's `Build()` runs once, when it is shown. When state changes, only the small lambdas that read that state
run again, and they write the new value into the node that shows it: there is no virtual tree and nothing is compared.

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

![The Fuju Gallery on macOS: its home page of controls to try: buttons, choices, a slider, text fields, a list, an info bar, icons and menus](https://raw.githubusercontent.com/eimsound/Fuju/{SourceRef}/docs/images/gallery.png)

## Getting started

With the .NET 11 SDK:

```sh
dotnet new install Fuju.Templates
dotnet new fuju -n Hello
dotnet run --project Hello/Hello
```

The application's project uses the project SDK `Fuju.Sdk`, which references `Fuju`, `Fuju.Fluent`, the package of the
system the build targets and Fuju's native library: an application adds none of them itself.
`dotnet publish -p:FujuPackage=true` makes the system's kind of application: a `.app` on macOS, one executable on
Windows, a tarball with a desktop entry and a Flatpak manifest on Linux, a static site for the web; on iOS and Android
the workload's own publishing makes the application.

| Package | What it is |
|---|---|
| [Fuju.Templates](https://www.nuget.org/packages/Fuju.Templates) | `dotnet new fuju`, `fuju-mobile` and `fuju-web`: where an application starts |
| [Fuju.Sdk](https://www.nuget.org/packages/Fuju.Sdk) | The project SDK every application uses |
| [Fuju](https://www.nuget.org/packages/Fuju) | The core: state, components, layout, input, styling, animation |
| [Fuju.Fluent](https://www.nuget.org/packages/Fuju.Fluent) | Fluent Design 2 and its controls |
| [Fuju.Icons.Fluent](https://www.nuget.org/packages/Fuju.Icons.Fluent) | Microsoft's Fluent UI System Icons, added when wanted |
| [Fuju.Testing](https://www.nuget.org/packages/Fuju.Testing) | Testing components and windows without opening a window |
| `Fuju.Apple`, `Fuju.Windows`, `Fuju.Linux`, `Fuju.iOS`, `Fuju.Android`, `Fuju.Web`, `Fuju.Native.<runtime>` | Each system's platform and the native library, referenced by `Fuju.Sdk` |

## Read more

- [The guide](https://github.com/eimsound/Fuju/blob/{SourceRef}/docs/guide/README.md): what Fuju is, the mental model, state,
  layout, styling, text, the controls, windows, testing and publishing. Every example in it is compiled and run by a
  test.
- [The Gallery](https://github.com/eimsound/Fuju/tree/{SourceRef}/samples/Gallery): every control and capability beside the
  code that produces it.
- [The API reference](https://github.com/eimsound/Fuju/blob/{SourceRef}/docs/reference/README.md) and
  [the roadmap](https://github.com/eimsound/Fuju/blob/{SourceRef}/ROADMAP.md).
- [The repository](https://github.com/eimsound/Fuju), where issues are reported.

Fuju is licensed under the Apache License 2.0 (`LICENSE` and `NOTICE` in this package); the third-party components it
contains and their licences are listed in `THIRD-PARTY-NOTICES` in this package.
