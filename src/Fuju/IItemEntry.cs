namespace Fuju;

/// <summary>
/// A description of one item of a control (a menu entry, a navigation item, a tab, a column) that lets the application
/// change the node the control makes for it, with <c>.ItemContainer(...)</c>.
/// </summary>
/// <remarks>
/// <para>
/// The item's container is the node that is the item to the user: the one with its role, focus and click. The control
/// passes it to <see cref="Modifiers.ApplyItemContainer"/> once for each it creates (an item shown in two places, or made
/// again when a menu reopens, has several), after its own modifiers, in the scope the container belongs to.
/// </para>
/// <para>
/// A control over a source, a key and a template offers the same under the same name with the item first:
/// <c>.ItemContainer((item, container) =&gt; ...)</c>, an <c>Action&lt;T, Node&gt;</c>.
/// </para>
/// </remarks>
public interface IItemEntry
{
    /// <summary>Changes a container made for the item, or <see langword="null"/>. Set with <c>.ItemContainer(...)</c>.</summary>
    Action<Node>? ConfigureContainer { get; set; }
}

public static partial class Modifiers
{
    /// <summary>
    /// Changes the node a control makes for this item, with any modifier:
    /// <c>.ItemContainer(c =&gt; c.TestId("inbox").ToolTip("Unread mail"))</c>. Called again, it adds to what was said
    /// before.
    /// </summary>
    /// <remarks>
    /// The function runs once for each container the control creates and is not tracked; give a modifier a function of its
    /// own for what follows state. It runs after the control's own modifiers, so a value it sets replaces the control's:
    /// leave the click and the selection to the control.
    /// </remarks>
    /// <param name="entry">The item.</param>
    /// <param name="configure">Changes the container.</param>
    public static T ItemContainer<T>(this T entry, Action<Node> configure)
        where T : class, IItemEntry
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(configure);
        entry.ConfigureContainer += configure;
        return entry;
    }

    /// <summary>For a control: applies what the application said with <c>.ItemContainer(...)</c> to a container it made for the item.</summary>
    /// <param name="entry">The item.</param>
    /// <param name="container">The container, with everything the control itself sets on it.</param>
    public static void ApplyItemContainer(this IItemEntry entry, Node container)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(container);
        if (entry.ConfigureContainer is not { } configure)
            return;
        Computation? previous = Computation.Current;
        Computation.Current = null;
        try
        {
            configure(container);
        }
        finally
        {
            Computation.Current = previous;
        }
    }
}
