# Roadmap

What is planned and not built. Everything else Fuju does is in [the guide](docs/guide/README.md).

## Components

The core carries the controls an application of any kind needs. Larger and more specialised components come as
separate packages, one per component, kept together in one extensions repository beside the core, so that an
application references only the ones it uses. A component gets a repository of its own only where it must: one that
builds a native engine.

The components written and those planned are listed in the extensions repository,
[Fuju.Toolkit](https://github.com/eimsound/Fuju.Toolkit), which keeps its own plan.

## Text editing surfaces

An editor written outside the core (a code editor, a rich text editor) is to be built on the same public model as
`TextEditorNode`; the editing keys, the window's text system and settings, the caret's blink, the text source and its
grapheme and word boundaries are public ([editing.md](docs/architecture/editing.md)). Still internal:

- **Paragraph layout**: shaping style runs, bidirectional levels, wrapping, lines and visual runs, carets, hit tests
  and range rectangles (`TextLayout`, `ParagraphLayout`), and painting them.
- **Caret movement** by grapheme, word, line, page and document in visual order over a layout, which `TextEditor`
  then takes from it.
- **Scrolling of virtualised content**: a scroller whose content keeps its own position in double precision, which a
  text area of a million lines can be.
- **Text ranges for accessibility**: a node's lines and ranges for the semantic tree's text, with the accessibility
  model's text pattern.
- **Fluent**: a button with only an icon, and a monospace text style.

## Drawing

Transforms are any 2D affine map, on every renderer and a sink ([transforms.md](docs/architecture/transforms.md)). Still
to come, each on every renderer (Metal, Direct3D 11, wgpu, WebGPU, WebGL 2, the software renderer) and through
`IPaintSink`:

- **Accessibility under transforms**: an element of a turned, skewed or unevenly scaled node, or one scaled about
  another origin, reported with its whole transform (AccessKit's per-node affine); today the semantic tree places
  elements through a translation and one scale about the centre.
- **Custom effects under turned clips**: an effect's last pass clipped by the whole chain of clip entries, each in its
  frame, as other primitives are; today by its composite's own entry.
- **Stroke dashes**: dash arrays and an offset for stroked paths and borders.
- **Brushes**: gradients on rectangles, text and strokes; image and pattern brushes; focal radial and sweep (conic)
  gradients.
- **Compositing**: blend modes; a layer's content as a mask (by alpha or luminance, inverted or not), masks combined,
  feathered and faded.
- **Geometry kept on the GPU**: paths triangulated once and drawn again under another transform without being built
  again, for content with as many paths as a map.
- **Text under transforms**: glyphs rasterised at the angle and scale they are drawn at instead of upright and
  resampled; text along a path.

## Localisation

- **Translating an application.** String tables generated at compile time, strongly typed and without reflection,
  switched at run time, and reaching the controls' own strings (`ControlStrings`) as well as the application's.
  Today translating the interface is the application's work.
- **Dates and times in the user's language.** The calendar, date and time pickers show English month names and
  AM/PM; they are to take the names and formats from the culture, with the rest of the localisation work.

## The web

- A run on physical phones and tablets, with their on-screen keyboards. Chrome and Safari on macOS and Safari in the
  iOS Simulator are checked; Firefox is not.
- A first-class asynchronous run entry point on `App`/`IPlatform` if core initialisation beyond `App.Start`/`AppSession`
  requires awaiting before any window is created.

## iOS and Android

Applications run on both (`net11.0-ios`, `net11.0-android`, the `fuju-mobile` template), checked in the iOS Simulator
and the Android emulator. Remaining work:

- A release build run on a real phone and tablet of each system, with the time of a cold start measured there.
- VoiceOver and TalkBack used through their gestures, on a device. The trees have been read in the Simulator (through
  its accessibility API) and on the emulator (with TalkBack's touch exploration and `uiautomator`). AccessKit's iOS
  adapter reads radio buttons as switches and gives text fields, combo boxes and date pickers no text-field trait.
- `⌘V` from a hardware keyboard on iOS pasting what another application copied, seen with a real keyboard. The key is
  left to the system, which sends the view its `paste:` as it does to a text field; in the Simulator, with keys sent
  by `idb`, that paste reads only what the application itself copied, and a `UITextField`'s reads no more.
