namespace Fuju;

public abstract partial class Node
{
    /// <summary>
    /// The node whose interaction state this node follows (<c>.InteractionStateFrom(...)</c>) changed state: hover,
    /// press or focus. Repaints by default; a part whose layout depends on the state (a toggle switch's track, which
    /// sizes its knob) also lays itself out again here, before the frame's layout.
    /// </summary>
    protected internal virtual void OnStateSourceChanged() => InvalidateOwnPaint();

    /// <summary>
    /// Has <paramref name="follower"/> hear about this node's interaction state (hover, press, focus, drag-over): its
    /// <see cref="OnStateSourceChanged"/> runs whenever the state changes, as for a part that follows this node with
    /// <c>.InteractionStateFrom(...)</c>, without taking the state as its own. For a control that draws something for
    /// several of its parts.
    /// </summary>
    /// <param name="follower">The node to tell.</param>
    public void AddInteractionFollower(Node follower)
    {
        ArgumentNullException.ThrowIfNull(follower);
        Interaction.AddFollower(follower);
    }

    /// <summary>
    /// The behaviour that makes the node a control for assistive technology: the one <c>.Checkable</c>, <c>.Selectable</c>,
    /// <c>.Adjustable</c> and the others attach, or a control's own. It describes the node after the node describes
    /// itself and acts for it when the node's own handling leaves a request; setting it replaces the one before. What a
    /// tooltip, a flyout or a menu adds is not kept here: see <see cref="AddSemanticBehaviour"/>.
    /// </summary>
    public Accessibility.ISemanticBehaviour? SemanticBehaviour
    {
        get => InteractionState?.Semantics as Accessibility.ISemanticBehaviour;
        set
        {
            Interaction.Semantics = value;
            OnSemanticsDataChanged();
        }
    }

    /// <summary>
    /// Adds a behaviour that contributes to the node's semantics beside <see cref="SemanticBehaviour"/>, as a tooltip, a
    /// flyout, a menu and a context menu do: each describes the node after <see cref="SemanticBehaviour"/>, in the order
    /// added, so the last to set a value wins it, and each is asked for an action after it, the first to handle one
    /// ending the search. Such a behaviour adds states, relations and actions; it does not set the role, which stays the
    /// node's or its control's.
    /// </summary>
    /// <param name="behaviour">The behaviour to add.</param>
    public void AddSemanticBehaviour(Accessibility.ISemanticBehaviour behaviour)
    {
        ArgumentNullException.ThrowIfNull(behaviour);
        (Interaction.AttachedSemantics ??= []).Add(behaviour);
        OnSemanticsDataChanged();
    }

    /// <summary>
    /// The node's interaction state now: hover, press (by the pointer or by <c>Space</c> or <c>Enter</c> held), keyboard
    /// focus and drag-over, as its state styles see it. For a node that draws or lays out by its own or a part's state.
    /// </summary>
    /// <remarks>Reading it is not tracked; <see cref="OnStateSourceChanged"/> and <see cref="AddInteractionFollower"/> say when it changes.</remarks>
    public NodeInteraction GetInteraction() => InteractionState is { } i
        ? new NodeInteraction(i.IsHovered, i.IsPressed, i.IsKeyPressed, i.IsFocusVisible, i.IsDragOver)
        : default;

    /// <summary>
    /// Runs what a click on the node does (<c>.Clickable(...)</c>, or a behaviour's), as a click would: in the scope its
    /// handler was attached in. Nothing happens if the node has no click.
    /// </summary>
    /// <returns>Whether the node had a click to run.</returns>
    public bool InvokeClick()
    {
        if (InteractionState?.Click is not { } click)
            return false;
        Handlers.Invoke(this, click);
        return true;
    }

    /// <summary>Whether the node can take focus now: focusable, enabled, visible and in a window.</summary>
    public bool IsFocusable => Input.WindowInput.IsFocusable(this);

    /// <summary>Whether <c>Tab</c> stops at the node now: it can take focus and is not left out of <c>Tab</c> (<c>.TabStop(false)</c>).</summary>
    public bool IsTabStop => IsFocusable && InteractionState?.Input?.IsPassedByTab != true;
}

/// <summary>A node's interaction state at one moment: <see cref="Node.GetInteraction"/>.</summary>
/// <remarks>A plain struct rather than a record struct; see the note in Geometry.cs.</remarks>
public readonly struct NodeInteraction : IEquatable<NodeInteraction>
{
    /// <summary>Creates a state.</summary>
    public NodeInteraction(bool IsHovered, bool IsPressed, bool IsKeyPressed, bool IsFocusVisible, bool IsDragOver)
    {
        this.IsHovered = IsHovered;
        this.IsPressed = IsPressed;
        this.IsKeyPressed = IsKeyPressed;
        this.IsFocusVisible = IsFocusVisible;
        this.IsDragOver = IsDragOver;
    }

    /// <summary>Whether the pointer is over the node.</summary>
    public bool IsHovered { get; }

    /// <summary>Whether a pointer press on the node is held.</summary>
    public bool IsPressed { get; }

    /// <summary>Whether <c>Space</c> or <c>Enter</c> is held on the focused node.</summary>
    public bool IsKeyPressed { get; }

    /// <summary>Whether the node has keyboard focus that shows (focus that came from the keyboard).</summary>
    public bool IsFocusVisible { get; }

    /// <summary>Whether a drag the node accepts is over it.</summary>
    public bool IsDragOver { get; }

    /// <inheritdoc/>
    public bool Equals(NodeInteraction other) =>
        IsHovered == other.IsHovered && IsPressed == other.IsPressed && IsKeyPressed == other.IsKeyPressed &&
        IsFocusVisible == other.IsFocusVisible && IsDragOver == other.IsDragOver;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is NodeInteraction other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(IsHovered, IsPressed, IsKeyPressed, IsFocusVisible, IsDragOver);

    /// <summary>Whether two states are equal.</summary>
    public static bool operator ==(NodeInteraction left, NodeInteraction right) => left.Equals(right);

    /// <summary>Whether two states differ.</summary>
    public static bool operator !=(NodeInteraction left, NodeInteraction right) => !left.Equals(right);
}
