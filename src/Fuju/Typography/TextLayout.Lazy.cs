namespace Fuju.Typography;

public sealed partial class TextLayout
{
    /// <summary>
    /// Shapes paragraphs only as they are needed, for a large document in a text area: those in the view range
    /// (<see cref="SetViewRange"/>) at each <see cref="Layout(ITextSystem, in TextLayoutOptions)"/>, and any other as soon as it is asked for
    /// (<see cref="Paragraph"/>: the caret's, one a selection or a movement reaches). The rest count at an estimated
    /// height, so that opening a document of a million lines shapes a screenful, and paragraph tops are prefix sums
    /// (<see cref="PrefixIndex{T}"/>) that an edit updates in O(log n).
    /// </summary>
    /// <remarks>
    /// Only an editor calls this, so the lazy code is reached only from here: an application with labels only keeps none
    /// of it. Lazy layout has no line limit, and the width is that of the widest line shaped so far. A paragraph once
    /// shaped stays shaped until it changes.
    /// </remarks>
    public void UseLazyShaping()
    {
        if (_lazy is not null)
            return;
        _lazy = new LazyParagraphs(this);
    }

    /// <summary>Whether a paragraph is shaped, without shaping it; for tests.</summary>
    internal bool IsShapedUnchecked(int paragraph) => _paragraphs[paragraph] is { IsShaped: true };

    /// <summary>What lazy layout does in place of the eager code; see <see cref="UseLazyShaping"/>.</summary>
    private abstract class LazyMode
    {
        public abstract double Height { get; }

        public abstract double Top(int paragraph);

        public abstract int AtY(double y);

        public abstract void SetView(double top, double bottom);

        public abstract ParagraphLayout Ensure(int paragraph);

        public abstract void Replace(int index, int removed, int inserted);

        public abstract void InvalidateAll();

        public abstract void InvalidateLines();

        public abstract bool Layout(ITextSystem textSystem, in TextLayoutParams parameters);
    }

    private sealed class LazyParagraphs(TextLayout owner) : LazyMode
    {
        private readonly PrefixIndex<double> _heights = new();
        private ITextSystem? _textSystem;
        private TextLayoutParams _params;
        private double _viewTop;
        private double _viewBottom = 2000;
        private bool _synced;
        private float _lineHeight = float.NaN;
        private double _shapedWidth;
        private long _shapedLength;

        public override double Height => _synced ? _heights.Total : 0;

        public override double Top(int paragraph) => _synced ? _heights.Prefix(paragraph) : 0;

        public override int AtY(double y) => _synced ? Math.Clamp(_heights.Find(y), 0, Math.Max(0, owner._count - 1)) : 0;

        public override void SetView(double top, double bottom)
        {
            _viewTop = top;
            _viewBottom = Math.Max(top, bottom);
        }

        public override ParagraphLayout Ensure(int paragraph)
        {
            ParagraphLayout layout = owner._paragraphs[paragraph] ??= new ParagraphLayout();
            if (_textSystem is not null && (!layout.IsShaped || !layout.IsBroken))
                ShapeOne(paragraph, layout);
            return layout;
        }

        private void ShapeOne(int p, ParagraphLayout layout)
        {
            TextSource source = owner._source;
            LineOptions lines = owner.LineOptionsOf(p, layout, _params, out TextDirection direction);
            ReadOnlySpan<char> text = source.ParagraphText(p);
            layout.Shape(_textSystem!, text, source.ParagraphStyles(p), direction, _params.RightToLeft, _params.DefaultFont,
                _params.DefaultSize, _params.DefaultStyle, _params.Lines.Breaker, _params.Language, _params.DefaultFeatures, _params.DefaultLetterSpacing);
            layout.Break(_textSystem!, text, lines);
            if (_synced)
                _heights.Set(p, layout.Height);
            owner._width = Math.Max(owner._width, ExtentOf(layout));
            if (text.Length > 0 && layout.LineCount == 1)
            {
                _shapedWidth += layout.Width;
                _shapedLength += text.Length;
            }
        }

        /// <summary>
        /// An unshaped paragraph's height: its length at the average advance seen so far, in whole lines of the first
        /// paragraph's height, within its indents, with the space above and below it.
        /// </summary>
        private double Estimate(int paragraph)
        {
            TextSource source = owner._source;
            int length = source.ParagraphText(paragraph).Length;
            ParagraphOptions own = source.ParagraphOptions(paragraph);
            float maxWidth = _params.Lines.MaxWidth - own.StartIndent - own.EndIndent;
            int lines = 1;
            if (_params.Lines.Wrapping != TextWrapping.NoWrap && float.IsFinite(maxWidth) && maxWidth > 0 && _shapedLength > 0 && length > 0)
                lines = Math.Max(1, (int)Math.Ceiling(length * (_shapedWidth / _shapedLength) / maxWidth));
            return (lines * (double)_lineHeight) + own.SpaceBefore + own.SpaceAfter;
        }

        public override void Replace(int index, int removed, int inserted)
        {
            if (!_synced)
                return;
            int count = owner._count;
            ParagraphLayout[] paragraphs = owner._paragraphs;
            if (removed == inserted)
            {
                for (int i = index; i < index + inserted; i++)
                    paragraphs[i]?.Invalidate();
                return; // The old heights stand until the paragraphs are shaped again.
            }

            int delta = inserted - removed;
            if (paragraphs.Length < count + delta)
                Array.Resize(ref owner._paragraphs, Math.Max(count + delta, paragraphs.Length * 2));
            paragraphs = owner._paragraphs;
            Array.Copy(paragraphs, index + removed, paragraphs, index + inserted, count - index - removed);
            if (delta < 0)
                Array.Clear(paragraphs, count + delta, -delta);
            for (int i = index; i < index + inserted; i++)
            {
                if (i < index + Math.Min(removed, inserted) && paragraphs[i] is { } kept)
                    kept.Invalidate();
                else
                    paragraphs[i] = null!;
            }

            owner._count = owner._laidOut = owner._lineCount = count + delta;
            Span<double> fresh = _heights.BeginSplice(index, removed, inserted);
            for (int i = 0; i < fresh.Length; i++)
                fresh[i] = Estimate(index + i);
            _heights.EndRebuild();
        }

        public override void InvalidateAll()
        {
            ParagraphLayout[] paragraphs = owner._paragraphs;
            for (int i = 0; i < owner._count; i++)
                paragraphs[i]?.Invalidate();
            _synced = _synced && owner._count == owner._source.ParagraphCount;
        }

        public override void InvalidateLines()
        {
            ParagraphLayout[] paragraphs = owner._paragraphs;
            for (int i = 0; i < owner._count; i++)
                paragraphs[i]?.InvalidateLines();
        }

        public override bool Layout(ITextSystem textSystem, in TextLayoutParams parameters)
        {
            _textSystem = textSystem;

            // The estimate is a line's height, which the scale rounds and a fixed line height sets: either change makes
            // every estimate wrong, so the paragraphs are taken afresh.
            if (_synced && (parameters.Lines.Scale != _params.Lines.Scale || !parameters.Lines.LineHeight.Equals(_params.Lines.LineHeight)))
                _synced = false;
            _params = parameters;
            TextSource source = owner._source;
            int count = source.ParagraphCount;
            if (!_synced || owner._count != count)
                Sync(count);

            // The paragraphs in view, from the first downwards; each one shaped moves the ones after it to their place.
            int p = AtY(_viewTop);
            for (; p < count && _heights.Prefix(p) < _viewBottom; p++)
                Ensure(p);
            owner._truncated = false;
            return true;
        }

        /// <summary>Takes the source's paragraphs afresh: nothing shaped but the first, whose line sets the estimate.</summary>
        private void Sync(int count)
        {
            if (owner._paragraphs.Length < count || owner._paragraphs.Length > 2 * count + 16)
                owner._paragraphs = new ParagraphLayout[Math.Max(1, count)];
            else
                Array.Clear(owner._paragraphs);
            owner._count = owner._laidOut = owner._lineCount = count;
            owner._width = 0;
            owner._tops = new float[1];
            _synced = false;
            ParagraphLayout first = Ensure(0);
            _lineHeight = float.IsFinite(_params.Lines.LineHeight) && _params.Lines.LineHeight > 0
                ? _params.Lines.LineHeight
                : first.LineCount > 0 ? first.LineAt(0).Height : _params.DefaultSize * 1.33f;
            if (_params.Lines.Scale > 0)
                _lineHeight = new PixelGrid(_params.Lines.Scale).Round(_lineHeight); // As each line's height is rounded.
            Span<double> heights = _heights.BeginRebuild(count);
            heights[0] = first.Height;
            for (int i = 1; i < count; i++)
                heights[i] = Estimate(i);
            _heights.EndRebuild();
            _synced = true;
        }
    }
}
