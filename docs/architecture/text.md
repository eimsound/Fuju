# Text

This file covers how Fuju turns a string into glyphs on the screen and how text is edited: the contract each
platform's text system implements, paragraph layout and wrapping in the core, font features, variable axes and letter
spacing, rich text and links, selection, text effects, the
text editor and its document, the Unicode algorithms, the glyph rasteriser and the text stack of each system. It is part of the architecture document; the principles, the coding rules and the map of
sections are in [`../architecture.md`](../architecture.md). The user's view is in
[`../guide/text.md`](../guide/text.md) and [`../guide/controls/text-input.md`](../guide/controls/text-input.md).

**Division of work.** The core lays text out; the platform's text system finds fonts, shapes runs and rasterises
glyphs. The core splits text into paragraphs, resolves bidirectional levels, cuts runs, breaks lines, reorders them,
places tabs and aligns lines, the same code on every system. The text system never runs the bidirectional algorithm
and never sees a line break. This split is stated in the remarks of `ITextSystem` (`src/Fuju/Typography/ITextSystem.cs`).

## The text system contract

`ITextSystem` (`src/Fuju/Typography/ITextSystem.cs`, with `FontMetrics`, `ShapingRun` and `GlyphBuffer` in
`src/Fuju/Typography/Shaping.cs`) has eleven members, seven of them with default implementations (`HasFamily`,
`AddFont`, `GlyphCorrection`, `GetGlyphTone`, `RasterizeColorGlyph`, `RasterizeColorGlyphAsync` and `AppendGlyphOutline`). Its XML documentation is the specification; this section summarises it. All calls are on the
UI thread.

- **`ResolveFont(in FontDescriptor)`** never fails; it falls back to the system interface font. A null family means
  the interface font; a weight of zero means regular, because `default(FontDescriptor)` and `new FontDescriptor()`
  carry zero. Every implementation makes id 0 the regular interface font, so `default(FontId)` is usable
  (`CoreTextSystem`, `DirectWriteTextSystem` and `LinuxTextSystem` say so in their remarks; the interface does not).
  A family list (`FontFamily`) is resolved outside the interface, name by name, by `FontFallback`
  (`src/Fuju/Theming/FontFallback.cs`). The generic names `sans-serif`, `serif` and `monospace` stand for the system's
  family of each kind; a description's variable axes and optical sizing (`FontDescriptor.Variations`, `OpticalSizing`)
  are part of the face it resolves to (see "Font features, variable axes and letter spacing"), and so is a style name
  (`FontDescriptor.StyleName`, see "Style names, outlines and strokes").
- **`HasFamily(family)`** says whether the system has a family by that name, from its own lookup, so that a family that
  resolves to the interface font's face (the interface font's own family, named) is found. The default, for text
  systems that tests write, compares the family's face with the interface font's.
- **`AddFont(ReadOnlySpan<byte>)`** makes the faces of an application's font file (`.otf`, `.ttf`, `.ttc`, `.otc`,
  whole, in memory) available to `ResolveFont` for this process only. The core calls it for each font the application
  loads (`FontFamily.FromBytes` and the other factories), with data it has checked with `FontFaceInfo.Read`. Each
  system registers the data with its own stack (Core Text, DirectWrite's in-memory loader, a HarfRust copy on Linux,
  Android and the web). The default implementation throws `NotSupportedException`, for text systems that tests
  write.
- **`GetFontMetrics(font, size)`** returns ascent, descent, line gap, and the underline and strikethrough offsets
  and thicknesses, in logical pixels, for a face from `ResolveFont` or a fallback face that shaping reported. Line
  heights, underlines and strikethroughs use them.
- **`ShapeRun(paragraph, in ShapingRun run, GlyphBuffer output)`** shapes one run: one requested font, one size,
  one bidirectional level (`ShapingRun.Start`, `Length`, `Font`, `Size`, `BidiLevel`; odd is right to left), and the
  text's language (`ShapingRun.Language`, a BCP 47 tag in canonical case from the nearest `.Language(...)` or the
  window's `Window.Language`, or null for the user's own language), which decides which face Han ideographs fall back
  to and the shaper's localised forms; and the OpenType features to shape with (`ShapingRun.Features`, null for the
  font's defaults), for every face of the run, fallback faces included. The rules an implementation must keep:
  - Shape only `[Start, Start + Length)`. The rest of the paragraph is context a shaper may use (Arabic joining
    across a change of style) and must not produce glyphs for.
  - The level is final: shape in that direction and never re-run the bidirectional algorithm.
  - Append glyphs to `output` in visual order (left to right whatever the direction) with `GlyphBuffer.Add`:
    `X` from the run's left edge, `Y` down from the baseline, `Cluster` an index into the whole paragraph; then
    report the run's advance with `GlyphBuffer.EndRun`.
  - Characters the font cannot display come from fallback faces, and such a glyph carries the fallback face's id.
  - The core sends no line breaks and no tabs.
  - The core owns `output` and reuses it, so shaping allocates nothing once the buffer has grown.
- **`RasterizeGlyph(font, glyph, size, scale, subpixelX, subpixelY, tone)`** returns an 8-bit coverage mask (`GlyphBitmap`: tight
  bounds, tightly packed rows) at a device scale, with its origin at a fraction of a pixel in [0, 1) across and down. Glyphs without a
  mask return an empty bitmap. A colour glyph returns `GlyphBitmap.ColorGlyph` (`IsColor`, no mask). Its last parameter
  is the `tone` of the colour the glyph is drawn in.
- **`GetGlyphTone(foreground)`** (a default member returning 0) numbers the masks a platform has of one glyph for
  different text colours, where its rasteriser changes the shape with the colour (Core Graphics' font smoothing).
- **`GlyphCorrection`** (a default property, no correction) is what the renderer does to a mask's coverage for the
  colour each glyph is drawn in. See "Text colour and weight".
- **`RasterizeColorGlyph(font, glyph, size, scale, subpixelX, subpixelY, foreground)`** (a default member returning an empty
  `ColorGlyphBitmap`) rasterises a glyph that `RasterizeGlyph` reported as a colour glyph: premultiplied sRGB RGBA,
  tight bounds, offsets as for masks but in fractions where the system drew the picture beside its place, and
  `UsesForeground` when any part of it is drawn in the text colour (COLR's foreground palette entry). A platform that
  implements nothing gets blank emoji with correct advances (see "Colour emoji").
- **`RasterizeColorGlyphAsync(...)`** (a default member returning null) rasterises the same pixels on another thread, on
  a system where one glyph takes milliseconds; null means that `RasterizeColorGlyph` is quick enough for every glyph.
- **`AppendGlyphOutline(font, glyph, size, path, transform)`** (a default member returning false) appends the outline
  of the glyph `RasterizeGlyph` fills to a `PathBuilder`, in logical pixels at the size, y down from the origin on the
  baseline, through a transform, every contour closed; it returns false for a glyph without an outline (a colour glyph,
  one drawn from a source without outlines). See "Style names, outlines and strokes".
- **Glyph placement.** For a glyph whose origin falls at device x position `X`, the caller rasterises with
  `subpixelX = X - floor(X)` and puts the mask's left edge at `floor(X) + Left`; down, the baseline plus the glyph's `Y`
  gives `subpixelY` and the top edge the same way. The glyph atlas takes the nearest of four positions on each axis
  (`GlyphAtlas.SubpixelSteps`, `StepOf`), the one past the last being the next pixel's first, so a mask is at most an
  eighth of a pixel from where the glyph falls. No system fits outlines to pixels: grid fitting is off on Windows, and
  Core Text, which fits small glyphs whose baseline is on a whole pixel, is given a baseline 1/256 of a pixel off it
  (see [graphics.md](graphics.md) for the atlas).
- **Paragraph direction** reaches the text system only through each run's level: the core resolves it per
  paragraph (see "Paragraph layout"). `CoreTextSystem.ShapeLine` and `DirectWriteTextSystem.ShapeLine`, which shape a
  whole line with the system's own reordering, are outside the contract, for tests and diagnostics.
- **How glyphs look is decided in one place per text stack**, a `GlyphRendering` class in `Fuju.Apple/Typography`
  (macOS and iOS), `Fuju.Windows/Typography` and `Shared/Typography` (Linux, Android and the web): greyscale
  anti-aliasing only, fractional positions on both axes, and what gives text of each colour its weight.
- **Text colour and weight.** The framework blends in gamma space, and every platform's text stack changes a glyph's
  coverage with the colour it is drawn in, never with what is behind it. Fuju does the same for each glyph's own colour,
  in one of two ways:
  - Where the change is a function of linear coverage (Windows, and Linux, Android and the web with Windows' default
    parameters), the masks are linear, one set serves every colour, and the glyph shader applies
    `Fuju.Typography.GlyphCorrection` (DirectWrite's enhanced contrast and alpha correction) from the sprite's colour. The
    glyph atlas puts the text system's correction in each scene it serves (`Scene.GlyphCorrection`), and each renderer
    passes it in its pass uniforms (`text_contrast`, `text_gamma`; `correct_coverage` in the shaders).
  - Where the change is to the outline (macOS, whose font smoothing dilates it by one of five amounts, chosen by the
    colour's luminance), each amount is a tone with masks of its own (`GlyphRendering.ToneOf`), rasterised when text of
    that tone is first drawn, and the correction does nothing. iOS smooths no text and has one tone.

  Text filled with a gradient takes, for each glyph, the gradient's colour about the glyph's middle. Text filled from
  outlines (under a turn) is covered by area, without either.
- **Supplying the text system.** Each platform creates its own on first use and disposes it with itself, unless one
  is passed to its constructor, which then stays the caller's to dispose (`ApplePlatform`, `iOSPlatform`,
  `WindowsPlatform`, `LinuxPlatform`, `AndroidPlatform`, `WebPlatform`). `Fuju.Testing` supplies a text system with
  fixed metrics, the same on every machine ([`../guide/testing.md`](../guide/testing.md)).

## Paragraph layout

The core's layout is `TextLayout` (`src/Fuju/Typography/TextLayout*.cs`) over one `ParagraphLayout` per paragraph
(`ParagraphLayout.cs`). `TextNode` (`src/Fuju/Nodes/TextNode.cs`) and the editor use it. Both are public, with what an
editor outside the core needs ([editing.md](editing.md#laying-out-moving-and-painting-text)); what only the core's own
nodes use (justification's internals, inline objects, padding, effects) stays internal.

- **Paragraphs.** A text is split at CR, LF, CR LF, VT, FF, NEL, LS and PS (`TextSource.IsSeparator`); an empty
  text is one empty paragraph. The source is abstract and public (`TextSource`, `src/Fuju/Typography/TextSource.cs`):
  `StringTextSource` for a label, the editor's paragraph buffer for a text box, an outside editor's own document.
- **Direction.** Each paragraph is resolved by UAX #9 with its own base direction, chosen by `TextDirection`
  (`src/Fuju/Typography/TextOptions.cs`, `.TextDirection(...)`, `TextNode.ReadingDirection`): `Auto` (the default)
  takes the first strong character (rules P2 and P3) and falls back to the node's direction; `Inherit` takes the
  node's direction; `LeftToRight` and `RightToLeft` force it. A left-to-right paragraph with no right-to-left
  letters, Arabic digits or bidi controls skips the resolver (`ParagraphLayout.NeedsBidi`).
- **Runs.** A paragraph is cut into runs of one font, one size, one feature set, one letter spacing and one level,
  which go to `ShapeRun`. A run longer
  than `ParagraphLayout.MaxItemLength` (1,024 code units) is cut at a space, else at a cluster start: shaping cost
  grows faster than the length on some systems, and Core Text declines to typeset some runs of about ten thousand
  characters.
- **Wrapping** (`TextWrapping`, `.Wrap(...)`): `NoWrap` (the default, as WinUI's `TextBlock`) breaks only at hard
  line breaks; `Wrap` breaks where UAX #14 allows and breaks a word wider than the line between grapheme clusters,
  which is also how Thai, Lao, Khmer and Myanmar text without spaces breaks;
  `WrapAnywhere` breaks between any two clusters. Trailing spaces hang. Lines are reordered with rules L1 and L2.
- **Semantic paint sinks.** When a window paints into an `IPaintSink` ([Painting into a sink](graphics.md#painting-into-a-sink)), `TextPainter`, `TextNode` and `TextEditorNode` pass the underlying `ReadOnlySpan<char>` slice and `TextStart` cluster base alongside the shaped glyph positions in `PaintGlyphRun`, allocating nothing.
- **Line limit and ellipsis** (`.MaxLines(n)`, `TextNode.LineLimit`): the limit applies across paragraphs, the last
  shown line ends with U+2026 in the style of the character it follows, and a single line wider than the space is
  cut the same way (`ALineLimitAcrossParagraphsCutsTheLastShownOne`). `TextNode.IsTrimmed` and `LineCount` report the result.
- **Line height** is each line's natural height (ascent, descent and line gap of every face on it, fallback faces
  included) or a fixed height whose extra space is shared above and below (`LineOptions.LineHeight`).
- **Lines are not rounded.** A line's extent is its faces' ascent and descent, a fixed line height and its half-leading as
  they are, so line tops, heights and baselines (`TextNode.FirstLine`) are fractions, the same at every scale, and layout
  does not run when the scale changes. Whether text fits a width allows for float error (`Fit`), so a text given the
  width it asked for fits it. The lazy layout's estimate is a line's height, and a change of the fixed line height takes
  the paragraphs afresh (`TextLayout.Lazy`).
- **The box's edges** (`.TextEdges(...)`, `LineOptions.TopEdge` and `BottomEdge`, inherited through `TextInheritance`)
  move only where the layout's height starts and ends. `TextLayout` puts the first paragraph's top at minus the part of the
  first line above the edge and takes the part of the last line below its edge off `TotalHeight`; every line, and so
  the painter, the carets, the selection and the semantic text, follows from the paragraph tops unchanged. An edge is
  a metric of the default font (`ParagraphLayout.Trim`), not rounded. The lazy layout ignores them.
  The Fluent styles do as WinUI's templates: its text styles say `TextLineBounds="Full"`, and a button makes up for the
  font's uneven space with its padding (`ButtonPadding` 11,5,11,6), so text keeps whole lines; the initials of a
  `PersonPicture` are `Tight` there and have the letters' edges here. `TextEdgesTests`.
- **Tabs** advance to stops four times the paragraph's first font size apart, measured from the line's logical
  start, as DirectWrite's default.
- **Alignment** (`TextAlignment`, `.TextAlign(...)`): `Start`, `Center`, `End`, relative to the node's layout
  direction, not to each paragraph's. A mirrored interface therefore keeps a Latin label at its start edge.
  `Justify` stretches every wrapped line but a paragraph's last and a line cut with an ellipsis, as CSS's
  `text-align: justify` with `text-justify: auto`: space is added at word separators and, in Chinese, Japanese,
  Korean and Yi, between characters, never inside a grapheme or shaped cluster, at a tab or in trailing white space,
  and without shaping again (`ParagraphLayout.Justify.cs`, created only when `Justify` is set; `JustifyTests`).
- **Caching.** Shaping is kept until the text, a style or the text system changes; a width change only breaks lines
  again, copying runs a line takes whole and slicing runs a break cuts at cluster boundaries, reshaping only where a
  joining script (Arabic and its relatives) meets the cut (`AWidthChangeBreaksAgainWithoutShaping`,
  `ArabicCutByABreakIsShapedAgainOnEachSide`). Laying out again at the same width does nothing. A source that edits
  one paragraph invalidates only that one. Every array grows and is reused: measuring at alternating widths
  allocates nothing (`MeasuringAtAWidthAllocatesNothingOnceWarm`).
- **Edits.** `StringTextSource` keeps its text in a buffer that grows by doubling and splits again only the
  paragraphs an edit touches (`SetText(text, start, removed, inserted)`, `BeginReplace`/`EndReplace`);
  `TextLayout.EditParagraphs` keeps the other paragraphs' layouts and tells the edited one where its change starts
  (`ParagraphLayout.Edit`). That paragraph then works through `ShapeEdited`:
  - **Linear passes.** The bidi levels are resolved again and compared, except for left-to-right text whose new
    part needs no bidi. The grapheme interiors are marked again from a boundary before the change. With wrapping,
    the line-break opportunities are found again and compared. These passes cost the paragraph's length, but they
    are cheap and allocate nothing.
  - **Reshaping.** Items that end, with `ShapingContext` (16) characters of context, before the change keep their
    glyphs. The others are built and shaped again. A rebuilt item that matches its old one keeps the clusters whose
    glyphs agree: a left-to-right item's agreeing clusters before the change, or a right-to-left item only as a whole.
  - **Lines.** Each `LayoutLine.Reach` records the characters the line depends on (one past its end, the break it
    found when it overflowed, or its shaping context when a piece was shaped again). Lines whose reach is before the
    unchanged text are kept, and `Break` resumes at the first other line.

  An append to a long wrapped paragraph therefore shapes only its tail items and rebuilds only its last lines
  (`AppendingToALongWrappedParagraphShapesOnlyItsTailAndRebuildsOnlyItsLastLines`), and once warm, appends allocate
  nothing. An edit in the middle reshapes
  from the change to the paragraph's end. The paragraph is laid out from scratch when its base direction changes, and
  its lines are all broken again when it is justified. A lazy layout (the editor's) replaces the edited paragraphs
  whole. `TextLayoutEditTests` compares random edits of every kind with a fresh layout.

  A piece that is not glyphs takes part in the same way. A tab is an item of its own, with its advance set when
  lines are broken (`SetTabAdvance`), and that marks the characters whose advances `Break` puts back. A line piece
  shaped again (a joining script cut by a break, an ellipsis) marks its line's reach with the shaping context and
  its characters as dirty. A new kind of piece follows those two rules: an item whose width depends on its line
  sets its advances through a method that marks them dirty, and a line that builds content of its own extends its
  reach as far as that content looks.

  Two kinds of piece need neither, because their widths do not depend on the line. A span's padding
  (`StyleSpan.PaddingStart`, `PaddingEnd`) is item data: it is added to the advance of the item's first or last
  character, its glyphs are shifted past the start padding (`PaddingShift`), and `Item.SameRun` compares it, so a
  changed padding reshapes that item. `StringTextSource.ParagraphStyles` keeps padding only at the span's true ends
  when a span crosses a paragraph. A tab takes no padding. An inline object (`StyleSpan.Object`) is an item of one
  U+FFFC with no glyphs and the object's width; it is never shaped, U+FFFC does not make a paragraph need bidi, and
  `SameRun` compares its size, baseline and alignment. Line breaking treats it as class CB, with a break allowed on
  both sides. A line with object runs takes its height from the objects as well as its fonts (`FitObject`): one on
  the baseline or centred extends the space above and below the baseline (a centred one is centred on the middle of
  the span font's letters, `FontMetrics.LetterMiddle`: `(cap + x) / 4` above the baseline, estimated from the size
  where a font gives neither height), one at the top or bottom makes the line at
  least as tall as itself, and a fixed line height still grows to fit. `TryGetObjectBox` gives where an object is
  drawn. `TextLayoutEditTests.RandomEditsOfPaddedSpansAndInlineObjectsLayOutAsAFreshLayout` covers both.
- **What changed.** `TextLayout.ChangedTop` is the top of the first line the last layout built or moved; a layer
  drawn over part of the text, such as the selection, repaints only when this reaches it.
- **Geometry.** `ParagraphLayout` answers caret positions, hit tests and selection rectangles in visual order with
  bidi (`SelectionRectanglesFollowVisualRuns`).
- **Pay for use.** Line breaking and grapheme clusters are reached only through the abstract `TextBreaker`
  (`TextBreaker.cs`); its Unicode implementation is created by `TextNode.Wrapping` when wrapping is set, by
  selection and by the editor, so unwrapped text carries neither table. Selection is reached through the abstract
  `TextBehavior` (`TextBehavior.cs`). The bidirectional algorithm is in every application that shows text.
- Tests: `tests/Fuju.Tests/Typography/TextLayoutTests.cs`, `TextLayoutEditTests.cs` and `JustifyTests.cs` (on a fake
  text system). On Core Text and DirectWrite, `ParagraphLayoutTests` (`tests/Fuju.Apple.Tests/Typography/`,
  `tests/Fuju.Windows.Tests/Editing/`) checks that the system shapes a run at its level whatever its text.

## Font features, variable axes and letter spacing

Text can ask a font for its OpenType features (`FontFeatures`, `src/Fuju/Typography/FontFeatures.cs`), set a variable
font's axes (`FontVariations`, `FontVariations.cs`), choose whether the optical size follows the size
(`OpticalSizing`), and space its characters (`.LetterSpacing(em)`). The model was chosen against CSS, DirectWrite and
Core Text:

| | CSS | DirectWrite | Core Text | Fuju |
|---|---|---|---|---|
| Features | `font-feature-settings` (one inherited list, replaced whole) and the `font-variant-*` properties (each inherited on its own) | `IDWriteTypography`, a list per range of a layout | `kCTFontFeatureSettingsAttribute`, part of the font | `FontFeatures` per run (`ShapingRun.Features`), merged per tag down the tree |
| Variable axes | `font-variation-settings` (one list, replaced whole) | values on the face (`IDWriteFontResource::CreateFontFace`) and the format (`IDWriteTextFormat3::SetFontAxisValues`) | `kCTFontVariationAttribute`, part of the font | `FontVariations` in the face's description (`FontDescriptor.Variations`), merged per axis |
| Optical size | `font-optical-sizing: auto` by default: `opsz` is the size in CSS pixels | off unless the format asks (`SetAutomaticFontAxes`) | automatic by default: `opsz` is the size in points | `OpticalSizing.Auto` by default: `opsz` is the size in logical pixels |
| Spacing | `letter-spacing`, after each typographic character unit; optional ligatures off when it is not zero | `IDWriteTextLayout1::SetCharacterSpacing` | `kCTKernAttributeName`, `kCTTrackingAttributeName` | in the core, after shaping, the same on every system |
| Kerning | `font-kerning` | the `kern` feature | the `kern` feature, and `kCTKernAttributeName` 0 to turn it off | the `kern` feature |
| Generic families | `serif`, `sans-serif`, `monospace`, `system-ui` and others | none | the system designs (`NSFontDescriptorSystemDesign…`) | `sans-serif`, `serif` and `monospace` (`FontFamily.SansSerif`, `Serif`, `Monospace`), part of `ResolveFont`'s contract |

The conclusions, and where each lives:

- **Features belong to the run, not the face.** A feature chooses which glyphs of a face are used, never what a glyph
  looks like, so a face shaped with `tnum` or `ss01` is the same face: its glyphs share one `FontId` and one glyph atlas
  entry per glyph, size and subpixel position. `ShapingRun.Features` carries them to `ShapeRun`; the core cuts runs
  where they change (`TextLayoutParams.DefaultFeatures`, `StyleSpan`). Core Text, whose fonts carry their features,
  keeps one sized font per feature set behind the same id.
- **Axes belong to the face.** An axis changes outlines and metrics, so a description with axes
  (`FontDescriptor.Variations`) resolves to a face of its own, with its own id, as a weight does. Each text system
  applies the axes the face has, clamped to their ranges; `wght` wins over the weight, `ital` and `slnt` over the slant,
  `opsz` over automatic optical sizing.
- **Optical size follows the size by default**, as in CSS and Core Text: a face with an `opsz` axis that the text
  does not set takes the size in logical pixels (CSS's pixels; a logical pixel counts as a point). DirectWrite does not
  do this by itself, and is made to. `OpticalSizing.None` keeps the face's own value, which a type ramp built on a
  font's named optical sizes needs: `FluentTextStyles` names Segoe UI Variable's Small, Text and Display instances, as
  WinUI does, and sets `None` on Windows so that the named instance stays (`FluentTextStyles.NamedOpticalSize`);
  elsewhere those names fall back to the interface font, whose optical size follows the size as the system's own text
  does. A face whose optical size follows the size is not the same face as one whose optical size does not
  (`FontDescriptor.OpticalSizing`).
- **Letter spacing is the core's**, so it is the same on every system and the caret, hit testing and selection see it:
  after shaping, each character's advance grows by the spacing, a character being a grapheme cluster or a cluster the
  shaper made (a ligature counts once). The space goes after the character in its direction: on its right in a
  left-to-right run, on its left in a right-to-left one. As CSS asks, spacing that is not zero turns off the optional
  ligatures (`liga`, `clig`, `dlig`, `hlig`) unless the text sets them itself (`FontFeatures.WithoutOptionalLigatures`).
  The value is in ems, resolved to logical pixels at the text's size.
- **Full-width punctuation is trimmed by the core** (`TextSpacingTrim.Normal`, the default; `PunctuationTrim`), since
  no system's text layout does it and few fonts carry `chws`: where two marks meet, one gives up the blank half of its
  square, as CSS's `text-spacing-trim: normal` sets them. A closing mark (a closing bracket or quotation mark,
  `、。，．：；`) gives up its end before a closing mark, an opening mark, the middle dot `・` or an ideographic space;
  an opening mark gives up its start after an opening mark, a middle dot or an ideographic space, and after a
  closing mark only when that one could not give up its own.
  - **The glyph decides.** A mark is trimmed only when its glyph advances by an em (0.9 to 1.1) and its ink lies in
    the half that stays, read from its outline (`AppendGlyphOutline`, kept per font and glyph). A comma a Traditional
    Chinese font centres, a colon a Japanese font centres, a proportional glyph, one a font's own `chws`, `halt` or
    `palt` already narrowed and every mark of the Apple systems' interface font therefore stay as the font set them,
    and so does a glyph without an outline (text the web's browser draws). A neighbour must be full width too, so a
    Latin font's quotation mark trims nothing.
  - **Only the text decides**, not the line. What is beside a mark is read from the paragraph's text across spans,
    fallback fonts and line breaks, as a font's `chws` reads it, so a mark is set the same wherever a line is
    broken and the breaker's measure is what is drawn (`WhatIsBesideAMarkIsReadAcrossSpansAndLines`). This is where
    Fuju leaves CSS: a line's first opening mark and last closing mark keep their width unless the mark beside them,
    on the line before or after, trims them; CSS also trims a closing mark that would not fit its line.
  - **Advances and glyphs.** It runs after shaping and before letter spacing (`ParagraphLayout.ShapePiece`), on
    left-to-right runs, and only for a piece that holds such a mark. A trimmed closing mark's advance is halved. A
    trimmed opening mark's glyph is moved back by the half it gave up, so that its ink starts where the character
    does, and the paragraph lists such characters (`_trimmedStarts`) for `ComputeAdvances`, which otherwise takes a
    glyph's origin for its character's start: the caret, hit testing and selection see the trimmed widths
    (`AMarkGivesUpItsBlankHalfBesideAnotherAndNowhereElse`). An edit beside a mark lays out as a fresh layout does
    (the random edits of `TextLayoutEditTests`, whose shaper has such marks).
  - `TextSpacingTrim.SpaceAll` (`.TextSpacingTrim(...)`, inherited like the other text properties;
    `TextLayoutOptions.SpacingTrim`) keeps every mark's square, for text set on a grid. Right-to-left runs are not
    trimmed.
- **Kerning is a feature** (`FontFeatures.NoKerning`), as in DirectWrite and HarfRust; Core Text also needs a kern
  attribute of zero, which `FontTable` adds when the run's features turn `kern` off.
- **Inheritance is per tag.** `.FontFeatures(...)` and `.FontVariations(...)` on a node add to what its ancestors set:
  the sets merge per feature or axis, the nearest setting winning (`TextInheritance.AddFeatures`, `AddVariations`), so
  a container's `tnum` and a span's `ss01` both apply. This follows CSS's `font-variant-*` properties rather than
  `font-feature-settings`, whose list a child replaces whole. The named sets set both members of an opposite pair
  (`TabularFigures` is `tnum` on and `pnum` off) so that a nearer one replaces a farther one. A `TextStyle` carries
  features, axes, letter spacing and optical sizing like the other properties it sets. Sets are immutable and sorted
  by tag; each keeps its last merge, so text that resolves the same settings again allocates nothing.
- **Generic families.** `sans-serif`, `serif` and `monospace` stand for the system's own family of each kind, at the
  weight and slant asked for (`ITextSystem.ResolveFont`): on Core Text the interface font and its serif and monospaced
  designs (San Francisco, New York, SF Mono); on DirectWrite the interface font and the first installed of Times New
  Roman and Georgia, or of Cascadia Mono, Consolas and Courier New; on Linux fontconfig's configuration of the names;
  on Android the families and aliases of the system's font configuration; on the web the first bundled font of the
  kind. A system without one resolves the name as an unknown family, to the interface font. A family list can end with
  one, as in CSS: `new FontFamily("JetBrains Mono", "monospace")`.
- **Not in the model.** Width is the `wdth` axis, with no property of its own. Small capitals, superscripts and
  fractions come from the font's `smcp`, `sups` and `frac`; a font without them shows ordinary glyphs, nothing is
  synthesised (CSS's `font-synthesis`).

Per system:

- **HarfRust** (Linux, Android, the web) passes the features to `hr_shape` for every face of a run, the fallback faces
  included, from a stack buffer. A face's axes are set when its HarfRust font is made (`HarfRustTextSystem.EntryFor`);
  a face whose optical size follows the size keeps a font per size, up to eight, the oldest replaced, and shapes and
  draws each size with its own. On the web, text no bundled font covers is drawn by the browser
  (`BrowserFallbackGlyphs`) without the features or axes.
- **Core Text** puts the features on the sized font's descriptor (`FontTable.GetSized`, keyed by size, language and
  features) and the axes and optical sizing on the face's. Core Text gives the faces it falls back to none of a font's
  feature settings, and a cascade list does not reach the interface font's own fallback, so when a run falls back,
  `CoreTextSystem.Refont` names each fallback range's face with the features and sets the text again. The interface
  font's Chinese face (PingFang's UI variant) ignores `halt` and `palt`.
- **DirectWrite** sets one `IDWriteTypography` per feature set on the layout (`DirectWriteTextSystem.Typography`,
  cached), which reaches every face of it, fallback ones included; tags are written with their first character in the
  low byte. Axes make a face from the font's resource at the matched face's values with the description's over them,
  and the text format sets them too so the layout selects that face. When the optical size follows the size, the face
  keeps a format per optical size, the size rounded to a half pixel and kept within the axis, up to eight; each size's
  face comes back from the layout as a run face with an id of its own. Without `IDWriteTextFormat3` (before Windows 10
  1709) the format sets no axes.
- **`Fuju.Testing`'s text system** records each run (`TestTextSystem.Runs`, features included) and each description it
  resolves (`TestTextSystem.Descriptors`), so tests check what reaches the text system rather than glyphs.
- **Native text fields** get the editor's features and letter spacing in `NativeTextFieldState`; a field that cannot
  set them shows the font's defaults. Their punctuation is spaced as the system's field spaces it.

Tests: `tests/Fuju.Tests/Typography/FontFeatureTests.cs` (sets, inheritance, spacing, what reaches the text system);
on each real text system, `AppFontChecks` (`tests/Shared/TestFonts/`) shapes a test font built with a `liga`
ligature, an `ss01` alternate, `kern`, and a custom and an `opsz` axis (`TestFontBuilder.TypographyFace`), and checks
that the generic families name faces of their kind (`FeaturesChooseTheFontsGlyphs`, `AxesAndTheOpticalSizeVaryTheFace`,
`GenericFamiliesNameFacesOfTheirKind`, run by each platform's `AppFontTests`). The Fluent controls' tabular figures are
guarded once, on the number box (`NumberBoxTests.ItsNumberIsShapedWithTabularFigures`).

## Style names, outlines and strokes

A vector animation's text layer (a Lottie file's) names its font by family and style ("Roboto", "Bold Italic") and,
when the file carries no glyph outlines, draws the text from that font: as shapes, with kerning, alignment and a
tracking per character, often stroked as well as filled. Map labels want a halo; rich text effects want text as a
path. Three pieces of the model serve them, each following from the review of features and axes above: a style name
is part of a face's description, as axes are; an outline is the shape a face's glyph has at a size, as a mask is; a
stroke is paint, as a colour is.

| | CSS | DirectWrite | Core Text | Fuju |
|---|---|---|---|---|
| A face by style name | none (`font-weight`, `font-style`, `font-stretch` only) | the family's fonts' face names (`IDWriteFont::GetFaceNames`) and subfamily names (`GetInformationalStrings`) | `kCTFontStyleNameAttribute` | `FontDescriptor.StyleName`, with the weight, slant and width its words give (`FontDescriptor.FromStyleName`) |
| Whether a family exists | none (a missing family falls through the list) | `IDWriteFontCollection::FindFamilyName` | a descriptor with the family mandatory | `ITextSystem.HasFamily`, `FontResolution.TryResolveFont` |
| Glyph outlines | none (canvas and SVG draw text, they do not give its path) | `IDWriteFontFace::GetGlyphRunOutline` | `CTFontCreatePathForGlyph` | `ITextSystem.AppendGlyphOutline` into a `PathBuilder`; `TextLayout.AppendOutline` |
| Stroke | `-webkit-text-stroke`, `paint-order` | a geometry stroked by Direct2D | `kCTStrokeWidthAttributeName` (negative to fill too, always over) | `TextStroke` on a text node or span: colour, width, over or under the fill, join, blur |

The conclusions:

- **A style name is face identity.** It chooses a face as a weight does, so it is part of `FontDescriptor`, compared
  without regard to case, and a description with one resolves to a face of its own where the name finds one. Matching
  goes from the most exact to the least: a face of the family whose own style name it is (Core Text's style attribute,
  DirectWrite's face names, fontconfig's `style`, an application face's `name` table, subfamily 17 then 2), then a
  variable face's named instance of that name (the `fvar` instance's axis values, under those the description sets),
  then the weight, slant and width its words name (`FontStyleName.Parse`: "Semibold Condensed Italic" is 600, italic,
  `wdth` 75), which `FromStyleName` puts in the description. A file that names a style its font does not have still
  gets the nearest face.
- **Whether the family was found** is the text system's to say (`HasFamily`), because resolution never fails and the
  face that comes back cannot tell a missing family from the interface font's own. `FontResolution.TryResolveFont`
  resolves and asks, after the application's fonts have been passed on.
- **Outlines come from the text system that rasterises.** `AppendGlyphOutline` gives the shape the glyph's mask is
  made from: the face at the size (a variable face at its axes, its optical size following the size as for drawing),
  with what the system synthesises, in logical pixels and unhinted. The size is a parameter because an optical size
  axis makes the outline differ with it. Every contour is closed, so a stroke never caps one. A colour glyph has no
  outline and returns false; so does a glyph the web's browser draws. `TextLayout.AppendOutline` appends a whole
  layout where `Paint` draws it; a glyph-by-glyph consumer walks the public lines, runs and glyphs and gives each glyph
  a transform of its own, which is how a tracking per character or an animated glyph is drawn (the guide's
  `ShapedTitle`).
- **Text along a path is per-glyph transforms too.** `TextLayout.AppendOutlineAlongPath` places each glyph of the first
  line by the point of a `PathMeasure` (the path flattened to 1/16 px, with running lengths) at its advance's middle,
  turned to the path's tangent there, and appends it through `AppendGlyphOutline`; the result is an ordinary path, so
  every renderer and sink draws it.
- **Text under a turn is filled from outlines.** Under a scale and a translation the atlas rasterises each glyph at the
  size it is drawn at, so nothing is resampled. Under any other transform (a turn, a skew, a mirror, uneven scales:
  `ScenePaintTarget.DrawsGlyphsAsOutlines`, the scene transform of the current clip entry not being a scale and a
  translation) a glyph painted upright would be resampled, so `FillGlyphs` fills each mono glyph from its outline
  instead: `AppendGlyphOutline` at the run's size, tessellated once and kept in a `GlyphMeshCache` by font, glyph,
  size and device scale (4096 entries, emptied when full; a glyph without an outline is kept as a miss), then added as
  a `PathFill` at the glyph's place, so the GPU covers it through the transform with its multisampled coverage, exact
  at any angle. A glyph the text system gives no outline for (a colour glyph, or any glyph of a text system without
  outlines) keeps its sprite. Paint sinks get the run and the transform as before; a text stroke already follows
  outlines. A steady frame of turned text allocates nothing.
- **Glyphs with a transform each.** `PaintContext.DrawGlyphs(glyphs, transforms, fontSize, color)` (`ScenePaintTarget.GlyphTransforms.cs`)
  draws glyph `i` through `transforms[i]`, which carries the glyph's own space (origin at the pen position on the baseline, y down)
  into the node's units; a glyph's `X` is ignored and its `Y` is applied before the transform. A glyph whose transform is a
  uniform scale and a translation takes the atlas sprite at the scale it ends up at (or the outline, under a turned node).
  Any other transform fills the cached `GlyphMeshCache` mesh (keyed at the transform's scale to a sixteenth) with its points
  mapped on the CPU by the transform into a reused buffer: an affine map keeps the triangles valid, so a steady frame of
  hundreds of turned glyphs tessellates and allocates nothing and pushes no transform. A glyph without an outline (colour
  glyphs, a text system without outlines) is drawn from the atlas between a push and a pop of its own transform, one glyph at a time.
  A paint sink receives that form for every glyph: one glyph run between a `PushTransform` and a `PopTransform`.
- **Kerning, alignment and tracking need nothing new.** Kerning is the `kern` feature, alignment the layout's, and a
  uniform tracking is letter spacing (a Lottie tracking of `tr` is `tr / 1000` em); a tracking per character is a
  per-glyph offset in the consumer's own transform.
- **A stroke is paint, of a node or a span.** `TextStroke` is a colour (or a theme token), a width in logical pixels
  centred on the outline, whether it is drawn over the fill, a join (round by default, so that glyph corners do not
  spike) and a blur (`TextStroke.Blurred`): a blurred stroke is drawn with a blurred brush (`PaintBrush.Blurred`), the
  stroke's Gaussian silhouette and nothing sharp, and a sink gets the blur with the run, to draw as CSS's
  `text-shadow` with no offset. It never lays out again, and it is not inherited: like a span's decorations it belongs to the text it is set
  on, and a container's would reach every control's label. A span's own replaces the node's (`TextSpan.Stroke`).
- **Pay for use.** Text without a stroke runs none of it: `ScenePaintTarget.DrawGlyphs` strokes only a run whose stroke is
  visible, through `StrokeGlyphs` (`ScenePaintTarget.TextStroke.cs`), which builds the run's outlines into one reused
  `PathBuilder` and strokes it with the path primitives, under the atlas's masks or over them. Each glyph's outline is
  placed where the mask is drawn (its origin on the same quarter pixel, across and down),
  so the stroke meets the fill. Strokes are rebuilt when the text is painted again, not every frame: a retained node
  replays them. A text node draws a line that has strokes in three passes (the strokes under the fill, every run's
  fill, the strokes over it), neighbouring runs of one stroke as one path (`TextNode.PaintGlyphs`): a run's halo never
  covers the glyphs of the run beside it (text of a fallback font, a span), and where two runs' strokes meet a
  translucent one is blended once (`TheStrokesOfALinesRunsAreOneShapeUnderOrOverEveryRunsFill`). A selection is
  highlighted over the text and the selected glyphs stroked again over the highlight, clipped to it, so a translucent
  stroke is blended once there too.
- **What a `TextStroke` is not.** It is the stroke every place text is drawn can draw: one colour, as
  `-webkit-text-stroke`, Core Text's stroke attribute and a map style's halo are, so that a sink which draws text as
  text (a page's DOM) strokes it too. A gradient or a picture along a stroke is the outline as a path
  (`TextLayout.AppendOutline`) drawn with a stroked brush (`PaintBrush.Stroked`), on every renderer that draws paths.
  A stroke follows outlines, so what has none has no stroke: a colour glyph, which is a picture and is not stroked in a
  browser either, and a glyph the web's browser draws,
  for which the canvas gives a mask and never a path (a stroked mask from `strokeText` would be a second kind of
  stroke, joined to its neighbours' paths at no point and blended twice where they overlap; an application that
  strokes text of a script bundles a font for it). Text boxes take no stroke, drawn or native: a stroke belongs to
  text shown (a label, a title), and where the system draws the field its text is the system's.
- **Sinks** get the stroke with the run (`PaintGlyphRun.Stroke`, its colour resolved), as they get the features: a
  sink that draws the text as text strokes it itself. A run whose fill is transparent but whose stroke is not is still
  passed: outlined text.

Per system:

- **HarfRust** reads named instances and subfamily names from the faces it opens (`FontFace.NamedInstance`,
  `FontFaceInfo`) and asks fontconfig for the style (`FC_STYLE`); outlines come from `hr_font_draw_glyph_or_fail` into
  a path sink whose callbacks catch what the path throws. A synthetic oblique is slanted; a synthetic bold is the
  outline itself made heavier by `GlyphRendering.EmboldenFraction` of an em (`GlyphOutline.Embolden`, FreeType's
  `FT_Outline_EmboldenXY`: every point moved out along the bisector of its two edges), the one outline that is
  rasterised and that a stroke follows, under the fill or over it (`ASyntheticBoldIsTheOutlineItselfMadeHeavier`).
- **Core Text** matches the style attribute in the family (`FontTable.CreateFamilyStyleFont`) and an application
  face's named instance; outlines are `CTFontCreatePathForGlyph` of the sized font, read with `CGPathApply`, y flipped.
- **DirectWrite** compares the family's fonts' face names in every language, then their Win32 and typographic
  subfamily names, which its face names, derived from weight, stretch and style, need not be (`FontTable.FontNamed`).
  Its weight, stretch and style family model keeps a style's other words in the family's name, so a face styled "W300"
  is in a family "Family W300" of its own; a style name the family lacks is looked for in the families named after it
  with more words (`FontNamedInStyledFamily`), whose name the text formats then give. It gives the text formats the chosen font's own weight, style, stretch and axis values, so that a layout selects it again; an
  application's variable face's named instance comes from its `fvar`. Outlines are `GetGlyphRunOutline` into a geometry
  sink written in C# (`GeometrySink`), with the face's simulations.
- **`Fuju.Testing`'s text system** outlines each glyph as the box it fills, so tests of strokes and outlines see exact
  geometry.

Tests: `AppFontChecks.StyleNamesNameFaces` (a face found only by its name, a named instance's axes, the words' weight,
a missing family reported and an installed one found) and `GlyphOutlinesAreTheFacesInLogicalPixels`, on every system;
`tests/Fuju.Tests/Typography/TextStrokeTests.cs` (the stroke's place under or over the fill in pixels, a blurred stroke's
soft silhouette, what a sink gets, a span's own, repainting stroked text allocating nothing, a layout's outline); the guide's `MapLabels` and
`ShapedTitle`.

## Rich text and links

- **Spans.** `UI.Text(params TextSpan[])` with `Span(...)` (`src/Fuju/Typography/TextSpan.cs`): weight, italic,
  family, size, colour (fixed, token or tracked) and `TextDecorations` (`Underline`, `Strikethrough`, drawn at the
  font's own metrics). What a span does not set it takes from its text node. A span belongs to one node. Changing
  its text lays the node out again from the first character that differs, and `Append` adds to a buffer of the
  span's own. Changing its colour or decorations only repaints. `Span(() => ...)` tracks its text.
- **Changing the spans** (`TextNode.Spans.cs`). `ReplaceSpans` is the one change, and `SetSpans`, `AppendSpan`,
  `InsertSpans` and `RemoveSpans` reduce to it. Spans the change keeps (the same objects) are left alone.
  - **Style indices.** Each span holds a style index (`TextSpan.StyleId`) while it is in the node. The layout's runs
    and a link's node refer to that index, so they stay valid whatever is added or removed around the span. A new
    span in the place of a removed one takes over its index, and freed indices are given out again.
  - **What is laid out again.** The node keeps where each span starts (`_spanStarts`). It compares the old spans'
    text with the new and reports only the changed range to `OnTextEdited`, so a selection outside it stays. Edits
    since the last layout merge into one window, which reaches the source and `TextLayout.EditParagraphs` at the
    next measure. Only the new spans' fonts are resolved, and the source's style spans are rewritten from the first
    changed span on. `Content` is joined from the spans when it is read and kept until they change. A change of the
    node's own font, or a change between plain text and spans, lays everything out again.
  - **Plain text.** Setting `Content` on a plain node compares the texts in the same way.
- **Links.** `Hyperlink(text, onClick)` (a `HyperlinkSpan`) becomes a `HyperlinkNode` child of the text node
  (`src/Fuju/Controls/Hyperlink.cs`) that sits over the link's text: focusable, activated by click, Enter and Space,
  with the pointing-hand cursor. Its colours are `ThemeColors.Link`, `LinkPointerOver` under the pointer,
  `LinkPressed` pressed and `LinkDisabled`, which the Fluent design defines as WinUI's Hyperlink resources
  (`AccentTextFillColorPrimary`, `Secondary`, `Tertiary`, `AccentTextFillColorDisabled`); it is underlined except under
  the pointer or pressed outside high contrast, following WinUI's `CHyperlink::UpdateUnderline`. A link repaints alone
  when its state changes, and a link wrapped over two lines is hit only on the rectangles of its lines. Links stay
  Tab stops inside selectable text. A link node lives as long as its span is in the node: a kept link keeps its
  focus and hover across span changes, and a removed one leaves the tree. The link nodes are kept among the
  children in reading order, between the selection's glyph layer and its selection layer.
- **Backgrounds** (`TextSpan.Background`, `CornerRadius`, `Padding`; `src/Fuju/Nodes/TextNode.Backgrounds.cs`). The
  painter, `SpanBackgrounds`, is created by the first `Background(...)`, so text without backgrounds carries none of
  it. For each line it takes the first run of each span with a background, asks `GetRangeExtents` for the span's
  range on that line (one extent per bidi fragment), clips it to the line's content without hanging white space,
  and fills a rounded quad from the span font's ascent to its descent, within the line. The boxes are drawn before
  the glyphs, by the node or by its glyph layer when it is selectable, so links and the selection are drawn above
  them. A colour or radius change repaints only that layer (`OnSpanBackgroundChanged`). During a reveal a box takes
  the opacity of its span's first character on the line (`TextEffectRanges.OpacityAt`). The Fluent pair for inline
  code is `FluentColors.InlineCodeBackground` and `InlineCodeForeground` (`FluentTokens.md`, "Inline code").
- **Inline objects** (`InlineObjectSpan`, `UI.InlineObject`; `src/Fuju/Nodes/TextNode.Objects.cs`). The span's text
  is one U+FFFC and cannot be changed. Its node is held by an `InlineObjectNode`, a child of the text node kept among
  the link nodes in reading order. The text measures each holder before it lays out (the text's width, no height
  limit) and passes the size and baseline (the holder's `FirstLine`, which any node with text has, else the bottom)
  to the layout through its
  style span; a size change marks that one character edited, so only its paragraph is laid out again from there.
  Arrange places each holder at `TryGetObjectBox` and hides one whose character a line limit left out
  (`InlineObjectNode.IsCut`: not drawn, not hit). The holder is never hit itself, and `SelectionArea` treats it as a
  boundary, as it treats a nested area, so presses inside reach the node. `TextIn`, and with it copying and the
  semantic value, gives each object's alternative text. The glyph painter skips object runs, and reveal effects do
  not reach the node. `InlineObjects`, which does the measuring, placing and copying, is created by the first
  `InlineObjectSpan`.

## Selection

One engine selects text: `SelectionArea` (`src/Fuju/Controls/SelectionArea*.cs`). `.SelectionArea()` on a
container (`Modifiers.Selection.cs`) makes one; `.Selectable()` (`TextControls.cs`) makes an area of one around a
single text. Drag, double-click for a word, triple-click for a paragraph (a drag after either extends by that unit),
shift-click, `Shift` with the movements of `TextKeyBindings` (character, word, line or paragraph, document),
select-all and copy, in `ThemeColors.SelectionBackground` behind `SelectionForeground`.

- **Membership.** A node's area is the nearest one above it (`SelectionArea.Of`, `FindArea` in
  `SelectionArea.Tree.cs`); the walk stops at a subtree marked `.SelectionArea(false)` and at a node that takes
  presses (an `ITextInputTarget`, a following pointer tracker, a click), so the text of buttons, links and text boxes
  (with their header and help text) is not an area's. A joining area (`.Selectable()`'s area of one, or a
  container's `.SelectionArea(SelectionAreaMode.Joined)`) makes way for an area around it: what is inside it is a
  member of that area, to which it delegates its presses and keys (`Effective`); where only joining areas are above a
  node, the outermost is its area. A nested `.SelectionArea()` is an area of its own that the outer one passes over. There is no registry: the selection is two endpoints
  (`SelectionEndpoint`) held by the area, and its order is the tree's. Outside lazy lists an endpoint is a participant
  and an offset in it; inside one it is held by item (below).
- **Participants.** A `TextNode` takes part by being in an area; any node takes part with
  `.SelectionParticipant(ISelectionParticipant)`. A participant mounted inside an area asks it for its part
  (`TextMembership` for text, `NodeSelection.Mounted` for others), so text added between the ends is selected and a
  text leaving the tree is forgotten; an end in a participant that leaves clears the selection. A text's part
  (`SelectableText` in `TextSelection.cs`, a `TextBehavior`) is created the first time it is selected: text never
  selected carries nothing. An edit to a member text moves the ends in it as `TextBehavior.OnTextChanged` reports.
- **Moving the selection** changes only the participants between an end's old and new place
  (`SelectionArea.SetEndpoints`); the others are not visited.
- **Layers.** A selected text's glyphs move to a layer node of their own and the selection is drawn by another above
  them, both created on the first selection, so a moving selection repaints only the layers whose part changed
  (`AMovingSelectionRepaintsOnlyTheLayersWhosePartChanged`). A drag allocates nothing.
  After an edit, a text's selection layer repaints only when the changed lines (`TextLayout.ChangedTop`) reach the
  bottom of its rectangles; that includes the line just below, whose glyphs can reach into them. A layer laid out at
  another size repaints, as every node does.
- **Copy** is a walk from the start to the end (`SelectionArea.Content.cs`): each participant's part, a line break
  between two participants, empty text skipped. A container with `.SelectionContent(...)` is asked first for its
  whole part; the outermost that answers writes it, and its formats go with the text to
  `IClipboard.SetContentAsync`.
- **Lazy lists.** An item's nodes come and go with scrolling, so an endpoint inside a `ListNode` is held by item: the
  outermost list, then for each list level the item's index and a slot (the ordinal of a unit among the item's units
  in tree order, a unit being a participant or a list, the walk not entering either), then the offset in the
  participant; `SelectionEndpoint.ItemEnd` as the slot is the item's end. Order is by index, then slot, level by
  level, then offset. `PositionOf` builds a position from a live participant (`FramesOf` walks up through the
  lists), `ResolveLive` turns one back into a participant when its item is built, and `CompareUnits` places a live
  participant against the ends, so a rebuilt item's texts find their part when they mount and those of items not
  built are never visited. Applying a change walks only the live items between the ends.
  - **Source changes** reach the area through the `ListSelection` hook (`Node.Selection.cs`), called from
    `ListNode.ApplySourceChange` with the old-to-new index map and from `ListNode.OnMount` and `ListNode.OnUnmount`.
    Each end follows its item's new index; an end whose item was removed moves to the next surviving item's start
    (the start end) or the previous one's end (the end end). The search is bounded by the old selection so a reorder cannot bring
    unrelated neighbours into an empty range. A missing index in that range raises `SelectionChanged`, including when
    neither end was lost. An end with no
    surviving item on its side moves out of the list (`Beside`). A start takes the first position after the list,
    an end the last one before it. `NextPosition` looks into neighbouring lists. A start that reaches the list
    holding the end before that list mounts waits at its slot until the end has followed its key. Only then does
    the area compare the positions and raise the event. The selection clears if the ends meet or cross,
    including when the last participant's end meets the synthetic end of the same item (`NothingBetween`).
    When a nested list leaves the tree with its item, an end in it keeps the list's keys (`SelectionEndpoint.AwayAt`).
    `ListNode.Destroy` unmounts an item while it is still one of the list's items, so `FramesOf` finds its place.
    When the list is mounted again, those keys looked up in its source (`ListNode.SelectionIndexOf`) make the
    old-to-new map of what changed while it was away, followed as above, so an end never lands on the row that now
    has its old index. A copy that builds the item off-screen meanwhile follows that map for the copy only, and
    reads nothing of the list when an end has no row left on its side. An area
    recolours its participants only when an end was lost or items changed order. `SelectionArea.Selection` reads each
    outermost key from the list's source keys on demand. The endpoint keeps the inner keys alongside their
    indices and slots because the inner lists can disappear with the parent row. Snapshot equality uses the
    keys and slots at every level and ignores the indices. A `SelectionPosition` gives an item's end as
    `IsItemEnd` only (an item's end is always a position's innermost level): its `SlotAt` that level and its
    `Offset` throw rather than give `ItemEnd` or a zero that is no offset. Neither operation needs the template.
  - **Copy** walks items by index (`EmitList`). A wholly selected item is copied through the list's
    `.SelectionText(...)` or `.SelectionItemContent(...)` (`ListNode.AppendSelectionOf`) when there is one, on screen or not, so the result does not depend on the scroll position.
    Otherwise a live item is read in place, and an item that is not built is built off-screen: `ListNode.BuildDetached`
    runs the template in a new scope under the list, builds its components without mounting them
    (`Component.BuildDetached`), the same unit walk and `.SelectionContent` providers read it, and the scope is
    disposed. Nothing is mounted, laid out, shaped, focused or added to the semantic tree; the cost per item is the
    template call, its scope and components and the text objects, and a copy costs that per item it reads.
  - **Select-all** sets the ends to the first unit's start and the last unit's end, given for a list as its first and
    last index with no build. `Shift` with a movement past an item's edge moves the end to the next item and reveals
    it (`ScrollToIndex` when it is not built); a key pressed while the end's item is not built only reveals it. A
    press or drag maps its point to a live participant first.
  - **Lists of controls.** The internal lists of `TableView` and `TreeView` set `ListNode.ItemsTakePresses`, and an
    area passes over them like any node that takes presses; `GridView` tiles take presses themselves.
  - **Cost.** Scrolling with a selection costs what it costs without one plus a constant per built item that is
    selected (its `SelectableText` and two layers); nothing is proportional to the selection's size.
    Tests: `SelectionListTests` in `tests/Fuju.Tests/Controls/`.
- **Scrolling at an edge.** A drag held beyond the edge of a scroller around where it started scrolls that scroller
  on the window's animation clock (`EdgeScroller`, an `ISlottedAnimator`), and the selection follows the content
  arriving at the edge; the clock stops when the pointer comes back or is released.
- **Focus and keys.** An area takes focus on a press (`WindowInput.FocusFromPointer`, which neither scrolls nor
  shows keyboard focus) and is not a Tab stop, as WinUI's `TextBlock` with `IsTextSelectionEnabled` is not;
  `.TabStop(true)` makes it one. Its keys are a behaviour key handler, so a focused control inside it keeps its own.
- **Cursor.** The text cursor shows over member text only (a `CursorCondition` on the area's input), not over
  controls or gaps.
- **Accessibility.** Each member text exposes its own part of the selection and takes `SetTextSelection` within
  itself; the area has a "Copy" action, which copies the whole selection, items not built included. A lazy list's
  items that are not built are not in the semantic tree, so their part is not exposed until they are. Tests: `SelectionAreaTests` in `tests/Fuju.Tests/Controls/`.

## Text effects

`TextNode.Reveal(start, end, effect, delay)` (`src/Fuju/Nodes/TextNode.Effects.cs`) draws a range of a text node's
text through a `TextEffect` (`src/Fuju/Typography/TextEffect.cs`) until the effect's time is up. The effect is a pure
function: for a cluster's time since the reveal, its position in the range by cluster, word and line and the range's
counts of each (`TextEffectContext`, `TextEffectCounts`), its size and colour, it sets the cluster's opacity,
translation, scale and colour. It is a transition into the text's own look, so nothing outlives it.

- **Pay for use.** The node reaches its ranges through the abstract `TextEffectRanges`, created by the first
  `Reveal`; an application that reveals nothing links neither `RevealedRanges` nor its animator. The built-in effects
  (`TextEffects.Fade`, `FadeAndRise`) are one private class, linked only through their factory methods; their
  `TextEffectUnit` picks which index and count the stagger multiplies. Words and lines are counted only for a range
  whose effect says it uses them (`TextEffect.UsesWords`, `UsesLines`, read once when the range is added): an effect
  that numbers clusters only costs what it did before words and lines existed.
- **What is kept.** The ranges, sorted by start and never overlapping, in an array that grows and is reused: bounds,
  effect, reveal moment and delay, the counts and the duration they give (`GetDuration`), where the range's
  numbering starts (the word class of its first cluster, the paragraph and line it starts on) and a numbering
  cursor. Times are ticks, not `TimeSpan` fields (the range array is a struct array). Nothing is kept per character.
  A range added while another frame has not yet started it joins an adjacent one with the same effect and delay; a
  range over part of an older one cuts that part out of it, and the older range's remainders keep its reveal moment
  and count their clusters afresh.
- **Clusters** are counted from the layout (`ParagraphLayout.CountClusters`): grapheme clusters when the paragraph
  has a breaker, else the shaper's clusters, never half a surrogate pair. The first `Reveal` on an unwrapped node
  without a behaviour shapes it again with the Unicode breaker, as wrapping does, so that an emoji sequence or a letter
  with its accents is one cluster. Separators between paragraphs count for nothing. A range's counts are taken when it
  is first drawn or at the first frame after its text is laid out, and again after an edit or an overlap changes its
  bounds.
- **Words** go by double click's classes (`TextBoundaries.WordClassAt`), decided per cluster by its first character
  (`CountWords`): a cluster starts a word after white space or a paragraph break, and where the class changes between
  letters and the scripts written without spaces (ideographs, kana, Hangul). Punctuation, symbols and emoji stay with
  the word before them, so a word and its comma appear together; after them letters go on with the word (`don't`,
  `3.5`), text of a script written without spaces starts a word, and a word begun by punctuation takes what follows
  (`(word`). White space belongs to the word before it; white space at the start of a range belongs to the range's
  first word, and the range's first cluster is word 0 wherever in a word the range starts.
- **Lines** are the layout's: a cluster's line is the line of its paragraph whose start it has reached, numbered from
  the line holding the range's start (found by binary search over that paragraph's lines when the range is counted).
  A paragraph's last line runs to the next paragraph; text past the laid-out lines (a line limit) is on the last one.
  Every layout that changes something (`TextLayout.Layout` returning true) calls `TextEffectRanges.LaidOut`, which
  makes the ranges whose effects use lines count again, so their line count, their duration and their clusters' line
  indices follow the new lines; the other ranges keep their counts.
- **Drawing.** `TextNode.PaintGlyphs` asks, per visual run, whether a range touches it (a binary search); a run no
  range touches is drawn as before, with one `DrawGlyphs` call. A run a range touches is walked in logical order
  (a right-to-left run from its end of the glyph array), a cluster at a time: the cluster's characters run to the next
  cluster's, its range is found by binary search, and its indices come from the range's cursor, which counts clusters,
  words (by the class of the last cluster passed) and lines (by the paragraph and line it is on) forward and restarts
  only when the walk goes back (each frame, each pass). Clusters outside every range are gathered and drawn
  in one call. A cluster in a range is drawn with `PaintContext.DrawGlyphs` at the effect's opacity, which multiplies
  the mask colour's alpha and is a colour sprite's tint alpha (so emoji fade though the text colour's alpha does not
  reach them); its translation moves the baseline origin; a scale other than 1 goes through `PushTransform` about the
  centre of the cluster's advance on the baseline, so that colour glyphs take the scale ladder. The decorations of an
  affected run are drawn per cluster under it, at its opacity and moved with it. A caller that passes a colour of its
  own (a link's state, the selected-text pass) keeps it; the rest of the effect applies. Hit testing, carets, link and
  selection rectangles read the layout and never see the effect.
- **Frames.** `RevealedRanges` is an `ISlottedAnimator` on the window's clock while a range exists and the node is
  mounted. Each `Tick` sets the reveal moment of ranges added since the last frame (that frame's time plus the delay),
  drops the ranges whose duration has passed and repaints what draws the node's glyphs: the node or its glyph layer and
  its links (`InvalidateTextPaint`), or with a behaviour the node's whole subtree, which holds the selection layer. It
  never lays out. A tick in which every range is still in its delay repaints nothing. With no range left it returns
  false and the window asks for no more frames. A range added while the node is out of a window starts at its first
  frame in one; unmounting removes the animator and mounting adds it again, and the first tick then drops the ranges
  whose time has passed. A hidden node (`IsEffectivelyVisible` false) drops its ranges.
- **Reduced motion.** With `AnimationClock.ReducesMotion`, `Tick` drops every range, `Reveal` adds none, and painting
  ignores the ranges, so a range never shows a state between its start and its end.
- **Edits.** `TextNode.OnTextEdited` passes every edit on with the range it changed. A range after the edit moves with
  the text, text inserted inside a range joins it, and the part of a range the edit removed is dropped (the range with
  it when nothing is left); appended text leaves every range alone.
- **The bound.** A caller that reveals at most one range per frame has at most ⌈the longest duration ÷ the frame
  interval⌉ + 1 ranges alive, whatever the text's speed. A
  frame costs a binary search per run and per cluster of an affected run, and one pass over each range's text for
  numbering (a word class per cluster for an effect that uses words, a step per line passed for one that uses lines);
  a frame that lays the text out again adds a pass over the text of each range whose effect uses lines. Frames of a
  running fade or rise, by cluster, word or line, and steady frames afterwards, allocate nothing; an effect that scales rasterises glyphs at the sizes it passes
  through (a `.Scale` transition does not: it paints its subtree once at its end value and shows the current one
  through a transform).

## Text editing

`TextField`, `TextArea` and `PasswordBox` (`src/Fuju/Controls/TextControls.cs`) are all a `TextEditorNode`
(`src/Fuju/Controls/TextEditorNode*.cs`) over a platform-neutral editing core (`TextEditor*.cs`,
`TextBoundaries.cs`, `TextKeyBindings.cs`, `UndoHistory.cs`, in namespace `Fuju.Editing`).

- **Structure of the node.** The node is the frame (padding, background, border, state styles from
  `TextFieldStyles`). Inside, a `Scroller` of the node's own fills the frame within its border
  ([editing.md](editing.md#scrolling-a-long-document)); in it, a clipping viewport holds the text in chunk nodes of 64 paragraphs
  (`TextEditorNode.ChunkSize`) and the caret in a node of its own. A blink repaints the caret, a keystroke its
  chunk, a moving selection the chunks whose range changed; only the chunks in view are nodes, reused as the view
  moves. A chunk scrolled into view is painted, not replayed (`AChunkMovedByAWheelScrollReplaysAndOneScrolledIntoViewPaints`).
  The header and help text (`.Header`, `.HelpText`) sit outside the frame; `TextArea` has the Windows 11 auto-hiding
  scroll bar inside its border at the end edge, its scroller's. The wheel moves a text area's lines and, with
  `Shift`, a single-line field's text; a vertical wheel turn over a single-line field goes on to what is around it.
- **Caret and selection** move by grapheme, word, line, paragraph, page and document, in visual order with bidi;
  hit testing snaps to graphemes. Words (`TextBoundaries`) are runs of grapheme clusters of one class, a cluster
  classed by the code point it starts with: letters, digits and marks; ideographs; kana; Hangul; white space; any
  other cluster (punctuation, a symbol, an emoji with its modifiers, a flag, a ZWJ sequence) is a word of its own,
  forward and backward. Every word boundary is a grapheme boundary, so word movement, word deletion and double-click
  never split a cluster or leave a lone surrogate (`WordBoundariesFallBetweenGraphemeClusters`). The boundaries are
  public, for an editor outside the core ([editing.md](editing.md#text-and-its-boundaries)).
- **The caret blinks** through the public `CaretBlinker` ([editing.md](editing.md#what-the-window-gives-an-editor)),
  on the window's animation clock with the system's half period
  (`SystemAppearance.CaretBlinkMilliseconds`: `GetCaretBlinkTime` on Windows, GNOME's `cursor-blink-time` through
  the settings portal on Linux, none on the other systems), else 500 ms (WinUI's `DEFAULT_TEXTBOX_BLINK_TIME`); 0
  means steady.
  It runs only while the caret is shown (focused node, focused window, no selection), and between toggles it sleeps
  on a delayed frame (`WindowDelays`, `IPlatformWindow.RequestFrameAfter`, implemented on every platform), so
  an idle field asks for no frame per vsync (`ABlinkingCaretAsksForAFrameOnlyWhenItChanges`); blink frames allocate
  nothing.
  An edit or a move shows it solid.
- **Undo** (`UndoHistory`): typing coalesces into one step until the caret moves, another kind of edit happens,
  another editor edits, or a space follows a word; consecutive backspaces coalesce, and so do consecutive forward
  deletions. The history holds 500 steps.
- **Single-line paste** (`TextEditor.Filter`): trailing line breaks are dropped and every other break (CR LF counting
  as one) becomes a space, tabs are kept, as Firefox and Chromium do. Text set from code drops its line
  breaks. A typed Enter that arrives as text inserts nothing. Typed control characters are dropped.
- **Other behaviour:** maximum length cut at whole graphemes, read-only, password (U+25CF bullets, no copy or cut,
  moves as one word, never in the kill buffer), placeholder, select-all on keyboard focus, the clipboard, and the
  caret kept in view inside the field and through ancestor scrollers. Tests: `TextEditorTests`
  (`TheMaximumLengthStopsTypingAndCutsPastesAtWholeCharacters`, `APasswordNeverReachesTheKillBuffer`) and
  `TextControlTests` (`APasswordIsNeverCopied`) in `tests/Fuju.Tests/Editing/`.
- **Pay for use.** Grapheme, word, editing and selection code is reached only through the text controls,
  `.Selectable()` and the abstract types above; the counter carries none of it.
- **Native text field hosting.** On a sink window implementing `Fuju.Platform.IPlatformNativeTextFields` (`src/Fuju/Platform/NativeTextFields.cs`), `TextEditorNode` requests an `IPlatformNativeTextField` and delegates text display, caret/selection editing and platform IME to it while keeping Fuju's outer frame, header, help text, placeholder, bindings, validation, length limit, read-only guard and action buttons. The node hides its internal viewport and caret blinker and emits `IPaintSink.PlaceTextField(field, bounds)` in paint order; key presses still go through `IWindowEvents.OnKey` first. The field's own handlers and shortcuts see a key first; the keys of its editing key bindings (arrows, `Home`, `End`, the page keys, deletion, the clipboard, undo, `Enter` in a multi-line field) and every key during a composition then end there unhandled, so the native control acts on them and no container around the field (a scroller) or application shortcut takes them, as with a drawn field (`ACaretKeyGoesToTheNativeFieldNotToAScrollerAroundIt`); `Tab`, `Escape`, `Enter` in a single-line field and other shortcuts go on up the tree. A composition the platform reports (`INativeTextFieldClient.OnCompositionChanged`) becomes the editor's composition: shown, but outside the bound value, the change callback and the undo history until it is committed as one edit (`ComposedTextReachesTheBindingAndUndoOnlyWhenCommitted`). When the length limit or the binding changes what a commit leaves, the native field gets the document's text and selection once its composition ends, never while it composes; a change outside a composition commits it and starts another, whose positions are read in the field's text, moved as the correction moved it, and the binding reading back the corrected value leaves that composition in place (`ACommitTheBindingRewritesDuringAnotherCompositionReachesTheNativeFieldWhenItEnds`). What the editor filters out of a composition (a line break in a single-line field) is corrected the same way, the field's positions read past the difference (`ALineBreakASingleLineFieldTurnsIntoASpaceInACompositionIsCorrectedWhenItEnds`). The core ends a composition itself when it sets the field's text (an application change, a read-only revert) or takes its focus, whether or not the platform reports the end (`AnApplicationChangeDuringACompositionEndsIt`, `TakingTheFocusFromAComposingFieldCommitsWhatItComposed`; a read-only or disabled revert gives up what was composed, `AFieldMadeReadOnlyDuringACompositionGivesItUp`), and gives the field the keyboard focus back when the window is activated again. A report from the field is an event of the window (`EnterNativeReport`): between frames it first runs the work the application left pending, so that it applies to the values the application last set; when that work gives the field another text, an edit made before is applied to the new text and the field gets the result, and a composition change or a selection made before is dropped (`AnEditReportedWhileTheBindingHasAValuePendingIsAppliedToThatValue`, `ACompositionReportedWhileTheBindingHasAValuePendingIsGivenUpWithIt`); an edit whose range lies outside the document (reported against older text by a platform that ran the pending work itself) is applied clamped and the field gets the result (`AnEditOutsideTheTextAPlatformFlushedBeforeReportingIsAppliedAndGivenToTheField`). Each field has its own client, so a report from a field the editor no longer has, removed by that work too, is ignored (`AReportFromAFieldThePendingWorkRemovedIsIgnored`). Every report returns whether it was applied or given up (nothing of the edit is left, the selection was ignored, the composition not started), which a platform with a copy of its own of what was typed needs; an edit the application changed counts as applied, and the text the field was given within the call says what became of it. `NativeTextFieldTests` verifies synchronisation with `TestNativeTextField` (`LastReportApplied`).

### The document

`TextDocument` (`src/Fuju/Controls/TextDocument.cs`) is the plain-text document `TextArea(document)` edits in place,
for texts too large to rebuild as a string on every keystroke.

- **Storage** (`ParagraphBuffer.cs`): one paragraph per line, each a slice of the string it was loaded from until it
  is edited, then a buffer of its own; line breaks are stored as `\n`. Line offsets and line tops are prefix sums in
  Fenwick trees (`PrefixIndex<T>`, `src/Fuju/Typography/PrefixIndex.cs`), so typing inside a line updates them in
  O(log n); adding or removing lines rebuilds them in one linear pass.
- **Tracked state.** `Text`, `Length`, `LineCount`, `Version`, `CanUndo`, `CanRedo` are tracked; `TextChanged`
  reports each change with its range and the lines replaced (`TextChange`).
- **Undo belongs to the document**: edits from any text area showing it, and `Replace` from code, are steps of one
  history; setting `Text` clears it. Several areas on one document keep their own caret, selection, scroll and
  layout, and an edit through one moves the others' selections with the text. An area out of the tree catches up
  when it returns (`TextDocumentTests`).
- **A composition belongs to its editor**; the document holds accepted text only. The editor reads its text through
  `EditorText`: the document's paragraphs, with those the composition is in replaced by its own, so a composition
  costs its own paragraph however long the document is. Edits made elsewhere, undo included, go on meanwhile and move
  the composition with the text; one that changes the text it is to replace ends it
  (`AnEditElsewhereDuringACompositionLeavesNoneOfItInTheDocument`). A native field that composes is given such an
  edit when its composition ends, as setting its text would end it.
- **Lazy shaping** (`TextLayout.UseLazyShaping`, `TextLayout.Lazy.cs`): a text area with a bounded height shapes only
  the paragraphs in view and their chunks, plus any paragraph a caret, selection or movement reaches; the rest count
  at an estimated height. Tops are doubles, so a million-line document places lines to the pixel. Revealing the caret
  repeats until lines shaped above it stop moving it (`TheCaretRevealedInAWrappedLazyDocumentIsInView`). The lazy
  code is reached through the abstract `LazyMode`, created only by the editor. The width is that of the widest line
  shaped so far, and for wrapping text the total height and the scroll bar's proportions are estimates until lines
  are shaped. Besides the view's, `ShapedParagraphsKept` paragraphs (512 by default), those asked for most recently,
  stay shaped; past them by an eighth more, the least recently used are released together and keep their measured
  heights, so that scrolling through a long document holds a bounded memory and no top moves. Released in `Layout`,
  where nothing holds a paragraph's layout, a layout goes to a small pool that the next paragraphs shaped are laid out
  in, so that a steady scroll allocates nothing (`ScrollingALongDocumentHoldsTheViewAndTheParagraphsKeptAndAllocatesNothingOnceWarm`);
  released anywhere else (a scan asking for every paragraph), it is left to whoever may still hold it. Whatever reads
  a released paragraph, through `Paragraph`, shapes it again (`LazyShapingMatchesEagerLayoutAcrossEditsAndWidthChanges`
  with none kept).
- With a screen reader attached, the accessible text covers only the lines of the chunks in view.

### Editable inline objects

`InlineDocument` owns a `TextDocument` with the same paragraph buffer, editing commands and history as a plain
text area. Its public editing surface takes fragments so replacing text never has to infer identity from a string.
The application keeps an `InlineToken` (value reference and alternative text) and each insertion creates a distinct
occurrence. Each mounted view builds its own node and `InlineTokenContext` for that occurrence. Removing the node
permanently invalidates that context. Undo records keep the occurrence and an editor number, so a document with
history can release an unmounted view.

- Each object occupies one U+FFFC. An ordered list of occurrences distinguishes these positions from literal U+FFFC
  characters. A range lookup starts with a binary search. An edit that changes length moves the following entries.
  The layout and the editor force a grapheme boundary on either side of each object. Accessible text expands the
  alternative and maps the displayed character back to one editing position.
- `TextEditorNode.InlineView.cs` gives the layout a source with `StyleSpan.InlineObject` boxes from the nodes it
  measured. It places them over the text chunks at `TryGetObjectRect`. Nodes outside the viewport remain available
  to keyboard focus. The number of nodes grows with the number of occurrences, while paragraphs are shaped lazily.
  The editor uses the drawn input path from the start, even on platforms with native text fields.
- An edit scope defers the inline editors' notifications until all selections, objects and history agree.
  Composition retains the covered occurrences for cancellation or undo. Other views can edit outside it. History
  counts those edits in the coordinates of the document with the covered content restored.
- The system clipboard gets the plain text. With `IClipboard.SupportsCustomFormats` it also gets a random marker
  for the latest structured copy. The fragment stays with the source document. Paste checks the source, marker
  and text and abandons a delayed read if the target changes.

### Keys

- **Who handles a key first**. At each node from the focused one up: the application's `.OnKeyDown`
  handlers; then, if unhandled, the node's own control behaviour (`NodeInput.BehaviorKeyDown`, where the text box's
  editing keys live, as do every built-in control's); then click activation; then shortcuts. A character key without
  Control, Alt or Meta sent to a node that takes text stops there unhandled, so the platform makes text of it. The
  full rule belongs to input routing ([layout-and-input.md](layout-and-input.md)).
- **Editing keys** reach the text box as `TextCommand`s, through the public route every editor uses
  ([editing.md](editing.md#editing-keys-and-commands)): its key handler calls `KeyEventArgs.InterpretEditingKey()`, and
  its `OnTextCommand` performs what arrives, from the convention's `TextKeyBindings` table or, on macOS, from the
  system's key bindings (AppKit's and the user's `DefaultKeyBinding.dict`). The selector map is
  `src/Fuju.Apple/MacOS/MacWindow.TextCommands.cs`; the view also implements the Edit-menu actions (`copy:`, `undo:`,
  and so on) and `validateUserInterfaceItem:`. Home, End, Page Up and Page Down therefore scroll without moving the
  caret on macOS, as in TextEdit. The bindings of each table are listed in
  [`../guide/controls/text-input.md`](../guide/controls/text-input.md), "Key bindings".
- **The convention's behaviours.** On Windows' convention Up on the first line and Down on the last do not move; on the
  Mac's they go to the start and the end, and a word step to the right ends at the word's end
  (`TextEditor.Convention`).

### Input methods

The platform contract for compositions is in `IWindowEvents` and `IPlatformWindow.SetTextInput`
(`src/Fuju/Platform/IPlatform.cs`, `TextInput.cs`); see [platforms.md](platforms.md). On the editor's side:

- Marked text shows in the place of the selection, in its own editor, and is committed as one undo step; cancelling
  restores the selection; losing focus cancels it. In an `InlineDocument` it sits in the document meanwhile, outside
  the undo history. The change handler hears of the document's changes, so a composition that enters nothing is not
  written (`TheBindingIsWrittenWhenTheDocumentChangesAndNotByACompositionThatEntersNothing`). A binding runs at the
  next frame or before the window's next event, so it can read back a commit while the composition that followed it is under way: a value equal to what the field last pushed and
  to its text without the composition is not an application change and leaves the composition in place
  (`TheBindingReadingBackACommitKeepsTheCompositionThatFollowedIt`). The candidate window is anchored at the caret
  through the reported caret bounds, or, where the platform asks for it (macOS), at the range the input method works
  on.
- **Clauses.** `OnCompositionUpdate` has an overload carrying `ReadOnlySpan<CompositionClause>`; each clause is
  underlined thin and the target clause thick, with a gap between clauses. macOS reads them from the marked text's
  attributes (`MacWindow.Clauses.cs`), Windows from `GCS_COMPCLAUSE` and `GCS_COMPATTR` (`InputMethodContext.cs`),
  IBus on X11 from where its preedit attributes begin and end (`IBusText.cs`). Without clauses (Wayland's
  text-input-v3, iOS, Android and the web) the underline is derived from the composition's selection.
- **The text around the caret** (`TextEditor.InputMethod.cs`, `TextEditorNode.InputMethod.cs`). The text box
  reports its length, selection, composition and its text's version as `ITextInputTarget.Content`, reads ranges
  for the input method and applies its replacements and selection moves: a replacement commits the composition as it
  stands, is one undo step, puts the caret after the new text when the selection was inside the range and otherwise
  moves each end of the selection with the text. It also gives where a range is shown (the part on its first line,
  `ITextInputTarget.TextBounds`, and the part on each line, its overload over a span) and which character is under a point (`HitTestText`, -1 past a line's end). A
  password box reports nothing, reads as empty, shows only its caret and has no character under any point. iOS and
  Android give it to the keyboard, whose suggestions, autocorrection and automatic capitals therefore work as in a
  system text field, per purpose (free text gets all three; a search box gets no capitals, and on Android no
  corrections; addresses and numbers none); iOS's inline predictions stay off. macOS gives it to the input method
  through `NSTextInputClient`, so reconversion and the accent menu replace text in the box. On Windows the input method
  reads it for reconversion and for the context of its predictions; on Linux (Wayland and IBus) it is told it as the
  surrounding text and deletes around the caret through it.

## Unicode algorithms

`src/Fuju/Typography/Unicode/` implements, against Unicode 18.0.0 (`UnicodeProperties.Version`): the property
lookups (`UnicodeProperties`: bidi class, paired brackets, mirroring, script and script extensions, ISO 15924 codes,
the emoji properties; internally line break, grapheme cluster break, Indic conjunct break and East Asian width),
UAX #9 (`BidiResolver`: paragraph levels, line levels by rule L1, visual runs by rule L2), UAX #14 (`LineBreaker`,
internal, default rules without tailoring), UAX #29 extended grapheme clusters (`GraphemeClusters`, internal) and
UAX #24 script runs (`ScriptItemizer`).

- **Who uses them.** The core's paragraph layout uses `BidiResolver` on every platform, and `LineBreaker` and
  `GraphemeClusters` through `UnicodeTextBreaker` (wrapping, selection, editing). The HarfRust text system (Linux,
  Android and the web) uses `ScriptItemizer` and `GetIso15924Code` inside `ShapeRun`. Core Text and DirectWrite
  itemise scripts themselves, so macOS, iOS and Windows applications do not link the itemiser.
- **Tables are generated** by `tools/unicode/GenerateUnicodeData.cs` from the Unicode Character Database files pinned
  by SHA-256 in `tools/unicode/ucd-18.0.0.sha256`; it writes the tries into `Generated/` and the conformance files,
  Brotli-compressed, into `tests/Fuju.Tests/Typography/Unicode/Data/`. Running it twice gives byte-identical output.
  Do not edit generated files by hand.
- **Each lookup has its own table**, so a program pays only for the tables of the lookups it calls. The BCL's
  `CharUnicodeInfo` and `StringInfo` are not used: their data is from an older Unicode version.
- **Every table is stored as bytes** (`ReadOnlySpan<byte>`) and read through `PackedData`: a wider `ReadOnlySpan`
  over static data allocates on every access in Debug and Hot Reload builds (the constructs table in
  `../architecture.md`).
- **No enum arrays or spans in the APIs.** `LineBreaker.GetOpportunities` writes bytes, `GetScriptExtensions` returns
  a view of the tables and `OutlineRasterizer.Append` takes its verbs as bytes, because an array or stack span of an
  enum type keeps the base library's enum formatting.
- **What is not done**: dictionary-based breaking for Thai, Lao, Khmer and Myanmar (a run of them is one unbreakable
  word, and layout falls back to grapheme boundaries), any tailoring, bidi rule L3 (left to the shaper) and
  mirroring (rule L4, which the shaper applies). The script itemiser does not pair quotation marks and tracks up to
  32 open brackets.
- **Threading and allocation.** A `BidiResolver` owns scratch buffers: one per thread (the core keeps one for the UI
  thread); its static members are thread-safe. Nothing allocates once warm.
- **Tests.** The four conformance files (`BidiTest.txt`, `BidiCharacterTest.txt`, `LineBreakTest.txt`,
  `GraphemeBreakTest.txt`) pass in full (`BidiConformanceTests`, `SegmentationConformanceTests`); the script
  itemiser has no conformance file and is covered by unit tests (`ScriptItemizerTests`). The data is copied next to
  the test assembly and into the published test executable (`data/unicode/`), where the tests read it.

## The glyph rasteriser

`OutlineRasterizer` (`src/Fuju/Typography/Rasterization/`) fills an outline (move, line, quadratic, cubic, through
an `OutlineTransform`) with the non-zero rule into an exact-area coverage mask, without hinting. The HarfRust text
system (Linux, Android and the web) uses it for every glyph; macOS, iOS and Windows use their system rasterisers.

- **Method.** Signed-area accumulation as in font-rs and FreeType, in fixed point with y snapped to 1/1024 pixel so
  each row cancels exactly. Accumulation is
  wrong where different winding numbers meet inside one pixel, as with the overlapping contours of variable fonts;
  with `ResolvesOverlaps` (on by default) those pixels are found through monotone chains and computed exactly. Curves
  are flattened to 1/128 pixel (`FlatteningTolerance`).
- **Coverage stays linear in area.** Gamma, contrast and stem darkening depend on the text colour and the target and
  belong to the caller (a correction in the renderer, as `GlyphCorrection` is for the HarfRust text system, or a filter
  on the outline before `Begin`).
- **Limits.** Masks larger than `MaxDimension` (4096) and non-finite or far-off coordinates give an empty result.
- **Reuse.** One instance per thread; once warm it allocates only the returned mask.

## The text stack of each system

| System | Fonts | Shaping and fallback | Rasterisation |
|---|---|---|---|
| macOS and iOS (`CoreTextSystem`) | Core Text; interface font San Francisco | One `CTTypesetter` per run with `kCTTypesetterOptionForcedEmbeddingLevel` set to the run's level; Core Text itemises, falls back, kerns and forms ligatures | Core Graphics into an alpha-only context, with macOS' font smoothing for the text colour (`GlyphRendering.cs`) |
| Windows (`DirectWriteTextSystem`) | the system font collection; interface font from `SPI_GETNONCLIENTMETRICS` | One `IDWriteTextLayout` per run, with LRO or RLO in front of the run so DirectWrite does not resolve directions again (the override's own cluster is dropped); DirectWrite itemises and falls back, steered by the run's language or the user's locale | `IDWriteGlyphRunAnalysis` at the requested subpixel origin on both axes (`GlyphRasterizer.cs`), symmetric rendering without grid fitting; DirectWrite's enhanced contrast and gamma in the renderer |
| Linux (`LinuxTextSystem`) | fontconfig, loaded at run time; interface font the desktop's (GNOME's or KDE's setting) when fontconfig has it, else `sans-serif` | HarfRust from the native library, per script piece, with the whole paragraph as context; fallback per cluster through fontconfig's sorted lists | Skrifa's outlines, through HarfRust's draw callbacks, into `OutlineRasterizer`; no hinting |
| Android (`AndroidTextSystem`) | the system's `font_fallback.xml` or `fonts.xml` (`AndroidFontCatalog`); interface font `sans-serif` | as on Linux, with the fallback lists of the system's font configuration | as on Linux |
| Web (`WebTextSystem`) | only fonts given to `AddFont`: the bundled `default.ttf` (`FujuWebDefaultFont`) and the application's `FujuWebFont` items (`WebFontCatalog`) | as on Linux among those fonts; text none of them covers is measured and drawn by the browser in the user's fonts (`BrowserFallbackGlyphs`, a 2D canvas) | as on Linux; the browser's pixels for fallback text |

Linux, Android and the web share one implementation, `HarfRustTextSystem` (`src/Shared/Typography/`, compiled into
each of the three platform assemblies), over a catalog of the platform's faces (`IFontCatalog`). Neither Core Text
nor DirectWrite uses the context outside the run, so on macOS, iOS and Windows Arabic letters do not join across a
change of style; with HarfRust they do (`ArabicJoinsAcrossAChangeOfStyle`). Core Text calls each drain an
autorelease pool, and `CoreTextSystem` loads AppKit on macOS before its first font (see the Apple bindings in
[platforms.md](platforms.md)).

### The HarfRust text system: Linux, Android and the web

`HarfRustTextSystem` (`src/Shared/Typography/`, internal) is the text system of Linux, Android and the web, each
wrapping it in a public class of its own (`LinuxTextSystem`, `AndroidTextSystem`, `WebTextSystem`, with
`UnavailableReason` on the first two) over the platform's catalog of faces (`IFontCatalog`: `FontCatalog` on Linux,
`AndroidFontCatalog`, `WebFontCatalog`). `LinuxTextSystem`'s XML remarks are the detailed specification.

- **Fonts.** On Linux fontconfig (`libfontconfig.so.1`, `Interop/Fontconfig.cs`) is opened with `dlopen`; a family
  counts as found only when fontconfig's match carries that name (or it is a generic name), otherwise the interface
  font is used, as the contract says. Android reads the system's font configuration (`AndroidFontsXml.cs`); the web
  knows only the fonts given to `AddFont`. Font files are memory-mapped read-only (`FontFace`, `NativeFileMap`), so
  their pages are shared with other processes; HarfRust's own loader would read the whole file. An application's font
  is copied into memory the text system owns. Without fontconfig or fonts every font is an empty face with half an em
  of advance and no ink, so layout does not collapse and nothing is drawn.
- **Shaping** (`Interop/HarfRust.cs`, `[LibraryImport]` into the native library; the C API follows HarfBuzz's with
  `hr_` names). Each run is split by script with `ScriptItemizer`, cut into pieces of one face, and each piece shaped
  in the run's direction with the paragraph as context; pieces are appended in visual order.
- **Fallback and language** (`TextSegmentation.cs`). Faces are chosen per cluster, through the catalog's sorted
  fallback lists; clusters are approximated from the bidirectional class and a few ranges (`Clusters`), so the text
  system needs no grapheme tables. A language the run states (`ShapingRun.Language`) decides Han and goes to HarfRust
  as it is; otherwise the language is inferred from the script: Han text takes a Japanese face in a paragraph with
  kana and a Korean one with Hangul, else the locale decides (`LC_ALL`, `LC_CTYPE`, `LANG`); emoji presentation uses
  the emoji fallback list. On the web, text that no loaded font covers goes to `BrowserFallbackGlyphs`
  (`IFallbackGlyphSource`), whose glyphs are clusters, or words of a joining script, measured and drawn whole by the
  browser.
- **Metrics** come from the `hhea`, `OS/2` and `post` tables; a variable face's metric variations (`MVAR`) are applied
  at its instance (`MetricVariations.cs`). Variable faces are set on their `wght` axis, and on `ital` or `slnt` when
  no italic face exists; a description's axes and an optical size that follows the size are set over these (see
  "Font features, variable axes and letter spacing").
- **Synthetic styles** (`GlyphRendering.cs`), only when the system has no real face: bold by making the outline
  1/24 em heavier (`GlyphOutline.Embolden`), with the advance grown as much; italic as a 12° slant. Where fontconfig's
  configuration fakes a weight or slant, the face's real style is recovered.
- **Gamma.** The masks are linear coverage; the renderer corrects them for the text colour as on Windows, at Windows'
  defaults (gamma 1.8, enhanced contrast 1.0). The browser's masks of fallback text, which are what it blends for black
  text, are first turned into the linear coverage that the correction makes them from (`GlyphRendering.Uncorrect`), so
  that black text stays as the browser draws it and other colours match the text beside it.
- **SVG text.** At start the text system sets `Fuju.Imaging.SvgFontFamilies.SansSerif`, when nothing has, to the
  interface font's family, because resvg would otherwise look for Arial.
- **Allocation.** Warm shaping allocates nothing, fallback and multi-character clusters included; rasterising
  allocates only the mask.

### Colour emoji

Emoji are drawn in colour on every system, by the system's emoji font (on the web, by the browser, unless a font the
application loaded has them). The path, from shaping to the screen:

- **Detection.** `RasterizeGlyph` answers `GlyphBitmap.ColorGlyph` for a glyph with a colour representation. The
  glyph atlas keeps that fact per face, glyph and size (`GlyphAtlas`, an entry without a mask), so neither a frame
  nor a scale animation asks the text system again.
- **Drawing.** `ScenePaintTarget.FillGlyphs` takes one branch for such a glyph (`ScenePaintTarget.ColorGlyphs.cs`): the
  pixels come from the window's colour glyph cache and are drawn as a `PolySprite`, in the run's order with its other
  glyphs, so batching and z-order are those of text. The selected-text pass of the editor (`TextPainter`) skips
  colour glyphs, so they are not composited twice; `SelectionLayerNode` draws them above its opaque highlight.
- **Full opacity.** A colour glyph is drawn in its own colours at full opacity whatever the alpha of the text colour,
  because Core Text and Direct2D draw them so and Fluent's translucent text colours would
  otherwise wash every emoji out. Only the alpha is dropped: the colour still reaches the parts of a COLR glyph in the
  foreground colour, and a fully transparent colour draws nothing. The node's opacity, which goes through a layer,
  fades emoji with the text, and so does a [text effect](#text-effects)'s, which reaches the sprite as its tint's alpha. Reversing the decision is one line (`Tint` in `ScenePaintTarget.ColorGlyphs.cs`).
- **The cache** (`ColorGlyphAtlas.cs`, owned by `GlyphAtlas.Colors` and created on the first colour glyph, so a
  window without emoji has none): an `Rgba8Premultiplied` `AtlasAllocator` of its own, with pages of 1024 texels and
  a budget of 8 MiB (`DefaultBudgetBytes`); a glyph too large for a page gets a texture of its own. The key is face,
  glyph, font size and rasterisation scale, plus the text colour only for a glyph whose `UsesForeground` is set. There
  are no variants for positions inside a pixel: one picture is drawn where the glyph falls, filtered, which a picture
  bears and which is a sixteenth of the memory and rasterisations of a mask's positions. Core Text puts an emoji's
  bitmap on whole pixels, up to three quarters of one beside its place; the rasteriser draws it with the edges of its
  bounds there already and gives the shift back in the bitmap's offsets, so an emoji sits where its line puts it
  (`ColorGlyphPlacementTests`). Direct2D's own snapping is switched off, and HarfRust's painter resamples a strike into its
  exact box. Chromium's canvas draws a bitmap emoji on whole pixels and does not tell a page by how much it moved it. The palette is not in the key: every system draws CPAL
  palette 0 in light and dark themes alike (see below).
- **The scale ladder.** At the window's own scale a glyph is rasterised at exactly the drawn size, so on a whole pixel Metal shows
  Core Text's pixels exactly and Direct3D and wgpu within one step per channel. Under a paint-time scale
  (the painted scale of `.Scale(...)`, a zoom, a text effect that scales) the rasterisation scale is rounded up to a
  quarter octave (`ColorGlyphAtlas.RasterScale`, `LadderStepsPerOctave` = 4) and the sprite is drawn filtered, at most
  16 % below its raster, which bilinear filtering handles without mipmaps; a scale that changes every frame, as a text
  effect's does, rasterises each emoji once per quarter octave it passes through.
- **Eviction and replay.** The allocator's rules are the glyph atlas's (see [graphics.md](graphics.md#textures-atlases-and-images)).
  Because every colour sprite samples exactly one whole slot, the colour allocator runs in `exactSources` mode: the
  previous scene's `PolySprite`s protect their slots by texel origin, as glyph masks do, so a replayed node never
  samples an evicted emoji. With `FujuColorGlyphs=false` the scan of `PolySprite`s is trimmed with the rest.
- **Glyphs that take long.** Where the text system has `RasterizeColorGlyphAsync`, a window's frame draws one new glyph
  at once, so that an emoji just typed is there without a blink, and asks for at most eight others at a time
  (`ColorGlyphAtlas.MaxRequests`). A glyph that is not there yet is drawn from the nearest other size the cache has, or
  its place stays empty; layout has its advance already, so nothing moves when it comes. When one is done, the nodes that lack
  some paint again (`ScenePaintTarget.RepaintMissingGlyphs`) and ask for what they still lack, so what was scrolled past
  costs nothing. A recording made without a glyph is made again. A picture painted once (a drag image) waits for all.
- **Renderer reset.** The cache keeps no pixels; everything is rasterised again from the text system. On
  `IWindowEvents.OnRendererReset`, `GlyphAtlas.ResetContents` calls `ColorGlyphAtlas.ResetContents`, which evicts every
  entry and keeps the pages, and the window paints the next frame in full. No renderer holds a colour-glyph object of
  its own (Windows draws them with a software Direct2D target, not on the renderer's device).
- **Caret stops are grapheme boundaries.** `ParagraphLayout` marks the inside of every extended grapheme cluster
  (`TextBreaker.MarkGraphemeInteriors`, `GraphemeClusters.MarkInteriors`, one linear forward pass), whatever clusters
  the shaper made, so hit testing, carets, selection extents, wrapping and the ellipsis never fall inside a sequence
  joined with U+200D, a flag (even one drawn as two letters), a keycap or a surrogate pair. This is done only when the
  paragraph has a breaker (wrapping, selectable or edited text), so a plain label carries no grapheme tables.
- **Palettes.** Every system draws a colour font's CPAL palette 0 whatever the theme, and so does Fuju. Neither
  Core Text nor Direct2D takes a theme (Direct2D and DirectWrite take an explicit palette index; Core Text publishes no palette
  selection), nor do cairo (`CAIRO_COLOR_PALETTE_DEFAULT` is 0) or FreeType (`FT_Palette_Select` takes an index). The
  system emoji fonts have one palette or none (Segoe UI Emoji and Fedora's Noto Color Emoji one, Apple Color Emoji
  and Ubuntu's CBDT Noto none). The evidence is in the remarks of each platform's colour rasteriser.
- **The switch.** `<FujuColorGlyphs>false</FujuColorGlyphs>` sets the feature switch `Fuju.ColorGlyphs.IsSupported`
  (`ColorGlyphSupport`) to a trimmed constant false; the colour cache, the drawing branch and every platform's colour
  rasteriser leave the binary, and a colour glyph is a blank entry with its advance.

Per system:

- **macOS and iOS** (`Fuju.Apple/Typography/ColorGlyphRasterizer.cs`): `CTFontDrawGlyphs` into a reused premultiplied RGBA
  `CGBitmapContext` in sRGB, the space images are decoded into. Core Text picks the sbix strike for the device size.
  A face with a `COLR` table reports `UsesForeground`.
- **Windows** (`Fuju.Windows/Typography/ColorGlyphRasterizer.cs`): Segoe UI Emoji on Windows 11 is COLRv1 (3,487
  paint graphs, 159 with COLRv0 layers too), drawn by `ID2D1DeviceContext7::DrawPaintGlyphRun` on a software WIC
  bitmap target; other formats go through `DrawGlyphRunWithColorSupport`. Detection asks the face's
  `IDWritePaintReader` first and `IDWriteFactory8::TranslateColorGlyphRun` only for glyphs without a paint graph.
  Without `ID2D1DeviceContext7` (Windows 10) the paint reader is not asked: only the older formats count, found by
  `TranslateColorGlyphRun` (`IDWriteFactory4`'s where there is no `IDWriteFactory8`) and drawn layer by layer, and a
  glyph that has only a paint graph is a mask of its outline. A U+FE0F sequence is set in Segoe UI Emoji and a U+FE0E one in Segoe UI Symbol
  (`DirectWriteTextSystem.ApplyPresentation`), which DirectWrite's fallback does not do. Segoe UI Emoji has no flags,
  so a flag is two letters, as in Windows' own applications. Direct2D takes about 4 ms over a glyph new to it, and is no
  faster on several threads, so an application's windows have `ColorGlyphQueue` draw them one after another on a thread
  of the pool, with a Direct2D factory of its own; a `DirectWriteTextSystem` that a test makes draws all at once.
- **Linux, Android and the web** (`Shared/Typography/ColorGlyphPainter.cs`, `Compositing.cs`): Fuju composites the
  paint graph itself from HarfRust's paint callbacks (the native library's `harfrust-paint` feature): COLR v0 and v1
  with every gradient, extend and composite mode, clips through the core's `OutlineRasterizer` (`FinishInto`, into
  kept buffers, so a warm rasterisation allocates only its result), CBDT and sbix PNG strikes decoded by `PngDecoder`
  and area-filtered. SVG glyphs draw as their outline. On the web, emoji that no loaded font has are drawn by the
  browser (`BrowserFallbackGlyphs`), which tells a colour glyph by its drawing in black coming out in colours of its
  own.
