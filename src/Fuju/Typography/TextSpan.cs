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
/// A span belongs to one text node. Changing its text lays the node out again; changing its colour or decorations
/// only repaints. The setters return the span, so they chain: <c>Span("the docs").Bold().Italic()</c>.
/// </remarks>
public class TextSpan
{
    private string _text;
    private int _weight;
    private sbyte _italic = -1;
    private float _size = float.NaN;
    private FontFamily? _family;
    private ColorValue _color;
    private bool _hasColor;
    private TextDecorations _decorations;

    /// <summary>Creates a span.</summary>
    /// <param name="text">Its text.</param>
    public TextSpan(string text) => _text = text ?? "";

    /// <summary>The text.</summary>
    public string Text
    {
        get => _text;
        set
        {
            value ??= "";
            if (string.Equals(value, _text, StringComparison.Ordinal))
                return;
            _text = value;
            Owner?.OnSpanTextChanged();
        }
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

    internal FontFamily? Family => _family;

    internal bool HasColor => _hasColor;

    internal ColorValue ColorValue => _color;

    internal bool AffectsFont => _weight > 0 || _italic >= 0 || _family is not null;

    /// <summary>Sets the weight on the usual 100 to 900 scale.</summary>
    public TextSpan FontWeight(int weight)
    {
        _weight = weight;
        Owner?.OnSpanFontChanged();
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
        Owner?.OnSpanFontChanged();
        return this;
    }

    /// <summary>Sets the font family.</summary>
    public TextSpan Font(FontFamily family)
    {
        _family = family;
        Owner?.OnSpanFontChanged();
        return this;
    }

    /// <summary>Sets the size, in logical pixels.</summary>
    public TextSpan FontSize(float size)
    {
        _size = size;
        Owner?.OnSpanFontChanged();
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
