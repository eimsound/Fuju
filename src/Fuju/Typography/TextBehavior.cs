namespace Fuju.Typography;

/// <summary>
/// What a text node's part in a selection adds to it beyond showing text: its layers and its selected range. The node
/// calls it only through this abstract type, so an application that never selects text carries none of the code.
/// </summary>
internal abstract class TextBehavior
{
    /// <summary>The node it belongs to.</summary>
    public TextNode Owner { get; private set; } = null!;

    /// <summary>A child that draws the node's glyphs in its place, so that layers above them repaint alone; or null.</summary>
    public virtual Node? GlyphLayer => null;

    /// <summary>The breaker it needs for its own work (grapheme clusters, words), also used for wrapping.</summary>
    public virtual TextBreaker? Breaker => null;

    /// <summary>Called once, when the behaviour is installed.</summary>
    public virtual void Attach(TextNode owner) => Owner = owner;

    /// <summary>
    /// The text changed: <paramref name="removed"/> characters at <paramref name="start"/> gave way to
    /// <paramref name="inserted"/> new ones.
    /// </summary>
    public virtual void OnTextChanged(int start, int removed, int inserted)
    {
    }

    /// <summary>The node was laid out; place layers over its content.</summary>
    public virtual void Arrange(LayoutPass pass, in Edges padding, Size content)
    {
    }

    /// <summary>The node entered a window's tree.</summary>
    public virtual void OnMount()
    {
    }

    /// <summary>The node is leaving its window's tree; it is still in its parent.</summary>
    public virtual void OnUnmount()
    {
    }
}

/// <summary>
/// How text that has no behaviour learns that it is in a selection area: installed when the first area is created, so
/// that text in an application without one checks one static field when it mounts.
/// </summary>
internal abstract class TextMembership
{
    /// <summary>The membership of the selection areas, once one exists.</summary>
    public static TextMembership? Installed { get; set; }

    /// <summary>A text without a behaviour entered a tree: it takes its part of a selection around it, if there is one.</summary>
    public abstract void Mounted(TextNode text);

    /// <summary>The behaviour of a text inside a selection area, created if it has none; null for text in no area.</summary>
    public abstract TextBehavior? Join(TextNode text);
}
