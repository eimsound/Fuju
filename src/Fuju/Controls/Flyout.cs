using Fuju.Animation;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju;

/// <summary>Which side of its target a flyout opens on; start and end follow the target's layout direction.</summary>
public enum FlyoutPlacement : byte
{
    /// <summary>Above the target, centred (WinUI's default, <c>FlyoutPlacementMode.Top</c>).</summary>
    Top,

    /// <summary>Below the target, centred.</summary>
    Bottom,

    /// <summary>On the target's start side, centred vertically.</summary>
    Start,

    /// <summary>On the target's end side, centred vertically.</summary>
    End,

    /// <summary>Below the target, aligned with its start edge (<c>BottomEdgeAlignedLeft</c> in left-to-right layout).</summary>
    BottomStart,
}

/// <summary>
/// What a flyout attached with <c>.Flyout(...)</c> is, for accessibility and tests: whether it is open, and how to open
/// and close it. It describes the target beside the target's own control behaviour (see <see cref="Node.AddSemanticBehaviour"/>).
/// </summary>
/// <remarks>
/// Accessibility: the target exposes the ExpandCollapse pattern (expanded while the flyout is open) and a "controls"
/// relation to the popup; the popup's root is a pane (role group, window kind "popup") whose name is the target's, and
/// whose "described by"/"flows from" relation points back at the target.
/// </remarks>
public sealed partial class FlyoutBehaviour
{
    private readonly Signal<bool> _open;

    internal FlyoutBehaviour(Node target, PopupNode popup, Signal<bool> open)
    {
        Target = target;
        Popup = popup;
        _open = open;
    }

    /// <summary>The node the flyout is attached to.</summary>
    public Node Target { get; }

    /// <summary>The popup the flyout opens in.</summary>
    public PopupNode Popup { get; }

    /// <summary>The flyout attached to a node with <c>.Flyout(...)</c>, if any (also when the node's own semantics are another behaviour's).</summary>
    public static FlyoutBehaviour? Of(Node node) => PopupNode.FindAttached<FlyoutBehaviour>(node);

    /// <summary>Whether the flyout is open or opening; tracked.</summary>
    public bool IsOpen => _open.Value;

    /// <summary>Opens the flyout.</summary>
    public void Open() => _open.Value = true;

    /// <summary>Closes the flyout.</summary>
    public void Close() => _open.Value = false;
}

public static partial class Modifiers
{
    /// <summary>
    /// Attaches a flyout to the node: WinUI's <c>Button.Flyout</c>. A click on the node (or <c>Enter</c> or <c>Space</c>
    /// while it has focus) opens <paramref name="content"/> in a light-dismissed popup beside it, in Fluent's look; the
    /// node becomes clickable if it was not, and keeps any click it had.
    /// </summary>
    /// <param name="node">The target.</param>
    /// <param name="content">Creates the flyout's content each time it opens; it is torn down when it closes.</param>
    /// <param name="placement">Where to open; above the target by default, as in WinUI, flipping below when there is no room.</param>
    /// <remarks>
    /// <para>
    /// The presenter has WinUI's padding (16, 15, 16, 17), a width between 96 and 456 and a height between 40 and 758,
    /// and scrolls content taller than that. It slides in from its target (see <see cref="PopupPresenter"/>). It goes away
    /// on a press outside, <c>Escape</c>, the window losing focus, or <see cref="FlyoutBehaviour.Close"/>.
    /// </para>
    /// <para>
    /// Focus moves to the first focusable node of the content when it opens, shown as keyboard focus if the keyboard
    /// opened it; <c>Tab</c> cycles inside the flyout; when it closes the keyboard goes back to the target, whose focus
    /// the window never lost. A flyout with nothing focusable still takes the keyboard, so that <c>Escape</c> closes it.
    /// </para>
    /// </remarks>
    public static T Flyout<T>(this T node, Func<Node> content, FlyoutPlacement placement = FlyoutPlacement.Top)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(content);
        FlyoutBehaviour behaviour = AttachFlyout(node, () => FlyoutContent.Presenter(content()), placement);
        Interaction interaction = node.Interaction;
        Action? click = interaction.Click;
        interaction.Click = click is null ? behaviour.Open : () =>
        {
            click();
            behaviour.Open();
        };
        node.AddSemanticBehaviour(behaviour);
        return node;
    }

    /// <summary>Attaches a light-dismissed popup to a node, placed as a flyout is; for the flyout, menu and drop-down.</summary>
    internal static FlyoutBehaviour AttachFlyout(Node node, Func<Node> presenter, FlyoutPlacement placement, Func<Rect>? anchorRect = null)
    {
        var state = new Signal<bool>(false);
        PopupNode popup = null!;
        PopupDirection direction = placement switch
        {
            FlyoutPlacement.Bottom or FlyoutPlacement.BottomStart => PopupDirection.Below,
            FlyoutPlacement.Start => PopupDirection.Start,
            FlyoutPlacement.End => PopupDirection.End,
            _ => PopupDirection.Above,
        };
        PopupPresenter look = AppTheme.Design.Popups;
        var options = new PopupOptions
        {
            Direction = direction,
            Align = placement == FlyoutPlacement.BottomStart || anchorRect is not null ? PopupAlign.Start : PopupAlign.Center,
            Gap = anchorRect is null ? look.TargetGap : 0,
            Margin = look.ShadowMargin,
            Anchor = anchorRect is null ? node : null,
            AnchorRect = anchorRect,
            Dismissed = () => state.Value = false,
            Opened = FlyoutContent.FocusFirst,
            Backdrop = look.FlyoutBackdrop,
        };
        popup = UI.ShowPopup(() => state.Value, () => look.AnimateFlyout(presenter(), popup), options);
        var behaviour = new FlyoutBehaviour(node, popup, state);
        popup.Behaviour = behaviour;
        node.AttachFragment(popup);
        return behaviour;
    }
}

/// <summary>The flyout's presenter and focus.</summary>
internal static class FlyoutContent
{
    public static Node Presenter(Node content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return AppTheme.Design.Popups.Flyout(content);
    }

    /// <summary>Moves focus into a popup that has just opened: to its first stop, if it has one.</summary>
    public static void FocusFirst(WindowHost popup) => popup.MoveFocus();
}
