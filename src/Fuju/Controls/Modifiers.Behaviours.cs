using Fuju.Input;
using Fuju.Styling;

namespace Fuju;

public static partial class Modifiers
{
    // ---- Composition: how a control's parts follow it ----

    /// <summary>
    /// Makes the node's state styles (hover, pressed, focused, focus-visible) follow the interaction state of another
    /// node instead of its own: a part of a control, such as a checkbox's box, shows the control's hover while the
    /// pointer is over the control's label. Disabled still comes from the node and its ancestors.
    /// </summary>
    /// <param name="node">The part.</param>
    /// <param name="source">The node whose state it shows, usually the control it is inside.</param>
    /// <remarks>
    /// The part repaints whenever the source's state changes. Call it once per part; the link lasts as long as the
    /// nodes do.
    /// </remarks>
    public static T InteractionStateFrom<T>(this T node, Node source)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source == node)
            throw new ArgumentException("A node cannot follow its own state.", nameof(source));
        Interaction interaction = node.Interaction;
        if (interaction.StateSource is not null)
            throw new InvalidOperationException("The node already follows another node's state.");
        interaction.StateSource = source;
        source.Interaction.AddFollower(node);
        node.StyleData.Touch();
        return node;
    }

    /// <summary>
    /// Applies the shared style a tracked function picks, replacing the one it picked before as a whole (its
    /// properties, state layers and transitions): how a control's look follows its value, such as
    /// <c>.Style(() =&gt; IsChecked ? CheckedStyle : UncheckedStyle)</c>.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="style">Picks the style; it is read again when the state it read changes. <see langword="null"/> applies none.</param>
    /// <remarks>
    /// <para>
    /// The picked style lies under the node's own properties and state styles, which win where both set something.
    /// Properties that change with the swap animate if either style declares a transition for them, so a checkbox's
    /// fill fades as WinUI's does.
    /// </para>
    /// <para>
    /// Such a style may set everything a shared style sets, so that a control family keeps its whole look in its
    /// styles: paint properties, state layers and transitions, and also padding, text properties (font, size, weight,
    /// slant, line height, text style) and the cursor. Padding, text and the cursor lie under the node's own as paint
    /// does: padding set with <c>.Padding(...)</c> or by a fixed <c>.Style(style)</c>, and a cursor set with
    /// <c>.Cursor(...)</c>, win over the picked style's. They change at once when the pick changes (padding and text
    /// lay the node out again); only paint properties animate.
    /// </para>
    /// </remarks>
    public static T Style<T>(this T node, Func<Style?> style)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(style);
        Binding<Style?>.Start(node, style, static (n, s) => SetVariant((Node)n, s));
        return node;
    }

    private static void SetVariant(Node node, Style? style)
    {
        if (style is not null)
        {
            style.Freeze();
            if (style.HasLayers)
                _ = node.Interaction; // Interaction states are tracked only on nodes that have interaction data.
        }

        NodeStyle data = node.StyleData;
        Style? before = data.Variant;
        if (ReferenceEquals(before, style))
            return;
        data.SetVariant(style);
        if (style?.PaddingValue is not null || before?.PaddingValue is not null)
            node.SetVariantPadding(style?.PaddingValue);
        if (style?.CursorValue is not null || before?.CursorValue is not null)
            InputModifiers.SetVariantCursor(node, style?.CursorValue);
        if (((style?.Set ?? 0) & StyleProperties.Text) != 0 || ((before?.Set ?? 0) & StyleProperties.Text) != 0)
            node.InvalidateInheritedText();
    }

    // ---- Focus ----

    /// <summary>
    /// Keeps a focusable node out of <c>Tab</c> order (<see langword="false"/>), or puts it back: it still takes focus
    /// from a press, from <see cref="Node.Focus()"/> or from its control's arrow keys, and once it has focus, <c>Tab</c>
    /// moves on from it as from any stop. A radio group makes only its selected button a stop this way.
    /// </summary>
    [Modifier]
    public static T TabStop<T>(this T node, bool isTabStop)
        where T : Node
    {
        NodeInput input = NodeInput.Of(node);
        input.SkipsTab = !isTabStop;
        input.TabStopSet = true;
        return node;
    }

    // ---- Dragging ----

    /// <summary>
    /// Calls a handler while the node is dragged: pressed with the primary button and moved while held. The node
    /// receives every move until the release, wherever the pointer goes, then <see cref="DragPhase.Ended"/>, or
    /// <see cref="DragPhase.Cancelled"/> if the press is cancelled or the node leaves the tree. Ignored while the node
    /// or an ancestor is disabled.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="onDrag">Receives every step; the argument is reused between calls.</param>
    /// <param name="threshold">
    /// How far, in logical pixels, the pointer must move from where it was pressed before the drag starts. Zero (the
    /// default) starts it at the press, as a slider does. With a threshold, a press released before it is crossed is
    /// an ordinary click, and a press that became a drag clicks nothing when released, as a toggle switch's knob does.
    /// </param>
    /// <remarks>
    /// The innermost node that is dragged or tracks the pointer (a scroll bar) takes the press. A finger's drag that it
    /// does not take (one across its axis) goes to the first around it that does, a drag or a scroll view, asked from
    /// the inside out: a drag around takes the press from it. Hover, pressed and focus behave as for any press. A node follows the pointer with one behaviour: the one applied last of this,
    /// <c>.Repeating(...)</c> and <c>.DragSource(...)</c> replaces the others.
    /// </remarks>
    /// <param name="systemMultiple">
    /// When positive, the threshold is the system's drag threshold (<see cref="Platform.IPlatformDragDrop.DragThreshold"/>)
    /// times this, read when the press starts, where the system has one; <paramref name="threshold"/> elsewhere. WinUI's
    /// tab drags start at twice the system's.
    /// </param>
    /// <param name="axis">
    /// The direction the drag moves things in, for one that shares the pointer with a scroll view (a flip view's items,
    /// a list item's swipe): the drag starts once the pointer has moved past the threshold (a finger, at least as far as
    /// a scroll view needs to start panning) more along this axis than across it. A finger's drag across the axis pans
    /// the scroll view around the node, and one along it pans a scroll view below the node that can move that way, as
    /// WinUI's rails do. A pointer that began across the axis and that nothing took still drags once it has gone 8
    /// logical pixels along it; released before, it is a click. <see langword="null"/>, the default, for a drag in any
    /// direction that a finger takes from every scroll view around. With an axis and no threshold, a mouse or a pen still
    /// drags from the press (a slider's track), while a finger waits to see its direction, and one that lifts where it
    /// landed makes a drag that starts and ends there, as a click would.
    /// </param>
    /// <param name="pointers">
    /// The kinds of pointer that drag; a press from another kind is not followed and clicks as usual, and a finger that
    /// does not drag leaves the scroll views around to pan. WinUI's flip views and swipes move with a finger or a pen,
    /// not the mouse. <see cref="DragPointers.HeldTouch"/> takes a finger only once it has been held still, as WinUI's
    /// tabs and list items are lifted.
    /// </param>
    /// <param name="direction">
    /// With an axis, which way along it the drag starts (<see cref="DragDirection.Forward"/>: right or down); a pointer
    /// that moves the other way starts no drag, and a finger's then goes to the scroll views around, as one across the
    /// axis does. A pull to refresh above a list takes only a pull down, and leaves a push up past the list's end to the scroll
    /// views around. Once started, the drag follows the pointer either way.
    /// </param>
    public static T Draggable<T>(this T node, Action<DragEventArgs> onDrag, float threshold = 0, float systemMultiple = 0,
        Orientation? axis = null, DragPointers pointers = DragPointers.All, DragDirection direction = DragDirection.Both)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(onDrag);
        ArgumentOutOfRangeException.ThrowIfNegative(threshold);
        if (direction != DragDirection.Both && axis is null)
            throw new ArgumentException("A drag's direction is along its axis: give an axis.", nameof(direction));
        node.Interaction.Tracker = new DragBehaviour(node, onDrag, threshold, axis, pointers, direction) { SystemMultiple = systemMultiple };
        return node;
    }
}
