namespace Fuju;

// Modifiers that composite a node through an offscreen layer. Layers cost an offscreen pass each; they are
// meant for a few surfaces (a fading panel, an acrylic flyout), not for every node. Opacity, which also
// composites through a layer, is a style property: see Modifiers.Style.cs.
public static partial class Modifiers
{
    /// <summary>
    /// Blurs what is drawn behind the node, inside its bounds and corner radii, under its own background
    /// and content: a frosted (acrylic) surface, as CSS <c>backdrop-filter: blur()</c>. The radius is the
    /// blur's standard deviation in logical pixels; zero turns it off. Give the node a translucent background
    /// to tint the blur.
    /// </summary>
    [Modifier]
    public static T BackdropBlur<T>(this T node, float radius)
        where T : Node
    {
        node.BackdropBlurRadius = radius;
        return node;
    }
}
