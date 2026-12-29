using Fuju.Styling;
using Fuju.Theming;
using Fuju.Typography;

namespace Fuju;

/// <summary>Lines drawn with text: see <see cref="TextSpan.Underline"/> and <see cref="TextSpan.Strikethrough"/>.</summary>
[Flags]
public enum TextDecorations : byte
{
    /// <summary>None.</summary>
    None = 0,

    /// <summary>A line under the text, at the font's underline position.</summary>
    Underline = 1,

    /// <summary>A line through the text, at the font's strikethrough position.</summary>
    Strikethrough = 2,
}

/// <summary>
/// A stretch of a rich text paragraph with its own weight, slant, size, colour or decorations. Created with
/// <c>UI.Span</c> and passed to <c>UI.Text(params TextSpan[])</c>; what it does not set it takes from the text node.
/// </summary>
/// <remarks>
/// <para>
/// A span belongs to one text node. Changing its text lays the node out again, only as far as the change reaches;
/// changing its colour or decorations only repaints. The setters return the span, so they chain:
/// <c>Span("the docs").Bold().Italic()</c>.
/// </para>
/// <para>
/// <see cref="Append"/> adds to the text in a buffer of the span's own, which grows by doubling, so text that arrives
/// in pieces (a streamed answer) costs only the pieces; <see cref="Text"/> is made from the buffer when it is read.
/// </para>
/// </remarks>
public class TextSpan
{
    // The text is _text, or, once appended to, _chars up to _length, with _text a copy made when it is read.
    private string? _text;
    private char[]? _chars;
    private int _length;
    private bool _buffered;
    private int _weight;
    private sbyte _italic = -1;
    private float _size = float.NaN;
    private FontFamily? _family;
    private FontFeatures? _features;
    private FontVariations? _variations;
    private float _letterSpacing = float.NaN;
    private ColorValue _color;
    private bool _hasColor;
    private TextDecorations _decorations;
    private TextStroke _stroke;
    private bool _hasStroke;
    private ColorValue _background;
    private bool _hasBackground;
    private float _cornerRadius;
    private float _padding;
    private readonly bool _fixedText;

    /// <summary>Creates a span.</summary>
    /// <param name="text">Its text.</param>
    public TextSpan(string text)
    {
        _text = text ?? "";
        _length = _text.Length;
    }

    /// <summary>Creates a span whose text never changes (an inline object's single character).</summary>
    private protected TextSpan(string text, bool fixedText)
        : this(text)
    {
        _fixedText = fixedText;
    }

    /// <summary>The text.</summary>
    /// <remarks>
    /// Setting it compares the new text with the old: the node lays out again from the first character that differs,
    /// and a selection in the text before it, or after a common end, stays where it is. Setting a text that extends the
    /// old one is an append.
    /// </remarks>
    public string Text
    {
        get => _buffered ? _text ??= new string(_chars!, 0, _length) : _text!;
        set
        {
            value ??= "";
            ThrowIfFixed();
            ReadOnlySpan<char> old = Chars;
            int prefix = old.CommonPrefixLength(value);
            if (prefix == old.Length && prefix == value.Length)
                return;
            int suffix = CommonSuffixLength(old[prefix..], value.AsSpan(prefix));
            int removed = old.Length - prefix - suffix;
            _text = value;
            _length = value.Length;
            _buffered = false; // The buffer, if any, is kept for the next append.
            Owner?.OnSpanTextChanged(this, prefix, removed, value.Length - prefix - suffix);
        }
    }

    /// <summary>
    /// Appends to the text without building it whole: the characters are copied to the span's buffer, and the node
    /// lays out only what the new text can change. Returns the span.
    /// </summary>
    /// <param name="text">The text to add.</param>
    /// <example><c>answer.Append(token)</c> as each piece of a streamed answer arrives.</example>
    public TextSpan Append(ReadOnlySpan<char> text)
    {
        if (text.IsEmpty)
            return this;
        ThrowIfFixed();
        int at = _length;
        int length = at + text.Length;
        if (_chars is null || _chars.Length < length)
        {
            char[] chars = new char[Math.Max(length, Math.Max(16, (_chars?.Length ?? 0) * 2))];
            Chars.CopyTo(chars);
            _chars = chars;
        }
        else if (!_buffered)
        {
            _text.AsSpan().CopyTo(_chars);
        }

        text.CopyTo(_chars.AsSpan(at));
        _length = length;
        _buffered = true;
        _text = null;
        Owner?.OnSpanTextChanged(this, at, 0, text.Length);
        return this;
    }

    /// <summary>The text's characters, without making a string of them.</summary>
    internal ReadOnlySpan<char> Chars => _buffered ? new ReadOnlySpan<char>(_chars, 0, _length) : _text.AsSpan();

    /// <summary>The text's length.</summary>
    internal int Length => _length;

    /// <summary>The length of the longest common end of two texts.</summary>
    internal static int CommonSuffixLength(ReadOnlySpan<char> a, ReadOnlySpan<char> b)
    {
        int n = Math.Min(a.Length, b.Length);
        int i = 0;
        while (i < n && a[a.Length - 1 - i] == b[b.Length - 1 - i])
            i++;
        return i;
    }

    /// <summary>The span's own weight, or zero to take the node's.</summary>
    public int Weight => _weight;

    /// <summary>The span's own slant, or <see langword="null"/> to take the node's.</summary>
    public bool? IsItalic => _italic < 0 ? null : _italic == 1;

    /// <summary>The span's own size in logical pixels, or <see cref="float.NaN"/> to take the node's.</summary>
    public float TextSize => _size;

    /// <summary>The decorations drawn with the span.</summary>
    public TextDecorations Decorations => _decorations;

    /// <summary>The span's own stroke (see <see cref="Stroke"/>), or <see langword="null"/> to take the node's.</summary>
    public TextStroke? TextStroke => _hasStroke ? _stroke : null;

    /// <summary>The node the span belongs to, once it has been given to one.</summary>
    internal TextNode? Owner { get; set; }

    /// <summary>The span's place in its node's list.</summary>
    internal int Index { get; set; } = -1;

    /// <summary>The style index the node's layout knows the span by (1 and up), which stays while the span is in the node; 0 outside one.</summary>
    internal int StyleId { get; set; }

    /// <summary>Whether the node has to resolve the span's font again.</summary>
    internal bool NeedsStyle { get; set; }

    /// <summary>Set for the spans of an edit while the node checks and places them.</summary>
    internal bool Marked { get; set; }

    internal FontFamily? Family => _family;

    /// <summary>The span's own feature settings, joined to its text's, or <see langword="null"/>.</summary>
    public FontFeatures? Features => _features;

    /// <summary>The span's own axis settings, joined to its text's, or <see langword="null"/>.</summary>
    public FontVariations? Variations => _variations;

    /// <summary>The span's own letter spacing in ems, or <see cref="float.NaN"/> to take the node's.</summary>
    public float SpanLetterSpacing => _letterSpacing;

    internal bool HasColor => _hasColor;

    internal ColorValue ColorValue => _color;

    internal bool AffectsFont => _weight > 0 || _italic >= 0 || _family is not null || _variations is not null;

    /// <summary>
    /// Whether another span asks for the same font, size and padding, so that its text lays out as this one's would;
    /// never for an inline object, whose box is its node's.
    /// </summary>
    internal bool SameFont(TextSpan other) =>
        _weight == other._weight && _italic == other._italic && _size.Equals(other._size) && ReferenceEquals(_family, other._family) &&
        _padding.Equals(other._padding) && Typography.FontFeatures.Same(_features, other._features) && Typography.FontVariations.Same(_variations, other._variations) &&
        _letterSpacing.Equals(other._letterSpacing) && !_fixedText && !other._fixedText;

    /// <summary>Sets the weight on the usual 100 to 900 scale.</summary>
    public TextSpan FontWeight(int weight)
    {
        _weight = weight;
        Owner?.OnSpanFontChanged(this);
        return this;
    }

    /// <summary>Semibold, 600, the weight of Fluent's strong text styles.</summary>
    public TextSpan SemiBold() => FontWeight(600);

    /// <summary>Bold, 700.</summary>
    public TextSpan Bold() => FontWeight(700);

    /// <summary>Sets the slant.</summary>
    public TextSpan Italic(bool italic = true)
    {
        _italic = italic ? (sbyte)1 : (sbyte)0;
        Owner?.OnSpanFontChanged(this);
        return this;
    }

    /// <summary>Sets the font family.</summary>
    public TextSpan Font(FontFamily family)
    {
        _family = family;
        Owner?.OnSpanFontChanged(this);
        return this;
    }

    /// <summary>Sets the size, in logical pixels.</summary>
    public TextSpan FontSize(float size)
    {
        _size = size;
        Owner?.OnSpanFontChanged(this);
        return this;
    }

    /// <summary>
    /// Sets OpenType feature settings, joined per feature to those of the text: the span's setting of a feature wins
    /// (see <c>.FontFeatures(...)</c> on a node).
    /// </summary>
    public TextSpan FontFeatures(FontFeatures features)
    {
        ArgumentNullException.ThrowIfNull(features);
        _features = features.IsEmpty ? null : features;
        Owner?.OnSpanFontChanged(this);
        return this;
    }

    /// <summary>Sets variable font axis settings, joined per axis to those of the text: the span's setting of an axis wins.</summary>
    public TextSpan FontVariations(FontVariations variations)
    {
        ArgumentNullException.ThrowIfNull(variations);
        _variations = variations.IsEmpty ? null : variations;
        Owner?.OnSpanFontChanged(this);
        return this;
    }

    /// <summary>Sets the space added after each character, in ems (see <c>.LetterSpacing(...)</c> on a node).</summary>
    public TextSpan LetterSpacing(float em)
    {
        if (!float.IsFinite(em))
            throw new ArgumentOutOfRangeException(nameof(em));
        _letterSpacing = em;
        Owner?.OnSpanFontChanged(this);
        return this;
    }

    /// <summary>Sets the colour.</summary>
    public TextSpan Color(Color color) => SetColor(ColorValue.Of(color));

    /// <summary>Sets the colour to a theme token, resolved when painting.</summary>
    public TextSpan Color(ColorToken color) => SetColor(ColorValue.Of(color));

    /// <summary>Sets the colour from a tracked function: the node repaints when the function's value changes.</summary>
    public TextSpan Color(Func<Color> color)
    {
        Binding<Color>.Start(this, color, static (s, v) => ((TextSpan)s).SetColor(ColorValue.Of(v)));
        return this;
    }

    /// <summary>Underlines the span.</summary>
    public TextSpan Underline(bool underline = true) => SetDecoration(TextDecorations.Underline, underline);

    /// <summary>Strikes the span through.</summary>
    public TextSpan Strikethrough(bool strikethrough = true) => SetDecoration(TextDecorations.Strikethrough, strikethrough);

    /// <summary>
    /// Strokes the outline of the span's glyphs, over or under their fill, in place of the node's stroke: an outlined
    /// word, a halo. <c>default</c> draws no stroke in the span although the node has one. Changing it only repaints.
    /// </summary>
    /// <remarks>See <see cref="Typography.TextStroke"/>.</remarks>
    public TextSpan Stroke(TextStroke stroke)
    {
        if (_hasStroke && _stroke == stroke)
            return this;
        _stroke = stroke;
        _hasStroke = true;
        Owner?.OnSpanPaintChanged();
        return this;
    }

    private TextSpan SetDecoration(TextDecorations decoration, bool on)
    {
        TextDecorations value = on ? _decorations | decoration : _decorations & ~decoration;
        if (value != _decorations)
        {
            _decorations = value;
            Owner?.OnSpanPaintChanged();
        }

        return this;
    }

    private TextSpan SetColor(ColorValue value)
    {
        if (_hasColor && _color.Equals(value))
            return this;
        _color = value;
        _hasColor = true;
        Owner?.OnSpanPaintChanged();
        return this;
    }

    /// <summary>Fills the box of the span's text with a colour, under its glyphs: inline code, a highlighted word.</summary>
    /// <remarks>
    /// <para>
    /// The box is drawn on each line the span reaches, one rectangle per line and per piece that bidirectional text
    /// puts apart, each with the corner radius (<see cref="CornerRadius"/>) at all four corners. It runs across the
    /// span's characters on that line, with its <see cref="Padding"/> at the span's first and last characters only,
    /// not where a line breaks it; white space hanging at a line's end is left out, as decorations leave it. It reaches
    /// from the ascent to the descent of the span's own font at its size, kept within the line, so the boxes of two
    /// lines never overlap.
    /// </para>
    /// <para>
    /// It is drawn under every glyph of the text, links' included, and under the selection's highlight. A text effect
    /// (<see cref="TextNode.Reveal"/>) draws each box at the opacity the effect gives the first character of the span on
    /// that line, and does not move or scale it. Changing the colour only repaints.
    /// </para>
    /// </remarks>
    public TextSpan Background(Color color) => SetBackground(ColorValue.Of(color));

    /// <summary>Fills the box of the span's text with a theme token, resolved when painting, so that it follows the theme. See <see cref="Background(Color)"/>.</summary>
    /// <example><c>Span("ToString()").Font(mono).Background(FluentColors.InlineCodeBackground)</c></example>
    public TextSpan Background(ColorToken color) => SetBackground(ColorValue.Of(color));

    /// <summary>Fills the box of the span's text with a colour from a tracked function: the text repaints when its value changes. See <see cref="Background(Color)"/>.</summary>
    public TextSpan Background(Func<Color> color)
    {
        Binding<Color>.Start(this, color, static (s, v) => ((TextSpan)s).SetBackground(ColorValue.Of(v)));
        return this;
    }

    /// <summary>Sets the radius of the corners of the background's boxes, in logical pixels. Only repaints.</summary>
    public TextSpan CornerRadius(float radius)
    {
        radius = Math.Max(0, radius);
        if (radius.Equals(_cornerRadius))
            return this;
        _cornerRadius = radius;
        if (_hasBackground)
            Owner?.OnSpanBackgroundChanged();
        return this;
    }

    /// <summary>
    /// Sets the space before the span's first character and after its last, inside its background, in logical pixels.
    /// It takes part in layout as part of those characters' advances: line widths, wrapping, hit testing, the caret,
    /// selection and links' rectangles all count it. Changing it lays the text out again.
    /// </summary>
    /// <param name="horizontal">The space at each end; negative values count as zero.</param>
    /// <remarks>
    /// Padding is at the span's true ends: a span that wraps, or crosses a paragraph break, has none where it is
    /// broken. In bidirectional text it stays with the span's first and last characters, wherever they are placed. A
    /// tab at a span's end takes none, since its advance is its tab stop.
    /// </remarks>
    public TextSpan Padding(float horizontal)
    {
        horizontal = Math.Max(0, horizontal);
        if (horizontal.Equals(_padding))
            return this;
        _padding = horizontal;
        Owner?.OnSpanFontChanged(this);
        return this;
    }

    /// <summary>The padding at each end of the span, in logical pixels.</summary>
    public float HorizontalPadding => _padding;

    /// <summary>The radius of the background's corners, in logical pixels.</summary>
    public float BackgroundCornerRadius => _cornerRadius;

    internal bool HasBackground => _hasBackground;

    internal ColorValue BackgroundValue => _background;

    private TextSpan SetBackground(ColorValue value)
    {
        if (_hasBackground && _background.Equals(value))
            return this;
        SpanBackgrounds.Ensure(); // Text that never sets a background carries none of the code that draws them.
        bool had = _hasBackground;
        _background = value;
        _hasBackground = true;
        if (!had)
            Owner?.OnSpanBackgroundAdded();
        Owner?.OnSpanBackgroundChanged();
        return this;
    }

    private void ThrowIfFixed()
    {
        if (_fixedText)
            throw new InvalidOperationException("An inline object's text is its one object character and cannot change.");
    }
}

/// <summary>Where an inline object (<see cref="InlineObjectSpan"/>) is placed on its line, vertically.</summary>
public enum InlineAlignment : byte
{
    /// <summary>
    /// The node's bottom on the text's baseline, as an image in a sentence sits, or for a text node its first line's
    /// baseline on the text's. <see cref="InlineObjectSpan.BaselineOffset"/> raises it.
    /// </summary>
    Baseline,

    /// <summary>The node's middle at the middle of the font box (ascent to descent) of the span's font.</summary>
    Center,

    /// <summary>The node's top at the line's top.</summary>
    Top,

    /// <summary>The node's bottom at the line's bottom.</summary>
    Bottom,
}

/// <summary>
/// A node placed in the middle of a text: an image in a sentence, a formula, a small control. Created with
/// <c>UI.InlineObject</c>. In the text it is one character, U+FFFC (OBJECT REPLACEMENT CHARACTER).
/// </summary>
/// <remarks>
/// <para>
/// The node becomes a child of the text node while the span is in it. It is measured with the width the text is given
/// and no limit on its height, and takes part in line breaking as one unbreakable piece of its width, which a line may
/// break before and after (Unicode line breaking class CB). A line holding it grows to fit it, by its
/// <see cref="Alignment"/>. It moves when the text wraps again, and the text lays out again when the node's size changes
/// (an image that finishes loading). It is placed in visual order, mirrored with the text in right-to-left lines.
/// </para>
/// <para>
/// To selection it is one character: a caret stop before and after it, selected whole, its highlight its box on the
/// line (drawn over it, translucent); copied, it gives <see cref="AlternativeText"/>. A press on a node that takes
/// presses (a button) is that node's. A screen reader finds the node at its place among the text's children, and the
/// alternative text in place of the object in the text's value. Text effects do not reach it. On a line cut short by a
/// line limit, an object that does not fit is not shown.
/// </para>
/// </remarks>
public sealed class InlineObjectSpan : TextSpan
{
    private InlineAlignment _alignment;
    private float _baselineOffset;

    /// <summary>Creates an inline object.</summary>
    /// <param name="node">The node shown; it must have no parent.</param>
    /// <param name="alternativeText">What the object is copied as and what a screen reader reads in the text.</param>
    public InlineObjectSpan(Node node, string alternativeText = "")
        : base(ObjectText, fixedText: true)
    {
        ArgumentNullException.ThrowIfNull(node);
        ObjectNode = node;
        AlternativeText = alternativeText ?? "";
        InlineObjects.Ensure(); // Text without objects carries none of the code that places them.
    }

    /// <summary>The node shown.</summary>
    public Node ObjectNode { get; }

    /// <summary>What the object is copied as, and what a screen reader reads in the text's value.</summary>
    public string AlternativeText { get; }

    /// <summary>Where the node is placed on its line, vertically; <see cref="InlineAlignment.Baseline"/> by default.</summary>
    public InlineAlignment VerticalAlignment => _alignment;

    /// <summary>How far above where <see cref="InlineAlignment.Baseline"/> puts it the node is raised, in logical pixels.</summary>
    public float BaselineShift => _baselineOffset;

    /// <summary>The holder node the text places, created when the span first joins a text.</summary>
    internal InlineObjectNode? Holder { get; set; }

    /// <summary>The size the layout last took for the node, and the baseline it found in it.</summary>
    internal Size MeasuredSize { get; set; } = new(float.NaN, float.NaN);

    internal float MeasuredBaseline { get; set; }

    /// <summary>The text of every inline object: one U+FFFC.</summary>
    internal const string ObjectText = "\uFFFC";

    /// <summary>Sets where the node is placed on its line, vertically.</summary>
    public InlineObjectSpan Alignment(InlineAlignment alignment)
    {
        if (alignment == _alignment)
            return this;
        _alignment = alignment;
        Owner?.OnSpanFontChanged(this);
        return this;
    }

    /// <summary>
    /// Raises the node above where <see cref="InlineAlignment.Baseline"/> puts it, in logical pixels (negative lowers
    /// it): for a formula whose own baseline is not at its bottom. Other alignments ignore it.
    /// </summary>
    public InlineObjectSpan BaselineOffset(float offset)
    {
        if (offset.Equals(_baselineOffset))
            return this;
        _baselineOffset = offset;
        Owner?.OnSpanFontChanged(this);
        return this;
    }
}

/// <summary>
/// A span that is a hyperlink: Fluent's hyperlink colours in every state, underlined, the pointing-hand cursor,
/// a <c>Tab</c> stop, activated with a click, <c>Enter</c> or <c>Space</c>. Created with <c>UI.Hyperlink</c>.
/// </summary>
/// <remarks>
/// Underlined, as a WinUI <c>Hyperlink</c> is by default (its <c>UnderlineStyle</c>), except under the pointer and while
/// pressed outside high contrast: <c>Hyperlink_themeresources.xaml</c> sets <c>HyperlinkUnderlineVisible</c> False,
/// which <c>CHyperlink::UpdateUnderline</c> (<c>Hyperlink.cpp</c>) applies that way. Turn it off with <c>.Underline(false)</c>.
/// <c>.ItemContainer(...)</c> reaches the link's own node, for a tooltip with its address or a context menu that copies it.
/// </remarks>
/// <example>
/// <code>
/// Hyperlink("the guide", Open).ItemContainer(link =&gt; link.ToolTip(address).ContextMenu(MenuFlyoutItem("Copy link", Copy)))
/// </code>
/// </example>
public sealed class HyperlinkSpan : TextSpan, IItemEntry
{
    private readonly Scope? _ownerScope;
    private Scope? _nodeScope; // What the application gave the node, while there is one.

    /// <summary>Creates a link.</summary>
    /// <param name="text">Its text.</param>
    /// <param name="onClick">Called when it is activated.</param>
    public HyperlinkSpan(string text, Action onClick)
        : base(text)
    {
        ArgumentNullException.ThrowIfNull(onClick);
        OnClick = onClick;
        _ownerScope = Scope.Current;
        Underline();
    }

    /// <summary>What activating the link does.</summary>
    public Action OnClick { get; }

    /// <summary>The node that stands for the link in the tree, for focus, hover and clicks.</summary>
    internal HyperlinkNode? Node { get; private set; }

    /// <summary>
    /// What <c>.ItemContainer(...)</c> does to the link's node: the one that takes its focus, hover and clicks, over its
    /// text. Set it before the link goes into a text; it runs again if the link is put into another.
    /// </summary>
    public Action<Node>? ConfigureContainer { get; set; }

    /// <summary>Makes the node of a link that a text took in.</summary>
    internal void CreateNode(TextNode owner)
    {
        Node = new HyperlinkNode(owner, this);
        if (ConfigureContainer is null)
            return;
        // The link may go into the text long after it was made, in an event handler: what follows state in its node
        // lives as long as both the link's own scope and its place in the text.
        _nodeScope = new Scope(_ownerScope);
        Scope.Activation activation = _nodeScope.Enter();
        try
        {
            this.ApplyItemContainer(Node);
        }
        finally
        {
            Scope.Exit(activation);
        }
    }

    /// <summary>Lets the node go: the link left its text.</summary>
    internal void ReleaseNode()
    {
        Node = null;
        _nodeScope?.Dispose();
        _nodeScope = null;
    }
}
