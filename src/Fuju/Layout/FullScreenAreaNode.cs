using Fuju.Graphics;
using Fuju.Input;
using Fuju.Theming;

namespace Fuju;

public static partial class UI
{
    /// <summary>
    /// Content that can fill the whole screen and come back to its place: an image viewer, a canvas, a chart, a
    /// presentation. While <paramref name="isFullScreen"/> holds, the content is laid out over the whole window, above the
    /// rest of the page, and the window is full screen; when it no longer does, the content is back where it was and the
    /// window is as it was before.
    /// </summary>
    /// <example>
    /// <code>
    /// FullScreenArea(() =&gt; Presenting, v =&gt; Presenting = v,
    ///     Column(new Slide(), Button("Full screen", () =&gt; Presenting = !Presenting)))
    /// </code>
    /// </example>
    /// <param name="isFullScreen">Whether the content fills the screen; tracked.</param>
    /// <param name="setFullScreen">
    /// Writes a new value, usually to the state it was read from. Called with <see langword="false"/> when the user leaves
    /// full screen (<c>Esc</c>, the system's own way out) and when the area leaves the tree while it is full screen.
    /// </param>
    /// <param name="content">The content. It is built once and moves between its place and the screen with all its state.</param>
    /// <remarks>
    /// <para>
    /// The content is not built again and never leaves the window's tree: scrolling, focus, bindings, running animations
    /// and native views inside it go on. It inherits the same theme, language, direction, text settings and provided values
    /// in both places. The place it left keeps its size. In full screen it gets the whole window, edge to edge, over the
    /// theme's window background: keep what must stay readable clear of a notch with a padding of <see cref="AppWindow.SafeAreaInsets"/>.
    /// </para>
    /// <para>
    /// Everything behind it is out of reach of the pointer, of <c>Tab</c> and of assistive technologies. Focus outside the
    /// content is given up and comes back afterwards. Dialogs, menus and toasts show above it, and take <c>Esc</c> first. An
    /// area inside another, or a second one in the window, goes above the first, and leaving it uncovers the first.
    /// </para>
    /// <para>
    /// A window that was full screen already stays full screen afterwards. Where the window cannot be full screen (a
    /// browser that refuses it, a system without it) the content fills the window all the same. In a popup the area does
    /// nothing and writes <see langword="false"/> back. On a touch screen there is no <c>Esc</c>: put a way out in the
    /// content.
    /// </para>
    /// </remarks>
    public static FullScreenAreaNode FullScreenArea(Func<bool> isFullScreen, Action<bool> setFullScreen, Node content)
    {
        ArgumentNullException.ThrowIfNull(isFullScreen);
        ArgumentNullException.ThrowIfNull(setFullScreen);
        ArgumentNullException.ThrowIfNull(content);
        return new FullScreenAreaNode(isFullScreen, setFullScreen, content);
    }
}

/// <summary>Content that can fill the whole screen; see <see cref="UI.FullScreenArea"/>.</summary>
public sealed class FullScreenAreaNode : Layout
{
    private readonly Action<bool> _setFullScreen;
    private readonly Node _content;
    private bool _wanted;
    private Stage? _stage;
    private Size _placeSize;
    private Node? _focusBefore;

    internal FullScreenAreaNode(Func<bool> isFullScreen, Action<bool> setFullScreen, Node content)
    {
        _setFullScreen = setFullScreen;
        _content = content;
        AddChild(content);
        Binding<bool>.Start(this, isFullScreen, static (n, v) => ((FullScreenAreaNode)n).OnWanted(v));
    }

    /// <summary>Whether the content fills the window now.</summary>
    public bool IsFullScreen => _stage is not null;

    /// <summary>
    /// Whether a node is behind content that fills its window. Nothing of the node can be seen then: a component that puts
    /// a native view over its place in the window, which Fuju's painting cannot cover, hides the view while this holds.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <remarks>Read it in <see cref="WindowExtension.OnAfterPaint"/>, where the view is placed. It is not tracked.</remarks>
    public static bool Covers(Node node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return node.Host is { } host && host.GetExtension(FullScreenAreas.Slot) is { } areas && areas.Covers(node);
    }

    /// <summary>What the content is on while it fills the window.</summary>
    internal Node? Backing => _stage;

    private void OnWanted(bool wanted)
    {
        _wanted = wanted;
        if (!IsMounted)
            return; // Entered as it is mounted.
        if (wanted)
            Enter();
        else
            Leave();
    }

    private void Enter()
    {
        if (_stage is not null || Host is not { } host)
            return;
        if (host.IsPopup)
        {
            WriteBackLater(host);
            return;
        }

        host.OnSubtreeMoving(_content);
        Node? focused = host.Input.Focused;
        bool focusInside = focused is not null && _content.IsAncestorOrSelf(focused);
        var stage = new Stage(this);
        GiveUpChild(0);
        stage.Take(_content);
        _stage = stage;
        host.Overlays.ShowAtOrigin(stage, this);
        if (focused is not null && !focusInside && host.FocusRoot == stage)
        {
            _focusBefore = focused;
            host.Input.ClearFocus();
        }

        FullScreenAreas.Of(host).Enter(this);
    }

    private void Leave()
    {
        if (_stage is not { } stage || Host is not { } host)
            return;
        host.OnSubtreeMoving(_content);
        BringBack(stage);
        host.Overlays.Remove(stage);
        MarkDescendantsPaintDirty();
        InvalidatePaint();

        Node? before = _focusBefore;
        _focusBefore = null;
        if (before is { IsMounted: true } && before.Host == host && host.Input.Focused is null)
            before.Focus(FocusOrigin.Program, preventScroll: true);
        host.GetExtension(FullScreenAreas.Slot)?.Leave(this);
    }

    private void BringBack(Stage stage)
    {
        stage.GiveUpChild(0);
        AdoptChild(_content);
        _stage = null;
    }

    /// <summary>The user left full screen: the application is told, and its state brings the content back.</summary>
    internal void WriteBack() => Handlers.Invoke(this, _setFullScreen, false);

    /// <summary>As <see cref="WriteBack"/>, once what runs now (a mount, an unmount, a binding) is over.</summary>
    private void WriteBackLater(WindowHost host)
    {
        Action<bool> write = _setFullScreen;
        host.Platform.Post(() => write(false));
    }

    /// <inheritdoc/>
    protected override void OnMount()
    {
        base.OnMount();
        if (_wanted)
            Enter();
    }

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        if (_stage is { } stage && Host is { } host)
        {
            // Taken back first, so that the content is unmounted as part of the area and is there if the area comes back.
            if (_content.IsMounted)
                host.OnRootRemoving(_content);
            BringBack(stage);
            _content.Unmount();
            host.Overlays.Remove(stage);
            _focusBefore = null;
            host.GetExtension(FullScreenAreas.Slot)?.Leave(this);
            if (!host.IsClosed)
                WriteBackLater(host);
        }

        base.OnUnmount();
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        if (children.Count == 0)
            return constraints.Constrain(_placeSize); // The place the content left.
        LayoutChild child = children[0];
        _placeSize = child.Measure(constraints);
        child.Place(0, 0);
        return _placeSize;
    }

    /// <summary>What holds the content over the window: an overlay's root that stands, for what it inherits, where the area is.</summary>
    internal sealed class Stage : Layout
    {
        private readonly FullScreenAreaNode _area;
        private Color? _foreground;

        public Stage(FullScreenAreaNode area)
        {
            _area = area;
            InheritsTextFromOrigin = true;
            Follow();
        }

        public void Take(Node content)
        {
            AdoptChild(content);
            MarkDescendantsPaintDirty();
        }

        /// <summary>Takes from the area's place what an overlay does not inherit by itself: the text colour, and whether it is enabled.</summary>
        public void Follow()
        {
            IsEnabled = _area.IsEffectivelyEnabled;
            Color? foreground = _area.StatedForeground(_area.EffectiveTheme);
            if (foreground == _foreground)
                return;
            _foreground = foreground;
            MarkDescendantsPaintDirty();
            InvalidatePaint();
        }

        protected override Size Arrange(LayoutChildren children, Constraints constraints)
        {
            Size size = new(constraints.MaxWidth, constraints.MaxHeight);
            for (int i = 0; i < children.Count; i++)
            {
                LayoutChild child = children[i];
                child.Measure(Constraints.Tight(size));
                child.Place(0, 0);
            }

            return size;
        }

        /// <summary>The window's background without the material behind it, which would show the page the content covers.</summary>
        protected override void PaintContent(PaintContext context)
        {
            Color background = Host!.PaintEnvironment.Theme.Get(ThemeColors.WindowBackground);
            context.FillRect(new Rect(0, 0, Bounds.Width, Bounds.Height), background.WithAlpha(1));
        }

        protected internal override void PaintChildren(PaintContext context)
        {
            if (_foreground is not { } foreground)
            {
                base.PaintChildren(context);
                return;
            }

            Styling.PaintEnvironment environment = Host!.PaintEnvironment;
            Styling.PaintEnvironment.Saved saved = environment.Save();
            environment.Foreground = foreground;
            environment.HasForeground = true;
            base.PaintChildren(context);
            environment.Restore(saved);
        }
    }
}

/// <summary>A window's areas in full screen, and the window's state they share.</summary>
internal sealed class FullScreenAreas : WindowExtension
{
    internal static readonly WindowExtensionSlot<FullScreenAreas> Slot = new();
    private readonly WindowHost _host;
    private readonly List<FullScreenAreaNode> _areas = [];
    private byte _before; // The WindowState to go back to.
    private bool _changed; // The areas made the window full screen, and it goes back with the last of them.
    private bool _reached; // The window has been full screen since the first area entered.

    private FullScreenAreas(WindowHost host)
    {
        _host = host;
        host.Overlays.Escape = LeaveTopmost;
    }

    public static FullScreenAreas Of(WindowHost host) => host.GetOrCreateExtension(Slot, static h => new FullScreenAreas(h));

    public void Enter(FullScreenAreaNode area)
    {
        _areas.Add(area);
        if (_areas.Count > 1)
            return;
        AppWindow window = _host.AppWindow;
        WindowState state = window.UntrackedState;
        _reached = state == WindowState.FullScreen;
        _changed = !_reached;
        if (!_changed)
            return;
        _before = (byte)(state == WindowState.Maximized ? WindowState.Maximized : WindowState.Normal);
        window.State = WindowState.FullScreen;
    }

    public void Leave(FullScreenAreaNode area)
    {
        if (!_areas.Remove(area) || _areas.Count > 0 || !_changed)
            return;
        _changed = false;
        if (!_host.IsClosed && _host.AppWindow is { UntrackedState: WindowState.FullScreen } window)
            window.State = (WindowState)_before;
    }

    /// <summary>
    /// The system or the application took the window out of full screen: the areas go with it. A state reported before the
    /// window was ever full screen is a refusal, or a step on the way there, and leaves the content over the window.
    /// </summary>
    public override void OnStateChanged(WindowState state)
    {
        if (_areas.Count == 0 || state == WindowState.Minimized)
            return;
        if (state == WindowState.FullScreen)
        {
            _reached = true;
            return;
        }

        if (!_reached)
            return;
        _reached = false;
        _changed = false;
        for (int i = _areas.Count - 1; i >= 0; i--)
        {
            if (i < _areas.Count)
                _areas[i].WriteBack();
        }
    }

    public override void OnAfterLayout()
    {
        for (int i = 0; i < _areas.Count; i++)
            (_areas[i].Backing as FullScreenAreaNode.Stage)?.Follow();
    }

    public bool Covers(Node node)
    {
        ReadOnlySpan<Node> roots = _host.OverlayRoots;
        int top = -1;
        for (int i = 0; i < _areas.Count; i++)
        {
            if (_areas[i].Backing is { } backing)
                top = Math.Max(top, roots.IndexOf(backing));
        }

        if (top < 0)
            return false;
        Node root = node;
        while (root.Parent is { } parent)
            root = parent;
        return roots.IndexOf(root) < top; // The page's own root is in no overlay: -1.
    }

    /// <summary>An <c>Esc</c> nothing handled: the topmost area leaves, unless something modal is above it.</summary>
    private bool LeaveTopmost()
    {
        Node? top = _host.FocusRoot;
        for (int i = _areas.Count - 1; i >= 0; i--)
        {
            if (_areas[i].Backing is { } backing && backing == top)
            {
                _areas[i].WriteBack();
                return true;
            }
        }

        return false;
    }
}
