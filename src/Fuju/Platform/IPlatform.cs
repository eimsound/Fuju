using Fuju.Graphics;
using Fuju.Typography;

namespace Fuju.Platform;

/// <summary>What an application asks for when it opens a window.</summary>
public readonly struct WindowOptions : IEquatable<WindowOptions>
{
    /// <summary>Creates window options.</summary>
    /// <param name="Title">The window title.</param>
    /// <param name="Size">The initial content size, in logical pixels.</param>
    public WindowOptions(string Title, Size Size)
    {
        this.Title = Title;
        this.Size = Size;
    }

    /// <summary>The window title; empty in the default value.</summary>
    public string Title { get => field ?? ""; init; }

    /// <summary>The initial content size, in logical pixels.</summary>
    public Size Size { get; init; }

    /// <summary>
    /// Opens the window without making it the active window: it appears, but the keyboard focus stays
    /// where it is. The default, <see langword="false"/>, is what an application's windows want: a
    /// window the user has just opened is the one they type into.
    /// </summary>
    public bool ShowInactive { get; init; }

    // The window features below are data a platform may read, but it applies them only through ApplyFeatures: setting
    // one adds a small request object, and only an application that sets a feature creates its object, so Native AOT
    // drops a platform's code for every feature the application does not use.
    private readonly Size _minSize, _maxSize;
    private readonly Point? _position;
    private readonly WindowState _state;
    private readonly bool _alwaysOnTop;
    private readonly string? _placementKey;
    private readonly TitleBarStyle _titleBar;
    private readonly Backdrop _backdrop;
    private readonly Point _windowButtonsOffset;
    private readonly bool _hidden;
    private readonly WindowFeature? _features;

    /// <summary>The smallest content size the user may resize the window to, in logical pixels; zero in a direction for no limit.</summary>
    public Size MinSize
    {
        get => _minSize;
        init
        {
            _minSize = value;
            _features = new WindowFeature.SizeLimits(_features);
        }
    }

    /// <summary>The largest content size the user may resize the window to, in logical pixels; zero in a direction for no limit.</summary>
    public Size MaxSize
    {
        get => _maxSize;
        init
        {
            _maxSize = value;
            _features = new WindowFeature.SizeLimits(_features);
        }
    }

    /// <summary>
    /// Where the window's content opens: its top-left corner in logical pixels from the top-left corner of the primary
    /// screen's work area, at that screen's scale. <see langword="null"/> (the default) centres the window on the screen the
    /// system chooses. A position off every screen is moved onto the nearest one.
    /// </summary>
    public Point? Position
    {
        get => _position;
        init
        {
            _position = value;
            if (value is not null)
                _features = new WindowFeature.InitialPosition(_features);
        }
    }

    /// <summary>How the window opens: normally, maximised, minimised or full screen.</summary>
    public WindowState State
    {
        get => _state;
        init
        {
            _state = value;
            if (value != WindowState.Normal)
                _features = new WindowFeature.InitialState(_features);
        }
    }

    /// <summary>Whether the window stays above windows that are not.</summary>
    public bool AlwaysOnTop
    {
        get => _alwaysOnTop;
        init
        {
            _alwaysOnTop = value;
            if (value)
                _features = new WindowFeature.AlwaysOnTop(_features);
        }
    }

    /// <summary>
    /// A name under which the platform remembers the window's position, size and state across runs, or
    /// <see langword="null"/> to remember nothing. A remembered placement wins over <see cref="Size"/>,
    /// <see cref="Position"/> and <see cref="State"/>, except that a window remembered minimised opens normally. Each
    /// platform says where it keeps it.
    /// </summary>
    public string? PlacementKey
    {
        get => _placementKey;
        init
        {
            _placementKey = value;
            if (value is not null)
                _features = new WindowFeature.Placement(_features);
        }
    }

    /// <summary>Who draws the title bar.</summary>
    public TitleBarStyle TitleBar
    {
        get => _titleBar;
        init
        {
            _titleBar = value;
            if (value == TitleBarStyle.Custom)
                _features = new WindowFeature.CustomTitleBar(_features);
        }
    }

    /// <summary>What shows behind the content where it does not paint.</summary>
    public Backdrop Backdrop
    {
        get => _backdrop;
        init
        {
            _backdrop = value;
            if (!value.IsSolid)
                _features = new WindowFeature.Backdrop(_features);
        }
    }

    /// <summary>
    /// With a custom title bar (<see cref="TitleBar"/>), how far the system's own window buttons move from where the
    /// system puts them, in logical pixels: <see cref="Point.X"/> inward from the edge they sit at, <see cref="Point.Y"/>
    /// downward. Zero (the default) leaves them where they are. Only macOS keeps its own buttons in a custom title bar;
    /// elsewhere the setting does nothing.
    /// </summary>
    public Point WindowButtonsOffset
    {
        get => _windowButtonsOffset;
        init
        {
            _windowButtonsOffset = value;
            if (value != default)
                _features = new WindowFeature.WindowButtonsOffset(_features);
        }
    }

    /// <summary>
    /// Opens the window hidden: it is created, its content is built and it is open, but the system does not show it
    /// until the core asks (<see cref="IPlatformWindow.SetVisible"/> or <see cref="IPlatformWindow.Activate"/>). The state
    /// and remembered placement it opens with apply when it is first shown. <see langword="false"/> (the default) shows
    /// it at once.
    /// </summary>
    public bool Hidden
    {
        get => _hidden;
        init
        {
            _hidden = value;
            if (value)
                _features = new WindowFeature.InitialHidden(_features);
        }
    }

    /// <summary>
    /// Applies the window features these options ask for (size limits, position, state, always on top, remembered
    /// placement, custom title bar, backdrop, window buttons offset, opening hidden) to a window being created, through
    /// <paramref name="target"/>: each feature that was set calls its member once, in the order custom title bar,
    /// backdrop, size limits, position, always on top, placement, state, window buttons offset, hidden. A platform calls it once,
    /// after creating its native window and before showing it.
    /// </summary>
    /// <param name="target">The platform window being created.</param>
    public void ApplyFeatures(IWindowFeatureTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        for (int order = 0; order < WindowFeature.Orders; order++)
        {
            for (WindowFeature? feature = _features; feature is not null; feature = feature.Next)
            {
                if (feature.Order == order && !feature.IsRepeatedBefore(_features))
                    feature.Apply(this, target);
            }
        }
    }

    /// <summary>Attaches host-side extensions requested by the window options (such as non-solid backdrop material tracking).</summary>
    internal void AttachExtensions(WindowHost host)
    {
        for (WindowFeature? feature = _features; feature is not null; feature = feature.Next)
        {
            if (!feature.IsRepeatedBefore(_features))
                feature.AttachExtension(host, this);
        }
    }

    /// <inheritdoc/>
    public bool Equals(WindowOptions other) =>
        string.Equals(Title, other.Title, StringComparison.Ordinal) && Size.Equals(other.Size) && ShowInactive == other.ShowInactive &&
        MinSize == other.MinSize && MaxSize == other.MaxSize && Nullable.Equals(Position, other.Position) && State == other.State &&
        AlwaysOnTop == other.AlwaysOnTop && string.Equals(PlacementKey, other.PlacementKey, StringComparison.Ordinal) &&
        TitleBar == other.TitleBar && Backdrop == other.Backdrop && WindowButtonsOffset == other.WindowButtonsOffset &&
        Hidden == other.Hidden;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is WindowOptions other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(
        HashCode.Combine(Title is null ? 0 : string.GetHashCode(Title, StringComparison.Ordinal), Size, ShowInactive, MinSize, MaxSize, Position),
        (int)State, AlwaysOnTop, PlacementKey is null ? 0 : string.GetHashCode(PlacementKey, StringComparison.Ordinal), (int)TitleBar, Backdrop,
        WindowButtonsOffset, Hidden);

    /// <summary>Whether two sets of options are equal.</summary>
    public static bool operator ==(WindowOptions left, WindowOptions right) => left.Equals(right);

    /// <summary>Whether two sets of options differ.</summary>
    public static bool operator !=(WindowOptions left, WindowOptions right) => !left.Equals(right);
}

/// <summary>The kind of a pointer event.</summary>
public enum PointerEventKind : byte
{
    /// <summary>The pointer moved.</summary>
    Move,

    /// <summary>A button was pressed.</summary>
    Down,

    /// <summary>A button was released.</summary>
    Up,

    /// <summary>The pointer left the window.</summary>
    Leave,

    /// <summary>
    /// The system took the pointer away (a touch turned into a system gesture, say): any press it began
    /// ends without a click.
    /// </summary>
    Cancel,
}

/// <summary>The kind of device behind a pointer.</summary>
public enum PointerType : byte
{
    /// <summary>A mouse or trackpad.</summary>
    Mouse,

    /// <summary>A finger on a touch screen.</summary>
    Touch,

    /// <summary>A pen or stylus.</summary>
    Pen,
}

/// <summary>A pointer button.</summary>
public enum PointerButton : byte
{
    /// <summary>No button; used for moves.</summary>
    None,

    /// <summary>The primary button.</summary>
    Primary,

    /// <summary>The secondary button.</summary>
    Secondary,

    /// <summary>The middle button.</summary>
    Middle,
}

/// <summary>A pointer event delivered to a window.</summary>
public readonly struct PointerEvent : IEquatable<PointerEvent>
{
    /// <summary>Creates a pointer event.</summary>
    /// <param name="Kind">What happened.</param>
    /// <param name="Position">Where, in logical pixels relative to the top-left of the window's content.</param>
    /// <param name="Button">The button involved, for presses and releases.</param>
    public PointerEvent(PointerEventKind Kind, Point Position, PointerButton Button)
    {
        this.Kind = Kind;
        this.Position = Position;
        this.Button = Button;
    }

    /// <summary>What happened.</summary>
    public PointerEventKind Kind { get; init; }

    /// <summary>Where, in logical pixels relative to the top-left of the window's content.</summary>
    public Point Position { get; init; }

    /// <summary>The button involved, for presses and releases.</summary>
    public PointerButton Button { get; init; }

    /// <summary>
    /// For a press, its position in a series of presses in quick succession at about the same place,
    /// counted by the system's rules: 1 for a single click, 2 for the press of a double click, and so on.
    /// The release that ends a press carries the same count. Zero for other events.
    /// </summary>
    public int ClickCount { get; init; }

    /// <summary>The modifiers held.</summary>
    public KeyModifiers Modifiers { get; init; }

    /// <summary>The kind of device.</summary>
    public PointerType PointerType { get; init; }

    /// <summary>
    /// Distinguishes pointers that are down at the same time: each touch has its own identifier for as
    /// long as it lasts. Zero for the mouse.
    /// </summary>
    public uint PointerId { get; init; }

    /// <summary>
    /// When the system says the event happened, on the clock of the timestamps <see cref="IWindowEvents.OnFrame"/> gives
    /// (<see cref="IPlatformWindow.FrameClockNow"/>), or zero where the platform does not say: the window then takes
    /// the moment it handles the event. A drag's and a fling's velocity is measured between these times, so a platform
    /// that gives the system's own keeps it steady when events are delivered late or in bursts.
    /// </summary>
    public TimeSpan Time
    {
        get => new(_timeTicks);
        init => _timeTicks = value.Ticks;
    }

    private readonly long _timeTicks; // Not a TimeSpan: a struct's TimeSpan field keeps its formatting in a Native AOT executable.

    /// <inheritdoc/>
    public bool Equals(PointerEvent other) =>
        Kind == other.Kind && Position.Equals(other.Position) && Button == other.Button && ClickCount == other.ClickCount &&
        Modifiers == other.Modifiers && PointerType == other.PointerType && PointerId == other.PointerId && _timeTicks == other._timeTicks;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is PointerEvent other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine((int)Kind, Position, (int)Button, ClickCount, (int)Modifiers, (int)PointerType, PointerId, _timeTicks);

    /// <summary>Whether two events are equal.</summary>
    public static bool operator ==(PointerEvent left, PointerEvent right) => left.Equals(right);

    /// <summary>Whether two events differ.</summary>
    public static bool operator !=(PointerEvent left, PointerEvent right) => !left.Equals(right);
}

/// <summary>
/// The callbacks through which a platform drives a window. The core implements this; platforms call it.
/// </summary>
/// <remarks>
/// <para>
/// On every platform the operating system owns the event loop and decides when frames happen,
/// so the platform layer is callback-driven rather than polled. All callbacks arrive on the UI thread.
/// </para>
/// <para>
/// The input members after <see cref="OnClosed"/> have empty default implementations, so that an
/// implementation written before they existed still compiles; the core implements all of them.
/// </para>
/// <para>
/// <b>Keyboard and text.</b> A key press is reported through <see cref="OnKey"/> first. Only if the
/// core leaves it unhandled, and only while text input is active (<see cref="IPlatformWindow.SetTextInput"/>),
/// does the platform pass it on to the system's text handling (its input method, dead keys, the
/// character map), which reports text through <see cref="OnTextInput"/> and compositions through the
/// three composition callbacks. A platform whose system also decides editing keys (macOS's key bindings)
/// lets the core have a press interpreted during <see cref="OnKey"/> instead
/// (<see cref="IPlatformWindow.InterpretKey"/>), and reports the editing commands through
/// <see cref="OnTextCommand"/>; a press interpreted that way is not passed on again. While a composition is in progress, the platform hands key presses to
/// the input method without reporting them through <see cref="OnKey"/>, so the core may see a release
/// whose press it never saw.
/// </para>
/// <para>
/// A composition is the text an input method shows while the user builds it (the reading of a Chinese
/// or Japanese word, a dead key's accent). It runs <see cref="OnCompositionStart"/>, then one or more
/// <see cref="OnCompositionUpdate(ReadOnlySpan{char}, int, int)"/> (or its overload with clauses), then <see cref="OnCompositionEnd"/>. If the user accepts it, the
/// accepted text arrives through <see cref="OnTextInput"/> before <see cref="OnCompositionEnd"/>;
/// a composition that ends without text was cancelled. Text offsets are in UTF-16 code units.
/// </para>
/// <para>
/// <b>The text around the caret.</b> An element that shows its text to input methods reports its length, selection,
/// composition and version in <see cref="TextInputState.Content"/>; the input method reads the characters through
/// <see cref="ReadText"/>, finds where they are shown through <see cref="ReadTextBounds"/> and <see cref="HitTestText"/>,
/// and edits them through <see cref="OnTextReplace"/> and <see cref="OnTextSelect"/>. After every
/// text, composition, command, replacement or selection callback the core reports the new state through
/// <see cref="IPlatformWindow.SetTextInput"/> before the callback returns, so that the input method, which asks again
/// at once, reads the text as it now is; a platform tells its input method about the changes it did not make itself
/// (the user's taps, a binding, an undo) and not about its own.
/// </para>
/// </remarks>
public interface IWindowEvents
{
    /// <summary>A frame was requested and the display is ready for it.</summary>
    /// <param name="timestamp">A monotonic time for this frame, for driving animation.</param>
    void OnFrame(TimeSpan timestamp);

    /// <summary>The window's content size or scale changed.</summary>
    /// <remarks>
    /// Before calling this, the platform has resized the renderer's surface and updated
    /// <see cref="IPlatformWindow.Size"/>, <see cref="IPlatformWindow.Scale"/> and
    /// <see cref="IPlatformWindow.PixelSize"/>. It is not called for the values a window starts with;
    /// those are read from the window's properties.
    /// </remarks>
    /// <param name="size">The new content size, in logical pixels.</param>
    /// <param name="scale">Device pixels per logical pixel.</param>
    void OnResize(Size size, float scale);

    /// <summary>A pointer event occurred.</summary>
    void OnPointer(in PointerEvent pointerEvent);

    /// <summary>The user asked to close the window. The window stays open unless the core closes it.</summary>
    void OnCloseRequested();

    /// <summary>
    /// The window is gone. No further callbacks arrive. The receiver owns the window from here on and
    /// disposes it.
    /// </summary>
    void OnClosed();

    /// <summary>A key was pressed, repeated or released.</summary>
    /// <returns>
    /// Whether the core handled it. A press the core did not handle goes on to the system's text
    /// handling while text input is active, and to the system's own default behaviour otherwise.
    /// </returns>
    bool OnKey(in KeyEvent keyEvent) => false;

    /// <summary>Text was entered: typed characters, a dead-key sequence's result, or an input method's accepted text.</summary>
    /// <param name="text">The text. Valid only during the call.</param>
    void OnTextInput(ReadOnlySpan<char> text)
    {
    }

    /// <summary>An input method started a composition.</summary>
    void OnCompositionStart()
    {
    }

    /// <summary>The text being composed changed.</summary>
    /// <param name="text">The whole composition as it now stands. Valid only during the call.</param>
    /// <param name="selectionStart">Where the input method's selection (or caret) inside the composition starts, in UTF-16 code units.</param>
    /// <param name="selectionLength">The selection's length; zero for a caret.</param>
    void OnCompositionUpdate(ReadOnlySpan<char> text, int selectionStart, int selectionLength)
    {
    }

    /// <summary>
    /// The text being composed changed, with the clauses the input method marks in it. A platform that reads clauses
    /// calls this instead of the overload without them; the default passes the update on without the clauses, and a
    /// text box then derives the underline from the selection (thin under the composition, thick under the selection).
    /// </summary>
    /// <param name="text">The whole composition as it now stands. Valid only during the call.</param>
    /// <param name="selectionStart">Where the input method's selection (or caret) inside the composition starts.</param>
    /// <param name="selectionLength">The selection's length; zero for a caret.</param>
    /// <param name="clauses">The clauses, in order, relative to the composition. Valid only during the call.</param>
    void OnCompositionUpdate(ReadOnlySpan<char> text, int selectionStart, int selectionLength, ReadOnlySpan<CompositionClause> clauses) =>
        OnCompositionUpdate(text, selectionStart, selectionLength);

    /// <summary>The composition ended, accepted (its text has just arrived through <see cref="OnTextInput"/>) or cancelled.</summary>
    void OnCompositionEnd()
    {
    }

    /// <summary>
    /// The system's text handling turned a key press, or a menu item's standard action (<c>copy:</c>), into an editing
    /// command for the focused text-taking element: on macOS, a selector sent through <c>doCommandBySelector:</c> or to the
    /// first responder. Only platforms that interpret keys themselves (see <see cref="IPlatformWindow.InterpretKey"/>)
    /// send these; elsewhere the core's own key tables decide.
    /// </summary>
    /// <param name="command">The command.</param>
    /// <param name="extendSelection">Whether a movement extends the selection (<c>...AndModifySelection:</c>).</param>
    /// <returns>
    /// Whether the focused element performed it. One it did not perform (an unknown selector, <c>cancelOperation:</c>,
    /// a line break in a single-line field) leaves the key press it came from unhandled, so that it goes on up the
    /// tree: <c>Escape</c> still reaches a dialog.
    /// </returns>
    bool OnTextCommand(TextCommand command, bool extendSelection) => false;

    /// <summary>
    /// Whether a paste (<see cref="TextCommand.Paste"/>) would find something to paste where the focus is: a text box has
    /// it and the clipboard may have text, or the application takes pastes there. A platform whose system asks which
    /// standard actions apply answers with it for Paste. It does not read the clipboard's content.
    /// </summary>
    bool MayPaste => false;

    /// <summary>
    /// The input method reads the focused element's text: the characters of a range, while
    /// <see cref="TextInputState.Content"/> is available. The range is clamped to the text; an element that keeps its
    /// text to itself, or none, gives the empty string.
    /// </summary>
    /// <param name="start">Where the range starts, in UTF-16 code units.</param>
    /// <param name="length">How long it is.</param>
    string ReadText(int start, int length) => "";

    /// <summary>
    /// The input method replaces a range of the focused element's text: an autocorrection, an accepted suggestion, the
    /// deletion of the text around the caret. It is one edit, undone in one step, filtered as typed text is (a
    /// single-line field turns line breaks into spaces, the maximum length cuts it). A selection after the range moves
    /// with the text; one inside it, or a range that holds the selection, leaves the caret after the new text. A platform
    /// ends its composition before it replaces text outside it.
    /// </summary>
    /// <param name="start">Where the range starts, in UTF-16 code units.</param>
    /// <param name="length">How long it is; zero inserts.</param>
    /// <param name="text">What replaces it. Valid only during the call.</param>
    void OnTextReplace(int start, int length, ReadOnlySpan<char> text)
    {
    }

    /// <summary>The input method moves the focused element's selection (or caret, when both ends are equal).</summary>
    /// <param name="anchor">The selection's fixed end, in UTF-16 code units.</param>
    /// <param name="caret">Its moving end, where the caret goes.</param>
    void OnTextSelect(int anchor, int caret)
    {
    }

    /// <summary>
    /// Where a range of the focused element's text is shown, in logical window coordinates (as
    /// <see cref="TextInputState.CaretBounds"/>): the part of it on its first line, or the caret at its start when it is
    /// empty, so that the input method can put its windows beside the text it works on. An element that keeps its text
    /// to itself gives its caret; with none focused, and by default, the rectangle is empty, and the platform uses the
    /// caret bounds.
    /// </summary>
    /// <param name="start">Where the range starts, in UTF-16 code units.</param>
    /// <param name="length">How long it is.</param>
    Rect ReadTextBounds(int start, int length) => default;

    /// <summary>
    /// The offset of the character of the focused element's text under a point in logical window coordinates, in UTF-16
    /// code units; -1 where there is none (past a line's end, outside the element, an element that keeps its text to
    /// itself), and by default.
    /// </summary>
    /// <param name="point">The point, in logical pixels from the top-left of the window's content.</param>
    int HitTestText(Point point) => -1;

    /// <summary>A wheel or trackpad scrolled over the window.</summary>
    void OnScroll(in ScrollEvent scrollEvent)
    {
    }

    /// <summary>
    /// A trackpad pinched over the window, as the system recognised it. Where the system reports a trackpad's
    /// pinch only as <c>Ctrl</c> with the wheel, the platform sends that as a scroll instead.
    /// </summary>
    void OnPinch(in PinchEvent pinchEvent)
    {
    }

    /// <summary>
    /// The window gained or lost keyboard focus: it became, or stopped being, the window that receives
    /// key presses. The value a window starts with is <see cref="IPlatformWindow.IsFocused"/>. A
    /// composition in progress when the window loses focus is discarded by the platform without being
    /// reported; the core ends it on its side.
    /// </summary>
    void OnFocusChanged(bool focused)
    {
    }

    /// <summary>The language preferences or regional settings reported by <see cref="IPlatformLocale"/> changed.</summary>
    void OnLocaleChanged()
    {
    }

    /// <summary>The window's state changed (the user maximised or restored it, say). The value it starts with is <see cref="IPlatformWindow.State"/>.</summary>
    void OnStateChanged(WindowState state)
    {
    }

    /// <summary>
    /// The window's renderer started again: it lost its device (a driver update or reset, a GPU removed or switched) and
    /// moved to a new one, or the system discarded its textures' contents. Every <see cref="Graphics.TextureId"/> the
    /// renderer handed out still exists, with its size and format, but its contents are undefined; the core uploads
    /// again what it draws (the glyph atlas rasterises its glyphs and colour paths again as they are drawn, the image atlas
    /// writes its bitmaps again from their pixels) and paints the next frame afresh. The frame being rendered when the
    /// loss was found may be dropped. Called on the UI thread, possibly from inside <see cref="Graphics.IRenderer.Render(Graphics.Scene, Color)"/>.
    /// </summary>
    /// <remarks>
    /// A renderer therefore keeps no copy of its textures to restore them. A platform whose renderer cannot lose its device
    /// (Metal on Apple silicon) never calls this; one whose graphics API reports a loss calls it once per loss, after the
    /// renderer has moved, for every window that renderer serves.
    /// </remarks>
    void OnRendererReset()
    {
    }

    /// <summary>The window moved; <see cref="IPlatformWindow.Position"/> says where to, for a receiver that wants to know.</summary>
    void OnMoved()
    {
    }

    /// <summary>
    /// With a custom title bar (<see cref="WindowOptions.TitleBar"/>), what a point of the content is to the system: the
    /// drag area, a window button or ordinary content. The platform asks while the pointer moves over the window and
    /// before it handles a press; the answer must come from the last layout, without running any of the application's
    /// code. The default is <see cref="FrameHit.Client"/> everywhere.
    /// </summary>
    /// <param name="position">The point, in logical pixels of the content.</param>
    FrameHit HitTestFrame(Point position) => FrameHit.Client;

    /// <summary>
    /// For a popup: the platform placed it again by itself (an adjustment after the screen changed, or a compositor's
    /// answer that arrives later, as Wayland's <c>configure</c> does), and <see cref="IPlatformPopup.Placement"/> changed.
    /// After <see cref="IPlatformPopup.Place"/> or creation the core reads the placement itself; a change of size comes
    /// through <see cref="OnResize"/> as well.
    /// </summary>
    void OnPlacementChanged()
    {
    }

    /// <summary>
    /// <see cref="IPlatformWindow.GetMaterialSupport"/> may have changed: the user turned transparency effects off or on,
    /// or the compositor started or stopped offering a blur. The core asks again and repaints what the answer changes.
    /// </summary>
    void OnMaterialSupportChanged()
    {
    }

    /// <summary>
    /// <see cref="Graphics.IRenderer.SupportsEffect"/> may have changed after asynchronous shader compilation or
    /// validation failed. The core repaints the window so nodes and fallbacks update cleanly.
    /// </summary>
    void OnEffectSupportChanged()
    {
    }

    /// <summary>
    /// The window's safe-area or on-screen keyboard insets (<see cref="IPlatformWindow.SafeAreaInsets"/>,
    /// <see cref="IPlatformWindow.KeyboardInsets"/>) changed.
    /// </summary>
    void OnSafeAreaChanged()
    {
    }

    /// <summary>
    /// Whether the system says that nothing of the window can be seen changed (<see cref="IPlatformWindow.IsOccluded"/>).
    /// Called on the UI thread; the core holds the window's frames while it is occluded and has done what the change
    /// asks of the application (<see cref="AppLifecycle.State"/>, <see cref="AppWindow.IsOnScreen"/>) before this returns,
    /// so a platform calls it from the system's own callback, which may be the application's last chance to run.
    /// </summary>
    /// <param name="occluded">Whether the window is occluded now.</param>
    void OnOcclusionChanged(bool occluded)
    {
    }
}

/// <summary>A native window and the surface inside it.</summary>
/// <remarks>
/// The platform owns the surface: it sizes the renderer's surface when the window is created and
/// resizes it before reporting a change through <see cref="IWindowEvents.OnResize"/>, because only the
/// platform knows the exact size in device pixels. The core never calls <see cref="IRenderer.Resize"/>
/// on a window's renderer. The core disposes the window in <see cref="IWindowEvents.OnClosed"/>.
/// </remarks>
public interface IPlatformWindow : IDisposable
{
    /// <summary>The content size, in logical pixels.</summary>
    Size Size { get; }

    /// <summary>Device pixels per logical pixel.</summary>
    float Scale { get; }

    /// <summary>
    /// The size of the renderer's surface, in device pixels. It is the platform's exact figure, which
    /// need not equal <see cref="Size"/> times <see cref="Scale"/> rounded.
    /// </summary>
    PixelSize PixelSize { get; }

    /// <summary>The renderer that draws to this window's surface.</summary>
    IRenderer Renderer { get; }

    /// <summary>
    /// What the window's content is painted into instead of a scene, or <see langword="null"/> (the default) for a
    /// window drawn by its <see cref="Renderer"/>. Read once, when the window is created.
    /// </summary>
    /// <remarks>
    /// A window with a sink has no renderer: its <see cref="Renderer"/> throws <see cref="NotSupportedException"/>, and
    /// the core does not read it.
    /// </remarks>
    Graphics.IPaintSink? PaintSink => null;

    /// <summary>
    /// The operating system's native handle for this window (<c>HWND</c> on Windows, <c>NSWindow</c> on macOS, the
    /// <c>wl_surface</c> under Wayland and the window's XID under X11),
    /// or <c>0</c> where the platform has none or the window is closed.
    /// </summary>
    nint NativeHandle => 0;

    /// <summary>
    /// The window system's objects behind the window, for <see cref="Fuju.AppWindow.Native"/>, or <see langword="null"/>
    /// (the default) where the platform offers none. A platform returns the subclass of <see cref="NativeWindow"/> for
    /// its system, one object for the window's lifetime whose members read the current values.
    /// </summary>
    NativeWindow? Native => null;

    /// <summary>
    /// Asks for one <see cref="IWindowEvents.OnFrame"/> callback at the next display refresh.
    /// Calling it again before that callback arrives has no further effect.
    /// </summary>
    void RequestFrame();

    /// <summary>
    /// Asks for one <see cref="IWindowEvents.OnFrame"/> callback no earlier than <paramref name="delay"/> from now, on
    /// the clock of <c>OnFrame</c>'s timestamps: for waits (a scroll bar that fades two seconds after scrolling stops, a
    /// held repeat button's next repeat) during which nothing is drawn. A later call replaces an earlier one that is
    /// still pending; <see cref="RequestFrame"/> is independent of it.
    /// </summary>
    /// <remarks>
    /// The default asks for a frame at once, so the core waits frame by frame: correct, but the window wakes at every
    /// display refresh while it waits. A platform implements it with a one-shot system timer that calls
    /// <see cref="RequestFrame()"/> when it fires (a run-loop timer on macOS, <c>SetTimer</c> or a waitable timer on
    /// Windows, a one-shot <c>timerfd</c> on the event loop on Linux, <c>setTimeout</c> on the web, an <c>NSTimer</c> on
    /// iOS, a delayed runnable on Android), so that a waiting window asks for nothing until then.
    /// </remarks>
    void RequestFrameAfter(TimeSpan delay) => RequestFrame();

    /// <summary>
    /// The time now on the clock of the timestamps <see cref="IWindowEvents.OnFrame"/> gives, or <see langword="null"/>
    /// to leave it to the core: what a wait that starts between frames counts from (a long press, from the moment the
    /// finger landed, however long the window has been still), and the clock an event's time is on
    /// (<see cref="PointerEvent.Time"/>, <see cref="ScrollEvent.Time"/>, <see cref="PinchEvent.Time"/>).
    /// </summary>
    /// <remarks>
    /// The default leaves it to the core, which adds what a stopwatch measured since the last frame to that frame's
    /// timestamp: right for any clock that runs in real time. A platform whose clock does not (a test's) gives its own,
    /// and so does one whose frames carry the time they will be shown at, not the time they are drawn at, so that the
    /// times of its events are not later than now.
    /// </remarks>
    TimeSpan? FrameClockNow => null;

    /// <summary>
    /// Gives the feedback a phone gives when a long press took effect (a text's word selected under the finger, a context
    /// menu about to open): a short vibration. The default does nothing, as on a desktop.
    /// </summary>
    void PerformLongPressFeedback()
    {
    }

    /// <summary>
    /// What the window's content needs from the display from now on: <see cref="FrameRateCategory.High"/> while the
    /// user's input moves it or it scrolls, <see cref="FrameRateCategory.Normal"/> for ordinary animations,
    /// <see cref="FrameRateCategory.Content"/> with <paramref name="framesPerSecond"/> while only content of a fixed rate
    /// moves (a video), <see cref="FrameRateCategory.None"/> once nothing does. The core says it when it changes: at once
    /// when the need rises, and when it falls only after it has stayed lower for a second, so it changes about once a
    /// second at most.
    /// </summary>
    /// <param name="category">What moves.</param>
    /// <param name="framesPerSecond">The content's frames a second for <see cref="FrameRateCategory.Content"/> (29.97, not 30); else 0.</param>
    /// <remarks>
    /// The default ignores it: frames come at whatever rate the system gives. A platform whose display adapts its
    /// refresh rate passes it on (a display link's preferred frame rate range on iOS, the surface's frame rate vote on
    /// Android), so that the display runs no faster than the content needs.
    /// </remarks>
    void SetFrameRateHint(FrameRateCategory category, float framesPerSecond)
    {
    }

    /// <summary>
    /// Closes the window, without asking (<see cref="IWindowEvents.OnCloseRequested"/> is not called): its popups first,
    /// then the window itself. <see cref="IWindowEvents.OnClosed"/> is called once, before this method returns, after
    /// which no other callback arrives; a second call does nothing. Every platform keeps this guarantee, which the core
    /// relies on to tear the tree down at once.
    /// </summary>
    void Close();

    /// <summary>
    /// Whether the window has keyboard focus now. Changes are reported through
    /// <see cref="IWindowEvents.OnFocusChanged"/>. The default, for platforms that do not track focus,
    /// is <see langword="true"/>.
    /// </summary>
    bool IsFocused => true;

    /// <summary>
    /// Sets the cursor shown while the pointer is over the window's content. The platform keeps the
    /// shape and shows it again whenever the pointer comes back, until it is set again. The default does
    /// nothing.
    /// </summary>
    void SetCursor(CursorShape cursor)
    {
    }

    /// <summary>
    /// Tells the platform whether the focused element takes text, where its caret is and what of its text the input
    /// method may see. The core calls it when focus moves, whenever the caret, the selection or the text changes, and
    /// before an input method's callback returns. The default does nothing.
    /// </summary>
    /// <remarks>
    /// When text input becomes inactive while a composition is in progress, the platform discards the
    /// composition without reporting it; the core has already ended it on its side.
    /// </remarks>
    void SetTextInput(in TextInputState state)
    {
    }

    /// <summary>
    /// Asks for the on-screen keyboard while text input is active: the user pressed an element that takes text, or the
    /// program focused one. The core calls it after <see cref="SetTextInput"/> has made text input active. Focus that
    /// comes back by itself (after the focused element went away) and focus moved with <c>Tab</c> do not ask, so the
    /// keyboard does not cover the window unasked; activating text input shows no keyboard on its own. The default does
    /// nothing, as on a system whose keyboard is a physical one.
    /// </summary>
    void ShowSoftKeyboard()
    {
    }

    /// <summary>
    /// During <see cref="IWindowEvents.OnKey"/> for a key press, while text input is active: has the system's text
    /// handling interpret that press now, as it would once <c>OnKey</c> returned unhandled, and report what it makes of
    /// it before this returns: text through <see cref="IWindowEvents.OnTextInput"/>, compositions through the composition
    /// callbacks, editing commands through <see cref="IWindowEvents.OnTextCommand"/>. The press is then not interpreted
    /// again after <c>OnKey</c> returns. A text box calls it at its own place in the key's route, after the
    /// application's handlers, so that the system's key bindings decide what the key does in it.
    /// </summary>
    /// <remarks>
    /// A popup, whose key presses arrive through its owner, passes the call to its owner. macOS implements it with
    /// <c>interpretKeyEvents:</c>; the default returns <see langword="false"/>: the platform does not interpret keys
    /// itself (Windows, Linux, the web), and the core's key tables decide.
    /// </remarks>
    /// <returns>Whether the platform interpreted the press.</returns>
    bool InterpretKey() => false;

    /// <summary>
    /// Opens a popup owned by this window (which may itself be a popup): a surface of its own placed as the request
    /// says, which may extend past this window, never takes the keyboard focus, stays above its owner and closes with
    /// it. See <see cref="IPlatformPopup"/> for what the platform does and reports. The default returns
    /// <see langword="null"/>: the platform has no popups, and the core does not open the popup.
    /// </summary>
    /// <param name="request">Where the popup goes and how large its content is.</param>
    /// <param name="events">The receiver of the popup's events.</param>
    IPlatformPopup? CreatePopup(in PopupRequest request, IWindowEvents events) => null;

    /// <summary>
    /// Connects the window to the system's assistive technologies: the platform answers their questions about the
    /// window from <paramref name="tree"/> (see <see cref="AccessibilityTree"/>). The core calls it once, right after
    /// creating the window, and only in applications that keep accessibility (the <c>Fuju.Accessibility.IsSupported</c>
    /// feature switch). The platform does as little here as the system allows: the core builds nothing until an
    /// assistive technology asks, and the platform should create its adapter then too (macOS does); where the system
    /// requires it earlier, it is created here (Windows: UI Automation must be initialised before the first
    /// <c>WM_GETOBJECT</c>). The default returns <see langword="null"/>: the
    /// platform has no accessibility, and the window is invisible to assistive technologies. Popups are not connected:
    /// their content is part of the tree of the window that opened them.
    /// </summary>
    IPlatformAccessibility? ConnectAccessibility(AccessibilityTree tree) => null;

    // ---- Size, position and state. The defaults are those of a platform that cannot change them. ----

    /// <summary>The window's state now; changes are reported through <see cref="IWindowEvents.OnStateChanged"/>.</summary>
    WindowState State => WindowState.Normal;

    /// <summary>Maximises, minimises, restores or makes the window full screen. A change is reported through <see cref="IWindowEvents.OnStateChanged"/> once it has happened.</summary>
    void SetState(WindowState state)
    {
    }

    /// <summary>Puts the window above windows that are not always on top, or back among them.</summary>
    void SetAlwaysOnTop(bool alwaysOnTop)
    {
    }

    /// <summary>
    /// Hides the window or shows it again. A hidden window stays open: it keeps its content, size, position and state,
    /// receives no input, and is neither on the screen nor in the system's lists of windows (the taskbar, the window
    /// switcher, the Dock's window list). Showing does not take the keyboard focus: the window comes back where it was,
    /// in the state it was in, as the system orders a window it shows without activating it. The core calls it only
    /// with a change, and asks for no state change while the window is hidden. The default does nothing: the platform
    /// cannot hide its windows (the web), and the window stays shown.
    /// </summary>
    /// <remarks>See <see cref="WindowOptions.Hidden"/> for a window that opens hidden.</remarks>
    /// <param name="visible">Whether the window is shown.</param>
    void SetVisible(bool visible)
    {
    }

    /// <summary>
    /// Brings the window to the front and gives it the keyboard focus, as far as the system's rules for taking the focus
    /// allow: shows it if it is hidden and restores it if it is minimised first. Where the system refuses to put the
    /// application in front (the user is working in another application and has not asked for this one), the platform
    /// does what the system does instead (Windows flashes the taskbar button, a Wayland compositor may mark the window
    /// as wanting attention) and reports no error. Activations that follow the user's own action reach the front: a
    /// click on the application's tray icon or its notification, on its Dock icon, or input in the application itself.
    /// The default does nothing.
    /// </summary>
    void Activate()
    {
    }

    /// <summary>The content sizes the user may resize to, in logical pixels; zero in a direction for no limit. A window outside them is resized into them.</summary>
    void SetSizeLimits(Size minimum, Size maximum)
    {
    }

    /// <summary>Resizes the content, in logical pixels, keeping the top-left corner; the change is reported through <see cref="IWindowEvents.OnResize"/>. A window that is not normal is restored first.</summary>
    void SetContentSize(Size size)
    {
    }

    /// <summary>
    /// Where the content's top-left corner is, in logical pixels from the top-left corner of the primary screen's work
    /// area (see <see cref="WindowOptions.Position"/>); moves are reported through <see cref="IWindowEvents.OnMoved"/>.
    /// </summary>
    Point Position => default;

    /// <summary>Moves the content's top-left corner, in the coordinates of <see cref="Position"/>.</summary>
    void SetPosition(Point position)
    {
    }

    /// <summary>
    /// Asks the window system to move the window with the pointer press in progress, as a press on the title bar
    /// does: the system takes the pointer until the press is released, and the window receives no release for it.
    /// The call returns at once. The core calls it from <see cref="Fuju.AppWindow.BeginWindowDrag"/>, inside the
    /// handling of a pointer event. A platform that accepts lets go of the press as <see cref="ReleasePress"/> does,
    /// and the core then ends the press on its side as for <see cref="Fuju.AppWindow.GivePressToSystem"/>. Where the
    /// window system moves windows, a platform implements it for every pointer type it can; the default does nothing
    /// and returns <see langword="false"/>, for systems without such a move.
    /// </summary>
    /// <returns>Whether the platform accepted the request: <see langword="false"/> without a press it can move with.</returns>
    bool BeginWindowDrag() => false;

    /// <summary>
    /// The core gave the press in progress to the window system (<see cref="Fuju.AppWindow.GivePressToSystem"/>): forget
    /// it, since the system sends no release for a press it takes, and let go of any pointer capture or grab held for it,
    /// so that the system can take the pointer. A release of the press that still arrives may be reported: the core
    /// drops it. The default does nothing.
    /// </summary>
    void ReleasePress()
    {
    }

    /// <summary>Changes the title.</summary>
    void SetTitle(string title)
    {
    }

    /// <summary>Changes what shows behind the content; see <see cref="WindowOptions.Backdrop"/>.</summary>
    void SetBackdrop(in Backdrop backdrop)
    {
    }

    /// <summary>
    /// Moves the system's own window buttons of a custom title bar by an offset from where the system puts them; see
    /// <see cref="WindowOptions.WindowButtonsOffset"/>. The default does nothing: a platform whose custom title bar has no
    /// buttons of the system's ignores it.
    /// </summary>
    void SetWindowButtonsOffset(Point offset)
    {
    }

    /// <summary>
    /// Whether the content's theme is dark: what the platform draws for the window itself (its frame, title bar and
    /// window buttons, and the system material behind the content, <see cref="WindowOptions.Backdrop"/>) follows it
    /// instead of the system's appearance, so that it matches the content when the application chooses a theme of its
    /// own (light content on a light material on a dark system, and the reverse). The core calls it on a window, not a
    /// popup (a popup's material carries <see cref="MaterialRequest.IsDark"/>), before its first frame and whenever the
    /// system's appearance or the application's theme settings change (so possibly with the same value again); a
    /// high-contrast theme passes the darkness of its background. The default does
    /// nothing: the platform draws nothing of its own whose appearance could differ (the web's canvas).
    /// </summary>
    /// <remarks>
    /// macOS sets the window's <c>NSAppearance</c> (Aqua or Dark Aqua), which its vibrancy or glass and its title bar
    /// follow; Windows sets <c>DWMWA_USE_IMMERSIVE_DARK_MODE</c>, which Mica, Mica Alt, acrylic and the frame follow;
    /// Linux sets <c>_GTK_THEME_VARIANT</c> on X11, which window managers' decorations follow, and draws its own
    /// decorations on Wayland in the matching shade. A compositor's blur has no appearance: the core paints the tint of
    /// the theme over it (see <see cref="MaterialSupport.Blur"/>).
    /// </remarks>
    /// <param name="isDark">Whether the window's theme is dark.</param>
    void SetAppearance(bool isDark)
    {
    }

    /// <summary>
    /// How much of this system's part of <paramref name="backdrop"/> the platform draws now: behind the whole window for
    /// a window (<see cref="WindowOptions.Backdrop"/>; the core paints the background colour where it is
    /// <see cref="MaterialSupport.None"/>), behind part of the surface for a popup (see <see cref="SetMaterial"/>).
    /// <see cref="MaterialSupport.None"/> where nothing is stated for this system. It changes when the user turns
    /// transparency effects off or on, when the battery saver turns them off, or when a compositor starts or stops
    /// offering a blur; the platform then calls <see cref="IWindowEvents.OnMaterialSupportChanged"/>. The default, for
    /// platforms without materials, is <see cref="MaterialSupport.None"/>: the core paints the solid colour.
    /// </summary>
    /// <param name="backdrop">The backdrop asked about, of which the platform reads its own system's part; never solid or transparent.</param>
    MaterialSupport GetMaterialSupport(in Backdrop backdrop) => MaterialSupport.None;

    /// <summary>
    /// For a popup: shows this system's part of the request's backdrop behind a rounded rectangle of the surface, or takes
    /// it away (a solid backdrop),
    /// with the frame being presented; a later request replaces the earlier one. The core asks only for a material whose
    /// <see cref="GetMaterialSupport"/> is not <see cref="MaterialSupport.None"/>, and only on a surface with alpha (a
    /// popup that is not opaque). Where the support is <see cref="MaterialSupport.None"/>, the platform draws nothing.
    /// The default does nothing.
    /// </summary>
    /// <param name="request">The material and its shape.</param>
    void SetMaterial(in MaterialRequest request)
    {
    }

    /// <summary>
    /// With a custom title bar, the part of the content the system's own window controls cover, in logical pixels of
    /// the content (macOS's traffic lights), which the application should keep clear of; empty where the application
    /// draws every control or the system draws the title bar.
    /// </summary>
    Rect SystemTitleBarControls => default;

    /// <summary>
    /// The area along each physical edge of the window obscured by system bars, display cutouts or rounded corners,
    /// in logical pixels. Changes are reported through <see cref="IWindowEvents.OnSafeAreaChanged"/>.
    /// </summary>
    Edges SafeAreaInsets => default;

    /// <summary>
    /// The area along each physical edge of the window currently covered by an on-screen keyboard, in logical pixels.
    /// Changes are reported through <see cref="IWindowEvents.OnSafeAreaChanged"/>.
    /// </summary>
    Edges KeyboardInsets => default;

    /// <summary>
    /// Whether the system says that nothing of the window can be seen now, although the application has not hidden it
    /// (<see cref="SetVisible"/>) and it is not minimised: covered by other windows, on a virtual desktop or workspace
    /// that is not shown, its application hidden (Cmd+H on macOS), its scene or activity in the background (iOS,
    /// Android), its page in a tab that is not shown (the web). Changes are reported through
    /// <see cref="IWindowEvents.OnOcclusionChanged"/>. The default, for a platform that cannot tell, is
    /// <see langword="false"/>: the window counts as seen while it is shown and not minimised.
    /// </summary>
    bool IsOccluded => false;
}

/// <summary>The operating system as the core sees it.</summary>
public interface IPlatform
{
    /// <summary>The platform's text system.</summary>
    ITextSystem TextSystem { get; }

    /// <summary>Opens a window and starts delivering its events.</summary>
    IPlatformWindow CreateWindow(in WindowOptions options, IWindowEvents events);

    /// <summary>
    /// Hands control to the operating system's event loop. <paramref name="onReady"/> is called once
    /// the application may create windows. On macOS, Windows and Linux the call returns after <see cref="Quit"/>,
    /// or when the user quits the application through the system (Cmd+Q on macOS); on platforms where the
    /// system owns the process lifetime it may never return.
    /// </summary>
    void Run(Action onReady);

    /// <summary>
    /// Asks the event loop to end, so that <see cref="Run"/> returns. It does not terminate the process,
    /// and windows that are still open stay open.
    /// </summary>
    void Quit();

    /// <summary>
    /// Queues an action to run on the UI thread at the event loop's next opportunity.
    /// Unlike every other member, this one may be called from any thread.
    /// </summary>
    /// <remarks>
    /// The core uses it for work that originates off the UI thread, such as Hot Reload updates,
    /// which the runtime delivers on a thread of its own. Actions run in the order they were posted,
    /// and never inline, even when posted from the UI thread.
    /// </remarks>
    void Post(Action action);

    /// <summary>The system clipboard, or <see langword="null"/> where the platform has none. The default is <see langword="null"/>.</summary>
    IClipboard? Clipboard => null;

    /// <summary>
    /// The platform's decoder of raster images, which must read at least PNG and JPEG (see
    /// <see cref="Imaging.IImageDecoder"/>), or <see langword="null"/>, the default, where the platform has none;
    /// loading a raster image then fails. Only the image loader reads it, the first time an application loads one, and
    /// <see cref="App.ImageDecoder"/> for a platform package, so an application that shows no image keeps none of the
    /// decoder's code.
    /// </summary>
    Imaging.IImageDecoder? ImageDecoder => null;

    /// <summary>
    /// The modifier this system's own shortcuts use, which <see cref="KeyModifiers.Primary"/> stands for
    /// in shortcut chords: <see cref="KeyModifiers.Meta"/> (<c>Command</c>) on Apple systems,
    /// <see cref="KeyModifiers.Control"/> elsewhere. The default is <see cref="KeyModifiers.Control"/>.
    /// </summary>
    KeyModifiers PrimaryModifier => KeyModifiers.Control;

    /// <summary>
    /// Whether a context menu opens when the secondary button is released, as on Windows (<c>WM_CONTEXTMENU</c> follows
    /// <c>WM_RBUTTONUP</c>, and WinUI raises <c>ContextRequested</c> on a right tap), rather than when it is pressed, as on
    /// macOS, GNOME and KDE. The default is <see langword="false"/>: on press. On Apple systems a press of the primary
    /// button with <c>Control</c> held is also a request (<see cref="PrimaryModifier"/> is <c>Meta</c> there).
    /// </summary>
    bool OpensContextMenuOnRelease => false;

    /// <summary>
    /// The platform's smooth-scrolling profile for discrete mouse-wheel notches; continuous trackpad deltas apply
    /// directly with the system's own momentum. The default is <see cref="ScrollProfile.Default"/>.
    /// </summary>
    ScrollProfile WheelScrollProfile => ScrollProfile.Default;

    /// <summary>
    /// What a scrolling container shows when a finger drags or flings its content past an edge: nothing, the default, or
    /// the bounce of iOS (<see cref="Fuju.Platform.TouchOverscroll.Bounce"/>) or the stretch of Android
    /// (<see cref="Fuju.Platform.TouchOverscroll.Stretch"/>). Only content that overflows its container along the drag
    /// is pulled past its edge.
    /// </summary>
    TouchOverscroll TouchOverscroll => TouchOverscroll.None;

    /// <summary>
    /// Whether a scrolling container carries on, slowing down, a trackpad's scroll gesture whose fingers lift at speed
    /// (<see cref="ScrollPhase.Ended"/>): for a system that reports where the gesture ends and leaves the momentum to
    /// the application, as Wayland and X11 do and an iPad's trackpad. False, the default, where the system sends the
    /// momentum itself as further events (<see cref="ScrollEvent.IsMomentum"/>; macOS, Windows) or reports no phases.
    /// </summary>
    bool FlingsScrollGestures => false;

    /// <summary>
    /// How long a message that goes away by itself should stay, given how long the application would show it: the
    /// user's accessibility timeout where the system has one and it is longer (Android's
    /// <c>AccessibilityManager.getRecommendedTimeoutMillis</c>, Windows' "Dismiss notifications after"),
    /// <paramref name="original"/> elsewhere, the default.
    /// </summary>
    /// <param name="original">The application's own time.</param>
    /// <param name="content">What the message shows.</param>
    TimeSpan RecommendedTimeout(TimeSpan original, Accessibility.TimeoutContent content) => original;

    /// <summary>
    /// The user's appearance settings now: light or dark, high contrast, accent colour, reduced motion. The default,
    /// for platforms that report nothing, is a light appearance with no accent colour.
    /// </summary>
    SystemAppearance Appearance => default;

    /// <summary>
    /// Sets the callback the platform calls, on the UI thread, whenever <see cref="Appearance"/> may have changed;
    /// <see langword="null"/> stops it. The core sets one callback per platform and reads <see cref="Appearance"/>
    /// when it is called, so a platform may call it for changes that turn out to be none. The default does nothing:
    /// the appearance then never changes while the application runs.
    /// </summary>
    void ObserveAppearance(Action? changed)
    {
    }

    /// <summary>
    /// Sets the callback the platform calls, on the UI thread, when the user or the system asks the whole application to
    /// quit (Cmd+Q, the Dock's or the menu's Quit on macOS; a log-off, restart or shutdown on Windows), or
    /// <see langword="null"/> to go back to the platform's own handling. While one is set the platform does not end the
    /// event loop or the session itself: it refuses the request for now (on Windows, with a shutdown-block reason while
    /// the application is asked) and calls the callback; the core asks its windows and calls <see cref="Quit"/> if they
    /// agree. A request that cannot wait for an answer (a forced shutdown) is the platform's to handle as it must. The core
    /// sets one only while a window that asks before closing is open, so an application without one never reaches this.
    /// The default does nothing: requests are handled as without a callback.
    /// </summary>
    /// <param name="requested">The callback, or <see langword="null"/>.</param>
    void ObserveQuitRequests(Action? requested)
    {
    }

    /// <summary>
    /// Whether the system's convention is that an application runs on after its last window has closed, until the user
    /// quits it: <see langword="true"/> on macOS, where the application stays in the Dock and a click on its icon brings a
    /// window back. The core then keeps the application running without windows (unless the application ends with its
    /// last window, <see cref="App.QuitsWithLastWindow"/>) and routes the reopen request
    /// (<see cref="ObserveReopenRequests"/>) to it from the start. The platform never ends its event loop because its
    /// last window closed: the core calls <see cref="Quit"/> when the application ends. The default is
    /// <see langword="false"/>: the application ends with its last window.
    /// </summary>
    bool RunsWithoutWindows => false;

    /// <summary>
    /// Whether the application has windows of its own on this platform: <see langword="true"/>, the default, on every
    /// system with a screen; <see langword="false"/> on a platform with none, such as a server whose only windows are
    /// those other platforms show (<see cref="App.OpenMainWindow(IPlatform)"/>). Without them the core never calls
    /// <see cref="CreateWindow"/>: when the platform is ready (the callback of <see cref="Run"/>, or
    /// <see cref="AppSession.OpenMainWindow"/>) it starts the application without a main window, calling
    /// <see cref="App.OnStarted"/> outside every window, and the application runs until it quits
    /// (<see cref="App.Quit"/>, then <see cref="Quit"/>) or the loop ends; windows on other platforms coming and going
    /// never end it. Work the application's state has outside every window runs through <see cref="Post"/>, one post
    /// at a time. <see cref="RunsWithoutWindows"/> is not read then.
    /// </summary>
    bool HasWindows => true;

    /// <summary>
    /// Whether windows have buttons (close, minimise, maximise): <see langword="true"/>, the default, on desktop systems;
    /// <see langword="false"/> on Android and iOS, where the system sizes, places and closes windows. Without
    /// them, <see cref="AppWindow.SystemDrawsWindowButtons"/> is <see langword="true"/>, so that a custom title bar draws
    /// none.
    /// </summary>
    bool HasWindowButtons => true;

    /// <summary>
    /// Whether the application may open a window besides those it has, at the time it is asked:
    /// <see langword="true"/>, the default, on desktop systems, on an iPad, and on Android where the system shows
    /// applications side by side; <see langword="false"/> on an iPhone and on an Android phone showing one application,
    /// where the window fills the screen. On Android it changes as the user enters or leaves split screen. Without it, a
    /// window declared with <see cref="UI.ShowWindow"/> does not open and <see cref="WindowHost.OpenWindow"/> throws; see
    /// <see cref="WindowHost.CanOpenWindows"/>.
    /// </summary>
    bool SupportsMultipleWindows => true;

    /// <summary>
    /// Whether the system has a Dock in which an application may be shown or not (macOS); see
    /// <see cref="SetShowsInDock"/>. The default is <see langword="false"/>.
    /// </summary>
    bool HasDock => false;

    /// <summary>
    /// Shows the application in the Dock, the application switcher and the menu bar, or takes it out of them (on macOS,
    /// the activation policy: regular or accessory); see <see cref="App.ShowsInDock"/>. Called before the event loop runs
    /// for an application that starts out of the Dock, and whenever the application changes it. The default does
    /// nothing.
    /// </summary>
    /// <param name="shows">Whether the application is shown in the Dock.</param>
    void SetShowsInDock(bool shows)
    {
    }

    /// <summary>
    /// Sets the callback the platform calls, on the UI thread, when the user asks for the application itself while none
    /// of its windows shows: on macOS, a click on its Dock icon (<c>applicationShouldHandleReopen:hasVisibleWindows:</c>
    /// with no visible window, or none open). The callback shows a window and returns <see langword="true"/>, or
    /// returns <see langword="false"/> to leave the request to the platform's own handling. <see langword="null"/> stops
    /// it. The core sets one from the start where <see cref="RunsWithoutWindows"/> is <see langword="true"/>, and
    /// elsewhere once a window has been hidden. The default does nothing: the system has no such request.
    /// </summary>
    /// <param name="requested">The callback, or <see langword="null"/>.</param>
    void ObserveReopenRequests(Func<bool>? requested)
    {
    }

    /// <summary>
    /// Sets the callback the platform calls, on the UI thread, when the system is about to stop running the application's
    /// code (<see langword="true"/>) and when it runs it again (<see langword="false"/>): the computer going to sleep and
    /// waking on a desktop, the browser freezing a page and resuming it. <see langword="null"/> stops it. The core sets one
    /// once code reads <see cref="AppLifecycle.State"/>, and has done what the change asks of the application before the
    /// callback returns, so the platform calls it from the system's own notice, which may be the last chance to run. The
    /// default does nothing: the system gives no such notice (iOS and Android suspend an application in the background
    /// without one).
    /// </summary>
    /// <param name="changed">The callback, or <see langword="null"/>.</param>
    void ObserveSuspension(Action<bool>? changed)
    {
    }

    /// <summary>
    /// Sets the callback the platform calls, on the UI thread, when the system ends the application without asking it:
    /// the user's session ends (a log-out, restart or shutdown the application did not refuse), the system or another
    /// process tells the process to terminate (<c>SIGTERM</c>, <c>SIGINT</c>, <c>SIGHUP</c>), the user removes the
    /// application (iOS), the page is unloaded (the web). <see langword="null"/> stops it. The core sets one while an
    /// application runs and ends the application inside the callback (<see cref="App.Ending"/> is raised and its windows
    /// close), so the platform calls it from the system's own notice and lets the system go on when it returns: the
    /// process may be gone right after. Where the process goes on running (a signal), the platform ends its event loop
    /// after the callback, as <see cref="Quit"/> does. The default does nothing: the system gives no such notice.
    /// </summary>
    /// <param name="terminating">The callback, or <see langword="null"/>.</param>
    void ObserveTermination(Action? terminating)
    {
    }

    /// <summary>
    /// Sets the callback the platform calls, on the UI thread, when the system warns that memory is short:
    /// <see langword="false"/> when it asks applications to give back what they can rebuild, <see langword="true"/> when
    /// it is about to end applications to free memory. <see langword="null"/> stops it. The core sets one once it keeps
    /// something it can give back (decoded images) or code subscribes to <see cref="AppLifecycle.MemoryWarning"/>. The
    /// default does nothing: the system gives no such warning (the web).
    /// </summary>
    /// <param name="warned">The callback, given whether the shortage is critical; or <see langword="null"/>.</param>
    void ObserveMemoryPressure(Action<bool>? warned)
    {
    }
}
