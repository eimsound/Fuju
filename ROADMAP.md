# Roadmap

What is planned and not built. Everything else Fuju does is in [the guide](docs/guide/README.md).

## Components

The core carries the controls an application of any kind needs. Larger and more specialised components come as
separate packages, one per component, kept together in one extensions repository beside the core, so that an
application references only the ones it uses. A component gets a repository of its own only where it must: one that
builds a native engine.

- **`Fuju.Editor`**: a code editor.
- **`Fuju.RichText`**: a rich text editor. Today the text field and the text area edit plain text.
- **`Fuju.Charts`**: a chart library.
- More components are added there as they are needed, each named `Fuju.<what it is>`, in one word where one will do.

## Localisation

- **Translating an application.** String tables generated at compile time, strongly typed and without reflection,
  switched at run time, and reaching the controls' own strings (`ControlStrings`) as well as the application's.
  Today translating the interface is the application's work.
- **Dates and times in the user's language.** The calendar, date and time pickers show English month names and
  AM/PM; they are to take the names and formats from the culture, with the rest of the localisation work.

## Controls

- **Tabs torn out into windows.** Dragging a tab out of a tab strip to open it in a new window.

## The web

`Fuju.Web` runs an application in a browser (WebGPU, or WebGL 2 where WebGPU is not available) and is experimental. It
is developed further once the project is public. Among what it needs:

- An asynchronous start and run in the core, so that the platform finishes its own asynchronous start-up before any
  window is created, instead of `App.Run`, which blocks.
- Asynchronous image decoding (`IImageDecoder` is synchronous).
- A text system of its own, with the fonts bundled with the application, since a browser offers neither system fonts
  nor a system text stack.
- Verification on Safari and with the on-screen keyboards of phones and tablets.

## iOS and Android

Supported through the official .NET targets for those systems (`net11.0-ios`, `net11.0-android`), so that an
application has the systems' complete API bindings instead of a bridging layer written by hand. Fuju connects the
system's surface, lifetime and input to its renderer and controls. This starts from a fresh exploration.

## Web view

`Fuju.WebView` is extended to iOS, Android and the web. In a browser it is expected to be an `iframe` over the canvas,
with what the same-origin policy allows: full use of inline and same-origin pages, display only of pages from other
origins.
