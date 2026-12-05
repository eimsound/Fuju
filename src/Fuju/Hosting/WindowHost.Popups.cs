using Fuju.Animation;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju;

/// <summary>Popups: a window's own popups, and a window host that is itself a popup.</summary>
/// <remarks>
/// An application that declares no popup pays for none of this: what the rest of the host calls goes through the
/// abstract <see cref="WindowPopups"/> and <see cref="PopupRole"/>, whose implementations are created only by
/// <see cref="PopupNode"/>, so Native AOT drops them, and everything they reach, from such an application.
/// </remarks>
public sealed partial class WindowHost
{
    /// <summary>
    /// The node in another window's tree that opened this one (a popup's <see cref="PopupNode"/>, a second window's
    /// <see cref="WindowNode"/>), or <see langword="null"/> for a top-level window. Values a subtree provides
    /// (<see cref="ContextKey{T}"/>) continue from here.
    /// </summary>
    internal Node? Opener => _extensions?.Opener;

    /// <summary>For a popup, the window that opened it (a window or another popup); otherwise <see langword="null"/>.</summary>
    public WindowHost? Owner => _extensions?.PopupOwner;

    /// <summary>Whether this window is a popup.</summary>
    public bool IsPopup => _extensions?.IsPopup ?? false;

    /// <summary>The popups this window has open now, in the order they opened.</summary>
    public IReadOnlyList<WindowHost> OpenPopupHosts => _extensions?.OpenPopupHosts ?? EmptyPopups;

    /// <summary>How many popups of this window are currently fading out, for tests.</summary>
    internal int ClosingPopupCount => OpenPopups?.ClosingCount ?? 0;

    /// <summary>The popups of this window currently fading out, for tests.</summary>
    internal IReadOnlyList<WindowHost> ClosingPopupHosts => OpenPopups?.Closing ?? EmptyPopups;

    internal static readonly List<WindowHost> EmptyPopups = [];

    /// <summary>The popups of this window, created on first use.</summary>
    internal PopupLayer Popups => (PopupLayer)(EnsureExtensions().Popups ??= new PopupLayer(this));

    /// <summary>The popups of this window, if it ever declared one.</summary>
    internal WindowPopups? OpenPopups => _extensions?.Popups;

    internal PopupNode? PopupNode => _extensions?.PopupNode;

    /// <summary>Where the keyboard's input goes: this window, or the innermost of its open popups.</summary>
    private WindowHost KeyboardTarget() => _extensions is { } ext ? ext.KeyboardTarget(this) : this;

    /// <summary>
    /// Opens a popup for a node of <paramref name="owner"/>: builds the content, measures it, asks the platform for a
    /// surface of that size next to the anchor, and asks for the first frame. Returns <see langword="null"/> when the
    /// platform has no popups.
    /// </summary>
    internal static WindowHost? OpenPopup(WindowHost owner, PopupNode node)
    {
        IPlatformWindow ownerWindow = owner.Window;
        var description = new Window(string.Empty, node.Content) { Background = node.Options.Opaque ? null : Color.Transparent };
        var host = new WindowHost(owner._platform, description, node.DeclaringScope ?? owner._rootScope);
        var role = new OpenedPopup(host, owner, node);
        WindowExtensions ext = host.EnsureExtensions();
        ext.PopupRole = role;
        ext.Opener = node;
        host._direction = node.AnchorIsRightToLeft ? LayoutDirection.RightToLeft : LayoutDirection.LeftToRight;
        return role.Attach(ownerWindow) ? host : null;
    }

    /// <summary>
    /// A pointer event in the margin of one of this window's popups, already in this window's coordinates: handled as if
    /// the platform had delivered it here, except that a forwarded leave is ignored once the platform has delivered an
    /// event of its own since (the pointer went from the margin straight onto this window).
    /// </summary>
    internal void OnForwardedPointer(in PointerEvent pointerEvent)
    {
        WindowExtensions ext = EnsureExtensions();
        if (pointerEvent.Kind == PointerEventKind.Leave && !ext.PointerForwarded)
            return;
        ext.PointerForwarded = true;
        HandlePointer(pointerEvent);
    }

    /// <summary>The owner laid out again: moves the popup if its anchor moved.</summary>
    internal void UpdatePopupAnchor() => (_extensions?.PopupRole as OpenedPopup)?.UpdateAnchor();

    /// <summary>The owner's keyboard focus changed; a popup's nodes show focus as if it were its own.</summary>
    internal void OnOwnerFocusChanged(bool focused)
    {
        if (_closed)
            return;
        Input.OnFocusChanged(focused);
        _extensions?.OnFocusChanged(focused);
    }

    /// <summary>
    /// Starts this popup's closing animation if its root has an <c>.Exit(...)</c> style, motion is not reduced, and it
    /// has drawn at least one frame; returns whether the popup is now fading out and will invoke
    /// <paramref name="onFinished"/> after the animation ends.
    /// </summary>
    internal bool TryBeginPopupClose(Action<WindowHost> onFinished)
    {
        if (_closed || !IsShowing || _clock.ReducesMotion || RenderedFrames == 0 ||
            _root is not { } root || _extensions?.PopupRole is not OpenedPopup role || role.IsClosing)
            return false;
        if (root.StyleDataOrNull is not { Exit: not null, IsExiting: false })
            return false;

        role.BeginClosing(onFinished);
        RequestFrame();
        return true;
    }

    private void SchedulePopupClose(Action<WindowHost> onFinished)
    {
        if (_closed)
            return;
        // OnClosed nulls _root and _window; deferring past an active OnFrame prevents Layout/Paint from seeing null.
        if (_inFrame)
            _platform.Post(() => onFinished(this));
        else
            onFinished(this);
    }

    /// <summary>What a host does differently because it is a popup.</summary>
    private abstract class PopupRole(WindowHost owner, PopupNode node)
    {
        public WindowHost Owner { get; } = owner;

        public PopupNode Node { get; } = node;

        /// <summary>Whether the popup's content is currently mounting into a fresh popup surface.</summary>
        public virtual bool IsMountingContent => false;

        /// <summary>Lays the popup out: the content's size decides the surface's.</summary>
        public abstract void Layout();

        /// <summary>
        /// A pointer event on the surface: whether it fell in the margin, around the content, and went to the owner
        /// instead (so that what lies under the shadow can be hovered and pressed, and a press there dismisses as
        /// a press outside does).
        /// </summary>
        public abstract bool ForwardsPointer(in PointerEvent pointerEvent);

        /// <summary>A key event from the owner; an Escape the popup leaves unhandled dismisses it.</summary>
        public abstract bool OnKey(in KeyEvent keyEvent);

        /// <summary>The system asked to close the popup: a dismissal.</summary>
        public abstract void OnCloseRequested();

        /// <summary>The theme in effect where the popup is declared, and the owner's motion setting.</summary>
        public abstract Theme ResolveTheme();

        /// <summary>The platform placed the popup again (an adjustment, or a compositor's answer): the node reads where.</summary>
        public abstract void OnPlacementChanged();

        /// <summary>The popup closed: tells the owner's popup layer.</summary>
        public abstract void OnClosed();
    }

    private sealed class OpenedPopup(WindowHost host, WindowHost owner, PopupNode node) : PopupRole(owner, node), ISlottedAnimator
    {
        private PopupRequest _request; // What was last asked of the platform.
        private bool _forwarding;      // The pointer is in the margin: its events go to the owner.
        private bool _forwardedPress;  // A press that began in the margin is held.
        private bool _mountingContent; // Its content counts as added to a showing window so Enter styles play.
        private bool _closing;         // Playing its exit fade: input passes straight through to the owner.
        private Action<WindowHost>? _onFinished;
        private int _clockSlot = -1;

        public override bool IsMountingContent => _mountingContent;

        public bool IsClosing => _closing;

        int ISlottedAnimator.ClockSlot
        {
            get => _clockSlot;
            set => _clockSlot = value;
        }

        public void BeginClosing(Action<WindowHost> onFinished)
        {
            _closing = true;
            _onFinished = onFinished;
            // Drop semantic exposure before tearing down popup focus/input so the fading popup leaves the tree at once.
            host.CloseSemantics();
            host.UpdateHover(null);
            host.UpdateScrollIndicators(null);
            host.CancelPress();
            if (host._root is { } root)
                host.Input.OnSubtreeRemoving(root, parent: null);
            host.Input.UpdateCursor(null);
            // Defer BeginExit to the next frame's clock advance so the fade starts at that frame's timestamp, even after idle time.
            host._clock.Add(this);
        }

        bool IAnimator.Tick(TimeSpan now, bool reduceMotion)
        {
            Action<WindowHost>? onFinished = _onFinished;
            _onFinished = null;
            if (onFinished is null || host._closed)
                return false;
            if (reduceMotion || host._root is not { } root || root.StyleDataOrNull is not { Exit: not null } style)
            {
                host.SchedulePopupClose(onFinished);
                return false;
            }

            bool started = false;
            bool finishedSynchronously = false;
            if (!style.BeginExit(root.ThemeAt(), _ =>
            {
                if (!started)
                    finishedSynchronously = true;
                else
                    host.SchedulePopupClose(onFinished);
            }))
            {
                host.SchedulePopupClose(onFinished);
                return false;
            }

            started = true;
            if (finishedSynchronously)
                host.SchedulePopupClose(onFinished);
            return false;
        }

        public bool Attach(IPlatformWindow ownerWindow)
        {
            host._layout = new LayoutPass(host._platform.TextSystem, host);
            host._scale = Owner.Scale; // The owner's, until the popup's window reports its own: the content is measured before it exists.
            host._theme = ResolveTheme();
            host.UpdateTextSettings(); // The owner's text scale and interface font, before the content is laid out.
            host._clock.FrameNeeded = host.RequestFrame;

            Scope.Activation activation = host._rootScope.Enter();
            Node root;
            try
            {
                root = host._description.Content() ?? throw new InvalidOperationException("The popup's content was null.");
            }
            finally
            {
                Scope.Exit(activation);
            }

            host._root = root;
            _mountingContent = true;
            try
            {
                root.Mount(host);
            }
            finally
            {
                _mountingContent = false;
            }

            _request = Owner.Popups.RequestFor(Node, Measure());
            IPlatformPopup? window = ownerWindow.CreatePopup(_request, host);
            if (window is null)
            {
                host._root = null;
                root.Unmount();
                host._rootScope.Dispose();
                host._extensions = null;
                return false;
            }

            host._window = window;
            host._size = window.Size;
            if (window.Scale != host._scale)
                host.OnScaleChanged(window.Scale);
            if (window.PaintSink is { } sink)
            {
                host._sink = sink;
                host._paint = new PaintContext(sink, host) { Environment = host._paintEnvironment };
            }
            else
            {
                var textures = new TrackingRenderer(window.Renderer, host._damage);
                host._atlas = new GlyphAtlas(textures, host._platform.TextSystem);
                host._images = new ImageAtlas(textures, host.InvalidatePaint, host.RequestPaint); // Bitmap.Update renders the popup again.
                host._paint = new PaintContext(host._atlas, host._images, window.Renderer) { Environment = host._paintEnvironment };
            }
            if (!Node.Options.Opaque)
                host.SetMaterial(Node.Options.CreateMaterial?.Invoke(host));
            Node.OnPlaced(window.Placement);
            host.Input.Attach(window, host._platform);
            host.Input.InheritModality(Owner.Input);
            host.Input.OnFocusChanged(Owner.IsFocused);
            host._rootNeedsLayout = true;
            host._attached = true;
            host.AttachPopupSemantics(Owner, Node);
            Node.Options.Opened?.Invoke(host);
            host.RequestFrame();
            return true;
        }

        public override void Layout()
        {
            Node root = host._root!;
            if (!host._rootNeedsLayout && !root.NeedsLayout)
                return;
            Size content = Measure();
            if (content != _request.Size && host._window is IPlatformPopup popup)
            {
                _request = _request with { Size = content };
                popup.Place(_request); // May report a resize, which only marks the root again.
                Node.OnPlaced(popup.Placement);
            }

            host._rootNeedsLayout = false;
            float margin = _request.Margin;
            var inside = new Size(Math.Max(0, host._size.Width - 2 * margin), Math.Max(0, host._size.Height - 2 * margin));
            host._layout!.Run(root, Constraints.Tight(inside));
            root.SetPosition(new Point(margin, margin));
        }

        public void UpdateAnchor()
        {
            if (host._closed || _closing || host._window is not IPlatformPopup popup)
                return;
            PopupRequest request = Owner.Popups.RequestFor(Node, _request.Size);
            if (request == _request)
                return;
            if (Node.Options.MatchesAnchorWidth && request.Anchor.Width != _request.Anchor.Width)
            {
                host._rootNeedsLayout = true; // Measured again at the anchor's new width in the popup's next frame.
                host.RequestFrame();
            }

            _request = request;
            popup.Place(request);
            Node.OnPlaced(popup.Placement);
        }

        public override bool ForwardsPointer(in PointerEvent pointerEvent)
        {
            if (host._root is not { } root || Owner.IsClosed)
                return false;
            if (pointerEvent.Kind == PointerEventKind.Leave)
            {
                if (!_forwarding)
                    return _closing;
                _forwarding = false;
                Owner.OnForwardedPointer(pointerEvent);
                return true;
            }

            Point point = pointerEvent.Position;
            if (!_closing)
            {
                bool inside = point.X >= root.Position.X && point.Y >= root.Position.Y &&
                              point.X < root.Position.X + root.Size.Width && point.Y < root.Position.Y + root.Size.Height;

                // A press that began on the content keeps its events, wherever the pointer goes; one that began in the
                // margin went to the owner, and so does the rest of it.
                if (!_forwarding && (host._captured is not null || host._tracker is not null || host._extensions is { SwallowingPress: true }))
                    return false;
                if (inside && !(_forwarding && _forwardedPress))
                {
                    if (_forwarding)
                    {
                        _forwarding = false;
                        Owner.OnForwardedPointer(new PointerEvent(PointerEventKind.Leave, default, PointerButton.None));
                    }

                    return false;
                }
            }

            if (!_forwarding)
            {
                _forwarding = true;
                host.UpdateHover(null); // The pointer has left the content.
                host.UpdateScrollIndicators(null);
            }

            if (pointerEvent.Kind == PointerEventKind.Down)
                _forwardedPress = true;
            else if (pointerEvent.Kind is PointerEventKind.Up or PointerEventKind.Cancel)
                _forwardedPress = false;

            // Into the owner's coordinates: the content's placement there, scaled for a screen of another density.
            Rect placed = Node.Placement;
            float k = root.Size.Width > 0 && placed.Width > 0 ? placed.Width / root.Size.Width : 1;
            float margin = _request.Margin;
            Point moved = new(placed.X + (point.X - margin) * k, placed.Y + (point.Y - margin) * k);
            Owner.OnForwardedPointer(pointerEvent with { Position = moved });
            return true;
        }

        public override bool OnKey(in KeyEvent keyEvent)
        {
            if (host._closed || _closing)
                return false;
            if (host.Input.OnKey(keyEvent))
                return true;
            if (keyEvent.Kind == KeyEventKind.Down && keyEvent.Key.Named == NamedKey.Escape && Node.Options.LightDismiss)
            {
                Owner.Popups.Dismiss(host);
                return true;
            }

            return false;
        }

        public override void OnCloseRequested()
        {
            if (_closing)
            {
                host.Close();
                return;
            }

            Owner.Popups.Dismiss(host);
        }

        public override void OnPlacementChanged()
        {
            if (host._window is IPlatformPopup popup)
                Node.OnPlaced(popup.Placement);
        }

        public override Theme ResolveTheme()
        {
            host._clock.ReducesMotion = Owner._clock.ReducesMotion;
            host.ReducesTransparency = Owner.ReducesTransparency;
            return Node.ThemeAt();
        }

        public override void OnClosed() => Owner.OpenPopups?.OnPopupClosed(host);

        /// <summary>Measures the content with what it may grow to.</summary>
        private Size Measure()
        {
            Size max = Node.Options.MaxSize ?? new Size(float.PositiveInfinity, float.PositiveInfinity);
            float min = Node.Options.MatchesAnchorWidth ? Math.Min(max.Width, Node.AnchorBounds().Width) : 0;
            Node root = host._root!;
            host._layout!.Run(root, new Constraints(min, max.Width, 0, max.Height));
            return root.Size;
        }
    }
}

/// <summary>What a window host asks of its popups; implemented by <see cref="PopupLayer"/>.</summary>
internal abstract class WindowPopups
{
    /// <summary>Whether any popup of this window is open.</summary>
    public abstract bool HasOpen { get; }

    /// <summary>The open popups, in the order they opened.</summary>
    public abstract List<WindowHost> Open { get; } // A list, not an interface: interface calls over IReadOnlyList<T> keep about 14 KB.

    /// <summary>How many popups of this window are currently fading out.</summary>
    public virtual int ClosingCount => 0;

    /// <summary>The popups of this window currently fading out.</summary>
    public virtual List<WindowHost> Closing => WindowHost.EmptyPopups;

    /// <summary>After the window's layout: opens what is wanted, closes what is not, and moves popups after their anchors.</summary>
    public abstract void Update();

    /// <summary>A press in the window outside its popups: light-dismisses them; whether any went.</summary>
    public abstract bool DismissForPress();

    /// <summary>The innermost open popup of the window's chain.</summary>
    public abstract WindowHost KeyboardTarget();

    /// <summary>An unhandled Escape: dismisses the last opened light-dismissed popup, if any; whether one went.</summary>
    public abstract bool DismissOnEscape();

    /// <summary>The window gained or lost the keyboard focus.</summary>
    public abstract void OnFocusChanged(bool focused);

    /// <summary>The window's theme changed.</summary>
    public abstract void OnThemeChanged();

    /// <summary>Closes every open popup, the last opened first.</summary>
    public abstract void CloseAll();

    /// <summary>
    /// The window is being hidden: every open popup closes at once, the last opened first; a light-dismissed one as if
    /// the user had dismissed it, so that the application's state follows. The windows it declared stay open.
    /// </summary>
    public abstract void CloseForHiddenOwner();

    /// <summary>A popup of this window has gone, however it closed.</summary>
    public abstract void OnPopupClosed(WindowHost popup);
}
