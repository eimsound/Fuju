# `Fuju.Testing`

Generated from Fuju.Testing by `tools/docs/ApiReference.cs`; do not edit. [All namespaces](README.md)

| Type | Summary |
|---|---|
| [`AllocationMeasurement`](#allocationmeasurement) | The bytes measured steps allocated on their thread; see `Allocations.Measure`. |
| [`Allocations`](#allocations) | Measures the managed bytes code allocates on the calling thread, for a test that checks that a steady frame, an event or a call allocates nothing once warm: `Allocations.AssertNone(16, i => ui.AdvanceTime(frame))`. |
| [`Announcement`](#announcement) | A message the application announced to assistive technologies, and how urgently. |
| [`Expectation`](#expectation) | What a test expects of one node: the node with a test identifier (`UITest.Expect`), a node found (`UITest.Expect`) or the text node with a text (`UITest.ExpectText`), in the whole window or within a container (`ui.Within("card").ExpectText("Draft").IsVisible()`): `ui.Expect("welcome").HasText("Welcome, Ada")`, `ui.Expect("agree").IsChecked()`, `ui.Expect("error").IsAbsent()`, `ui.ExpectText("No results").IsAbsent()`. Each member checks once, now, and throws a `Testing.UITestException` that says what was expected, what the node has instead, where the node is and what the window holds. Members return the expectation, so several chain: `ui.Expect("sign-in").IsVisible().IsEnabled().HasText("Sign in")`. |
| [`Image`](#image) | Pixels captured from a renderer or read from a file: RGBA, 8 bits per channel, rows top to bottom, with premultiplied alpha, as `IRenderer.RenderToPixels` returns them. |
| [`ImageComparison`](#imagecomparison) | Compares images pixel by pixel with a tolerance per channel, and against reference images stored as PNG files. |
| [`ImageDifference`](#imagedifference) | The result of comparing two images. |
| [`KeyCodes`](#keycodes) | The physical keys that give logical keys on a US keyboard layout, for simulated key events. |
| [`ManualTimeProvider`](#manualtimeprovider) | A clock that moves only when a test says so: pass it wherever the code under test takes a `System.TimeProvider` (`Resource.Create(..., timeProvider: ui.Time)`, `Task.Delay(delay, time)`). Timers fire synchronously inside `ManualTimeProvider.Advance`, on the calling thread, in order of their due times. |
| [`NodeQuery`](#nodequery) | Finds nodes inside one part of a window: the subtree of a container, from `UITest.Within` or `UITest.Within`. It has the finding methods of `Testing.UITest`, which search the whole window, limited to that subtree, so a test can name a node by what is unique in its part of the window: `ui.Within("card").FindByText("Delete")`, `ui.Within("message:25").FindByRole(SemanticRole.Button, "Delete")`, `ui.Within("card").ExpectText("Draft").IsVisible()`. A test identifier is on one node in the window (`UITest.Audit`), so what is repeated in every container is found within it by role, label or text. |
| [`Pixel`](#pixel) | One premultiplied RGBA pixel. |
| [`Png`](#png) | Reads and writes PNG files with the base class library's `Compression.ZLibStream`, for reference images. |
| [`RecordingPaintSink`](#recordingpaintsink) | A paint sink that keeps what each node painted, for tests of a window that paints into a sink. |
| [`SoftwareRenderer`](#softwarerenderer) | A renderer that draws on the CPU: the reference port of the Metal renderer's shaders (`shaders/metal/Fuju.metal`) and pass structure, for tests that must run anywhere, without a GPU. |
| [`SoftwareSurface`](#softwaresurface) | Pixels in native memory that a test window imports as an external texture (`ExternalTextureKind.SoftwarePixels`), as a camera or a decoder shares a GPU surface with a window: written in place, and read where they are when the window is captured. What a component that draws external textures tests its pixels and its steady frames with. |
| [`TestAccessibility`](#testaccessibility) | The test platform's accessibility: what a platform adapter would be, without a system behind it. It remembers the window's semantic tree and counts the changes the core reports, so that tests can see that changes are sent. |
| [`TestClipboard`](#testclipboard) | A clipboard that holds a string, a PNG image, files, or the other formats of the content last put on it, in memory. |
| [`TestDragData`](#testdragdata) | Drag data for `TestWindow.DragEnter`: formats and values a test sets, as another application offers them, or a drag this process started (`TestDragData.LocalSource`), which the core reads directly. |
| [`TestFile`](#testfile) | A file held in memory, for tests: what a picker or a drop gives without touching the disk. Its content is what was last written to it. |
| [`TestFilePicker`](#testfilepicker) | A file picker of a `Testing.TestWindow`: "up" until the test chooses for the user, or its token closes it. |
| [`TestFolder`](#testfolder) | A folder held in memory, for tests, with the items a test puts in it and the files the application creates. |
| [`TestNativeTextField`](#testnativetextfield) | A platform text field without a system control (`Platform.IPlatformNativeTextField`), created by a test window when `TestOptions.NativeTextFields` is on: it records what the core sets on it and reports simulated typing, selection, focus and composition to the core. |
| [`TestOptions`](#testoptions) | How a `Testing.UITest` or `Testing.TestPlatform` sets up its platform and windows. |
| [`TestPlatform`](#testplatform) | A platform without an operating system: windows are `Testing.TestWindow`s that a test drives, posted work waits in a queue until the test runs it, and the clipboard and the system appearance are values the test sets. |
| [`TestPopup`](#testpopup) | A popup of the test platform, placed by `Platform.PopupPositioner` on the screens of `TestPlatform.Screens` the way a platform with screen coordinates places one. |
| [`TestRenderer`](#testrenderer) | The renderer of a `Testing.TestWindow`: it records what the core asks of it (the last scene, the clear colour, counts, every texture's contents) and draws only when a test captures the window. |
| [`TestScreen`](#testscreen) | A screen of the test platform, in screen units: device pixels, as on Windows. |
| [`TestTextSystem`](#testtextsystem) | A text system with fixed metrics and no fonts, the same on every machine: every UTF-16 code unit is one glyph whose index is the code unit, advancing by half the font size (a font with id 3, "wide", advances by the whole size); the ascent is 0.8 and the descent 0.2 of the size. A glyph rasterises to a fully covered box as wide as its advance and as tall as the ascent, in device pixels; a space has no ink. A right-to-left run's glyphs are laid out from its end, so that the visual order is reversed, as a real shaper does. |
| [`TestWindow`](#testwindow) | A window of a `Testing.TestPlatform`: it records what the core asks for (frames, the cursor, the text input state) and delivers the platform's events when the test calls its methods. Like a real platform window it sizes its renderer's surface itself, before it reports a resize. |
| [`TextureContents`](#texturecontents) | A texture's size, format and contents: rows top to bottom, tightly packed. |
| [`UITest`](#uitest) | One window of a Fuju application under test, on a `Testing.TestPlatform`: no operating system window opens. Mount a component (`UITest.Mount`), a window description (`UITest.Mount`) or run a whole application (`UITest.Run`); then act as a user would (`UITest.Click`, `UITest.Type`, `UITest.Press`), say what the window should then show (`UITest.Expect`), control time and asynchronous work, change the environment, and capture what is drawn. |
| [`UITestException`](#uitestexception) | A failed expectation of Fuju.Testing: a node that was not found, a click on a node that something else covers, a capture that differs from its reference image, work that never finished. Test frameworks report it as a failed test like any other exception. |

## AllocationMeasurement

`sealed class AllocationMeasurement`

The bytes measured steps allocated on their thread; see `Allocations.Measure`.

**Constructors**

None that is public or protected.

**Properties**

- `ReadOnlySpan<long> BytesPerStep { get; }`: The bytes each measured step allocated, by the step's index.
- `bool Interrupted { get; }`: Whether a garbage collection may have run during the measured steps, so that `AllocationMeasurement.Bytes` may include bytes nothing allocated: the steps or other threads allocated more than 64 MB.
- `int Steps { get; }`: The number of steps measured.
- `long Bytes { get; }`: The bytes all measured steps allocated.
- `long RuntimeBytes { get; }`: The bytes the Native AOT runtime allocated in measured steps to resolve interface calls whose targets it no longer had, which are not in `AllocationMeasurement.Bytes`; see the remarks on `Testing.Allocations`.
- `long WarmUpBytes { get; }`: The bytes the warm-up allocated: what the first calls cost, buffers grown and caches filled.

**Methods**

- `override string ToString()`: The bytes and each step that allocated: "48 bytes in 2 of 16 steps (step 3: 24, step 11: 24)".


## Allocations

`static class Allocations`

Measures the managed bytes code allocates on the calling thread, for a test that checks that a steady frame, an event or a call allocates nothing once warm: `Allocations.AssertNone(16, i => ui.AdvanceTime(frame))`.

**Methods**

- `static AllocationMeasurement Measure(int steps, Action<int> step)`: Warms up and measures the bytes the steps allocate on the calling thread.
- `static void AssertNone(int steps, Action<int> step, string? what = null)`: Warms up, measures, and throws if a measured step allocated anything.


## Announcement

`readonly struct Announcement : IEquatable<Announcement>`

A message the application announced to assistive technologies, and how urgently.

**Constructors**

- `Announcement(string message, LiveRegion urgency)`: An announcement of `message` with `urgency`.

**Properties**

- `LiveRegion Urgency { get; }`: `LiveRegion.Polite` (when the user is idle) or `LiveRegion.Assertive` (at once).
- `string Message { get; }`: What a screen reader says.

**Methods**

- `bool Equals(Announcement other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `override string ToString()`: The message and its urgency, for a test's failure message: `"Zoom 5" (Polite)`.

**Operators**

- `static bool operator !=(Announcement left, Announcement right)`: Whether two announcements differ.
- `static bool operator ==(Announcement left, Announcement right)`: Whether two announcements say the same with the same urgency.


## Expectation

`sealed class Expectation`

What a test expects of one node: the node with a test identifier (`UITest.Expect`), a node found (`UITest.Expect`) or the text node with a text (`UITest.ExpectText`), in the whole window or within a container (`ui.Within("card").ExpectText("Draft").IsVisible()`): `ui.Expect("welcome").HasText("Welcome, Ada")`, `ui.Expect("agree").IsChecked()`, `ui.Expect("error").IsAbsent()`, `ui.ExpectText("No results").IsAbsent()`. Each member checks once, now, and throws a `Testing.UITestException` that says what was expected, what the node has instead, where the node is and what the window holds. Members return the expectation, so several chain: `ui.Expect("sign-in").IsVisible().IsEnabled().HasText("Sign in")`.

**Constructors**

None that is public or protected.

**Methods**

- `Expectation ContainsText(string text)`: The text a user reads in the node (as `Expectation.HasText` reads it) contains `text`.
- `Expectation Exists()`: The node is in the window: its tree, an overlay or an open popup.
- `Expectation HasAnnotation(TextAnnotationKind kind, string text, string? note = null)`: The text the node exposes (a text box's, an editor's `Accessibility.SemanticText`) has an annotation of `kind` on exactly `text`, in its exposed lines: a spelling error, a search match, a diagnostic.
- `Expectation HasBackground(Color color)`: The node's background (`Node.ResolvedColors`) is a colour.
- `Expectation HasBackground(ColorToken token)`: The node's background (`Node.ResolvedColors`) is a theme token's colour in the theme of the window (or popup) the node is in, `UITest.Theme` for the window's own tree; a subtree's `.Theme(...)` is not applied to the token, so check such a subtree with `Expectation.HasBackground`. The colour is the one the node settles on: let a transition run first (`UITest.RunAnimations`).
- `Expectation HasBorder(Color color)`: The main colour of the node's border (`Stroke.Main`) is a colour.
- `Expectation HasBorder(ColorToken token)`: The main colour of the node's border (`Stroke.Main`) is a theme token's colour in the theme of the window (or popup) the node is in, as `Expectation.HasBackground` resolves it.
- `Expectation HasForeground(Color color)`: The colour of the node's text and icons, its own or inherited, is a colour.
- `Expectation HasForeground(ColorToken token)`: The colour of the node's text and icons, its own or inherited, is a theme token's colour in the theme of the window (or popup) the node is in, as `Expectation.HasBackground` resolves it.
- `Expectation HasName(string name)`: The name a screen reader says for the node is `name`: its own, or its label's.
- `Expectation HasNoAnnotation(TextAnnotationKind kind)`: The text the node exposes has no annotation of `kind` in its exposed lines.
- `Expectation HasSelected(string option)`: The one item chosen in the control is the one named `option`: the radio button of a group, the segment of a segmented control, the tab of a tab view or selector bar, the item of a list. It reads whichever of "on" and "selected" the control's items report.
- `Expectation HasText(string text)`: The text a user reads in the node is exactly `text`: a text node's content, a text field's text, and for any other node the content of the text nodes inside it, in tree order, joined by a space.
- `Expectation HasValue(double value, double tolerance = 0)`: The control's number, as it tells assistive technology, is `value`, give or take `tolerance`: a slider's, a number box's, a progress bar's.
- `Expectation HasValue(string value)`: The control's value, as it tells assistive technology, is `value`: a text field's text, a combo box's chosen item, a date or time picker's date or time as it shows it.
- `Expectation IsAbsent()`: The node is not in the window: no node has the test identifier (`ui.Expect("error").IsAbsent()`), no text node has the text (`ui.ExpectText("No results").IsAbsent()`), or the node found is no longer there. A node that is still in the window but not shown is `Expectation.IsHidden`. A node that is leaving (`Node.IsExiting`) is still there: run its exit to the end first (`UITest.RunAnimations`).
- `Expectation IsChecked()`: The control is on: a checked check box, a switch that is on, a pressed toggle button, a chosen radio button.
- `Expectation IsCollapsed()`: The control is collapsed.
- `Expectation IsDisabled()`: The node or a node around it is disabled.
- `Expectation IsEnabled()`: The node and every node around it is enabled.
- `Expectation IsExpanded()`: The control is expanded: an expander, a tree item, a combo box whose list is open.
- `Expectation IsFocused()`: The node, or a node inside it, has keyboard focus. A control made of several nodes (a toggle switch, a number box) keeps focus on a part of itself, so the test names the control and not the part.
- `Expectation IsHidden()`: The node is in the window and not shown: it or a node around it is not visible, or it has no size.
- `Expectation IsIndeterminate()`: The control is neither on nor off: a three-state check box in its third state.
- `Expectation IsInvalid()`: The control tells assistive technology its value is not valid (`Invalid` in its semantics).
- `Expectation IsNotFocused()`: Neither the node nor a node inside it has keyboard focus.
- `Expectation IsNotSelected()`: The item is not selected.
- `Expectation IsSelected()`: The item is the selected one of its set: a tab, a list item, a tree item, an option.
- `Expectation IsUnchecked()`: The control is off.
- `Expectation IsValid()`: The control does not tell assistive technology its value is not valid.
- `Expectation IsVisible()`: The node is in the window and shown: it and every node around it is visible, and it has a size.


## Image

`sealed class Image`

Pixels captured from a renderer or read from a file: RGBA, 8 bits per channel, rows top to bottom, with premultiplied alpha, as `IRenderer.RenderToPixels` returns them.

**Constructors**

- `Image(int width, int height, byte[] premultipliedRgba)`: Wraps pixels without copying them.

**Properties**

- `Pixel this[int x, int y] { get; }`: The pixel at a position, premultiplied.
- `byte[] Bytes { get; }`: The pixels: rows top to bottom, red, green, blue, alpha, premultiplied.
- `int Height { get; }`: The height in pixels.
- `int Width { get; }`: The width in pixels.

**Methods**

- `Image Crop(int x, int y, int width, int height)`: A copy of a rectangle of the image.
- `static Image Load(string path)`: Reads a PNG file (8-bit greyscale, grey with alpha, RGB or RGBA; see `Testing.Png`), premultiplying its alpha.
- `void Save(string path)`: Writes the image as a PNG file with straight alpha, creating the directory if needed.


## ImageComparison

`static class ImageComparison`

Compares images pixel by pixel with a tolerance per channel, and against reference images stored as PNG files.

**Fields**

- `const string OutputVariable = "FUJU_TEST_OUTPUT"`: The environment variable naming the directory failed comparisons write their images to.
- `const string UpdateVariable = "FUJU_UPDATE_REFERENCES"`: The environment variable that makes reference comparisons write the references instead.

**Methods**

- `static ImageDifference Compare(Image expected, Image actual, int tolerance = 1)`: Compares two images.
- `static void AssertMatches(Image expected, Image actual, int tolerance = 1, int allowedPixels = 0)`: Fails unless two images are equal within a tolerance.
- `static void AssertMatchesReference(Image actual, string referencePath, int tolerance = 1, int allowedPixels = 0)`: Fails unless an image matches a reference PNG file within a tolerance; see the remarks on `Testing.ImageComparison`.


## ImageDifference

`sealed class ImageDifference`

The result of comparing two images.

**Constructors**

None that is public or protected.

**Properties**

- `Image Actual { get; }`: The actual image.
- `Image Expected { get; }`: The expected image.
- `bool SizeMatches { get; }`: Whether the images have the same size; nothing else is compared otherwise.
- `int DifferentPixels { get; }`: The number of pixels with a channel that differs by more than the tolerance.
- `int FirstDifferenceX { get; }`: The column of the first pixel (in row order) that differs by more than the tolerance; -1 if none.
- `int FirstDifferenceY { get; }`: The row of that pixel; -1 if none.
- `int MaxDifference { get; }`: The largest difference of any channel of any pixel.
- `int Tolerance { get; }`: The tolerance compared with.

**Methods**

- `Image CreateDifferenceImage()`: An image of the differences: pixels within the tolerance are the expected image, faded; pixels beyond it are red, brighter the larger the difference.
- `bool IsWithin(int allowedPixels = 0)`: Whether the images match: same size, and at most `allowedPixels` pixels beyond the tolerance.
- `string Describe()`: A sentence describing the difference, for failure messages.


## KeyCodes

`static class KeyCodes`

The physical keys that give logical keys on a US keyboard layout, for simulated key events.

**Methods**

- `static KeyCode Of(Key key)`: The physical key that produces a logical key on a US layout: letters, digits, punctuation, and the named keys (editing, navigation, modifiers, F1 to F12). `KeyCode.Unidentified` for any other.


## ManualTimeProvider

`sealed class ManualTimeProvider : TimeProvider`

A clock that moves only when a test says so: pass it wherever the code under test takes a `System.TimeProvider` (`Resource.Create(..., timeProvider: ui.Time)`, `Task.Delay(delay, time)`). Timers fire synchronously inside `ManualTimeProvider.Advance`, on the calling thread, in order of their due times.

**Constructors**

- `ManualTimeProvider(DateTimeOffset? start = null)`: Creates a clock that starts at 2026-01-01 00:00 UTC, or at a given time.

**Properties**

- `TimeSpan Elapsed { get; }`: The time elapsed since the clock was created.
- `int ActiveTimers { get; }`: The number of timers that are scheduled to fire.
- `int TimersCreated { get; }`: The number of timers created so far.
- `override long TimestampFrequency { get; }`: (Inherited documentation.)

**Methods**

- `override DateTimeOffset GetUtcNow()`: (Inherited documentation.)
- `override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)`: (Inherited documentation.)
- `override long GetTimestamp()`: (Inherited documentation.)
- `void Advance(TimeSpan by)`: Moves the clock forward, firing every timer that falls due on the way, in order.


## NodeQuery

`sealed class NodeQuery`

Finds nodes inside one part of a window: the subtree of a container, from `UITest.Within` or `UITest.Within`. It has the finding methods of `Testing.UITest`, which search the whole window, limited to that subtree, so a test can name a node by what is unique in its part of the window: `ui.Within("card").FindByText("Delete")`, `ui.Within("message:25").FindByRole(SemanticRole.Button, "Delete")`, `ui.Within("card").ExpectText("Draft").IsVisible()`. A test identifier is on one node in the window (`UITest.Audit`), so what is repeated in every container is found within it by role, label or text.

**Constructors**

None that is public or protected.

**Properties**

- `Node? Container { get; }`: The container searched, or `null` for the whole window (its tree, overlays and popups).

**Methods**

- `Expectation Expect(string testId)`: What the test expects of the node in the subtree with a test identifier, as `UITest.Expect` does for the whole window, and expecting it to be inside the container: `ui.Within("dialog").Expect("confirm").IsEnabled()`. The node is found in the subtree each time a member of the `Testing.Expectation` is called.
- `Expectation ExpectText(string text)`: What the test expects of the one text node in the subtree whose content is exactly `text`, as `UITest.ExpectText` does for the whole window: `ui.Within("card").ExpectText("Draft").IsVisible()`. The node is found in the subtree each time a member of the `Testing.Expectation` is called.
- `List<Node> FindAll(Func<Node, bool> predicate)`: Every node in the subtree that satisfies a predicate, in tree order (depth first, parents before children).
- `List<Node> FindAllByRole(SemanticRole role)`: The nodes of every accessible element in the subtree with a role, in tree order.
- `List<T> FindAll<T>() where T : Node`: Every node of a type in the subtree, in tree order.
- `List<TextNode> FindAllContainingText(string text)`: Every text node in the subtree whose content contains `text`, in tree order.
- `Node Find(Func<Node, bool> predicate, string? description = null)`: The one node in the subtree that satisfies a predicate.
- `Node FindByLabel(string label)`: The node of the one control in the subtree a screen reader names `label`, as `UITest.FindByLabel` finds it in the whole window.
- `Node FindByRole(SemanticRole role, string? name = null)`: The node of the one accessible element in the subtree with a role and, if given, a name, as `UITest.FindByRole` finds it in the whole window.
- `Node FindByTestId(string id)`: The one node in the subtree with a test identifier (the `TestId` modifier).
- `Node? TryFind(Func<Node, bool> predicate)`: The node in the subtree that satisfies a predicate, or `null`.
- `NodeQuery Within(Node container)`: A query limited to a node's subtree, inside this one.
- `NodeQuery Within(string testId)`: A query limited to the subtree of the one node in this one with a test identifier.
- `T Find<T>() where T : Node`: The one node of a type in the subtree.
- `T Find<T>(Func<T, bool> predicate) where T : Node`: The one node of a type in the subtree that satisfies a predicate.
- `T FindByTestId<T>(string id) where T : Node`: The one node of a type in the subtree with a test identifier. Fails when other nodes carry the identifier too, even of other types: the identifier is meant to be unique, and picking the one of the right type would hide the clash.
- `TextNode FindByText(string text)`: The one text node in the subtree whose content is exactly `text`.


## Pixel

`readonly struct Pixel : IEquatable<Pixel>`

One premultiplied RGBA pixel.

**Constructors**

- `Pixel(byte R, byte G, byte B, byte A)`: Creates a pixel from premultiplied channels.

**Properties**

- `byte A { get; init; }`: Alpha.
- `byte B { get; init; }`: Blue, premultiplied.
- `byte G { get; init; }`: Green, premultiplied.
- `byte R { get; init; }`: Red, premultiplied.

**Methods**

- `bool Equals(Pixel other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `override string ToString()`: The channels as `(r, g, b, a)`, for assertion messages.
- `static Pixel Of(Color color)`: The pixel an opaque colour is drawn as.
- `static int Distance(Pixel a, Pixel b)`: The largest difference between corresponding channels of two pixels.

**Operators**

- `static bool operator !=(Pixel left, Pixel right)`: Whether two pixels differ.
- `static bool operator ==(Pixel left, Pixel right)`: Whether two pixels are equal.


## Png

`static class Png`

Reads and writes PNG files with the base class library's `Compression.ZLibStream`, for reference images.

**Methods**

- `static Image Decode(ReadOnlySpan<byte> file)`: Decodes a PNG file into a premultiplied image, checking every chunk's CRC.
- `static byte[] Encode(Image image)`: Encodes an image as a PNG file with straight alpha.
- `static uint Crc(ReadOnlySpan<byte> bytes)`: The CRC-32 of ISO 3309 that PNG uses (reflected polynomial 0xEDB88320).


## RecordingPaintSink

`sealed class RecordingPaintSink : IPaintSink`

A paint sink that keeps what each node painted, for tests of a window that paints into a sink.

**Constructors**

- `RecordingPaintSink()`

**Properties**

- `PaintFrame LastFrame { get; }`: Metadata of the latest frame.
- `int FrameCount { get; }`: How many frames have ended on this sink.
- `int FullFrameCount { get; }`: How many frames began with `PaintFrame.IsFull` equal to `true`.
- `int MaxImageSize { get; set; }`: The largest image dimension reported to callers (`IPaintSink.MaxImageSize`); defaults to 8192.
- `int PaintedNodeCount { get; }`: How many `RecordingPaintSink.BeginNode` calls ran in the latest frame.
- `int RefreshedImageCount { get; }`: How many images held from earlier frames the latest frame found with new pixels (a changed `Bitmap.Version`), which a sink shows again without the node that drew them being sent.
- `int RetainedNodeCount { get; }`: How many `RecordingPaintSink.RetainNode` calls kept an existing node in the latest frame.

**Methods**

- `IReadOnlyList<string> TextOf(Node node)`: Returns the `PaintGlyphRun.Text` strings of each glyph run painted directly by `node`.
- `bool ContentChanged(Node node)`: The `contentChanged` the node was last begun with (`IPaintSink.BeginNode`): `false` if it was last painted only because something inside it changed.
- `bool Holds(Node node)`: Whether the sink currently holds retained content for `node`.
- `bool RetainNode(Node node, Point origin)`: (Inherited documentation.)
- `string Describe()`: Returns a canonical indented text dump of all held nodes and commands in paint order.
- `string Describe(Node node)`: Returns a canonical indented text dump of `node` and its held subtree.
- `void BeginFrame(in PaintFrame frame)`: (Inherited documentation.)
- `void BeginNode(Node node, Point origin, Size size, bool contentChanged)`: (Inherited documentation.)
- `void DrawGlyphs(in PaintGlyphRun run)`: (Inherited documentation.)
- `void DrawImage(Bitmap bitmap, Rect source, Rect bounds, CornerRadii cornerRadii, Color tint, bool nearest)`: (Inherited documentation.)
- `void DrawPath(in PaintPath path, in PaintBrush brush)`: (Inherited documentation.)
- `void DrawShadow(Rect bounds, CornerRadii cornerRadii, in BoxShadow shadow)`: (Inherited documentation.)
- `void DrawUnderline(Rect bounds, Color color, bool wavy)`: (Inherited documentation.)
- `void EndFrame()`: (Inherited documentation.)
- `void EndNode()`: (Inherited documentation.)
- `void FillQuad(Rect bounds, Color background, Color borderColor, Edges borderWidths, CornerRadii cornerRadii)`: (Inherited documentation.)
- `void PlaceTextField(IPlatformNativeTextField field, Rect bounds)`: (Inherited documentation.)
- `void PopClip()`: (Inherited documentation.)
- `void PopLayer()`: (Inherited documentation.)
- `void PopTransform()`: (Inherited documentation.)
- `void PushClip(Rect bounds, CornerRadii cornerRadii)`: (Inherited documentation.)
- `void PushClip(in PaintPath path)`: (Inherited documentation.)
- `void PushLayer(in PaintLayer layer)`: (Inherited documentation.)
- `void PushTransform(in PaintTransform transform)`: (Inherited documentation.)


## SoftwareRenderer

`sealed class SoftwareRenderer : IRenderer, IDisposable`

A renderer that draws on the CPU: the reference port of the Metal renderer's shaders (`shaders/metal/Fuju.metal`) and pass structure, for tests that must run anywhere, without a GPU.

**Constructors**

- `SoftwareRenderer(int maxTextureSize = 8192)`: Creates a renderer.

**Properties**

- `NativeGraphicsDevice NativeDevice { get; }`: (Inherited documentation.)
- `PixelSize Size { get; }`: The surface size last passed to `SoftwareRenderer.Resize`, in device pixels.
- `bool HasFrame { get; }`: Whether `SoftwareRenderer.Render` has drawn a frame that `SoftwareRenderer.CaptureFrame` can return.
- `bool SupportsVideoTextures { get; }`: (Inherited documentation.)
- `int BufferCount { get; set; }`: How many buffers frames are drawn into, in turn, by `SoftwareRenderer.Render`, as a swap chain whose buffers keep their contents: one (the default) keeps the last frame; with more, each frame is drawn over the one that buffer held, frames ago. Setting it forgets every buffer.
- `int MaxTextureSize { get; }`: (Inherited documentation.)
- `int OffscreenRenderCount { get; }`: The number of scenes drawn by `SoftwareRenderer.RenderToPixels`.
- `int PartialRenderCount { get; }`: The number of scenes drawn only where they differ from what the buffer drawn into held.
- `int RenderCount { get; }`: The number of scenes drawn by either overload of `SoftwareRenderer.Render`, partly or wholly.
- `int ResizeCount { get; }`: The number of calls of `SoftwareRenderer.Resize` that changed the size.
- `int TextureCount { get; }`: The number of textures that exist: created and not yet destroyed.

**Methods**

- `Image CaptureFrame()`: A copy of the surface as the last render left it: premultiplied RGBA.
- `TextureId CreateTexture(PixelSize size, TextureFormat format)`: (Inherited documentation.)
- `TextureId CreateVideoTexture(PixelSize size, VideoPixelFormat format)`: (Inherited documentation.)
- `TextureId ImportExternalTexture(in ExternalTextureDescriptor descriptor)`: (Inherited documentation.)
- `bool SupportsEffect(EffectShader shader)`: (Inherited documentation.)
- `bool SupportsExternalTexture(ExternalTextureKind kind)`: (Inherited documentation.)
- `void CopyFrame(Span<byte> rgba)`: Copies the surface as the last render left it into a buffer, without allocating.
- `void DestroyTexture(TextureId texture)`: (Inherited documentation.)
- `void Dispose()`: Releases the renderer's memory. Further calls throw.
- `void Render(Scene scene, Color clear)`: (Inherited documentation.)
- `void Render(Scene scene, Color clear, FrameDamage damage)`: (Inherited documentation.)
- `void RenderToPixels(Scene scene, PixelSize size, Color clear, Span<byte> rgba)`: (Inherited documentation.)
- `void ReplaceExternalTexture(TextureId texture, in ExternalTextureDescriptor descriptor)`: (Inherited documentation.)
- `void Resize(PixelSize size)`: (Inherited documentation.)
- `void UpdateTexture(TextureId texture, int x, int y, int width, int height, ReadOnlySpan<byte> pixels)`: (Inherited documentation.)
- `void UpdateVideoTexture(TextureId texture, ReadOnlySpan<byte> luma, int lumaStride, ReadOnlySpan<byte> chroma, int chromaStride, VideoColorimetry colorimetry)`: (Inherited documentation.)
- `void UpdateVideoTexture(TextureId texture, ReadOnlySpan<byte> packed, int stride, VideoColorimetry colorimetry)`: (Inherited documentation.)


## SoftwareSurface

`sealed class SoftwareSurface : IDisposable`

Pixels in native memory that a test window imports as an external texture (`ExternalTextureKind.SoftwarePixels`), as a camera or a decoder shares a GPU surface with a window: written in place, and read where they are when the window is captured. What a component that draws external textures tests its pixels and its steady frames with.

**Constructors**

- `SoftwareSurface(int width, int height, ExternalTexturePixelFormat pixelFormat = ExternalTexturePixelFormat.Bgra8Unorm, TextureAlpha alpha = TextureAlpha.Premultiplied)`: Allocates a surface, every byte zero.

**Properties**

- `ExternalTextureDescriptor Descriptor { get; }`: The descriptor that imports the surface.
- `ExternalTexturePixelFormat PixelFormat { get; }`: The order of each texel's four bytes.
- `TextureAlpha Alpha { get; }`: What each texel's fourth byte holds.
- `VideoColorimetry Colorimetry { get; set; }`: How a video surface's samples map to RGB, in the next `SoftwareSurface.Descriptor`.
- `bool IsYuv { get; }`: Whether the surface is video (`ExternalTexturePixelFormat.Nv12` or `ExternalTexturePixelFormat.Yuy2`).
- `int Height { get; }`: The height in texels.
- `int Stride { get; }`: Bytes from one row to the next.
- `int Width { get; }`: The width in texels.

**Methods**

- `Span<byte> ChromaRow(int y)`: An NV12 surface's chroma row, interleaved Cb and Cr bytes, one pair for every two texels across and every two rows down.
- `Span<byte> LumaRow(int y)`: An NV12 surface's luma row: one Y' byte a texel.
- `Span<byte> Row(int y)`: A row's texels, four bytes each in `SoftwareSurface.PixelFormat`; a YUY2 row's pairs (Y'0, Cb, Y'1, Cr).
- `void Dispose()`: Frees the surface's memory.
- `void Fill(byte red, byte green, byte blue, byte fourth)`: Sets every texel to one colour, given as red, green, blue and the fourth byte, in `SoftwareSurface.PixelFormat`'s order.
- `void Set(int x, int y, byte red, byte green, byte blue, byte fourth)`: Sets one texel, given as red, green, blue and the fourth byte, in `SoftwareSurface.PixelFormat`'s order.


## TestAccessibility

`sealed class TestAccessibility : IPlatformAccessibility, IDisposable`

The test platform's accessibility: what a platform adapter would be, without a system behind it. It remembers the window's semantic tree and counts the changes the core reports, so that tests can see that changes are sent.

**Constructors**

None that is public or protected.

**Properties**

- `AccessibilityTree Tree { get; }`: The window's semantic tree.
- `Action<AccessibilityTree>? Delivery { get; set; }`: Takes each report in place of acknowledging it: for a test that delivers the changes itself, as an adapter would (through AccessKit's update factory, say).
- `IReadOnlyList<Announcement> Announcements { get; }`: Every message the application announced, in order, with its urgency: also those made before the tree was first read, and each of several in one frame, of which the tree keeps only the last.
- `bool IsDisposed { get; }`: Whether the core disconnected it (the window closed).
- `int ChangedElements { get; }`: How many element changes the reports carried in all.
- `int Changes { get; }`: How many times the core reported a change (after an activation).

**Methods**

- `void Announced(string message, LiveRegion urgency)`: (Inherited documentation.)
- `void Dispose()`: (Inherited documentation.)
- `void TreeChanged()`: (Inherited documentation.)


## TestClipboard

`sealed class TestClipboard : IClipboard`

A clipboard that holds a string, a PNG image, files, or the other formats of the content last put on it, in memory.

**Constructors**

- `TestClipboard()`

**Properties**

- `ClipboardContent? Content { get; }`: The content last put on the clipboard with `TestClipboard.SetContentAsync`, or `null` after text, an image or files alone were.
- `StorageItem[]? Files { get; set; }`: The files on the clipboard, or `null`. Setting it drops the text, the other formats and the image and marks the files as copied; as a file manager's copy puts them on the clipboard in a test.
- `bool FilesAreCut { get; set; }`: Whether `TestClipboard.Files` were cut rather than copied (`TestClipboard.SetFilesAsync`). Settable, for a file manager's cut in a test.
- `bool SupportsCustomFormats { get; }`: (Inherited documentation.)
- `bool SupportsCutFiles { get; }`: (Inherited documentation.)
- `bool SupportsFiles { get; }`: (Inherited documentation.)
- `bool SupportsImages { get; }`: (Inherited documentation.)
- `bool? HasFiles { get; }`: (Inherited documentation.)
- `bool? HasImage { get; }`: (Inherited documentation.)
- `bool? HasText { get; }`: (Inherited documentation.)
- `byte[]? Image { get; set; }`: The PNG image on the clipboard, or `null`. Setting it drops the text and the other formats; as another application's copy puts it on the clipboard in a test.
- `string? Text { get; set; }`: The text on the clipboard, or `null`. Setting it drops the other formats, any image and any files.

**Methods**

- `ValueTask<StorageItem[]?> GetFilesAsync(CancellationToken cancellationToken = default)`: (Inherited documentation.)
- `ValueTask<bool> HasCutFilesAsync(CancellationToken cancellationToken = default)`: (Inherited documentation.)
- `ValueTask<bool> HasFormatAsync(string mimeType, CancellationToken cancellationToken = default)`: (Inherited documentation.)
- `ValueTask<bool> SetContentAsync(ClipboardContent content)`: (Inherited documentation.)
- `ValueTask<bool> SetFilesAsync(IReadOnlyList<StorageItem> files, bool cut = false)`: (Inherited documentation.)
- `ValueTask<bool> SetImageAsync(ReadOnlyMemory<byte> png)`: (Inherited documentation.)
- `ValueTask<bool> SetTextAsync(string text)`: (Inherited documentation.)
- `ValueTask<byte[]?> GetImageAsync(CancellationToken cancellationToken = default)`: (Inherited documentation.)
- `ValueTask<string?> GetFormatAsync(string mimeType, CancellationToken cancellationToken = default)`: The clipboard's data in a format: the text for `text/plain`, else the format of the content last put on it (`TestClipboard.SetContentAsync`, as another application's copy puts it in a test).
- `ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default)`: (Inherited documentation.)
- `string? GetFormat(string mimeType)`: The clipboard's data in a format other than plain text, or `null` if it has none in it.


## TestDragData

`sealed class TestDragData : IPlatformDragData, IDisposable`

Drag data for `TestWindow.DragEnter`: formats and values a test sets, as another application offers them, or a drag this process started (`TestDragData.LocalSource`), which the core reads directly.

**Constructors**

- `TestDragData()`: Data from another application, without formats until `TestDragData.With` adds them.
- `TestDragData(IPlatformDragSource local)`: A drag this process started: the core's source object (`TestWindow.ActiveDrag`) and its formats.

**Properties**

- `DataFormat[] Formats { get; }`: (Inherited documentation.)
- `IPlatformDragSource? LocalSource { get; }`: (Inherited documentation.)
- `TaskCompletionSource? Gate { get; set; }`: When set, reads wait for it: data that arrives later, as from a pipe or a promise.
- `bool IsDisposed { get; }`: Whether the core has disposed the data.
- `int Reads { get; }`: How many reads the core made.

**Methods**

- `TestDragData With(DataFormat format, object? value)`: Adds a format and the value a read of it gives: a `System.String` for text and URLs, a `Fuju.StorageItem` array for files, a `System.Byte` array for a custom format.
- `ValueTask<object?> ReadAsync(DataFormat format, CancellationToken cancellationToken)`: (Inherited documentation.)
- `static TestDragData FromFiles(params StorageItem[] items)`: Data from another application with files and folders, such as `Testing.TestFile`s.
- `static TestDragData FromFiles(params string[] paths)`: Data from another application with files and folders at paths, as the system's file manager offers them.
- `static TestDragData FromText(string text)`: Data from another application with text.
- `void Dispose()`: (Inherited documentation.)


## TestFile

`sealed class TestFile : FileItem`

A file held in memory, for tests: what a picker or a drop gives without touching the disk. Its content is what was last written to it.

**Constructors**

- `TestFile(string name, byte[] content)`: Creates a file with a name and content.
- `TestFile(string name, string text = "")`: Creates a file with a name and, optionally, text content (as UTF-8).

**Properties**

- `bool Writable { get; set; }`: Whether the file may be written; a test sets it false to play a file given for reading only.
- `byte[] Content { get; }`: The content.
- `int Writes { get; }`: How many times the file was written (each completed write stream counts once).
- `override bool CanWrite { get; }`: (Inherited documentation.)
- `string Text { get; }`: The content as UTF-8 text.

**Methods**

- `override Task<Stream> OpenReadAsync(CancellationToken cancellationToken = default)`: (Inherited documentation.)
- `override Task<Stream> OpenWriteAsync(CancellationToken cancellationToken = default)`: (Inherited documentation.)
- `override string? Remember()`: (Inherited documentation.)


## TestFilePicker

`sealed class TestFilePicker`

A file picker of a `Testing.TestWindow`: "up" until the test chooses for the user, or its token closes it.

**Constructors**

None that is public or protected.

**Properties**

- `CancellationToken Token { get; }`: The token that closes the picker: the calling scope's, linked with the caller's own.
- `FilePickerKind Kind { get; }`: Open, save or folder.
- `FilePickerRequest Request { get; }`: What the application asked for: the kind, title, file types, starting place and suggested name.
- `Task<StorageItem[]?> Task { get; }`: The task the core awaits: the chosen items, `null` if cancelled by the user, or cancelled by the token.
- `bool ClosedByToken { get; }`: Whether the token closed the picker.
- `bool IsOpen { get; }`: Whether the picker is still up.

**Methods**

- `void Cancel()`: The user cancels.
- `void Choose(params StorageItem[] items)`: The user chooses these items, such as `Testing.TestFile`s and `Testing.TestFolder`s.
- `void Choose(params string[] paths)`: The user chooses these paths: files for the open and save pickers, folders for the folder picker. May be called from any thread, as a platform completes pickers.


## TestFolder

`sealed class TestFolder : FolderItem`

A folder held in memory, for tests, with the items a test puts in it and the files the application creates.

**Constructors**

- `TestFolder(string name, params StorageItem[] items)`: Creates a folder with a name and, optionally, items.

**Properties**

- `IReadOnlyList<StorageItem> Items { get; }`: What the folder holds.

**Methods**

- `override IAsyncEnumerable<StorageItem> GetItemsAsync(CancellationToken cancellationToken = default)`: (Inherited documentation.)
- `override Task<FileItem> CreateFileAsync(string name, CancellationToken cancellationToken = default)`: (Inherited documentation.)


## TestNativeTextField

`sealed class TestNativeTextField : IPlatformNativeTextField, IDisposable`

A platform text field without a system control (`Platform.IPlatformNativeTextField`), created by a test window when `TestOptions.NativeTextFields` is on: it records what the core sets on it and reports simulated typing, selection, focus and composition to the core.

**Constructors**

None that is public or protected.

**Properties**

- `NativeTextFieldState State { get; }`: The latest state pushed by Fuju via `TestNativeTextField.Update`.
- `bool CommitsCompositionOnBlur { get; set; }`: Whether taking the focus away (`TestNativeTextField.SetFocused` with `false`) commits a composition and reports its end within the call, as a control that commits on losing the focus does, rather than ending it without a report.
- `bool IsComposing { get; }`: Whether the simulated input method is composing.
- `bool IsDisposed { get; }`: Whether `TestNativeTextField.Dispose` has been called.
- `bool IsFocused { get; }`: Whether the native field currently holds focus.
- `bool LastReportApplied { get; }`: Whether the core applied the last report the simulated typing, selection, focus or composition made, rather than giving it up (`Platform.INativeTextFieldClient`).
- `int Anchor { get; }`: The selection's fixed end, in UTF-16 code units.
- `int Caret { get; }`: The selection's moving end, where the caret is, in UTF-16 code units; equal to `TestNativeTextField.Anchor` for a caret.
- `int SetFocusedCount { get; }`: How many times `TestNativeTextField.SetFocused` has been called by Fuju.
- `int SetSelectionCount { get; }`: How many times `TestNativeTextField.SetSelection` has been called by Fuju.
- `int SetTextCount { get; }`: How many times `TestNativeTextField.SetText` has been called by Fuju.
- `int UpdateCount { get; }`: How many times `TestNativeTextField.Update` has been called.
- `string Text { get; }`: The field's current text.

**Methods**

- `void Blur()`: Simulates the user blurring the native control.
- `void CompositionEnd()`: Simulates the input method committing what it composed, as it stands.
- `void CompositionStart()`: Simulates the input method starting to compose at the selection, which its first `TestNativeTextField.CompositionUpdate` replaces.
- `void CompositionUpdate(string text)`: Simulates the input method changing what it composes: the composition becomes `text`, with the caret after it.
- `void Dispose()`: (Inherited documentation.)
- `void Focus()`: Simulates the user focusing the native control.
- `void Paste(TestClipboard clipboard)`: Simulates the user pasting the test clipboard's text: reported as a paste when the state asks for it (`NativeTextFieldState.ReportsPaste`), else pasted by the field itself.
- `void ReplaceText(int start, int length, string text)`: Simulates the user replacing `length` UTF-16 characters at `start` with `text`.
- `void Select(int anchor, int caret)`: Simulates the user selecting from `anchor` to `caret` in UTF-16 code units.
- `void SetFocused(bool focused)`: (Inherited documentation.)
- `void SetSelection(int anchor, int caret)`: (Inherited documentation.)
- `void SetText(ReadOnlySpan<char> text)`: (Inherited documentation.)
- `void Type(string text)`: Simulates the user replacing the current selection with `text` and updating the caret.
- `void Update(in NativeTextFieldState state)`: (Inherited documentation.)


## TestOptions

`sealed class TestOptions`

How a `Testing.UITest` or `Testing.TestPlatform` sets up its platform and windows.

**Constructors**

- `TestOptions()`

**Properties**

- `Dictionary<string, string>? Settings { get; init; }`: The application's settings the platform starts with, as stored text by key (see `TestPlatform.Settings`); none by default.
- `Func<IRenderer>? CreateRenderer { get; init; }`: Creates the renderer that draws captures, once per window; by default a `Testing.SoftwareRenderer`, which works on any machine. Pass a platform's offscreen renderer (`MetalRenderer.CreateOffscreen`, `D3D11Renderer.CreateOffscreen`) to capture what that GPU renderer draws.
- `IImageDecoder? ImageDecoder { get; init; }`: The image decoder the platform offers (`IPlatform.ImageDecoder`): none by default, so images load only through decoders the code under test brings. Pass a platform's to decode real files.
- `ITextSystem? TextSystem { get; init; }`: The text system; by default a new `Testing.TestTextSystem`, whose metrics are the same everywhere. Pass a platform's (`new CoreTextSystem()`, `new DirectWriteTextSystem()`) to lay out and draw real text; it stays the caller's to dispose.
- `KeyModifiers PrimaryModifier { get; init; }`: The modifier of standard shortcuts, which also decides the text editing conventions (`Editing.TextEditingConvention`): `Ctrl` by default, for Windows' (which Linux, Android and the web elsewhere share); `Meta` for Apple's. With `TestOptions.InterpretsKeys` as well, the windows behave as on macOS; without it, as on iOS with a hardware keyboard or in a browser on an Apple system.
- `ManualTimeProvider? Time { get; init; }`: The clock that `UITest.Time` returns and the test moves with the frames: create it first when code made before the test exists takes a `System.TimeProvider` (an application's constructor, say), and give it to both: `var time = new ManualTimeProvider(); UITest.Run(new ClockApp(time), ..., new TestOptions { Time = time })`. A new clock by default. `UITest.Mount` does this for a mounted component.
- `MaterialSupport MaterialSupport { get; init; }`: How much of a system material the platform's windows draw behind popups (`IPlatformWindow.GetMaterialSupport`): `MaterialSupport.None` by default, so popups paint their solid fallback colour; see `UITest.MaterialSupport`.
- `SystemAppearance Appearance { get; init; }`: The system appearance the platform reports at start (light by default); see `UITest.Appearance`.
- `TimeSpan FrameInterval { get; init; }`: The time between display refreshes: between the frames `UITest.AdvanceTime` delivers and the step of `TestWindow.Frame`. 16 ms by default, about 60 Hz and a whole number of milliseconds, so that animation values at each frame come out exact.
- `TimeSpan Timeout { get; init; }`: How long `UITest.RunUntilIdle` and `UITest.RunUntil` wait for work on other threads before they fail; 10 seconds by default. Only a broken test reaches it.
- `bool AnswersPermissionsByName { get; init; }`: Whether the platform answers for every permission by its name (`true`, the default), so that a component's source never reaches the system under test. `false` makes it a system without a channel by name, as macOS, iOS and Linux are: a component's `SystemPermission.Source` answers, and a permission without one is granted. For a test of a source, or of what follows one.
- `bool DragGesture { get; init; }`: Whether drags start with the system's own gesture, as iOS's long press starts them, instead of when a press moves past the drag threshold (`IPlatformDragDrop.EnableDragGesture`); `false` by default. `TestWindow.RecogniseDragGesture` plays the gesture.
- `bool HasWindowButtons { get; init; }`: Whether the platform's windows have buttons (`IPlatform.HasWindowButtons`): `true` by default, as on a desktop system; `false` to test as on Android and iOS.
- `bool InterpretsKeys { get; init; }`: Whether the windows interpret key presses themselves, as macOS's do (`IPlatformWindow.InterpretKey`): a press that a text editing node interprets (`KeyEventArgs.InterpretEditingKey`) becomes the commands of AppKit's standard key bindings, sent through `IWindowEvents.OnTextCommand`, so that `Home` and `End` scroll and `Ctrl`+`T` transposes. `false` by default: the core's tables decide. Set it with `TestOptions.PrimaryModifier``Meta` to test as on macOS.
- `bool NativeTextFields { get; init; }`: Whether sink-backed windows and popups provide `Testing.TestNativeTextField` instances through `Platform.IPlatformNativeTextFields`; `false` by default.
- `bool PaintsIntoSink { get; init; }`: Whether the test platform's windows paint into a `Testing.RecordingPaintSink` instead of a `Testing.TestRenderer`; `false` by default.
- `bool SupportsMultipleWindows { get; init; }`: Whether the application may have more than its main window (`IPlatform.SupportsMultipleWindows`): `true` by default, as on a desktop system; `false` to test as on an iPhone or an Android phone.
- `float Scale { get; init; }`: Device pixels per logical pixel of the windows; 1 by default.
- `int MaxTextureSize { get; init; }`: The largest texture size of the default software renderer; 8192 by default.


## TestPlatform

`sealed class TestPlatform : IPlatform, IPlatformUriLauncher, IPlatformLocale, IDisposable, IPlatformOpenRequests, IPlatformPermissions, IPlatformSettingsStore`

A platform without an operating system: windows are `Testing.TestWindow`s that a test drives, posted work waits in a queue until the test runs it, and the clipboard and the system appearance are values the test sets.

**Constructors**

- `TestPlatform(TestOptions? options = null)`: Creates a platform set up as `options` says, or with the defaults if it is `null`.

**Properties**

- `Action<TestPlatform>? Script { get; set; }`: Runs inside `TestPlatform.Run` after the ready callback, standing in for the event loop.
- `Dictionary<string, string> Settings { get; }`: The application's settings (`Fuju.AppSettings`) as the platform keeps them: in memory, for this platform's life. Fill it before the application reads a setting to start a test with stored values.
- `IClipboard? Clipboard { get; }`: (Inherited documentation.)
- `IImageDecoder? ImageDecoder { get; set; }`: (Inherited documentation.)
- `ITextSystem TextSystem { get; }`: (Inherited documentation.)
- `KeyModifiers PrimaryModifier { get; set; }`: (Inherited documentation.)
- `List<TestScreen> Screens { get; }`: The screens, in screen units (device pixels); one 1920 by 1080 screen at `TestPlatform.Scale` unless set.
- `List<TestWindow> Windows { get; }`: The windows opened so far, in order, including closed ones.
- `List<Uri> OpenedUris { get; }`: The URIs the application opened with `Fuju.UriLauncher`, in order: nothing is started, they are recorded. A URI that `Fuju.UriLauncher` refused (a relative one, a scheme not allowed) is not among them.
- `List<string> OpenedPermissionSettings { get; }`: The permissions whose page of the system's settings the application opened, by name, in order.
- `List<string> PermissionRequests { get; }`: The permissions whose question the user was shown, by name, in order.
- `MaterialSupport MaterialSupport { get; set; }`: How much of a system material every window draws (`IPlatformWindow.GetMaterialSupport`, whatever the material); setting it tells every open window, as a change of the system's transparency setting does.
- `ScrollProfile WheelScrollProfile { get; set; }`: (Inherited documentation.)
- `SystemAppearance Appearance { get; set; }`: The appearance reported to the core; setting it notifies the core, as a change of the system setting does.
- `TestClipboard TestClipboard { get; }`: The in-memory clipboard.
- `TimeSpan? AccessibilityTimeout { get; set; }`: The user's accessibility timeout, as Android reports one: `TestPlatform.RecommendedTimeout` gives it where it is longer than the application's time. None by default, as on a system without the setting.
- `TouchOverscroll TouchOverscroll { get; set; }`: (Inherited documentation.)
- `UiLocale Locale { get; set; }`: The user's preferred languages and formats. Changing them notifies all open windows.
- `bool BehavesAsMacOS { get; set; }`: Whether the platform behaves as macOS: the application runs on after its last window closes, and has a Dock (`IPlatform.RunsWithoutWindows`, `IPlatform.HasDock`). `false` by default, as on Windows and Linux.
- `bool CanOpenUris { get; set; }`: (Inherited documentation.)
- `bool FlingsScrollGestures { get; set; }`: (Inherited documentation.)
- `bool HasDock { get; }`: (Inherited documentation.)
- `bool HasWindowButtons { get; }`: (Inherited documentation.)
- `bool InterpretsKeys { get; set; }`: Whether the windows interpret key presses as macOS's do (`TestOptions.InterpretsKeys`); a test may change it.
- `bool IsSuspended { get; }`: Whether the system has suspended the application, as `TestPlatform.SetSuspended` last said.
- `bool ObservesMemoryPressure { get; }`: Whether the core follows the system's memory warnings (it keeps decoded images, or code subscribed to `AppLifecycle.MemoryWarning`).
- `bool ObservesOpenRequests { get; }`: Whether the core is routing the system's requests to open files to the application (it has started).
- `bool ObservesQuitRequests { get; }`: Whether the core is routing the system's quit requests to the application (a window that asks before closing is open).
- `bool ObservesReopenRequests { get; }`: Whether the core is routing the system's requests to show the application to its hidden windows (a window has been hidden).
- `bool ObservesSuspension { get; }`: Whether the core follows the system's suspension (code has read `AppLifecycle.State`).
- `bool ObservesTermination { get; }`: Whether the core listens for the system ending the application (while an application runs).
- `bool OpensContextMenuOnRelease { get; set; }`: (Inherited documentation.)
- `bool QuitRequested { get; }`: Whether `TestPlatform.Quit` has been called.
- `bool RunsWithoutWindows { get; }`: (Inherited documentation.)
- `bool ShowsInDock { get; }`: Whether the application is shown in the Dock, as the core last set it (`true` until then).
- `bool SupportsMultipleWindows { get; set; }`: (Inherited documentation.)
- `bool SupportsPopups { get; set; }`: Whether windows can open popups (true by default); a platform without them returns none.
- `float Scale { get; set; }`: The scale of windows opened from now on.
- `int MaxTextureSize { get; }`: The largest texture size of the windows' default renderers.
- `int PendingPermissionRequests { get; }`: How many questions wait for the test to answer them (`TestPlatform.AnswerPermissionRequest`).
- `int PendingPosts { get; }`: The number of posted actions not yet run.
- `int PostCount { get; }`: How many times `TestPlatform.Post` has been called, from any thread.

**Methods**

- `IPlatformWindow CreateWindow(in WindowOptions options, IWindowEvents events)`: (Inherited documentation.)
- `PermissionStatus GetPermission(string name)`: What the system has for a permission now.
- `Task<bool> OpenUriAsync(Uri uri, IPlatformWindow? owner)`: (Inherited documentation.)
- `TestScreen ScreenAt(Point point)`: The screen containing a point in screen units, else the nearest.
- `TimeSpan RecommendedTimeout(TimeSpan original, TimeoutContent content)`: (Inherited documentation.)
- `bool RequestReopenFromSystem()`: Asks for the application as the system does when none of its windows shows (a click on its Dock icon on macOS). Returns whether the application showed a window; `false` while the core does not observe these requests.
- `bool RunOnePosted()`: Runs the oldest posted action, if any, as the event loop would. Returns whether one ran.
- `bool WaitForPost(TimeSpan timeout)`: Blocks until something is posted or the timeout passes; returns whether anything is waiting.
- `int DrainPosted()`: Runs posted actions, including ones they post, until none is left; returns how many ran.
- `string? ReadSetting(string key)`: (Inherited documentation.)
- `void AnswerPermissionRequest(string name, PermissionStatus answer)`: The user answers the oldest question for a permission that waits: its status becomes the answer, and the request completes on the UI thread with it, at the next `UITest.RunUntilIdle` (or as the UI thread runs, from another thread). May be called from any thread.
- `void AnswerPermissionRequests(string name, PermissionStatus answer)`: Sets what the user answers to every question for a permission from now on: each request is answered at once, and the permission's status becomes the answer.
- `void Dispose()`: Disposes the windows' renderers.
- `void ObserveAppearance(Action? changed)`: (Inherited documentation.)
- `void ObserveMemoryPressure(Action<bool>? warned)`: (Inherited documentation.)
- `void ObserveOpenRequests(Action<StorageItem[]>? requested)`: (Inherited documentation.)
- `void ObserveQuitRequests(Action? requested)`: (Inherited documentation.)
- `void ObserveReopenRequests(Func<bool>? requested)`: (Inherited documentation.)
- `void ObserveSuspension(Action<bool>? changed)`: (Inherited documentation.)
- `void ObserveTermination(Action? terminating)`: (Inherited documentation.)
- `void Post(Action action)`: (Inherited documentation.)
- `void Quit()`: (Inherited documentation.)
- `void RequestOpenFromSystem(params StorageItem[] items)`: Asks the application to open files as the system does (a double-click in the file manager, a file dropped on the Dock icon): delivered to `App.OnOpenFiles` at once while the application runs, or held, as a platform holds the files it was started with, until it has started. Call it before `App.Run` for the files the application starts with.
- `void RequestQuitFromSystem()`: Asks the application to quit as the system would (Cmd+Q on macOS, a log-off on Windows): through the core while it observes quit requests, otherwise by ending the event loop as a platform does on its own.
- `void Run(Action onReady)`: (Inherited documentation.)
- `void SetPermission(string name, PermissionStatus status, bool announced = true)`: Sets what the system has for a permission, as the user would in the system's settings. Where the system announces the change, the permissions of that name that have been read are told at once; otherwise they read it when the application next becomes active. Raw: on the UI thread, and nothing else runs.
- `void SetShowsInDock(bool shows)`: (Inherited documentation.)
- `void SetSuspended(bool suspended)`: The system suspends the application (the computer goes to sleep, the browser freezes the page) or resumes it, as its notice would: the core has done what the change asks before this returns. Raw: nothing else runs; see `UITest.Suspended`.
- `void TerminateFromSystem()`: Ends the application as the system does without asking it (the session ending, a termination signal, the page unloading): the application has ended when this returns (`App.Ending` raised, its windows closed), and the event loop ends as after `IPlatform.Quit`. Does nothing while no application runs.
- `void WarnMemory(bool critical)`: The system warns that memory is short, as its notice would. Raw: nothing else runs; see `UITest.WarnMemory`.
- `void WriteSetting(string key, string? value)`: (Inherited documentation.)


## TestPopup

`class TestPopup : TestWindow, IPlatformPopup, IPlatformWindow, IDisposable`

A popup of the test platform, placed by `Platform.PopupPositioner` on the screens of `TestPlatform.Screens` the way a platform with screen coordinates places one.

**Constructors**

None that is public or protected.

**Properties**

- `PopupPlacement Placement { get; }`: (Inherited documentation.)
- `PopupRequest Request { get; }`: The placement the core asked for last: the anchor rectangle, the content size and the preferred side.
- `Rect ScreenBounds { get; }`: The content's bounds in screen units.
- `TestWindow Owner { get; }`: The window that opened the popup.
- `bool IsShown { get; }`: Shown once its first frame has been rendered, as the contract asks.
- `int Placements { get; }`: How many times the popup was placed.

**Methods**

- `override void Close()`: (Inherited documentation.)
- `void Place(in PopupRequest request)`: (Inherited documentation.)
- `void SystemDismiss()`: The system dismisses the popup (a press on the title bar, the owner moved).


## TestRenderer

`sealed class TestRenderer : IRenderer, IDisposable`

The renderer of a `Testing.TestWindow`: it records what the core asks of it (the last scene, the clear colour, counts, every texture's contents) and draws only when a test captures the window.

**Constructors**

- `TestRenderer(IRenderer capture)`: Creates a renderer that captures through another, which owns the textures.
- `TestRenderer(int maxTextureSize = 8192)`: Creates a renderer whose captures are drawn by a `Testing.SoftwareRenderer`.

**Properties**

- `Action? BeforeNextUpdate { get; set; }`: Called once, then cleared, at the start of the next `TestRenderer.UpdateTexture`: for a device lost in the middle of a frame.
- `Color LastClear { get; }`: The colour the last frame was cleared to.
- `IReadOnlyList<PixelRect> LastDamage { get; }`: The rectangles the last frame changed since the one before it, in device pixels (see `TestRenderer.LastFrameWasPartial`).
- `IRenderer? CaptureRenderer { get; }`: The renderer that draws captures: the one given, or the software renderer once something has been captured.
- `NativeGraphicsDevice NativeDevice { get; }`: (Inherited documentation.)
- `PixelSize LastOffscreenSize { get; }`: The size of the last offscreen render, in device pixels.
- `PixelSize SurfaceSize { get; }`: The surface size in device pixels, which the window sets as a platform does.
- `Scene? LastOffscreenScene { get; }`: The last scene drawn offscreen through `TestRenderer.RenderToPixels` (a drag image, say), or `null`. The core does not reuse such a scene, so it stays as it was drawn.
- `Scene? LastScene { get; }`: The last scene rendered, or `null` before the first frame.
- `bool KeepsPresentedFrame { get; set; }`: Whether every frame is also drawn as a renderer that keeps what it drew presents it: into one of `TestRenderer.PresentedBufferCount` buffers, only where the frame differs from what that buffer held. `TestRenderer.CapturePresented` returns the result, which must equal `TestRenderer.Capture` (every frame drawn whole) if the damage was right. Off by default: it draws every frame in software.
- `bool LastFrameWasPartial { get; }`: Whether the last frame came with its damage (`IRenderer.Render`) and was not whole: then `TestRenderer.LastDamage` lists the rectangles it changes, none if it changed nothing.
- `bool SupportsMipmaps { get; }`: (Inherited documentation.)
- `bool SupportsVideoTextures { get; }`: (Inherited documentation.)
- `int ContentsLost { get; }`: The number of times `TestRenderer.LoseContents` ran.
- `int ExternalTextureImportCount { get; }`: The number of `TestRenderer.ImportExternalTexture` calls.
- `int ExternalTextureReplaceCount { get; }`: The number of `TestRenderer.ReplaceExternalTexture` calls.
- `int LiveTextures { get; }`: The number of textures that exist.
- `int MaxTextureSize { get; }`: (Inherited documentation.)
- `int OffscreenRenderCount { get; }`: The number of `TestRenderer.RenderToPixels` calls.
- `int PartialRenderCount { get; }`: The number of frames that changed some rectangles, not all of the surface.
- `int PresentedBufferCount { get; set; }`: How many buffers `TestRenderer.KeepsPresentedFrame` draws into in turn, as a swap chain whose buffers keep their contents (see `SoftwareRenderer.BufferCount`): one, the default, keeps the last frame.
- `int RenderCount { get; }`: The number of frames rendered.
- `int ResizeCalls { get; }`: The number of `IRenderer.Resize` calls. The core never resizes a window's renderer (the platform owns the surface), so this stays zero in a correct program.
- `int UnchangedRenderCount { get; }`: The number of frames that changed nothing on the surface.
- `int UploadCount { get; }`: The number of `TestRenderer.UpdateTexture` calls.
- `int VideoTextureUpdateCount { get; }`: The number of frames written to video textures.

**Methods**

- `Image Capture()`: Draws the last rendered scene at the surface size.
- `Image CapturePresented()`: The surface as the frames rendered since `TestRenderer.KeepsPresentedFrame` was set have left it.
- `TextureContents GetTexture(TextureId texture)`: A texture's contents as uploaded so far.
- `TextureId CreateTexture(PixelSize size, TextureFormat format)`: (Inherited documentation.)
- `TextureId CreateTexture(PixelSize size, TextureFormat format, bool mipmapped)`: (Inherited documentation.)
- `TextureId CreateVideoTexture(PixelSize size, VideoPixelFormat format)`: (Inherited documentation.)
- `TextureId ImportExternalTexture(in ExternalTextureDescriptor descriptor)`: (Inherited documentation.)
- `bool SupportsEffect(EffectShader shader)`: (Inherited documentation.)
- `bool SupportsExternalTexture(ExternalTextureKind kind)`: (Inherited documentation.)
- `ulong[] GetDmaBufModifiers(ExternalTexturePixelFormat pixelFormat)`: (Inherited documentation.)
- `void DestroyTexture(TextureId texture)`: (Inherited documentation.)
- `void Dispose()`: (Inherited documentation.)
- `void LoseContents()`: Loses every texture's contents, as a renderer that moved to a new device does: each keeps its identifier and size, and its texels become a pattern no real image has (0xCD), so that whatever is not written again shows. Used by `TestWindow.SimulateRendererReset`; textures of a capture renderer given at construction are kept.
- `void Render(Scene scene, Color clear)`: (Inherited documentation.)
- `void Render(Scene scene, Color clear, FrameDamage damage)`: (Inherited documentation.)
- `void RenderToPixels(Scene scene, PixelSize size, Color clear, Span<byte> rgba)`: (Inherited documentation.)
- `void ReplaceExternalTexture(TextureId texture, in ExternalTextureDescriptor descriptor)`: (Inherited documentation.)
- `void Resize(PixelSize size)`: (Inherited documentation.)
- `void UpdateTexture(TextureId texture, int x, int y, int width, int height, ReadOnlySpan<byte> pixels)`: (Inherited documentation.)
- `void UpdateVideoTexture(TextureId texture, ReadOnlySpan<byte> luma, int lumaStride, ReadOnlySpan<byte> chroma, int chromaStride, VideoColorimetry colorimetry)`: (Inherited documentation.)
- `void UpdateVideoTexture(TextureId texture, ReadOnlySpan<byte> packed, int stride, VideoColorimetry colorimetry)`: (Inherited documentation.)


## TestScreen

`readonly struct TestScreen : IEquatable<TestScreen>`

A screen of the test platform, in screen units: device pixels, as on Windows.

**Constructors**

- `TestScreen(Rect Bounds, Rect WorkArea, float Scale)`: Describes a screen.

**Properties**

- `Rect Bounds { get; init; }`: The whole screen.
- `Rect WorkArea { get; init; }`: The part windows may use (without the task bar or the menu bar).
- `float Scale { get; init; }`: Device pixels per logical pixel.

**Methods**

- `bool Equals(TestScreen other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(TestScreen left, TestScreen right)`: Whether two screens differ.
- `static bool operator ==(TestScreen left, TestScreen right)`: Whether two screens are equal.


## TestTextSystem

`sealed class TestTextSystem : ITextSystem`

A text system with fixed metrics and no fonts, the same on every machine: every UTF-16 code unit is one glyph whose index is the code unit, advancing by half the font size (a font with id 3, "wide", advances by the whole size); the ascent is 0.8 and the descent 0.2 of the size. A glyph rasterises to a fully covered box as wide as its advance and as tall as the ascent, in device pixels; a space has no ink. A right-to-left run's glyphs are laid out from its end, so that the visual order is reversed, as a real shaper does.

**Constructors**

- `TestTextSystem()`

**Fields**

- `const float AdvanceRatio = 0.5f`: The advance of every glyph of a regular font, as a fraction of the font size.
- `const float AscentRatio = 0.8f`: The ascent, as a fraction of the font size.
- `const float CapHeightRatio = 0.7f`: The capital height, as a fraction of the font size.
- `const float DescentRatio = 0.2f`: The descent, as a fraction of the font size.
- `const float XHeightRatio = 0.54f`: The x-height, as a fraction of the font size.

**Properties**

- `(int Width, int Height)? GlyphSizeOverride { get; set; }`: Overrides the rasterised glyph size, in device pixels, when set.
- `List<FontDescriptor>? Descriptors { get; set; }`: The descriptions resolved, in order, when set to a list.
- `List<FontFaceInfo> AddedFaces { get; }`: The faces of the fonts the application loaded (`FontFamily.FromBytes`), in order.
- `List<ShapingRun>? Runs { get; set; }`: The runs shaped, in order, when set to a list.
- `bool ColorGlyphs { get; set; }`: Whether emoji are colour glyphs (default false). When set, an emoji sequence (a pictograph in emoji presentation, with its variation selector, skin tone modifiers, tags and zero-width-joined pictographs; a pair of regional indicators; a keycap) is one glyph of `TestTextSystem.ColorFont`, as wide as the font size, whose index is a hash of the sequence. It rasterises as a colour glyph (`GlyphBitmap.ColorGlyph`): a box as wide as the font size and as tall as the ascent, its top half and bottom half in two colours chosen by the glyph index, its edge pixels half transparent; a keycap's centre is in the foreground colour (`ColorGlyphBitmap.UsesForeground`). A pictograph followed by U+FE0E, or one whose default presentation is text with nothing after it, stays text.
- `bool Outlines { get; set; }`: Whether glyphs have outlines (`TestTextSystem.AppendGlyphOutline`); false for a text system that cannot give them, under which text drawn through a turn falls back to the glyph atlas. True by default.
- `int RasterizeCalls { get; }`: The number of glyphs rasterised.
- `int RasterizeColorCalls { get; }`: The number of colour glyphs rasterised.
- `int ShapeCalls { get; }`: The number of runs shaped.
- `static FontId ColorFont { get; }`: The face of colour glyphs, when `TestTextSystem.ColorGlyphs` is set.

**Methods**

- `ColorGlyphBitmap RasterizeColorGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX, float subpixelY, Color foreground)`: (Inherited documentation.)
- `FontId ResolveFont(in FontDescriptor descriptor)`: (Inherited documentation.)
- `FontMetrics GetFontMetrics(FontId font, float size)`: (Inherited documentation.)
- `GlyphBitmap RasterizeGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX, float subpixelY, int tone)`: (Inherited documentation.)
- `ShapedLine ShapeLine(ReadOnlySpan<char> text, FontId font, float size)`: Shapes a line left to right in one font, for tests that want a whole line.
- `bool AppendGlyphOutline(FontId font, ushort glyph, float size, PathBuilder path, in Matrix3x2 transform)`: (Inherited documentation.)
- `static float Advance(FontId font, float size)`: The advance of every glyph of a font at a size.
- `void AddFont(ReadOnlySpan<byte> data)`: (Inherited documentation.)
- `void ShapeRun(ReadOnlySpan<char> text, in ShapingRun run, GlyphBuffer output)`: (Inherited documentation.)


## TestWindow

`class TestWindow : IPlatformWindow, IDisposable, IPlatformDragDrop, IPlatformDropTarget, IPlatformFilePicker`

A window of a `Testing.TestPlatform`: it records what the core asks for (frames, the cursor, the text input state) and delivers the platform's events when the test calls its methods. Like a real platform window it sizes its renderer's surface itself, before it reports a resize.

**Constructors**

None that is public or protected.

**Properties**

- `Backdrop Backdrop { get; }`: The backdrop: as the window opened (`WindowOptions.Backdrop`), then as the core last asked for it.
- `CursorShape Cursor { get; }`: The cursor the core last set.
- `DragImage LastDragImage { get; }`: The picture of the last drag the core started.
- `Edges KeyboardInsets { get; }`: (Inherited documentation.)
- `Edges SafeAreaInsets { get; }`: (Inherited documentation.)
- `FrameRateCategory FrameRateCategory { get; }`: What the core last said the content needs from the display (`IPlatformWindow.SetFrameRateHint`).
- `IDropEvents? DropEvents { get; }`: The core's drop events, once a drop target has mounted in the window; `null` before.
- `IPaintSink? PaintSink { get; }`: (Inherited documentation.)
- `IPlatformDragSource? ActiveDrag { get; }`: The drag the core started last, until `TestWindow.EndDrag` ends it.
- `IReadOnlyList<TestFilePicker> FilePickers { get; }`: The file pickers the window was asked to show, oldest first, open or not.
- `IRenderer Renderer { get; }`: (Inherited documentation.)
- `IWindowEvents Events { get; }`: The core's side of the window (a `Fuju.WindowHost` for windows the core opens).
- `List<TestNativeTextField> NativeTextFields { get; }`: The native text fields the window created: with `TestOptions.NativeTextFields` and `TestOptions.PaintsIntoSink` both on, the platform's windows and popups provide them (`Platform.IPlatformNativeTextFields`); otherwise the list stays empty.
- `List<TestPopup> Popups { get; }`: The popups this window has open.
- `MaterialRequest Material { get; }`: The material request the core sent last (default before any): what the platform would show behind the surface now.
- `PixelSize PixelSize { get; }`: (Inherited documentation.)
- `Point Origin { get; set; }`: Where the content's top-left corner is, in screen units.
- `Point Position { get; }`: (Inherited documentation.)
- `Point WindowButtonsOffset { get; }`: How far the system's own window buttons are moved: as the window opened (`WindowOptions.WindowButtonsOffset`), then as the core last asked. The test window has no buttons of its own, so `TestWindow.SystemTitleBarControls` does not follow it.
- `RecordingPaintSink? RecordingSink { get; }`: The window's recording paint sink, when `TestOptions.PaintsIntoSink` is `true`.
- `Rect SystemTitleBarControls { get; set; }`: (Inherited documentation.)
- `Size MaxSize { get; }`: The largest content size allowed: as the window opened (`WindowOptions.MaxSize`), then as the core last set it.
- `Size MinSize { get; }`: The smallest content size allowed: as the window opened (`WindowOptions.MinSize`), then as the core last set it.
- `Size Size { get; }`: (Inherited documentation.)
- `TestAccessibility? Accessibility { get; }`: The window's accessibility, once the core connected it; popups have none, as on the real platforms.
- `TestPlatform? Platform { get; init; }`: The platform that created the window.
- `TestRenderer TestRenderer { get; }`: The window's renderer, when it renders scenes.
- `TextInputState TextInput { get; }`: The text input state the core last set (whether text input is active, the caret's rectangle).
- `TimeSpan FrameInterval { get; set; }`: How far `TestWindow.Frame` moves `TestWindow.Now`: one display refresh (`TestOptions.FrameInterval`).
- `TimeSpan Now { get; }`: The timestamp of the frames this window delivers; moved by `TestWindow.Frame` and `UITest.AdvanceTime`.
- `TimeSpan? DelayedFrameAt { get; }`: When a delayed frame is due (`IPlatformWindow.RequestFrameAfter`), on the frame clock; `null` if none is.
- `WindowOptions Options { get; }`: What the core asked for when it created the window.
- `WindowState State { get; }`: (Inherited documentation.)
- `bool AllowsFullScreen { get; set; }`: Whether the window may be full screen. When `false`, a request for it is refused as a browser refuses one: the state the window still has is reported.
- `bool AlwaysOnTop { get; }`: Whether the window stays on top: as it opened (`WindowOptions.AlwaysOnTop`), then as the core last set it.
- `bool CanBeginWindowDrag { get; set; }`: Whether the window accepts `TestWindow.BeginWindowDrag`; false by default, as on systems without such a move.
- `bool FilePickersSupported { get; set; }`: Whether the window shows file pickers; a test sets it false to play a system without them.
- `bool FramePending { get; }`: Whether a frame has been requested and not yet delivered.
- `bool IsClosed { get; }`: Whether the window has closed.
- `bool IsDisposed { get; }`: Whether the core has disposed the window.
- `bool IsFocused { get; }`: (Inherited documentation.)
- `bool IsOccluded { get; }`: (Inherited documentation.)
- `bool IsVisible { get; }`: Whether the window is shown: as it opened (hidden with `WindowOptions.Hidden`), then as the core last asked through `TestWindow.SetVisible` or `TestWindow.Activate`.
- `bool? IsDarkAppearance { get; }`: Whether the core last said the window's theme is dark (`IPlatformWindow.SetAppearance`): the appearance a platform would draw the window's frame and material in. `null` before the core said.
- `float DragThreshold { get; set; }`: (Inherited documentation.)
- `float FrameRateFps { get; }`: The content's frames a second with `TestWindow.FrameRateCategory``FrameRateCategory.Content`.
- `float Scale { get; }`: (Inherited documentation.)
- `int Activations { get; }`: How many times the core asked to bring the window to the front (`TestWindow.Activate`).
- `int AppearanceRequests { get; }`: How many times the core told the window its appearance.
- `int BeginDragCalls { get; }`: The number of drags the core started.
- `int BeginWindowDragRequests { get; }`: How many times the core asked the system to start moving the window.
- `int CursorChanges { get; }`: How many times the core set the cursor.
- `int EnableDropCalls { get; }`: The number of `TestWindow.EnableDrop` calls; the core makes at most one per window.
- `int FrameRequests { get; }`: How many times the core asked for a frame while none was pending.
- `int FramesDelivered { get; }`: The number of frames delivered.
- `int LongPressFeedbacks { get; }`: How many times the core asked for a long press's feedback (`IPlatformWindow.PerformLongPressFeedback`).
- `int MaterialRequests { get; }`: How many material requests the core sent.
- `int ReleasePressRequests { get; }`: How many times the core gave a press to the system (`AppWindow.GivePressToSystem`) and asked the window to let go of it.
- `int SoftKeyboardRequests { get; }`: How many times the core asked for the on-screen keyboard (`IPlatformWindow.ShowSoftKeyboard`).
- `int StateRequests { get; }`: How many times the core asked for a state.
- `int TextInputChanges { get; }`: How many times the core set the text input state.
- `int VisibilityRequests { get; }`: How many times the core hid or showed the window.
- `string? Title { get; }`: The window's title: as it opened (`WindowOptions.Title`), then as the core last set it.

**Methods**

- `DragEffects DragEnter(IPlatformDragData data, Point point, DragEffects allowed = DragEffects.Copy | DragEffects.Move | DragEffects.Link, KeyModifiers modifiers = KeyModifiers.None)`: A drag enters the window at a point, as from another application (or, with `TestDragData`, from this one).
- `DragEffects DragOver(Point point, DragEffects allowed = DragEffects.Copy | DragEffects.Move | DragEffects.Link, KeyModifiers modifiers = KeyModifiers.None)`: The drag that entered moves to a point.
- `DragEffects DropAt(Point point, DragEffects allowed = DragEffects.Copy | DragEffects.Move | DragEffects.Link, KeyModifiers modifiers = KeyModifiers.None)`: The drag is dropped at a point.
- `IPlatformAccessibility? ConnectAccessibility(AccessibilityTree tree)`: (Inherited documentation.)
- `IPlatformPopup? CreatePopup(in PopupRequest request, IWindowEvents events)`: (Inherited documentation.)
- `MaterialSupport GetMaterialSupport(in Backdrop backdrop)`: (Inherited documentation.)
- `Point ToScreen(Point logical)`: A point of the content in screen units.
- `Task<StorageItem[]?> PickAsync(FilePickerRequest request, CancellationToken cancellationToken)`: (Inherited documentation.)
- `bool BeginWindowDrag()`: (Inherited documentation.)
- `bool EnableDragGesture(Action<Point> start)`: (Inherited documentation.)
- `bool Frame()`: Delivers the pending frame, if there is one, as the next display refresh: `TestWindow.FrameInterval` after the last. Returns whether one was delivered (time does not move otherwise).
- `bool Frame(TimeSpan advance)`: Moves `TestWindow.Now` forward and delivers the pending frame, if there is one.
- `bool FrameAtSameTime()`: Delivers the pending frame, if there is one, at the time of the last, so that running animations do not advance: for comparing a frame with a full repaint of the same state.
- `bool InterpretKey()`: (Inherited documentation.)
- `bool Key(in KeyEvent keyEvent)`: Delivers a key event; returns whether the core handled it.
- `bool KeyDown(Key key, KeyModifiers modifiers = KeyModifiers.None, bool repeat = false)`: Presses a key; returns whether the core handled it.
- `bool KeyUp(Key key, KeyModifiers modifiers = KeyModifiers.None)`: Releases a key; returns whether the core handled it.
- `bool Press(Key key, KeyModifiers modifiers = KeyModifiers.None)`: Presses and releases a key; returns whether the press was handled.
- `bool SupportsFilePicker(FilePickerKind kind)`: (Inherited documentation.)
- `bool Tab(bool backward = false)`: Presses `Tab`, or `Shift+Tab`; returns whether it was handled.
- `int Settle(int limit = 10)`: Delivers frames, each `TestWindow.FrameInterval` after the one before, until none is pending; returns how many were delivered.
- `virtual void Close()`: (Inherited documentation.)
- `void Activate()`: (Inherited documentation.)
- `void BeginDrag(IPlatformDragSource source, in DragImage image)`: (Inherited documentation.)
- `void Click(Point point)`: Moves to a point, presses and releases the primary button there.
- `void CompositionEnd()`: Ends the composition (the committed text arrives through `TestWindow.Type`).
- `void CompositionStart()`: Starts an input method composition.
- `void CompositionUpdate(string text, int selectionStart, int selectionLength)`: Updates the composition's text and selection.
- `void Dispose()`: (Inherited documentation.)
- `void Down(Point point, PointerButton button = PointerButton.Primary, int clickCount = 1, KeyModifiers modifiers = KeyModifiers.None)`: Presses a pointer button at a point.
- `void DragLeave()`: The drag leaves the window without a drop.
- `void EnableDrop(IDropEvents events)`: (Inherited documentation.)
- `void EndDrag(DragEffects effect)`: Ends the drag the core started, as the system does when the user drops it or cancels, and forgets it.
- `void Leave()`: The pointer leaves the window.
- `void Move(Point point, KeyModifiers modifiers = KeyModifiers.None)`: Moves the pointer to a point in logical window coordinates.
- `void PerformLongPressFeedback()`: (Inherited documentation.)
- `void Pinch(in PinchEvent pinchEvent)`: Delivers a trackpad's pinch, as a system that recognises one reports it.
- `void Pointer(in PointerEvent pointerEvent)`: Delivers a pointer event.
- `void RecogniseDragGesture(Point point)`: The system recognises its drag gesture during the press at a point, as iOS's long press does, on a platform created with `TestOptions.DragGesture`: the drag source pressed starts its drag.
- `void ReleasePress()`: (Inherited documentation.)
- `void RequestClose()`: The user asks to close the window (its close button).
- `void RequestFrame()`: (Inherited documentation.)
- `void RequestFrameAfter(TimeSpan delay)`: (Inherited documentation.)
- `void Resize(Size size, float scale)`: Resizes the surface and then reports the change, as a platform does.
- `void Scroll(Point point, float deltaX, float deltaY, bool precise = true)`: Scrolls by a delta in logical pixels at a point. Precise by default, as a trackpad reports, so the delta applies at once; a wheel notch (`precise` false) glides over several frames.
- `void Scroll(in ScrollEvent scrollEvent)`: Delivers a scroll (wheel or touchpad) event.
- `void SetAlwaysOnTop(bool alwaysOnTop)`: (Inherited documentation.)
- `void SetAppearance(bool isDark)`: (Inherited documentation.)
- `void SetBackdrop(in Backdrop backdrop)`: (Inherited documentation.)
- `void SetContentSize(Size size)`: (Inherited documentation.)
- `void SetCursor(CursorShape cursor)`: (Inherited documentation.)
- `void SetFocused(bool focused)`: The window gains or loses keyboard focus.
- `void SetFrameRateHint(FrameRateCategory category, float framesPerSecond)`: (Inherited documentation.)
- `void SetKeyboardInsets(Edges insets)`: Updates `TestWindow.KeyboardInsets` and raises `IWindowEvents.OnSafeAreaChanged` when changed.
- `void SetMaterial(in MaterialRequest request)`: (Inherited documentation.)
- `void SetOccluded(bool occluded)`: The system reports that nothing of the window can be seen (covered, on another desktop, its application in the background), or that it can be seen again, as its notice would: the core has done what the change asks before this returns. Raw: nothing else runs; see `UITest.WindowOccluded`.
- `void SetPosition(Point position)`: (Inherited documentation.)
- `void SetSafeAreaInsets(Edges insets)`: Updates `TestWindow.SafeAreaInsets` and raises `IWindowEvents.OnSafeAreaChanged` when changed.
- `void SetSizeLimits(Size minimum, Size maximum)`: (Inherited documentation.)
- `void SetState(WindowState state)`: (Inherited documentation.)
- `void SetTextInput(in TextInputState state)`: (Inherited documentation.)
- `void SetTitle(string title)`: (Inherited documentation.)
- `void SetVisible(bool visible)`: (Inherited documentation.)
- `void SetWindowButtonsOffset(Point offset)`: (Inherited documentation.)
- `void ShowSoftKeyboard()`: (Inherited documentation.)
- `void SimulateRendererReset()`: Simulates a lost device: the renderer's textures lose their contents (`TestRenderer.LoseContents`) and the window reports it (`IWindowEvents.OnRendererReset`), as a platform does after its renderer moved to a new device. The core writes everything it draws again in the next frame.
- `void SimulateRendererResetAtNextUpload()`: As `TestWindow.SimulateRendererReset`, but at the renderer's next texture upload, in the middle of whatever frame makes it: the rest of that frame draws from textures the core has not written again yet.
- `void TouchCancel(Point point, uint id = 1)`: The system takes a finger away (it became a system gesture): what it began ends without a tap.
- `void TouchDown(Point point, uint id = 1, int tapCount = 1)`: A finger lands at a point. Each finger down at the same time has its own `id`, kept until it lifts; `tapCount` is its place in a series of taps, as the platform counts them (2 for the second tap of a double tap).
- `void TouchMove(Point point, uint id = 1)`: A finger that is down moves to a point.
- `void TouchUp(Point point, uint id = 1, int tapCount = 1)`: A finger lifts at a point.
- `void Type(string text)`: Delivers committed text, as typing or an input method does.
- `void Up(Point point, PointerButton button = PointerButton.Primary, int clickCount = 1, KeyModifiers modifiers = KeyModifiers.None)`: Releases a pointer button at a point.
- `void UserMoves(Point position)`: The user moves the window.
- `void UserSetsState(WindowState state)`: The user maximises, restores or minimises the window: the change is reported.
- `void Wait(TimeSpan duration, int limit = 400)`: Lets time pass: delivers pending frames, then every delayed frame that falls due within `duration`, at its moment, with the frames that follow it, then moves the clock to the end.


## TextureContents

`sealed class TextureContents`

A texture's size, format and contents: rows top to bottom, tightly packed.

**Constructors**

None that is public or protected.

**Properties**

- `PixelSize Size { get; }`: The size in texels.
- `TextureFormat Format { get; }`: The pixel format: one byte per texel for `TextureFormat.Alpha8`, four otherwise.
- `VideoPixelFormat VideoFormat { get; }`: How a video texture's frames are written.
- `bool IsExternal { get; }`: Whether this texture tracks an external zero-copy surface.
- `bool IsVideo { get; }`: Whether this is a video texture.
- `byte[] Pixels { get; }`: The texels as last uploaded, rows top to bottom, tightly packed in `TextureContents.Format`; a video texture's last frame converted to RGBA. Empty for an external surface, whose texels are read where they are (`Testing.SoftwareSurface`).


## UITest

`sealed class UITest : IDisposable`

One window of a Fuju application under test, on a `Testing.TestPlatform`: no operating system window opens. Mount a component (`UITest.Mount`), a window description (`UITest.Mount`) or run a whole application (`UITest.Run`); then act as a user would (`UITest.Click`, `UITest.Type`, `UITest.Press`), say what the window should then show (`UITest.Expect`), control time and asynchronous work, change the environment, and capture what is drawn.

**Constructors**

None that is public or protected.

**Properties**

- `AccessibleElement Accessibility { get; }`: The window's semantic tree as a screen reader sees it, read after running until idle: roles, names, states, values and bounds. The first read builds the tree, as an assistive technology's first question does; from then on it is kept current.
- `IReadOnlyList<Announcement> Announcements { get; }`: Every message the application announced (`AppWindow.Announce`, `WindowHost.Announce`) since the window opened, in order, with its urgency. The tree (`UITest.Accessibility`) holds only the latest, as a `SemanticRole.Status` element named by it, and only once the tree has been read, as a screen reader hears only what is said while it listens.
- `LayoutDirection Direction { get; set; }`: The window's layout direction; setting it lays the window out again and runs until idle.
- `ManualTimeProvider Time { get; }`: A clock for code under test that takes a `System.TimeProvider`; moved together with the frames' time. It is `TestOptions.Time` when the test gave one, so that code made before the test exists (a component that takes its clock in its constructor) can be given the same clock; see `UITest.Mount`.
- `MaterialSupport MaterialSupport { get; set; }`: How much of a system material the platform draws behind popups (`TestOptions.MaterialSupport`, none by default); setting it tells every window, as turning the system's transparency effects off or on does, and runs until idle.
- `Node Root { get; }`: The root of the tree.
- `Node? FocusedNode { get; }`: The node that has focus, or `null`.
- `RecordingPaintSink Sink { get; }`: The window's recording paint sink, when `TestOptions.PaintsIntoSink` is `true`.
- `Scene Scene { get; }`: The scene of the last frame.
- `Size Size { get; set; }`: The window's content size in logical pixels; setting it resizes the window as a user would, then runs until idle.
- `SystemAppearance Appearance { get; set; }`: The system appearance the platform reports (dark, high contrast, reduced motion, accent); setting it notifies the window and runs until idle.
- `TestFilePicker? OpenFilePicker { get; }`: The oldest file picker that is up in any window of the platform, or `null`.
- `TestPlatform Platform { get; }`: The test platform the window runs on: its windows, posted work, clipboard and screens.
- `TestRenderer Renderer { get; }`: The window's renderer: the last scene, counts, texture contents.
- `TestWindow Window { get; }`: The platform window, for raw events.
- `Theme Theme { get; }`: The window's theme.
- `TimeSpan Now { get; }`: The time of the frames, from zero at mount.
- `WindowHost Host { get; }`: The core's window: its tree, theme, focus, direction.
- `bool HasAssistiveTechnology { get; set; }`: Whether an assistive technology reads the window: what `AppWindow.HasAssistiveTechnology` tells the application. Setting it attaches one, or takes it away, as the system would, and runs until idle. It is `false` at first, and reading `UITest.Accessibility` does not change it.
- `bool Suspended { get; set; }`: Whether the system has suspended the application; setting it suspends or resumes it (the computer going to sleep, a browser freezing the page), then runs until idle. `AppLifecycle.State` is `AppState.Suspended` meanwhile.
- `bool WindowFocused { get; set; }`: Whether the window has keyboard focus; setting it sends the window to the background or brings it back, then runs until idle.
- `bool WindowOccluded { get; set; }`: Whether the system reports that nothing of the window can be seen; setting it occludes the window or brings it back (the application to the background on a phone, a tab hidden in a browser), then runs until idle. The window's `AppWindow.IsOnScreen` and the application's `AppLifecycle.State` follow.
- `float Scale { get; set; }`: Device pixels per logical pixel; setting it moves the window to a display of that scale, then runs until idle.

**Methods**

- `AccessibleElement FindAccessible(SemanticRole role, string? name = null)`: The one accessible element with a role and, if given, a name.
- `AccessibleElement? AccessibleElementOf(Node node)`: The accessible element of a node: its own, or, for a control that is no element itself, the element of the node that stands in for it (`Node.SemanticStandIn`: a number box's field, an expander's header, a tab view's tab list), which carries the control's state and test identifier. `null` if neither is exposed.
- `DragEffects DragAndDrop(Node source, Node target, KeyModifiers modifiers = KeyModifiers.None)`: Drags a drag source (`.DragSource(...)`) onto a node of the window, as a user does: presses on the source, moves past the drag threshold, which starts the system drag, then carries the drag to the target's centre and drops it there, and tells the source what the drop did. Runs until idle after each step.
- `DragEffects DragAndDrop(string sourceTestId, string targetTestId, KeyModifiers modifiers = KeyModifiers.None)`: Drags the drag source with a test identifier onto the node with another, as `UITest.DragAndDrop` does.
- `DragEffects Drop(Node target, TestDragData data, DragEffects allowed = DragEffects.Copy | DragEffects.Move | DragEffects.Link, KeyModifiers modifiers = KeyModifiers.None)`: Drags data from another application into the window, over a node's centre, and drops it there, then runs until idle.
- `DragEffects Drop(string testId, TestDragData data, DragEffects allowed = DragEffects.Copy | DragEffects.Move | DragEffects.Link, KeyModifiers modifiers = KeyModifiers.None)`: Drags data from another application over the node with a test identifier and drops it there, as `UITest.Drop` does.
- `DragEffects DropFiles(Node target, params StorageItem[] items)`: Drops files and folders from another application onto a node, such as `Testing.TestFile`s, then runs until idle.
- `DragEffects DropFiles(Node target, params string[] paths)`: Drops files from another application (a file manager) onto a node, then runs until idle.
- `DragEffects DropFiles(string testId, params StorageItem[] items)`: Drops files and folders from another application onto the node with a test identifier, as `UITest.DropFiles` does.
- `DragEffects DropFiles(string testId, params string[] paths)`: Drops files from another application onto the node with a test identifier, as `UITest.DropFiles` does.
- `DragEffects DropText(Node target, string text)`: Drops text from another application onto a node, then runs until idle.
- `DragEffects DropText(string testId, string text)`: Drops text from another application onto the node with a test identifier, as `UITest.DropText` does.
- `Expectation Expect(Node node)`: What the test expects of a node it has found: `ui.Expect(ui.FindByText("Sign in")).IsEnabled()`.
- `Expectation Expect(string testId)`: What the test expects of the node with a test identifier: `ui.Expect("welcome").HasText("Welcome, Ada")`. The node is found when a member of the `Testing.Expectation` is called, so the node need not exist yet, and `ui.Expect("error").IsAbsent()` expects that it does not.
- `Expectation ExpectText(string text)`: What the test expects of the one text node whose content is exactly `text`, as `UITest.FindByText` finds it: `ui.ExpectText("Saved").IsVisible()`. The node is found when a member of the `Testing.Expectation` is called, so the text need not be shown yet, and `ui.ExpectText("No results").IsAbsent()` expects that no text node shows it.
- `Image Capture()`: Runs until idle and draws the window's last frame through the capture renderer (the software renderer unless `TestOptions.CreateRenderer` gives another): premultiplied RGBA at the window's pixel size.
- `List<AccessibleElement> FindAllAccessible(SemanticRole role)`: Every accessible element with a role, in tree order, as a screen reader sees them now.
- `List<Node> FindAll(Func<Node, bool> predicate)`: Every node that satisfies a predicate, in tree order (depth first, parents before children).
- `List<Node> FindAllByRole(SemanticRole role)`: The nodes of every accessible element with a role, in tree order: `ui.FindAllByRole(SemanticRole.CheckBox)`.
- `List<T> FindAll<T>() where T : Node`: Every node of a type, in tree order.
- `List<TextNode> FindAllContainingText(string text)`: Every text node whose content contains `text`, in tree order.
- `MaterialRequest MaterialOf(PopupNode popup)`: The material the platform was last asked to show behind an open popup's content: which material, behind which rounded rectangle of the popup's surface, at which opacity. Default (a solid backdrop) when the popup asked for none or the platform offers none.
- `Node Find(Func<Node, bool> predicate, string? description = null)`: The one node that satisfies a predicate.
- `Node FindByLabel(string label)`: The node of the one control a screen reader names `label`: by its own name (`CheckBox("Agree", ...)`, `.AccessibleName("Volume")`) or its label's (`.LabelledBy(label)`). Text that only reads as itself is not a control: find it with `UITest.FindByText`.
- `Node FindByRole(SemanticRole role, string? name = null)`: The node of the one accessible element with a role and, if given, a name: `ui.Click(ui.FindByRole(SemanticRole.Button, "Sign in"))`. It finds a control by what a screen reader calls it, whatever nodes it is made of.
- `Node FindByTestId(string id)`: The one node with a test identifier (the `TestId` modifier).
- `Node? TryFind(Func<Node, bool> predicate)`: The node that satisfies a predicate, or `null`.
- `NodeQuery Within(Node container)`: Finds inside one container only: `ui.Within(card).FindByText("Delete")` finds the "Delete" of that card when other parts of the window have one too.
- `NodeQuery Within(string testId)`: Finds inside the one node with a test identifier: `ui.Within("message:25").FindByRole(SemanticRole.Button, "Delete")` finds the delete button of that message, by role, label or text, as each message has one. Queries nest (`ui.Within("page").Within("card")`).
- `T Await<T>(Task<T> task, TimeSpan? timeout = null)`: Runs the window until a task has completed, then returns its result (or throws its exception).
- `T Find<T>() where T : Node`: The one node of a type.
- `T Find<T>(Func<T, bool> predicate) where T : Node`: The one node of a type that satisfies a predicate.
- `T FindByTestId<T>(string id) where T : Node`: The one node of a type with a test identifier. It fails when the identifier is on more than one node, whatever their types: picking the one of the right type would hide the clash.
- `TestFilePicker AnswerFilePicker(params StorageItem[] items)`: Answers the file picker that is up (the oldest, if several) by choosing these items, such as `Testing.TestFile`s and `Testing.TestFolder`s, then runs until idle.
- `TestFilePicker AnswerFilePicker(params string[] paths)`: Answers the file picker that is up (the oldest, if several) as the user would, by choosing these paths, then runs until idle. A save picker's file is written before this returns.
- `TestFilePicker CancelFilePicker()`: Cancels the file picker that is up (the oldest, if several) as the user would, then runs until idle.
- `TextNode FindByText(string text)`: The one text node whose content is exactly `text`.
- `TimeSpan RunAnimations(TimeSpan? limit = null)`: Moves time forward until no animation or transition runs.
- `bool Focus(Node node)`: Moves focus to a node directly (as a program does with `Node.Focus`), then runs until idle.
- `bool Focus(string testId)`: Moves focus to the node with a test identifier, as `UITest.Focus` does.
- `bool PerformAccessibilityAction(AccessibleElement element, SemanticAction action)`: Asks an element to perform an action as an assistive technology would, then runs until idle; whether it was handled.
- `bool PerformAccessibilityAction(AccessibleElement element, in SemanticActionRequest request)`: Asks an element to perform an action with its data (a value to set, a selection), then runs until idle; whether it was handled.
- `bool PerformAccessibilityAction(AccessibleElement element, string customAction)`: Runs one of an element's custom actions, found by its name ("Delete"), as an assistive technology would, then runs until idle; whether it was handled.
- `bool Press(Key key, KeyModifiers modifiers = KeyModifiers.None)`: Presses and releases a key with modifiers, then runs until idle. Returns whether the press was handled.
- `bool PressShortcut(Key key, KeyModifiers extra = KeyModifiers.None)`: Presses the platform's standard shortcut for a key: `Ctrl` or `Cmd` (`TestOptions.PrimaryModifier`) with it.
- `bool Tab(bool backward = false)`: Presses `Tab` (or `Shift+Tab`) to move focus, then runs until idle.
- `static Point CenterOf(Node node)`: The centre of a node in logical window coordinates, as of the last layout.
- `static Rect BoundsOf(Node node)`: A node's rectangle in logical window coordinates, as of the last layout.
- `static UITest Mount(Func<ManualTimeProvider, Node> content, Size size, TestOptions? options = null)`: Opens a window of a size on content that takes the test's clock, and runs it until idle.
- `static UITest Mount(Func<ManualTimeProvider, Node> content, TestOptions? options = null)`: Opens a window of the default size on content that takes the test's clock, and runs it until idle: for a component that takes a `System.TimeProvider` in its constructor, `UITest.Mount(time => new Stopwatch(time))`. The clock is `UITest.Time`, which `UITest.AdvanceTime` moves with the frames.
- `static UITest Mount(Func<Node> content, Size size, TestOptions? options = null)`: Opens a window of a size on content and runs it until idle.
- `static UITest Mount(Func<Node> content, TestOptions? options = null)`: Opens a window of the default size (`Window.DefaultSize`) on content and runs it until idle.
- `static UITest Mount(Window window, TestOptions? options = null)`: Opens a window from its description (as an application's `MainWindow` returns it) and runs it until idle.
- `static void Run(App app, Action<UITest> script, TestOptions? options = null)`: Runs an application with `App.Run` on a test platform: its main window opens, the script drives it, and when the script returns the event loop ends and the application closes its windows, as when a user quits. Unhandled errors of asynchronous work reach the application's `OnUnhandledException`, as they would in production; by default that rethrows them, which fails the test.
- `void AdvanceTime(TimeSpan by)`: Moves time forward: delivers a frame every `TestOptions.FrameInterval` while the window asks for frames, advancing animations, and moves `UITest.Time` along, firing its timers; then runs until idle.
- `void AssertMatchesReference(string name, int tolerance = 1, int allowedPixels = 0, string callerFile = "")`: Captures the window and fails unless it matches a reference image within a tolerance; see `Testing.ImageComparison` for how missing references and updates are handled.
- `void Audit()`: Checks the window as it is now for what every window should hold, and fails naming each node that does not: a test identifier is on one node only; andevery control a user operates (a button, a link, a check box, a switch, a radio button, a slider, a text field, a combo box, a tab, a menu item) and every graphic a user explores (a chart, a data point, a marker) has a name a screen reader can say, its own or its label's;no element offers two custom actions under one name, which a screen reader could not tell apart;every error, warning or remark on text (a `Accessibility.TextAnnotation` of those kinds) has a note that says what it is; andwhere a window has several landmarks of one kind (navigation regions, side panels, search regions), each has a name of its own, by which a screen reader's list of landmarks tells them apart. Call it on each screen the application has, in the state worth checking: one line guards them against a later change that drops a name or repeats an identifier. The items of a set (the messages of a list, the cards of a board) each take an identifier of their own, made from what identifies the item (`.TestId("message:" + message.Id)`), and the parts of an item are found within it by role, label or text: `ui.Within("message:25").FindByRole(SemanticRole.Button, "Delete")`, `ui.Within("message:25").ExpectText("Draft").IsVisible()`. An identifier repeated in every item would be on several nodes. Each failure locates its nodes on its own: each node an identifier is repeated on, and each unnamed control, by its node (and the start of its text, or its role), its bounds in the window and the nearest nodes around it with a test identifier or a name.
- `void Await(Task task, TimeSpan? timeout = null)`: Runs the window until a task has completed, then rethrows its exception, if any.
- `void Check(Node node)`: Turns a control on, as a user does, unless it is on already: a check box, a switch, a toggle button, a radio button. The test says what it wants the control to be, not whether to click.
- `void Check(string testId)`: Turns the control with a test identifier on, as `UITest.Check` does.
- `void Click(Node node)`: Clicks a node as a user would: scrolls it into view if it is out of view inside a scrolling container, moves the pointer to its centre, presses and releases the primary button, then runs until idle. Fails if the node is not where a user could click it even then (hidden, outside the window, or covered by another node there). Hovering, the other clicks, dragging from a node, scrolling over one and typing into one reach their node the same way.
- `void Click(string testId)`: Clicks the node with a test identifier, as `UITest.Click` does.
- `void Collapse(Node node)`: Collapses a control, as a user does, unless it is collapsed already.
- `void Collapse(string testId)`: Collapses the control with a test identifier, as `UITest.Collapse` does.
- `void Commit(string text)`: Delivers a whole string as committed text, as an input method commits a composition or a paste of typed text would: no key presses, so nothing that listens to keys (type-ahead, shortcuts) sees it. Then runs until idle.
- `void Dispose()`: Closes the window (when the test opened it), tears its tree down and lets the next test start.
- `void DoubleClick(Node node)`: Clicks a node twice in quick succession (click counts 1 and 2).
- `void DoubleClick(string testId)`: Double-clicks the node with a test identifier, as `UITest.DoubleClick` does.
- `void DoubleTap(Node node)`: Taps a node twice in quick succession (tap counts 1 and 2), then runs until idle.
- `void DoubleTap(string testId)`: Double-taps the node with a test identifier, as `UITest.DoubleTap` does.
- `void Drag(Node from, Node to, int steps = 8)`: Drags from one node's centre to another's.
- `void Drag(Node from, Point to, int steps = 8)`: Drags from a node's centre to a point in window coordinates: press there, move in `steps` equal steps, release at the end; then runs until idle.
- `void Drag(string fromTestId, Point to, int steps = 8)`: Drags from the node with a test identifier to a point in window coordinates, as `UITest.Drag` does.
- `void Drag(string fromTestId, string toTestId, int steps = 8)`: Drags from the node with a test identifier to the node with another, as `UITest.Drag` does.
- `void Expand(Node node)`: Expands a control, as a user does, unless it is expanded already: an expander, a tree item, a combo box.
- `void Expand(string testId)`: Expands the control with a test identifier, as `UITest.Expand` does.
- `void Fill(Node node, string text)`: Makes a text field hold exactly `text`, as a user who replaces what is there: clicks it, selects everything, and types the text (deletes, for an empty text). `UITest.Type` adds to what the field holds.
- `void Fill(string testId, string text)`: Makes the text field with a test identifier hold exactly `text`, as `UITest.Fill` does.
- `void Hover(Node node)`: Moves the pointer over a node's centre and runs until idle.
- `void Hover(string testId)`: Moves the pointer over the node with a test identifier, as `UITest.Hover` does.
- `void LongPress(Node node)`: Presses and holds a node with a finger: lands on its centre, stays still for the system's long-press time (`SystemAppearance.LongPressMilliseconds`, 500 ms where unreported) and one frame more, as time moves (`UITest.AdvanceTime`), then lifts; runs until idle. What a held finger asks for (a context menu, a tooltip) is shown by the time it lifts.
- `void LongPress(string testId)`: Presses and holds the node with a test identifier with a finger, as `UITest.LongPress` does.
- `void Pinch(Node node, float scale, float spread = 100f, int steps = 8, float rotation = 0f)`: Pinches over a node with two fingers: they land on either side of its centre, `spread` logical pixels apart along the horizontal, move apart (or together) one frame later just far enough to be a pinch, move on in `steps` steps one frame apart until they are `scale` times as far apart as when the pinch started (above 1 spreads them, a zoom in; below 1 brings them together, a zoom out) and have turned `rotation` radians round their centre (above 0 clockwise), and lift; then runs until idle. The pinch's last scale is `scale` and its last rotation `rotation`.
- `void Pinch(string testId, float scale, float rotation = 0f)`: Pinches over the node with a test identifier, as `UITest.Pinch` does.
- `void RightClick(Node node)`: Clicks a node with the secondary button.
- `void RightClick(string testId)`: Clicks the node with a test identifier with the secondary button, as `UITest.RightClick` does.
- `void RunUntil(Func<bool> condition, TimeSpan? timeout = null)`: Runs as `UITest.RunUntilIdle` does until a condition holds, waiting for work other threads post.
- `void RunUntilIdle()`: Runs posted work and delivers frames until there is neither. Waits for work started with `Background.Run` on this UI thread, including work finishing after unmount (`Background.PendingCount`). Frames are delivered at `UITest.Now` without advancing time. A running animation does not keep this going.
- `void Scroll(Node node, float deltaX, float deltaY)`: Scrolls over a node's centre by a delta in logical pixels (positive y moves content up, as a wheel turned towards the user does), then runs until idle.
- `void Scroll(string testId, float deltaX, float deltaY)`: Scrolls over the node with a test identifier, as `UITest.Scroll` does.
- `void Select(Node node, string option)`: Chooses the item named `option` in a control, as a user does: opens a combo box and clicks the item in its list; clicks the radio button of a group, the segment of a segmented control, the tab of a tab view or selector bar, the item of a list. Does nothing when that item is chosen already.
- `void Select(string testId, string option)`: Chooses the item named `option` in the control with a test identifier, as `UITest.Select` does.
- `void SetThemeMode(ThemeMode mode)`: Chooses light, dark or the system's choice for the application (`AppTheme.Mode`; restored when the test is disposed), then runs until idle.
- `void SetValue(Node node, double value)`: Sets a control's number as assistive technology does (its `SetValue` action): a slider, a number box. The control applies its own range and step, so read the result with `Expectation.HasValue`. To drive it as a hand does, `UITest.Drag` a slider or `UITest.Fill` a number box.
- `void SetValue(string testId, double value)`: Sets the number of the control with a test identifier, as `UITest.SetValue` does.
- `void Swipe(Node from, float deltaX, float deltaY, int steps = 8)`: Swipes a finger from a node's centre by a distance in logical pixels: lands, moves in `steps` equal steps one frame apart, and lifts at the end; then runs until idle. A swipe over a scrolling container pans it with the finger (a swipe up moves the content up), and one fast enough flings it on afterwards, as time moves (`UITest.RunAnimations` lets it come to rest).
- `void Swipe(string testId, float deltaX, float deltaY)`: Swipes a finger from the node with a test identifier, as `UITest.Swipe` does.
- `void Tap(Node node)`: Taps a node with a finger: lands on its centre and lifts there at once, then runs until idle.
- `void Tap(string testId)`: Taps the node with a test identifier with a finger, as `UITest.Tap` does.
- `void Type(Node node, string text)`: Clicks a node to focus it, then types text into it.
- `void Type(string testId, string text)`: Clicks the node with a test identifier, then types text into it, after what it holds, as `UITest.Type` does.
- `void Type(string text)`: Types text as a keyboard does, then runs until idle: for each character a key press goes to the focused node (with `Shift` for a capital letter), and if nothing handled the press the character arrives as text input, as the system's text handling delivers it. A text field gets the text; a list, tree, menu or combo box that searches by typed characters (type-ahead) gets the presses. Line breaks and other control characters arrive as text only. Typing a whole string at once, as an input method commits it, is `UITest.Commit`.
- `void Uncheck(Node node)`: Turns a control off, as a user does, unless it is off already: a check box, a switch, a toggle button.
- `void Uncheck(string testId)`: Turns the control with a test identifier off, as `UITest.Uncheck` does.
- `void Unhover()`: Moves the pointer out of the window and runs until idle.
- `void WarnMemory(bool critical = false)`: The system warns that memory is short (`AppLifecycle.MemoryWarning`), then runs until idle.


## UITestException

`sealed class UITestException : Exception`

A failed expectation of Fuju.Testing: a node that was not found, a click on a node that something else covers, a capture that differs from its reference image, work that never finished. Test frameworks report it as a failed test like any other exception.

**Constructors**

- `UITestException(string message)`: Creates the exception.
- `UITestException(string message, Exception innerException)`: Creates the exception with the exception that caused it.
