# `Fuju.Typography`

Generated from Fuju by `tools/docs/ApiReference.cs`; do not edit. [All namespaces](README.md)

| Type | Summary |
|---|---|
| [`ColorGlyphBitmap`](#colorglyphbitmap) | A rasterised colour glyph: premultiplied RGBA pixels and where they sit relative to the glyph origin, all in device pixels, with the conventions of `Typography.GlyphBitmap`. |
| [`FontDescriptor`](#fontdescriptor) | Describes the font an application asks for. |
| [`FontFaceInfo`](#fontfaceinfo) | What a font file says about one of its faces: its family names, weight and slant. |
| [`FontFeature`](#fontfeature) | One OpenType feature setting: a feature's four-character tag (`"tnum"`, `"liga"`, `"ss01"`) and the value it is set to. Zero turns a feature off, one turns it on, and a larger value picks an alternate where the feature offers several (`"salt"`, `"cv01"`). |
| [`FontFeatures`](#fontfeatures) | A set of OpenType feature settings, at most one per tag, applied when text is shaped: what CSS's `font-feature-settings` and `font-variant-*` say. Immutable; compared by content. |
| [`FontId`](#fontid) | Identifies a font face known to a text system. |
| [`FontMetrics`](#fontmetrics) | The vertical metrics of a face at a size, in logical pixels. |
| [`FontVariation`](#fontvariation) | One setting of a variable font's axis: the axis's four-character tag (`"wght"`, `"wdth"`, `"opsz"`, `"slnt"`, `"ital"`, or a font's own uppercase one) and the value, in the axis's own units. |
| [`FontVariations`](#fontvariations) | A set of axis settings for variable fonts, at most one per axis: what CSS's `font-variation-settings` says. Immutable; compared by content. |
| [`GlyphBitmap`](#glyphbitmap) | A rasterised glyph: an 8-bit coverage mask and where it sits relative to the glyph origin; or, for a colour glyph, `GlyphBitmap.ColorGlyph`, the word that the glyph is drawn by `ITextSystem.RasterizeColorGlyph` instead. |
| [`GlyphBuffer`](#glyphbuffer) | A growable list of shaped glyphs that `ITextSystem.ShapeRun` appends to. The core owns it and reuses it, so shaping into it allocates nothing once it has grown to the size of the text. |
| [`ITextSystem`](#itextsystem) | Font matching, shaping and glyph rasterisation. Each platform supplies its own implementation on its native text stack, or on the bundled one where the platform has none. |
| [`OpticalSizing`](#opticalsizing) | Whether a variable font's optical size follows the text's size: CSS's `font-optical-sizing`. |
| [`ShapedGlyph`](#shapedglyph) | One positioned glyph of a shaped line. |
| [`ShapedLine`](#shapedline) | The result of shaping one line of text. |
| [`ShapingRun`](#shapingrun) | One run for `ITextSystem.ShapeRun`: a range of a paragraph in one font, size and direction. |
| [`TextSource`](#textsource) | A text as paragraphs: where the core's layout, text boundaries and caret movement read text from. A document kept in another form (a rope, a list of lines, a rich text model) implements it to be laid out and stepped through without becoming one string. |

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

- `FontDescriptor(string? Family = null, int Weight = 400, bool Italic = false, FontVariations? Variations = null, OpticalSizing OpticalSizing = OpticalSizing.Auto)`: Creates a font description.

**Properties**

- `FontVariations? Variations { get; init; }`: Settings of a variable face's axes, or `null` for none: each applies to a face that has the axis, clamped to its range, and wins over what `FontDescriptor.Weight`, `FontDescriptor.Italic` and `FontDescriptor.OpticalSizing` put on the same axis (`wght`; `ital` and `slnt`; `opsz`).
- `OpticalSizing OpticalSizing { get; init; }`: Whether a variable face's optical size axis (`opsz`) follows the font size (the default), or stays at the face's default. A text system that honours `OpticalSizing.Auto` sets the axis from the size it is given in each call, so one face id serves every size.
- `bool Italic { get; init; }`: Whether an italic face is wanted.
- `int Weight { get; init; }`: The weight on the usual 100 to 900 scale; 400 is regular. Zero also means regular, because `default(FontDescriptor)` and `new FontDescriptor()` carry a weight of zero.
- `string? Family { get; init; }`: The family name, or `null` for the system's interface font. The generic names `"sans-serif"`, `"serif"` and `"monospace"` (`FontFamily.SansSerif` and the others) stand for the system's own family of each kind (see `ITextSystem.ResolveFont`).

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


## FontFeature

`readonly struct FontFeature : IEquatable<FontFeature>`

One OpenType feature setting: a feature's four-character tag (`"tnum"`, `"liga"`, `"ss01"`) and the value it is set to. Zero turns a feature off, one turns it on, and a larger value picks an alternate where the feature offers several (`"salt"`, `"cv01"`).

**Constructors**

- `FontFeature(string tag, int value = 1)`: Creates a feature setting.
- `FontFeature(uint tag, int value)`: Creates a feature setting from a tag packed into an integer, first character in the high byte.

**Properties**

- `int Value { get; }`: The value: 0 off, 1 on, more for an alternate.
- `string TagName { get; }`: The tag as its four characters. Allocates.
- `uint Tag { get; }`: The feature's tag, first character in the high byte.

**Methods**

- `bool Equals(FontFeature other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(FontFeature left, FontFeature right)`: Whether two settings differ.
- `static bool operator ==(FontFeature left, FontFeature right)`: Whether two settings are equal.


## FontFeatures

`sealed class FontFeatures : IEquatable<FontFeatures>`

A set of OpenType feature settings, at most one per tag, applied when text is shaped: what CSS's `font-feature-settings` and `font-variant-*` say. Immutable; compared by content.

**Constructors**

None that is public or protected.

**Properties**

- `ReadOnlySpan<FontFeature> Settings { get; }`: The settings, sorted by tag.
- `bool IsEmpty { get; }`: Whether the set has no settings.
- `int Count { get; }`: The number of settings.
- `static FontFeatures AllPetiteCaps { get; }`: Petite capitals for every letter (`pcap` and `c2pc`).
- `static FontFeatures AllSmallCaps { get; }`: Small capitals for every letter (`smcp` and `c2sc`).
- `static FontFeatures CaseSensitiveForms { get; }`: Forms of punctuation suited to capitals (`case`): brackets, dashes and colons raised to their height.
- `static FontFeatures ContextualHalfWidthSpacing { get; }`: Half-width punctuation where two full-width marks meet (`chws`), as CSS's `text-spacing-trim` does with fonts that have the feature: `」「` and `。」` close up, while a lone mark keeps its full width.
- `static FontFeatures DiagonalFractions { get; }`: Fractions with a diagonal bar (`frac`): `1/2` drawn as one fraction.
- `static FontFeatures DiscretionaryLigatures { get; }`: Discretionary ligatures (`dlig`), which a font keeps for display.
- `static FontFeatures Empty { get; }`: No settings: the shaper's defaults.
- `static FontFeatures HalfWidthPunctuation { get; }`: Half-width forms of the full-width punctuation (`halt`), everywhere.
- `static FontFeatures HistoricalLigatures { get; }`: Historical ligatures (`hlig`).
- `static FontFeatures LiningFigures { get; }`: Figures of capital height (`lnum`).
- `static FontFeatures NoCommonLigatures { get; }`: No common ligatures (`liga` and `clig` off): `fi` stays two glyphs.
- `static FontFeatures NoContextualAlternates { get; }`: No contextual alternates (`calt` off): no glyph changes with its neighbours, as programming fonts' arrows do.
- `static FontFeatures NoKerning { get; }`: No kerning (`kern` off): every pair of characters keeps its glyphs' own advances.
- `static FontFeatures NoLigatures { get; }`: No ligatures and no contextual alternates (`liga`, `clig`, `dlig`, `hlig` and `calt` off), as CSS's `font-variant-ligatures: none`: every character keeps a glyph of its own, as code editors want. Required ligatures (`rlig`, as Arabic's lam-alef) stay.
- `static FontFeatures OldStyleFigures { get; }`: Old-style figures (`onum`), which rise and descend as lowercase letters do.
- `static FontFeatures Ordinals { get; }`: Ordinal forms (`ordn`): the raised letters of `1st` and `2ª`.
- `static FontFeatures PetiteCaps { get; }`: Petite capitals for the lowercase letters (`pcap`).
- `static FontFeatures ProportionalAlternateWidths { get; }`: Proportional widths for the full-width characters (`palt`), as Japanese display type sets kana.
- `static FontFeatures ProportionalFigures { get; }`: Figures of their own widths (`pnum`), as in running text.
- `static FontFeatures SlashedZero { get; }`: A zero with a slash or dot (`zero`), told apart from the letter O.
- `static FontFeatures SmallCaps { get; }`: Small capitals for the lowercase letters (`smcp`).
- `static FontFeatures StackedFractions { get; }`: Fractions with a horizontal bar (`afrc`).
- `static FontFeatures Subscript { get; }`: Subscript forms (`subs`) of the characters the font has them for.
- `static FontFeatures Superscript { get; }`: Superscript forms (`sups`) of the characters the font has them for.
- `static FontFeatures TabularFigures { get; }`: Figures of one width (`tnum`), so that columns of numbers line up and changing numbers keep their place.
- `static FontFeatures TitlingCaps { get; }`: Titling capitals (`titl`), drawn for large sizes.
- `static FontFeatures Unicase { get; }`: Unicase forms (`unic`): capitals and lowercase letters of one height.

**Methods**

- `FontFeatures With(FontFeatures? overrides)`: The settings of this set and of `overrides`, the latter's value winning where both set a tag. Returns one of the two when the other adds nothing, so combining allocates only when it makes something new.
- `bool Equals(FontFeatures? other)`: (Inherited documentation.)
- `int ValueOf(string tag)`: The value of a tag, or -1 when the set does not set it.
- `int ValueOf(uint tag)`: The value of a tag packed into an integer, or -1 when the set does not set it.
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static FontFeatures CharacterVariant(int number, int value = 1)`: Character variant `number` (`cv01` to `cv99`): one character's alternates.
- `static FontFeatures Of(params scoped ReadOnlySpan<FontFeature> settings)`: Makes a set of settings; where two set the same tag, the later wins.
- `static FontFeatures Of(string tag, int value = 1)`: A set of one setting.
- `static FontFeatures StylisticAlternates(int value = 1)`: Stylistic alternates (`salt`); a value above one picks among several.
- `static FontFeatures StylisticSet(int number)`: Stylistic set `number` (`ss01` to `ss20`), a font's own set of alternate glyphs.

**Operators**

- `static FontFeatures operator +(FontFeatures left, FontFeatures right)`: The settings of both, the right one's value winning where both set a tag: `FontFeatures.With`.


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


## FontVariation

`readonly struct FontVariation : IEquatable<FontVariation>`

One setting of a variable font's axis: the axis's four-character tag (`"wght"`, `"wdth"`, `"opsz"`, `"slnt"`, `"ital"`, or a font's own uppercase one) and the value, in the axis's own units.

**Constructors**

- `FontVariation(string tag, float value)`: Creates an axis setting.
- `FontVariation(uint tag, float value)`: Creates an axis setting from a tag packed into an integer, first character in the high byte.

**Properties**

- `float Value { get; }`: The value, in the axis's units.
- `string TagName { get; }`: The tag as its four characters. Allocates.
- `uint Tag { get; }`: The axis's tag, first character in the high byte.

**Methods**

- `bool Equals(FontVariation other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(FontVariation left, FontVariation right)`: Whether two settings differ.
- `static bool operator ==(FontVariation left, FontVariation right)`: Whether two settings are equal.


## FontVariations

`sealed class FontVariations : IEquatable<FontVariations>`

A set of axis settings for variable fonts, at most one per axis: what CSS's `font-variation-settings` says. Immutable; compared by content.

**Constructors**

None that is public or protected.

**Properties**

- `ReadOnlySpan<FontVariation> Settings { get; }`: The settings, sorted by tag.
- `bool IsEmpty { get; }`: Whether the set has no settings.
- `int Count { get; }`: The number of settings.
- `static FontVariations Empty { get; }`: No settings: each face's defaults.

**Methods**

- `FontVariations With(FontVariations? overrides)`: The settings of this set and of `overrides`, the latter's value winning where both set an axis. Returns one of the two when the other adds nothing.
- `bool Equals(FontVariations? other)`: (Inherited documentation.)
- `float? ValueOf(string tag)`: The value of an axis, or `null` when the set does not set it.
- `float? ValueOf(uint tag)`: The value of an axis whose tag is packed into an integer, or `null` when the set does not set it.
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static FontVariations Of(params scoped ReadOnlySpan<FontVariation> settings)`: Makes a set of settings; where two set the same axis, the later wins.
- `static FontVariations Of(string tag, float value)`: A set of one setting.
- `static FontVariations OpticalSize(float points)`: The optical size axis (`opsz`), in points: the size the glyphs are drawn for, whatever size they are set at.
- `static FontVariations Slant(float degrees)`: The slant axis (`slnt`), in degrees; negative leans to the right, as italics do.
- `static FontVariations Weight(float weight)`: The weight axis (`wght`), 1 to 1000: a weight between the named ones, such as 450.
- `static FontVariations Width(float percent)`: The width axis (`wdth`), in percent of the normal width: 75 is condensed, 125 expanded.

**Operators**

- `static FontVariations operator +(FontVariations left, FontVariations right)`: The settings of both, the right one's value winning where both set an axis: `FontVariations.With`.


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


## OpticalSizing

`enum OpticalSizing : byte`

Whether a variable font's optical size follows the text's size: CSS's `font-optical-sizing`.

**Fields**

- `Auto = 0`: The optical size axis (`opsz`) of a face that has one is set to the font size, in points (a logical pixel counts as a point), so small text gets the sturdier forms and large text the finer ones the font draws for them. The default, as in CSS and Core Text.
- `None = 1`: The optical size axis stays at the face's default (or what `Typography.FontVariations` set).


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

- `ShapingRun(int Start, int Length, FontId Font, float Size, byte BidiLevel, string? Language = null, FontFeatures? Features = null)`: Creates a run.

**Properties**

- `FontFeatures? Features { get; init; }`: OpenType feature settings for the run, or `null` for none: each turns a feature on or off, or picks an alternate, over what the shaper applies by default (`kern`, `liga`, `calt`, `clig` and the script's required features stay on unless a setting turns them off).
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


## TextSource

`abstract class TextSource`

A text as paragraphs: where the core's layout, text boundaries and caret movement read text from. A document kept in another form (a rope, a list of lines, a rich text model) implements it to be laid out and stepped through without becoming one string.

**Constructors**

- `protected TextSource()`: Creates a source.

**Properties**

- `abstract int ParagraphCount { get; }`: The number of paragraphs; at least one (an empty text is one empty paragraph).
- `int TotalLength { get; }`: The length of the whole text.

**Methods**

- `abstract ReadOnlySpan<char> ParagraphText(int paragraph)`: A paragraph's text, without its separator, over storage that stays as it is until the text changes.
- `abstract int ParagraphStart(int paragraph)`: The index of a paragraph's first character in the whole text.
- `abstract int SeparatorLength(int paragraph)`: The length of the separator after a paragraph: 0 for the last, 2 for CR LF, else 1.
- `static bool IsSeparator(char c)`: Whether a character separates paragraphs: CR, LF, VT, FF, NEL, LS or PS.
- `virtual int ParagraphOf(int index)`: The paragraph holding a whole-text index; an index at a separator belongs to the paragraph it ends. The default searches `TextSource.ParagraphStart` by halves; a source with an index of its own answers faster.
