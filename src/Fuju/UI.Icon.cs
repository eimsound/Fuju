namespace Fuju;

public static partial class UI
{
    /// <summary>
    /// A vector icon, 16 by 16 logical pixels unless sized otherwise, in the inherited foreground colour unless
    /// <c>.Color(...)</c> sets one: <c>Icon(Glyphs.Checkmark)</c>. See <see cref="IconNode"/>.
    /// </summary>
    /// <param name="path">The path, scaled to fit the icon by its <see cref="VectorPath.ViewBox"/>.</param>
    public static IconNode Icon(VectorPath path) => new() { IconPath = path };

    /// <summary>A vector icon whose path follows a tracked function, such as a chevron that turns with an expander.</summary>
    /// <param name="path">The tracked path.</param>
    public static IconNode Icon(Func<VectorPath> path)
    {
        var node = new IconNode();
        Binding<VectorPath>.Start(node, path, static (n, v) => ((IconNode)n).IconPath = v);
        return node;
    }

    /// <summary>
    /// The icon an application gave a control: a path as <see cref="Icon(VectorPath)"/> draws it, an image, or content
    /// centred in the icon's square. 16 by 16 logical pixels unless sized, in the inherited foreground colour; an image
    /// keeps its own.
    /// </summary>
    /// <param name="icon">The icon. Each call creates a new node.</param>
    public static Node Icon(IconSlot icon)
    {
        ArgumentNullException.ThrowIfNull(icon);
        return icon.ToNode();
    }
}
