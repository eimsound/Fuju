using Fuju.Editing;
using Fuju.Graphics;
using Fuju.Theming;
using Fuju.Typography;

namespace Fuju;

/// <summary>
/// A text node's part in the selection of the <see cref="SelectionArea"/> it is in (a <c>.SelectionArea()</c> around it,
/// or its own with <c>.Selectable()</c>): the range of its text that is selected, and the layers that draw it. The
/// first time part of the text is selected its glyphs move to a layer of their own and the selection is drawn by
/// another above them, so that a selection that moves repaints only that layer; text never selected keeps no layers.
/// </summary>
internal sealed class SelectableText : TextBehavior
{
    private GlyphLayerNode? _glyphs;
    private SelectionLayerNode? _selection;
    private int _start;
    private int _end;
    private int _anchor;
    private int _caret;

    public override Node? GlyphLayer => _glyphs;

    public override TextBreaker? Breaker => UnicodeTextBreaker.Instance;

    /// <summary>The area that last gave the text a part of its selection or an end of it, while it has one.</summary>
    internal SelectionArea? Area { get; set; }

    /// <summary>The start of the selected range.</summary>
    public int SelectionStart => _start;

    /// <summary>The end of the selected range.</summary>
    public int SelectionEnd => _end;

    /// <summary>The selected text.</summary>
    public string SelectedText => Owner.TextIn(_start, _end);

    /// <summary>Where the selection started in this text (it stays when extended), for accessibility.</summary>
    public int Anchor => _anchor;

    /// <summary>Where the selection ends in this text: the caret, for accessibility.</summary>
    public int Caret => _caret;

    /// <summary>The layer that draws the selection, created the first time part of the text is selected.</summary>
    internal SelectionLayerNode SelectionLayer => _selection!;

    private int Length => Owner.TextLength;

    /// <summary>Selects from <paramref name="anchor"/> to <paramref name="caret"/> in this text, through the area it is in.</summary>
    public void Select(int anchor, int caret)
    {
        if (SelectionArea.Of(Owner) is { } area)
            area.SelectIn(Owner, anchor, caret);
    }

    /// <summary>Sets the selected range and where the selection's ends are in this text, as its area computed them.</summary>
    internal void SetRange(int start, int end, int anchor, int caret)
    {
        int length = Length;
        start = Math.Clamp(start, 0, length);
        end = Math.Clamp(end, start, length);
        anchor = Math.Clamp(anchor, 0, length);
        caret = Math.Clamp(caret, 0, length);
        bool rangeChanged = start != _start || end != _end;
        if (!rangeChanged && anchor == _anchor && caret == _caret)
            return;
        _start = start;
        _end = end;
        _anchor = anchor;
        _caret = caret;
        if (rangeChanged)
        {
            if (end > start && _selection is null)
                CreateLayers();
            _selection?.InvalidateOwnPaint();
        }

        Owner.Host?.ActiveSemantics?.OnPropertiesChanged(Owner);
    }

    /// <summary>Forgets the range without repainting: the text left its tree.</summary>
    private void Reset()
    {
        _start = _end = _anchor = _caret = 0;
    }

    private void CreateLayers()
    {
        TextNode owner = Owner;
        _glyphs = new GlyphLayerNode(this);
        _selection = new SelectionLayerNode(this);
        owner.AddLayer(_glyphs, front: false);
        owner.AddLayer(_selection, front: true);
        owner.InvalidatePaint(); // Its own paint no longer draws the glyphs.
    }

    /// <summary>
    /// The selection follows the edit: an end before it stays, one after it moves with the text, one inside what was
    /// removed goes to where the edit starts. Text appended after the selection therefore leaves it alone, and a text
    /// replaced as a whole loses it.
    /// </summary>
    public override void OnTextChanged(int start, int removed, int inserted)
    {
        if (Area is { } area)
            area.OnTextEdited(Owner, start, removed, inserted);
        else
            Reset();
    }

    /// <summary>Where an index goes when <paramref name="removed"/> characters at <paramref name="start"/> give way to <paramref name="inserted"/>.</summary>
    internal static int Follow(int index, int start, int removed, int inserted) =>
        index <= start ? index : index >= start + removed ? index + inserted - removed : start;

    public override void OnMount() => TextMembership.Installed?.Mounted(Owner);

    public override void OnUnmount()
    {
        if (Area is { } area)
            area.OnParticipantUnmounted(Owner);
        Reset();
        Area = null;
    }

    public override void Arrange(LayoutPass pass, in Edges padding, Size content)
    {
        if (_glyphs is null)
            return;
        var size = new Size(content.Width + padding.Horizontal, content.Height + padding.Vertical);
        if (Owner.Layout!.ChangedTop <= _selection!.PaintedBottom)
            _selection.InvalidateOwnPaint(); // The lines it covers, or the next one whose glyphs may reach into it, changed.
        _glyphs.Measure(pass, Constraints.Tight(size));
        _glyphs.SetPosition(default);
        _selection!.Measure(pass, Constraints.Tight(size));
        _selection.SetPosition(default);
    }

    // ---- The text as a participant: positions are indices of its content ----

    /// <summary>The position nearest a point in the text node's coordinates, at a grapheme boundary.</summary>
    internal static int HitTest(TextNode text, Point local)
    {
        if (text.Layout is not { } layout)
            return 0;
        Edges padding = text.ResolvedPadding;
        int index = layout.HitTest(new Point(local.X - padding.Left, local.Y - padding.Top), out _);
        return TextBoundaries.SnapToGrapheme(layout.Source, UnicodeTextBreaker.Instance, Math.Clamp(index, 0, text.TextLength));
    }

    /// <summary>The rectangle of the caret at a position, in the text node's coordinates.</summary>
    internal static Rect CaretRect(TextNode text, int position)
    {
        if (text.Layout is not { } layout)
            return new Rect(0, 0, 1, text.Size.Height);
        Edges padding = text.ResolvedPadding;
        return layout.CaretRect(Math.Clamp(position, 0, layout.Source.TotalLength), upstream: false).Offset(padding.Left, padding.Top);
    }

    internal static (int Start, int End) WordAt(TextNode text, int position) =>
        text.Layout is { } layout ? TextBoundaries.WordAt(layout.Source, UnicodeTextBreaker.Instance, position) : (0, text.TextLength);

    internal static (int Start, int End) ParagraphAt(TextNode text, int position) =>
        text.Layout is { } layout ? TextBoundaries.ParagraphAt(layout.Source, position) : (0, text.TextLength);

    /// <summary>Where a keyboard movement from a position ends in the text; the position itself at its edge.</summary>
    internal static int Move(TextNode text, int position, SelectionMovement movement, bool forward)
    {
        if (text.Layout is not { } layout)
            return forward ? text.TextLength : 0;
        TextSource source = layout.Source;
        position = Math.Clamp(position, 0, source.TotalLength);
        switch (movement)
        {
            case SelectionMovement.Character:
                return forward
                    ? TextBoundaries.NextGrapheme(source, UnicodeTextBreaker.Instance, position)
                    : TextBoundaries.PreviousGrapheme(source, UnicodeTextBreaker.Instance, position);
            case SelectionMovement.Word:
                return forward ? TextBoundaries.NextWordStart(source, UnicodeTextBreaker.Instance, position) : TextBoundaries.PreviousWordStart(source, UnicodeTextBreaker.Instance, position);
            case SelectionMovement.WordEnd:
                return forward ? TextBoundaries.NextWordEnd(source, UnicodeTextBreaker.Instance, position) : TextBoundaries.PreviousWordStart(source, UnicodeTextBreaker.Instance, position);
            default:
                if (!forward)
                    return TextBoundaries.ParagraphAt(source, position).Start;
                int p = TextBoundaries.ParagraphOf(source, position);
                return source.ParagraphStart(p) + source.ParagraphText(p).Length;
        }
    }

    /// <summary>
    /// A translucent tint keeps selected objects visible, as with selected images in a browser.
    /// </summary>
    internal static Color ObjectTint(Color selectionBackground) => selectionBackground.WithAlpha(selectionBackground.A * 0.4f);

    /// <summary>Draws the owner's glyphs, so that the selection above them repaints alone.</summary>
    internal sealed class GlyphLayerNode(SelectableText owner) : Node
    {
        /// <inheritdoc/>
        protected internal override bool HitsContent(float x, float y) => false;

        /// <inheritdoc/>
        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) => constraints.Constrain(default);

        /// <inheritdoc/>
        protected override void PaintContent(PaintContext context)
        {
            owner.Owner.PaintBackgrounds(context, default);
            owner.Owner.PaintGlyphs(context, default, linkStyles: false);
        }
    }

    /// <summary>Draws the selection highlight and the selected glyphs in the selected-text colour.</summary>
    internal sealed class SelectionLayerNode(SelectableText owner) : Node
    {
        internal int PaintCount { get; private set; }

        /// <summary>The bottom of the selection as last painted, in layout coordinates; negative infinity when none was.</summary>
        internal float PaintedBottom { get; private set; } = float.NegativeInfinity;

        /// <inheritdoc/>
        protected internal override bool HitsContent(float x, float y) => false;

        /// <inheritdoc/>
        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) => constraints.Constrain(default);

        /// <inheritdoc/>
        protected override void PaintContent(PaintContext context)
        {
            PaintCount++;
            PaintedBottom = float.NegativeInfinity;
            TextNode text = owner.Owner;
            if (text.Layout is not { } layout || owner._end <= owner._start)
                return;
            Theme theme = Host!.PaintEnvironment.Theme;
            Color background = theme.Get(ThemeColors.SelectionBackground);
            Color foreground = theme.Get(ThemeColors.SelectionForeground);
            Span<Rect> rects = stackalloc Rect[256];
            int end = Math.Min(owner._end, layout.Source.TotalLength);
            int start = Math.Min(owner._start, end);
            if (!text.HasObjects)
            {
                PaintText(context, text, layout, start, end, background, foreground, rects);
                return;
            }

            // An inline object's node cannot be drawn again in the selected colours: its box is tinted over it instead,
            // and the text on either side is highlighted as usual.
            InlineObjects objects = InlineObjects.Instance!;
            int at = start;
            while (true)
            {
                int index = objects.NextObject(text, at, end);
                int textEnd = index < 0 ? end : index;
                if (textEnd > at)
                    PaintText(context, text, layout, at, textEnd, background, foreground, rects);
                if (index < 0)
                    break;
                PaintObject(context, text, layout, index, background, rects);
                at = index + 1;
            }
        }

        /// <summary>The highlight of a range of text, and its glyphs over it in the selected-text colour.</summary>
        private void PaintText(PaintContext context, TextNode text, TextLayout layout, int start, int end, Color background, Color foreground, Span<Rect> rects)
        {
            Edges padding = text.ResolvedPadding;
            int n = layout.GetRangeRects(start, end, rects);
            for (int i = 0; i < n; i++)
                PaintedBottom = MathF.Max(PaintedBottom, rects[i].Bottom);
            for (int i = 0; i < n; i++)
                context.FillRect(rects[i].Offset(padding.Left, padding.Top), background);
            for (int i = 0; i < n; i++)
            {
                if (!context.PushClip(rects[i].Offset(padding.Left, padding.Top), default))
                    continue;
                text.PaintGlyphs(context, default, linkStyles: true, color: foreground);
                context.PopClip();
            }
        }

        /// <summary>The highlight of an inline object: its box on the line, tinted over its node.</summary>
        private void PaintObject(PaintContext context, TextNode text, TextLayout layout, int index, Color background, Span<Rect> rects)
        {
            Edges padding = text.ResolvedPadding;
            int n = layout.GetRangeRects(index, index + 1, rects);
            Color tint = ObjectTint(background);
            for (int i = 0; i < n; i++)
            {
                PaintedBottom = MathF.Max(PaintedBottom, rects[i].Bottom);
                context.FillRect(rects[i].Offset(padding.Left, padding.Top), tint);
            }
        }
    }
}
