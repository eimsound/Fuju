using Fuju.Styling;
using Fuju.Theming;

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
    private ColorValue _color;
    private bool _hasColor;
    private TextDecorations _decorations;

    /// <summary>Creates a span.</summary>
    /// <param name="text">Its text.</param>
    public TextSpan(string text)
    {
        _text = text ?? "";
        _length = _text.Length;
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

    internal bool HasColor => _hasColor;

    internal ColorValue ColorValue => _color;

    internal bool AffectsFont => _weight > 0 || _italic >= 0 || _family is not null;

    /// <summary>Whether another span asks for the same font and size, so that its text lays out as this one's would.</summary>
    internal bool SameFont(TextSpan other) =>
        _weight == other._weight && _italic == other._italic && _size.Equals(other._size) && ReferenceEquals(_family, other._family);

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
}

/// <summary>
/// A span that is a hyperlink: Fluent's hyperlink colours in every state, underlined, the pointing-hand cursor,
/// a <c>Tab</c> stop, activated with a click, <c>Enter</c> or <c>Space</c>. Created with <c>UI.Hyperlink</c>.
/// </summary>
/// <remarks>
/// Underlined, as a WinUI <c>Hyperlink</c> is by default (its <c>UnderlineStyle</c>), except under the pointer and while
/// pressed outside high contrast: <c>Hyperlink_themeresources.xaml</c> sets <c>HyperlinkUnderlineVisible</c> False,
/// which <c>CHyperlink::UpdateUnderline</c> (<c>Hyperlink.cpp</c>) applies that way. Turn it off with <c>.Underline(false)</c>.
/// </remarks>
public sealed class HyperlinkSpan : TextSpan
{
    /// <summary>Creates a link.</summary>
    /// <param name="text">Its text.</param>
    /// <param name="onClick">Called when it is activated.</param>
    public HyperlinkSpan(string text, Action onClick)
        : base(text)
    {
        ArgumentNullException.ThrowIfNull(onClick);
        OnClick = onClick;
        Underline();
    }

    /// <summary>What activating the link does.</summary>
    public Action OnClick { get; }

    /// <summary>The node that stands for the link in the tree, for focus, hover and clicks.</summary>
    internal HyperlinkNode? Node { get; set; }
}
