using Fuju.Accessibility;
using Fuju.Animation;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju;

/// <summary>
/// A tooltip attached with <c>.ToolTip(...)</c>, for accessibility and tests. Accessibility: the owner's help text (and
/// "described by" relation) is the tooltip's text; the popup is a tooltip (role tooltip, not focusable).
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

    private readonly Node _owner;
    private readonly Signal<bool> _open = new(false);
    private readonly Signal<Rect> _anchor = new(default);
    private bool _hovered;     // The owner, or the tooltip itself, is under the pointer.
    private bool _overTip;
    private bool _focusShown;  // The owner has keyboard focus.
    private bool _suppressed;  // Pressed: no tooltip until the pointer leaves.
    private bool _pendingKeyboard;
    private bool _waiting;
    private int _slot = -1;
    private WindowHost? _waitHost;

    internal ToolTipBehaviour(Node owner, Func<Node> content)
    {
        _owner = owner;
        PopupPresenter look = AppTheme.Design.Popups;
        var options = new PopupOptions
        {
            Direction = PopupDirection.Above,
            Align = PopupAlign.Center,
            Margin = look.ToolTipShadowMargin,
            LightDismiss = false,
            TakesKeyboard = false,
            AnchorRect = () => _anchor.Value,
            Backdrop = look.ToolTipBackdrop,
        };
        Popup = UI.ShowPopup(() => _open.Value, () => Presenter(content()), options);
        owner.AttachFragment(Popup);
        var probe = new StateProbe(this, isTip: false);
        owner.AttachFragment(probe);
        probe.InteractionStateFrom(owner);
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
        }

        if (!hovered)
            _suppressed = false;

        if (hovered != _hovered)
        {
            _hovered = hovered;
            if (hovered && !_suppressed && !_open.Value)
                Wait(keyboard: false);
            else if (!hovered && !_overTip && !_focusShown)
                Close();
        }

        if (focusShown != _focusShown)
        {
            _focusShown = focusShown;
            if (focusShown && !_open.Value)
                Wait(keyboard: true);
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

    /// <summary>Starts the delay before opening: twice the hover time, or once within the reshow window after a mouse tooltip closed.</summary>
    private void Wait(bool keyboard)
    {
        if (_owner.Host is not { IsShowing: true } host || !_owner.IsEffectivelyEnabled)
            return;
        Service service = Service.Of(host.TopLevel);
        long hover = host.SystemSettings.HoverTimeOrDefault * TimeSpan.TicksPerMillisecond;
        bool reshow = !keyboard && service.LastClosed > 0 &&
                      host.Delays.Now - service.LastClosed < ReshowWindowMilliseconds * TimeSpan.TicksPerMillisecond;

        // WinUI: mouse 2x, reshow "1.5x" cast to an integer, so 1x; keyboard 2x.
        long delay = keyboard ? 2 * hover : reshow ? hover : 2 * hover;
        _pendingKeyboard = keyboard;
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
        if (_owner.Host is not { } host || (keyboard ? !_focusShown : !_hovered) || _suppressed)
            return false;
        Open(host, keyboard);
        return false;
    }

    private void Open(WindowHost host, bool keyboard)
    {
        Service service = Service.Of(host.TopLevel);
        service.Current?.Close();
        service.Current = this;
        Rect anchor;
        if (keyboard)
        {
            Rect bounds = Bounds(_owner);
            anchor = new Rect(bounds.X - KeyboardOffset, bounds.Y - KeyboardOffset, bounds.Width + 2 * KeyboardOffset, bounds.Height + 2 * KeyboardOffset);
        }
        else
        {
            Point p = host.PointerPosition;
            anchor = new Rect(p.X - MouseOffset, p.Y - MouseOffset, 2 * MouseOffset, 2 * MouseOffset);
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

    private static Rect Bounds(Node node)
    {
        float x = 0, y = 0;
        for (Node? n = node; n is not null; n = n.Parent)
        {
            x += n.Position.X;
            y += n.Position.Y;
        }

        return new Rect(x, y, node.Size.Width, node.Size.Height);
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
    /// Gives the node a tooltip: WinUI's <c>ToolTipService.ToolTip</c> with a text. See <see cref="ToolTip{T}(T, Func{Node})"/>.
    /// </summary>
    public static T ToolTip<T>(this T node, string text)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(text);
        return node.ToolTip(() => UI.Text(text).Wrap());
    }

    /// <summary>
    /// Gives the node a tooltip with content of its own, built each time it opens.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>When.</b> As WinUI's <c>ToolTipService</c>: the pointer resting on the node opens it after twice the system's
    /// hover time (2 x 400 ms), or after once that within 200 ms of another tooltip of the window closing (WinUI's
    /// "1.5x" reshow factor is truncated to 1 by an integer cast, and this follows what WinUI does); keyboard focus on
    /// the node (focus that arrived by the keyboard) opens it after 2 x 400 ms. One tooltip at a time per window:
    /// opening one closes the other.
    /// </para>
    /// <para>
    /// <b>Where.</b> Opened by the pointer, above a 40 x 40 px square around the pointer (20 px each way,
    /// <c>DEFAULT_MOUSE_OFFSET</c>), centred, flipping below where there is no room; opened by the keyboard, above the
    /// node grown by 12 px (<c>DEFAULT_KEYBOARD_OFFSET</c>). It may extend past the window.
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
        var behaviour = new ToolTipBehaviour(node, content);
        node.Interaction.Semantics ??= behaviour;
        return node;
    }
}
