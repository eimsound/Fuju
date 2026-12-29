using Fuju.Accessibility;
using Fuju.Animation;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju;

/// <summary>
/// A tooltip attached with <c>.ToolTip(...)</c>, for accessibility and tests. Accessibility: while it shows, the owner's
/// description is the tooltip's text, unless that text is the owner's name; the popup is a tooltip (role tooltip, not
/// focusable). It describes the owner beside the owner's own control behaviour (see <see cref="Node.AddSemanticBehaviour"/>).
/// </summary>
public sealed partial class ToolTipBehaviour : ISlottedAnimator
{
    /// <summary>
    /// The hover time when the system reports none. Source: WinUI's <c>DEFAULT_SPI_GETMOUSEHOVERTIME</c>. Where the system has the
    /// setting (Windows' <c>SPI_GETMOUSEHOVERTIME</c>, which WinUI's <c>ToolTipService::GetInitialShowDelay</c> reads),
    /// <see cref="Platform.SystemAppearance.HoverTimeMilliseconds"/> is used instead.
    /// </summary>
    public const int HoverTimeMilliseconds = 400;

    /// <summary>The window after a tooltip closes within which the next opens sooner. Source: <c>BETWEEN_SHOW_DELAY_MS</c> (<c>ToolTipService_Partial.h</c>).</summary>
    public const int ReshowWindowMilliseconds = 200;

    private const float MouseOffset = 20;    // DEFAULT_MOUSE_OFFSET
    private const float KeyboardOffset = 12; // DEFAULT_KEYBOARD_OFFSET
    private const float TouchOffset = 44;    // DEFAULT_TOUCH_OFFSET

    private readonly Node _owner;
    private FlyoutPlacement? _placement; // Beside the owner, or null for WinUI's own rule.
    private ContentSlot _content;
    private readonly Signal<bool> _open = new(false);
    private readonly Signal<Rect> _anchor = new(default);
    private bool _hovered;     // The owner, or the tooltip itself, is under the pointer.
    private bool _overTip;
    private bool _focusShown;  // The owner has keyboard focus.
    private bool _suppressed;  // Pressed: no tooltip until the pointer leaves.
    private bool _pendingKeyboard;
    private bool _pendingHold;  // The wait is a finger's press and hold.
    private bool _held;         // A finger holds the owner: the tip waits for, or shows during, its hold.
    private bool _waiting;
    private int _slot = -1;
    private WindowHost? _waitHost;

    internal ToolTipBehaviour(Node owner, ContentSlot content, FlyoutPlacement? placement)
    {
        _owner = owner;
        _content = content;
        _placement = placement;
        Popup = UI.ShowPopup(() => _open.Value, () => Presenter(_content.ToNode(static t => t.Wrap())), Options(placement));
        owner.AttachFragment(Popup);
        var probe = new StateProbe(this, isTip: false);
        owner.AttachFragment(probe);
        probe.InteractionStateFrom(owner);
    }

    /// <summary>The name given with a content that is not a text, which describes the owner in place of the text inside it.</summary>
    private string? DescribingName => _content.IsText ? null : _content.Name;

    /// <summary>Gives the tooltip another content and placement, from its next opening on; an open one closes.</summary>
    internal void Replace(ContentSlot content, FlyoutPlacement? placement)
    {
        Close();
        _content = content;
        _placement = placement;
        Popup.Options = Options(placement);
    }

    private PopupOptions Options(FlyoutPlacement? placement)
    {
        PopupPresenter look = AppTheme.Design.Popups;
        return new PopupOptions
        {
            Direction = placement?.Direction() ?? PopupDirection.Above,
            Align = placement?.Alignment() ?? PopupAlign.Center,
            Margin = look.ToolTipShadowMargin,
            LightDismiss = false,
            TakesKeyboard = false,
            AnchorRect = () => _anchor.Value,
            Backdrop = look.ToolTipBackdrop,
        };
    }

    /// <summary>The popup the tooltip opens in.</summary>
    public PopupNode Popup { get; }

    /// <summary>The tooltip attached to a node with <c>.ToolTip(...)</c>, if any.</summary>
    public static ToolTipBehaviour? Of(Node node)
    {
        for (Node? n = node.AttachedFragment; n is not null; n = n.AttachedFragment)
        {
            if (n is StateProbe { IsTip: false } probe)
                return probe.Behaviour;
        }

        return null;
    }

    /// <summary>Whether the tooltip is open or opening; tracked.</summary>
    public bool IsOpen => _open.Value;

    int ISlottedAnimator.ClockSlot
    {
        get => _slot;
        set => _slot = value;
    }

    private Node Presenter(Node content)
    {
        PopupPresenter look = AppTheme.Design.Popups;
        Node root = look.AnimateToolTip(look.ToolTip(content).Role(SemanticRole.Tooltip));
        var probe = new StateProbe(this, isTip: true);
        root.AttachFragment(probe);
        probe.InteractionStateFrom(root);
        return root;
    }

    private void OnOwnerState()
    {
        Interaction? state = _owner.InteractionState;
        bool hovered = state is { IsHovered: true };
        bool pressed = state is { IsPressed: true } or { IsKeyPressed: true };
        bool focusShown = state is { IsFocusVisible: true };

        if (pressed && !_suppressed)
        {
            _suppressed = true;
            Close();

            // A finger that presses and holds the owner shows its tooltip until it lifts, as WinUI's holding does.
            if (state is { IsPressed: true } && _owner.Host is { IsTouchDown: true })
            {
                _held = true;
                Wait(keyboard: false, hold: true);
            }
        }
        else if (!pressed && _held)
        {
            _held = false;
            Close();
        }

        if (!hovered)
            _suppressed = false;

        if (hovered != _hovered)
        {
            _hovered = hovered;
            if (hovered && !_suppressed && !_open.Value)
                Wait(keyboard: false, hold: false);
            else if (!hovered && !_overTip && !_focusShown)
                Close();
        }

        if (focusShown != _focusShown)
        {
            _focusShown = focusShown;
            if (focusShown && !_open.Value)
                Wait(keyboard: true, hold: false);
            else if (!focusShown && !_hovered)
                Close();
        }
    }

    private void OnTipState(Node tip)
    {
        _overTip = tip.InteractionState is { IsHovered: true };
        if (!_overTip && !_hovered && !_focusShown)
            Close();
    }

    /// <summary>
    /// Starts the delay before opening: twice the hover time, or once within the reshow window after a mouse tooltip
    /// closed; for a finger, the system's long-press time.
    /// </summary>
    private void Wait(bool keyboard, bool hold)
    {
        if (_owner.Host is not { IsShowing: true } host || !_owner.IsEffectivelyEnabled)
            return;
        Service service = Service.Of(host.TopLevel);
        long hover = host.SystemAppearance.HoverTimeOrDefault * TimeSpan.TicksPerMillisecond;
        bool reshow = !keyboard && service.LastClosed > 0 &&
                      host.Delays.Now - service.LastClosed < ReshowWindowMilliseconds * TimeSpan.TicksPerMillisecond;

        // WinUI: mouse 2x, reshow "1.5x" cast to an integer, so 1x; keyboard 2x.
        long delay = hold ? host.SystemAppearance.LongPressOrDefault * TimeSpan.TicksPerMillisecond : keyboard ? 2 * hover : reshow ? hover : 2 * hover;
        _pendingKeyboard = keyboard;
        _pendingHold = hold;
        CancelWait();
        _waitHost = host;
        _waiting = true;
        host.Delays.WakeAt(this, host.Delays.After(TimeSpan.FromTicks(delay)));
    }

    private void CancelWait()
    {
        if (!_waiting)
            return;
        _waiting = false;
        _waitHost?.Delays.Cancel(this);
        _waitHost?.Clock.Remove(this);
    }

    bool IAnimator.Tick(TimeSpan now, bool reduceMotion)
    {
        if (!_waiting)
            return false;
        _waiting = false;
        bool keyboard = _pendingKeyboard;
        if (_pendingHold)
        {
            if (_held && _owner.Host is { } held && _owner.InteractionState is { IsPressed: true })
                Open(held, keyboard: false, touch: true);
            return false;
        }

        if (_owner.Host is not { } host || (keyboard ? !_focusShown : !_hovered) || _suppressed)
            return false;
        Open(host, keyboard, touch: false);
        return false;
    }

    private void Open(WindowHost host, bool keyboard, bool touch)
    {
        if (_content.IsText && string.IsNullOrEmpty(_content.Name))
            return; // There is nothing to show.
        Service service = Service.Of(host.TopLevel);
        service.Current?.Close();
        service.Current = this;
        Rect anchor;
        if (_placement is { } placement)
        {
            // Source: ToolTip::PerformNonMousePlacementWithPopup: the target grown by the offset of how the tooltip was
            // opened. Only along the side it opens on, so that an aligned edge stays on the target's.
            float offset = keyboard ? KeyboardOffset : touch ? TouchOffset : MouseOffset;
            bool beside = placement.Direction() is PopupDirection.Start or PopupDirection.End;
            Rect bounds = _owner.BoundsInWindow;
            anchor = beside
                ? new Rect(bounds.X - offset, bounds.Y, bounds.Width + 2 * offset, bounds.Height)
                : new Rect(bounds.X, bounds.Y - offset, bounds.Width, bounds.Height + 2 * offset);
        }
        else if (keyboard)
        {
            Rect bounds = _owner.BoundsInWindow;
            anchor = new Rect(bounds.X - KeyboardOffset, bounds.Y - KeyboardOffset, bounds.Width + 2 * KeyboardOffset, bounds.Height + 2 * KeyboardOffset);
        }
        else
        {
            Point p = host.PointerPosition;
            float offset = touch ? TouchOffset : MouseOffset;
            anchor = new Rect(p.X - offset, p.Y - offset, 2 * offset, 2 * offset);
        }

        _anchor.Value = anchor;
        _open.Value = true;
    }

    /// <summary>Closes the tooltip, if it is open or waiting to open.</summary>
    public void Close()
    {
        CancelWait();
        if (!_open.Peek())
            return;
        _open.Value = false;
        _overTip = false;
        if (_owner.Host is { } host)
        {
            Service service = Service.Of(host.TopLevel);
            if (service.Current == this)
                service.Current = null;
            service.LastClosed = host.Delays.Now;
        }
    }

    /// <summary>A window's one open tooltip and when the last one closed.</summary>
    private sealed class Service : WindowExtension
    {
        private static readonly WindowExtensionSlot<Service> s_slot = new();

        public ToolTipBehaviour? Current;
        public long LastClosed;

        public static Service Of(WindowHost host) => host.GetOrCreateExtension(s_slot, static () => new Service());

        public override void OnClosed() => Current = null;
    }

    /// <summary>Follows the owner's (or the tooltip's own) hover, press and focus.</summary>
    private sealed class StateProbe : Node
    {
        private readonly ToolTipBehaviour _behaviour;
        private readonly bool _isTip;

        public bool IsTip => _isTip;

        public ToolTipBehaviour Behaviour => _behaviour;

        public StateProbe(ToolTipBehaviour behaviour, bool isTip)
        {
            _behaviour = behaviour;
            _isTip = isTip;
            MarkAsFragment();
        }

        /// <inheritdoc/>
        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) => default;

        /// <inheritdoc/>
        protected internal override void OnStateSourceChanged()
        {
            if (_isTip)
                _behaviour.OnTipState(Parent!);
            else
                _behaviour.OnOwnerState();
        }

        /// <inheritdoc/>
        protected override void OnUnmount()
        {
            if (!_isTip)
                _behaviour.Close();
        }
    }
}

public static partial class Modifiers
{
    /// <summary>
    /// Gives the node a tooltip: WinUI's <c>ToolTipService.ToolTip</c> with a text, which can follow state and the language
    /// while it shows (<c>.ToolTip(Slot(() =&gt; Words.Save))</c>). See <see cref="ToolTip{T}(T, Func{Node})"/>.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="text">The text, or any content. The name given with content describes the node to assistive technologies.</param>
    public static T ToolTip<T>(this T node, ContentSlot text)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(text);
        return SetToolTip(node, text, placement: null);
    }

    /// <summary>
    /// Gives the node a tooltip with content of its own, built each time it opens.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A node has one tooltip: giving another replaces it, also the one a control gave itself (an icon button's, which
    /// shows its name).
    /// </para>
    /// <para>
    /// <b>When.</b> As WinUI's <c>ToolTipService</c>: the pointer resting on the node opens it after twice the system's
    /// hover time (2 x 400 ms), or after once that within 200 ms of another tooltip of the window closing (WinUI's
    /// "1.5x" reshow factor is truncated to 1 by an integer cast, and this follows what WinUI does); keyboard focus on
    /// the node (focus that arrived by the keyboard) opens it after 2 x 400 ms. One tooltip at a time per window:
    /// opening one closes the other.
    /// </para>
    /// <para>
    /// A tooltip whose text is empty at that moment does not open.
    /// </para>
    /// <para>
    /// <b>Where.</b> Opened by the pointer, above a 40 x 40 px square around the pointer (20 px each way,
    /// <c>DEFAULT_MOUSE_OFFSET</c>), centred, flipping below where there is no room; opened by the keyboard, above the
    /// node grown by 12 px (<c>DEFAULT_KEYBOARD_OFFSET</c>); held open by a finger, as by the pointer but 44 px each way
    /// (<c>DEFAULT_TOUCH_OFFSET</c>), clear of the fingertip. It may extend past the window.
    /// </para>
    /// <para>
    /// <b>Closing.</b> When the pointer leaves both the node and the tooltip (WinUI's safe zone, without the hull
    /// between them), when keyboard focus leaves a tooltip it opened, when the node is pressed (it stays closed until the
    /// pointer leaves; WinUI's sources do not close on a press, Windows' own tooltips do), and when the node leaves the
    /// tree. It never takes the keyboard. It has no timeout, as in WinUI.
    /// </para>
    /// <para>
    /// Look: <see cref="PopupPresenter.ToolTip"/>; it fades in over 167 ms, linear (WinUI's <c>FadeInThemeAnimation</c>, Windows'
    /// <c>TAS_FADEIN</c>), and fades out over 167 ms, linear (WinUI's <c>FadeOutThemeAnimation</c>, Windows' <c>TAS_FADEOUT</c>).
    /// </para>
    /// </remarks>
    public static T ToolTip<T>(this T node, Func<Node> content)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(content);
        return SetToolTip(node, content, placement: null);
    }

    /// <summary>
    /// Gives the node a tooltip on a given side of it, whatever opened it: WinUI's <c>ToolTipService.Placement</c>. The
    /// tooltips of a vertical toolbar or a collapsed pane open at the side, clear of the button above. It keeps the
    /// distance of the pointer (20 px), the keyboard (12 px) or a finger (44 px) from the node, and turns to the other
    /// side when there is no room; otherwise it is as <see cref="ToolTip{T}(T, Func{Node})"/>.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="content">The text, or any content.</param>
    /// <param name="placement">The side of the node, and how the tooltip lines up with it.</param>
    public static T ToolTip<T>(this T node, ContentSlot content, FlyoutPlacement placement)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(content);
        return SetToolTip(node, content, placement);
    }

    private static T SetToolTip<T>(T node, ContentSlot content, FlyoutPlacement? placement)
        where T : Node
    {
        if (ToolTipBehaviour.Of(node) is { } existing)
            existing.Replace(content, placement);
        else
            node.AddSemanticBehaviour(new ToolTipBehaviour(node, content, placement));
        return node;
    }
}
