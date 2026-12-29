using Fuju.Platform;

namespace Fuju;

/// <summary>
/// A desktop window that exists while a condition holds. Created with <see cref="UI.ShowWindow"/>.
/// </summary>
/// <remarks>
/// <para>
/// The node is a fragment without children: it takes no space and paints nothing in the window that declares it. The
/// window has its own tree (built in a scope nested in the one that declared it, each time it opens), focus, theme and
/// renderer surface. It closes when the condition stops holding, when the node leaves the tree (its scope is
/// disposed) and when the window that declares it closes, so the main window takes every window it declared with it.
/// </para>
/// <para>
/// When the user closes it (and <see cref="Window.CanClose"/> allows), it closes at once and the node calls its
/// <c>closed</c> callback, so that the application updates the state its condition reads; until the condition stops
/// holding and holds again, it stays closed.
/// </para>
/// <para>
/// Where the system gives the application one window (an iPhone, an Android phone showing one application:
/// <see cref="WindowHost.CanOpenWindows"/> is <see langword="false"/>) it does not open.
/// </para>
/// </remarks>
public sealed class WindowNode : Node
{
    private readonly Func<bool> _when;
    private readonly Action? _closed;
    private readonly Scope? _owner;
    private Action<WindowHost>? _onClosed;
    private bool _wanted;
    private bool _dismissed;
    private bool _closing;

    internal WindowNode(Func<bool> when, Window window, Action? closed)
    {
        ArgumentNullException.ThrowIfNull(when);
        ArgumentNullException.ThrowIfNull(window);
        _when = when;
        _closed = closed;
        Description = window;
        _owner = Scope.Current;
        MarkAsFragment();
        new Condition(this).Run();
    }

    /// <summary>What the window is.</summary>
    public Window Description { get; }

    /// <summary>Whether the window is open now.</summary>
    public bool IsOpen => Opened is not null;

    /// <summary>The window's host while it is open, else <see langword="null"/>.</summary>
    public WindowHost? Window => Opened;

    internal WindowHost? Opened { get; private set; }

    internal bool Wanted => _wanted && !_dismissed;

    /// <summary>Opens the window from the declaring window's frame.</summary>
    internal void Open(IPlatform platform, WindowHost declaring)
    {
        WindowHost host = WindowHost.OpenDeclared(platform, Description, _owner ?? declaring.RootScope, this);
        Opened = host;
        host.Closed += _onClosed ??= OnClosed;
    }

    /// <summary>Closes the window because its condition stopped holding or the node left the tree.</summary>
    internal void Close()
    {
        if (Opened is not { } host)
            return;
        _closing = true;
        try
        {
            host.Close();
        }
        finally
        {
            _closing = false;
        }
    }

    private void OnClosed(WindowHost host)
    {
        host.Closed -= _onClosed;
        if (Opened == host)
            Opened = null;
        if (_closing)
            return;
        _dismissed = true; // The user closed it.
        _closed?.Invoke();
    }

    /// <inheritdoc/>
    protected override void OnMount() => Host?.Popups.Declare(this);

    /// <inheritdoc/>
    protected override void OnUnmount() => Host?.Popups.Forget(this);

    private void Update()
    {
        bool wanted = _when();
        if (!wanted)
            _dismissed = false;
        if (wanted == _wanted)
            return;
        _wanted = wanted;
        Host?.Popups.Changed();
    }

    private sealed class Condition(WindowNode node) : Computation
    {
        private protected override void Execute() => node.Update();
    }
}

public abstract partial class Node
{
    /// <summary>What the node is to the system in a window with a custom title bar.</summary>
    internal FrameHit FrameRegion
    {
        get => _extras?.FrameRegion ?? FrameHit.Client;
        set => Extras.FrameRegion = value;
    }
}

public static partial class Modifiers
{
    /// <summary>
    /// Marks the node as the window's drag area, in a window with a custom title bar
    /// (<see cref="Window.TitleBar"/>): pressing it moves the window, double-clicking it maximises or restores it, and
    /// the system's snapping and window menu work there. Clickable or text-taking nodes inside it stay ordinary
    /// content. To move the window from a press that may also be a click, see <see cref="AppWindow.BeginWindowDrag"/>.
    /// </summary>
    public static T WindowDrag<T>(this T node)
        where T : Node
    {
        node.FrameRegion = FrameHit.Caption;
        return node;
    }

    /// <summary>
    /// Marks the node as one of the window's buttons, in a window with a custom title bar: the system gives it the
    /// button's behaviour (on Windows 11, hovering the maximise button opens snap layouts), and the node draws it; it
    /// still receives pointer moves for its hover look.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="button"><see cref="FrameHit.MinimizeButton"/>, <see cref="FrameHit.MaximizeButton"/> or <see cref="FrameHit.CloseButton"/>.</param>
    public static T WindowButton<T>(this T node, FrameHit button)
        where T : Node
    {
        if (button is not (FrameHit.MinimizeButton or FrameHit.MaximizeButton or FrameHit.CloseButton))
            throw new ArgumentOutOfRangeException(nameof(button), "Not a window button.");
        node.FrameRegion = button;
        return node;
    }
}
