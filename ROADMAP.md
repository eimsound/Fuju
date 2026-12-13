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
`TextEditorNode`; the editing keys are ([editing.md](docs/architecture/editing.md)). Still internal:

- **The window's text system and settings** for a node outside a layout pass (`WindowHost.TextSystem`, the system
  appearance), and the caret blink on the window's clock with the system's period.
- **Text boundaries**: grapheme clusters and words as the core's text boxes step by them (`TextBoundaries`,
  `TextBreaker`).
- **Paragraph layout**: shaping style runs, bidirectional levels, wrapping, lines and visual runs, carets, hit tests
  and range rectangles (`TextLayout`, `ParagraphLayout`, `TextSource`), and painting them.
- **Caret movement** by grapheme, word, line, page and document in visual order over a layout, which `TextEditor`
  then takes from it.
- **Scrolling of virtualised content**: a scroller whose content keeps its own position in double precision, which a
  text area of a million lines can be.
- **Text ranges for accessibility**: a node's lines and ranges for the semantic tree's text, with the accessibility
  model's text pattern.
- **Fluent**: a button with only an icon, and a monospace text style.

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
