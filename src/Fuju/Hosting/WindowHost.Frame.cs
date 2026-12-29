using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;

namespace Fuju;

/// <summary>A window's size, position and state, and its custom title bar.</summary>
public sealed partial class WindowHost
{
    /// <summary>
    /// The window as application code sees it (see <see cref="Fuju.AppWindow"/>), created the first time it is read; it
    /// is <see cref="Window.Control"/> when the description has one. A popup's is the one of the window that opened it.
    /// </summary>
    public AppWindow AppWindow
    {
        get
        {
            if (Owner is not null)
                return TopLevel.AppWindow;
            WindowExtensions ext = EnsureExtensions();
            if (ext.Control is { } existing)
                return existing.Window;
            var control = new AppWindow();
            if (_window is { } window && !_closed)
                control.Binding.Attach(this, window, _description.ToOptions());
            else
                ext.Control = control.Binding;
            return control;
        }
    }

    internal void AttachControl(AppWindow.ControlBinding binding) => EnsureExtensions().Control = binding;

    /// <summary>Who draws the title bar, as the window opened with.</summary>
    internal TitleBarStyle TitleBarStyle => _description.TitleBar;

    /// <summary>The platform window while the window is open.</summary>
    internal IPlatformWindow? PlatformWindow => _closed ? null : _window;

    /// <summary>
    /// Asks the platform to start moving the window with the pointer press in progress. When it takes the move the
    /// press ends on the core's side: no click follows, and the handlers under the pointer receive a pointer cancel,
    /// since the system sends no release for a press it took.
    /// </summary>
    internal bool BeginWindowDrag()
    {
        if (_closed || _window is null || !_window.BeginWindowDrag())
            return false;
        var cancel = new PointerEvent(PointerEventKind.Cancel, PointerPosition, PointerButton.None)
        {
            PointerType = (PointerType)_capturedPointerType,
            PointerId = _capturedPointerId,
            Modifiers = _pressModifiers,
        };
        CancelPress();
        if (_pointerEventDepth > 0)
            _pendingPointerCancel = cancel;
        else
            OnPointer(cancel);
        return true;
    }

    private bool _rendererReset;

    /// <summary>The number of renderer resets reported, for tests.</summary>
    internal int RendererResets { get; private set; }

    /// <inheritdoc/>
    /// <remarks>Only noted here (it may come from inside a render): the next frame writes the atlases again and repaints.</remarks>
    public void OnRendererReset()
    {
        if (_closed)
            return;
        RendererResets++;
        _rendererReset = true;
        _needsPaint = true;
        RequestFrame();
    }

    /// <inheritdoc/>
    public void OnEffectSupportChanged()
    {
        if (!_closed)
            InvalidatePaint();
    }

    /// <inheritdoc/>
    public void OnStateChanged(WindowState state)
    {
        if (_closed)
            return;
        _extensions?.OnStateChanged(state);
        OnMinimizedChanged(state);
    }

    /// <inheritdoc/>
    public void OnPlacementChanged()
    {
        if (!_closed)
            _extensions?.OnPlacementChanged();
    }

    /// <inheritdoc/>
    public void OnMoved()
    {
        if (!_closed)
            _extensions?.OnMoved();
    }

    /// <inheritdoc/>
    public void OnSafeAreaChanged()
    {
        if (_closed)
            return;
        _extensions?.OnSafeAreaChanged();
        if (Input.Focused is TextEditorNode editor)
            editor.RevealCaretAfterLayout(); // What is being typed stays in sight above a keyboard that came up.
        _rootNeedsLayout = true;
        if (SceneRendering.IsSupported && _sink is null)
            _sceneState?.Damage.InvalidateAll();
        _needsPaint = true;
        RequestFrame();
    }

    /// <inheritdoc/>
    /// <remarks>
    /// From the node under the point upwards: the first node marked with <c>.WindowDrag()</c> or <c>.WindowButton(...)</c>
    /// decides, unless a node below it reacts to the pointer or takes text, which keeps the point ordinary content.
    /// </remarks>
    public FrameHit HitTestFrame(Point position)
    {
        if (_closed || _description.TitleBar != TitleBarStyle.Custom || _root is null)
            return FrameHit.Client;
        for (Node? node = HitTest(position); node is not null; node = node.Parent)
        {
            FrameHit region = node.FrameRegion;
            if (region != FrameHit.Client)
                return region;
            if (node.InteractionState is { Click: not null } || node is ITextInputTarget || node.InteractionState?.Input is { KeyDown: not null } or { BehaviorKeyDown: not null })
                return FrameHit.Client;
        }

        return FrameHit.Client;
    }
}
