namespace Fuju;

public static partial class UI
{
    /// <summary>
    /// Shows a popup while a condition holds: content of its own beside an anchor (the enclosing node, by default),
    /// on a surface that may extend past the window. It opens when the condition becomes true and is torn down, with
    /// its state, when it becomes false; see <see cref="PopupNode"/> for focus, keyboard and dismissal.
    /// </summary>
    /// <example>
    /// <code>
    /// var options = Button("Options", () =&gt; Open = true);
    /// return Row(
    ///     options,
    ///     ShowPopup(() =&gt; Open, () =&gt; new OptionsMenu(), new PopupOptions { Anchor = options, Dismissed = () =&gt; Open = false }));
    /// </code>
    /// </example>
    /// <param name="when">The tracked condition.</param>
    /// <param name="content">Creates the popup's root node, each time it opens.</param>
    /// <param name="options">Placement and dismissal; below the anchor, start-aligned and light-dismissed by default.</param>
    public static PopupNode ShowPopup(Func<bool> when, Func<Node> content, PopupOptions? options = null) => new(when, content, options);

    /// <summary>
    /// Shows a desktop window while a condition holds: it opens when the condition becomes true and closes, with its
    /// tree, when it becomes false, when this node leaves the tree, or when the window that declares it closes. See
    /// <see cref="WindowNode"/>.
    /// </summary>
    /// <example>
    /// <code>
    /// ShowWindow(() =&gt; SettingsOpen, new Window("Settings", new Size(480, 360), () =&gt; new SettingsPage()),
    ///     closed: () =&gt; SettingsOpen = false)
    /// </code>
    /// </example>
    /// <param name="when">The tracked condition.</param>
    /// <param name="window">What to open; its content is built each time the window opens.</param>
    /// <param name="closed">Called after the user closed the window, so that the application updates the condition's state.</param>
    public static WindowNode ShowWindow(Func<bool> when, Window window, Action? closed = null) => new(when, window, closed);
}
