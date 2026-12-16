# The Fuju guide

This guide is for people who build applications with Fuju. It assumes you know C# and .NET, and nothing about
Fuju. Read the first three pages in order; after that, read what your application needs.

Every code example on these pages is a region of a source file in
[`tests/Fuju.Docs.Tests`](../../tests/Fuju.Docs.Tests), which the build compiles and whose tests run each
example; a test fails when a page and its source differ.

## Start here

1. [What Fuju is](what-is-fuju.md): what it is and is not, and what works on each system.
2. [Getting started](getting-started.md): install, create an application from the template, run, test, publish.
3. [The mental model](mental-model.md): nodes are created once, `Build()` runs once, lambdas re-run; why there
   is no virtual tree, and the mistakes people coming from React, Compose, SwiftUI, WPF or Avalonia make.

## Building the interface

4. [State and structure](state.md): state properties, derived values, `Signal`, `StateList`, `Effect`, `Show`,
   `For`, `Dynamic`, components and their lifetime.
5. [Layout](layout.md): rows, columns, stacks, grids, wrapping, scrolling, sizing, right-to-left layout and your
   own containers.
6. [Styling and themes](styling.md): modifiers, styles, interaction states, theme tokens, themes, and building
   your own control.
7. [Text](text.md) covers labels, rich text, fonts, wrapping and selection.
   [Localisation](localisation.md) covers translations, dates and clocks.
8. [Text editors of your own](text-editors.md): an editor the text boxes cannot be, on the layout, keys, input
   methods and caret they are built on.
9. [Controls](controls/README.md): every control, one page per family.
10. [Animation](animation.md): transitions, animated values, enter and exit, reduced motion.

## The application around it

11. [Windows, popups and materials](windows.md): the main window, more windows, popups, title bars and the
    system materials of each system.
12. [Asynchronous work](async.md): async handlers, background work, commands, resources, inboxes and
    cancellation.
13. [Desktop integration](desktop-integration.md): file pickers, opening files with the application, drag and drop, the
    clipboard, opening links, settings, the system menu bar, tray icons and system notifications.
14. [Images and icons](images-and-icons.md): bitmaps, SVG, vector paths and the Fluent icon set.
15. [Accessibility](accessibility.md): what screen readers see and how to describe your own controls.
16. [The camera, the location and other things of the system's](system-resources.md): asking the user for a
    permission, letting go while the window cannot be seen, and what a component declares for each system.

## Shipping

17. [Testing](testing.md): `Fuju.Testing`, mounting components without a window, acting by test identifier and
    intent, expectations, audits, time and pixels.
18. [Publishing and size](publishing.md): Native AOT, packaging per system, release optimisation, what each
    feature costs and how to keep an application small.
19. [Hot Reload](hot-reload.md): what survives an edit and what does not.
20. [Troubleshooting](troubleshooting.md): every diagnostic the analyzers report, and the size traps.

## API reference

[The API reference](../reference/README.md) lists every public type and member of `Fuju`, `Fuju.Fluent`,
`Fuju.Testing` and `Fuju.Icons.Fluent` with its summary, each signature as C# declares it. It is generated from the compiled assemblies and their XML documentation, and a
test fails when it is out of date. The full documentation, with remarks and parameters, ships in the packages and shows
in your editor.

## Contributing

For the design of the framework itself (how to contribute to it), read [the architecture
document](../architecture.md) and [the contributor's guide](../contributing.md).
