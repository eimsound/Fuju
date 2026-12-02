using Fuju.Platform;

namespace Fuju.Typography;

/// <summary>
/// What a modifier adds to a <see cref="TextNode"/> beyond showing text (selection, for now). The node calls it only
/// through this abstract type, so an application that never makes text selectable carries none of the code.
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

    /// <summary>The text changed.</summary>
    public virtual void OnTextChanged()
    {
    }

    /// <summary>The node was laid out; place layers over its content.</summary>
    public virtual void Arrange(LayoutPass pass, in Edges padding, Size content)
    {
    }

    public virtual void PointerPressed(in PointerEvent pointerEvent)
    {
    }

    public virtual void PointerMoved(Point position)
    {
    }

    public virtual void PointerReleased(Point position)
    {
    }

    public virtual void PointerCancelled()
    {
    }

    public virtual void OnUnmount()
    {
    }
}
