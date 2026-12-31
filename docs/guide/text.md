# Text

This page covers text that an application shows: labels, fonts and sizes, wrapping, alignment, rich text with
links, text the user can select, and right-to-left scripts. Text the user edits is on
[Text input](controls/text-input.md). Read [State and structure](state.md) first: a label that changes is a
tracked lambda, like every other changing value in Fuju.

## Labels

`Text(...)` creates a text node. Given a string, the text is fixed; given a lambda, the lambda is a tracked
computation, and the node shows its new value whenever state it read changes.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Text/Labels.cs#labels -->
```csharp
public sealed partial class Inbox : Component
{
    [State] public partial int Unread { get; set; }

    protected override Node Build() =>
        Column(
            Text("Inbox"),                                    // fixed
            Text(() => $"{Unread} unread").TestId("unread")   // tracked: re-runs when Unread changes
        );
}
```
<!-- endsnippet -->

The node is as wide as its widest line and as tall as its lines. It takes no focus and no input unless you make
it [selectable](#selectable-text). The current text is `TextNode.Content`; tests read it.

## Fonts, sizes and the type ramp

Without settings, text is 14 px, regular, in `FluentTextStyles.TextFamily` (Segoe UI Variable Text, then Segoe UI
Variable, then Segoe UI, then the system's interface font), in the theme's primary text colour. Where the Segoe fonts
are not installed (macOS, iOS, Linux, Android and the web), the system's interface font is used (see
[the text system on each system](#the-text-system-on-each-system)).

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Text/Labels.cs#fonts -->
```csharp
Text("Settings").TextStyle(FluentTextStyles.Title),
Text("Bold body").FontWeight(700),
Text("Larger").FontSize(20),
Text("Code").Font(new FontFamily("Cascadia Code", "Menlo", "Consolas")),
Text("Quote").Font(new FontFamily("Georgia")).Italic()
```
<!-- endsnippet -->

- `.TextStyle(...)` picks an entry of the Fluent type ramp in `FluentTextStyles`. Each entry is a family, a size, a
  line height and a weight, taken from WinUI:

  | Entry | Size / line height | Weight |
  |---|---|---|
  | `Caption` | 12 / 16 | regular |
  | `Body` | 14 / 20 | regular |
  | `BodyStrong` | 14 / 20 | semibold |
  | `BodyLarge` | 18 / 24 | regular |
  | `BodyLargeStrong` | 18 / 24 | semibold |
  | `Subtitle` | 20 / 28 | semibold |
  | `Title` | 28 / 36 | semibold |
  | `TitleLarge` | 40 / 52 | semibold |
  | `Display` | 68 / 92 | semibold |
  | `Default` | 14 / the font's own | regular |
  | `Code` | 14 / 20, in the system's monospaced family | regular |

  `Code` is not WinUI's: the type ramp has no style for code. It is the core's `ThemeTextStyles.Code`, so an editor or
  terminal that uses no Fluent styles has it too, in `FontFamily.Monospace` (Cascadia Mono, else Consolas, on Windows;
  SF Mono on Apple systems).

  Properties set directly, such as `.FontSize(...)`, win over the entry. The families name Segoe UI Variable's
  optical sizes (Small, Text, Display); on Windows the entries keep the optical size their family names, as WinUI's do.
- `.FontSize(size)` is in logical pixels. `.FontWeight(weight)` is on the usual 100 to 900 scale: 400 is regular,
  600 semibold, 700 bold. `.LineHeight(height)` sets a fixed line height in logical pixels; the extra space is
  shared above and below the text. Each line is a whole number of device pixels above and below its baseline (the
  font's ascent and descent, a fixed height and the space shared out are rounded to the display's pixels), so a
  baseline falls on the same pixel row wherever the text is placed.
- `.TextEdges(top, bottom)` says where the text's box starts above its first line and ends below its last. By default
  it holds whole lines (`TextTopEdge.Line`, `TextBottomEdge.Line`). A font leaves more room above its letters than
  below them, so letters centred by whole lines stand a little low (up to a pixel at 14 px); see
  [Centring by the letters](#centring-by-the-letters).
- `.Font(new FontFamily(...))` takes a list of family names, most preferred first. The first name that the system
  has (or that the application [loaded](#fonts-of-your-own)) is used; if it has none of them, the system's
  interface font is used.
- `.Italic()` makes the text italic, and `.Italic(false)` upright again; it also takes a tracked function
  (`.Italic(() => IsQuote)`). A span can be italic on its own (see [Rich text](#rich-text)).
- `.Font(new FontDescriptor(family, weight, italic))` names one face exactly: one family name (no list), a weight
  and a slant, all three replacing what the text inherits. It is the text system's own description of a face; for
  application text the three modifiers above say the same thing, take a list and inherit.

Within the family, the system picks the face nearest the weight and slant asked for. On Windows, Linux, Android and
the web, the text system synthesises bold or oblique where a family has no such face; Core Text (macOS and iOS) uses
the nearest face.

### Centring by the letters

A badge, a large number or a label in a tight box looks centred when its letters are, not its lines. `.TextEdges(...)`
moves the edges of the text's box to them, as CSS's `text-box-trim` and WinUI's `TextLineBounds` do, and everything
that places the text by its box (alignment, padding, a gap) then measures from the letters:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Text/CountBadge.cs#edges -->
```csharp
public static Node Count(int value) =>
    Stack(Text($"{value}").FontSize(11).FontWeight(600).TextEdges(TextTopEdge.CapHeight, TextBottomEdge.Baseline))
        .Height(20).MinWidth(20).Padding(horizontal: 6, vertical: 0).CornerRadius(10)
        .Background(FluentColors.AccentFillColorDefault).Foreground(FluentColors.TextOnAccentFillColorPrimary)
        .AlignItems(Align.Center).AlignSelf(Align.Start).TestId("count");
```
<!-- endsnippet -->

| Top edge | The box starts at |
| --- | --- |
| `Line` (the default) | the first line's top |
| `Text` | the font's ascent, leaving out what a set line height adds above it |
| `CapHeight` | the top of the capital letters |
| `XHeight` | the top of the small letters without ascenders |

| Bottom edge | The box ends at |
| --- | --- |
| `Line` (the default) | the last line's bottom |
| `Text` | the font's descent, leaving out what a set line height adds below it |
| `Baseline` | the last line's baseline |

Only the box changes. The lines keep their distance, and the glyphs, a selection's highlight and an underline are drawn
as before, over the edges where they pass them. The letters measured are the text's own font's, not a span's. The setting is
inherited, so it can be given to a control or in a `Style`; text boxes and text drawn on a canvas keep whole lines.

The Fluent buttons need none of this: as in WinUI, their padding is a pixel larger below than above, which puts a
label's capital letters in the middle.

### Fonts of your own

An application loads a font of its own with `FontFamily.FromResource(assembly, name)` (a file embedded in the
assembly: `<EmbeddedResource Include="Fonts/Brand.ttf" LogicalName="MyApp.Fonts.Brand.ttf" />`),
`FontFamily.FromBytes(data)` or `FontFamily.FromFile(path)`. Each returns the font's family, ready for `.Font(...)`:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Text/Labels.cs#own-font -->
```csharp
public static class AppFonts
{
    // Loaded once, before any text that uses it is laid out; the file is an EmbeddedResource of the project.
    public static readonly FontFamily Brand = FontFamily.FromResource(typeof(AppFonts).Assembly, "TextGuide.Fonts.BrandSans.ttc");
}

public sealed class Welcome : Component
{
    protected override Node Build() =>
        Column(
            Text("Welcome").Font(AppFonts.Brand).FontWeight(700).FontSize(28),
            Text("Set in the application's own typeface").Font(AppFonts.Brand)
        );
}
```
<!-- endsnippet -->

- The file is an OpenType or TrueType font (`.otf`, `.ttf`) or a collection of them (`.ttc`, `.otc`). Load every
  weight and style you use: a file of one face gives the family only that face. A variable font is set to the weight
  asked for on macOS, iOS, Linux, Android and the web, and to its nearest named instance on Windows; `.FontVariations(...)`
  sets any of its axes on every system ([Features, variable axes and spacing](#features-variable-axes-and-spacing)). Compressed web fonts (WOFF, WOFF2) are refused with an `ArgumentException` that says so, as is
  anything that is not a font.
- The font is the application's alone, on every system, for as long as it runs; nothing is installed. It works on
  Core Text, DirectWrite and the HarfRust text system of Linux, Android and the web alike, and Fuju reads its names itself, so the family has the same
  name everywhere.
- Load a font before the text that uses it is laid out, which a static field does by itself. Text laid out with the
  family before then keeps the face it had until it is laid out again.
- After loading, the family's name also works in any list: `new FontFamily("Brand Sans", "Segoe UI Variable Text")`.
  Characters the font lacks (other scripts, emoji) come from the system's fallback, as for an installed font.
- Loading the same data twice loads it once. A font costs nothing in an application that loads none.

In tests, `Fuju.Testing`'s text system records the faces it is given (`TestTextSystem.AddedFaces`) and draws every
family with the same boxes.

### Features, variable axes and spacing

A font can hold more than one way of drawing its text: figures of one width or of their own widths, small capitals,
ligatures, alternate letters. Its OpenType features choose among them. A variable font also has axes (weight, width,
optical size, slant, or axes of its own) that it can be set anywhere along.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Text/Labels.cs#features -->
```csharp
public sealed class Scores : Component
{
    protected override Node Build() =>
        Column(
            Text("Scores").FontFeatures(FontFeatures.SmallCaps).LetterSpacing(0.05f),
            Text("1,024  98  7,310"),
            Text("x => x != 0").Font(new FontFamily("Cascadia Code", "monospace")).FontFeatures(FontFeatures.NoLigatures),
            Text("Condensed").FontVariations(FontVariations.Width(75) + FontVariations.Weight(650))
        )
        // Figures of one width for everything in the column: numbers line up and keep their place as they change.
        .FontFeatures(FontFeatures.TabularFigures + FontFeatures.SlashedZero);
}
```
<!-- endsnippet -->

- `.FontFeatures(...)` takes a `FontFeatures` set. The named ones cover what applications usually need:
  `TabularFigures` and `ProportionalFigures`, `LiningFigures` and `OldStyleFigures`, `SlashedZero`,
  `DiagonalFractions`, `Ordinals`, `Superscript` and `Subscript`, `SmallCaps` and `AllSmallCaps`,
  `CaseSensitiveForms`, `NoLigatures`, `NoContextualAlternates`, `NoKerning`, `StylisticSet(n)` and
  `CharacterVariant(n)`, among others. `FontFeatures.Of("ss01")` or `Of("cv05", 2)` sets any feature by its
  four-letter tag. `+` joins two sets, the right one winning where both set a feature.
- `.FontVariations(...)` takes a `FontVariations` set: `Weight(650)`, `Width(75)` (a percentage), `Slant(-10)`,
  `OpticalSize(24)`, or `Of("GRAD", 50)` for an axis of the font's own. An axis the font does not have is ignored; a
  value outside the axis is brought within it. A `wght` axis set this way wins over `.FontWeight(...)`.
- `.OpticalSizing(OpticalSizing.None)` keeps a variable font's optical size where the font puts it. By default
  (`Auto`), a font with an optical size axis is set to the text's size, as browsers and Apple's systems do, so small
  text gets the sturdier letters the font draws for it and large text the finer ones.
- Chinese and Japanese punctuation is set as a typesetter sets it: where two full-width marks meet (`」「`, `。」`,
  `）、`), the blank half of one is taken out, in every font whose marks are full width, on every system.
  `.TextSpacingTrim(TextSpacingTrim.SpaceAll)` keeps every mark's full square, for text set on a grid.
- `.LetterSpacing(em)` adds space after each character, in ems (0.05 at 20 px is one pixel); a negative value
  tightens. An emoji or a letter with its accents counts as one character. Spaced text does not use the font's
  optional ligatures (fi, fl) unless its features turn them on.
- Like the other text properties, these apply to a node's text and to all the text inside it, including text boxes.
  Features and axes add up down the tree: a column with `TabularFigures` and a text inside it with `SmallCaps` has both;
  where both set the same feature, the nearer one wins. A `TextStyle` can carry all four.
- A feature only chooses among the glyphs a font has. A font without small capitals or fractions shows its usual
  letters and figures; nothing is synthesised.
- Chinese and Japanese punctuation can be set half-width throughout with the font's own features:
  `HalfWidthPunctuation` (`halt`) or `ProportionalAlternateWidths` (`palt`); `ContextualHalfWidthSpacing` (`chws`)
  is the font's own trimming of adjacent marks, which Fuju then leaves to it.

The family names `sans-serif`, `serif` and `monospace` (`FontFamily.SansSerif`, `Serif`, `Monospace`) stand for the
system's own family of that kind: SF Mono and New York on Apple systems, Cascadia Mono or Consolas and Times New Roman
on Windows, fontconfig's choice on Linux. Ending a list with one keeps a monospaced fallback for code:
`new FontFamily("JetBrains Mono", "monospace")`.

The Fluent controls set the numbers they show with tabular figures: the number box and the colour picker's fields,
the calendar, the date and time pickers, the pager and the info badge. Segoe UI's figures are already of one width,
so on Windows this changes nothing; elsewhere it keeps the numbers from shifting as they change.

## Colour and inheritance

A text node takes every text property it does not set from the nearest ancestor that sets it: family, size,
weight, slant, line height and colour. So you can set them once on a container.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Text/Labels.cs#inherited -->
```csharp
protected override Node Build() =>
    Column(
        Text("Caption one"),
        Text("Caption two"),
        Text("Warning").Color(FluentColors.SystemFillColorCaution)
    ).FontSize(12).Foreground(FluentColors.TextFillColorSecondary);
```
<!-- endsnippet -->

`.Foreground(...)` on any node sets the colour of the text inside it that sets none of its own. `.Color(...)` sets
a text node's own colour. Both take a fixed `Color` or a theme token such as `FluentColors.TextFillColorSecondary`.
A token follows the theme: light, dark and high contrast. Prefer tokens. Buttons and other controls set their
foreground per state, so a label inside one follows the control's state. See [Styling and themes](styling.md).

`.FontSize`, `.FontWeight`, `.Font(FontFamily)`, `.LineHeight` and `.TextStyle` also work on containers. They
set what the text inside inherits.

Like every modifier marked as changeable, these also take a lambda (`.Color(() => IsLate ? Red : Black)`), which is
tracked. A change of colour only repaints the text. A change of size or font lays it out again.

### Strokes and text as a shape

A stroke runs along the outline of the glyphs, under their fill or over it: a halo that keeps a label legible over a
map or a photograph, an outlined title.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Text/Shapes.cs#stroke -->
```csharp
public sealed class MapLabels : Component
{
    protected override Node Build() =>
        Column(
            // A halo: a white stroke under the fill keeps the name legible over the map.
            Text("Harbour Street").FontWeight(600).TextStroke(new TextStroke(Color.White, 3)),
            // A soft halo: the same stroke blurred, as a map style's halo blur is.
            Text("Old Town").FontWeight(600).TextStroke(new TextStroke(Color.White, 3).Blurred(1.5f)),
            // Outlined: a stroke over a fill that is not there.
            Text("SALE").FontSize(40).Color(Color.Transparent).TextStroke(new TextStroke(Color.Rgb(200, 30, 30), 2, overFill: true)),
            // One word of a line.
            Text(Span("Only "), Span("this").Stroke(new TextStroke(Color.Rgb(250, 190, 0), 2)), Span(" word"))
        );
}
```
<!-- endsnippet -->

- `.TextStroke(...)` on a text node takes a `TextStroke`: a colour (or a theme token), a width in logical pixels, and
  whether it is drawn over the fill. A span's `.Stroke(...)` replaces the node's in the span; `default` there draws
  none. The stroke is centred on the outline, so under the fill only its outer half shows, as a vector editor's halo
  does; corners are round unless the stroke says otherwise. `.Blurred(sigma)` softens it: the stroke is drawn as its
  Gaussian-blurred silhouette, sigma in logical pixels, with nothing sharp left over, as a map style's halo blur is.
- It is paint only: changing it repaints and never lays the text out again, and the layout leaves no room for it, so a
  wide stroke reaches beyond the node as a glyph's overhang can. It is not inherited: a container's stroke would
  reach every label of every control inside it.
- A stroke follows outlines, and is one colour. What has no outline has no stroke: a colour glyph (emoji) is a
  picture and keeps its colours, and on the web a character none of the application's fonts covers is drawn by the
  browser, which gives no outline (bundle a font that covers it, a `FujuWebFont` item, for text that is stroked). Text
  boxes draw no stroke, whether Fuju draws the field or the system does. A stroke of a gradient or a picture is the
  text's outline, built as `ShapedTitle` below builds its own, drawn with a stroked brush:
  `context.DrawPath(path, origin, 1, brush.Stroked(width))`.
- A node that shapes and draws glyphs itself strokes them the same way with
  `context.DrawGlyphs(glyphs, origin, size, color, stroke)`, from the glyphs' masks without building a path; a
  transparent colour draws the stroke alone.

The outlines themselves are there for text drawn as a shape: a vector animation's text layer, a word filled with a
gradient or used as a clip, letters that move one by one. `TextLayout.AppendOutline(path, origin)` appends the outline
of a whole layout to a `PathBuilder`; `ITextSystem.AppendGlyphOutline(font, glyph, size, path, transform)` appends one
glyph's, wherever and however a transform puts it. A file that names its font by family and style ("Roboto",
"Bold Italic") finds it with `FontDescriptor.FromStyleName`, and `TryResolveFont` says whether the family was there:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Text/Shapes.cs#shape -->
```csharp
/// <summary>One paragraph of text, for a layout of one's own.</summary>
public sealed class OneParagraph(string text) : TextSource
{
    public override int ParagraphCount => 1;

    public override int ParagraphStart(int paragraph) => 0;

    public override ReadOnlySpan<char> ParagraphText(int paragraph) => text;

    public override int SeparatorLength(int paragraph) => 0;
}

/// <summary>
/// A title drawn as a shape, as a vector animation's text layer draws text it has no outlines for: the family and the
/// style the file names, each letter moved apart by its own tracking, filled and stroked as one path.
/// </summary>
public sealed class ShapedTitle(string text, string family, string style) : Node
{
    private readonly TextLayout _layout = new(new OneParagraph(text));
    private readonly PathBuilder _shape = new();
    private ITextSystem? _text;

    /// <summary>Whether the text system has the family; when not, the title is in the interface font.</summary>
    public bool HasFamily { get; private set; }

    /// <summary>How far each letter moves from the one before it, beyond the font's own spacing, in logical pixels.</summary>
    public float Tracking
    {
        get => _tracking;
        set
        {
            _tracking = value;
            InvalidateLayout();
        }
    }

    private float _tracking;

    protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        _text = pass.TextSystem;
        HasFamily = _text.TryResolveFont(FontDescriptor.FromStyleName(family, style), out FontId font);
        _layout.Layout(_text, new TextLayoutOptions(font, 32));
        return constraints.Constrain(new Size(_layout.Width + (Tracking * Math.Max(0, text.Length - 1)), _layout.Height));
    }

    protected override void PaintContent(PaintContext context)
    {
        _shape.Clear();
        ParagraphLayout paragraph = _layout.Paragraph(0);
        int index = 0;
        foreach (LayoutLine line in paragraph.Lines)
        {
            float left = _layout.LineLeft(paragraph, line);
            foreach (VisualRun run in paragraph.RunsOf(line))
            {
                foreach (ShapedGlyph glyph in paragraph.GlyphsOf(run))
                {
                    // Where the layout puts the glyph, then the letter's own tracking.
                    var at = Matrix3x2.CreateTranslation(left + run.X + glyph.X + (index++ * Tracking), line.Baseline + glyph.Y);
                    _text!.AppendGlyphOutline(glyph.Font, glyph.Glyph, run.Size, _shape, at);
                }
            }
        }

        context.FillPath(_shape, default, 1, Color.Rgb(30, 90, 200));
        context.StrokePath(_shape, default, 1, Color.Rgb(10, 30, 80), 1.5f, StrokeJoin.Round);
    }
}
```
<!-- endsnippet -->

- Outlines are in logical pixels at the size asked for, y down from the baseline, from the face the text system draws
  the glyph with (a variable font at its axes and optical size) and with what it synthesises: a synthetic oblique is
  slanted and a synthetic bold emboldened.
- Kerning, alignment and spacing come from the layout as for any text: `FontFeatures.NoKerning`, `TextLayout.Alignment`,
  `.LetterSpacing(...)` (a tracking in ems, as a vector animation's is in thousandths of one). A tracking per letter,
  as above, moves each glyph by its own amount.
- A colour glyph has no outline: `AppendGlyphOutline` returns false for it, and `AppendOutline` leaves it out.
- `FromStyleName` reads the weight, slant and width from the style's words ("Semibold Condensed Italic") and also
  keeps the name, which chooses the family's face of exactly that name, or a variable font's named instance, before
  the words do.

### Text along a path

`TextLayout.AppendOutlineAlongPath(target, measure, startOffset)` lays the first line of a layout along a path, each
glyph turned to the direction the path runs where the glyph's middle falls, as SVG's `textPath` does. A `PathMeasure`
measures the path (its first contour) by length and is reused from frame to frame:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Text/Shapes.cs#along -->
```csharp
public sealed class TextOnAnArc
{
    private readonly PathBuilder _arc = new();
    private readonly PathMeasure _measure = new();
    private readonly PathBuilder _shape = new();

    /// <summary>Lays a laid out line along an arc and fills it; glyphs past the arc's end are left out.</summary>
    public void Paint(PaintContext context, TextLayout layout, float progress)
    {
        _arc.Clear();
        _arc.AddArc(new Point(150, 150), 100, 180, 180);
        _measure.Reset(_arc);
        _shape.Clear();
        layout.AppendOutlineAlongPath(_shape, _measure, progress * _measure.Length);
        context.FillPath(_shape, default, 1, Color.Rgb(30, 90, 200));
    }
}
```
<!-- endsnippet -->

A glyph stays straight, so a tight curve spreads the far sides of the letters; a glyph past either end of the path is
left out, and only the first line is laid out, from its start. The measure also answers
`TryGetPosition(distance, out position, out tangent)` for a marker or a label that moves along the path.

To draw the glyphs rather than build one outline, give each its own transform:
`context.DrawGlyphs(glyphs, transforms, fontSize, color)` places glyph `i` by `transforms[i]` (from its pen position on
the baseline to the node), as a map does with street names along a road. A turned glyph is filled from its outline,
made once per font, glyph and size and moved by its transform each frame, so labels that move with the map allocate
nothing.

## Wrapping, line breaks and truncation

By default a text node does not wrap. A line wider than the space it is given overflows that space, as a WinUI
`TextBlock` does.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Text/Labels.cs#wrapping -->
```csharp
Text("A long description that wraps between words at the width it is given.").Wrap().Width(120),
Text("A long title cut short with an ellipsis").MaxLines(1).Width(120),
Text("First line\nSecond line"),
Text("Right-aligned in a left-to-right layout").TextAlign(TextAlignment.End).Width(400)
```
<!-- endsnippet -->

- `.Wrap()` breaks lines between words where the Unicode line breaking rules (UAX #14) allow. A word wider than
  the space is broken between characters. `.Wrap(TextWrapping.WrapAnywhere)` breaks between any two characters.
  Wrapping needs a bounded width: give the node, or a container around it, a width.
- `.MaxLines(n)` shows at most `n` lines and ends the last with an ellipsis (…). With `MaxLines(1)` and no
  wrapping, a line too long for the space is cut short with an ellipsis. `TextNode.IsTrimmed` says whether text
  was left out.
- A line break in the text (`\n`, `\r\n`, `\r`, and the Unicode line and paragraph separators) always starts a
  new line. Each line between breaks is a paragraph, with its own direction (see
  [below](#right-to-left-and-mixed-direction-text)).
- A tab advances to the next stop. Stops are four times the font size apart.

## Alignment

`.TextAlign(TextAlignment.Start | Center | End | Justify)` places each line across the node's width. Start and end are
those of the layout's direction, not each paragraph's. In a left-to-right layout, `End` is the right edge. In a
mirrored (right-to-left) layout, `Start` is the right edge, for an English label as well as an Arabic one. So a
mirrored interface keeps all its labels at the same edge, whatever language each is in.

Alignment only shows when the node is wider than its text: give it a width, or stretch it in its container.

`TextAlignment.Justify` stretches every wrapped line from the start edge to the end edge, except the last line
of each paragraph (and a line cut short with an ellipsis), which stays at the start:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Text/Labels.cs#justified -->
```csharp
Text("A paragraph set flush with both edges, as in a book or a newspaper column: its last line stays at the start.")
    .Wrap().TextAlign(TextAlignment.Justify).Width(200)
```
<!-- endsnippet -->

The space goes between words, and between the characters of Chinese, Japanese and Korean text, shared equally;
never inside an emoji or a ligature. A line with nowhere to put it, such as one long word, stays at the start.
Arabic is justified at its spaces only: its letters are not lengthened (kashida). A justified text is as wide as
the space it is given, and the caret, selection and links follow the stretched lines.

## Rich text

`Text(...)` given spans makes one paragraph (or several, at line breaks) whose parts have their own style.
`Span(text)` is a stretch of text, and `Hyperlink(text, onClick)` is a link.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Text/RichText.cs#rich -->
```csharp
public sealed partial class Notice : Component
{
    [State] public partial int Opened { get; set; }

    protected override Node Build() =>
        Text(
            Span("Read "),
            Span("the terms").SemiBold(),
            Span(" before you "),
            Span("continue").Underline().Color(FluentColors.AccentTextFillColorPrimary),
            Span(". "),
            Span(() => $"Opened {Opened} times. ").FontSize(12),
            Hyperlink("Open them", () => Opened++)
        ).Wrap();
}
```
<!-- endsnippet -->

A span can set:

| Method | What it sets |
|---|---|
| `.FontWeight(w)`, `.SemiBold()`, `.Bold()` | the weight (600 and 700 for the two shortcuts) |
| `.Italic()` | the slant |
| `.Font(FontFamily)` | the family list |
| `.FontSize(size)` | the size |
| `.Color(Color)`, `.Color(token)`, `.Color(() => ...)` | the colour; the lambda is tracked |
| `.Underline()`, `.Strikethrough()` | lines at the font's own underline and strikethrough positions |
| `.Background(Color)`, `.Background(token)`, `.Background(() => ...)` | a box drawn under the span's text; the lambda is tracked |
| `.CornerRadius(radius)` | the rounding of the background's corners |
| `.Padding(horizontal)` | room before the span's first character and after its last, taken in layout |

What a span does not set it takes from the text node, which takes it from its ancestors. `Span(() => ...)` and
`Hyperlink(() => ..., onClick)` take tracked text. A span belongs to one text node. To show the same words in two
places, create two spans.

A link has Fluent's hyperlink colours for rest, pointer over, pressed and disabled, and the pointing-hand cursor.
It is underlined except under the pointer and while pressed (outside high contrast), as WinUI's `Hyperlink` is.
It is a `Tab` stop, and a click, `Enter` or `Space` runs `onClick`. Fuju does not open web addresses itself: the
handler does whatever the link means.

`.ItemContainer(...)` on a link reaches the link's own node with any modifier, such as a tooltip that shows the address
or a context menu that copies it:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Text/RichText.cs#link-container -->
```csharp
public sealed class Sources(Action<string> open, Action<string> copy) : Component
{
    protected override Node Build() =>
        Text(Span("See "), Link("the guide", "https://example.org/guide"), Span(" and "), Link("the notes", "https://example.org/notes"), Span("."));

    private HyperlinkSpan Link(string text, string address) =>
        Hyperlink(text, () => open(address))
            .ItemContainer(link => link.ToolTip(address).ContextMenu(MenuFlyoutItem("Copy link", () => copy(address))));
}
```
<!-- endsnippet -->

The text node's `Content` is the spans' texts joined.

### Backgrounds and inline code

A span's background is a box under its text, with the span's padding inside it. Inline code is the usual use, with
the Fluent tokens made for it:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Text/RichText.cs#inline-code -->
```csharp
public sealed class InstallHint : Component
{
    private static readonly FontFamily Mono = new("Cascadia Mono", "Consolas", "Menlo", "DejaVu Sans Mono");

    protected override Node Build() =>
        Text(
            Span("Run "),
            Code("dotnet add package Fuju"),
            Span(" in the project's folder.")
        ).Wrap();

    // Inline code: a monospaced span on a rounded box, with room on its two ends.
    private static TextSpan Code(string text) =>
        Span(text).Font(Mono)
            .Color(FluentColors.InlineCodeForeground)
            .Background(FluentColors.InlineCodeBackground)
            .CornerRadius(4)
            .Padding(4);
}
```
<!-- endsnippet -->

The box reaches from the span font's ascent above the baseline to its descent below, within the line. A span that
wraps draws one box per line, and one per stretch where right-to-left text splits it; each box is rounded on all its
corners. The padding is only at the span's own two ends: at its first and last character in reading order, so not
at the ends of the lines it wraps across. Hit testing, the caret and selection count the padding as part of the
character it is next to. White space hanging at a line's end has no box, a tab takes no padding, and a span cut by
an ellipsis loses its end padding with the text the ellipsis replaced.

The background is drawn under every glyph and link, and the selection is drawn over it. Changing its colour repaints
the text's glyphs alone. While a reveal effect runs, a box takes the opacity of the first character of its span on
that line; it does not move with a rise. `FluentColors.InlineCodeBackground` is a subtle fill in light and dark and
the window colour in high contrast, where `FluentColors.InlineCodeForeground` is the window text colour.

### Inline objects

For a message with data attached to its words, `Text(fragment, render)` takes an `InlineFragment` and a function
that builds each token's node. It uses the token's alternative text for copying and screen readers. See
[Mentions and other inline tokens](controls/text-input.md#mentions-and-other-inline-tokens) for editing and sending it.

`InlineObject(node, alternativeText)` places a node in the text, such as an icon, a small image or a button:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Text/RichText.cs#inline-object -->
```csharp
public sealed partial class SaveHint : Component
{
    [State] public partial int Undone { get; set; }

    protected override Node Build() =>
        Text(
            Span("Press "),
            InlineObject(Icon(FluentIcons.Save20Regular).Width(16).Height(16), "the Save button")
                .Alignment(InlineAlignment.Center),
            Span(" to keep your changes, or "),
            InlineObject(Button("Undo", () => Undone++), "Undo"),
            Span(" them.")
        ).Wrap().Selectable();
}
```
<!-- endsnippet -->

The node is one character of the text (U+FFFC in `Content`). It is measured with the text's width and no limit on
its height, and the line breaks around it as around a word; a line grows to fit it. `.Alignment(...)` places it:

| Value | Where the node goes |
|---|---|
| `Baseline` (the default) | a node with text (`FirstLine`: a text, a button, a stack around a label) its first baseline on the line's; one without, its bottom. `.BaselineOffset(pixels)` raises it |
| `Center` | its middle on the middle of the span font's letters, halfway between half the capital height and half the x-height above the baseline: where an icon beside text looks centred, and where `Align.Baseline` centres one in a row |
| `Top`, `Bottom` | at the top or bottom of the line |

In right-to-left text the object takes its place in the reversed order like any character, and `.Padding(...)` works
on it as on text. The text lays itself out again when the node's size changes, and moves the node when the text
re-wraps. A line limit or an ellipsis that leaves its character out hides the node, which then takes no input.

A selection takes the object as one character: arrow keys step over it, a double click on it selects it alone, and
its box is tinted with the selection colour over the node. Copying gives its alternative text, and so does the text's
value for screen readers. The node itself handles its own input and is a `Tab` stop if it is one; the text's reveal
effects do not apply to it.

### Changing the spans

A text node's spans can change after it is made, which suits text that arrives in pieces, such as a streamed answer:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Text/RichText.cs#streaming -->
```csharp
public sealed class Answer : Component
{
    private readonly TextSpan _reply = Span("");
    private TextNode _text = null!;

    protected override Node Build() =>
        _text = Text(Span("Assistant: ").SemiBold(), _reply).Wrap().Selectable();

    // A piece of the streamed reply: only the new text is laid out, and a selection in what came before stays.
    public void Receive(string piece) => _reply.Append(piece);

    // A source, as a link after the reply.
    public void Cite(string title, Action open) => _text.AppendSpan(Hyperlink(title, open));
}
```
<!-- endsnippet -->

| Call | What it does |
|---|---|
| `span.Append(text)` | adds to the span's text, without building the whole string |
| `span.Text = text` | replaces the span's text; the change is found by comparing the old text with the new. An inline object's text cannot change |
| `node.AppendSpan(span)` | adds a span at the end |
| `node.InsertSpans(index, spans...)`, `node.RemoveSpans(index, count)` | add spans before `index`, or remove `count` from `index` on |
| `node.ReplaceSpans(index, count, spans...)` | replaces `count` spans from `index` on; the other calls are this one |
| `node.SetSpans(spans...)` | makes the node's spans these. Spans it already has stay, and the others are added or removed |

The node stays the same node. It lays out again only what the change can reach: the text before the change keeps
its shaping and lines, and so do the paragraphs after it. A selection before the change, or after it, stays where
it is. A link the change keeps keeps its focus and hover. A link removed with its span leaves the tab order.
`SetSpans` also works on a node made from plain text, and setting `Content` on a node of spans makes it plain again.
Setting `Content` on a plain node compares the texts in the same way, so `Text(() => reply)` with a growing `reply`
keeps its selection too.

Rich text is for display only. Text boxes edit plain text; there is no rich text editing in the core, and an editor of
your own is built on the layout the text boxes use ([Text editors of your own](text-editors.md)).

## Selectable text

`.Selectable()` lets the user select a text node's text and copy it. The user can drag, double-click a word,
triple-click a paragraph (and drag on by words or paragraphs after either), shift-click to extend, use `Shift` with
the arrow keys and the word, line and document movements, select all and copy with the system's keys. With a finger,
a touch that moves on scrolls and leaves the selection as it is, and a long press or a double tap selects a word with
a handle at each end and shows the edit bar (Copy, Select All) above it, as in a
[text box](controls/text-input.md#the-edit-menu-and-the-edit-bar). A tap, on the text or anywhere else in the window,
clears it.
A secondary click on the text, or the menu key while it has the focus, opens a menu with Copy and Select All, as on
WinUI's selectable `TextBlock`. A click outside the selection first moves the caret there. A `.ContextMenu(...)` or
`.OnContextRequested(...)` of your own, on the text or on anything around it (a list row, a card), is what the click
opens instead. `.EditMenu(menu => ...)` after `.Selectable()` or `.SelectionArea()` changes the entries of this menu
and of the edit bar, as it does [for a text box](controls/text-input.md#the-edit-menu-and-the-edit-bar).

The selection uses the theme's selected-text colours (`ThemeColors.SelectionBackground` and `SelectionForeground`).

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Text/RichText.cs#selectable -->
```csharp
public sealed class ErrorDetails : Component
{
    protected override Node Build() =>
        Column(
            Text("The request failed. Copy the code below for support.").Selectable(),
            Text("ERR-4021").Selectable().TabStop(true),
            Button("Retry", () => { })
        ).Gap(8);
}
```
<!-- endsnippet -->

Selectable text takes focus when it is pressed, but it is not a `Tab` stop, as WinUI's selectable `TextBlock` is
not. A page of selectable paragraphs would otherwise put a stop on each one. Where a keyboard user must reach a
text to copy it (an error code, a key), add `.TabStop(true)`. Links inside selectable text stay `Tab` stops.
Screen readers reach every selectable text, and it has an accessible "Copy" action.

`.Selectable()` with no arguments is this text behaviour. `.Selectable(isSelected, select)` with two arguments is a
different behaviour that makes any node an item of a group that a click selects (see
[Basic controls](controls/basic.md#building-your-own)). They share a name because they are related, not because
they do the same thing.

### Selecting across texts

`.SelectionArea()` on a container makes one selection across all the text inside it, as a web page's text is: a
drag from one paragraph to another selects the text between them, in the order of the tree, and copies it with a
line break between two texts. Every text node inside the container takes part, however deep and whenever it is
added; the keys and clicks are those of selectable text, and `Shift` with the arrow keys crosses from one text to
the next: left and right at a text's end, up and down from its first or last line to the nearest line of the text
before or after it.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Text/Selection.cs#area -->
```csharp
public sealed class ReleaseNotes : Component
{
    protected override Node Build() =>
        ScrollView(
            Column(
                Text("Version 2").FontSize(20),
                Text(Span("Text can now be selected across paragraphs: see "), Hyperlink("the guide", () => { }), Span(".")).Wrap(),
                Text("Copy any part of these notes as one piece of text.").Wrap(),
                Button("Download", () => { }),
                Column(Text("Sponsored")).SelectionArea(false)
            ).Gap(8).SelectionArea()
        );
}
```
<!-- endsnippet -->

Some text inside an area stays out of it:

- the text of controls that take a press (buttons, check boxes, anything with a click) and of text boxes, with
  their headers and help text. A press on such a control is its click, and a press on a link is the link's;
- a subtree marked `.SelectionArea(false)`;
- a `.SelectionArea()` inside another, which has a selection of its own that the outer one passes over.

Content that should be selectable wherever it is put, as a component's is, takes
`.SelectionArea(SelectionAreaMode.Joined)`: where no area is around it, it is an area of its own; inside an area it
is part of that one, so a drag runs from the text before it through it and out again, and select-all and copy take
it with the rest. Its `.SelectionContent(...)` (below) supplies its part of the copy in either place. It is what
`.Selectable()` is for a single text.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Text/Selection.cs#joined -->
```csharp
public sealed class Note(string title, string body) : Component
{
    // Selectable on its own, and part of the page's selection where the page has one.
    protected override Node Build() =>
        Column(Text(title).FontSize(20), Text(body).Wrap())
            .SelectionArea(SelectionAreaMode.Joined);
}

public sealed class NotesPage : Component
{
    protected override Node Build() =>
        Column(
            Text("Today"),
            new Note("Shopping", "Eggs and flour."),
            Text("Tomorrow")
        ).SelectionArea();
}
```
<!-- endsnippet -->

`.Selectable()` text inside an area is simply part of it. A drag held beyond the edge of a scroll view inside the
area scrolls it, faster the further the pointer is, and the selection follows. The area takes focus when it is
pressed but is not a `Tab` stop unless it has `.TabStop(true)`, and it shows the text cursor over its text only.
Screen readers see each text's own part of the selection, and the area has an accessible "Copy" action.

`SelectionArea.Of(node)` returns the area a node is in, for a program to read or change the selection:
`HasSelection`, `GetText()`, `Select(...)`, `SelectAll()`, `Clear()`, `Copy()` and `CopyAsync()`.

`area.Select(text, anchor, focus)` selects a range of one text, such as a search result, and
`area.Select(first, anchor, last, focus)` selects from one text to another. Offsets are indexes of the text's
`Content`, clamped to it. It returns `false`, changing nothing, for a node that is not part of the area. It moves no
focus and scrolls nothing; `Scroller.BringIntoView(text)` shows the result.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Text/Selection.cs#select -->
```csharp
public sealed partial class SearchableText(string body) : Component
{
    [State] public partial string Query { get; set; } = "";

    protected override Node Build()
    {
        TextNode text = Text(body).Wrap().Selectable();
        text.EditMenu(menu => [.. menu.Items, MenuFlyoutItem("Use as query", () => Query = SelectionArea.Of(text)!.GetText())]);
        return Column(TextField(() => Query, v => Query = v), Button("Find", () => Find(text)), text);
    }

    private void Find(TextNode text)
    {
        int at = text.Content.IndexOf(Query, StringComparison.CurrentCultureIgnoreCase);
        if (at < 0)
            return;
        SelectionArea.Of(text)?.Select(text, at, at + Query.Length);
        Scroller.BringIntoView(text);
    }
}
```
<!-- endsnippet -->

`area.Copy()` returns true when it starts a clipboard write. If the selection supplies neither plain text nor
any other format, the clipboard stays unchanged. To tell the user how the write turned out,
call `SelectionCopyResult result = await area.CopyAsync();` directly in the click or key handler, before any other
wait. Both calls collect the text and other formats and start the write during the gesture. Appending rows or
changing the selection while the clipboard responds leaves that copy unchanged. Compare the result with
`==`, for example `result == SelectionCopyResult.Copied`.

- `NoSelection` means the area has no selection, only a caret, or a selection with no content.
- `NoClipboard` means the area has no window or the platform provides no clipboard.
- `WriteFailed` means the write failed or was refused. The selection stays available for another try.
- `Copied` means the [platform reported success](desktop-integration.md#the-clipboard).

Read `area.Selection` for a snapshot. It is `null` for a caret or no selection. The `Anchor` is where the
selection began and the `Focus` is the moving end. When `IsReversed` is true, the focus comes first in the
document. Each end gives a `UnitIndex` counting participants and lists from zero in tree order, and an
`Offset` within the participant. Text offsets count UTF-16 code units, so a tab takes one and 🙂 takes two.

Subscribe to `area.SelectionChanged` to hear that the selection changed, then read `area.Selection`. It is raised
once for each change: by input, by `Select(...)`, `SelectAll()` and `Clear()`, by an edit that moves an end, by an end leaving the
tree, and by items removed, inserted or reordered within the range. Moving a caret without selecting anything raises
no event. An edit that leaves both ends in place can change the selected text without raising an event.

A node that is not text takes part with `.SelectionParticipant(...)`: it says how many positions it has, which
one a point is nearest, where its selected part is drawn and what it copies as. A custom participant draws its
own highlight when it is told its part.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Text/Selection.cs#participant -->
```csharp
public sealed class Swatch(string name) : ISelectionParticipant
{
    public int Length => 1;                                         // one position: before it (0) or after it (1)

    public int HitTest(Point point) => point.X < 12 ? 0 : 1;

    public int GetRects(int start, int end, Span<Rect> rects)
    {
        if (end <= start)
            return 0;
        rects[0] = new Rect(0, 0, 24, 24);
        return 1;
    }

    public void SetSelection(int start, int end) { }               // where it would draw its own highlight

    public void GetContent(int start, int end, SelectionContent content) => content.Append(name);
}

public sealed class Palette : Component
{
    protected override Node Build() =>
        Column(
            Text("Accent"),
            Stack().Width(24).Height(24).Background(Color.Rgb(0, 120, 212)).SelectionParticipant(new Swatch("#0078D4")),
            Text("Used for links and the focus ring.")
        ).SelectionArea();
}
```
<!-- endsnippet -->

A container can supply what its part of a selection copies as with `.SelectionContent(...)`, in place of its
texts one by one: a list as Markdown, a table as rows. It is told the part (whether all of it is selected, and
where the selection starts and ends inside it) and returns false to leave the plain text as it is. It can add
other formats with `content.Set(mimeType, data)`, which the clipboard is given beside the text. The outermost
container that answers wins.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Text/Selection.cs#content -->
```csharp
public sealed class Recipe : Component
{
    protected override Node Build() =>
        Column(
            Text("Ingredients").FontSize(20),
            Column(Text("2 eggs"), Text("100 g flour"))
                .SelectionContent((part, content) =>
                {
                    if (!part.IsWhole)
                        return false;                               // a part copies as plain text
                    content.Append("- 2 eggs\n- 100 g flour");
                    content.Set("text/markdown", "- 2 eggs\n- 100 g flour");
                    return true;
                })
        ).SelectionArea();
}
```
<!-- endsnippet -->

### Selecting through a lazy list

A `List` inside a selection area takes part like any other content: a drag, a click with `Shift`, the keys and
select-all run through its items, and copying includes every item the selection runs through, whether it is on
screen or not.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Text/Selection.cs#list -->
```csharp
public sealed record ChatMessage(int Id, string Author, string Body);

public sealed partial class Conversation(StateList<ChatMessage> messages) : Component
{
    [State] public partial string Notice { get; set; } = "";

    protected override Node Build()
    {
        Node list = List(() => messages, m => m.Id, m => Column(Text(m.Author).FontSize(12), Text(m.Body).Wrap()).Gap(4))
            .SelectionText(m => m.Author + "\n" + m.Body)
            .Gap(12)
            .Grow()
            .SelectionArea();
        SelectionArea area = SelectionArea.Of(list)!;
        area.SelectionChanged += () =>
        {
            Notice = area.Selection is { } range
                ? $"From message {range.Anchor.ItemKey} to message {range.Focus.ItemKey}"
                : "";
        };
        return Column(list, Text(() => Notice).LiveRegion());
    }
}
```
<!-- endsnippet -->

- **The ends belong to items, not to their nodes.** An end in an item is held as the item (by its index, which
  follows its key when the source changes), the participant's place among the item's texts and participants in
  tree order, and the position in it. When the list destroys the item's nodes because it scrolled away, the
  selection stays; when the item is built again, its texts show their part again.
  Each end gives the outermost item's stable `ItemKey` and, with `SlotAt(0)`, a zero-based slot inside it. In
  the example, slot 0 is the author and slot 1 the body. A nested list occupies one slot. For each level from zero
  through `Depth - 1`, `ItemKeyAt(level)` and `SlotAt(level)` give the path from the outermost list to the
  participant, and `Offset` the position in it. When `IsItemEnd` is true the position follows the entire
  innermost item: it is in no participant, so that level has a key but no slot, and there is no `Offset` (reading
  either throws). Reading a snapshot builds no rows. Use distinct keys that stay with the data as it moves. While a nested list's parent item is
  not built, an end in it keeps that list's keys: a copy reads its rows by key, and when the parent item is built
  again the end follows what the nested source did meanwhile as it follows any source change, raising
  `SelectionChanged` then if selected rows went.
- **Rolling lists.** Appending after the selection or trimming rows before it leaves the selection unchanged
  and raises no event. A visible row that survives a prefix trim keeps its position as far as the scroll
  limits allow. When the entire viewport is removed the list resumes at the next surviving row. Removing
  selected rows raises `SelectionChanged`, even for a gap between the ends. The break between two texts belongs to
  the selection from the end of one to the start of the next. Removing either row removes that break.
  When an end's row goes with every row from it to the edge of its list, the end moves out of that list: a
  start to just after it, an end to just before it, within the item around a nested list or among the texts
  around an outermost one, so what is selected outside the list stays selected.
  When the event is raised, `Selection` is already the remaining range, or `null` if nothing remains.
- **Copying reads items out of view.** An item the selection runs through that has no nodes is built from the
  list's template for the copy, read as a shown item is (its texts, participants and containers with
  `.SelectionContent(...)`), and dropped: it is not shown, laid out, focused or exposed to screen readers, and its
  scope ends at once, so what its template created (tracked text, components) ends with it; components in it are
  built but never mounted. This costs one template
  call per item, as materialising does, without the layout.
- **`.SelectionText(...)`** gives a wholly selected item's text from its data, so that a long copy builds nothing.
  It must return what the item copies as: its texts in order, with a line break between two. Every wholly selected
  item is copied through it, on screen or not, so the copy does not depend on where the list is scrolled; the two
  items the selection starts and ends in part-way are still built and cut at their positions.
  `.SelectionItemContent((item, content) => ...)` does the same for items that copy with other formats too: it
  writes the item's text with `content.Append` and adds to a format with `content.Set(type, content.Get(type) + ...)`,
  as the `.SelectionContent(...)` provider in the item's template does for a built item.
- **Select-all** selects from the first item's start to the last item's end without building any item.
- **The source changing.** Items added or removed between the ends join or leave the selection; adding items
  elsewhere changes nothing. An end whose item is removed moves to the nearest item left inside the selection (the
  next item's start, or the previous item's end), and the selection goes if none is left. A moved item keeps the
  end it holds. While an item is built, its texts changing follow the same rule as other text.
- **Scrolling while selecting.** Dragging beyond the list's edge scrolls it, and the selection follows the items that
  arrive; the wheel during a drag leaves the start where it was. `Shift` with an arrow at the edge of the last item
  on screen moves into the next item and scrolls to it.
- A list nested in a list's item works the same way. A screen reader sees each shown text's part of the selection;
  items that are not built are not in the accessibility tree, so the part of a selection inside them is not
  exposed until they are scrolled into view.

The rows of a `TableView`, a `TreeView` and a `GridView` take presses (they select, expand and open), so their text is
not part of an area around them, and the area passes over them without building any row. A column header that
does not sort is text like any other. A `HierarchyList` whose rows do not take presses is copied like a `List`.

## Revealing text

`Reveal(start, end, effect)` on a text node plays an effect on a range of its text: new words fade in, rise into
place, or do whatever an effect of your own says. This is how an answer streamed piece by piece can appear as it
arrives. The indices are into `Content`, as for a selection.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Text/Reveal.cs#reveal -->
```csharp
public sealed class StreamedAnswer : Component
{
    private static readonly TextEffect Appear =
        TextEffects.FadeAndRise(Motion.Milliseconds(250, Easing.FastOutSlowIn), distance: 6, stagger: TimeSpan.FromMilliseconds(10));

    private TextNode _answer = null!;

    protected override Node Build() => _answer = Text("").Wrap().Selectable().TestId("answer");

    // Called with each piece of the answer as it arrives.
    public void Append(string piece)
    {
        int start = _answer.Content.Length;
        _answer.Content += piece;
        _answer.Reveal(start, _answer.Content.Length, Appear);
    }
}
```
<!-- endsnippet -->

The effect starts at the first frame after the call, or later with a `delay`, and each grapheme cluster (a letter,
an emoji, a letter with its accents) is drawn as the effect says until the effect's time is up. Then the range is
dropped and the text is drawn as it always is. Only the drawing moves: clicks, the caret, the selection's highlight and
links stay where the text is laid out. A link or selected text keeps its own colour and takes the effect's opacity,
movement and scale; an underline or a strikethrough follows its letters.

Two effects are built in, each made from a `Motion` and the distances you choose:

| Effect | What each cluster does |
|---|---|
| `TextEffects.Fade(motion, stagger, unit)` | fades in from transparent |
| `TextEffects.FadeAndRise(motion, distance, stagger, unit)` | fades in and rises into place from `distance` pixels below |

With a `stagger`, each cluster starts that long after the one before it in reading order: from the right in
right-to-left text, and on from line to line in text that wraps. The `unit` says what moves together instead of
each cluster: `TextEffectUnit.Word` reveals one word after another, and `TextEffectUnit.Line` one line after another,
all from one range.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Text/Reveal.cs#reveal-units -->
```csharp
// Each word fades in and rises, 60 ms after the word before it.
public static readonly TextEffect WordByWord =
    TextEffects.FadeAndRise(Motion.Milliseconds(300, Easing.FastOutSlowIn), distance: 6, stagger: TimeSpan.FromMilliseconds(60), unit: TextEffectUnit.Word);

// Each line fades in 150 ms after the line above it.
public static readonly TextEffect LineByLine =
    TextEffects.Fade(Motion.Milliseconds(400), stagger: TimeSpan.FromMilliseconds(150), unit: TextEffectUnit.Line);
```
<!-- endsnippet -->

A word is what white space separates, with the punctuation, symbols and white space after it, so "Hello," appears
as one. Ideographs, kana and Hangul, written without spaces, are a word up to their punctuation and start a new one
after it. A range that starts in
the middle of a word or with white space counts what comes first as its first word. A line is a line the text is laid
out on, counted from the line the range starts on; when the text wraps again while the range runs (the window is
resized, say), the clusters are numbered by their new lines.

Ranges follow the text. Text inserted before a range moves it, text inserted inside it joins it, and text removed
from it is dropped with it; text appended after it, as a stream appends, leaves it alone. A range revealed over part
of an older one takes that part over. Ranges revealed together, side by side with the same effect, are numbered as
one. `ClearEffects()` shows the final look at once, and `HasActiveEffects` says whether an effect is still running.

### Writing an effect

An effect is a class derived from `TextEffect` with two methods. `GetDuration(counts)` says how long a range takes to
reach its final look, from its numbers of `Clusters`, `Words` and `Lines`. `Apply` sets one cluster's look from the
time since the reveal, the cluster's `Index` in its range and the range's `Count`, its font size and its colour. The
state arrives as the final look (opacity 1, no movement, scale 1, the text's colour), and the effect changes what it
animates: `Opacity`, `Translation` in pixels, `Scale` about the middle of the cluster on its baseline, and `Color`.

An effect that staggers by word or by line says so by overriding `UsesWords` or `UsesLines` to return true; it is then
given the cluster's `WordIndex` or `LineIndex` and the range's `WordCount` or `LineCount` (`IndexOf(unit)` and
`Counts.CountOf(unit)` pick one by a `TextEffectUnit`). Words and lines are counted only for an effect that asks for
them, and are zero for one that does not.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Text/Reveal.cs#custom-effect -->
```csharp
// Each cluster drops into place from half its size above, shrinking from 1.4 times its size, one after another.
public sealed class DropIn : TextEffect
{
    private static readonly TimeSpan Each = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan Stagger = TimeSpan.FromMilliseconds(20);

    public override TimeSpan GetDuration(in TextEffectCounts counts) => Each + (Stagger * Math.Max(0, counts.Clusters - 1));

    public override void Apply(in TextEffectContext context, ref TextEffectState state)
    {
        TimeSpan mine = context.Elapsed - (Stagger * context.Index);
        float t = Easing.FastOutSlowIn.Evaluate((float)(mine / Each));
        state.Opacity = t;
        state.Scale = 1.4f - (0.4f * t);
        state.Translation = new Point(0, -0.5f * context.FontSize * (1 - t));
    }
}
```
<!-- endsnippet -->

`Apply` runs for every cluster of a running range in every frame, so it must depend only on what it is given, and it
should not allocate. One effect object can serve any number of ranges and text nodes.

The opacity of an effect reaches emoji as it reaches letters, unlike the alpha of the text colour (see
[Emoji and colour fonts](#emoji-and-colour-fonts)).

### Reduced motion and cost

When the user asks for reduced motion (see [Animation](animation.md#reduced-motion)), revealed text shows its final
look at once: a running range ends at the next frame, and a range revealed meanwhile never shows its start.

A node asks for frames only while one of its ranges runs, and those frames repaint its text without laying it out
again. Lines that no range touches are drawn as usual. Revealing at most one range per frame keeps the number of live
ranges at about the effect's duration divided by the frame interval, however fast the text comes. The fades and
movements of the built-in effects allocate nothing per frame. An effect that scales draws its glyphs at each size it
passes through.

In a test, the test clock drives effects: `ui.AdvanceTime(...)` moves them on, and `ui.RunAnimations()` returns when
they have ended (see [Testing animations](animation.md#testing-animations)).

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Text/RevealTests.cs#test-reveal -->
```csharp
[TestMethod]
public void NewTextFadesInAndTheEffectEnds()
{
    using var ui = UITest.Mount(() => new StreamedAnswer());
    Pixel blank = FirstLetter(ui);
    var answer = ui.FindByTestId<TextNode>("answer");

    ui.Find<StreamedAnswer>().Append("Hello");
    ui.AdvanceTime(TimeSpan.FromMilliseconds(64));
    Pixel fading = FirstLetter(ui);
    Assert.IsTrue(answer.HasActiveEffects);

    ui.RunAnimations(); // Returns when the effect has ended.
    Pixel shown = FirstLetter(ui);
    Assert.IsFalse(answer.HasActiveEffects);
    Assert.IsTrue(fading.R < blank.R && fading.R > shown.R, "part of the way in");
}
```
<!-- endsnippet -->

## Right-to-left and mixed-direction text

Each paragraph's base direction comes from its first strong character, by the Unicode bidirectional algorithm
(UAX #9). A paragraph that starts with a Hebrew or Arabic letter is right to left; one that starts with a Latin
letter is left to right. Within the paragraph, runs of the other direction are ordered as the algorithm says.
Each paragraph of a multi-line text decides for itself.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Text/RichText.cs#direction -->
```csharp
public sealed class Mixed : Component
{
    protected override Node Build() =>
        Column(
            Text("שלום, world"),                                 // a Hebrew paragraph: right to left
            Text("Hello, עולם"),                                 // a Latin paragraph: left to right
            Text("123").TextDirection(TextDirection.RightToLeft) // forced
        ).Direction(LayoutDirection.RightToLeft);                // a mirrored layout
}
```
<!-- endsnippet -->

`.TextDirection(...)` changes how the base direction is chosen:

| Value | Base direction |
|---|---|
| `Auto` (the default) | the first strong character; a paragraph without one (digits only, say) takes the layout's direction |
| `Inherit` | the layout's direction, whatever the text |
| `LeftToRight`, `RightToLeft` | as named |

The layout's direction is set with `.Direction(LayoutDirection.RightToLeft)` on a node (it applies to its subtree) or as `Window.Direction` for a whole window
(see [Layout](layout.md)). It mirrors the layout and decides what start and end mean for
[alignment](#alignment); it does not reorder the characters of a paragraph whose direction comes from its text.

The [interface language](localisation.md) selects translations and the default direction and glyph language.
Use `FujuStrings` for the application's messages and to override a particular control label such as
`Controls.Paste`. A binding can also read the current control labels from `ControlStrings.Current`.

## Emoji and colour fonts

Emoji need nothing of their own: put them in any text and they are drawn in colour by the system's emoji font,
Apple Color Emoji on macOS and iOS, Segoe UI Emoji on Windows and Noto Color Emoji on Linux and Android, as the
system's own applications draw them; in a browser, by the emoji font the browser uses.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Text/Emoji.cs#emoji -->
```csharp
public sealed partial class Reactions : Component
{
    [State] public partial string Message { get; set; }

    public Reactions() => Message = "Ship it 🚀";

    protected override Node Build() =>
        Column(
            Text("👍🏽 3   ❤️ 5   🎉 2").FontSize(20),             // in colour, from the system's emoji font
            Text("Team 👩‍👩‍👧‍👦 in 🇯🇵").Wrap().Selectable(),          // a family or a flag is one caret stop
            Text("Faded 😀").Opacity(0.5f),                        // the node's opacity fades emoji too
            Text("Secondary 😀").Foreground(FluentColors.TextFillColorSecondary), // the colour's alpha does not
            TextField(() => Message, v => Message = v).TestId("message")
        );
}
```
<!-- endsnippet -->

- **Sequences are one character to the user.** A skin tone, a family or another sequence joined with U+200D, a flag
  and a keycap are each one glyph. The caret, the arrow keys, Backspace, clicks, selection, wrapping and the ellipsis
  treat each as a whole, never stopping inside one. This holds for text that wraps, is selectable or is edited;
  a single-line label that does none of these has no caret to place.
- **Presentation selectors are honoured.** A character followed by U+FE0F (VARIATION SELECTOR-16) is drawn as an
  emoji, in colour; followed by U+FE0E (VARIATION SELECTOR-15) it is drawn as text, an outline in the text colour.
- **Opacity.** Emoji are drawn at full opacity whatever the alpha of the text colour, as WinUI and Core Text draw
  them. Fluent's text colours are translucent (the primary one is 89 % black, the secondary about 62 %), and following
  their alpha would wash every emoji out. To fade text and emoji together, use the node's `.Opacity(...)`, or a
  [text effect](#revealing-text), whose opacity reaches emoji as it reaches letters.
- **Differences between systems** are the fonts'. Segoe UI Emoji has no flags, so on Windows a flag shows as its two
  letters, as it does in Windows' own applications. Colour fonts with several palettes are drawn with their first
  (CPAL palette 0) in light and dark themes alike, which is what Core Text, DirectWrite and the Linux font stack do.
- **Cost.** The first time an emoji is drawn at a size it is rasterised by the system and cached; that takes about
  0.1 ms on macOS and Linux and about 4 ms on Windows, where Direct2D draws Segoe UI Emoji's COLRv1 glyphs. Windows
  therefore draws them beside the window's frames: a single new emoji is there at once, and a page of a hundred not yet
  seen fills in over about 0.4 s while the window stays responsive. Later frames reuse the cache.

An application that shows no emoji can leave the colour glyph code out with `<FujuColorGlyphs>false</FujuColorGlyphs>`
(see [Publishing](publishing.md#how-to-keep-an-application-small)); emoji then take their space but are blank.

## Language

Chinese, Japanese and Korean share most ideographs, but each draws them its own way: the same character `直` has a
different form in a Japanese, a Simplified Chinese and a Traditional Chinese typeface. Which form appears depends
on the font the text system picks, and without being told the language each system guesses differently (macOS from
the user's preferred languages, Windows from the user's locale, Linux from `LANG`). State the language and every
system picks the same way:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Text/Labels.cs#language -->
```csharp
public sealed class Greetings : Component
{
    protected override Node Build() =>
        Column(
            Text("直す").Language("ja"),         // the Japanese forms of the ideographs
            Text("直接").Language("zh-Hans"),    // the Simplified Chinese forms
            Text("直接").Language("zh-Hant")     // the Traditional Chinese forms
        );
}
```
<!-- endsnippet -->

- `.Language(tag)` takes a BCP 47 tag (`"ja"`, `"ko"`, `"zh-Hans"`, `"zh-Hant"`, `"zh-HK"`, `"en-GB"`; an
  underscore, as in `zh_TW`, is read as a hyphen). It applies to the node's subtree, like the other text properties,
  and also takes a tracked function for a language the user can change. `null` inherits again.
- `new Window(...) { Language = "ja" }` sets it for a whole window; a popup takes the language where it is declared.
  Without either, the interface language supplies the default.
- It decides the face for ideographs that come from fallback (under Segoe UI Variable, San Francisco or Noto Sans,
  say): Yu Gothic UI, Microsoft YaHei UI, Microsoft JhengHei UI and Malgun Gothic on Windows, Hiragino, PingFang SC
  and TC and Apple SD Gothic Neo on macOS and iOS, the matching Noto Sans CJK faces on Linux and Android (in a
  browser, the browser's choice for the language). A family that has ideographs of
  its own (a CJK application font, or the interface font of a Chinese or Japanese Windows when it is the family asked
  for) draws them its own way.
- It is also passed to the shaper, for the language-specific forms a font has (OpenType `locl`). It changes neither
  the direction, nor line breaking, nor the text; it translates nothing.
- A screen reader is told it too, and reads the text with that language's voice: on the web and Windows for everything,
  on iOS for each element, on macOS and Linux for text read line by line (a text field's, an editor's, selectable
  text's). A control named by the text inside it takes that text's language.

## Numbers, dates and currency

[Fuju's date and time pickers](localisation.md#dates-and-clocks) use the platform's preferences and bundled
Gregorian data. Application code can use the same numeric date with `UiLocale.Current.Dates.ShortDate(date)`, and write
numbers, percentages and abbreviated large numbers as the region does with
[`UiLocale.Current.FormatNumber` and `FormatCompact`](localisation.md#numbers).

The template and `Fuju.Sdk` set `InvariantGlobalization` to `true` by default. This leaves out .NET culture data.
Calling `ToString("C")` with no provider then shows the generic currency sign (`¤12.50`).

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Text/Labels.cs#culture -->
```csharp
public sealed class Price(decimal amount) : Component
{
    // "C" formats with the current culture: the user's currency once culture data is on (see the page).
    protected override Node Build() => Text(amount.ToString("C"));
}
```
<!-- endsnippet -->

For .NET culture-aware prices, numbers and sorting, enable culture data in the application project.

```xml
<PropertyGroup>
  <InvariantGlobalization>false</InvariantGlobalization>
</PropertyGroup>
```

Then `ToString("C")` and the other culture-aware formats use the user's culture (`¥1,234.50` for Simplified Chinese,
`1.234,50 €` for German), and `CultureInfo.GetCultureInfo("ja-JP")` works.

| System | Culture data | The user's culture |
|---|---|---|
| macOS | The system's ICU (`libicucore`), always present | The user's region and language (System Settings), also for an application started from the Finder, without `LANG` |
| Windows | The system ICU | The user's locale (Settings > Time and language) |
| Linux | `libicu`, which the application loads when it starts; it fails to start without it (every desktop distribution installs it: `libicu74` on Ubuntu 24.04, `libicu` on Fedora) | `LC_ALL`, `LC_MESSAGES` or `LANG` |
| Web | None: the web build sets `InvariantGlobalization` to `true` whatever the project says | The invariant culture |

It costs size, and the ICU data itself is the system's.

## The text system on each system

Fuju lays text out itself: paragraphs, the bidirectional algorithm, line breaking, alignment, ellipses and tabs are
the same code on every system. A text system per platform finds fonts, shapes runs of one font and direction
(ligatures, kerning, marks, font fallback for characters the font lacks) and draws glyphs. On macOS, iOS and Windows it
is the system's own text stack. On Linux and Android, fonts and fallback come from the system (fontconfig, and
Android's font lists), while shaping (HarfRust) and drawing (Fuju's own rasteriser) are in Fuju. On the web Fuju
shapes and draws the fonts the application ships, and the browser draws what none of them covers in the user's own
fonts.

| System | Text system | Notes |
|---|---|---|
| macOS | Core Text | Interface font San Francisco. Grayscale anti-aliasing, with the system's font smoothing (which the user can turn off with `defaults write -g AppleFontSmoothing -int 0`). |
| Windows | DirectWrite | Interface font as Windows reports it for dialogs: Segoe UI on English Windows 11, Microsoft YaHei UI with a Simplified Chinese display language. Fallback follows the user's locale. |
| iOS | Core Text | Interface font San Francisco. |
| Linux | fontconfig and HarfRust | Interface font the desktop's (GNOME's or KDE's setting) when fontconfig has it, otherwise fontconfig's `sans-serif`. Fallback through fontconfig's sorted lists, with the language taken from the script. Outlines are drawn by Fuju's own rasteriser, grayscale and with no hinting, so small text on a low-resolution screen is softer than in applications that use FreeType's hinting. |
| Android | Android's font lists and HarfRust | The system's fonts as `font_fallback.xml` (or `fonts.xml`) lists them; interface font the system's `sans-serif`. Fallback follows those lists, by the text's language. Outlines are drawn by Fuju's own rasteriser. |
| Web | HarfRust, with the application's fonts | Interface font Roboto, bundled, which covers Latin, Greek and Cyrillic. Each `<FujuWebFont Include="font.ttf" />` item in the project is bundled too and joins the fallback; `<FujuWebDefaultFont>false</FujuWebDefaultFont>` leaves Roboto out. Outlines are drawn by Fuju's own rasteriser. Text no bundled font covers (Chinese, Japanese, Korean, emoji, Arabic, …) is measured and drawn by the browser, a grapheme cluster at a time (a word at a time in scripts whose letters join, such as Arabic and Devanagari), in the fonts the browser picks for the text's language, as on the user's other web pages and with nothing to download. A bundled font that covers the characters is used before the browser's. |

Because fonts, shaping and fallback differ per system, the same text can be a slightly different width on each
system. Do not size layouts to the pixel around text.

In tests, `Fuju.Testing` uses a text system with fixed metrics, the same on every machine (see
[Testing](testing.md)): each character is a box half the font size wide, and all family names resolve to the
same face. Tests therefore check layout, not fonts.

Every application that shows text carries the bidirectional algorithm. Line breaking, rich text, links and selection are only in an
application that calls `.Wrap()`, spans, links, `.Selectable()` or `.SelectionArea()`. Span backgrounds and inline
objects are only in an application that sets a background or makes an inline object.

## What text does not do

- There is no rich text editing in the core. Text boxes edit plain text; [Text editors of your own](text-editors.md)
  shows how to write an editor.
- SVG-in-OpenType colour glyphs are drawn as their plain outline on Linux, Android and the web (no common system
  emoji font uses them).
- A colour font's palette cannot be chosen; palette 0 is used.
- On the web, text the browser draws (characters no bundled font covers) takes no font features or variable axes,
  and has no outline, so no stroke; letter spacing still applies.
- A full-width punctuation mark at the start or the end of a line keeps its width, unless the mark beside it on the
  line before or after trims it. Text in a system's own text field, and on the web text the browser draws, is not
  trimmed.
- There is no vertical text and no hyphenation.
- SVG images draw their text with resvg's own font matching and layout, not Fuju's text system. It finds the system's
  fonts (except on the web), the fonts the application loaded with `FontFamily.FromResource`, `FromBytes` or
  `FromFile`, and those given to `SvgFontFamilies.AddFontData`.

Next: [Text input](controls/text-input.md), [Basic controls](controls/basic.md).
