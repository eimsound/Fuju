using Fuju.Editing;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;
using Fuju.Typography;

namespace Fuju;

/// <summary>
/// Makes a <see cref="TextNode"/>'s text selectable (<c>.Selectable()</c>): drag to select, double-click for a word,
/// triple-click for a paragraph, shift-click to extend, the keyboard to extend and copy. The glyphs move to a layer of
/// their own and the selection is drawn by another above them, so that a selection that moves repaints only its
/// layer.
/// </summary>
internal sealed class SelectableText : TextBehavior
{
    private readonly GlyphLayerNode _glyphs;
    private readonly SelectionLayerNode _selection;
    private int _anchor;
    private int _caret;
    private int _granularity;
    private int _dragStart;
    private int _dragEnd;
    private bool _dragging;

    public SelectableText()
    {
        _glyphs = new GlyphLayerNode(this);
        _selection = new SelectionLayerNode(this);
    }

    public override Node? GlyphLayer => _glyphs;

    public override TextBreaker? Breaker => UnicodeTextBreaker.Instance;

    public int SelectionStart => Math.Min(_anchor, _caret);

    public int SelectionEnd => Math.Max(_anchor, _caret);

    public string SelectedText => Owner.TextIn(SelectionStart, SelectionEnd);

    internal SelectionLayerNode SelectionLayer => _selection;

    public override void Attach(TextNode owner)
    {
        base.Attach(owner);
        owner.AddLayer(_glyphs, front: false);
        owner.AddLayer(_selection, front: true);
        NodeInput input = NodeInput.Of(owner);
        input.Focusability = Focusability.Focusable;
        // Not a Tab stop, as WinUI's selectable TextBlock is not (TextBlock is no Control and takes focus only for the
        // selection a press makes); .TabStop(true) makes it one, in either order.
        if (!input.TabStopSet)
            input.SkipsTab = true;
        NodeInput.AddBehaviorKeyDown(owner, OnKeyDown);
        input.HasCursor = true;
        input.Cursor = CursorShape.Text;
        owner.InvalidateTextPaint();
    }

    public void Select(int anchor, int caret)
    {
        int length = Owner.Content.Length;
        anchor = Math.Clamp(anchor, 0, length);
        caret = Math.Clamp(caret, 0, length);
        if (anchor == _anchor && caret == _caret)
            return;
        _anchor = anchor;
        _caret = caret;
        _selection.InvalidateOwnPaint();
        Owner.Host?.ActiveSemantics?.OnPropertiesChanged(Owner);
    }

    /// <summary>Where the selection started (it stays when extended), for accessibility.</summary>
    public int Anchor => _anchor;

    /// <summary>Where the selection ends: the caret, for accessibility.</summary>
    public int Caret => _caret;

    /// <summary>
    /// The selection follows the edit: an end before it stays, one after it moves with the text, one inside what was
    /// removed goes to where the edit starts. Text appended after the selection therefore leaves it alone, and a text
    /// replaced as a whole loses it.
    /// </summary>
    public override void OnTextChanged(int start, int removed, int inserted)
    {
        if (start == 0 && removed > 0 && Math.Max(_anchor, _caret) <= removed)
        {
            Select(0, 0); // Everything selected was replaced.
            return;
        }

        Select(Follow(_anchor, start, removed, inserted), Follow(_caret, start, removed, inserted));
    }

    private static int Follow(int index, int start, int removed, int inserted) =>
        index <= start ? index : index >= start + removed ? index + inserted - removed : start;

    /// <summary>Copies the selection to the clipboard: the copy key, and the "Copy" action for assistive technologies.</summary>
    internal void CopySelection()
    {
        if (SelectionEnd > SelectionStart && Owner.Host?.Clipboard is { } clipboard)
            _ = clipboard.SetTextAsync(SelectedText);
    }

    public override void Arrange(LayoutPass pass, in Edges padding, Size content)
    {
        var size = new Size(content.Width + padding.Horizontal, content.Height + padding.Vertical);
        _glyphs.Measure(pass, Constraints.Tight(size));
        _glyphs.SetPosition(default);
        _selection.Measure(pass, Constraints.Tight(size));
        _selection.SetPosition(default);
    }

    private TextSource Source => Owner.Layout!.Source;

    private int HitTest(Point window)
    {
        Point local = PointerTracking.ToLocal(Owner, window);
        Edges padding = Owner.ResolvedPadding;
        int index = Owner.Layout!.HitTest(new Point(local.X - padding.Left, local.Y - padding.Top), out _);
        return TextBoundaries.SnapToGrapheme(Source, UnicodeTextBreaker.Instance, index);
    }

    public override void PointerPressed(in PointerEvent pointerEvent)
    {
        if (Owner.Layout is null)
            return;
        int index = HitTest(pointerEvent.Position);
        _granularity = Math.Clamp(pointerEvent.ClickCount, 1, 3);
        _dragging = true;
        if (_granularity == 1)
        {
            bool extend = (pointerEvent.Modifiers & KeyModifiers.Shift) != 0;
            Select(extend ? _anchor : index, index);
            _dragStart = _dragEnd = _anchor;
            return;
        }

        (int start, int end) = _granularity == 2 ? TextBoundaries.WordAt(Source, index) : TextBoundaries.ParagraphAt(Source, index);
        _dragStart = start;
        _dragEnd = end;
        Select(start, end);
    }

    public override void PointerMoved(Point position)
    {
        if (!_dragging || Owner.Layout is null)
            return;
        int index = HitTest(position);
        if (_granularity == 1)
        {
            Select(_dragStart, index);
            return;
        }

        (int start, int end) = _granularity == 2 ? TextBoundaries.WordAt(Source, index) : TextBoundaries.ParagraphAt(Source, index);
        if (index < _dragStart)
            Select(_dragEnd, start);
        else
            Select(_dragStart, Math.Max(end, _dragEnd));
    }

    public override void PointerReleased(Point position) => _dragging = false;

    public override void PointerCancelled() => _dragging = false;

    private void OnKeyDown(KeyEventArgs args)
    {
        if (Owner.Layout is null || args.Kind != KeyEventKind.Down)
            return;
        EditingKeyBindings keys = EditingKeyBindings.For(args.Host.Input.PrimaryModifier);
        if (!keys.TryMatch(args.Event, out EditBinding binding))
            return;
        TextSource source = Source;
        int length = Owner.Content.Length;
        switch (binding.Command)
        {
            case TextCommand.SelectAll:
                Select(0, length);
                break;
            case TextCommand.Copy:
                CopySelection();
                break;
            case TextCommand.MoveLeft or TextCommand.MoveRight when binding.Extends:
            {
                bool forward = (binding.Command == TextCommand.MoveRight) != Owner.IsRightToLeft;
                int next = forward
                    ? TextBoundaries.NextGrapheme(source, UnicodeTextBreaker.Instance, _caret)
                    : TextBoundaries.PreviousGrapheme(source, UnicodeTextBreaker.Instance, _caret);
                Select(_anchor, next);
                break;
            }

            case TextCommand.MoveWordLeft or TextCommand.MoveWordStartLeft or TextCommand.MoveWordRight or TextCommand.MoveWordEndRight when binding.Extends:
            {
                bool forward = (binding.Command is TextCommand.MoveWordRight or TextCommand.MoveWordEndRight) != Owner.IsRightToLeft;
                int next = !forward ? TextBoundaries.PreviousWordStart(source, _caret)
                    : keys.IsMac ? TextBoundaries.NextWordEnd(source, _caret) : TextBoundaries.NextWordStart(source, _caret);
                Select(_anchor, next);
                break;
            }

            case TextCommand.MoveLineStart or TextCommand.MoveParagraphStart when binding.Extends:
                Select(_anchor, TextBoundaries.ParagraphAt(source, _caret).Start);
                break;
            case TextCommand.MoveLineEnd or TextCommand.MoveParagraphEnd when binding.Extends:
            {
                int p = TextBoundaries.ParagraphOf(source, _caret);
                Select(_anchor, source.ParagraphStart(p) + source.ParagraphText(p).Length);
                break;
            }

            case TextCommand.MoveDocumentStart when binding.Extends:
                Select(_anchor, 0);
                break;
            case TextCommand.MoveDocumentEnd when binding.Extends:
                Select(_anchor, length);
                break;
            default:
                return;
        }

        args.Handled = true;
    }

    /// <summary>Draws the owner's glyphs, so that the selection above them repaints alone.</summary>
    internal sealed class GlyphLayerNode(SelectableText owner) : Node
    {
        /// <inheritdoc/>
        protected internal override bool HitsContent(float x, float y) => false;

        /// <inheritdoc/>
        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) => constraints.Constrain(default);

        /// <inheritdoc/>
        protected override void PaintContent(PaintContext context) => owner.Owner.PaintGlyphs(context, default, linkStyles: false);
    }

    /// <summary>Draws the selection highlight and the selected glyphs in the selected-text colour.</summary>
    internal sealed class SelectionLayerNode(SelectableText owner) : Node
    {
        internal int PaintCount { get; private set; }

        /// <inheritdoc/>
        protected internal override bool HitsContent(float x, float y) => false;

        /// <inheritdoc/>
        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) => constraints.Constrain(default);

        /// <inheritdoc/>
        protected override void PaintContent(PaintContext context)
        {
            PaintCount++;
            TextNode text = owner.Owner;
            if (text.Layout is not { } layout || owner.SelectionEnd <= owner.SelectionStart)
                return;
            Theme theme = Host!.PaintEnvironment.Theme;
            Color background = theme.Get(ThemeColors.SelectionBackground);
            Color foreground = theme.Get(ThemeColors.SelectionForeground);
            Edges padding = text.ResolvedPadding;
            Span<Rect> rects = stackalloc Rect[256];
            int n = layout.GetRangeRects(owner.SelectionStart, owner.SelectionEnd, rects);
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
    }
}
