# `Fuju.Typography`

Generated from Fuju by `tools/docs/ApiReference.cs`; do not edit. [All namespaces](README.md)

| Type | Summary |
|---|---|
| [`ColorGlyphBitmap`](#colorglyphbitmap) | A rasterised colour glyph: premultiplied RGBA pixels and where they sit relative to the glyph origin, all in device pixels, with the conventions of `Typography.GlyphBitmap`. |
| [`FontDescriptor`](#fontdescriptor) | Describes the font an application asks for. |
| [`FontFaceInfo`](#fontfaceinfo) | What a font file says about one of its faces: its family names, style name, weight and slant. |
| [`FontFeature`](#fontfeature) | One OpenType feature setting: a feature's four-character tag (`"tnum"`, `"liga"`, `"ss01"`) and the value it is set to. Zero turns a feature off, one turns it on, and a larger value picks an alternate where the feature offers several (`"salt"`, `"cv01"`). |
| [`FontFeatures`](#fontfeatures) | A set of OpenType feature settings, at most one per tag, applied when text is shaped: what CSS's `font-feature-settings` and `font-variant-*` say. Immutable; compared by content. |
| [`FontId`](#fontid) | Identifies a font face known to a text system. |
| [`FontMetrics`](#fontmetrics) | The vertical metrics of a face at a size, in logical pixels. |
| [`FontResolution`](#fontresolution) | Resolves a face for a node of one's own, as text nodes resolve theirs. |
| [`FontVariation`](#fontvariation) | One setting of a variable font's axis: the axis's four-character tag (`"wght"`, `"wdth"`, `"opsz"`, `"slnt"`, `"ital"`, or a font's own uppercase one) and the value, in the axis's own units. |
| [`FontVariations`](#fontvariations) | A set of axis settings for variable fonts, at most one per axis: what CSS's `font-variation-settings` says. Immutable; compared by content. |
| [`GlyphBitmap`](#glyphbitmap) | A rasterised glyph: an 8-bit coverage mask and where it sits relative to the glyph origin; or, for a colour glyph, `GlyphBitmap.ColorGlyph`, the word that the glyph is drawn by `ITextSystem.RasterizeColorGlyph` instead. |
| [`GlyphBuffer`](#glyphbuffer) | A growable list of shaped glyphs that `ITextSystem.ShapeRun` appends to. The core owns it and reuses it, so shaping into it allocates nothing once it has grown to the size of the text. |
| [`GlyphCorrection`](#glyphcorrection) | What a renderer does to the coverage of a glyph's mask before it blends the glyph's colour, so that text of every colour has the weight the platform's own text stack gives it: a contrast enhancement and an alpha correction that depend on the colour the glyph is drawn in. |
| [`ITextSystem`](#itextsystem) | Font matching, shaping and glyph rasterisation. Each platform supplies its own implementation on its native text stack, or on the bundled one where the platform has none. |
| [`InheritedFont`](#inheritedfont) | The font a node's text inherits, resolved: what a text node at its place would be drawn in, from the node's own modifiers, its ancestors' (`.FontFamily(...)`, `.FontSize(...)`, `.TextStyle(...)`, `.FontFeatures(...)` and the others) and the theme's default text style. A node that lays out text of its own (an editor written on `Typography.TextLayout`) takes it from `Node.ResolveInheritedFont`. |
| [`LayoutLine`](#layoutline) | One line of a laid-out paragraph (`ParagraphLayout.Lines`): the characters it shows and its metrics. Indices are relative to the paragraph; x is relative to the line's left end (`TextLayout.LineLeft`), y to the paragraph's top. |
| [`OpticalSizing`](#opticalsizing) | Whether a variable font's optical size follows the text's size: CSS's `font-optical-sizing`. |
| [`ParagraphLayout`](#paragraphlayout) | One paragraph of a `Typography.TextLayout`, shaped and broken into lines (`TextLayout.Paragraph`): bidirectional levels, runs of one style and level shaped through the text system, lines, their visual runs and glyphs, and the geometry editing needs within the paragraph (caret positions, hit testing, range extents). Indices are relative to the paragraph, x to a line's left end and y to the paragraph's top; the `Typography.TextLayout` gives each paragraph's place. |
| [`ParagraphOptions`](#paragraphoptions) | A paragraph's own formatting in a `Typography.TextLayout`, over the layout's: alignment, indents, the space above and below it, line height and direction (`TextSource.ParagraphOptions`). The default leaves everything to the layout, so that a rich text editor's paragraphs can be centred, indented as list items and spaced apart in one layout. |
| [`ShapedGlyph`](#shapedglyph) | One positioned glyph of a shaped line. |
| [`ShapedLine`](#shapedline) | The result of shaping one line of text. |
| [`ShapingRun`](#shapingrun) | One run for `ITextSystem.ShapeRun`: a range of a paragraph in one font, size and direction. |
| [`StyleSpan`](#stylespan) | A stretch of a paragraph in one font, size and set of font features: what a `Typography.TextSource` gives `Typography.TextLayout` for each paragraph (`TextSource.ParagraphStyles`), in paragraph-local indices. |
| [`TextAffinity`](#textaffinity) | Which side of an index a caret belongs to where one index is two places on the screen: the end of a wrapped line and the start of the next. |
| [`TextBottomEdge`](#textbottomedge) | Where the box of a text ends below its last line (`.TextEdges(...)`, `TextLayoutOptions.BottomEdge`). |
| [`TextLayout`](#textlayout) | A text of one or more paragraphs laid out, as the core's text nodes and text boxes lay theirs out: each paragraph a `Typography.ParagraphLayout` (bidirectional text, shaping with font fallback, line breaking by UAX #14, tabs, grapheme clusters as caret stops), stacked, with the line limit applied across them, alignment, the geometry queries an editor needs in whole-text indices (carets, hit tests, range rectangles), caret movement in visual order, and painting. |
| [`TextLayoutOptions`](#textlayoutoptions) | What a `Typography.TextLayout` lays its text out with besides the text and its styles: the font of text no span covers, the direction, and how lines are broken. |
| [`TextPosition`](#textposition) | A caret's place in a laid-out text: an index in whole-text UTF-16 code units, and the side it belongs to at a wrap (`Typography.TextAffinity`), as `NSTextSelection`'s affinity and Flutter's `TextPosition` carry it. |
| [`TextSource`](#textsource) | A text as paragraphs: where the core's layout, text boundaries and caret movement read text from. A document kept in another form (a rope, a list of lines, a rich text model) implements it to be laid out and stepped through without becoming one string. |
| [`TextSpacingTrim`](#textspacingtrim) | Whether the blank half of full-width Chinese and Japanese punctuation is taken out where two marks meet, as CSS's `text-spacing-trim` says it: set on a node (`.TextSpacingTrim(...)`) for its text and the text inside it, or in a `Typography.TextLayoutOptions`. |
| [`TextStroke`](#textstroke) | A line drawn along the outline of text's glyphs: its colour, its width, and whether it is drawn over the glyphs' fill or under it. Set on a text node (`.TextStroke(...)`) or a span (`TextSpan.Stroke`). |
| [`TextTopEdge`](#texttopedge) | Where the box of a text starts above its first line (`.TextEdges(...)`, `TextLayoutOptions.TopEdge`), as CSS's `text-box-trim` and `text-box-edge`, or WinUI's `TextLineBounds`, say it. |
| [`VisualRun`](#visualrun) | A visual run of a line (`ParagraphLayout.RunsOf`): characters of one style and one bidirectional level, with their glyphs (`ParagraphLayout.GlyphsOf`). A line's runs are in visual order, left to right. |

## ColorGlyphBitmap

`readonly struct ColorGlyphBitmap`

A rasterised colour glyph: premultiplied RGBA pixels and where they sit relative to the glyph origin, all in device pixels, with the conventions of `Typography.GlyphBitmap`.

**Constructors**

- `ColorGlyphBitmap(int width, int height, float left, float top, byte[] pixels, bool usesForeground = false)`: Creates a colour glyph bitmap.

**Properties**

- `bool UsesForeground { get; }`: Whether the pixels depend on the foreground colour passed to `ITextSystem.RasterizeColorGlyph`: the glyph has a layer or a colour stop in "the text colour" (palette index `0xFFFF` of the COLR table). When it is false, the caller may draw the result in every text colour.
- `byte[]? Pixels { get; }`: Tightly packed rows, top to bottom, of premultiplied red, green, blue and alpha bytes in the sRGB transfer curve (the layout of `TextureFormat.Rgba8Premultiplied`); `Width * Height * 4` bytes.
- `float Left { get; }`: The offset from the glyph origin to the left edge, in device pixels. A fraction where the system drew the picture beside where the glyph's origin puts it (Core Text draws a bitmap glyph on whole pixels): the caller draws the pixels that far from the origin, and so the glyph where it belongs.
- `float Top { get; }`: The offset from the baseline to the top edge, in device pixels; negative is above. A fraction as `ColorGlyphBitmap.Left` may be.
- `int Height { get; }`: The height, in device pixels.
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
- `string? StyleName { get; init; }`: The face's style name as its font names it, such as `"Bold Italic"` or `"SemiBold Condensed"`, or `null`: the typographic subfamily name (name ID 17, else 2), or a variable font's named instance, compared without regard to case. A face of the family with this name is chosen where the text system finds one; otherwise `FontDescriptor.Weight`, `FontDescriptor.Italic` and `FontDescriptor.Variations` choose, which `FontDescriptor.FromStyleName` sets from the name's words.

**Methods**

- `bool Equals(FontDescriptor other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static FontDescriptor FromStyleName(string? family, string? styleName)`: A description of the face a family's style name names, as a document that records fonts by family and style gives it (a Lottie text layer's `fFamily` and `fStyle`): the name itself, and the weight, slant and width its words give, for a family without a face of that name. The words are those of OpenType's and CSS's names, in any case, with or without spaces: `Thin` or `Hairline` 100, `ExtraLight` or `UltraLight` 200, `Light` 300, `SemiLight` 350, `Regular`, `Normal`, `Book` or `Roman` 400, `Medium` 500, `SemiBold` or `DemiBold` 600, `Bold` 700, `ExtraBold` or `UltraBold` 800, `Black` or `Heavy` 900, `ExtraBlack` 950; `Italic` and `Oblique`; `UltraCondensed` 50 % to `UltraExpanded` 200 % on the `wdth` axis (`Narrow` is condensed, `Wide` and `Extended` expanded).

**Operators**

- `static bool operator !=(FontDescriptor left, FontDescriptor right)`: Whether two descriptions differ.
- `static bool operator ==(FontDescriptor left, FontDescriptor right)`: Whether two descriptions are equal.


## FontFaceInfo

`readonly struct FontFaceInfo : IEquatable<FontFaceInfo>`

What a font file says about one of its faces: its family names, style name, weight and slant.

**Constructors**

- `FontFaceInfo(int Index, string Family, string LegacyFamily, int Weight, bool Italic, bool IsVariable)`: Describes a face.

**Properties**

- `bool IsVariable { get; init; }`: Whether the face has variation axes (an `fvar` table).
- `bool Italic { get; init; }`: Whether the face is italic or oblique (`OS/2.fsSelection`, else `head.macStyle`).
- `int Index { get; init; }`: The face's index in its file: 0, or its position in a collection.
- `int Weight { get; init; }`: The weight class (`OS/2.usWeightClass`), 1 to 1000; 400 is regular.
- `string Family { get; init; }`: The typographic family name (`name` ID 16, else ID 1); empty in the default value.
- `string LegacyFamily { get; init; }`: The family name of the weight, width and slope model (`name` ID 21, else ID 1); often `FontFaceInfo.Family`; empty in the default value.
- `string Style { get; init; }`: The face's style name (`name` ID 17, else ID 2), such as `"Bold Italic"` or `"SemiBold Condensed"`; empty when the file gives none (see `FontDescriptor.StyleName`).

**Methods**

- `FontVariations? NamedInstance(string? styleName)`: The axis values of the variable face's named instance (an `fvar` instance) whose style name is `styleName`, without regard to case, or `null` when it has none of that name.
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


## FontResolution

`static class FontResolution`

Resolves a face for a node of one's own, as text nodes resolve theirs.

**Methods**

- `static bool TryResolveFont(this ITextSystem textSystem, in FontDescriptor descriptor, out FontId font)`: Resolves a description through a text system, after giving the text system the fonts the application loaded (`FontFamily.FromResource` and the others), and tells whether its family was found.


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


## GlyphCorrection

`readonly struct GlyphCorrection`

What a renderer does to the coverage of a glyph's mask before it blends the glyph's colour, so that text of every colour has the weight the platform's own text stack gives it: a contrast enhancement and an alpha correction that depend on the colour the glyph is drawn in.

**Properties**

- `Vector4 GammaRatios { get; }`: The four coefficients of the alpha correction for the text gamma; zeros for none.
- `float Contrast { get; }`: The grayscale enhanced contrast, applied in full to dark text and not at all to light text; 0 for none.

**Methods**

- `float Apply(float coverage, Color foreground)`: The coverage to blend for a mask's coverage in a colour, as the renderers' shaders compute it.
- `static GlyphCorrection Create(float gamma, float contrast)`: The correction for a text gamma and an enhanced contrast.


## ITextSystem

`interface ITextSystem`

Font matching, shaping and glyph rasterisation. Each platform supplies its own implementation on its native text stack, or on the bundled one where the platform has none.

**Properties**

- `GlyphCorrection GlyphCorrection { get; }`: What the renderer does to a mask's coverage for the colour the glyph is drawn in; by default nothing. It does not change while the text system lives, and is part of every scene the core paints (`Scene.GlyphCorrection`).

**Methods**

- `ColorGlyphBitmap RasterizeColorGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX, float subpixelY, Color foreground)`: Rasterises a colour glyph, one for which `ITextSystem.RasterizeGlyph` returned `GlyphBitmap.ColorGlyph`, to premultiplied colour pixels in its own colours: as the platform's own text stack draws it.
- `FontId ResolveFont(in FontDescriptor descriptor)`: Finds the face that best matches a description. Never fails; falls back to the system font.
- `FontMetrics GetFontMetrics(FontId font, float size)`: The metrics of a face at a size, in logical pixels.
- `GlyphBitmap RasterizeGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX, float subpixelY, int tone)`: Rasterises one glyph to a coverage mask.
- `Task<ColorGlyphBitmap>? RasterizeColorGlyphAsync(FontId font, ushort glyph, float size, float scale, float subpixelX, float subpixelY, Color foreground)`: Rasterises a colour glyph on another thread, with the pixels of `ITextSystem.RasterizeColorGlyph`; for a system that takes so long over one that a screenful would hold up a frame.
- `bool AppendGlyphOutline(FontId font, ushort glyph, float size, PathBuilder path, in Matrix3x2 transform)`: Appends a glyph's outline to a path: the shape `ITextSystem.RasterizeGlyph` fills, as contours, for stroking it or using the text as a shape.
- `bool HasFamily(string family)`: Whether the text system has a family by a name, ignoring case: one the application added with `ITextSystem.AddFont` (by any of its names) or one installed, as `ITextSystem.ResolveFont` would find it.
- `int GetGlyphTone(Color foreground)`: Which of its masks of a glyph the platform draws in a colour: 0 for every colour by default. A text system whose platform changes a glyph's shape with the colour, as Core Graphics' font smoothing does, numbers those shapes; the core asks for the tone of each colour it draws text in, and `ITextSystem.RasterizeGlyph` for the masks of the tones used.
- `void AddFont(ReadOnlySpan<byte> data)`: Makes the faces of an application's font available to `ITextSystem.ResolveFont`, for this process only: an OpenType or TrueType file (`.otf`, `.ttf`) or a collection (`.ttc`, `.otc`), whole, in memory.
- `void ShapeRun(ReadOnlySpan<char> text, in ShapingRun run, GlyphBuffer output)`: Shapes one run of text: one requested font and size, one bidirectional level.


## InheritedFont

`readonly struct InheritedFont`

The font a node's text inherits, resolved: what a text node at its place would be drawn in, from the node's own modifiers, its ancestors' (`.FontFamily(...)`, `.FontSize(...)`, `.TextStyle(...)`, `.FontFeatures(...)` and the others) and the theme's default text style. A node that lays out text of its own (an editor written on `Typography.TextLayout`) takes it from `Node.ResolveInheritedFont`.

**Properties**

- `FontFamily? Family { get; }`: The families asked for, in order, or `null` for the system's interface font.
- `FontFeatures? Features { get; }`: The OpenType features of every level, the nearest winning per feature, or `null` for none.
- `FontId Font { get; }`: The face: the first family of `InheritedFont.Family` the system has, at `InheritedFont.Weight`, slant and axes.
- `FontVariations? Variations { get; }`: The settings of a variable face's axes, or `null` for none.
- `OpticalSizing OpticalSizing { get; }`: Whether a variable face's optical size follows the font size.
- `TextSpacingTrim SpacingTrim { get; }`: Whether adjacent full-width punctuation marks give up the blank between them (`.TextSpacingTrim(...)`).
- `bool IsItalic { get; }`: Whether the text is italic.
- `float LetterSpacing { get; }`: The space added after each character, in logical pixels.
- `float LineHeight { get; }`: The line height, in logical pixels, or NaN for the font's own.
- `float Size { get; }`: The size, in logical pixels.
- `int Weight { get; }`: The weight, on the 100 to 900 scale.
- `string? Language { get; }`: The language of the text (a BCP 47 tag), or `null` where none is set.

**Methods**

- `FontId FontWith(ITextSystem textSystem, int weight, bool italic)`: The face of the same family at another weight or slant, with the same axes: an editor's bold and italic runs, as a span's `Bold()` is to its text node.
- `TextLayoutOptions ToLayoutOptions()`: Layout options that lay text out as a text node here would: this font, size, line height, features, letter spacing, punctuation trimming and language; the caller sets the rest (the width, wrapping, the direction).


## LayoutLine

`struct LayoutLine`

One line of a laid-out paragraph (`ParagraphLayout.Lines`): the characters it shows and its metrics. Indices are relative to the paragraph; x is relative to the line's left end (`TextLayout.LineLeft`), y to the paragraph's top.

**Properties**

- `bool EndsWithLineBreak { get; }`: Whether a line break inside the paragraph ends the line: U+2028 LINE SEPARATOR, which a `Typography.TextSource` may keep in a paragraph's text, as its last character (before `LayoutLine.End`). It has no advance and draws nothing, and the caret stops before it, at the line's end, and after it, at the next line's start; never after it on this line, as at a wrap.
- `float Ascent { get; }`: How far the line's tallest run reaches above the baseline.
- `float Baseline { get; }`: The baseline, relative to the paragraph's top.
- `float Bottom { get; }`: The line's bottom, relative to the paragraph's top.
- `float Descent { get; }`: How far the line's deepest run reaches below the baseline.
- `float FullWidth { get; }`: The advance of everything on the line, trailing white space and ellipsis included.
- `float Height { get; }`: The line's height: its ascent and descent, or the line height asked for.
- `float Top { get; }`: The line's top, relative to the paragraph's top.
- `float TrailingWidth { get; }`: The advance of the trailing white space, which hangs past the aligned edge and is not aligned.
- `float Width { get; }`: The width that counts for alignment and measuring: without the trailing white space.
- `int ContentEnd { get; }`: One past the last character that belongs to the line; equals `LayoutLine.End` unless an ellipsis cut it short.
- `int End { get; }`: One past the last character shown, trailing white space included (before an ellipsis, where the line was cut).
- `int Start { get; }`: The first character.


## OpticalSizing

`enum OpticalSizing : byte`

Whether a variable font's optical size follows the text's size: CSS's `font-optical-sizing`.

**Fields**

- `Auto = 0`: The optical size axis (`opsz`) of a face that has one is set to the font size, in points (a logical pixel counts as a point), so small text gets the sturdier forms and large text the finer ones the font draws for them. The default, as in CSS and Core Text.
- `None = 1`: The optical size axis stays at the face's default (or what `Typography.FontVariations` set).


## ParagraphLayout

`sealed class ParagraphLayout`

One paragraph of a `Typography.TextLayout`, shaped and broken into lines (`TextLayout.Paragraph`): bidirectional levels, runs of one style and level shaped through the text system, lines, their visual runs and glyphs, and the geometry editing needs within the paragraph (caret positions, hit testing, range extents). Indices are relative to the paragraph, x to a line's left end and y to the paragraph's top; the `Typography.TextLayout` gives each paragraph's place.

**Constructors**

None that is public or protected.

**Properties**

- `ReadOnlySpan<LayoutLine> Lines { get; }`: The lines, top to bottom.
- `bool IsRightToLeft { get; }`: Whether the paragraph's base direction is right to left.
- `bool IsTruncated { get; }`: Whether `ParagraphLayout.Break` stopped before the end of the text (a line limit) or cut a line with an ellipsis.
- `float Height { get; }`: The height of all lines, with the space above and below the paragraph (`ParagraphOptions.SpaceBefore`, `ParagraphOptions.SpaceAfter`), which the first line's top and the last line's bottom leave.
- `float Width { get; }`: The width of the widest line, without trailing white space.
- `int Length { get; }`: The paragraph's length in code units, without its separator.
- `int LineCount { get; }`: The number of lines.

**Methods**

- `ReadOnlySpan<ShapedGlyph> GlyphsOf(in VisualRun run)`: A run's glyphs, positioned relative to the run's left edge on the baseline, each with the index of the character that starts its cluster (relative to the paragraph). Draw them with `PaintContext.DrawGlyphs` at the run's size.
- `ReadOnlySpan<VisualRun> RunsOf(in LayoutLine line)`: A line's visual runs, in visual order from left to right.
- `float CaretX(int lineIndex, int index)`: The caret's x position for a character index on a line, relative to the line's left end: the leading edge of the character at the index, or the trailing edge of the one before it when the index ends the line.
- `int GetRangeExtents(int lineIndex, int start, int end, Span<float> extents)`: The horizontal extents, on one line, covered by the characters from `start` to `end`, relative to the line's left end, left to right; adjacent extents are merged. A range in text of both directions covers several.
- `int HitTest(int lineIndex, float x)`: The caret stop nearest to an x position on a line: a grapheme boundary, relative to the paragraph. A wrapped line's end does not count the space it broke after, so that a click past it stays on the line.
- `int LineOf(int index, TextAffinity affinity = TextAffinity.Downstream)`: The line holding a character index: an index where one line ends and the next starts belongs to the next line, unless its affinity is `TextAffinity.Upstream`.
- `ref readonly LayoutLine LineAt(int index)`: A line.


## ParagraphOptions

`readonly struct ParagraphOptions : IEquatable<ParagraphOptions>`

A paragraph's own formatting in a `Typography.TextLayout`, over the layout's: alignment, indents, the space above and below it, line height and direction (`TextSource.ParagraphOptions`). The default leaves everything to the layout, so that a rich text editor's paragraphs can be centred, indented as list items and spaced apart in one layout.

**Properties**

- `TextAlignment? Alignment { get; init; }`: How the paragraph's lines are placed across the width, or null (the default) for `TextLayout.Alignment`.
- `TextDirection? Direction { get; init; }`: The paragraph's base direction, or null (the default) for the layout's (`TextLayoutOptions.Direction`). One given here also decides which side the indents and the alignment start from.
- `float EndIndent { get; init; }`: The space between the paragraph's lines and the end edge, in logical pixels.
- `float FirstLineIndent { get; init; }`: How much further the first line is indented than `ParagraphOptions.StartIndent`, in logical pixels; negative for a hanging indent, whose first line starts before the others.
- `float LineHeight { get; init; }`: The height of each of the paragraph's lines, in logical pixels, or zero (the default) for the layout's (`TextLayoutOptions.LineHeight`). A line holding a taller inline object still grows to fit it.
- `float SpaceAfter { get; init; }`: The space below the paragraph's last line, in logical pixels.
- `float SpaceBefore { get; init; }`: The space above the paragraph's first line, in logical pixels.
- `float StartIndent { get; init; }`: The space between the start edge and the paragraph's lines, in logical pixels: a list item's level, with its marker drawn in the space (a negative `ParagraphOptions.FirstLineIndent` takes the first line back into it).

**Methods**

- `bool Equals(ParagraphOptions other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(ParagraphOptions left, ParagraphOptions right)`: Whether two sets of options format a paragraph differently.
- `static bool operator ==(ParagraphOptions left, ParagraphOptions right)`: Whether two sets of options format a paragraph alike.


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


## StyleSpan

`readonly struct StyleSpan`

A stretch of a paragraph in one font, size and set of font features: what a `Typography.TextSource` gives `Typography.TextLayout` for each paragraph (`TextSource.ParagraphStyles`), in paragraph-local indices.

**Constructors**

- `StyleSpan(int start, int length, FontId font, float size, int style = 0)`: Creates a span.

**Properties**

- `FontFeatures? Features { get; init; }`: The OpenType feature settings the span is shaped with, or null for none.
- `FontId Font { get; init; }`: The font.
- `InlineAlignment ObjectAlignment { get; }`: Where an inline object sits on its line, vertically; `InlineAlignment.Baseline` for text.
- `bool IsObject { get; }`: Whether the span is an inline object (`StyleSpan.InlineObject`): its U+FFFC laid out as a box.
- `float LetterSpacing { get; init; }`: Space added after each character (each grapheme or shaped cluster), in logical pixels; zero for none.
- `float ObjectBaseline { get; }`: For an object on `InlineAlignment.Baseline`: how far below the object's top the text's baseline runs, in logical pixels (its height, for an object that stands on the baseline).
- `float ObjectHeight { get; }`: An inline object's height, in logical pixels; zero for text.
- `float ObjectWidth { get; }`: An inline object's width, in logical pixels; zero for text.
- `float Size { get; init; }`: The size, in logical pixels.
- `int End { get; }`: The index after the span's last character.
- `int Length { get; init; }`: The length, in UTF-16 code units.
- `int Start { get; init; }`: The first character, in the paragraph's text.
- `int Style { get; init; }`: The caller's index for colour and decorations; the layout only carries it through.

**Methods**

- `static StyleSpan InlineObject(int start, FontId font, float size, float width, float height, InlineAlignment alignment = InlineAlignment.Baseline, float baseline = float.NaN, int style = 0)`: A span that lays out one U+FFFC (OBJECT REPLACEMENT CHARACTER) as a box of a size, not as a glyph: an image, a formula or a control an editor draws in the text. The box takes part in line breaking as one unbreakable piece, which a line may break before and after, and the line it is on grows to fit it.


## TextAffinity

`enum TextAffinity : byte`

Which side of an index a caret belongs to where one index is two places on the screen: the end of a wrapped line and the start of the next.

**Fields**

- `Downstream = 0`: With the character after the index: at a wrap, the start of the next line. The default.
- `Upstream = 1`: With the character before the index: at a wrap, the end of the earlier line.


## TextBottomEdge

`enum TextBottomEdge : byte`

Where the box of a text ends below its last line (`.TextEdges(...)`, `TextLayoutOptions.BottomEdge`).

**Fields**

- `Baseline = 2`: At the baseline.
- `Line = 0`: At the line's bottom: the font's descent and the line height's share below it are inside the box. The default.
- `Text = 1`: At the font's descent: what a set line height adds below the last line is left out.


## TextLayout

`sealed class TextLayout`

A text of one or more paragraphs laid out, as the core's text nodes and text boxes lay theirs out: each paragraph a `Typography.ParagraphLayout` (bidirectional text, shaping with font fallback, line breaking by UAX #14, tabs, grapheme clusters as caret stops), stacked, with the line limit applied across them, alignment, the geometry queries an editor needs in whole-text indices (carets, hit tests, range rectangles), caret movement in visual order, and painting.

**Constructors**

- `TextLayout(TextSource source)`: Creates a layout of a text; nothing is laid out until `TextLayout.Layout`.

**Properties**

- `TextAlignment Alignment { get; set; }`: How lines are placed across `TextLayout.AlignWidth`, from the side `TextLayoutOptions.IsRightToLeft` says. `TextAlignment.Justify` stretches wrapped lines only after `TextLayout.UseJustification`.
- `TextSource Source { get; }`: The text laid out.
- `bool IsLazy { get; }`: Whether paragraphs are shaped only as they are needed (see `TextLayout.UseLazyShaping`).
- `bool IsTruncated { get; }`: Whether a line limit or an ellipsis left text out.
- `double ChangedTop { get; }`: How far down the last `TextLayout.Layout` left the lines as they were: everything drawn above this y is unchanged; infinity when it changed nothing. A layer drawn over part of the text repaints only when this reaches it.
- `double TotalHeight { get; }`: The height of every line laid out, in double precision: a lazily shaped document of a million lines is taller than a float can place to the pixel. Its paragraphs not yet shaped count at an estimate.
- `float AlignWidth { get; set; }`: The width lines are aligned in: the width of the box the text is shown in, usually `TextLayout.Width` or the width lines wrap at. Set before painting or hit testing; zero by default.
- `float Height { get; }`: The height of every line laid out (see `TextLayout.TotalHeight` for a tall text), less what `TextLayoutOptions.TopEdge` and `TextLayoutOptions.BottomEdge` leave out.
- `float Width { get; }`: The width of the widest line, without trailing white space.
- `int LineCount { get; }`: The number of lines laid out; with lazy shaping, those of the paragraphs shaped.
- `int ParagraphCount { get; }`: The number of paragraphs laid out: fewer than the source's when a line limit cut the text short.
- `int ShapedParagraphsKept { get; set; }`: With lazy shaping (`TextLayout.UseLazyShaping`), how many paragraphs outside the view range stay shaped: those asked for most recently, 512 by default. Beyond them, the least recently used are released (a paragraph's shaping is a few kilobytes) and keep their heights, so that no paragraph moves; one asked for again is shaped again. Fewer hold less memory; more spare shaping again the text scrolled back to, and a far paragraph asked for at each frame (a caret's or a selection's end out of view).

**Methods**

- `ParagraphLayout Paragraph(int index)`: A paragraph's layout; with lazy shaping (`TextLayout.UseLazyShaping`) it is shaped now if it is not yet. A lazy layout's paragraph is read until the next `TextLayout.Layout`, which may release it (`TextLayout.ShapedParagraphsKept`) and lay out another paragraph in the same object.
- `Rect CaretRect(TextPosition position, double originY = 0)`: The caret at a position: its x, and its line's top and height, in layout coordinates; zero wide. At a wrap, an upstream position's caret is at the end of the earlier line.
- `TextPosition HitTest(Point point, double originY = 0)`: The caret position nearest to a point: a grapheme boundary on the line the point's y is in (the first or last line above or below the text), upstream where it is a wrapped line's end.
- `TextPosition LineEnd(TextPosition position)`: The logical end of the line a position is on, as `End` moves on Windows: before the paragraph's separator on its last line, before the line break that ends a line inside the paragraph (`LayoutLine.EndsWithLineBreak`), and on a wrapped line after its trailing white space, upstream, so that the caret shows at the end of that line and not at the start of the next.
- `TextPosition LineStart(TextPosition position)`: The logical start of the line a position is on, as `Home` moves on Windows.
- `TextPosition MoveVisually(TextPosition from, bool right)`: One caret stop to the left or right on the screen, as an arrow key moves: on a line of one direction the next or previous grapheme boundary (a paragraph separator is one step), on a line that mixes directions the nearest caret position on that side by x, and past the line's last one on that side, a logical step into the neighbouring line.
- `bool AppendOutline(PathBuilder path, Point origin)`: Appends the outline of every glyph of the layout to a path, where `TextLayout.Paint` draws it: the text as a shape, to stroke, fill with a gradient, clip with or animate as one.
- `bool AppendOutlineAlongPath(PathBuilder target, PathMeasure path, float startOffset = 0f)`: Appends the outline of the layout's first line to a path, laid along another path: text on a curve, a circle, a wave. Fill or stroke the result with a colour or a brush as any path.
- `bool Layout(ITextSystem textSystem, in TextLayoutOptions options)`: Lays out what changed since the last call: shapes the paragraphs whose text, styles or shaping options changed, and breaks lines where the width or the line options changed.
- `bool TryGetObjectRect(int index, out Rect rect, double originY = 0)`: Where an inline object (`StyleSpan.InlineObject`) is drawn: its box, inside its padding, in layout coordinates, placed on its line by its alignment and mirrored with the text in a right-to-left line. False when the character at the index is not an object shown: not laid out as one, or left out by a line limit or an ellipsis.
- `bool TryMoveByDistance(TextPosition from, float x, double distance, out TextPosition to)`: The caret position a distance above or below the caret, nearest to an x, as page movement moves it (the distance a page's height). False, leaving `to` at `from`, where that falls outside the text.
- `bool TryMoveToLine(TextPosition from, float x, bool down, out TextPosition to)`: The caret position on the line above or below, nearest to an x: the goal an editor keeps while the caret moves up and down, so that it comes back to its column after a shorter line. The next line is the next by index, across paragraphs, whatever space lies between them (`ParagraphOptions.SpaceBefore`). False, leaving `to` at `from`, above the first line or below the last, where each convention decides (the Mac goes to the text's start or end, Windows stays).
- `double ParagraphTop(int index)`: Where a paragraph's first line starts, in double precision; see `TextLayout.TotalHeight`.
- `float LineLeft(ParagraphLayout paragraph, in LayoutLine line)`: The x of a line's left end after alignment within `TextLayout.AlignWidth`, inside the paragraph's indents (`TextSource.ParagraphOptions`).
- `int GetRangeLineRects(int start, int end, Span<Rect> rects, double originY = 0)`: The rectangles that cover a whole-text range, one for each line it is on, in layout coordinates and in text order: what `TextLayout.GetRangeRects` gives for the line, joined, from the leftmost of the range's stretches on it to the rightmost (on a line of both directions it can take in text between them that is outside the range), with the sliver past a paragraph's end where the range takes its separator. For whatever marks or follows a range line by line: an input method's or a screen reader's bounds, a comment beside a selection.
- `int GetRangeRects(int start, int end, Span<Rect> rects, double originY = 0)`: The rectangles that cover a whole-text range, line by line, in layout coordinates: a selection's highlight. A line of both directions gives a rectangle for each stretch of the range on it, left to right. A range that takes a paragraph's separator covers a sliver past the paragraph's end, on its end side, as selections show.
- `int ParagraphAtY(double y)`: The paragraph whose lines span a y position (clamped to the first and last).
- `int ParagraphOf(int index)`: The paragraph holding a whole-text index (a separator belongs to the paragraph it ends), among those laid out.
- `int ParagraphStart(int index)`: A paragraph's first character, in whole-text indices (the source's).
- `void EditParagraphs(int index, int removed, int inserted, int localStart)`: An edit replaced paragraphs `index` to `index` + `removed` with `inserted` new ones, the first of which starts where the old first did and has the same text and styles before `localStart`: typing, or a deletion, in one paragraph. That paragraph keeps its layout and lays out again only what the edit can have changed (see `Typography.ParagraphLayout`); the others are laid out anew, and the paragraphs outside the edit keep theirs.
- `void InvalidateAll()`: The whole text changed.
- `void InvalidateParagraph(int index)`: One paragraph's text or styles changed.
- `void Paint(PaintContext context, Point origin, Color color, int start = 0, int end = 2147483647, double originY = 0)`: Draws the glyphs of a range of the text in one colour: the whole text, or the part in view, or one colour of a text coloured by range (a code editor's tokens), which is painted range by range without laying out again. A glyph is drawn when the character its cluster starts with is in the range. Colour glyphs (emoji) keep their own colours.
- `void PaintComposition(PaintContext context, Point origin, int start, int length, ReadOnlySpan<CompositionClause> clauses, Color color, double originY = 0)`: Underlines an input method's composition as the systems do: a thin line under each clause with a gap between clauses, and a thick one under the clause being converted (`CompositionClause.IsTarget`); a thin line under the whole composition when the input method gives no clauses.
- `void PaintSelectedText(PaintContext context, Point origin, int start, int end, Color color, double originY = 0)`: Draws the selected glyphs again in the selected text's colour, over the text painted by `TextLayout.Paint`: clipped to the selection, so that a ligature or a cluster the selection cuts changes colour where the highlight is. Colour glyphs keep their colours and are not drawn again.
- `void PaintSelectionBackground(PaintContext context, Point origin, int start, int end, Color color, double originY = 0)`: Fills a selection's highlight: the rectangles of `TextLayout.GetRangeRects`, and a sliver past the end of each paragraph whose separator the range takes. Paint it before the text.
- `void ReplaceParagraphs(int index, int removed, int inserted)`: Paragraphs `index` to `index` + `removed` were replaced by `inserted` new ones; the layouts of the others are kept.
- `void SetSource(TextSource source)`: Replaces the source and drops every paragraph's layout.
- `void SetViewRange(double top, double bottom)`: With lazy shaping, the vertical range (in layout coordinates) that `TextLayout.Layout` shapes and breaks, beyond which paragraphs keep an estimated height until they are needed. Ignored otherwise.
- `void UseJustification()`: Makes `TextAlignment.Justify` stretch wrapped lines to the width. Only code that justifies calls it, so that other programs carry none of justification's code.
- `void UseLazyShaping()`: Shapes paragraphs only as they are needed, for a large document in a text area: those in the view range (`TextLayout.SetViewRange`) at each `TextLayout.Layout`, and any other as soon as it is asked for (`TextLayout.Paragraph`: the caret's, one a selection or a movement reaches). The rest count at an estimated height, so that opening a document of a million lines shapes a screenful, and paragraph tops are prefix sums (`Typography.PrefixIndex`) that an edit updates in O(log n).


## TextLayoutOptions

`readonly struct TextLayoutOptions : IEquatable<TextLayoutOptions>`

What a `Typography.TextLayout` lays its text out with besides the text and its styles: the font of text no span covers, the direction, and how lines are broken.

**Constructors**

- `TextLayoutOptions(FontId font, float size)`: Creates options for text in a font and size, unwrapped, left to right where the text does not say.

**Properties**

- `FontFeatures? Features { get; init; }`: The OpenType feature settings of text no style span covers, or null.
- `FontId Font { get; init; }`: The font of text no style span covers.
- `TextBottomEdge BottomEdge { get; init; }`: Where the layout's height ends below the last line; its bottom by default. Ignored by lazy shaping.
- `TextDirection Direction { get; init; }`: How each paragraph's base direction is chosen; `TextDirection.Auto` by default.
- `TextSpacingTrim SpacingTrim { get; init; }`: Whether adjacent full-width Chinese and Japanese punctuation marks give up the blank between them (`TextSpacingTrim.Normal`, the default).
- `TextTopEdge TopEdge { get; init; }`: Where the layout's height starts above the first line; its top (the default) or a line of its letters. Ignored by lazy shaping.
- `TextWrapping Wrapping { get; init; }`: How lines are broken when they are wider than `TextLayoutOptions.MaxWidth`; `TextWrapping.NoWrap` by default.
- `bool Ellipsis { get; init; }`: Whether a line cut short by `TextLayoutOptions.MaxLines` or `TextLayoutOptions.MaxWidth` unwrapped ends with an ellipsis.
- `bool IsRightToLeft { get; init; }`: Whether the surface the text is in is laid out right to left: the direction `TextDirection.Auto` falls back to and `TextDirection.Inherit` takes, and the side `TextLayout.Alignment` starts from (`Node.IsRightToLeft`).
- `float LetterSpacing { get; init; }`: The letter spacing of text no style span covers, in logical pixels.
- `float LineHeight { get; init; }`: The height of every line, in logical pixels, or NaN (the default) for each line's own ascent and descent.
- `float MaxWidth { get; init; }`: The width lines are broken to fit, or infinity (the default) for none.
- `float Size { get; init; }`: The size of text no style span covers, in logical pixels.
- `float TabWidth { get; init; }`: The distance between tab stops, in logical pixels, or NaN (the default) for four times the paragraph's first font size.
- `int MaxLines { get; init; }`: The most lines laid out, across paragraphs; zero (the default) for no limit. Ignored by lazy shaping.
- `int Style { get; init; }`: The style index of text no style span covers (`VisualRun.Style`).
- `string? Language { get; init; }`: The language of the text, a BCP 47 tag, for the shaper's language-specific forms; null for none.

**Methods**

- `bool Equals(TextLayoutOptions other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(TextLayoutOptions left, TextLayoutOptions right)`: Whether two sets of options lay text out differently.
- `static bool operator ==(TextLayoutOptions left, TextLayoutOptions right)`: Whether two sets of options lay text out alike.


## TextPosition

`readonly struct TextPosition : IEquatable<TextPosition>`

A caret's place in a laid-out text: an index in whole-text UTF-16 code units, and the side it belongs to at a wrap (`Typography.TextAffinity`), as `NSTextSelection`'s affinity and Flutter's `TextPosition` carry it.

**Constructors**

- `TextPosition(int index, TextAffinity affinity = TextAffinity.Downstream)`: A caret's place in a laid-out text: an index in whole-text UTF-16 code units, and the side it belongs to at a wrap (`Typography.TextAffinity`), as `NSTextSelection`'s affinity and Flutter's `TextPosition` carry it.

**Properties**

- `TextAffinity Affinity { get; }`: The side the position belongs to where its index ends one line and starts the next.
- `bool IsUpstream { get; }`: Whether the position belongs with the character before it (`TextAffinity.Upstream`).
- `int Index { get; }`: The index, in whole-text UTF-16 code units.

**Methods**

- `bool Equals(TextPosition other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `override string ToString()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(TextPosition left, TextPosition right)`: Whether two positions differ in index or side.
- `static bool operator ==(TextPosition left, TextPosition right)`: Whether two positions are the same index on the same side.


## TextSource

`abstract class TextSource`

A text as paragraphs: where the core's layout, text boundaries and caret movement read text from. A document kept in another form (a rope, a list of lines, a rich text model) implements it to be laid out and stepped through without becoming one string.

**Constructors**

- `protected TextSource()`: Creates a source.

**Properties**

- `abstract int ParagraphCount { get; }`: The number of paragraphs; at least one (an empty text is one empty paragraph).
- `int TotalLength { get; }`: The length of the whole text.

**Methods**

- `abstract ReadOnlySpan<char> ParagraphText(int paragraph)`: A paragraph's text, without its separator. The span may be over a buffer the source reuses: it is read before the source is asked for another paragraph.
- `abstract int ParagraphStart(int paragraph)`: The index of a paragraph's first character in the whole text.
- `abstract int SeparatorLength(int paragraph)`: The length of the separator after a paragraph: 0 for the last, 2 for CR LF, else 1.
- `protected virtual bool IsInlineObject(int index)`: Whether an inline object occupies this position in the whole text. Its edges are grapheme and word boundaries. The default uses the paragraph styles. Editors with a token index can answer before layout.
- `static bool IsSeparator(char c)`: Whether a character separates paragraphs in plain text, as the core's own sources split it: CR, LF, VT, FF, NEL, LS or PS. A source may keep LS inside a paragraph instead, as a line break.
- `virtual ParagraphOptions ParagraphOptions(int paragraph)`: A paragraph's own formatting: alignment, indents, the space above and below it, line height and direction, over the layout's; the default (`default`) leaves everything to the layout. Read when the paragraph is laid out; a change is a change of the paragraph (`TextLayout.InvalidateParagraph`).
- `virtual ReadOnlySpan<StyleSpan> ParagraphStyles(int paragraph)`: A paragraph's style spans (fonts, sizes, features and the caller's style indices), relative to the paragraph, sorted and not overlapping; empty (the default) for the layout's own font throughout. Like `TextSource.ParagraphText`, the span may be over a buffer the source reuses, and is read before the source is asked for another paragraph. A change of a paragraph's styles is a change of the paragraph (`TextLayout.InvalidateParagraph`); a change of colour alone need not be a style at all.
- `virtual int ParagraphOf(int index)`: The paragraph holding a whole-text index; an index at a separator belongs to the paragraph it ends. The default searches `TextSource.ParagraphStart` by halves; a source with an index of its own answers faster.


## TextSpacingTrim

`enum TextSpacingTrim : byte`

Whether the blank half of full-width Chinese and Japanese punctuation is taken out where two marks meet, as CSS's `text-spacing-trim` says it: set on a node (`.TextSpacingTrim(...)`) for its text and the text inside it, or in a `Typography.TextLayoutOptions`.

**Fields**

- `Normal = 0`: The blank between two adjacent marks is taken out. The default.
- `SpaceAll = 1`: Every mark keeps its full width: for text set on a grid of squares.


## TextStroke

`readonly struct TextStroke : IEquatable<TextStroke>`

A line drawn along the outline of text's glyphs: its colour, its width, and whether it is drawn over the glyphs' fill or under it. Set on a text node (`.TextStroke(...)`) or a span (`TextSpan.Stroke`).

**Constructors**

- `TextStroke(Color color, float width, bool overFill = false, StrokeJoin join = StrokeJoin.Round)`: A stroke in a colour.
- `TextStroke(ColorToken color, float width, bool overFill = false, StrokeJoin join = StrokeJoin.Round)`: A stroke in a theme colour, resolved when painting, so that it follows the theme.

**Properties**

- `Color Color { get; }`: The colour, or transparent when the stroke uses a theme colour (`TextStroke.ColorToken`).
- `ColorToken ColorToken { get; }`: The theme colour, or the default token when the stroke has a colour of its own.
- `StrokeJoin Join { get; }`: How the stroke turns at the outline's corners.
- `bool IsVisible { get; }`: Whether the stroke draws anything: it has a width (its colour may still be transparent).
- `bool OverFill { get; }`: Whether the stroke is drawn over the fill rather than under it.
- `float Blur { get; }`: The standard deviation of the stroke's Gaussian blur, in logical pixels; zero for a sharp stroke.
- `float Width { get; }`: The width, in logical pixels, centred on the outline.

**Methods**

- `TextStroke Blurred(float sigma)`: This stroke blurred by a Gaussian (`PaintBrush.Blurred`): a soft copy of itself at the same place, with nothing sharp over it. The blur reaches about three times `sigma` beyond the stroke; the peak of a stroke thinner than the blur is lower than its colour's alpha.
- `bool Equals(TextStroke other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(TextStroke left, TextStroke right)`: Whether two strokes differ.
- `static bool operator ==(TextStroke left, TextStroke right)`: Whether two strokes are the same.


## TextTopEdge

`enum TextTopEdge : byte`

Where the box of a text starts above its first line (`.TextEdges(...)`, `TextLayoutOptions.TopEdge`), as CSS's `text-box-trim` and `text-box-edge`, or WinUI's `TextLineBounds`, say it.

**Fields**

- `CapHeight = 2`: At the top of the capital letters.
- `Line = 0`: At the line's top: the font's ascent and the line height's share above it are inside the box. The default.
- `Text = 1`: At the font's ascent: what a set line height adds above the first line is left out.
- `XHeight = 3`: At the top of the lowercase letters without ascenders.


## VisualRun

`struct VisualRun`

A visual run of a line (`ParagraphLayout.RunsOf`): characters of one style and one bidirectional level, with their glyphs (`ParagraphLayout.GlyphsOf`). A line's runs are in visual order, left to right.

**Properties**

- `FontFeatures? Features { get; }`: The OpenType feature settings the glyphs were shaped with (`ShapingRun.Features`), or `null` for the font's defaults.
- `FontId Font { get; }`: The font the glyphs are in: the span's, or the one fallback found for characters it lacks.
- `bool IsEllipsis { get; }`: Whether the run is the ellipsis that ends a line cut short.
- `bool IsObject { get; }`: Whether the run is an inline object's box: no glyphs, its advance the object's width and padding.
- `bool IsRightToLeft { get; }`: Whether the run goes right to left (its level is odd).
- `bool IsTab { get; }`: Whether the run is a tab: no glyphs, its advance to the next tab stop.
- `byte Level { get; }`: The bidirectional embedding level (UAX #9): even for left to right, odd for right to left.
- `float Size { get; }`: The size the glyphs were shaped at, in logical pixels.
- `float Width { get; }`: The run's advance.
- `float X { get; }`: The run's left edge, relative to the line's left end.
- `int End { get; }`: One past the run's last character.
- `int Length { get; }`: The number of characters, in UTF-16 code units.
- `int Start { get; }`: The first character, relative to the paragraph; for an ellipsis, where it stands in for the rest.
- `int Style { get; }`: The caller's style index (`StyleSpan.Style`), or the layout's own for text no span covers.
