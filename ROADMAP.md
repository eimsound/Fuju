# Roadmap

What is planned and not built. Everything else Fuju does is in [the guide](docs/guide/README.md).

## Components

The core carries the controls an application of any kind needs. Larger and more specialised components come as
separate packages, one per component, kept together in one extensions repository beside the core, so that an
application references only the ones it uses. A component gets a repository of its own only where it must: one that
builds a native engine.

The components written and those planned are listed in the extensions repository,
[Fuju.Toolkit](https://github.com/eimsound/Fuju.Toolkit), which keeps its own plan.

## Drawing

Transforms are any 2D affine map, on every renderer and a sink ([transforms.md](docs/architecture/transforms.md)). Still
to come, each on every renderer (Metal, Direct3D 11, wgpu, WebGPU, WebGL 2, the software renderer) and through
`IPaintSink`:

- **Video and external textures**:
  - **Imported surfaces.** DMA-BUF frames with a format modifier and up to four planes on wgpu's Vulkan on Linux, converted
    to RGB on the GPU when they are notified updated, as the other renderers' imported surfaces are.
  - **What the renderer can do, tracked.** `AppWindow.SupportsExternalTexture`, `SupportsVideoTexture` and
    `SupportsVideoHardwareBuffers` are read once today; they are to be tracked, so that a component that chose a
    shared surface or a hardware buffer takes its other path when a renderer reset moves the window to a device that
    answers differently, and when the window opens. What each renderer must provide first is listed in
    [graphics.md](docs/architecture/graphics.md), "What a renderer can do, asked by the application": answers that
    hold between resets, every change reported as a reset with the new answers already in place, and textures made
    under the old answers that draw nothing and refuse updates.
- **Geometry kept on the GPU**:
  - **Cache by scale.** Paths flattened once per octave of the scale they are drawn at, not per exact scale.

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

## Touch, pens and touchpads

- **A precision touchpad on Windows, used by hand.** Its scrolling and pinching come through DirectManipulation and are
  tested as its handler would report them; no touchpad has driven them. The first gesture over a window still arrives
  as wheel messages, because DirectManipulation is set up when the first of them shows that there is a touchpad.
- **Touch screens and touchpads on Linux, used by hand.** `wl_touch`, XInput 2 touch, and a touchpad's gesture phases
  on X11 have run on no device; the phases on X11 follow what libinput's driver sends, and another driver's touchpad
  scrolls without them.
- **A pen's barrel button.** A pen pans with its tip and its barrel button is a secondary press; dragging with the
  button held to select text, as Windows does, is not implemented. A pen on Linux arrives as the mouse (neither
  the Wayland tablet protocol nor XInput 2's tablet devices are read).
- **A touch screen and a pen on Windows, and a trackpad's two gestures at once on macOS, used by hand.** Touch and pen
  messages are tested as the window procedure decodes them; magnifying and rotating in one gesture has been run with
  no trackpad.
