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
- **`Fuju.Markdown`**: renders Markdown in the GitHub Flavored Markdown dialect (tables, task lists, strikethrough,
  autolinks, fenced code), its text selectable and copyable across the whole document.
- **`Fuju.Rating`**: a row of stars to read or set a rating (WinUI's `RatingControl`).
- **`Fuju.FlipView`**: one item of a collection at a time, flipped through with buttons, the keyboard or a swipe
  (WinUI's `FlipView`).
- **`Fuju.PullToRefresh`**: pulling a scrolled list past its start to refresh it (WinUI's `RefreshContainer`).
- **`Fuju.Swipe`**: commands revealed by swiping an item sideways (WinUI's `SwipeControl`).
- **`Fuju.Lottie`**: plays Lottie animations (WinUI's `AnimatedVisualPlayer`).
- **`Fuju.Maps`**: an interactive map (WinUI's `MapControl`).
- **`Fuju.Camera`**: a live camera preview (WinUI's `CaptureElement`).
- More components are added there as they are needed, each named `Fuju.<what it is>`, in one word where one will do.

## Localisation

- **Translating an application.** String tables generated at compile time, strongly typed and without reflection,
  switched at run time, and reaching the controls' own strings (`ControlStrings`) as well as the application's.
  Today translating the interface is the application's work.
- **Dates and times in the user's language.** The calendar, date and time pickers show English month names and
  AM/PM; they are to take the names and formats from the culture, with the rest of the localisation work.

## The web

`Fuju.Web` runs an application in a browser (WebGPU, or WebGL 2 where WebGPU is not available), with a bundled
HarfRust text system and default font, `harfrust-paint` SVG text support, asynchronous browser image decoding,
viewport-positioned popups, an ARIA accessibility mirror, `localStorage`-backed settings, NV12 video and external
browser-image textures, `Fuju.Sdk` integration and the `fuju-web` template (`dotnet publish -p:FujuPackage=true`).
Remaining work:

- Verification on Safari and with the on-screen keyboards of physical phones and tablets.
- A first-class asynchronous run entry point on `App`/`IPlatform` if core initialisation beyond `App.Start`/`AppSession`
  requires awaiting before any window is created.

## iOS and Android

Applications run on both (`net11.0-ios`, `net11.0-android`, the `fuju-mobile` template), checked in the iOS Simulator
and the Android emulator. Remaining work:

- A release build run on a real phone and tablet of each system, with the time of a cold start measured there.
- VoiceOver and TalkBack: the accessibility tree reaches both systems, and neither screen reader has been used with it.
- Rotation on iOS checked on screen (the surface is made again at the new size).
- Text entry: the input method is given no text around the caret, so suggestions, autocorrection and automatic
  capitals are off.
- Pasting on iOS what another application copied without the system's permission prompt (a paste control).
- Second windows: an application has one, and on iPad and in Android's multi-window mode the calls that open another
  open nothing.

## Web view

`Fuju.WebView` is extended to iOS, Android and the web. In a browser it is expected to be an `iframe` over the canvas,
with what the same-origin policy allows: full use of inline and same-origin pages, display only of pages from other
origins.
