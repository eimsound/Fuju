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

## Controls

WinUI 3 controls not yet in the core or `Fuju.Fluent`:

- **`ListView`.** A list of items in Fluent's item look that selects one or several, invokes and reorders them, built
  on the lazy `List`.
- **`SelectorBar`.** A row of text items with an indicator under the selected one, switching between a few views.
- **`SplitView`.** A pane beside the content, shown inline, over it or reduced to icons, opened and closed by the
  application.
- **`RelativePanel`.** A container that places each child relative to the panel or to its siblings: beside, above,
  below, aligned with their edges or centres.
- **`Viewbox`.** Scales its one child uniformly to the space it is given.
- **Absolute positioning.** A container that places each child at given coordinates, as WinUI's `Canvas` panel does.
- **`SemanticZoom`.** Two views of one grouped collection, the items and an index of their groups, switched by a
  pinch, `Control` and the wheel, or a group header.
- **`CommandBarFlyout`.** A command bar in a flyout: the primary commands as a row of icons, the secondary as a menu
  below them, as text editing's context menus are.
- **`AnnotatedScrollBar`.** A vertical scroll bar labelled along its length (letters, dates) that jumps through a long
  collection.
- **`PagerControl`.** Numbered page navigation: first, previous, next and last buttons around the page number, chosen
  from a combo box, a number box or a row of buttons.
- **Tabs torn out into windows.** Dragging a tab out of a `TabView` to open it in a new window.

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

An application for iOS or Android targets the official .NET workload for that system (`net11.0-ios`,
`net11.0-android`) and references Fuju's platform package for it. The workload starts the application, binds the whole
of the system's API to C#, and builds, signs and packages it. Fuju brings no host shell, launcher or bridging layer of
its own, so an application calls any system API from C# directly, and neither system needs MAUI.

What Fuju adds on each is what it adds on a desktop system: a view that owns the GPU surface, and the system's input,
text entry, lifetime and metrics delivered to the same renderer and controls.

- **Android.** An `Activity` and a `View` written in C# over the official bindings. The view draws through wgpu, on
  Vulkan or on OpenGL ES where a device has no Vulkan, and makes its surface again whenever the system takes it away:
  on rotation, on return from the background. Touch, focus, the on-screen keyboard with its composition, the insets
  and the display density reach Fuju from the view.
- **iOS.** A `UIView` over a Metal layer, with its view controller, written in C# over the official bindings. Drawing
  and text are what macOS has, Metal and Core Text; under them UIKit takes AppKit's place: touch, the on-screen
  keyboard with its marked text, the safe areas, the scene's lifetime.
- **Publishing.** Native AOT, as on the desktop. Where it falls short on a system, the workload's default runtime is
  used there instead.
- **Verified first on each system**, with a release build on a real device: the start to the first frame; touch and
  text entry with the on-screen keyboard, composition included; rotation, going to the background and coming back,
  with the surface made again; the package's size and the time of a cold start.

## Web view

`Fuju.WebView` is extended to iOS, Android and the web. In a browser it is expected to be an `iframe` over the canvas,
with what the same-origin policy allows: full use of inline and same-origin pages, display only of pages from other
origins.
