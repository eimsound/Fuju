using Fuju.Graphics;
using Fuju.Styling;
using Fuju.Theming;
using Fuju.Typography;

namespace Fuju;

/// <summary>Text: one or more paragraphs, plain or with styled spans and links. Created with <c>UI.Text</c>.</summary>
/// <remarks>
/// <para>
/// The text is laid out through the window's <see cref="ITextSystem"/> by the core's paragraph layout: hard line
/// breaks (CR, LF, CR LF, NEL, LS, PS, VT, FF) start paragraphs; each paragraph's base direction comes from its first
/// strong character (or the node's direction, see <see cref="ReadingDirection"/>) and its levels from the Unicode
/// bidirectional algorithm; tabs advance to stops four times the font size apart. By default lines do not wrap
/// (<see cref="Wrapping"/>), as with a WinUI <c>TextBlock</c>. The result is kept until the content, a font property,
/// the options or the width available change; a width change only breaks lines again, reusing the shaped glyphs, and
/// only when the lines depend on the width (wrapping or an ellipsis).
/// </para>
/// <para>
/// The node's size is its widest line by the sum of its line heights: each line's height is the largest ascent plus
/// descent of the faces on it, unless a line height is set, in which case the extra space (or the overlap) is shared
/// equally above and below. A change of colour only repaints.
/// </para>
/// <para>
/// Every text property it does not set itself is inherited: the font family, size, weight, slant and line
/// height from the nearest ancestor that sets them (directly or through a text style token), else from the
/// theme's default text style (14 px Segoe UI Variable, or the platform's interface font where that is
/// missing, at the font's own line height); the colour from the nearest ancestor's foreground, else the theme's
/// <see cref="ThemeColors.Foreground"/>. Spans (<see cref="TextSpan"/>) take what they do not set from the node.
/// </para>
/// </remarks>
public sealed partial class TextNode : Node, IPointerTracker
{
    /// <summary>The size used when none is set or inherited, in logical pixels (WinUI's <c>ControlContentThemeFontSize</c>).</summary>
    public const float DefaultFontSize = 14;

    private string _content = "";
    private float _fontSize = float.NaN;
    private float _lineHeight = float.NaN;
    private int _textStyle;
    private ColorValue _color;
    private bool _hasColor;
    private FontDescriptor _font;
    private bool _hasFont;

    private TextSpan[]? _spans;
    private TextWrapping _wrapping;
    private TextAlignment _alignment;
    private LineJustifier? _justifier;
    private TextDirection _direction;
    private int _maxLines;

    private readonly StringTextSource _source = new();
    private TextLayout? _layout;
    private ITextSystem? _shapedWith;
    private bool _fontResolved;
    private bool _contentDirty = true;
    private float _resolvedSize = DefaultFontSize;
    private float _resolvedLineHeight = float.NaN;
    private string? _resolvedLanguage;
    private ResolvedRunStyle[] _styles = new ResolvedRunStyle[1];
    private StyleSpan[] _spanScratch = [];
    private TextBehavior? _behavior;

    /// <summary>Creates an empty text node.</summary>
    public TextNode()
    {
    }

    /// <summary>The text. For a node made of spans, their texts joined.</summary>
    /// <remarks>Setting it on a node made of spans replaces the spans with plain text.</remarks>
    public string Content
    {
        get => _content;
        set
        {
            value ??= "";
            if (_spans is null && string.Equals(value, _content, StringComparison.Ordinal))
                return;
            if (_spans is not null)
                DetachSpans();
            _content = value;
            OnContentChanged();
        }
    }

    /// <summary>The spans, for a node made of them; otherwise empty.</summary>
    public ReadOnlySpan<TextSpan> Spans => _spans;

    /// <summary>
    /// The font size, in logical pixels: the node's own if set, else the size it resolved at its last layout (the
    /// inherited one), else <see cref="DefaultFontSize"/>. Setting it overrides what is inherited.
    /// </summary>
    public float TextSize
    {
        get => !float.IsNaN(_fontSize) ? _fontSize : _resolvedSize;
        set
        {
            if (value.Equals(_fontSize))
                return;
            _fontSize = value;
            DropFont();
        }
    }

    /// <summary>The node's own text colour, or transparent when it inherits its colour (or uses a token).</summary>
    public Color TextColor
    {
        get => _hasColor && _color.Token == 0 ? _color.Color : default;
        set => SetColor(ColorValue.Of(value));
    }

    /// <summary>The node's own font, as a description the text system resolves; overrides the inherited family, weight and slant.</summary>
    public FontDescriptor FontDescriptor
    {
        get => _font;
        set
        {
            if (_hasFont && value == _font)
                return;
            _font = value;
            _hasFont = true;
            DropFont();
        }
    }

    /// <summary>The node's own line height in logical pixels, or <see cref="float.NaN"/> to inherit it.</summary>
    public float TextLineHeight
    {
        get => _lineHeight;
        set
        {
            if (value.Equals(_lineHeight))
                return;
            _lineHeight = value;
            DropFont();
        }
    }

    /// <summary>How lines wider than the space continue; <see cref="TextWrapping.NoWrap"/> by default. Set with <c>.Wrap(...)</c>.</summary>
    public TextWrapping Wrapping
    {
        get => _wrapping;
        set
        {
            if (value == _wrapping)
                return;
            _wrapping = value;
            if (value != TextWrapping.NoWrap)
                WrappingBreaker ??= UnicodeTextBreaker.Instance; // Reached only by code that wraps, so unwrapped text carries no line breaking.
            InvalidateLayout();
        }
    }

    /// <summary>How lines are placed across the node's width. Set with <c>.TextAlign(...)</c>.</summary>
    public TextAlignment TextAlignment
    {
        get => _alignment;
        set
        {
            if (value == _alignment)
                return;
            _alignment = value;
            _justifier = value == TextAlignment.Justify ? ParagraphLayout.Justifier : null; // Only code that justifies carries the justifier.
            InvalidateLayout();
            InvalidateSubtreePaint(); // The lines move without being broken again: the glyph and selection layers draw them anew.
        }
    }

    /// <summary>How each paragraph's base direction is chosen. Set with <c>.TextDirection(...)</c>.</summary>
    public TextDirection ReadingDirection
    {
        get => _direction;
        set
        {
            if (value == _direction)
                return;
            _direction = value;
            InvalidateLayout();
        }
    }

    /// <summary>
    /// The most lines shown, or zero for no limit. Text beyond the last line is left out and the last line ends with
    /// an ellipsis; with it, a line wider than the space is cut short with an ellipsis rather than overflowing. Set
    /// with <c>.MaxLines(...)</c>.
    /// </summary>
    public int LineLimit
    {
        get => _maxLines;
        set
        {
            value = Math.Max(0, value);
            if (value == _maxLines)
                return;
            _maxLines = value;
            InvalidateLayout();
        }
    }

    /// <summary>Whether the last layout left text out (a line limit or an ellipsis).</summary>
    public bool IsTrimmed => _layout?.IsTruncated ?? false;

    /// <summary>The number of lines as of the last layout.</summary>
    public int LineCount => _layout?.LineCount ?? 0;

    /// <summary>The font size the last layout used.</summary>
    internal float ResolvedSize => _resolvedSize;

    /// <summary>The layout as of the last measure, or null before.</summary>
    internal TextLayout? Layout => _layout;

    /// <summary>The first line's baseline, relative to the content's top, as of the last layout.</summary>
    internal float FirstBaseline =>
        _layout is { ParagraphCount: > 0 } layout && layout.Paragraph(0).LineCount > 0 ? layout.Paragraph(0).LineAt(0).Baseline : 0;

    /// <summary>The behaviour installed by <c>.Selectable()</c>, if any.</summary>
    internal TextBehavior? Behavior
    {
        get => _behavior;
        set
        {
            _behavior = value;
            value?.Attach(this);
        }
    }

    /// <summary>The resolved style of each style index: 0 is the node's own, <c>i + 1</c> span <c>i</c>'s.</summary>
    internal ReadOnlySpan<ResolvedRunStyle> RunStyles => _styles;

    /// <summary>Sets the node's own colour, as a value or a token.</summary>
    internal void SetColor(ColorValue value)
    {
        if (_hasColor && _color.Equals(value))
            return;
        _color = value;
        _hasColor = true;
        if (StyleDataOrNull is { } style)
        {
            style.Local.SetForeground(value);
            style.Touch();
        }
        else
        {
            InvalidateTextPaint();
        }
    }

    /// <summary>Sets the node's own text style token.</summary>
    internal void SetTextStyle(TextStyleToken token)
    {
        if (_textStyle == token.Id)
            return;
        _textStyle = token.Id;
        DropFont();
    }

    /// <summary>Adds a behaviour's layer: under the links (<paramref name="front"/> false) or above everything.</summary>
    internal void AddLayer(Node layer, bool front)
    {
        if (front)
            AddChild(layer);
        else
            InsertChild(0, layer);
        InvalidateLayout();
    }

    /// <summary>Makes the node's content these spans; called once, by <c>UI.Text(params TextSpan[])</c>.</summary>
    internal void SetSpans(TextSpan[] spans)
    {
        _spans = spans;
        for (int i = 0; i < spans.Length; i++)
        {
            TextSpan span = spans[i];
            if (span.Owner is not null)
                throw new ArgumentException("A span belongs to one text node; create a new one for each.", nameof(spans));
            span.Owner = this;
            if (span is HyperlinkSpan link)
            {
                var node = new HyperlinkNode(this, link, i + 1);
                link.Node = node;
                AddChild(node);
            }
        }

        _content = JoinSpans();
        DropFont();
        OnContentChanged();
    }

    private void DetachSpans()
    {
        TextSpan[] spans = _spans!;
        _spans = null;
        for (int i = spans.Length - 1; i >= 0; i--)
        {
            spans[i].Owner = null;
            if (spans[i] is HyperlinkSpan { Node: { } node } link)
            {
                int index = IndexOfChild(node);
                if (index >= 0)
                    RemoveChildAt(index);
                link.Node = null;
            }
        }

        DropFont();
    }

    internal void OnSpanTextChanged()
    {
        _content = JoinSpans();
        OnContentChanged();
    }

    internal void OnSpanFontChanged() => DropFont();

    internal void OnSpanPaintChanged() => InvalidateTextPaint();

    private string JoinSpans()
    {
        TextSpan[] spans = _spans!;
        if (spans.Length == 1)
            return spans[0].Text;
        int length = 0;
        for (int i = 0; i < spans.Length; i++)
            length += spans[i].Text.Length;
        return string.Create(length, spans, static (destination, spans) =>
        {
            int at = 0;
            for (int i = 0; i < spans.Length; i++)
            {
                spans[i].Text.AsSpan().CopyTo(destination[at..]);
                at += spans[i].Text.Length;
            }
        });
    }

    private void OnContentChanged()
    {
        _contentDirty = true;
        _behavior?.OnTextChanged();
        InvalidateLayout();
        Host?.ActiveSemantics?.OnPropertiesChanged(this);
    }

    /// <summary>Repaints what draws the glyphs: the node, or the layer a behaviour moved them to.</summary>
    internal void InvalidateTextPaint()
    {
        if (_behavior?.GlyphLayer is { } layer)
            layer.InvalidateOwnPaint();
        else
            InvalidatePaint();
        ReadOnlySpan<Node> children = Children;
        for (int i = 0; i < children.Length; i++)
        {
            if (children[i] is HyperlinkNode link)
                link.InvalidateOwnPaint();
        }
    }

    private protected override NodeStyle CreateStyle()
    {
        var style = new NodeStyle(this);
        if (_hasColor)
            style.Local.SetForeground(_color);
        return style;
    }

    /// <inheritdoc/>
    protected internal override void OnInheritedTextChanged() => DropFont();

    private void DropFont()
    {
        _fontResolved = false;
        _layout?.InvalidateAll();
        InvalidateLayout();
    }

    // ---- Layout ----

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        TextLayout layout = EnsureLayout(pass.TextSystem);
        bool widthMatters = _wrapping != TextWrapping.NoWrap || _maxLines > 0;
        var parameters = new TextLayoutParams
        {
            Direction = _direction,
            RightToLeft = pass.RightToLeft,
            DefaultFont = _styles[0].Font,
            DefaultSize = _styles[0].Size,
            DefaultStyle = 0,
            Language = _resolvedLanguage,
            Lines = new LineOptions
            {
                MaxWidth = widthMatters ? constraints.MaxWidth : float.PositiveInfinity,
                Wrapping = _wrapping,
                Breaker = _wrapping != TextWrapping.NoWrap ? _behavior?.Breaker ?? WrappingBreaker : _behavior?.Breaker,
                MaxLines = _maxLines,
                Ellipsis = _maxLines > 0,
                LineHeight = _resolvedLineHeight,
                TabWidth = float.NaN,
                Justifier = _justifier,
            },
        };
        if (layout.Layout(pass.TextSystem, parameters))
            InvalidateTextPaint();
        Size size = constraints.Constrain(new Size(layout.Width, layout.Height));
        layout.AlignWidth = size.Width;
        layout.Alignment = _alignment;
        ArrangeChildren(pass, padding, size);
        return size;
    }

    /// <summary>The breaker wrapping uses; set by the <c>.Wrap(...)</c> modifier, so that unwrapped text carries no line breaking tables.</summary>
    internal TextBreaker? WrappingBreaker { get; set; }

    private TextLayout EnsureLayout(ITextSystem textSystem)
    {
        if (!ReferenceEquals(textSystem, _shapedWith))
        {
            _shapedWith = textSystem;
            _fontResolved = false;
        }

        _layout ??= new TextLayout(_source);
        if (!_fontResolved)
        {
            ResolveFonts(textSystem);
            _fontResolved = true;
            _contentDirty = true;
        }

        if (_contentDirty)
        {
            _source.SetText(_content);
            _source.SetStyles(BuildSpans());
            _layout.InvalidateAll();
            _contentDirty = false;
        }

        return _layout;
    }

    private ReadOnlySpan<StyleSpan> BuildSpans()
    {
        TextSpan[]? spans = _spans;
        if (spans is null)
            return default;
        if (_spanScratch.Length < spans.Length)
            _spanScratch = new StyleSpan[spans.Length];
        int at = 0;
        int n = 0;
        for (int i = 0; i < spans.Length; i++)
        {
            int length = spans[i].Text.Length;
            if (length > 0)
            {
                ref ResolvedRunStyle style = ref _styles[i + 1];
                _spanScratch[n++] = new StyleSpan(at, length, style.Font, style.Size, i + 1);
            }

            at += length;
        }

        return new ReadOnlySpan<StyleSpan>(_spanScratch, 0, n);
    }

    private void ResolveFonts(ITextSystem textSystem)
    {
        FontFallback.Ready(textSystem);
        Theme theme = ThemeAt();
        var text = default(TextInheritance);
        if (!float.IsNaN(_fontSize))
            text.TakeSize(_fontSize);
        if (!float.IsNaN(_lineHeight))
            text.TakeLineHeight(_lineHeight);
        if (_hasFont)
        {
            text.TakeFamily(null);
            text.TakeWeight(_font.Weight);
            text.TakeItalic(_font.Italic);
        }

        for (Node? node = this; node is not null && !text.IsComplete; node = node.Parent)
        {
            if (node.StyleDataOrNull is { } style)
            {
                text.Add(style.Local, theme);
                if (style.Variant is { } picked)
                    text.Add(picked, theme); // Under the node's own, as the picked style's paint is.
            }

            if (node == this && _textStyle != 0)
                text.Add(theme.Get(new TextStyleToken(_textStyle)));
        }

        if (!text.IsComplete)
            text.Add(theme.Get(ThemeTextStyles.Default));

        // The system's text scale (SystemAppearance.TextScale) applies to every size and absolute line height.
        float textScale = Host?.TextScale ?? 1;
        _resolvedSize = (text.Size > 0 ? text.Size : DefaultFontSize) * textScale;
        _resolvedLineHeight = text.LineHeight * textScale;
        _resolvedLanguage = TextLanguage.Resolver?.Invoke(this);
        int count = (_spans?.Length ?? 0) + 1;
        if (_styles.Length < count)
            _styles = new ResolvedRunStyle[count];

        FontId baseFont = _hasFont ? textSystem.ResolveFont(_font) : FontFallback.Resolve(textSystem, text.Family, text.Weight, text.Italic);
        _styles[0] = ResolvedRunStyle.Create(textSystem, baseFont, _resolvedSize, default);
        for (int i = 1; i < count; i++)
        {
            TextSpan span = _spans![i - 1];
            float size = span.TextSize > 0 ? span.TextSize * textScale : _resolvedSize;
            FontId font = baseFont;
            if (span.AffectsFont)
            {
                int weight = span.Weight > 0 ? span.Weight : (_hasFont ? _font.Weight : text.Weight);
                bool italic = span.IsItalic ?? (_hasFont ? _font.Italic : text.Italic);
                font = _hasFont && span.Family is null
                    ? textSystem.ResolveFont(new FontDescriptor(_font.Family, weight, italic))
                    : FontFallback.Resolve(textSystem, span.Family ?? (_hasFont ? null : text.Family), weight, italic);
            }

            _styles[i] = ResolvedRunStyle.Create(textSystem, font, size, span);
        }
    }

    /// <summary>Places the link nodes over their text and lets a behaviour place its layers.</summary>
    private void ArrangeChildren(LayoutPass pass, in Edges padding, Size content)
    {
        TextLayout layout = _layout!;
        ReadOnlySpan<Node> children = Children;
        if (children.IsEmpty)
            return;
        Span<Rect> rects = stackalloc Rect[16];
        int at = 0;
        int spanIndex = 0;
        for (int c = 0; c < children.Length; c++)
        {
            if (children[c] is not HyperlinkNode link)
                continue;

            // The link's range: the spans before it give its start.
            while (spanIndex < link.StyleIndex - 1)
                at += _spans![spanIndex++].Text.Length;
            int length = link.HyperlinkSpan.Text.Length;
            int n = layout.GetRangeRects(at, at + length, rects);
            Rect bounds = n == 0 ? default : rects[0];
            for (int i = 1; i < n; i++)
            {
                Rect r = rects[i];
                float left = MathF.Min(bounds.X, r.X), top = MathF.Min(bounds.Y, r.Y);
                bounds = new Rect(left, top, MathF.Max(bounds.Right, r.Right) - left, MathF.Max(bounds.Bottom, r.Bottom) - top);
            }

            link.SetRects(rects[..n], bounds.Origin);
            link.Measure(pass, Constraints.Tight(bounds.Size));
            link.SetPosition(new Point(padding.Left + bounds.X, padding.Top + bounds.Y));
        }

        _behavior?.Arrange(pass, padding, content);
    }

    // ---- Painting ----

    /// <inheritdoc/>
    protected override void PaintContent(PaintContext context)
    {
        if (_behavior?.GlyphLayer is not null)
            return;
        PaintGlyphs(context, default, linkStyles: false);
    }

    /// <summary>The node's own text colour resolved, when it sets one and keeps it out of style data; else <see langword="null"/>.</summary>
    internal Color? OwnColorOrNull(Theme theme) => _hasColor && StyleDataOrNull is null ? _color.Resolve(theme) : null;

    /// <summary>The colour of the node's own text.</summary>
    internal Color BaseColor()
    {
        PaintEnvironment environment = Host!.PaintEnvironment;
        return _hasColor && StyleDataOrNull is null ? _color.Resolve(environment.Theme)
            : environment.HasForeground ? environment.Foreground
            : environment.Theme.Get(ThemeColors.Foreground);
    }

    /// <summary>
    /// Draws the text's glyphs and decorations at <paramref name="offset"/> from the node's top-left corner: every run
    /// except links' (which their nodes draw), or, with <paramref name="only"/>, only the runs of that style index.
    /// </summary>
    internal void PaintGlyphs(PaintContext context, Point offset, bool linkStyles, int only = -1, Color? color = null, float firstY = float.NegativeInfinity, float lastY = float.PositiveInfinity, bool noUnderline = false)
    {
        TextLayout? layout = _layout;
        if (layout is null || layout.ParagraphCount == 0)
            return;
        Edges padding = ResolvedPadding;
        Theme theme = Host!.PaintEnvironment.Theme;
        Color baseColor = color ?? BaseColor();
        float originX = offset.X + padding.Left;
        float originY = offset.Y + padding.Top;
        int first = float.IsFinite(firstY) ? layout.ParagraphAtY(firstY - originY) : 0;
        for (int p = first; p < layout.ParagraphCount; p++)
        {
            float top = (float)layout.ParagraphTop(p);
            if (originY + top > lastY)
                break;
            ParagraphLayout paragraph = layout.Paragraph(p);
            ReadOnlySpan<LayoutLine> lines = paragraph.Lines;
            for (int l = 0; l < lines.Length; l++)
            {
                ref readonly LayoutLine line = ref lines[l];
                float left = originX + layout.LineLeft(paragraph, line);
                float baseline = originY + top + line.Baseline;
                // Decorations stop where the white space hanging at the line's end begins (at its right end in a
                // left-to-right paragraph, its left end in a right-to-left one): a link wrapped after its space is
                // not underlined under it.
                float decorationStart = left + (paragraph.IsRightToLeft ? line.TrailingWidth : 0);
                float decorationEnd = decorationStart + line.Width;
                ReadOnlySpan<VisualRun> runs = paragraph.RunsOf(line);
                for (int r = 0; r < runs.Length; r++)
                {
                    ref readonly VisualRun run = ref runs[r];
                    if (run.IsTab)
                        continue;
                    ref readonly ResolvedRunStyle style = ref _styles[run.Style];
                    if (only >= 0 ? run.Style != only : (style.IsLink && !linkStyles))
                        continue;
                    TextSpan? span = run.Style > 0 && _spans is { } spans ? spans[run.Style - 1] : null;
                    Color runColor = color ?? (span is { HasColor: true } && only < 0 ? span.ColorValue.Resolve(theme) : baseColor);
                    float x = left + run.X;
                    context.DrawGlyphs(paragraph.GlyphsOf(run), new Point(x, baseline), run.Size, runColor);
                    if (span is { Decorations: not TextDecorations.None } && !run.IsEllipsis)
                    {
                        float start = MathF.Max(x, decorationStart), end = MathF.Min(x + run.Width, decorationEnd);
                        if (end > start)
                            PaintDecorations(context, style, noUnderline ? span.Decorations & ~TextDecorations.Underline : span.Decorations, start, baseline, end - start, runColor);
                    }
                }
            }
        }
    }

    private static void PaintDecorations(PaintContext context, in ResolvedRunStyle style, TextDecorations decorations, float x, float baseline, float width, Color color)
    {
        if ((decorations & TextDecorations.Underline) != 0)
        {
            float thickness = Math.Max(style.UnderlineThickness, 1);
            context.DrawUnderline(x, baseline + style.UnderlineOffset - (thickness / 2), width, thickness, color);
        }

        if ((decorations & TextDecorations.Strikethrough) != 0)
        {
            float thickness = Math.Max(style.StrikethroughThickness, 1);
            context.DrawUnderline(x, baseline - style.StrikethroughOffset - (thickness / 2), width, thickness, color);
        }
    }

    // ---- Pointer ----

    bool IPointerTracker.TracksPointer => _behavior is not null;

    void IPointerTracker.PointerPressed(Point position)
    {
    }

    void IPointerTracker.PointerPressed(in Platform.PointerEvent pointerEvent) => _behavior?.PointerPressed(pointerEvent);

    void IPointerTracker.PointerMoved(Point position) => _behavior?.PointerMoved(position);

    bool IPointerTracker.PointerReleased(Point position)
    {
        _behavior?.PointerReleased(position);
        return false;
    }

    void IPointerTracker.PointerCancelled() => _behavior?.PointerCancelled();

    /// <inheritdoc/>
    protected override void OnUnmount() => _behavior?.OnUnmount();
}

/// <summary>A style index's font, size, metrics and paint, resolved at layout.</summary>
internal struct ResolvedRunStyle
{
    public FontId Font;
    public float Size;
    public float UnderlineOffset;
    public float UnderlineThickness;
    public float StrikethroughOffset;
    public float StrikethroughThickness;
    public bool IsLink;

    /// <summary>Resolves a style; a span's colour and decorations are read from the span when painting.</summary>
    public static ResolvedRunStyle Create(ITextSystem textSystem, FontId font, float size, TextSpan? span)
    {
        var style = new ResolvedRunStyle { Font = font, Size = size };
        if (span is null)
            return style;
        style.IsLink = span is HyperlinkSpan;
        FontMetrics metrics = textSystem.GetFontMetrics(font, size);
        style.UnderlineOffset = metrics.UnderlineOffset;
        style.UnderlineThickness = metrics.UnderlineThickness;
        style.StrikethroughOffset = metrics.StrikethroughOffset;
        style.StrikethroughThickness = metrics.StrikethroughThickness;
        return style;
    }
}
