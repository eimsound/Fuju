namespace Fuju;

/// <summary>
/// Chained modifiers: each changes the node it is called on and returns it.
/// </summary>
/// <remarks>
/// <para>
/// A modifier whose value can change comes in three forms, chosen by the type of its last argument: a fixed
/// value, a tracked function (<see cref="Func{TResult}"/>) or a <see cref="Signal{T}"/>. A function is
/// evaluated once immediately and again whenever state it read changes, and a signal is read the same way;
/// either belongs to the scope it was created in (the component, <c>Show</c> branch or <c>For</c> item being
/// built) and stops with it.
/// </para>
/// <para>
/// Only the fixed-value form is written here, marked <see cref="ModifierAttribute"/>; the source generator
/// adds the other two from it. Behaviours and modifiers with nothing that can change are written by hand.
/// </para>
/// <para>
/// The visual modifiers (decoration, colours, text, state styles, transitions, themes) are in
/// <c>Modifiers.Style.cs</c>.
/// </para>
/// </remarks>
public static partial class Modifiers
{
    // ---- Presence ----

    /// <summary>
    /// Shows or hides the node. A hidden node keeps its state but takes no space and is neither painted
    /// nor hit. To create and destroy a subtree instead, use <c>UI.Show</c>.
    /// </summary>
    [Modifier]
    public static T Visible<T>(this T node, bool visible)
        where T : Node
    {
        node.IsVisible = visible;
        return node;
    }

    /// <summary>Enables or disables input for the node and everything inside it.</summary>
    [Modifier]
    public static T Enabled<T>(this T node, bool enabled)
        where T : Node
    {
        node.IsEnabled = enabled;
        return node;
    }

    // ---- Behaviour ----

    /// <summary>
    /// Calls an action when the node is clicked: pressed with the primary button and released over it,
    /// or, while it has focus, <c>Enter</c> pressed or <c>Space</c> pressed and released. The node becomes
    /// focusable and shows its <c>Pressed</c> style while such a key is held. Ignored while the node or an
    /// ancestor is disabled.
    /// </summary>
    public static T Clickable<T>(this T node, Action onClick)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(onClick);
        node.Interaction.Click = onClick;
        return node;
    }

    /// <summary>
    /// Whether <c>Enter</c> clicks the node while it has focus; <c>Space</c> always does. A clickable node takes both; a
    /// checkbox, radio button or toggle switch made with <c>.Checkable</c> or <c>.Selectable</c> takes only <c>Space</c>,
    /// as WinUI's do, unless this turns <c>Enter</c> back on (a toggle button).
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="clicks">Whether <c>Enter</c> clicks it.</param>
    public static T ClicksOnEnter<T>(this T node, bool clicks = true)
        where T : Node
    {
        node.Interaction.EnterClicks = clicks;
        return node;
    }
}
