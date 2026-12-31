using Fuju.Platform;

namespace Fuju;

/// <summary>The side of its anchor a popup opens on. Start and end follow the anchor's layout direction.</summary>
public enum PopupDirection : byte
{
    /// <summary>Below the anchor: drop-downs, menus of a menu bar.</summary>
    Below,

    /// <summary>Above the anchor: tooltips, menus of a status bar.</summary>
    Above,

    /// <summary>On the anchor's start side (left in left-to-right layout).</summary>
    Start,

    /// <summary>On the anchor's end side (right in left-to-right layout): submenus.</summary>
    End,
}

/// <summary>How a popup lines up with its anchor along the side it opens on.</summary>
public enum PopupAlign : byte
{
    /// <summary>The popup's start edge (or top, beside the anchor) on the anchor's.</summary>
    Start,

    /// <summary>Centred on the anchor.</summary>
    Center,

    /// <summary>The popup's end edge (or bottom, beside the anchor) on the anchor's.</summary>
    End,
}

/// <summary>How a popup opened with <see cref="UI.ShowPopup"/> is placed and dismissed.</summary>
public sealed class PopupOptions
{
    /// <summary>The side of the anchor to open on. <see cref="PopupDirection.Below"/> by default.</summary>
    public PopupDirection Direction { get; init; }

    /// <summary>How to line up with the anchor. <see cref="PopupAlign.Start"/> by default.</summary>
    public PopupAlign Align { get; init; }

    /// <summary>The distance from the anchor to the content, in logical pixels.</summary>
    public float Gap { get; init; }

    /// <summary>
    /// Room around the content for its shadow, in logical pixels: part of the popup's surface, not of its content.
    /// The content is laid out inside it, and a press there counts as outside the popup.
    /// </summary>
    public float Margin { get; init; }

    /// <summary>What the platform may do to keep the popup on screen. <see cref="PopupAdjustments.All"/> by default.</summary>
    public PopupAdjustments Adjustments { get; init; } = PopupAdjustments.All;

    /// <summary>The largest size the content is measured with, in logical pixels; unbounded by default.</summary>
    public Size? MaxSize { get; init; }

    /// <summary>
    /// Whether the popup goes away by itself (light dismissal): on a press outside it (in its owner, in another
    /// window, on the title bar), on Escape, and when its owner loses the keyboard focus. <see langword="true"/> by
    /// default. A popup that does not (a tooltip, a teaching tip) closes only when its condition stops holding.
    /// </summary>
    public bool LightDismiss { get; init; } = true;

    /// <summary>
    /// Called after the popup was dismissed by the user, so that the application updates the state its condition
    /// reads: <c>Dismissed = () =&gt; IsOpen = false</c>. The popup has closed already; until the condition stops
    /// holding and holds again, it stays closed.
    /// </summary>
    public Action? Dismissed { get; init; }

    /// <summary>
    /// Where to anchor, in logical pixels relative to the window's content, instead of a node: the pointer's position
    /// for a context menu, a caret. Tracked: the popup moves when what it reads changes.
    /// </summary>
    public Func<Rect>? AnchorRect { get; init; }

    /// <summary>
    /// The node to anchor to, if not the popup's parent (the nearest enclosing node that is not a fragment). A control that
    /// shows a title, a description or a validation message outside its frame is anchored to by the frame
    /// (<see cref="Node.FrameArea"/>).
    /// </summary>
    public Node? Anchor { get; init; }

    /// <summary>
    /// The node to anchor to, chosen while the popup is shown; tracked, so the popup moves to another node when what it
    /// reads changes: one menu for every column header of a table, opened at the header it was asked for
    /// (<c>AnchorNode = () =&gt; MenuHeader</c>). <see langword="null"/> from it, or no function, uses <see cref="Anchor"/>.
    /// </summary>
    public Func<Node?>? AnchorNode { get; init; }

    /// <summary>
    /// A tracked condition that switches the popup to <see cref="AlternateDirection"/> and <see cref="AlternateAlign"/>
    /// while it holds, and back to <see cref="Direction"/> and <see cref="Align"/> when it stops: a popup whose side
    /// depends on application state. It is a condition rather than a function returning the direction because a delegate
    /// over an enum type costs every application that uses it tens of kilobytes (FUJU0205).
    /// </summary>
    /// <example><c>new PopupOptions { Direction = PopupDirection.Below, UseAlternatePlacement = () =&gt; DockedAtBottom, AlternateDirection = PopupDirection.Above }</c></example>
    public Func<bool>? UseAlternatePlacement { get; init; }

    /// <summary>The side the popup opens on while <see cref="UseAlternatePlacement"/> holds.</summary>
    public PopupDirection AlternateDirection { get; init; }

    /// <summary>How the popup lines up while <see cref="UseAlternatePlacement"/> holds.</summary>
    public PopupAlign AlternateAlign { get; init; }

    /// <summary>
    /// A shift of the content from where the direction, alignment and gap put it, in logical pixels, x to the right and
    /// y down whatever the layout direction, before the platform keeps it on screen (see <see cref="PopupRequest.Offset"/>).
    /// Tracked: the popup moves when what it reads changes; it is also read again whenever the popup is placed, after the
    /// window's layout, so it may use the anchor's size. A drop-down that opens over its anchor with the selected item
    /// on it returns that item's distance from the content's top, negated.
    /// </summary>
    public Func<Point>? Offset { get; init; }

    /// <summary>
    /// Whether the content is at least as wide as the anchor, as a drop-down list under its box is. <see langword="false"/>
    /// by default.
    /// </summary>
    public bool MatchesAnchorWidth { get; init; }

    /// <summary>
    /// Called when the popup has opened: its content is mounted in its own window, which is attached but has not
    /// drawn its first frame. A flyout moves focus into its content here. The argument is the popup's window.
    /// </summary>
    public Action<WindowHost>? Opened { get; init; }

    /// <summary>Whether the surface is opaque instead of transparent outside what the content draws.</summary>
    public bool Opaque { get; init; }

    /// <summary>
    /// A system's material behind the content, stated per system in that system's vocabulary (see
    /// <see cref="Fuju.Backdrop"/>), as each system's own menus and flyouts have one; <see cref="Backdrop.Solid"/> by
    /// default. It fills the content's shape: the root node's bounds, inside its border when its background stops at the
    /// border (<c>BackgroundInsideBorder</c>), with its corner radii, and it follows the root as it slides, fades and
    /// resizes. While the material is shown the root's background is not painted, since the material takes its place.
    /// </summary>
    /// <remarks>
    /// On a system for which nothing is stated, where the platform cannot show it (transparency effects are off, the
    /// compositor offers no blur, the popup is <see cref="Opaque"/>), and always in high contrast, the root paints its
    /// background as usual: give it the material's solid fallback colour, a surface colour such as
    /// <see cref="Theming.ThemeColors.Surface"/>. Where the platform blurs without a tint (Linux), the root paints the
    /// acrylic tint over the blur instead of its background. See <see cref="IPlatformWindow.GetMaterialSupport"/>.
    /// </remarks>
    public Backdrop Backdrop
    {
        get => _backdrop;
        init
        {
            _backdrop = value;
            CreateMaterial = value.IsSolid || value.IsTransparent ? null : host => WindowHost.CreatePopupMaterial(host, value);
        }
    }

    private readonly Backdrop _backdrop;

    /// <summary>Creates the host's material part; set only when <see cref="Backdrop"/> is, so that applications without one keep none of it.</summary>
    internal Func<WindowHost, WindowHost.HostMaterial>? CreateMaterial { get; private init; } // Not a delegate over an enum: that keeps Enum's reflection.

    /// <summary>
    /// Whether the window's key presses, text and compositions go to the popup while it is open: <see langword="true"/>
    /// (the default) for menus, drop-downs and dialogs-in-a-popup. A popup that does not take the keyboard (a tooltip, an
    /// auto-complete list that the field beneath keeps typing into) leaves them to the window; an Escape the window
    /// leaves unhandled still dismisses it if it is light-dismissed.
    /// </summary>
    public bool TakesKeyboard { get; init; } = true;

    internal static readonly PopupOptions Default = new();
}

/// <summary>
/// A popup that exists while a condition holds: a surface of its own, beside an anchor, that may extend past the
/// window. Created with <see cref="UI.ShowPopup"/>.
/// </summary>
/// <remarks>
/// <para>
/// The node itself is a fragment without children: it takes no space and paints nothing in the window that declares
/// it. The content is built in a scope nested in the one that declared the popup, each time the popup opens, and torn
/// down when it closes; it has its own tree, focus and surface, the theme in effect where the popup is declared and
/// the anchor's layout direction. The popup closes when its condition stops holding, when the node leaves the tree
/// (its scope is disposed), and when its window closes.
/// </para>
/// <para>
/// A popup never takes keyboard focus from its window, which keeps its active look; while it is open, the window's
/// key presses, text and compositions go to the popup (to the innermost one, for nested popups), and an Escape the
/// popup leaves unhandled dismisses it. See <see cref="PopupOptions.LightDismiss"/> for the other ways it goes away.
/// A press outside that dismisses popups does nothing else.
/// </para>
/// </remarks>
public sealed partial class PopupNode : Node
{
    private readonly Func<bool> _when;
    private readonly Func<Node> _content;
    private readonly Scope? _owner;
    private bool _wanted;
    private bool _dismissed;
    private Rect _anchorRect;
    private Point _offset;
    private byte _side; // Stored as its byte: tracking an enum type keeps EqualityComparer<enum> and with it Enum's formatting.
    private Rect _placement;
    private Node? _anchorNode; // PopupOptions.AnchorNode's value.
    private bool _alternate; // PopupOptions.UseAlternatePlacement's value.
    private bool _unavailable;

    internal PopupNode(Func<bool> when, Func<Node> content, PopupOptions? options)
    {
        ArgumentNullException.ThrowIfNull(when);
        ArgumentNullException.ThrowIfNull(content);
        _when = when;
        _content = content;
        Options = options ?? PopupOptions.Default;
        _owner = Scope.Current;
        MarkAsFragment();
        new Condition(this).Run();
        if (Options.AnchorRect is not null || Options.Offset is not null || Options.AnchorNode is not null || Options.UseAlternatePlacement is not null)
        {
            new AnchorTracking(this).Run();
        }
    }

    /// <summary>Whether the popup is open now.</summary>
    public bool IsOpen => Opened is not null;

    /// <summary>The popup's own window host while it is open, else <see langword="null"/>.</summary>
    public WindowHost? Popup => Opened;

    /// <summary>How the popup opens. Another one given while it is closed applies from its next opening on.</summary>
    internal PopupOptions Options { get; set; }

    /// <summary>The control that opens this popup (a flyout, a menu), for its <c>Of(node)</c> lookup.</summary>
    public object? Behaviour { get; set; }

    /// <summary>The control of a type whose popup is attached to a node, if any.</summary>
    internal static T? FindAttached<T>(Node node)
        where T : class
    {
        for (Node? n = node.AttachedFragment; n is not null; n = n.AttachedFragment)
        {
            if (n is PopupNode { Behaviour: T found })
                return found;
        }

        return null;
    }

    internal WindowHost? Opened { get; set; }

    internal Scope? DeclaringScope => _owner;

    internal Func<Node> Content => _content;

    /// <summary>Whether the popup should be open: its condition holds and it has not been dismissed since.</summary>
    internal bool Wanted => _wanted && !_dismissed;

    /// <summary>The user dismissed it; it stays closed until the condition stops holding.</summary>
    internal void MarkDismissed() => _dismissed = true;

    /// <summary>The platform has no popups: it stays closed, and <see cref="IsUnavailable"/> says why, until the condition stops holding.</summary>
    internal void MarkUnavailable()
    {
        _dismissed = true;
        IsUnavailable = true;
    }

    /// <summary>
    /// Whether the popup could not open because the platform has none (<see cref="IPlatformWindow.CreatePopup"/> returned
    /// <see langword="null"/>); it is not tried again until its condition stops holding and holds again. Tracked.
    /// </summary>
    public bool IsUnavailable
    {
        get => Get(ref _unavailable);
        private set => Set(ref _unavailable, value);
    }

    /// <summary>The side the popup opens on now: <see cref="PopupOptions.Direction"/>, or the alternate one while <see cref="PopupOptions.UseAlternatePlacement"/> holds.</summary>
    public PopupDirection OpeningDirection => _alternate ? Options.AlternateDirection : Options.Direction;

    /// <summary>How the popup lines up now; see <see cref="OpeningDirection"/>.</summary>
    internal PopupAlign OpeningAlign => _alternate ? Options.AlternateAlign : Options.Align;

    /// <summary>
    /// The side of the anchor the popup ended up on, after any flip; tracked, for controls that animate from the anchor
    /// or draw a pointer towards it. Meaningful while the popup is open.
    /// </summary>
    public PopupSide Side
    {
        get => (PopupSide)Get(ref _side);
        private set => Set(ref _side, (byte)value);
    }

    /// <summary>Where the content is, relative to the declaring window's content, in logical pixels; tracked. Meaningful while the popup is open.</summary>
    public Rect Placement
    {
        get => Get(ref _placement);
        private set => Set(ref _placement, value);
    }

    /// <summary>The platform placed the popup (again).</summary>
    internal void OnPlaced(PopupPlacement placement)
    {
        Side = placement.Side;
        Placement = placement.Bounds;
        Host?.ActiveSemantics?.OnPopupPlaced(this);
    }

    /// <summary>The anchor in the declaring window's content coordinates.</summary>
    public Rect AnchorBounds()
    {
        if (Options.AnchorRect is { } read)
            return read(); // Like Offset, this may depend on the placement just made by layout.
        // The frame a control draws, without a title above it or a message below, where it settles, not part of the way.
        return AnchorNode() is { } anchor ? anchor.MapTo(null, settled: true).MapBounds(anchor.FrameBounds) : default;
    }

    /// <summary>The direction start and end follow: the anchor's.</summary>
    public bool AnchorIsRightToLeft => AnchorNode()?.IsRightToLeft ?? false;

    /// <summary>The node the popup is placed beside: the tracked anchor, the fixed one, or the node that declares it.</summary>
    private Node? AnchorNode() => (Options.AnchorNode is not null ? _anchorNode : null) ?? Options.Anchor ?? AnchorElement();

    private Node? AnchorElement()
    {
        Node? node = Parent;
        while (node is not null && node.IsFragment)
            node = node.Parent;
        return node;
    }

    /// <inheritdoc/>
    protected override void OnMount() => Host?.Popups.Declare(this);

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        // The host is still set here.
        Host?.Popups.Forget(this);
    }

    /// <inheritdoc/>
    protected internal override void OnInheritedTextChanged()
    {
        if (Opened is not { } host)
            return;
        host.OnAppearanceChanged();
        host.Root?.InvalidateInheritedText();
    }

    private void Update()
    {
        bool wanted = _when();
        if (!wanted)
        {
            _dismissed = false;
            IsUnavailable = false;
        }

        if (wanted == _wanted)
            return;
        _wanted = wanted;
        Host?.Popups.Changed();
    }

    private sealed class Condition(PopupNode node) : Computation
    {
        private protected override void Execute() => node.Update();
    }

    private sealed class AnchorTracking(PopupNode node) : Computation
    {
        private protected override void Execute()
        {
            PopupOptions options = node.Options;
            Rect rect = options.AnchorRect?.Invoke() ?? default;
            Point offset = options.Offset?.Invoke() ?? default;
            Node? anchor = options.AnchorNode?.Invoke();
            bool alternate = options.UseAlternatePlacement?.Invoke() ?? false;
            if (rect == node._anchorRect && offset == node._offset && anchor == node._anchorNode && alternate == node._alternate)
                return;
            node._anchorRect = rect;
            node._offset = offset;
            node._anchorNode = anchor;
            node._alternate = alternate;
            node.Host?.Popups.Changed();
        }
    }
}
