using Fuju.Graphics;
using Fuju.Platform;

namespace Fuju.Testing;

/// <summary>
/// A window of a <see cref="TestPlatform"/>: it records what the core asks for (frames, the cursor, the text input
/// state) and delivers the platform's events when the test calls its methods. Like a real platform window it sizes
/// its renderer's surface itself, before it reports a resize.
/// </summary>
/// <remarks>
/// The event methods here are raw: each delivers one event and nothing else (no frame, no posted work). For input
/// by intent (click this node, type this text) and for running the window until it is idle, use <see cref="UITest"/>.
/// </remarks>
public partial class TestWindow : IPlatformWindow
{
    private readonly TestRenderer? _renderer;
    private readonly RecordingPaintSink? _sink;

    internal TestWindow(WindowOptions options, IWindowEvents events, float scale, TimeSpan frameInterval, TestRenderer renderer)
    {
        FrameInterval = frameInterval;
        Options = options;
        Events = events;
        _renderer = renderer;
        Size = options.Size;
        Scale = scale;
        PixelSize = PixelSizeOf(Size, scale);
        renderer.SurfaceSize = PixelSize;
        RecordOpeningFeatures(options);
    }

    internal TestWindow(WindowOptions options, IWindowEvents events, float scale, TimeSpan frameInterval, RecordingPaintSink sink)
    {
        FrameInterval = frameInterval;
        Options = options;
        Events = events;
        _sink = sink;
        Size = options.Size;
        Scale = scale;
        PixelSize = PixelSizeOf(Size, scale);
        RecordOpeningFeatures(options);
    }

    /// <summary>What the core asked for when it created the window.</summary>
    public WindowOptions Options { get; }

    /// <summary>The core's side of the window (a <see cref="WindowHost"/> for windows the core opens).</summary>
    public IWindowEvents Events { get; }

    /// <summary>The window's renderer, when it renders scenes.</summary>
    public TestRenderer TestRenderer => _renderer ?? throw new NotSupportedException("This window paints into a sink and has no renderer.");

    /// <summary>The window's recording paint sink, when <see cref="TestOptions.PaintsIntoSink"/> is <see langword="true"/>.</summary>
    public RecordingPaintSink? RecordingSink => _sink;

    /// <summary>
    /// The native text fields the window created: with <see cref="TestOptions.NativeTextFields"/> and
    /// <see cref="TestOptions.PaintsIntoSink"/> both on, the platform's windows and popups provide them
    /// (<see cref="IPlatformNativeTextFields"/>); otherwise the list stays empty.
    /// </summary>
    public List<TestNativeTextField> NativeTextFields { get; } = [];

    private protected TestNativeTextField AddNativeTextField(INativeTextFieldClient client)
    {
        ArgumentNullException.ThrowIfNull(client);
        var field = new TestNativeTextField(client);
        NativeTextFields.Add(field);
        return field;
    }

    /// <inheritdoc/>
    public IRenderer Renderer => _renderer ?? throw new NotSupportedException("This window paints into a sink and has no renderer.");

    /// <inheritdoc/>
    public IPaintSink? PaintSink => _sink;

    private protected bool HasPresentedFrame => _sink is not null ? _sink.FrameCount > 0 : _renderer!.LastScene is not null;

    private protected void SyncRendererSurfaceSize()
    {
        if (_renderer is not null)
            _renderer.SurfaceSize = PixelSize;
    }

    /// <inheritdoc/>
    public Size Size { get; private protected set; }

    /// <inheritdoc/>
    public float Scale { get; private protected set; }

    /// <inheritdoc/>
    public PixelSize PixelSize { get; private protected set; }

    /// <inheritdoc/>
    public Edges SafeAreaInsets { get; private set; }

    /// <inheritdoc/>
    public Edges KeyboardInsets { get; private set; }

    /// <summary>Updates <see cref="SafeAreaInsets"/> and raises <see cref="IWindowEvents.OnSafeAreaChanged"/> when changed.</summary>
    public void SetSafeAreaInsets(Edges insets)
    {
        if (SafeAreaInsets == insets)
            return;
        SafeAreaInsets = insets;
        Events.OnSafeAreaChanged();
    }

    /// <summary>Updates <see cref="KeyboardInsets"/> and raises <see cref="IWindowEvents.OnSafeAreaChanged"/> when changed.</summary>
    public void SetKeyboardInsets(Edges insets)
    {
        if (KeyboardInsets == insets)
            return;
        KeyboardInsets = insets;
        Events.OnSafeAreaChanged();
    }

    /// <summary>How far <see cref="Frame()"/> moves <see cref="Now"/>: one display refresh (<see cref="TestOptions.FrameInterval"/>).</summary>
    public TimeSpan FrameInterval { get; set; }

    /// <summary>The timestamp of the frames this window delivers; moved by <see cref="Frame()"/> and <see cref="UITest.AdvanceTime"/>.</summary>
    public TimeSpan Now { get; private set; }

    /// <summary>Whether a frame has been requested and not yet delivered.</summary>
    public bool FramePending { get; private set; }

    /// <summary>How many times the core asked for a frame while none was pending.</summary>
    public int FrameRequests { get; private set; }

    /// <summary>The number of frames delivered.</summary>
    public int FramesDelivered { get; private set; }

    /// <summary>Whether the window has closed.</summary>
    public bool IsClosed { get; private set; }

    /// <summary>Whether the core has disposed the window.</summary>
    public bool IsDisposed { get; private set; }

    /// <inheritdoc/>
    public bool IsFocused { get; private protected set; } = true;

    /// <summary>The cursor the core last set.</summary>
    public CursorShape Cursor { get; private set; }

    /// <summary>How many times the core set the cursor.</summary>
    public int CursorChanges { get; private set; }

    /// <summary>The text input state the core last set (whether text input is active, the caret's rectangle).</summary>
    public TextInputState TextInput { get; private set; }

    /// <summary>How many times the core set the text input state.</summary>
    public int TextInputChanges { get; private set; }

    /// <summary>How many times the core asked for the on-screen keyboard (<see cref="IPlatformWindow.ShowSoftKeyboard"/>).</summary>
    public int SoftKeyboardRequests { get; private set; }

    /// <inheritdoc/>
    public void RequestFrame()
    {
        if (FramePending)
            return;
        FramePending = true;
        FrameRequests++;
    }

    /// <summary>When a delayed frame is due (<see cref="IPlatformWindow.RequestFrameAfter(TimeSpan)"/>), on the frame clock; <see langword="null"/> if none is.</summary>
    public TimeSpan? DelayedFrameAt { get; private set; }

    /// <inheritdoc/>
    /// <remarks>
    /// The frame is delivered when time reaches it: <see cref="Wait"/>, <see cref="UITest.AdvanceTime"/>. As on macOS and
    /// Windows, a later request replaces one still pending, whether it is earlier or later.
    /// </remarks>
    public void RequestFrameAfter(TimeSpan delay) => DelayedFrameAt = Now + (delay < TimeSpan.Zero ? TimeSpan.Zero : delay);

    /// <inheritdoc/>
    /// <remarks>The test's clock: <see cref="Now"/>, which moves only when the test lets time pass.</remarks>
    TimeSpan? IPlatformWindow.FrameClockNow => Now;

    /// <summary>How many times the core asked for a long press's feedback (<see cref="IPlatformWindow.PerformLongPressFeedback"/>).</summary>
    public int LongPressFeedbacks { get; private set; }

    /// <inheritdoc/>
    public void PerformLongPressFeedback() => LongPressFeedbacks++;

    /// <summary>What the core last said the content needs from the display (<see cref="IPlatformWindow.SetFrameRateHint"/>).</summary>
    public FrameRateCategory FrameRateCategory { get; private set; }

    /// <summary>The content's frames a second with <see cref="FrameRateCategory"/> <see cref="FrameRateCategory.Content"/>.</summary>
    public float FrameRateFps { get; private set; }

    /// <inheritdoc/>
    public void SetFrameRateHint(FrameRateCategory category, float framesPerSecond)
    {
        FrameRateCategory = category;
        FrameRateFps = framesPerSecond;
    }

    /// <summary>
    /// Simulates a lost device: the renderer's textures lose their contents (<see cref="TestRenderer.LoseContents"/>) and
    /// the window reports it (<see cref="IWindowEvents.OnRendererReset"/>), as a platform does after its renderer moved
    /// to a new device. The core writes everything it draws again in the next frame.
    /// </summary>
    public void SimulateRendererReset()
    {
        _renderer?.LoseContents();
        Events.OnRendererReset();
    }

    /// <summary>
    /// As <see cref="SimulateRendererReset"/>, but at the renderer's next texture upload, in the middle of whatever frame
    /// makes it: the rest of that frame draws from textures the core has not written again yet.
    /// </summary>
    public void SimulateRendererResetAtNextUpload() => TestRenderer.BeforeNextUpdate = SimulateRendererReset;

    /// <summary>
    /// Lets time pass: delivers pending frames, then every delayed frame that falls due within
    /// <paramref name="duration"/>, at its moment, with the frames that follow it, then moves the clock to the end.
    /// </summary>
    public void Wait(TimeSpan duration, int limit = 400)
    {
        Settle(limit);
        TimeSpan end = Now + duration;
        while (DelayedFrameAt is { } due && due <= end)
        {
            DelayedFrameAt = null;
            if (due > Now)
                Now = due - FrameInterval; // Frame() adds one interval.
            FramePending = true;
            Settle(limit);
        }

        if (Now < end)
            Now = end;
    }

    /// <summary>Turns a delayed frame that is due by <see cref="Now"/> into a pending one; returns whether it did.</summary>
    internal bool PromoteDueFrame()
    {
        if (DelayedFrameAt is not { } due || due > Now)
            return false;
        DelayedFrameAt = null;
        RequestFrame();
        return true;
    }

    /// <summary>
    /// Delivers the pending frame, if there is one, as the next display refresh: <see cref="FrameInterval"/> after the
    /// last. Returns whether one was delivered (time does not move otherwise).
    /// </summary>
    public bool Frame() => FramePending && Frame(FrameInterval);

    /// <summary>
    /// Delivers the pending frame, if there is one, at the time of the last, so that running animations do not
    /// advance: for comparing a frame with a full repaint of the same state.
    /// </summary>
    public bool FrameAtSameTime()
    {
        if (!FramePending)
            return false;
        FramePending = false;
        FramesDelivered++;
        Events.OnFrame(Now);
        return true;
    }

    /// <summary>Moves <see cref="Now"/> forward and delivers the pending frame, if there is one.</summary>
    public bool Frame(TimeSpan advance)
    {
        if (advance.Ticks < 0) throw new ArgumentOutOfRangeException(nameof(advance), "Must not be negative."); // Not ThrowIfLessThan: FUJU0206.
        Now += advance;
        return FrameAtSameTime();
    }

    /// <summary>Moves <see cref="Now"/> forward without delivering anything.</summary>
    internal void AdvanceNow(TimeSpan by) => Now += by;

    /// <summary>
    /// Delivers frames, each <see cref="FrameInterval"/> after the one before, until none is pending; returns how many
    /// were delivered.
    /// </summary>
    /// <exception cref="InvalidOperationException">The window still asks for frames after <paramref name="limit"/>.</exception>
    public int Settle(int limit = 10)
    {
        int frames = 0;
        while (FramePending)
        {
            if (++frames > limit)
                throw new InvalidOperationException("The window kept requesting frames.");
            Frame();
        }

        return frames;
    }

    /// <summary>Resizes the surface and then reports the change, as a platform does.</summary>
    public void Resize(Size size, float scale)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(scale);
        Size = size;
        Scale = scale;
        PixelSize = PixelSizeOf(size, scale);
        SyncRendererSurfaceSize();
        Events.OnResize(size, scale);
    }

    /// <summary>Delivers a pointer event.</summary>
    public void Pointer(in PointerEvent pointerEvent) => Events.OnPointer(pointerEvent);

    /// <summary>Moves the pointer to a point in logical window coordinates.</summary>
    public void Move(Point point, KeyModifiers modifiers = KeyModifiers.None) =>
        Pointer(new PointerEvent(PointerEventKind.Move, point, PointerButton.None) { Modifiers = modifiers });

    /// <summary>Presses a pointer button at a point.</summary>
    public void Down(Point point, PointerButton button = PointerButton.Primary, int clickCount = 1, KeyModifiers modifiers = KeyModifiers.None) =>
        Pointer(new PointerEvent(PointerEventKind.Down, point, button) { ClickCount = clickCount, Modifiers = modifiers });

    /// <summary>Releases a pointer button at a point.</summary>
    public void Up(Point point, PointerButton button = PointerButton.Primary, int clickCount = 1, KeyModifiers modifiers = KeyModifiers.None) =>
        Pointer(new PointerEvent(PointerEventKind.Up, point, button) { ClickCount = clickCount, Modifiers = modifiers });

    /// <summary>The pointer leaves the window.</summary>
    public void Leave() => Pointer(new PointerEvent(PointerEventKind.Leave, default, PointerButton.None));

    /// <summary>Moves to a point, presses and releases the primary button there.</summary>
    public void Click(Point point)
    {
        Move(point);
        Down(point);
        Up(point);
    }

    /// <summary>
    /// A finger lands at a point. Each finger down at the same time has its own <paramref name="id"/>, kept until it lifts;
    /// <paramref name="tapCount"/> is its place in a series of taps, as the platform counts them (2 for the second tap of a
    /// double tap).
    /// </summary>
    public void TouchDown(Point point, uint id = 1, int tapCount = 1) =>
        Pointer(new PointerEvent(PointerEventKind.Down, point, PointerButton.Primary) { ClickCount = tapCount, PointerType = PointerType.Touch, PointerId = id });

    /// <summary>A finger that is down moves to a point.</summary>
    public void TouchMove(Point point, uint id = 1) =>
        Pointer(new PointerEvent(PointerEventKind.Move, point, PointerButton.None) { PointerType = PointerType.Touch, PointerId = id });

    /// <summary>A finger lifts at a point.</summary>
    public void TouchUp(Point point, uint id = 1, int tapCount = 1) =>
        Pointer(new PointerEvent(PointerEventKind.Up, point, PointerButton.Primary) { ClickCount = tapCount, PointerType = PointerType.Touch, PointerId = id });

    /// <summary>The system takes a finger away (it became a system gesture): what it began ends without a tap.</summary>
    public void TouchCancel(Point point, uint id = 1) =>
        Pointer(new PointerEvent(PointerEventKind.Cancel, point, PointerButton.Primary) { PointerType = PointerType.Touch, PointerId = id });

    /// <summary>Delivers a trackpad's pinch, as a system that recognises one reports it.</summary>
    public void Pinch(in PinchEvent pinchEvent) => Events.OnPinch(pinchEvent);

    /// <summary>Delivers a scroll (wheel or touchpad) event.</summary>
    public void Scroll(in ScrollEvent scrollEvent) => Events.OnScroll(scrollEvent);

    /// <summary>
    /// Scrolls by a delta in logical pixels at a point. Precise by default, as a trackpad reports, so the delta applies
    /// at once; a wheel notch (<paramref name="precise"/> false) glides over several frames.
    /// </summary>
    public void Scroll(Point point, float deltaX, float deltaY, bool precise = true) =>
        Events.OnScroll(new ScrollEvent(point, deltaX, deltaY) { IsPrecise = precise });

    /// <summary>Delivers a key event; returns whether the core handled it.</summary>
    public bool Key(in KeyEvent keyEvent)
    {
        KeyEvent outer = _keyEvent;
        bool outerInterpreted = _keyInterpreted, outerDelivering = _keyDelivering;
        _keyEvent = keyEvent;
        _keyInterpreted = false;
        _keyDelivering = true;
        try
        {
            return Events.OnKey(keyEvent);
        }
        finally
        {
            _keyEvent = outer;
            _keyInterpreted = outerInterpreted;
            _keyDelivering = outerDelivering;
        }
    }

    /// <summary>Presses a key; returns whether the core handled it.</summary>
    public bool KeyDown(Key key, KeyModifiers modifiers = KeyModifiers.None, bool repeat = false) =>
        Key(new KeyEvent(KeyEventKind.Down, KeyCodes.Of(key), key, modifiers, repeat));

    private KeyEvent _keyEvent;
    private bool _keyInterpreted;
    private bool _keyDelivering;

    /// <inheritdoc/>
    /// <remarks>
    /// With <see cref="TestOptions.InterpretsKeys"/>, a press being delivered while text input is active becomes the
    /// commands of AppKit's standard key bindings, sent through <see cref="IWindowEvents.OnTextCommand"/>, once per press.
    /// A popup passes the call to its owner, whose window its presses arrive through.
    /// </remarks>
    public bool InterpretKey()
    {
        if (this is TestPopup popup)
            return popup.Owner.InterpretKey();
        if (Platform is not { InterpretsKeys: true } || !_keyDelivering || _keyEvent.Kind != KeyEventKind.Down || _keyInterpreted || !TextInput.IsActive)
            return false;
        _keyInterpreted = true;
        SystemKeyBindings.Interpret(_keyEvent, Events);
        return true;
    }

    /// <summary>Releases a key; returns whether the core handled it.</summary>
    public bool KeyUp(Key key, KeyModifiers modifiers = KeyModifiers.None) =>
        Events.OnKey(new KeyEvent(KeyEventKind.Up, KeyCodes.Of(key), key, modifiers));

    /// <summary>Presses and releases a key; returns whether the press was handled.</summary>
    public bool Press(Key key, KeyModifiers modifiers = KeyModifiers.None)
    {
        bool handled = KeyDown(key, modifiers);
        KeyUp(key, modifiers);
        return handled;
    }

    /// <summary>Presses <c>Tab</c>, or <c>Shift+Tab</c>; returns whether it was handled.</summary>
    public bool Tab(bool backward = false) => Press(Fuju.Key.Tab, backward ? KeyModifiers.Shift : KeyModifiers.None);

    /// <summary>Delivers committed text, as typing or an input method does.</summary>
    public void Type(string text) => Events.OnTextInput(text);

    /// <summary>Starts an input method composition.</summary>
    public void CompositionStart() => Events.OnCompositionStart();

    /// <summary>Updates the composition's text and selection.</summary>
    public void CompositionUpdate(string text, int selectionStart, int selectionLength) =>
        Events.OnCompositionUpdate(text, selectionStart, selectionLength);

    /// <summary>Ends the composition (the committed text arrives through <see cref="Type"/>).</summary>
    public void CompositionEnd() => Events.OnCompositionEnd();

    /// <summary>The window gains or loses keyboard focus.</summary>
    public void SetFocused(bool focused)
    {
        IsFocused = focused;
        Events.OnFocusChanged(focused);
    }

    /// <inheritdoc/>
    public bool IsOccluded { get; private set; }

    /// <summary>
    /// The system reports that nothing of the window can be seen (covered, on another desktop, its application in the
    /// background), or that it can be seen again, as its notice would: the core has done what the change asks before this
    /// returns. Raw: nothing else runs; see <see cref="UITest.WindowOccluded"/>.
    /// </summary>
    public void SetOccluded(bool occluded)
    {
        if (IsOccluded == occluded)
            return;
        IsOccluded = occluded;
        Events.OnOcclusionChanged(occluded);
    }

    /// <summary>The user asks to close the window (its close button).</summary>
    public void RequestClose() => Events.OnCloseRequested();

    /// <inheritdoc/>
    public void SetCursor(CursorShape cursor)
    {
        Cursor = cursor;
        CursorChanges++;
    }

    /// <inheritdoc/>
    public void SetTextInput(in TextInputState state)
    {
        TextInput = state;
        TextInputChanges++;
    }

    /// <inheritdoc/>
    public void ShowSoftKeyboard() => SoftKeyboardRequests++;

    /// <inheritdoc/>
    public virtual void Close()
    {
        if (IsClosed)
            return;
        for (int i = Popups.Count - 1; i >= 0; i--)
            Popups[i].Close(); // Child popups close before their owner, as on a real platform.
        IsClosed = true;
        Events.OnClosed();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (IsDisposed)
            return;
        IsDisposed = true;
        _renderer?.Dispose();
    }

    private protected static PixelSize PixelSizeOf(Size size, float scale) =>
        new((int)MathF.Round(size.Width * scale), (int)MathF.Round(size.Height * scale));
}

/// <summary>A test window that provides native text fields, opened when <see cref="TestOptions.NativeTextFields"/> asks for them.</summary>
internal sealed class NativeTextFieldTestWindow(WindowOptions options, IWindowEvents events, float scale, TimeSpan frameInterval, RecordingPaintSink sink)
    : TestWindow(options, events, scale, frameInterval, sink), IPlatformNativeTextFields
{
    public IPlatformNativeTextField? CreateTextField(INativeTextFieldClient client) => AddNativeTextField(client);
}
