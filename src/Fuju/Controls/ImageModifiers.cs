using Fuju.Imaging;

namespace Fuju;

public static partial class Modifiers
{
    /// <summary>Sets the image an image node shows; <see langword="null"/> for none.</summary>
    [Modifier]
    public static ImageNode Source(this ImageNode node, ImageSource? source)
    {
        node.ImageSource = source;
        return node;
    }

    /// <summary>Sets how an image fills its node's content box (WinUI's <c>Stretch</c>); <see cref="Fuju.Stretch.Uniform"/> by default.</summary>
    [Modifier]
    public static ImageNode Stretch(this ImageNode node, Stretch stretch)
    {
        node.StretchMode = stretch;
        return node;
    }

    /// <summary>
    /// Sets where an image sits in its content box when it does not fill it (and which part shows when it overflows):
    /// horizontally start, centre or end, following the layout direction, and vertically top, centre or bottom.
    /// <see cref="Align.Stretch"/> centres. Centred on both axes by default.
    /// </summary>
    public static ImageNode ImageAlignment(this ImageNode node, Align horizontal, Align vertical)
    {
        node.HorizontalImageAlignment = horizontal;
        node.VerticalImageAlignment = vertical;
        return node;
    }

    /// <summary>
    /// Draws only the image's coverage, in the inherited foreground colour, so that a monochrome icon follows the
    /// theme and the states of the control around it.
    /// </summary>
    [Modifier]
    public static ImageNode Monochrome(this ImageNode node, bool monochrome)
    {
        node.IsMonochrome = monochrome;
        return node;
    }

    /// <summary>
    /// Draws only the image's coverage, in the inherited foreground colour, so that a monochrome icon follows the
    /// theme and the states of the control around it.
    /// </summary>
    public static ImageNode Monochrome(this ImageNode node) => node.Monochrome(true);

    /// <summary>
    /// Sets whether an animated image plays (on by default) or holds the frame it shows, such as one that plays under the
    /// pointer or after a click: <c>.Playing(() =&gt; Hovered)</c>. See <see cref="ImageNode.IsPlaying"/>.
    /// </summary>
    [Modifier]
    public static ImageNode Playing(this ImageNode node, bool playing)
    {
        node.IsPlaying = playing;
        return node;
    }

    /// <summary>
    /// Shows a subtree while the image loads, filling the content box: built in a scope of its own when loading starts
    /// and destroyed when the image shows or fails.
    /// </summary>
    /// <param name="node">The image node.</param>
    /// <param name="placeholder">Creates the subtree, or <see langword="null"/> for none.</param>
    public static ImageNode Placeholder(this ImageNode node, Func<Node>? placeholder)
    {
        node.PlaceholderFactory = placeholder;
        return node;
    }

    /// <summary>
    /// Shows a subtree when the image cannot be loaded, filling the content box, built from the failure; destroyed when
    /// another load starts.
    /// </summary>
    /// <param name="node">The image node.</param>
    /// <param name="error">Creates the subtree, or <see langword="null"/> for none.</param>
    public static ImageNode ErrorContent(this ImageNode node, Func<Exception, Node>? error)
    {
        node.ErrorFactory = error;
        return node;
    }
}
