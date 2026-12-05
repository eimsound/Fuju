# `Fuju.Typography`

Generated from Fuju by `tools/docs/ApiReference.cs`; do not edit. [All namespaces](README.md)

| Type | Summary |
|---|---|
| [`ColorGlyphBitmap`](#colorglyphbitmap) | A rasterised colour glyph: premultiplied RGBA pixels and where they sit relative to the glyph origin, all in device pixels, with the conventions of `Typography.GlyphBitmap`. |
| [`FontDescriptor`](#fontdescriptor) | Describes the font an application asks for. |
| [`FontFaceInfo`](#fontfaceinfo) | What a font file says about one of its faces: its family names, weight and slant. |
| [`FontId`](#fontid) | Identifies a font face known to a text system. |
| [`FontMetrics`](#fontmetrics) | The vertical metrics of a face at a size, in logical pixels. |
| [`GlyphBitmap`](#glyphbitmap) | A rasterised glyph: an 8-bit coverage mask and where it sits relative to the glyph origin; or, for a colour glyph, `GlyphBitmap.ColorGlyph`, the word that the glyph is drawn by `ITextSystem.RasterizeColorGlyph` instead. |
| [`GlyphBuffer`](#glyphbuffer) | A growable list of shaped glyphs that `ITextSystem.ShapeRun` appends to. The core owns it and reuses it, so shaping into it allocates nothing once it has grown to the size of the text. |
| [`ITextSystem`](#itextsystem) | Font matching, shaping and glyph rasterisation. Each platform supplies its own implementation on its native text stack, or on the bundled one where the platform has none. |
| [`ShapedGlyph`](#shapedglyph) | One positioned glyph of a shaped line. |
| [`ShapedLine`](#shapedline) | The result of shaping one line of text. |
| [`ShapingRun`](#shapingrun) | One run for `ITextSystem.ShapeRun`: a range of a paragraph in one font, size and direction. |

## ColorGlyphBitmap

`readonly struct ColorGlyphBitmap`

A rasterised colour glyph: premultiplied RGBA pixels and where they sit relative to the glyph origin, all in device pixels, with the conventions of `Typography.GlyphBitmap`.

**Constructors**

- `ColorGlyphBitmap(int width, int height, int left, int top, byte[] pixels, bool usesForeground = false)`: Creates a colour glyph bitmap.

**Properties**

- `bool UsesForeground { get; }`: Whether the pixels depend on the foreground colour passed to `ITextSystem.RasterizeColorGlyph`: the glyph has a layer or a colour stop in "the text colour" (palette index `0xFFFF` of the COLR table). When it is false, the caller may draw the result in every text colour.
- `byte[]? Pixels { get; }`: Tightly packed rows, top to bottom, of premultiplied red, green, blue and alpha bytes in the sRGB transfer curve (the layout of `TextureFormat.Rgba8Premultiplied`); `Width * Height * 4` bytes.
- `int Height { get; }`: The height, in device pixels.
- `int Left { get; }`: The offset from the glyph origin to the left edge, in device pixels.
- `int Top { get; }`: The offset from the baseline to the top edge, in device pixels; negative is above.
- `int Width { get; }`: The width, in device pixels. Zero for a glyph with nothing to draw.


## FontDescriptor

`readonly struct FontDescriptor : IEquatable<FontDescriptor>`

Describes the font an application asks for.

**Constructors**

- `FontDescriptor(string? Family = null, int Weight = 400, bool Italic = false)`: Creates a font description.

**Properties**

- `bool Italic { get; init; }`: Whether an italic face is wanted.
- `int Weight { get; init; }`: The weight on the usual 100 to 900 scale; 400 is regular. Zero also means regular, because `default(FontDescriptor)` and `new FontDescriptor()` carry a weight of zero.
- `string? Family { get; init; }`: The family name, or `null` for the system's interface font.

**Methods**

- `bool Equals(FontDescriptor other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(FontDescriptor left, FontDescriptor right)`: Whether two descriptions differ.
- `static bool operator ==(FontDescriptor left, FontDescriptor right)`: Whether two descriptions are equal.


## FontFaceInfo

`readonly struct FontFaceInfo : IEquatable<FontFaceInfo>`

What a font file says about one of its faces: its family names, weight and slant.

**Constructors**

- `FontFaceInfo(int Index, string Family, string LegacyFamily, int Weight, bool Italic, bool IsVariable)`: Describes a face.

**Properties**

- `bool IsVariable { get; init; }`: Whether the face has variation axes (an `fvar` table).
- `bool Italic { get; init; }`: Whether the face is italic or oblique (`OS/2.fsSelection`, else `head.macStyle`).
- `int Index { get; init; }`: The face's index in its file: 0, or its position in a collection.
- `int Weight { get; init; }`: The weight class (`OS/2.usWeightClass`), 1 to 1000; 400 is regular.
- `string Family { get; init; }`: The typographic family name (`name` ID 16, else ID 1); empty in the default value.
- `string LegacyFamily { get; init; }`: The family name of the weight, width and slope model (`name` ID 21, else ID 1); often `FontFaceInfo.Family`; empty in the default value.

**Methods**

- `bool Equals(FontFaceInfo other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static FontFaceInfo[] Read(ReadOnlySpan<byte> data)`: Reads the faces of a font file: OpenType or TrueType (`.otf`, `.ttf`) or a collection of them (`.ttc`, `.otc`). Compressed web fonts (WOFF, WOFF2) are not read.

**Operators**

- `static bool operator !=(FontFaceInfo left, FontFaceInfo right)`: Whether two descriptions differ.
- `static bool operator ==(FontFaceInfo left, FontFaceInfo right)`: Whether two descriptions are equal.


## FontId

`readonly struct FontId : IEquatable<FontId>`

Identifies a font face known to a text system.

**Constructors**

- `FontId(int Value)`: Wraps a text system's face number.

**Properties**

- `int Value { get; init; }`: The text system's number for the face.

**Methods**

- `bool Equals(FontId other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(FontId left, FontId right)`: Whether two ids differ.
- `static bool operator ==(FontId left, FontId right)`: Whether two ids are equal.


## FontMetrics

`readonly struct FontMetrics : IEquatable<FontMetrics>`

The vertical metrics of a face at a size, in logical pixels.

**Constructors**

- `FontMetrics(float Ascent, float Descent, float LineGap, float UnderlineOffset, float UnderlineThickness, float StrikethroughOffset, float StrikethroughThickness)`: Creates font metrics.

**Properties**

- `float Ascent { get; init; }`: The distance from the baseline to the top of the line box, positive.
- `float CapHeight { get; init; }`: The height of the capital letters above the baseline; zero when the font gives none.
- `float Descent { get; init; }`: The distance from the baseline to the bottom of the line box, positive.
- `float LineGap { get; init; }`: The extra space the font asks for between lines (its leading); zero or more.
- `float StrikethroughOffset { get; init; }`: The distance from the baseline up to the centre of a strikethrough line.
- `float StrikethroughThickness { get; init; }`: The thickness of a strikethrough line.
- `float UnderlineOffset { get; init; }`: The distance from the baseline down to the centre of an underline.
- `float UnderlineThickness { get; init; }`: The thickness of an underline.
- `float XHeight { get; init; }`: The height of the lowercase letters without ascenders above the baseline; zero when the font gives none.

**Methods**

- `bool Equals(FontMetrics other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(FontMetrics left, FontMetrics right)`: Whether two sets of metrics differ.
- `static bool operator ==(FontMetrics left, FontMetrics right)`: Whether two sets of metrics are equal.


## GlyphBitmap

`readonly struct GlyphBitmap`

A rasterised glyph: an 8-bit coverage mask and where it sits relative to the glyph origin; or, for a colour glyph, `GlyphBitmap.ColorGlyph`, the word that the glyph is drawn by `ITextSystem.RasterizeColorGlyph` instead.

**Constructors**

- `GlyphBitmap(int width, int height, int left, int top, byte[] coverage)`: Creates a glyph bitmap.

**Properties**

- `bool IsColor { get; }`: Whether the glyph is a colour glyph (an emoji, say): it has no coverage mask, and is drawn from `ITextSystem.RasterizeColorGlyph` in its own colours.
- `byte[] Coverage { get; }`: Tightly packed rows of coverage, top to bottom; `Width * Height` bytes, none in the default value.
- `int Height { get; }`: The height of the mask, in device pixels.
- `int Left { get; }`: The offset from the glyph origin to the left edge of the mask, in device pixels.
- `int Top { get; }`: The offset from the baseline to the top edge of the mask, in device pixels; negative is above.
- `int Width { get; }`: The width of the mask, in device pixels. Zero for glyphs with no ink, such as a space.
- `static GlyphBitmap ColorGlyph { get; }`: What `ITextSystem.RasterizeGlyph` returns for a colour glyph: no mask, and `GlyphBitmap.IsColor` set, so that the caller draws the glyph from `ITextSystem.RasterizeColorGlyph`.


## GlyphBuffer

`sealed class GlyphBuffer`

A growable list of shaped glyphs that `ITextSystem.ShapeRun` appends to. The core owns it and reuses it, so shaping into it allocates nothing once it has grown to the size of the text.

**Constructors**

- `GlyphBuffer()`: Creates an empty buffer.
- `GlyphBuffer(int capacity)`: Creates an empty buffer with room for a number of glyphs.

**Properties**

- `ReadOnlySpan<ShapedGlyph> Glyphs { get; }`: The glyphs held, in the order they were added.
- `ReadOnlySpan<float> RunWidths { get; }`: The advance width each run reported, in order.
- `int Count { get; }`: The number of glyphs held.
- `int RunCount { get; }`: The number of runs ended with `GlyphBuffer.EndRun`.

**Methods**

- `void Add(in ShapedGlyph glyph)`: Appends a glyph.
- `void Clear()`: Forgets every glyph and run, keeping the storage.
- `void EndRun(float width)`: Ends the run whose glyphs were just added, recording its advance width.
- `void Reserve(int additional)`: Makes room for a number of further glyphs, so that adding them does not grow the buffer one step at a time.


## ITextSystem

`interface ITextSystem`

Font matching, shaping and glyph rasterisation. Each platform supplies its own implementation on its native text stack, or on the bundled one where the platform has none.

**Methods**

- `ColorGlyphBitmap RasterizeColorGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX, Color foreground)`: Rasterises a colour glyph, one for which `ITextSystem.RasterizeGlyph` returned `GlyphBitmap.ColorGlyph`, to premultiplied colour pixels in its own colours: as the platform's own text stack draws it.
- `FontId ResolveFont(in FontDescriptor descriptor)`: Finds the face that best matches a description. Never fails; falls back to the system font.
- `FontMetrics GetFontMetrics(FontId font, float size)`: The metrics of a face at a size, in logical pixels.
- `GlyphBitmap RasterizeGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX)`: Rasterises one glyph to a coverage mask.
- `void AddFont(ReadOnlySpan<byte> data)`: Makes the faces of an application's font available to `ITextSystem.ResolveFont`, for this process only: an OpenType or TrueType file (`.otf`, `.ttf`) or a collection (`.ttc`, `.otc`), whole, in memory.
- `void ShapeRun(ReadOnlySpan<char> text, in ShapingRun run, GlyphBuffer output)`: Shapes one run of text: one requested font and size, one bidirectional level.


## ShapedGlyph

`struct ShapedGlyph`

One positioned glyph of a shaped line.

**Fields**

- `FontId Font`: The font the glyph comes from. Differs from the requested font where fallback was needed.
- `float X`: The horizontal position of the glyph origin relative to the line origin, in logical pixels.
- `float Y`: The vertical position of the glyph origin relative to the baseline, positive downwards.
- `int Cluster`: The UTF-16 index in the source text of the first character this glyph represents.
- `ushort Glyph`: The glyph index inside that font.


## ShapedLine

`sealed class ShapedLine`

The result of shaping one line of text.

**Constructors**

- `ShapedLine(ShapedGlyph[] glyphs, float width, float ascent, float descent)`: Creates a shaped line.

**Properties**

- `ShapedGlyph[] Glyphs { get; }`: The glyphs in visual order.
- `float Ascent { get; }`: The distance from the baseline to the top of the line, in logical pixels.
- `float Descent { get; }`: The distance from the baseline to the bottom of the line, in logical pixels.
- `float Width { get; }`: The advance width of the line, in logical pixels.


## ShapingRun

`readonly struct ShapingRun : IEquatable<ShapingRun>`

One run for `ITextSystem.ShapeRun`: a range of a paragraph in one font, size and direction.

**Constructors**

- `ShapingRun(int Start, int Length, FontId Font, float Size, byte BidiLevel, string? Language = null)`: Creates a run.

**Properties**

- `FontId Font { get; init; }`: The requested face.
- `bool IsRightToLeft { get; }`: Whether the run reads right to left: its level is odd.
- `byte BidiLevel { get; init; }`: The resolved bidirectional level; odd is right to left.
- `float Size { get; init; }`: The font size, in logical pixels.
- `int Length { get; init; }`: The number of UTF-16 code units in the run.
- `int Start { get; init; }`: The run's first character, as an index into the paragraph.
- `string? Language { get; init; }`: The language of the text, a BCP 47 tag with hyphens (`"ja"`, `"zh-Hans"`, `"en-GB"`), or `null` when nothing states one.

**Methods**

- `bool Equals(ShapingRun other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(ShapingRun left, ShapingRun right)`: Whether two runs differ.
- `static bool operator ==(ShapingRun left, ShapingRun right)`: Whether two runs are equal.
