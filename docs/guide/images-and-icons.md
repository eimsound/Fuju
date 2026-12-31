# Images and icons

This page covers the three ways Fuju draws pictures: bitmaps and SVG documents with `Image(...)`, vector paths with
`Icon(...)`, and Microsoft's Fluent icon set, which is a package of ready-made paths. It assumes you know how nodes
and modifiers work ([Layout](layout.md), [Styling and themes](styling.md)).

## Showing an image

`Image(...)` creates an `ImageNode`. Given a string, it shows a raster file (PNG, JPEG and the other formats in
[the table below](#formats-on-each-system)); a relative path is resolved against the application's base directory,
the directory of the executable.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ImagesAndIcons/Images.cs#file -->
```csharp
// logo.png beside the executable; logo@2x.png is read instead on a display of scale 2.
public static Node Logo() => Image("logo.png");
```
<!-- endsnippet -->

Nothing is read when the node is created. Once the node is in a window, the file is read off the UI thread; it is
decoded when the node is first painted, at the size it is drawn at, in device pixels, so a large photograph shown as a thumbnail is never
held at full size. If the drawn size later grows past what was decoded, the image is decoded again, and the smaller
version shows until the larger one is ready. The load belongs to the component that created the node: removing the
component cancels it.

## Where an image comes from

An `ImageSource` says where the pixels are. `Image(string)` is shorthand for `Image(ImageSource.File(path))`.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ImagesAndIcons/Images.cs#sources -->
```csharp
public static ImageSource FromFile() => ImageSource.File("images/photo.jpg");

public static ImageSource FromResource() =>
    ImageSource.FromResource(typeof(Images).Assembly, "ImagesAndIcons.logo.png");

public static ImageSource FromMemory(byte[] png) => ImageSource.FromBytes(png, key: "avatar:42");

public static ImageSource FromAddress() => ImageSource.FromUri(new Uri("https://example.com/photo.jpg"));
```
<!-- endsnippet -->

| Factory | Reads | Notes |
|---|---|---|
| `ImageSource.File(path)` | a file | Relative to the application's base directory. |
| `ImageSource.FromResource(assembly, name)` | a manifest resource | `name` is the resource's manifest name (`MyApp.Images.logo.png`). |
| `ImageSource.FromBytes(data, key)` | memory you own | Not copied: do not change the bytes while the source is in use. Sources with the same `key` are the same image; without a key the source equals only itself. |
| `ImageSource.FromStream(open, key)` | a stream | `open` runs on a thread-pool thread, once per load. |
| `ImageSource.FromUri(uri)` | an `http` or `https` address | Downloaded with the base library's `HttpClient`. |

Sources are values: two sources made from the same path, resource, address or key are equal, and share one decoded
copy in the cache.

`FromUri` uses .NET's own `HttpClient`, and only an application that calls it links it. That costs about 3.3 to
3.9 MB. If your application already downloads its data, it
can be smaller to fetch the bytes yourself and use `FromBytes`.

To change the image a node shows, pass a function; a new source cancels the load in progress:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ImagesAndIcons/Images.cs#tracked -->
```csharp
[State] public partial ImageSource? Selected { get; set; }

protected override Node Build() =>
    Image(() => Selected).Width(400).Height(300);
```
<!-- endsnippet -->

## Formats on each system

Every system decodes PNG and JPEG; that is the one guarantee. Everything else depends on the system's own decoder.

| System | Decoder | Formats | Animation |
|---|---|---|---|
| macOS | ImageIO | PNG, APNG, JPEG, GIF, HEIF and HEICS, WebP, TIFF, BMP, AVIF and whatever else ImageIO reads | GIF, APNG, WebP, HEICS |
| Windows | Windows Imaging Component | PNG, JPEG, GIF, BMP, TIFF, ICO, JPEG XR; WebP, HEIF and AVIF where the system's codec extensions are installed | GIF only: APNG and animated WebP show their first frame |
| Linux | Fuju's own: PNG in C#, JPEG, WebP and GIF through Rust decoders in Fuju's native library | PNG, APNG, JPEG, WebP, GIF | GIF, APNG, WebP |
| iOS | ImageIO | As on macOS | As on macOS |
| Android | Fuju's PNG decoder in C# for PNG and APNG; Android's `ImageDecoder` for the rest | PNG, APNG, JPEG, WebP, HEIF, AVIF, BMP, ICO, WBMP | APNG only: other animations show their first frame |
| Web | Fuju's PNG decoder in C# for PNG and APNG; the browser's decoders for the rest | PNG, APNG, JPEG, GIF, WebP, AVIF and whatever else the browser reads | APNG; GIF, WebP and AVIF where the browser has WebCodecs' `ImageDecoder`, otherwise their first frame |

Colours are converted to sRGB where the decoder knows the image's colour profile: ImageIO, WIC and Android's decoder
convert images with an embedded profile, and wide-gamut colours outside sRGB are clipped. The Linux decoders apply no colour
profiles to JPEG and WebP. Orientation stored in the file (EXIF) is applied everywhere, so photographs from a camera
show upright. Each decoder's XML documentation (`ImageIODecoder`, `WicDecoder`, `NativeImageDecoder`,
`AndroidImageDecoder`, `WebImageDecoder`) lists what it does with colour and HDR.

## High-DPI files

Beside `logo.png` you may put `logo@2x.png`, `logo@3x.png` and `logo@4x.png`, drawn at two, three and four times
the size. On a display of scale `s` (device pixels per logical pixel) Fuju reads the variant with the smallest scale
of at least `s`, or else the largest there is. An image read from a variant of scale `n` is `1/n` as large in logical
pixels: an 80 by 40 pixel `logo@2x.png` is laid out at 40 by 20, the same as a 40 by 20 `logo.png`. This works for
files and resources; bytes, streams and addresses have scale 1.

The resolution recorded inside a file (its DPI) is ignored: only the name sets the scale.

## Sizing and stretching

An image's natural size is its size in logical pixels. Laid out, the node takes its natural size, scaled down to fit
what its constraints allow and up to what they demand, keeping the aspect ratio. A width alone therefore gives the
height of the aspect ratio:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ImagesAndIcons/Images.cs#width-only -->
```csharp
// A width alone: the height follows the image's aspect ratio.
public static Node Thumbnail() => Image("banner.png").Width(160);
```
<!-- endsnippet -->

An image does not grow to fill the space around it unless its constraints demand it (a stretched child of a column
does: it takes the column's width).

When the node's box and the image have different shapes, `.Stretch(...)` says how the image fills it. The names and
meanings are WinUI's:

| `Stretch` | The image is |
|---|---|
| `Uniform` (default) | scaled, keeping its aspect ratio, to the largest size that fits; the rest of the box is empty |
| `UniformToFill` | scaled, keeping its aspect ratio, to the smallest size that covers the box; what overflows is cut off |
| `Fill` | scaled to the box in each direction separately, so the aspect ratio may change |
| `None` | at its natural size; what does not fit is cut off |

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ImagesAndIcons/Images.cs#sized -->
```csharp
public static Node Banner() =>
    Image("banner.png").Stretch(Stretch.UniformToFill).Width(320).Height(120).CornerRadius(8);
```
<!-- endsnippet -->

`.ImageAlignment(horizontal, vertical)` places the image in the space it does not fill (centred by default).
`.CornerRadius(...)` rounds the image, and borders, backgrounds, padding and state styles work as on any node.

## Right-to-left layouts

In a right-to-left layout the node moves, as every node does, and `Align.Start` and `Align.End` in
`.ImageAlignment` follow the direction; but the picture itself is never mirrored. A photograph or a logo reads the
same in every language. Icons are different: see [vector paths](#vector-paths) below.

## Loading and failure

An image has no placeholder, no error picture and no fade-in of its own: the Fluent design values Fuju takes from
WinUI define none for images. While it loads, the node shows nothing and has no size of its own (unless it is sized);
if loading fails, it stays empty. Add what you want:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ImagesAndIcons/Images.cs#states -->
```csharp
public static Node Avatar(ImageSource source) =>
    Image(source)
        .Width(48).Height(48).CornerRadius(24)
        .Placeholder(() => ProgressRing())
        .ErrorContent(error => Text("No picture").TestId("avatar-error"));
```
<!-- endsnippet -->

`.Placeholder(...)` builds a subtree while the image loads and destroys it when the image shows or fails.
`.ErrorContent(...)` builds one from the exception when loading fails. Both fill the node's content box. The node's
`LoadState` (`Empty`, `Loading`, `Loaded`, `Failed`) and `LoadError` are tracked, so a lambda can read them.

A fade-in when the pixels are ready is an opacity that follows `LoadState`, with a transition:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ImagesAndIcons/Images.cs#fade -->
```csharp
// No fade-in by default. This one starts invisible and fades in when its pixels are ready: an image
// loads once it is laid out, whether or not it is painted.
public static ImageNode FadingPhoto(ImageSource source)
{
    ImageNode image = Image(source);
    return image
        .Opacity(() => image.LoadState == ImageLoadState.Loaded ? 1 : 0)
        .Transition(StyleProperties.Opacity, FluentMotion.ControlNormal);
}
```
<!-- endsnippet -->

An image asks for its decode when it is laid out, at the size layout gives it, so one at opacity 0 loads like any
other. One hidden with `.Visible(false)` takes no space and is not laid out: it reads only the file's header (for its
size) until it is shown.

An `.Enter(...)` animation ([Animation](animation.md)) is not a fade-in of the picture either: it plays when the node
is inserted, which for an image that is still loading is before its pixels arrive.

## Animated images

An animated GIF, APNG or WebP (where the system decodes its frames, see [the table](#formats-on-each-system)) plays
by itself, at its own timing, looping as the file says. It plays only while it is visible: a hidden image, or one
scrolled or clipped out of view, asks for no frames, and continues from where its timeline is when it shows again.
When the user has asked the system to reduce motion, an animated image shows its first frame and does not play.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ImagesAndIcons/Images.cs#animated -->
```csharp
// An animated GIF, APNG or WebP plays by itself; with reduced motion it shows its first frame.
public static Node Loading() => Image("loading.png").Width(16).Height(16);
```
<!-- endsnippet -->

`.Playing(false)` holds an animated image at the frame it shows, the first one if it has not played yet, and asks for
no frames. Bind it to play an image under the pointer or on a click:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ImagesAndIcons/Images.cs#playing -->
```csharp
// Plays only while the switch is on, and goes on from the frame it was held at.
public static Node Sticker(ImageSource source, Signal<bool> plays) =>
    Column(Image(source).Width(96).Height(96).Playing(() => plays.Value), ToggleSwitch(() => plays.Value, v => plays.Value = v));
```
<!-- endsnippet -->

Animated images wait on the window's frame clock, like every other timed thing in a window. In a test, `ui.AdvanceTime(...)` moves them.

## The image cache

Decoded images are kept in one cache for the whole process, `ImageCache`. Every node that shows the same source at
the same size shares one decoded copy, and several nodes asking for it at once cause one read and one decode. Copies
no node shows are kept, most recently used first, until the cache holds more than `ImageCache.Capacity` bytes, 128
MiB by default; then the least recently used are dropped. What is on screen is never dropped, whatever the capacity.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ImagesAndIcons/Images.cs#cache -->
```csharp
ImageCache.Capacity = 64L * 1024 * 1024; // 64 MiB instead of the default 128 MiB
```
<!-- endsnippet -->

The count includes the downloaded bytes of `FromUri` and `FromStream` sources, which are kept so that a larger
decode does not download again. A capacity of zero keeps only what is shown. `ImageCache.Size` and `ImageCache.Count`
say what is held, and `ImageCache.Clear()` drops everything no node shows.

### Preloading

`ImageCache.PreloadAsync(source, within, size)` reads and decodes an image before any node shows it: the next page of
a slide show, the picture behind a tab not yet opened. `within` is any node in the window it will be shown in (its
platform decodes it, at that window's scale); `size` is the size in logical pixels it will be drawn at, or `default`
for its natural size. A node that shows it later takes it from the cache and draws it in its first frame. A raster
decoded at one size serves every smaller one, so preload the largest it will be shown at.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ImagesAndIcons/Images.cs#preload -->
```csharp
// Decodes the next photo while the user looks at this one, so that it shows in the first frame.
public static Task PreloadNext(ImageSource next, Node shownIn) =>
    ImageCache.PreloadAsync(next, shownIn, new Size(320, 240));
```
<!-- endsnippet -->

A preloaded image is kept as any image no node shows is: until the cache needs its room. The task faults if the image
cannot be read or decoded, and is cancelled with its token or the scope that awaits it.

### Images in a node's own paint

A node that paints an image itself (with `DrawImage` or an image brush) takes it from the cache with
`ImageCache.Load(source, within, size)`. The `ImageHandle` it returns holds the decoded image, which the cache does not
evict while it is held, and repaints `within` when the image is ready or has failed. Until then `Bitmap` is `null`;
`Error` says why it failed. An animated image's handle holds its first frame. Dispose the handle when the node no
longer draws the image, at the latest when it is unmounted.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ImagesAndIcons/Images.cs#handle -->
```csharp
// A node that draws an image in its own paint holds it from the cache while it is in a window.
public sealed class Stamp(ImageSource source) : Node
{
    private ImageHandle? _image;

    protected override void OnMount() => _image = ImageCache.Load(source, this, new Size(24, 24));

    protected override void OnUnmount()
    {
        _image?.Dispose();
        _image = null;
    }

    protected override void PaintContent(PaintContext context)
    {
        if (_image?.Bitmap is { } bitmap)
            context.DrawImage(bitmap, new Rect(0, 0, 24, 24));
    }
}
```
<!-- endsnippet -->

## SVG

An SVG document is shown with an `SvgSource`. It is drawn by resvg, in Fuju's native library, at exactly the size and
display scale it is shown, and drawn again when that changes, so it is sharp at every size.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ImagesAndIcons/Vectors.cs#svg -->
```csharp
public static Node Logo() => Image(SvgSource.File("logo.svg")).Width(120);

// A monochrome SVG drawn in the inherited foreground colour, like text.
public static Node Glyph() => Image(SvgSource.File("glyph.svg")).Monochrome().Width(16).Height(16);
```
<!-- endsnippet -->

`SvgSource` has the same factories as `ImageSource` (`File`, `FromBytes`, `FromStream`, `FromResource`, `FromUri`),
plus `FromText` for a document in a string; `.svgz` files work too. An SVG document's natural size is its `width`
and `height` (or its view box) in CSS pixels, which are logical pixels. `@2x` names do not apply to SVG.

resvg implements SVG 1.1 and most of SVG 2 and CSS: gradients, masks, filters, embedded raster images. Scripts,
SMIL animation and external files other than embedded data are not supported.

`.Monochrome()` draws only the shape of the document, in the foreground colour inherited from the nodes around it, as
text is drawn. The colour changes with hover, pressed and disabled states and with the theme, without drawing the
document again. It works on raster images too.

**A file name never makes an SVG.** Fuju does not look at the extension or the content to decide what kind of image
a source is; `Image("logo.svg")` is a raster source, and the system's decoder refuses the file:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ImagesAndIcons/Vectors.cs#svg-wrong -->
```csharp
// Wrong: a file name does not make an SVG source. This is a raster source, and the decoder refuses the file.
public static Node NotAnSvg() => Image("logo.svg");
```
<!-- endsnippet -->

This is what keeps SVG out of applications that do not use it. If every image could be
an SVG, every application that shows a photograph would carry the SVG renderer.

### Text in SVG

Text in an SVG document (`<text>`) is drawn by resvg with the system's fonts (on the web, which gives a page none, with
the fonts the application bundles) and the fonts the application loaded ([Fonts of your own](text.md#fonts-of-your-own)),
which takes a text layout engine, paid only by applications that use SVG. Most icons and
illustrations contain no text. If yours do not, leave it out in the project file:

```xml
<PropertyGroup>
  <FujuSvgText>false</FujuSvgText>
</PropertyGroup>
```

Without it, `<text>` elements are not drawn; everything else is.

## Vector paths

A `VectorPath` is an immutable shape: lines and curves, filled with one colour. It is what icons are made of. Parse it
from SVG path data or build it in code:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ImagesAndIcons/Vectors.cs#vector-path -->
```csharp
// Path data as in SVG, designed in the default 16 by 16 box.
public static readonly VectorPath Check = VectorPath.Parse("M3 8.5l3 3 7-7");

// Built in code, in a 24 by 24 box, mirrored in right-to-left layouts because it points along the text.
public static readonly VectorPath Next = new PathBuilder()
    .MoveTo(9, 5).LineTo(16, 12).LineTo(9, 19).LineTo(7.5f, 17.5f).LineTo(13, 12).LineTo(7.5f, 6.5f).Close()
    .ToPath()
    .WithViewBox(new Rect(0, 0, 24, 24))
    .WithMirroredWhenRightToLeft();

public static Node Row2() => Row(Icon(Check), Icon(Next).Width(24).Height(24)).Gap(8);
```
<!-- endsnippet -->

- `VectorPath.Parse(data)` reads the path data of SVG 2 (the `d` attribute: `M`, `L`, `H`, `V`, `C`, `S`, `Q`, `T`,
  `A`, `Z`, absolute and relative). Invalid data throws `FormatException` with the position.
- `PathBuilder` has `MoveTo`, `LineTo`, `QuadTo`, `CubicTo`, `ArcTo` (SVG's arc), `AddArc` (by centre and angles),
  `AddCircle` and `Close`; `ToPath()` makes the path.
- The **view box** is the square the path was designed in. It is 16 by 16 units at the origin unless set with
  `WithViewBox(...)`, the size of Fluent's small icons. An icon scales its path's view box to fit its node.
- `WithFillRule(FillRule.EvenOdd)` changes how overlapping contours fill (`NonZero` by default, as in SVG).
- `WithMirroredWhenRightToLeft()` marks a path that points along the reading direction (an arrow to "next", a chevron
  that opens a submenu). An icon mirrors such a path in a right-to-left layout; every other path keeps its shape.
  The name and meaning are WinUI's `MirroredWhenRightToLeft`.

A path keeps the triangles it was last drawn with, so drawing it again at the same size costs nothing: build a path
once and keep it rather than building an equal one every time it paints. The paths the built-in controls draw are in
`Glyphs` (`Glyphs.Checkmark`, `Glyphs.ChevronEnd`, ...).

## Drawing on a canvas

`Canvas(c => ...)` is a node you paint yourself: a chart, a gauge, a shape no path describes. The callback draws
through a `CanvasContext` in the node's content box, in logical pixels from its top-left corner:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ImagesAndIcons/Canvas.cs#canvas -->
```csharp
public sealed partial class Sparkline : Component
{
    [State] public partial float[] Values { get; set; } = [3, 5, 4, 8, 6, 9];

    protected override Node Build() =>
        Canvas(Draw).Height(48).AlignSelf(Align.Stretch).AccessibleName("Sales this week");

    // Runs when the canvas paints, and again when Values or the theme changes.
    private void Draw(CanvasContext c)
    {
        float[] values = Values;
        float max = values.Max();
        Span<Point> points = stackalloc Point[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            float x = c.FromStart(c.Size.Width * i / (values.Length - 1)); // mirrored in right-to-left layout
            points[i] = new Point(x, c.Size.Height * (1 - values[i] / max));
        }

        c.DrawLine(new Point(0, c.Size.Height - 0.5f), new Point(c.Size.Width, c.Size.Height - 0.5f), c.Resolve(FluentColors.ControlStrokeColorDefault));
        c.StrokePolyline(points, c.Resolve(FluentColors.AccentFillColorDefault), width: 2);
        c.DrawText($"{values[^1]}", new Point(0, 0), c.Foreground, fontSize: 12);
    }
}
```
<!-- endsnippet -->

- **What it draws.** `FillRect`, `FillRoundedRect`, `DrawRect` (fill and border), `DrawLine`, `StrokePolyline`,
  `FillCircle`; any shape with `NewPath()` and `FillPath` or `StrokePath` (joins, caps and a `DashPattern`, as in SVG,
  and `nonScaling: true` for a width and dashes in logical pixels that stay so as the path is scaled or zoomed, as SVG's
  `vector-effect: non-scaling-stroke`); a `VectorPath`;
  one line of text with `DrawText` and `MeasureText`, in the font the node inherits, or with its baseline at a point
  with `DrawTextOnBaseline` (`MeasureTextLine` says how far down the box the baseline and the middle of the letters are:
  use them to put texts of different sizes on one line, or a label beside a tick); a `Bitmap` with `DrawImage`; and
  `PushClip`/`PopClip` (rectangles, rounded rectangles, `VectorPath`, `PathBuilder` or `IShape`) and
  `PushLayer`/`PopLayer` for clipping and group opacity. A layer pushed with a `BlendMode` (`PushLayer(bounds,
  BlendMode.Multiply)`; the sixteen modes of W3C Compositing and Blending, including `Hue`, `Color` and `Luminosity`,
  `PlusLighter`, which adds the colours as a vector animation's "add" does, and `HardMix`, which takes each channel to 0
  or 1 by whether the two colours add up to 1, as After Effects' "hard mix" does) is combined with what the canvas has already drawn behind it instead of covering it. Where a renderer cannot blend
  (WebGL 2), the layer is drawn as `BlendMode.Normal`. A layer pushed with a `LayerOperator` (`PushLayer(bounds,
  LayerOperator.SourceIn)`) replaces what the canvas drew behind it inside its bounds by a Porter-Duff operator or a
  luma matte of it, so that one drawing masks another (track mattes and combined masks); where a renderer cannot, it
  is a plain layer.
- **Brushes.** `DrawPath(path, origin, scale, brush)` and `FillRect(bounds, radii, brush)` paint with a `PaintBrush`:
  a solid colour, a linear, radial, focal radial or sweep gradient, part of a `Bitmap` (`PaintBrush.Image`) or a cell
  of one repeated both ways (`PaintBrush.Pattern(bitmap, cell, tiling)`, a sprite sheet's pattern), filling or
  `.Stroked(...)`, `.Dashed(...)` and `.NonScaling()`. A solid brush `.Blurred(sigma)` draws the shape as a soft Gaussian copy of itself,
  in its colour: a glow, or a blurred halo under text.
- **Recordings.** A `PaintRecording` keeps what its callback draws and `c.DrawRecording(recording, transform)` draws it
  again under any transform without running the callback: a map's tiles or an animation's layers, built once and
  panned, zoomed and turned every frame. It is drawn again from its callback only when it is zoomed past the scale it
  was drawn at (once per doubling) or after `recording.Invalidate()`.
- **Theme tokens are resolved when it paints.** `c.Resolve(FluentColors.X)` reads the theme in effect at the node,
  `c.Foreground` the colour text there would have, `c.Theme` everything else. Switching between light, dark and high
  contrast, or a `.Theme(...)` above the canvas, repaints it in the new colours without rebuilding anything.
- **When it runs.** Not every frame: what it drew is recorded and replayed. It runs again when state it read changes
  (its reads are tracked like a binding's), when the node is laid out again, when the theme or the inherited colour
  changes, and when you call `Invalidate()` on the node for data that is not state. So the callback must only read
  state, never write it, and draw the same thing for the same state.
- **Right to left.** Coordinates are physical: x grows to the right in either direction. Place x with
  `c.FromStart(distance)` for a drawing that mirrors with the layout, as the sparkline above does; text is shaped in
  the node's direction either way.
- **Size.** A canvas has no size of its own: size it with `.Width`, `.Height` or `.Grow`, or let a stretching
  container do it. Decoration (`.Background`, `.Border`, `.CornerRadius`) is drawn under the callback's drawing;
  `.Clip()` keeps the drawing inside the node, and `.Clip(shape)` (with `Shapes.Circle`, `Shapes.Capsule`,
  `Shapes.Path`, `Shapes.FittedPath`, `Shapes.Custom` or a `VectorPath`) clips background, border, content,
  descendants and hit testing to a shape while leaving outer shadows and focus rings unclipped.
- **Cost.** A replayed frame costs what any node's does and allocates nothing; a run that draws the same shapes again
  reuses the canvas's path builders and its shaped text, and allocates nothing once warm. Paths and strokes are turned
  into triangles on the CPU at the device scale and filled by the GPU with four samples per pixel, as icons are.
- **Accessibility.** A canvas is not an element of its own: name it (`.AccessibleName(...)`) or describe it with
  `.Semantics(...)` ([Accessibility](accessibility.md#a-behaviour-of-your-own)).

## Icons

`Icon(path)` creates an `IconNode` that fills a path with one colour. It is 16 by 16 logical pixels unless sized, and
its path is drawn where the node falls, at a fraction of a device pixel if that is where it is.

The colour is the node's own if `.Color(...)` sets one; otherwise the foreground inherited from the nearest node
that sets one (`.Foreground(...)` or a state style), as text takes it; otherwise the theme's primary text colour. So
an icon inside a button changes with the button's hover, pressed and disabled states, and with the theme:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ImagesAndIcons/Vectors.cs#foreground -->
```csharp
// The icon takes the colour of the text around it, and changes with it.
public static Node Warning() =>
    Row(Icon(FluentIcons.Warning16Filled), Text("Disk almost full"))
        .Gap(4)
        .Foreground(FluentColors.SystemFillColorCaution);
```
<!-- endsnippet -->

`Icon(() => ...)` takes a tracked function, for an icon that changes with state (a chevron that turns when an
expander opens). `Icon(slot)` shows whatever a control was given as its icon, a path, an image or any content: see
[Labels, content and icons](controls/README.md#labels-content-and-icons).

An icon is decoration to assistive technologies unless you name it: see [Accessibility](accessibility.md#images-and-icons).

## The Fluent icon set

Fuju does not draw its own icons. The package `Fuju.Icons.Fluent` holds Microsoft's Fluent UI System Icons, the
official open set (release 1.1.347, MIT licence), as vector paths: every monochrome and colour icon in every size and style,
21,847 of them, in one class, `FluentIcons`.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ImagesAndIcons/Vectors.cs#fluent -->
```csharp
public static Node Toolbar() =>
    Row(
        Icon(FluentIcons.Add20Regular).Width(20).Height(20),
        Icon(FluentIcons.Delete20Regular).Width(20).Height(20).Color(FluentColors.TextFillColorSecondary)
    ).Gap(8);
```
<!-- endsnippet -->

- **Names** are those of the official `@fluentui/react-icons` package: the icon's name, its size and its style
  (`Add20Regular` is `ic_fluent_add_20_regular`; `AddCircle20Color` is `ic_fluent_add_circle_20_color`). Styles are
  Regular, Filled, Light (at 32 px), and Color. Localised drawings have the locale after an underscore
  (`TextBold16Regular_ko`).
- **Sizes**: each size is drawn separately by the designers on its own view box, so an icon is sharpest at its size
  or a multiple of it. Size the node to match (`Width(20).Height(20)` for a 20 px icon).
- **Direction**: icons that the set's own metadata marks to mirror have `MirroredWhenRightToLeft` set. Left and right
  arrows and chevrons are not marked (they mean left and right); use `.WithMirroredWhenRightToLeft()` on one that
  means "back" or "forward".
- **Colour and multi-colour**: monochrome icons take the inherited foreground (or `.Color`), while `Color` style
  icons and multi-colour badges (pride flags) carry their own embedded solid and gradient paints (`VectorPath.IsColor`)
  and render natively through the core rasteriser without `resvg`.

**An application carries only the icons it uses.** Each icon is its own small piece of data that Native AOT keeps only
if the application reads it. The package itself is large to download, not to ship.

### Icons by name: the catalogue

An application that chooses icons at run time, an icon picker, icons named in data or in settings, looks them up in
`FluentIconCatalog`: every icon of the set by its property's name, in ordinal order (`Count`, `NameAt(index)`,
`Get(index)`), and found by name (`IndexOf`, `TryGet`, `Get(name)`):

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ImagesAndIcons/Vectors.cs#catalogue -->
```csharp
// An icon named in data, as a setting stores it; a question mark if the name is not in the set.
public static Node SavedIcon(string name) =>
    Icon(FluentIconCatalog.TryGet(name, out VectorPath? icon) ? icon : FluentIcons.Question20Regular)
        .Width(20).Height(20);

// The names of every icon of a size and style, for a picker.
public static List<string> Regular20()
{
    var names = new List<string>();
    for (int i = 0; i < FluentIconCatalog.Count; i++)
    {
        string name = FluentIconCatalog.NameAt(i);
        if (name.EndsWith("20Regular", StringComparison.Ordinal))
            names.Add(name);
    }

    return names;
}
```
<!-- endsnippet -->

The catalogue is opt-in: nothing else in the package refers to it, so an application that names its icons
(`FluentIcons.Add20Regular`) keeps none of it. One that uses it keeps every icon of the set. A name's string is made
the first time it is read, and an icon's path is decoded the first time it is drawn and then kept; the path equals the
property's but is not the same object.

Next: [Accessibility](accessibility.md), [Animation](animation.md), [Publishing and size](publishing.md).
