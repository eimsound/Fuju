using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;

namespace Fuju;

/// <summary>
/// Drag and drop: drop targets, drag sources, and the <c>DragOver</c> state style. Each modifier changes the node it is
/// called on and returns it.
/// </summary>
/// <remarks>
/// <para>
/// <b>Drop targets.</b> Any of <see cref="DropTarget{T}"/>, <see cref="OnDragEnter{T}"/>, <see cref="OnDragOver{T}"/>,
/// <see cref="OnDragLeave{T}"/> and <c>OnDrop</c> makes a node a drop target. A drag over the window goes to the nearest
/// drop target at or above the deepest node under the pointer that accepts one of its formats and one of its effects,
/// skipping disabled nodes, as pointer input is routed; a target whose enter handler refuses the drag passes it on to
/// the next one above. The target shows its <see cref="DragOver{T}(T, Action{Style})"/> style while it has the drag.
/// The data's formats are visible from enter on; its contents are read in the drop handler (see
/// <see cref="DragData"/>).
/// </para>
/// <para>
/// <b>Drag sources.</b> <see cref="DragSource{T}"/> starts a system drag when a primary press on the node moves
/// beyond the system's drag threshold: the press ends without a click, the node is drawn under the pointer, and a
/// target in this or another application receives the data. A drop within the application reads the source's
/// objects directly, without serialising them.
/// </para>
/// <para>
/// Handlers run on the UI thread in the scope the node was built in. A platform without drag and drop ignores these
/// modifiers.
/// </para>
/// </remarks>
public static class DragDropModifiers
{
    /// <summary>
    /// Makes the node a drop target for drags offering one of <paramref name="formats"/> (any format when none is
    /// given), with the effects it can perform.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="effects">What a drop here can do; the drag's own effects narrow it further.</param>
    /// <param name="formats">The formats it accepts.</param>
    public static T DropTarget<T>(this T node, DragEffects effects, params DataFormat[] formats)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(formats);
        DragDropBehavior behavior = DragDropBehavior.Of(node);
        behavior.Effects = effects;
        behavior.Accepts = formats;
        if (behavior.IsDropTarget)
            behavior.RegisterFormats();
        else
            behavior.MakeDropTarget();
        return node;
    }

    /// <summary>
    /// Calls a handler when a compatible drag reaches the node as its drop target. The handler may set
    /// <see cref="DropEventArgs.Effect"/> to choose another effect, or to none to refuse the drag.
    /// </summary>
    public static T OnDragEnter<T>(this T node, Action<DropEventArgs> handler)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(handler);
        DragDropBehavior behavior = DragDropBehavior.Of(node);
        behavior.Enter += handler;
        behavior.MakeDropTarget();
        return node;
    }

    /// <summary>
    /// Calls a handler when the drag moves over the node while it is the drop target, or the modifier keys change. The
    /// handler may change <see cref="DropEventArgs.Effect"/>, to none where a drop is not possible.
    /// </summary>
    public static T OnDragOver<T>(this T node, Action<DropEventArgs> handler)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(handler);
        DragDropBehavior behavior = DragDropBehavior.Of(node);
        behavior.Over += handler;
        behavior.MakeDropTarget();
        return node;
    }

    /// <summary>Calls a handler when the drag stops being over the node without a drop: it moved away, left the window or was cancelled.</summary>
    public static T OnDragLeave<T>(this T node, Action handler)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(handler);
        DragDropBehavior behavior = DragDropBehavior.Of(node);
        behavior.Leave += handler;
        behavior.MakeDropTarget();
        return node;
    }

    /// <summary>Calls a handler when a drag is dropped on the node. The data can be read in it.</summary>
    public static T OnDrop<T>(this T node, Action<DropEventArgs> handler)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(handler);
        DragDropBehavior behavior = DragDropBehavior.Of(node);
        behavior.Drop = handler;
        behavior.DropAsync = null;
        behavior.MakeDropTarget();
        return node;
    }

    /// <summary>
    /// Starts an asynchronous handler when a drag is dropped on the node; its awaits resume on the UI thread in the
    /// node's scope. Reads of the data must start before the handler's first <c>await</c> completes; the data is
    /// released when the handler finishes. Failures go to <see cref="App.OnUnhandledException"/>.
    /// </summary>
    public static T OnDrop<T>(this T node, Func<DropEventArgs, Task> handler)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(handler);
        DragDropBehavior behavior = DragDropBehavior.Of(node);
        behavior.DropAsync = handler;
        behavior.Drop = null;
        behavior.MakeDropTarget();
        return node;
    }

    /// <summary>
    /// Makes the node a drag source: when a primary press on it moves beyond the system's drag threshold (on iOS, when
    /// the system's drag gesture lifts it: a long press of a finger, or a press that moves with a pointer),
    /// <paramref name="start"/> is called for what to drag (or <see langword="null"/> not to drag), and a system drag
    /// starts with the node drawn under the pointer.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="start">Returns what the drag offers; its providers are called lazily.</param>
    /// <param name="ended">Called once when the drag ends, with what the drop did; a move asks the source to remove what it dragged.</param>
    /// <remarks>
    /// The drag source follows the press as <c>.Draggable(...)</c> does, and a node follows the pointer with one such
    /// behaviour: the one applied last replaces the others on the same node. To move something within the
    /// application and also drag it out as a system drag, put the two on different nodes; the innermost one pressed
    /// takes the press. Ignored while the node or an ancestor is disabled.
    /// </remarks>
    public static T DragSource<T>(this T node, Func<DragContent?> start, Action<DragResult>? ended = null)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(start);
        DragDropBehavior behavior = DragDropBehavior.Of(node);
        behavior.Start = start;
        behavior.Ended = ended;
        if (node.Interaction.Tracker is IItemPress press)
            behavior.Press = press;
        node.Interaction.Tracker = behavior;
        return node;
    }

    /// <summary>
    /// Overrides paint properties while a compatible drag is over the node and the node is its drop target. Takes
    /// precedence over every other state but disabled.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="style">Lists the overrides: <c>s =&gt; s.Background(...)</c>.</param>
    public static T DragOver<T>(this T node, Action<Style> style)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(style);
        var layer = new Style();
        style(layer);
        return AddLayer(node, layer);
    }

    /// <summary>Overrides paint properties while a compatible drag is over the node, with a shared style.</summary>
    public static T DragOver<T>(this T node, Style style)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(style);
        return AddLayer(node, style);
    }

    private static T AddLayer<T>(T node, Style layer)
        where T : Node
    {
        layer.CheckPaintOnly();
        layer.Freeze();
        Interaction interaction = node.Interaction;
        interaction.DragOver = Modifiers.Combine(interaction.DragOver, layer);
        node.StyleData.Touch();
        return node;
    }
}
