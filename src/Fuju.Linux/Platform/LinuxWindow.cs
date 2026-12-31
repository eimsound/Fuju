using Fuju.Graphics;
using Fuju.Input;
using Fuju.Linux.InputMethods;
using Fuju.Linux.Xkb;
using Fuju.Platform;
using Fuju.Wgpu;

namespace Fuju.Linux.Platform;

/// <summary>
/// What the Wayland and X11 windows share: geometry, the frame protocol, the exception boundary around every callback
/// into the core, and the path from a key press to text (the core first, then an input method or the compose table).
/// </summary>
/// <remarks>
/// <para>
/// <b>Frames.</b> <see cref="RequestFrame"/> marks the window. If the window system has no frame outstanding for it
/// (<see cref="IsThrottled"/> is false), the frame is delivered at the end of the current pass of the event loop;
/// otherwise when the backend calls <see cref="ReleaseThrottle"/> (a Wayland frame callback, an X11 Present
/// completion). Before each delivery the backend's <see cref="BeforeFrame"/> asks for the next such signal, so a window
/// that keeps requesting frames draws once per display refresh, and one that stops is not woken again.
/// </para>
/// <para>
/// <b>Delayed frames.</b> <see cref="RequestFrameAfter"/> arms a one-shot timerfd of the window's own on the event loop
/// (created with the first request, then reused) for an absolute time on <c>CLOCK_MONOTONIC</c>, the clock of the frame
/// timestamps; when it fires it calls <see cref="RequestFrame"/>. A later request re-arms it, a request of zero or less
/// cancels it and asks for a frame at once, and closing the window closes it. Requests allocate nothing once the timer
/// exists.
/// </para>
/// <para>
/// <b>Keys and text.</b> A press goes to <see cref="IWindowEvents.OnKey"/>. If the core leaves it unhandled and text
/// input is active, it goes to the backend's input method (<see cref="ForwardToInputMethod"/>: on X11, IBus or Fcitx
/// through IBus's D-Bus interface; Wayland has none here, as its compositor routes keys to its input method before the
/// application); if there is none or it does not take the key, to the compose table, whose sequences (dead keys, <c>Compose</c>)
/// become compositions, and otherwise the key's own text arrives through <see cref="IWindowEvents.OnTextInput"/>.
/// </para>
/// </remarks>
internal abstract partial class LinuxWindow : IPlatformWindow, ITextSource
{
    private TapCounter _taps;

    private bool _frameRequested;
    private bool _throttled;
    private bool _closed;
    private bool _disposed;
    private bool _compositionActive;
    private bool _platformComposition;
    private Size _size;
    private float _scale = 1;
    private PixelSize _pixelSize;
    private bool _focused;
    private bool _occluded;
    private CursorShape _cursor;
    private TextInputState _textInput;
    private TimerSource? _delayTimer;
    private WindowState _state;

    protected LinuxWindow(LinuxPlatform platform, IWindowEvents events)
    {
        Platform = platform;
        Events = events;
    }

    /// <summary>The platform that owns the window.</summary>
    public LinuxPlatform Platform { get; }

    /// <inheritdoc />
    public nint NativeHandle => _closed ? 0 : NativeId;

    /// <summary>The window's <c>wl_surface</c> (Wayland) or XID (X11), for <see cref="NativeHandle"/>.</summary>
    protected abstract nint NativeId { get; }

    /// <summary>The receiver of this window's events.</summary>
    public IWindowEvents Events { get; }

    /// <summary>The renderer, set by the backend once the surface exists; it reports a renderer reset (a new device after a loss) to the core.</summary>
    protected WgpuRenderer? WindowRenderer
    {
        get => _windowRenderer;
        set
        {
            _windowRenderer = value;
            if (value is not null)
                value.ContentsLost = OnRendererReset;
        }
    }

    private WgpuRenderer? _windowRenderer;

    private void OnRendererReset() => Events.OnRendererReset();

    /// <inheritdoc />
    public Size Size => _size;

    /// <inheritdoc />
    public float Scale => _scale;

    /// <inheritdoc />
    public PixelSize PixelSize => _pixelSize;

    /// <inheritdoc />
    public IRenderer Renderer => WindowRenderer ?? throw new InvalidOperationException("The window has no renderer.");

    /// <inheritdoc />
    public bool IsFocused => _focused;

    /// <inheritdoc />
    public WindowState State => _state;

    /// <inheritdoc />
    /// <remarks>
    /// On Wayland, while the compositor reports the toplevel <c>suspended</c> (<c>xdg_toplevel</c> version 6: the window
    /// is minimised, on another workspace, entirely covered, or the screen is locked, as the compositor judges). X11
    /// reports no occlusion: a window the window manager hides is reported minimised.
    /// </remarks>
    public bool IsOccluded => _occluded;

    /// <summary>The cursor last asked for.</summary>
    internal CursorShape Cursor => _cursor;

    /// <summary>The text input state last set.</summary>
    internal TextInputState TextInput => _textInput;

    /// <summary>Whether the window has closed.</summary>
    internal bool IsClosed => _closed;

    /// <summary>Whether a frame has been requested and not yet delivered.</summary>
    internal bool FrameRequested => _frameRequested;

    /// <summary>Whether the window system has a frame signal outstanding for this window.</summary>
    internal bool IsThrottled => _throttled;

    /// <summary>Whether a composition is shown (a compose sequence or an input method's preedit).</summary>
    internal bool IsComposing => _compositionActive;

    /// <summary>Whether the composition shown is an input method's preedit (not a compose sequence).</summary>
    internal bool IsInputMethodComposing => _compositionActive && !_platformComposition;

    /// <summary>How many frames this window was given, for tests.</summary>
    internal int FramesDelivered { get; private set; }

    /// <inheritdoc />
    public void RequestFrame()
    {
        if (_closed || _frameRequested)
            return;
        _frameRequested = true;
        if (!_throttled && !_held)
            Platform.QueueFrame(this);
    }

    private bool _held;

    /// <summary>
    /// Holds requested frames back while the window is hidden, or lets them through again: a held request is kept and
    /// delivered once the window shows.
    /// </summary>
    protected void HoldFrames(bool held)
    {
        _held = held;
        if (!held && _frameRequested && !_throttled && !_closed)
            Platform.QueueFrame(this);
    }

    /// <summary>Whether requested frames are held back because the window is hidden.</summary>
    internal bool FramesHeld => _held;

    /// <inheritdoc />
    /// <remarks>See the remarks of <see cref="LinuxWindow"/>.</remarks>
    public void RequestFrameAfter(TimeSpan delay)
    {
        if (_closed)
            return;
        if (delay <= TimeSpan.Zero)
        {
            _delayTimer?.Stop();
            RequestFrame();
            return;
        }
        // Ticks are 100 ns; the deadline is never earlier than asked (and a century at most, against overflow).
        long deadline = Interop.Libc.MonotonicNanoseconds() + Math.Min(delay.Ticks, 100L * 365 * TimeSpan.TicksPerDay) * 100;
        (_delayTimer ??= new TimerSource(Platform.Loop, _ => OnDelayElapsed())).StartAt(deadline);
    }

    /// <summary>Whether a delayed frame is pending, for tests.</summary>
    internal bool DelayedFramePending => _delayTimer?.IsRunning == true;

    private void OnDelayElapsed()
    {
        if (!_closed && !Platform.HasPendingError)
            RequestFrame();
    }

    /// <inheritdoc />
    /// <remarks><see cref="IWindowEvents.OnClosed"/> is called before this method returns.</remarks>
    public void Close()
    {
        if (_closed)
            return;
        ClosePopups(); // Children before their owner, as xdg-shell requires.
        _material?.Release(); // Before the surface or window it is attached to goes.
        _material = null;
        DestroyNative();
        Finish();
    }

    /// <summary>Closes the window if it is open and releases its native objects.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        Close();
        WindowRenderer?.Dispose();
        ReleaseNative();
    }

    /// <inheritdoc />
    public void SetCursor(CursorShape cursor)
    {
        if (_closed)
            return;
        _cursor = cursor;
        ApplyCursor(cursor);
    }

    /// <inheritdoc />
    public void SetTextInput(in TextInputState state)
    {
        if (_closed || RouteTextInput(state))
            return;
        ApplyOwnTextInput(state);
    }

    /// <summary>Applies a text-input state to this window's own input method and compose state.</summary>
    private void ApplyOwnTextInput(in TextInputState state)
    {
        bool wasActive = _textInput.IsActive;
        _textInput = state;
        if (wasActive && !state.IsActive)
            DiscardComposition();
        ApplyTextInput(state, wasActive);
    }

    // ---- Backend hooks ----

    /// <summary>Destroys the native window (and releases the renderer's surface first). Called once, by <see cref="Close"/>.</summary>
    protected abstract void DestroyNative();

    /// <summary>Releases what <see cref="DestroyNative"/> left (called by <see cref="Dispose"/>).</summary>
    protected virtual void ReleaseNative()
    {
    }

    /// <summary>Called before a frame is delivered: ask the window system for the next frame signal.</summary>
    protected abstract void BeforeFrame();

    /// <summary>
    /// Called after a frame was delivered, with whether the core presented an image in it. A backend whose frame
    /// signal only goes live with a commit makes it live here when nothing was presented.
    /// </summary>
    protected virtual void AfterFrame(bool presented)
    {
    }

    /// <summary>Shows a cursor shape (when the pointer is over the window).</summary>
    protected abstract void ApplyCursor(CursorShape cursor);

    /// <summary>Tells the input method about the text input state.</summary>
    protected abstract void ApplyTextInput(in TextInputState state, bool wasActive);

    /// <summary>
    /// Offers an unhandled key press (or any release) to an input method; returns whether it took it (its answer then
    /// arrives through the composition and text callbacks, possibly before this returns). The default: there is none.
    /// </summary>
    protected virtual bool ForwardToInputMethod(uint keycode, uint keysym, KeyModifiers modifiers, bool pressed) => false;

    /// <summary>Discards an input method's composition (text input stopped, focus lost).</summary>
    protected virtual void ResetInputMethod()
    {
    }

    // ---- For the backend ----

    /// <summary>Sets the geometry the window starts with, without reporting it.</summary>
    protected void InitializeGeometry(Size size, float scale, PixelSize pixelSize)
    {
        _size = size;
        _scale = scale;
        _pixelSize = pixelSize;
    }

    /// <summary>
    /// Applies new geometry: resizes the renderer's surface, then reports <see cref="IWindowEvents.OnResize"/> if
    /// anything changed. Returns whether it did.
    /// </summary>
    protected bool UpdateGeometry(Size size, float scale, PixelSize pixelSize)
    {
        if (_closed || (size == _size && scale == _scale && pixelSize == _pixelSize))
            return false;
        _size = size;
        _scale = scale;
        _pixelSize = pixelSize;
        if (LinuxAccessibility.IsSupported)
            _accessibility?.OnScaleChanged(scale);
        WindowRenderer?.Resize(pixelSize);
        if (Platform.HasPendingError)
            return true;
        try
        {
            Events.OnResize(size, scale);
        }
        catch (Exception e)
        {
            Platform.ReportCallbackError(e);
        }
        return true;
    }

    /// <summary>The window system has a frame signal outstanding; frames wait for <see cref="ReleaseThrottle"/>.</summary>
    protected void SetThrottled() => _throttled = true;

    /// <summary>The window system says the window may draw again: a waiting frame is queued.</summary>
    protected void ReleaseThrottle()
    {
        _throttled = false;
        if (_frameRequested && !_closed && !_held)
            Platform.QueueFrame(this);
    }

    /// <summary>Delivers a waiting frame now, outside the loop's pass (an X11 live resize must draw before acknowledging).</summary>
    protected void DeliverFrameNow()
    {
        if (_frameRequested && !_closed)
            DeliverFrame(LinuxPlatform.Now());
    }

    /// <summary>Delivers the requested frame; called by the platform's loop.</summary>
    internal void DeliverFrame(TimeSpan timestamp)
    {
        if (_closed || !_frameRequested || _held || Platform.HasPendingError)
            return;
        _frameRequested = false;
        BeforeFrame();
        FramesDelivered++;
        long presents = WindowRenderer?.Presents ?? 0;
        try
        {
            Events.OnFrame(timestamp);
        }
        catch (Exception e)
        {
            Platform.ReportCallbackError(e);
        }
        if (!_closed)
            AfterFrame(presented: (WindowRenderer?.Presents ?? 0) != presents);
    }

    /// <summary>The desktop's double-click time in milliseconds, or null where it reports none.</summary>
    protected virtual int? ReportedDoubleClickTime => Platform.DesktopDoubleClickTime;

    /// <summary>A finger on the window's content, from the display server (X11's touch events, Wayland's <c>wl_touch</c>).</summary>
    public void OnTouch(PointerEventKind kind, Point position, uint id, KeyModifiers modifiers)
    {
        // Neither X11 nor Wayland counts taps: a double tap is counted as Android counts it, so that it double-clicks.
        TimeSpan now = TimeSpan.FromTicks(Environment.TickCount64 * TimeSpan.TicksPerMillisecond);
        int clickCount = 0;
        switch (kind)
        {
            case PointerEventKind.Down:
                clickCount = _taps.Press(now, position, PointerType.Touch, PointerButton.Primary, new TapLimits
                {
                    // As GTK's click gesture and Qt's taps, which go by the desktop's double-click time for a finger too.
                    DoubleTapTimeout = TimeSpan.FromTicks((ReportedDoubleClickTime ?? 0) * TimeSpan.TicksPerMillisecond),
                    TouchSlop = Platform.DesktopDragThreshold ?? 0,
                });
                break;
            case PointerEventKind.Move:
                _taps.Move(position);
                break;
            case PointerEventKind.Up:
                clickCount = Math.Max(1, _taps.Release(now, PointerType.Touch, PointerButton.Primary));
                break;
            case PointerEventKind.Cancel:
                _taps.Cancel();
                break;
        }

        ReportPointer(new PointerEvent(kind, position, kind is PointerEventKind.Down or PointerEventKind.Up ? PointerButton.Primary : PointerButton.None)
        {
            ClickCount = clickCount,
            Modifiers = modifiers,
            PointerType = PointerType.Touch,
            PointerId = id,
        });
    }

    /// <summary>Reports a pointer event.</summary>
    protected void ReportPointer(in PointerEvent pointerEvent)
    {
        if (_closed || Platform.HasPendingError)
            return;
        try
        {
            Events.OnPointer(pointerEvent with { Time = Platform.InputTime });
        }
        catch (Exception e)
        {
            Platform.ReportCallbackError(e);
        }
    }

    /// <summary>Reports a scroll event.</summary>
    /// <summary>A touchpad's pinch over the window's content, as the compositor recognised it.</summary>
    public void ReportPinch(in PinchEvent pinchEvent)
    {
        if (_closed || Platform.HasPendingError)
            return;
        try
        {
            Events.OnPinch(pinchEvent with { Time = Platform.InputTime });
        }
        catch (Exception e)
        {
            Platform.ReportCallbackError(e);
        }
    }

    protected void ReportScroll(in ScrollEvent scrollEvent)
    {
        if (_closed || Platform.HasPendingError)
            return;
        try
        {
            Events.OnScroll(scrollEvent with { Time = Platform.InputTime });
        }
        catch (Exception e)
        {
            Platform.ReportCallbackError(e);
        }
    }

    /// <summary>Reports that the user asked to close the window.</summary>
    protected void ReportCloseRequested()
    {
        if (_closed || Platform.HasPendingError)
            return;
        try
        {
            Events.OnCloseRequested();
        }
        catch (Exception e)
        {
            Platform.ReportCallbackError(e);
        }
    }

    /// <summary>Sets the state the window starts with, without reporting it.</summary>
    protected void InitializeState(WindowState state) => _state = state;

    /// <summary>Sets whether the window starts occluded, without reporting it.</summary>
    protected void InitializeOcclusion(bool occluded) => _occluded = occluded;

    /// <summary>Records a change of the window's occlusion and reports it through <see cref="IWindowEvents.OnOcclusionChanged"/>.</summary>
    protected void ReportOcclusion(bool occluded)
    {
        if (_closed || occluded == _occluded)
            return;
        _occluded = occluded;
        if (Platform.HasPendingError)
            return;
        try
        {
            Events.OnOcclusionChanged(occluded);
        }
        catch (Exception e)
        {
            Platform.ReportCallbackError(e);
        }
    }

    /// <summary>Records a change of the window's state and reports it through <see cref="IWindowEvents.OnStateChanged"/>.</summary>
    protected void ReportState(WindowState state)
    {
        if (_closed || state == _state)
            return;
        _state = state;
        if (Platform.HasPendingError)
            return;
        try
        {
            Events.OnStateChanged(state);
        }
        catch (Exception e)
        {
            Platform.ReportCallbackError(e);
        }
    }

    /// <summary>Reports that the window moved (<see cref="IWindowEvents.OnMoved"/>).</summary>
    protected void ReportMoved()
    {
        if (_closed || Platform.HasPendingError)
            return;
        try
        {
            Events.OnMoved();
        }
        catch (Exception e)
        {
            Platform.ReportCallbackError(e);
        }
    }

    /// <summary>Asks the core what a point of a custom title bar is (<see cref="IWindowEvents.HitTestFrame"/>).</summary>
    protected FrameHit HitTestFrame(Point position)
    {
        if (_closed || Platform.HasPendingError)
            return FrameHit.Client;
        try
        {
            return Events.HitTestFrame(position);
        }
        catch (Exception e)
        {
            Platform.ReportCallbackError(e);
            return FrameHit.Client;
        }
    }

    /// <summary>For a popup: the platform placed it again by itself (<see cref="IWindowEvents.OnPlacementChanged"/>).</summary>
    protected void ReportPlacementChanged()
    {
        if (_closed || Platform.HasPendingError)
            return;
        try
        {
            Events.OnPlacementChanged();
        }
        catch (Exception e)
        {
            Platform.ReportCallbackError(e);
        }
    }

    /// <summary>Reports a pointer event that ends a press without a click: the system took the pointer (a window move).</summary>
    protected void ReportPointerCancel(Point position) =>
        ReportPointer(new PointerEvent(PointerEventKind.Cancel, position, PointerButton.None));

    /// <summary>Reports that the user asked to close the window (a custom title bar's close button).</summary>
    protected void RequestClose() => ReportCloseRequested();

    /// <summary>Records a focus change and reports it; a composition in progress is discarded on losing focus.</summary>
    protected void ReportFocus(bool focused)
    {
        if (_closed || focused == _focused)
            return;
        _focused = focused;
        if (!focused)
            DiscardComposition();
        if (Platform.HasPendingError)
            return;
        try
        {
            if (LinuxAccessibility.IsSupported)
                _accessibility?.OnFocusChanged(focused);
            Events.OnFocusChanged(focused);
        }
        catch (Exception e)
        {
            Platform.ReportCallbackError(e);
        }
    }

    /// <summary>Reports a key release (never offered to the text path).</summary>
    protected void ReportKeyRelease(in KeyEvent keyEvent, uint keycode, uint keysym, XkbKeyboard keyboard)
    {
        if (_closed || Platform.HasPendingError)
            return;
        try
        {
            Events.OnKey(keyEvent);
        }
        catch (Exception e)
        {
            Platform.ReportCallbackError(e);
            return;
        }
        // Input methods follow presses and releases (some engines act on releases, Shift alone for instance).
        if (_textInput.IsActive && !_platformComposition && !_closed)
            ForwardToInputMethod(keycode, keysym, keyEvent.Modifiers, false);
    }

    /// <summary>
    /// A key press or repeat: the core first; unhandled presses go on to the input method or the compose table and
    /// then become text while text input is active.
    /// </summary>
    protected void ReportKeyPress(in KeyEvent keyEvent, uint keycode, uint keysym, XkbKeyboard keyboard)
    {
        if (_closed || Platform.HasPendingError)
            return;

        // While a composition is shown, keys go to whoever composes (the input method or the compose table) without
        // being reported, as the contract has it.
        bool handled = false;
        if (!_compositionActive)
        {
            try
            {
                handled = Events.OnKey(keyEvent);
            }
            catch (Exception e)
            {
                Platform.ReportCallbackError(e);
                return;
            }
        }
        if (handled || _closed || !_textInput.IsActive || Platform.HasPendingError)
            return;

        if (!_platformComposition && ForwardToInputMethod(keycode, keysym, keyEvent.Modifiers, true))
            return;
        if (_closed || !_textInput.IsActive || Platform.HasPendingError)
            return;

        switch (keyboard.Compose(keycode))
        {
            case ComposeResult.Composing:
                UpdateComposition(keyboard.ComposingText, keyboard.ComposingText.Length, 0, platform: true);
                return;
            case ComposeResult.Composed:
                CommitText(keyboard.ComposedText);
                return;
            case ComposeResult.Cancelled:
                if (_compositionActive && _platformComposition)
                    EndComposition();
                return;
        }

        ReadOnlySpan<char> text = keyboard.Text(keycode);
        if (text.Length > 0)
            ReportText(text);
    }

    /// <summary>
    /// A key an input method sends back to the application (IBus's <c>ForwardKeyEvent</c>): reported through
    /// <see cref="IWindowEvents.OnKey"/> unless <paramref name="reported"/> says the core has already seen it, and if
    /// the core leaves a press unhandled while text input is active, its <paramref name="text"/> is typed. It never goes
    /// back to the input method or through the compose table.
    /// </summary>
    protected void ReportForwardedKey(in KeyEvent keyEvent, bool reported, ReadOnlySpan<char> text)
    {
        if (_closed || Platform.HasPendingError)
            return;
        bool handled = false;
        if (!reported)
        {
            try
            {
                handled = Events.OnKey(keyEvent);
            }
            catch (Exception e)
            {
                Platform.ReportCallbackError(e);
                return;
            }
        }
        if (!handled && keyEvent.Kind == KeyEventKind.Down && text.Length > 0 && _textInput.IsActive && !_closed)
            ReportText(text);
    }

    /// <summary>Reports committed text; ends a composition in progress after it, as the contract orders them.</summary>
    protected void CommitText(ReadOnlySpan<char> text)
    {
        bool composing = _compositionActive;
        if (text.Length > 0)
            ReportText(text);
        if (composing)
            EndComposition();
    }

    /// <summary>Starts or updates a composition.</summary>
    /// <param name="text">The whole composition.</param>
    /// <param name="selectionStart">Caret or selection start, in UTF-16 code units.</param>
    /// <param name="selectionLength">Selection length.</param>
    /// <param name="platform">Whether the composition is the platform's own compose sequence (rather than an input method's).</param>
    /// <param name="clauses">The clauses the input method marks, if it marks any (IBus); then the overload with clauses is called.</param>
    protected void UpdateComposition(ReadOnlySpan<char> text, int selectionStart, int selectionLength, bool platform, ReadOnlySpan<CompositionClause> clauses = default)
    {
        if (_closed || Platform.HasPendingError)
            return;
        if (text.Length == 0)
        {
            if (_compositionActive)
                EndComposition();
            return;
        }
        try
        {
            if (!_compositionActive)
            {
                _compositionActive = true;
                _platformComposition = platform;
                Events.OnCompositionStart();
            }
            selectionStart = Math.Clamp(selectionStart, 0, text.Length);
            selectionLength = Math.Clamp(selectionLength, 0, text.Length - selectionStart);
            if (_closed)
                return;
            if (clauses.IsEmpty)
                Events.OnCompositionUpdate(text, selectionStart, selectionLength);
            else
                Events.OnCompositionUpdate(text, selectionStart, selectionLength, clauses);
        }
        catch (Exception e)
        {
            Platform.ReportCallbackError(e);
        }
    }

    /// <summary>Ends a composition (accepted text has been reported before, or it was cancelled).</summary>
    protected void EndComposition()
    {
        if (!_compositionActive)
            return;
        _compositionActive = false;
        _platformComposition = false;
        if (_closed || Platform.HasPendingError)
            return;
        try
        {
            Events.OnCompositionEnd();
        }
        catch (Exception e)
        {
            Platform.ReportCallbackError(e);
        }
    }

    /// <summary>The keyboard focus moved away or text input stopped: a composition vanishes without being reported.</summary>
    protected virtual void DiscardComposition()
    {
        _compositionActive = false;
        _platformComposition = false;
        ResetInputMethod();
        ComposeKeyboard?.ResetCompose();
    }

    /// <summary>The keyboard whose compose state belongs to this window while it has focus.</summary>
    protected virtual XkbKeyboard? ComposeKeyboard => null;

    /// <summary>Reports text through <see cref="IWindowEvents.OnTextInput"/>.</summary>
    protected void ReportText(ReadOnlySpan<char> text)
    {
        if (_closed || Platform.HasPendingError)
            return;
        try
        {
            Events.OnTextInput(text);
        }
        catch (Exception e)
        {
            Platform.ReportCallbackError(e);
        }
    }

    /// <summary>Reads the focused element's text for the input method (<see cref="IWindowEvents.ReadText"/>); empty once closed.</summary>
    public string ReadText(int start, int length)
    {
        if (_closed || Platform.HasPendingError || length <= 0)
            return "";
        try
        {
            return Events.ReadText(start, length);
        }
        catch (Exception e)
        {
            Platform.ReportCallbackError(e);
            return "";
        }
    }

    /// <summary>
    /// The input method deletes or replaces a range of the focused element's text (<see cref="IWindowEvents.OnTextReplace"/>).
    /// The caller has ended its composition first.
    /// </summary>
    internal void ReplaceText(int start, int length, ReadOnlySpan<char> text)
    {
        if (_closed || Platform.HasPendingError)
            return;
        try
        {
            Events.OnTextReplace(start, length, text);
        }
        catch (Exception e)
        {
            Platform.ReportCallbackError(e);
        }
    }

    /// <summary>Marks the window closed and reports <see cref="IWindowEvents.OnClosed"/>, once.</summary>
    protected void Finish()
    {
        if (_closed)
            return;
        _closed = true;
        _frameRequested = false;
        _delayTimer?.Dispose();
        _delayTimer = null;
        _popupLink?.Detach();
        try
        {
            Events.OnClosed();
        }
        catch (Exception e)
        {
            Platform.ReportCallbackError(e);
        }
        finally
        {
            Platform.OnWindowClosed(this);
        }
    }
}
