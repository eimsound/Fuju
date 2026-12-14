using System.Numerics;
using Fuju;
using Fuju.Graphics;
using Fuju.Typography;
using static Fuju.UI;

namespace TextGuide;

// snippet: stroke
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
// endsnippet: stroke

// snippet: shape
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
// endsnippet: shape

// snippet: along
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
// endsnippet: along
