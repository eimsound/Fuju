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
/// equally above and below. <c>.TextEdges(...)</c> starts and ends the box at the letters instead. A change of colour only repaints.
/// </para>
/// <para>
/// Every text property it does not set itself is inherited: the font family, size, weight, slant and line
/// height from the nearest ancestor that sets them (directly or through a text style token), else from the
/// theme's default text style (14 px Segoe UI Variable, or the platform's interface font where that is
/// missing, at the font's own line height); the colour from the nearest ancestor's foreground, else the theme's
/// <see cref="ThemeColors.Foreground"/>. Spans (<see cref="TextSpan"/>) take what they do not set from the node.
/// </para>
/// </remarks>
public sealed partial class TextNode : Node
{
    /// <summary>The size used when none is set or inherited, in logical pixels (WinUI's <c>ControlContentThemeFontSize</c>).</summary>
    public const float DefaultFontSize = 14;

    // The text of a plain node; for a node of spans, their text joined, made when read and kept until they change.
    private string? _content = "";
    private float _fontSize = float.NaN;
    private float _lineHeight = float.NaN;
    private int _textStyle;
    private ColorValue _color;
    private bool _hasColor;
    private FontDescriptor _font;
    private bool _hasFont;

    // Each style index's span (_spans[id - 1]), for painting; see TextNode.Spans.cs.
    private TextSpan?[]? _spans;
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
    private float _letterMiddle; // Of the default font at its size, above the baseline, as of the last layout.
    private string? _resolvedLanguage;
    private ResolvedRunStyle[] _styles = new ResolvedRunStyle[1];
    private StyleSpan[] _spanScratch = [];
    private int _sourceSpans;
    private TextInheritance _inherited;
    private FontId _baseFont;
    private float _textScale = 1;
    private TextBehavior? _behavior;

    /// <summary>Creates an empty text node.</summary>
    public TextNode()
    {
    }

    /// <summary>The text. For a node made of spans, their texts joined.</summary>
    /// <remarks>
    /// Setting it compares the new text with the old: the node lays out again from the first character that differs,
    /// and a selection before it, or after a common end, stays where it is, so text that grows keeps its selection.
    /// Setting it on a node made of spans replaces the spans with plain text.
    /// </remarks>
    public string Content
    {
        get => _content ??= JoinSpans();
        set
        {
            value ??= "";
            string old = Content;
            if (_spanList is not null)
                DetachSpans();
            else if (string.Equals(value, old, StringComparison.Ordinal))
                return;
            int prefix = old.AsSpan().CommonPrefixLength(value);
            int suffix = TextSpan.CommonSuffixLength(old.AsSpan(prefix), value.AsSpan(prefix));
            _content = value;
            if (prefix == old.Length && prefix == value.Length)
                return;
            MarkEdited(prefix, old.Length - prefix - suffix, value.Length - prefix - suffix);
            OnTextEdited(prefix, old.Length - prefix - suffix, value.Length - prefix - suffix);
        }
    }

    /// <summary>The spans, for a node made of them; otherwise empty. Change them with <see cref="SetSpans"/> and the methods beside it.</summary>
    public ReadOnlySpan<TextSpan> Spans => new(_spanList, 0, _spanCount);

    /// <summary>The text's length, without joining the spans' text.</summary>
    internal int TextLength => _spanList is null ? _content!.Length : _spanStarts[_spanCount];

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

    /// <summary>
    /// The first line as laid out (its baseline includes the half-leading of a line height the style fixes), inside the
    /// padding; the middle of its letters is the default font's at its size.
    /// </summary>
    protected override TextLine GetFirstLine()
    {
        if (_layout is not { ParagraphCount: > 0 } layout || layout.Paragraph(0).LineCount == 0)
            return TextLine.None;
        float baseline = ResolvedPadding.Top + (float)layout.ParagraphTop(0) + layout.Paragraph(0).LineAt(0).Baseline;
        return new TextLine(baseline, baseline - _letterMiddle);
    }

    /// <summary>The last line as laid out, within a line limit, as <see cref="GetFirstLine"/> gives the first.</summary>
    protected override TextLine GetLastLine()
    {
        if (_layout is not { ParagraphCount: > 0 and int count } layout || layout.Paragraph(count - 1) is not { LineCount: > 0 } last)
            return TextLine.None;
        float baseline = ResolvedPadding.Top + (float)layout.ParagraphTop(count - 1) + last.LineAt(last.LineCount - 1).Baseline;
        return new TextLine(baseline, baseline - _letterMiddle);
    }

    /// <summary>The text's part in selection, installed by <c>.Selectable()</c> or by the selection area it is in, if any.</summary>
    internal TextBehavior? Behavior
    {
        get => _behavior;
        set
        {
            _behavior = value;
            value?.Attach(this);
        }
    }

    /// <summary>The text from <paramref name="start"/> to <paramref name="end"/> as it is copied: an inline object as its alternative text.</summary>
    internal string TextIn(int start, int end) =>
        end <= start ? "" : _objectCount > 0 ? InlineObjects.Instance!.TextIn(this, start, end) : Content.Substring(start, end - start);

    /// <summary>The resolved style of each style index: 0 is the node's own, the others a span's (see <see cref="SpanOfStyle"/>).</summary>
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
        {
            AddChild(layer);
        }
        else
        {
            InsertChild(0, layer);
            _backLayers++;
        }

        InvalidateLayout();
    }

    /// <summary>
    /// The text changed: <paramref name="removed"/> characters at <paramref name="start"/> gave way to
    /// <paramref name="inserted"/> new ones. Everything that holds indices into the text (a selection) follows the edit.
    /// </summary>
    private void OnTextEdited(int start, int removed, int inserted)
    {
        _contentDirty = true;
        _behavior?.OnTextChanged(start, removed, inserted);
        _effects?.OnTextEdited(start, removed, inserted);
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
        if (_objectCount > 0)
            InlineObjects.Instance!.Measure(this, pass, constraints); // Their sizes first: the text lays them out as boxes.
        TextLayout layout = EnsureLayout(pass.TextSystem);
        bool widthMatters = _wrapping != TextWrapping.NoWrap || _maxLines > 0;
        PixelGrid grid = pass.Grid;
        var parameters = new TextLayoutParams
        {
            Direction = _direction,
            RightToLeft = pass.RightToLeft,
            DefaultFont = _styles[0].Font,
            DefaultSize = _styles[0].Size,
            DefaultStyle = 0,
            DefaultFeatures = _styles[0].Features,
            DefaultLetterSpacing = _styles[0].LetterSpacing,
            SpacingTrim = _inherited.SpacingTrim,
            Language = _resolvedLanguage,
            Lines = new LineOptions
            {
                // With the float error a grid value carries allowed for: a text measured unbounded and given the width it
                // was rounded up to fits it again.
                MaxWidth = widthMatters ? constraints.MaxWidth + grid.Slack(constraints.MaxWidth) : float.PositiveInfinity,
                Wrapping = _wrapping,
                Breaker = _wrapping != TextWrapping.NoWrap ? _behavior?.Breaker ?? WrappingBreaker : _behavior?.Breaker ?? _effects?.Breaker,
                MaxLines = _maxLines,
                Ellipsis = _maxLines > 0,
                LineHeight = _resolvedLineHeight,
                TopEdge = _inherited.TopEdge,
                BottomEdge = _inherited.BottomEdge,
                TabWidth = float.NaN,
                Justifier = _justifier,
                Scale = grid.Scale,
            },
        };
        _letterMiddle = ParagraphLayout.MiddleAboveBaseline(pass.TextSystem, _styles[0].Font, _styles[0].Size);
        if (layout.Layout(pass.TextSystem, parameters))
        {
            InvalidateTextPaint();
            _effects?.LaidOut();
        }
        Size size = constraints.Constrain(grid.RoundUp(new Size(layout.Width, layout.Height)));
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

        // From scratch when the fonts are resolved anew; otherwise only what changed since: the new spans' styles,
        // the style spans from the first changed span on, and the paragraphs the window of text edits reaches.
        _layout ??= new TextLayout(_source);
        if (!_fontResolved)
        {
            ResolveFonts(textSystem);
            _fontResolved = true;
            FillSource();
            _sourceSpans = 0;
            UpdateStyles(0);
            _layout.InvalidateAll();
        }
        else if (_contentDirty)
        {
            if (_resolveFrom != int.MaxValue)
                ResolveSpanStyles(textSystem, _resolveFrom);
            if (_stylesFrom != int.MaxValue)
                UpdateStyles(_stylesFrom);
            if (_hasWindow)
            {
                ParagraphEdit edit = ApplyEdits();
                _layout.EditParagraphs(edit.First, edit.Removed, edit.Inserted, edit.LocalStart);
            }
        }

        _contentDirty = false;
        _resolveFrom = int.MaxValue;
        _stylesFrom = int.MaxValue;
        return _layout;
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
            text.TakeOpticalSizing(_font.OpticalSizing);
            text.AddVariations(_font.Variations);
        }

        text.Collect(this, theme, _textStyle);

        // The system's text scale (SystemAppearance.TextScale) applies to every size and absolute line height.
        float textScale = Host?.TextScale ?? 1;
        _resolvedSize = (text.Size > 0 ? text.Size : DefaultFontSize) * textScale;
        _resolvedLineHeight = text.LineHeight * textScale;
        _resolvedLanguage = TextLanguage.Resolver?.Invoke(this);
        _inherited = text;
        _textScale = textScale;
        _baseFont = _hasFont
            ? textSystem.ResolveFont(_font with { Variations = text.Variations })
            : FontFallback.Resolve(textSystem, text.Family, text.Weight, text.Italic, text.Variations, text.OpticalSizing);
        _styles[0] = ResolvedRunStyle.Create(textSystem, _baseFont, _resolvedSize, text.Features, text.LetterSpacing * _resolvedSize, default);
        for (int i = 0; i < _spanCount; i++)
            ResolveSpanStyle(textSystem, _spanList![i]);
    }

    /// <summary>Resolves the styles of the spans that need it, from span <paramref name="from"/> on, with what the node resolved last.</summary>
    private void ResolveSpanStyles(ITextSystem textSystem, int from)
    {
        for (int i = from; i < _spanCount; i++)
        {
            TextSpan span = _spanList![i];
            if (span.NeedsStyle)
                ResolveSpanStyle(textSystem, span);
        }
    }

    private void ResolveSpanStyle(ITextSystem textSystem, TextSpan span)
    {
        ref readonly TextInheritance text = ref _inherited;
        float size = span.TextSize > 0 ? span.TextSize * _textScale : _resolvedSize;
        FontId font = _baseFont;
        if (span.AffectsFont)
        {
            int weight = span.Weight > 0 ? span.Weight : (_hasFont ? _font.Weight : text.Weight);
            bool italic = span.IsItalic ?? (_hasFont ? _font.Italic : text.Italic);
            FontVariations? variations = text.Variations is null ? span.Variations : text.Variations.With(span.Variations);
            font = _hasFont && span.Family is null
                ? textSystem.ResolveFont(new FontDescriptor(_font.Family, weight, italic, variations, text.OpticalSizing))
                : FontFallback.Resolve(textSystem, span.Family ?? (_hasFont ? null : text.Family), weight, italic, variations, text.OpticalSizing);
        }

        FontFeatures? features = text.Features is null ? span.Features : text.Features.With(span.Features);
        float spacing = float.IsNaN(span.SpanLetterSpacing) ? text.LetterSpacing : span.SpanLetterSpacing;
        _styles[span.StyleId] = ResolvedRunStyle.Create(textSystem, font, size, features, spacing * size, span);
        span.NeedsStyle = false;
    }

    /// <summary>Places the link nodes over their text and lets a behaviour place its layers.</summary>
    private void ArrangeChildren(LayoutPass pass, in Edges padding, Size content)
    {
        TextLayout layout = _layout!;
        ReadOnlySpan<Node> children = Children;
        if (children.IsEmpty)
            return;
        Span<Rect> rects = stackalloc Rect[16];
        for (int c = 0; c < children.Length; c++)
        {
            if (children[c] is not HyperlinkNode link)
                continue;
            int at = _spanStarts[link.HyperlinkSpan.Index];
            int n = layout.GetRangeRects(at, at + link.HyperlinkSpan.Length, rects);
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

        if (_objectCount > 0)
            InlineObjects.Instance!.Arrange(this, pass, padding);
        _behavior?.Arrange(pass, padding, content);
    }

    // ---- Selection ----

    /// <inheritdoc/>
    protected override void OnMount()
    {
        if (_behavior is { } behavior)
            behavior.OnMount();
        else
            TextMembership.Installed?.Mounted(this); // Text inside a selection that is already there takes its part of it.
        _effects?.Mounted();
    }

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        _behavior?.OnUnmount();
        _effects?.Unmounted();
    }
}

/// <summary>A style index's font, size, metrics and paint, resolved at layout.</summary>
internal struct ResolvedRunStyle
{
    public FontId Font;
    public float Size;

    /// <summary>The feature settings the run is shaped with, or null.</summary>
    public FontFeatures? Features;

    /// <summary>The letter spacing, in logical pixels.</summary>
    public float LetterSpacing;
    public float UnderlineOffset;
    public float UnderlineThickness;
    public float StrikethroughOffset;
    public float StrikethroughThickness;

    /// <summary>The font's ascent and descent at the size: the box a span's background fills.</summary>
    public float Ascent;
    public float Descent;
    public bool IsLink;

    /// <summary>Resolves a style; a span's colour and decorations are read from the span when painting.</summary>
    public static ResolvedRunStyle Create(ITextSystem textSystem, FontId font, float size, FontFeatures? features, float letterSpacing, TextSpan? span)
    {
        var style = new ResolvedRunStyle { Font = font, Size = size, Features = features, LetterSpacing = letterSpacing };
        if (span is null)
            return style;
        style.IsLink = span is HyperlinkSpan;
        FontMetrics metrics = textSystem.GetFontMetrics(font, size);
        style.Ascent = metrics.Ascent;
        style.Descent = metrics.Descent;
        style.UnderlineOffset = metrics.UnderlineOffset;
        style.UnderlineThickness = metrics.UnderlineThickness;
        style.StrikethroughOffset = metrics.StrikethroughOffset;
        style.StrikethroughThickness = metrics.StrikethroughThickness;
        return style;
    }
}
