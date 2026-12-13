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
`TextEditorNode`; the editing keys, the window's text system and settings, the caret's blink, the text source, its
boundaries, its layout, caret movement, painting, scrolling and the lines assistive technologies read are public
([editing.md](docs/architecture/editing.md)). Still to come:

- **Long documents**: a lazily shaped layout that lets go of paragraphs far out of view, which today stay shaped once
  shaped; and the text area's viewport on the public `Scroller`, which it scrolls today with its own code, so that a
  drag that selects scrolls it on while held beyond its edge (`EdgeScroller`), as it does a scroller.
- **The font a node inherits**: the family, size, weight, line height, features and letter spacing a text node would
  take from the modifiers and the theme around it, for an editor's own text (today only the core's nodes read them).

## Drawing

Transforms are any 2D affine map, on every renderer and a sink ([transforms.md](docs/architecture/transforms.md)). Still
to come, each on every renderer (Metal, Direct3D 11, wgpu, WebGPU, WebGL 2, the software renderer) and through
`IPaintSink`:

- **Video and external textures**:
  - **Formats.** Video textures in NV12 and YUY2 (packed 4:2:2), written from the CPU on every renderer, including
    Metal, Direct3D 11 and the software renderer, which have none today.
  - **Imported surfaces.** Two-plane NV12 `IOSurface`s on Metal; NV12 and YUY2 shared textures on Direct3D 11; DMA-BUF
    frames with a format modifier and up to four planes on wgpu's Vulkan on Linux. Each is converted to RGB on the GPU
    when it is notified updated, as video textures are.
  - **Opaque surfaces.** An opaque flag, so that the unused byte of an RGB32 surface is not read as alpha.
  - **Fences.** Direct3D 11 surfaces shared between devices synchronised by a keyed mutex (NT handles) or an
    `ID3D11Fence`, waited on before the frame reads them and signalled after; today only a flush and the producer's
    discipline order them.
  - **Replacing a surface.** Allocates nothing and does not open it again: the last few imported surfaces are kept, as
    a camera cycles through a pool.
  - **Drawing.** A source rectangle and an orientation (the eight EXIF ones: quarter turns, mirrors) on
    `DrawVideoTexture` and `DrawExternalTexture`, with the source a `Stretch` (such as `UniformToFill`) gives.
  - **Tests.** The software and test renderers draw video textures and the real pixels of a software surface, and
    replace one without allocating, so that a component tests its pixels and its steady frames.
- **Brushes**: gradients on rectangles, text and strokes; image and pattern brushes; two-point conical radial gradients
  with a focal point (SVG's `fx`/`fy`, Lottie's highlight) and sweep (conic) gradients.
- **Stroke dashes**: dash arrays and an offset for stroked paths and borders, cut in the path's own units so that they
  hold under any transform.
- **Compositing**:
  - **Blend modes.** A layer composited by any of the 16 blend modes of W3C Compositing (those of After Effects and
    Lottie, including hue, saturation, colour and luminosity), reading the backdrop under it.
  - **Content masks.** A layer's content as the mask of another (a track matte): by alpha or by luminance, inverted or
    not.
  - **Masks combined.** Paths combined in order (add, subtract, intersect, lighten, darken, difference), each inverted
    or not, with its own opacity and feather.
- **Custom effects under turned clips**: an effect's last pass clipped by the whole chain of clip entries, each in its
  frame, as other primitives are; today by its composite's own entry.
- **Geometry kept on the GPU**:
  - **Cache by scale.** Paths flattened once per octave of the scale they are drawn at, not per exact scale.
  - **Recordings.** A recording of paint calls drawn again under any transform without going back through the CPU,
    for content whose shapes stay while their transforms animate (an animation's layers, a map).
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
