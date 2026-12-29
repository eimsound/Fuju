namespace Fuju;

public static partial class UI
{
    /// <summary>A text that follows a tracked function, for a control's label or header: <c>Slot(() =&gt; Words.Title)</c>.</summary>
    /// <param name="text">The tracked text.</param>
    public static ContentSlot Slot(Func<string> text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text;
    }

    /// <summary>
    /// Any content, for a control's label, header or icon: <c>Slot(() =&gt; Row(Icon(Glyphs.Search), Text("Find")))</c>.
    /// </summary>
    /// <param name="content">Creates the content; called each time the control shows it, and not tracked.</param>
    public static ContentSlot Slot(Func<Node> content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return content;
    }

    /// <summary>Any content with a name, for content whose own text does not say what it is.</summary>
    /// <param name="content">Creates the content; called each time the control shows it, and not tracked.</param>
    /// <param name="name">What assistive technologies, type-ahead and the system's menus call it.</param>
    public static ContentSlot Slot(Func<Node> content, string name)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(name);
        return ContentSlot.Named(content, name, null);
    }

    /// <summary>Any content with a name that follows a tracked function.</summary>
    /// <param name="content">Creates the content; called each time the control shows it, and not tracked.</param>
    /// <param name="name">What assistive technologies, type-ahead and the system's menus call it; tracked.</param>
    public static ContentSlot Slot(Func<Node> content, Func<string> name)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(name);
        return ContentSlot.Named(content, null, name);
    }

    /// <summary>A vector icon whose path follows a tracked function, for a control's icon.</summary>
    /// <param name="path">The tracked path.</param>
    public static IconSlot Slot(Func<VectorPath> path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return path;
    }
}
