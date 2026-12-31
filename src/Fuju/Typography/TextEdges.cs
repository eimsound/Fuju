namespace Fuju.Typography;

/// <summary>
/// Where the box of a text starts above its first line (<c>.TextEdges(...)</c>, <see cref="TextLayoutOptions.TopEdge"/>),
/// as CSS's <c>text-box-trim</c> and <c>text-box-edge</c>, or WinUI's <c>TextLineBounds</c>, say it.
/// </summary>
public enum TextTopEdge : byte
{
    /// <summary>At the line's top: the font's ascent and the line height's share above it are inside the box. The default.</summary>
    Line,

    /// <summary>At the font's ascent: what a set line height adds above the first line is left out.</summary>
    Text,

    /// <summary>At the top of the capital letters.</summary>
    CapHeight,

    /// <summary>At the top of the lowercase letters without ascenders.</summary>
    XHeight,
}

/// <summary>Where the box of a text ends below its last line (<c>.TextEdges(...)</c>, <see cref="TextLayoutOptions.BottomEdge"/>).</summary>
public enum TextBottomEdge : byte
{
    /// <summary>At the line's bottom: the font's descent and the line height's share below it are inside the box. The default.</summary>
    Line,

    /// <summary>At the font's descent: what a set line height adds below the last line is left out.</summary>
    Text,

    /// <summary>At the baseline.</summary>
    Baseline,
}
