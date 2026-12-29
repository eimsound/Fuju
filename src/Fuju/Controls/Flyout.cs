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

    /// <summary>Below the target, aligned with its end edge (<c>BottomEdgeAlignedRight</c> in left-to-right layout).</summary>
    BottomEnd,

    /// <summary>Above the target, aligned with its start edge (<c>TopEdgeAlignedLeft</c> in left-to-right layout).</summary>
    TopStart,

    /// <summary>Above the target, aligned with its end edge (<c>TopEdgeAlignedRight</c> in left-to-right layout).</summary>
    TopEnd,

    /// <summary>On the target's start side, aligned with its top edge (<c>LeftEdgeAlignedTop</c> in left-to-right layout).</summary>
    StartTop,

    /// <summary>On the target's start side, aligned with its bottom edge (<c>LeftEdgeAlignedBottom</c> in left-to-right layout).</summary>
    StartBottom,

    /// <summary>On the target's end side, aligned with its top edge (<c>RightEdgeAlignedTop</c> in left-to-right layout).</summary>
    EndTop,

    /// <summary>On the target's end side, aligned with its bottom edge (<c>RightEdgeAlignedBottom</c> in left-to-right layout).</summary>
    EndBottom,
}

/// <summary>What a <see cref="FlyoutPlacement"/> is as a popup's direction and alignment, for a control that opens a popup of its own.</summary>
public static class FlyoutPlacements
{
    /// <summary>The side of the target the placement opens on.</summary>
    /// <param name="placement">The placement.</param>
    public static PopupDirection Direction(this FlyoutPlacement placement) => placement switch
    {
        FlyoutPlacement.Bottom or FlyoutPlacement.BottomStart or FlyoutPlacement.BottomEnd => PopupDirection.Below,
        FlyoutPlacement.Start or FlyoutPlacement.StartTop or FlyoutPlacement.StartBottom => PopupDirection.Start,
        FlyoutPlacement.End or FlyoutPlacement.EndTop or FlyoutPlacement.EndBottom => PopupDirection.End,
        _ => PopupDirection.Above,
    };

    /// <summary>How the placement lines up with the target along that side.</summary>
    /// <param name="placement">The placement.</param>
    public static PopupAlign Alignment(this FlyoutPlacement placement) => placement switch
    {
        FlyoutPlacement.BottomStart or FlyoutPlacement.TopStart or FlyoutPlacement.StartTop or FlyoutPlacement.EndTop => PopupAlign.Start,
        FlyoutPlacement.BottomEnd or FlyoutPlacement.TopEnd or FlyoutPlacement.StartBottom or FlyoutPlacement.EndBottom => PopupAlign.End,
        _ => PopupAlign.Center,
    };
}

/// <summary>
/// How one flyout attached with <c>.Flyout(...)</c> opens and looks, where it differs from the design's flyouts: WinUI's
/// <c>Flyout.Placement</c> and <c>Flyout.FlyoutPresenterStyle</c>. What is not set is the design's.
/// </summary>
public sealed class FlyoutOptions
{
    /// <summary>Where to open; above the target by default, as in WinUI, turning to the other side when there is no room.</summary>
    public FlyoutPlacement Placement { get; init; }

    /// <summary>The room between the surface and the content: zero for a list that reaches the edges.</summary>
    public Insets? Padding { get; init; }

    /// <summary>The least width of the surface, in logical pixels.</summary>
    public float? MinWidth { get; init; }

    /// <summary>The greatest width of the surface; wider content scrolls or wraps inside it.</summary>
    public float? MaxWidth { get; init; }

    /// <summary>The least height of the surface.</summary>
    public float? MinHeight { get; init; }

    /// <summary>The greatest height of the surface; taller content scrolls.</summary>
    public float? MaxHeight { get; init; }

    /// <summary>What draws this flyout instead of the design's <see cref="Design.Popups"/>: its surface, material, shadow room and motion.</summary>
    public PopupPresenter? Presenter { get; init; }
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
        return OpenOnClick(node, AttachFlyout(node, () => FlyoutContent.Presenter(content()), placement));
    }

    /// <summary>
    /// Attaches a flyout with a placement, padding, bounds or look of its own, otherwise as
    /// <see cref="Flyout{T}(T, Func{Node}, FlyoutPlacement)"/>: a list that reaches the surface's edges, a filter panel
    /// wider than the design's flyouts.
    /// </summary>
    /// <param name="node">The target.</param>
    /// <param name="content">Creates the flyout's content each time it opens; it is torn down when it closes.</param>
    /// <param name="options">What differs from the design's flyouts.</param>
    public static T Flyout<T>(this T node, Func<Node> content, FlyoutOptions options)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(options);
        return OpenOnClick(node, AttachFlyout(node, () => FlyoutContent.Presenter(content(), options), options.Placement, look: options.Presenter));
    }

    private static T OpenOnClick<T>(T node, FlyoutBehaviour behaviour)
        where T : Node
    {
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
    internal static FlyoutBehaviour AttachFlyout(Node node, Func<Node> presenter, FlyoutPlacement placement, Func<Rect>? anchorRect = null, PopupPresenter? look = null)
    {
        var state = new Signal<bool>(false);
        PopupNode popup = null!;
        look ??= AppTheme.Design.Popups;
        var options = new PopupOptions
        {
            Direction = placement.Direction(),
            Align = anchorRect is not null ? PopupAlign.Start : placement.Alignment(),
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

    public static Node Presenter(Node content, FlyoutOptions options)
    {
        ArgumentNullException.ThrowIfNull(content);
        return (options.Presenter ?? AppTheme.Design.Popups).Flyout(content, options);
    }

    /// <summary>Moves focus into a popup that has just opened: to its first stop, if it has one.</summary>
    public static void FocusFirst(WindowHost popup) => popup.MoveFocus();
}
