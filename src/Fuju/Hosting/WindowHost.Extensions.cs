using Fuju.Accessibility;
using Fuju.Platform;
using Fuju.Theming;

namespace Fuju;

/// <summary>
/// The key of something a feature keeps per window, such as the stack of a window's toasts: one static instance per
/// feature (<c>static readonly WindowExtensionSlot&lt;MyState&gt; s_slot = new();</c>), read with
/// <see cref="WindowHost.GetOrCreateExtension{T}(WindowExtensionSlot{T}, Func{WindowHost, T})"/>. There is no global
/// registry: a feature an application never uses leaves no slot and no type behind in a Native AOT binary.
/// </summary>
/// <typeparam name="T">The type kept in the slot; a <see cref="WindowExtension"/> also gets the window's lifecycle calls.</typeparam>
public sealed class WindowExtensionSlot<T>
    where T : class
{
}

/// <summary>
/// What a feature keeps per window, attached through a <see cref="WindowExtensionSlot{T}"/>, when it needs to hear about
/// the window's frames and life: it overrides only the calls it uses.
/// </summary>
public abstract class WindowExtension
{
    /// <summary>Creates an extension.</summary>
    protected WindowExtension()
    {
    }

    /// <summary>Called at the start of a frame before the animation clock advances.</summary>
    /// <param name="timestamp">The frame's timestamp.</param>
    public virtual void OnFrameStart(TimeSpan timestamp)
    {
    }

    /// <summary>Called after layout and before painting.</summary>
    public virtual void OnAfterLayout()
    {
    }

    /// <summary>Called before painting the window's node tree.</summary>
    public virtual void OnBeforePaint()
    {
    }

    /// <summary>Called after painting the scene and before presenting.</summary>
    public virtual void OnAfterPaint()
    {
    }

    /// <summary>Called when the window's keyboard focus changes.</summary>
    /// <param name="focused">Whether the window has the keyboard now.</param>
    public virtual void OnFocusChanged(bool focused)
    {
    }

    /// <summary>Called when the window's theme changes.</summary>
    public virtual void OnThemeChanged()
    {
    }

    /// <summary>Called when the window's size changes.</summary>
    /// <param name="size">The new size of the window's content, in logical pixels.</param>
    public virtual void OnResized(Size size)
    {
    }

    /// <summary>Called when the window moves.</summary>
    public virtual void OnMoved()
    {
    }

    /// <summary>Called when the window state changes.</summary>
    /// <param name="state">The new state.</param>
    public virtual void OnStateChanged(WindowState state)
    {
    }

    /// <summary>Called when the window's layout direction changes.</summary>
    public virtual void OnDirectionChanged()
    {
    }

    /// <summary>Called when the window's safe-area or on-screen keyboard insets change.</summary>
    public virtual void OnSafeAreaChanged()
    {
    }

    /// <summary>
    /// Called for every press of a pointer in the window (any button of a mouse or a pen, a finger landing), before any
    /// node hears of it: a handler that handles it later, or a popup that a press outside closes, does not hide it. What
    /// a control that closes itself on a press outside it, as WinUI's swipe control does, listens to; the press's node is
    /// <see cref="WindowHost.HitTest(Point)"/> at its position. A press inside one of the window's popups goes to the
    /// popup's window.
    /// </summary>
    /// <param name="pointerEvent">The press, in the window's coordinates.</param>
    public virtual void OnPointerPressed(in PointerEvent pointerEvent)
    {
    }

    /// <summary>
    /// Called for every key pressed (and repeated) in the window, before any node hears of it, whether or not one
    /// handles it later. Keys a popup of the window holds the keyboard for go to the popup's window.
    /// </summary>
    /// <param name="keyEvent">The key.</param>
    public virtual void OnKeyDown(in KeyEvent keyEvent)
    {
    }

    /// <summary>Called when the window begins closing, before <see cref="WindowHost.IsClosed"/> becomes true.</summary>
    public virtual void OnClosing()
    {
    }

    /// <summary>Called when the window has closed and its tree has been torn down.</summary>
    public virtual void OnClosed()
    {
    }
}

public sealed partial class WindowHost
{
    private WindowExtensions? _extensions;

    /// <summary>Whether any optional feature extension or slot has attached to this host.</summary>
    internal bool HasExtensions => _extensions is not null;

    /// <summary>The number of optional extensions currently attached to this host, for tests.</summary>
    internal int ExtensionCount => _extensions?.ExtensionCount ?? 0;

    /// <summary>Returns what is kept in <paramref name="slot"/> for this window, or <see langword="null"/> if nothing is yet.</summary>
    /// <typeparam name="T">The type kept in the slot.</typeparam>
    /// <param name="slot">The slot.</param>
    public T? GetExtension<T>(WindowExtensionSlot<T> slot)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(slot);
        return (T?)_extensions?.GetSlot(slot);
    }

    /// <summary>Keeps <paramref name="value"/> in <paramref name="slot"/> for this window, or clears the slot for <see langword="null"/>.</summary>
    /// <typeparam name="T">The type kept in the slot.</typeparam>
    /// <param name="slot">The slot.</param>
    /// <param name="value">What to keep; a <see cref="WindowExtension"/> gets the window's lifecycle calls.</param>
    public void SetExtension<T>(WindowExtensionSlot<T> slot, T? value)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(slot);
        if (value is null)
            _extensions?.RemoveSlot(slot);
        else
            EnsureExtensions().SetSlot(slot, value);
    }

    /// <summary>Returns what is kept in <paramref name="slot"/> for this window, making it with <paramref name="factory"/> on first use.</summary>
    /// <typeparam name="T">The type kept in the slot.</typeparam>
    /// <param name="slot">The slot.</param>
    /// <param name="factory">Makes it.</param>
    public T GetOrCreateExtension<T>(WindowExtensionSlot<T> slot, Func<T> factory)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(slot);
        ArgumentNullException.ThrowIfNull(factory);
        if (_extensions?.GetSlot(slot) is T existing)
            return existing;
        T created = factory();
        return (T)EnsureExtensions().GetOrInsertSlot(slot, created);
    }

    /// <summary>Returns what is kept in <paramref name="slot"/> for this window, making it with <paramref name="factory"/> on first use.</summary>
    /// <typeparam name="T">The type kept in the slot.</typeparam>
    /// <param name="slot">The slot.</param>
    /// <param name="factory">Makes it for the window.</param>
    public T GetOrCreateExtension<T>(WindowExtensionSlot<T> slot, Func<WindowHost, T> factory)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(slot);
        ArgumentNullException.ThrowIfNull(factory);
        if (_extensions?.GetSlot(slot) is T existing)
            return existing;
        T created = factory(this);
        return (T)EnsureExtensions().GetOrInsertSlot(slot, created);
    }

    /// <summary>The window's waits, created on first use; see <see cref="WindowDelays"/>.</summary>
    internal WindowDelays Delays => (WindowDelays)(EnsureExtensions().Delays ??= new WindowDelays(_clock, this));

    /// <summary>
    /// Asks the platform for a frame at a moment on <see cref="FrameClockNow"/> (<see cref="IPlatformWindow.RequestFrameAfter"/>,
    /// which keeps one request), unless one no later is asked for already. A frame forgets what was asked: whoever still
    /// waits asks again in it.
    /// </summary>
    internal void RequestFrameAt(long due)
    {
        if (_closed || due >= _delayedFrameAt)
            return;
        if (HoldFrame())
            return; // Off the screen: nothing is drawn until the window comes back, which asks for a frame then.
        _delayedFrameAt = due;
        _window?.RequestFrameAfter(TimeSpan.FromTicks(Math.Max(0, due - FrameClockNow().Ticks)));
    }

    private WindowExtensions EnsureExtensions() => _extensions ??= new HostExtensions(this);

    // What WindowInputObserver hears that the window's input, drop and accessibility routing find out: nothing is
    // looked up or made for it, and without an observer nothing happens.

    /// <summary>Text is about to reach the window's focused text field.</summary>
    internal void ObserveText() => _extensions?.Observers?.Text();

    /// <summary>A command is about to reach the window's focused text field: text input too, if it edits the text.</summary>
    internal void ObserveCommand(TextCommand command) => _extensions?.Observers?.Command(command);

    /// <summary>A composition started, or is over, in one of the window's text fields.</summary>
    internal void ObserveComposition(bool started) => _extensions?.Observers?.Composition(started);

    /// <summary>A drop is about to reach the node that takes it.</summary>
    internal void ObserveDrop(Node target, Point position) => _extensions?.Observers?.Drop(target, position);

    /// <summary>An assistive technology's request is about to reach an element of the window.</summary>
    internal void ObserveAccessibilityAction(Node target, SemanticAction action) => _extensions?.Observers?.AccessibilityAction(target, action);

    /// <summary>
    /// Tells a window's <see cref="WindowInputObserver"/>s of its input. Abstract, as <see cref="WindowExtensions"/> is:
    /// only an observer makes the <see cref="ObserverList"/>, so Native AOT trims it from an application without one.
    /// </summary>
    internal abstract class InputObservers
    {
        public abstract void Pointer(in PointerEvent pointerEvent);

        public abstract void Scroll(in ScrollEvent scrollEvent);

        public abstract void Pinch(in PinchEvent pinchEvent);

        public abstract void Key(in KeyEvent keyEvent);

        public abstract void Text();

        public abstract void Command(TextCommand command);

        public abstract void Composition(bool started);

        public abstract void Drop(Node target, Point position);

        public abstract void AccessibilityAction(Node target, SemanticAction action);

        public abstract void Remove(WindowExtension extension);

        public abstract void Clear();
    }

    /// <summary>
    /// The observers, told from the last, as the extensions' hooks are. The array is replaced, never changed, so an
    /// observer that adds or removes one while they are told moves none of the others.
    /// </summary>
    internal sealed class ObserverList(WindowHost host) : InputObservers
    {
        private WindowInputObserver[] _observers = [];

        public void Add(WindowInputObserver observer) => _observers = [.. _observers, observer];

        public override void Remove(WindowExtension extension)
        {
            int index = IndexOf(extension);
            if (index >= 0)
                _observers = [.. _observers.AsSpan(0, index), .. _observers.AsSpan(index + 1)];
        }

        /// <summary>The window has closed: whoever is not told yet of the input that closed it is not.</summary>
        public override void Clear() => _observers = [];

        private int IndexOf(WindowExtension extension)
        {
            for (int i = 0; i < _observers.Length; i++)
            {
                if (ReferenceEquals(_observers[i], extension))
                    return i;
            }

            return -1;
        }

        public Round GetEnumerator() => new(this);

        /// <summary>
        /// The observers there were when an input came, without those removed since. One added since hears the next input.
        /// </summary>
        public struct Round
        {
            private readonly ObserverList _list;
            private readonly WindowInputObserver[] _observers;
            private int _index;

            public Round(ObserverList list)
            {
                _list = list;
                _observers = list._observers;
                _index = _observers.Length;
            }

            public readonly WindowInputObserver Current => _observers[_index];

            public bool MoveNext()
            {
                while (--_index >= 0)
                {
                    if (ReferenceEquals(_observers, _list._observers) || _list.IndexOf(_observers[_index]) >= 0)
                        return true;
                }

                return false;
            }
        }

        public override void Pointer(in PointerEvent pointerEvent)
        {
            foreach (WindowInputObserver observer in this)
                observer.OnPointer(pointerEvent);
        }

        public override void Scroll(in ScrollEvent scrollEvent)
        {
            foreach (WindowInputObserver observer in this)
                observer.OnScroll(scrollEvent);
        }

        public override void Pinch(in PinchEvent pinchEvent)
        {
            foreach (WindowInputObserver observer in this)
                observer.OnPinch(pinchEvent);
        }

        public override void Key(in KeyEvent keyEvent)
        {
            foreach (WindowInputObserver observer in this)
                observer.OnKey(keyEvent);
        }

        public override void Text() => TellOfText(static observer => observer.OnTextInput());

        public override void Command(TextCommand command)
        {
            if (EditsText(command))
                Text();
        }

        public override void Composition(bool started) =>
            TellOfText(started ? static observer => observer.OnCompositionStarted() : static observer => observer.OnCompositionEnded());

        /// <summary>
        /// Outside every scope, as an event of the window reaches the observers: the program may end a composition from
        /// an effect (it sets the bound text, moves the focus or removes the field), which must not track what they read.
        /// </summary>
        private void TellOfText(Action<WindowInputObserver> call)
        {
            using var handling = new HandlingScope(host);
            Scope.Activation activation = Scope.EnterNone();
            try
            {
                foreach (WindowInputObserver observer in this)
                    call(observer);
            }
            finally
            {
                Scope.Exit(activation);
            }
        }

        public override void Drop(Node target, Point position)
        {
            foreach (WindowInputObserver observer in this)
                observer.OnDrop(target, position);
        }

        public override void AccessibilityAction(Node target, SemanticAction action)
        {
            foreach (WindowInputObserver observer in this)
                observer.OnAccessibilityAction(target, action);
        }

        /// <summary>Whether a command changes the text; the others move the caret, select, copy or scroll.</summary>
        private static bool EditsText(TextCommand command) => command is
            TextCommand.DeleteBackward or TextCommand.DeleteForward or TextCommand.DeleteWordBackward or TextCommand.DeleteWordForward or
            TextCommand.DeleteToLineStart or TextCommand.DeleteToLineEnd or TextCommand.DeleteToParagraphStart or TextCommand.DeleteToParagraphEnd or
            TextCommand.DeleteSelection or TextCommand.DeleteToMark or TextCommand.InsertLineBreak or TextCommand.Transpose or TextCommand.Yank or
            TextCommand.UppercaseWord or TextCommand.LowercaseWord or TextCommand.CapitalizeWord or
            TextCommand.Cut or TextCommand.Paste or TextCommand.Undo or TextCommand.Redo;
    }

    /// <summary>
    /// Lazy extension container behind a single field on <see cref="WindowHost"/>.
    /// Abstract so that applications without optional features never construct <see cref="HostExtensions"/>,
    /// allowing Native AOT to trim all optional feature hooks and state.
    /// </summary>
    private abstract class WindowExtensions
    {
        /// <summary>The window's input observers, once it has had one.</summary>
        public InputObservers? Observers { get; protected set; }

        public abstract int ExtensionCount { get; }

        public abstract WindowDelaysHook? Delays { get; set; }

        public abstract WindowLayers? Layers { get; set; }

        public abstract WindowPopups? Popups { get; set; }

        public abstract PopupRole? PopupRole { get; set; }

        public abstract HostMaterial? Material { get; set; }

        public abstract HostBackdrop? Backdrop { get; set; }

        public abstract AppWindow.ControlBinding? Control { get; set; }

        public abstract Node? Opener { get; set; }

        public abstract bool PointerForwarded { get; set; }

        public abstract bool SwallowingPress { get; }

        public abstract bool IsPopup { get; }

        public abstract WindowHost? PopupOwner { get; }

        public abstract PopupNode? PopupNode { get; }

        public abstract string? PopupLanguage { get; }

        public abstract bool IsMountingPopupContent { get; }

        public abstract List<WindowHost>? OpenPopupHosts { get; }

        public abstract WindowLayers? ActiveLayers { get; }

        public abstract Node? ModalRoot { get; }

        public abstract ReadOnlySpan<Node> OverlayRoots { get; }

        public abstract Node? MaterialNode { get; }

        public abstract Color MaterialFill { get; }

        public abstract MaterialRequest SentMaterial { get; }

        public abstract string? OpenTitle { get; }

        public abstract void ClearPointerForwarded();

        public abstract void OnFrameStart(TimeSpan timestamp);

        public abstract void OnAfterLayout();

        public abstract bool LayoutPopup();

        public abstract void LayoutOverlays(LayoutPass pass, Size size);

        public abstract void OnBeforePaint();

        public abstract void OnAfterPaint();

        public abstract bool TryGetClearColor(out Color color);

        public abstract void SetBackdrop(in Backdrop backdrop);

        public abstract bool TryHitTestOverlays(Point point, out Node? hit);

        public abstract bool HandlePointer(in PointerEvent pointerEvent);

        public abstract void OnPointerPressed(in PointerEvent pointerEvent);

        public abstract void OnKeyDown(in KeyEvent keyEvent);

        public abstract WindowHost KeyboardTarget(WindowHost self);

        public abstract bool OnPopupKey(in KeyEvent keyEvent);

        public abstract bool DismissOnEscape();

        public abstract void OnFocusChanged(bool focused);

        public abstract Theme? ResolvePopupTheme();

        public abstract void OnThemeChanged();

        public abstract void OnPopupsThemeChanged();

        public abstract void OnResized(Size size);

        public abstract void OnMoved();

        public abstract void OnStateChanged(WindowState state);

        public abstract void OnDirectionChanged();

        public abstract void OnSafeAreaChanged();

        public abstract void OnPlacementChanged();

        public abstract void OnMaterialSupportChanged();

        public abstract bool OnCloseRequested();

        public abstract void ClosePopups();

        public abstract void HidePopups();

        public abstract void OnClosing();

        public abstract void OnClosed();

        public abstract object? GetSlot(object key);

        public abstract void SetSlot(object key, object value);

        public abstract object GetOrInsertSlot(object key, object value);

        public abstract void RemoveSlot(object key);
    }

    private sealed class HostExtensions(WindowHost host) : WindowExtensions
    {
        private struct SlotEntry
        {
            public object Key;
            public object Value;
        }

        private SlotEntry[]? _slots;
        private int _slotCount;
        private WindowExtension[]? _hooked;
        private int _hookedCount;
        private bool _swallowingPress;

        public override WindowDelaysHook? Delays { get; set; }

        public override WindowLayers? Layers { get; set; }

        public override WindowPopups? Popups { get; set; }

        public override PopupRole? PopupRole { get; set; }

        public override HostMaterial? Material { get; set; }

        public override HostBackdrop? Backdrop { get; set; }

        public override AppWindow.ControlBinding? Control { get; set; }

        public override Node? Opener { get; set; }

        public override bool PointerForwarded { get; set; }

        public override bool SwallowingPress => _swallowingPress;

        public override int ExtensionCount =>
            _slotCount +
            (Delays is not null ? 1 : 0) +
            (Layers is not null ? 1 : 0) +
            (Popups is not null ? 1 : 0) +
            (PopupRole is not null ? 1 : 0) +
            (Material is not null ? 1 : 0) +
            (Backdrop is not null ? 1 : 0) +
            (Control is not null ? 1 : 0);

        public override bool IsPopup => PopupRole is not null;

        public override WindowHost? PopupOwner => PopupRole?.Owner;

        public override PopupNode? PopupNode => PopupRole?.Node;

        public override string? PopupLanguage => PopupRole?.Node.LanguageAt();

        public override bool IsMountingPopupContent => PopupRole is { IsMountingContent: true };

        public override List<WindowHost>? OpenPopupHosts => Popups?.Open;

        public override WindowLayers? ActiveLayers => Layers;

        public override Node? ModalRoot => Layers?.ModalRoot;

        public override ReadOnlySpan<Node> OverlayRoots => Layers is not null ? Layers.RootsSpan : default;

        public override Node? MaterialNode => Material?.Node;

        public override Color MaterialFill => Material?.Fill ?? default;

        public override MaterialRequest SentMaterial => Material?.Sent ?? default;

        public override string? OpenTitle => Control?.OpenTitle;

        public override void ClearPointerForwarded() => PointerForwarded = false;

        public override void OnFrameStart(TimeSpan timestamp)
        {
            Delays?.Wake(timestamp);
            for (int i = 0; i < _hookedCount; i++)
                _hooked![i].OnFrameStart(timestamp);
        }

        public override void OnAfterLayout()
        {
            Popups?.Update();
            for (int i = 0; i < _hookedCount; i++)
                _hooked![i].OnAfterLayout();
        }

        public override bool LayoutPopup()
        {
            if (PopupRole is not { } role)
                return false;
            role.Layout();
            return true;
        }

        public override void LayoutOverlays(LayoutPass pass, Size size) => Layers?.Layout(pass, size);

        public override void OnBeforePaint()
        {
            Material?.BeforePaint();
            for (int i = 0; i < _hookedCount; i++)
                _hooked![i].OnBeforePaint();
        }

        public override void OnAfterPaint()
        {
            Material?.AfterPaint();
            for (int i = 0; i < _hookedCount; i++)
                _hooked![i].OnAfterPaint();
        }

        public override bool TryGetClearColor(out Color color)
        {
            if (Backdrop is { } backdrop)
            {
                color = backdrop.ClearColor(host);
                return true;
            }

            color = default;
            return false;
        }

        public override void SetBackdrop(in Backdrop backdrop)
        {
            if (Backdrop is { } existing)
                existing.Set(backdrop);
            else if (!backdrop.IsSolid)
                Backdrop = new WindowBackdrop(backdrop);
        }

        public override bool TryHitTestOverlays(Point point, out Node? hit)
        {
            if (Layers is { Count: > 0 } layers && layers.TryHitTest(point, out hit))
                return true;
            hit = null;
            return false;
        }

        // From the last, so that an extension may remove itself (or one before it) as it hears.
        public override void OnPointerPressed(in PointerEvent pointerEvent)
        {
            for (int i = _hookedCount - 1; i >= 0; i--)
            {
                if (i < _hookedCount)
                    _hooked![i].OnPointerPressed(pointerEvent);
            }
        }

        public override void OnKeyDown(in KeyEvent keyEvent)
        {
            for (int i = _hookedCount - 1; i >= 0; i--)
            {
                if (i < _hookedCount)
                    _hooked![i].OnKeyDown(keyEvent);
            }
        }

        public override bool HandlePointer(in PointerEvent pointerEvent)
        {
            if (PopupRole is { } role && role.ForwardsPointer(pointerEvent))
                return true;
            if (Observers is { } observers)
            {
                observers.Pointer(pointerEvent); // Once, in the window that takes it, and before a press that closes a popup is swallowed.
                if (host._closed)
                    return true;
            }

            if ((Popups is not null || PopupRole is not null || _swallowingPress) && PressDismisses(pointerEvent))
                return true;
            return false;
        }

        /// <summary>
        /// Whether a press on a node both dismisses the popups and reaches the node (WinUI's
        /// <c>OverlayInputPassThroughElement</c>): a text box's selection handle, taken while its edit menu is open.
        /// </summary>
        private bool PressDismisses(in PointerEvent pointerEvent)
        {
            if (pointerEvent.Kind == PointerEventKind.Down)
            {
                bool dismissed = Popups is { HasOpen: true } layer && layer.DismissForPress();
                if (dismissed && IActsForFocusedNode.IsIn(host.HitTest(pointerEvent.Position)))
                    return false; // Dismissed, and the press goes on to what it landed on.
                if (dismissed)
                {
                    // Its release is swallowed too, unless the press came from a popup's margin: that popup is gone with
                    // the press, and its release with it.
                    _swallowingPress = !PointerForwarded;
                    return true;
                }

                return false;
            }

            if (_swallowingPress && pointerEvent.Kind is PointerEventKind.Up or PointerEventKind.Cancel)
            {
                _swallowingPress = false;
                return true;
            }

            return false;
        }

        public override WindowHost KeyboardTarget(WindowHost self) =>
            Popups is { HasOpen: true } layer ? layer.KeyboardTarget() : self;

        public override bool OnPopupKey(in KeyEvent keyEvent) => PopupRole!.OnKey(keyEvent);

        public override bool DismissOnEscape() =>
            Popups is { HasOpen: true } popups && popups.DismissOnEscape();

        public override void OnFocusChanged(bool focused)
        {
            Popups?.OnFocusChanged(focused);
            for (int i = 0; i < _hookedCount; i++)
                _hooked![i].OnFocusChanged(focused);
        }

        public override Theme? ResolvePopupTheme() => PopupRole?.ResolveTheme();

        public override void OnThemeChanged()
        {
            Popups?.OnThemeChanged();
            Control?.OnThemeChanged();
            for (int i = 0; i < _hookedCount; i++)
                _hooked![i].OnThemeChanged();
        }

        public override void OnPopupsThemeChanged() => Popups?.OnThemeChanged();

        public override void OnResized(Size size)
        {
            Control?.OnResized(size);
            PopupRole?.OnPlacementChanged();
            for (int i = 0; i < _hookedCount; i++)
                _hooked![i].OnResized(size);
        }

        public override void OnMoved()
        {
            Control?.OnMoved();
            for (int i = 0; i < _hookedCount; i++)
                _hooked![i].OnMoved();
        }

        public override void OnStateChanged(WindowState state)
        {
            Control?.OnStateChanged(state);
            for (int i = 0; i < _hookedCount; i++)
                _hooked![i].OnStateChanged(state);
        }

        public override void OnDirectionChanged()
        {
            Control?.OnDirectionChanged();
            for (int i = 0; i < _hookedCount; i++)
                _hooked![i].OnDirectionChanged();
        }

        public override void OnSafeAreaChanged()
        {
            Control?.OnSafeAreaChanged();
            for (int i = 0; i < _hookedCount; i++)
                _hooked![i].OnSafeAreaChanged();
        }

        public override void OnPlacementChanged() => PopupRole?.OnPlacementChanged();

        public override void OnMaterialSupportChanged()
        {
            Backdrop?.OnSupportChanged();
            Material?.OnSupportChanged();
        }

        public override bool OnCloseRequested()
        {
            if (PopupRole is not { } role)
                return false;
            role.OnCloseRequested();
            return true;
        }

        public override void ClosePopups() => Popups?.CloseAll();

        public override void HidePopups() => Popups?.CloseForHiddenOwner();

        public override void OnClosing()
        {
            Popups?.CloseAll();
            Layers?.CloseAll();
            for (int i = 0; i < _hookedCount; i++)
                _hooked![i].OnClosing();
        }

        public override void OnClosed()
        {
            PopupRole?.Owner.OpenPopups?.OnPopupClosed(host);
            Delays?.Clear();

            WindowExtension[]? hooked = _hooked;
            int hookedCount = _hookedCount;
            _hooked = null;
            _hookedCount = 0;
            Observers?.Clear();
            if (hooked is not null)
            {
                for (int i = 0; i < hookedCount; i++)
                {
                    hooked[i].OnClosed();
                    hooked[i] = null!;
                }
            }

            Delays = null;
            Layers = null;
            Popups = null;
            PopupRole = null;
            Material = null;
            Backdrop = null;
            Control = null;
            Opener = null;
            _swallowingPress = false;
            PointerForwarded = false;
            if (_slots is not null && _slotCount > 0)
            {
                Array.Clear(_slots, 0, _slotCount);
                _slotCount = 0;
            }
        }

        public override object? GetSlot(object key)
        {
            SlotEntry[]? slots = _slots;
            for (int i = 0; i < _slotCount; i++)
            {
                if (ReferenceEquals(slots![i].Key, key))
                    return slots[i].Value;
            }

            return null;
        }

        public override void SetSlot(object key, object value)
        {
            for (int i = 0; i < _slotCount; i++)
            {
                if (ReferenceEquals(_slots![i].Key, key))
                {
                    object previous = _slots[i].Value;
                    if (ReferenceEquals(previous, value))
                        return;
                    if (previous is WindowExtension oldHook)
                        RemoveHook(oldHook);
                    _slots[i].Value = value;
                    if (value is WindowExtension newHook)
                        AddHook(newHook);
                    return;
                }
            }

            InsertSlot(key, value);
        }

        public override object GetOrInsertSlot(object key, object value)
        {
            for (int i = 0; i < _slotCount; i++)
            {
                if (ReferenceEquals(_slots![i].Key, key))
                    return _slots[i].Value;
            }

            InsertSlot(key, value);
            return value;
        }

        public override void RemoveSlot(object key)
        {
            for (int i = 0; i < _slotCount; i++)
            {
                if (ReferenceEquals(_slots![i].Key, key))
                {
                    object previous = _slots[i].Value;
                    for (int j = i + 1; j < _slotCount; j++)
                        _slots[j - 1] = _slots[j];
                    _slots[--_slotCount] = default;
                    if (previous is WindowExtension hook)
                        RemoveHook(hook);
                    return;
                }
            }
        }

        private void InsertSlot(object key, object value)
        {
            if (_slots is null)
                _slots = new SlotEntry[2];
            else if (_slotCount == _slots.Length)
                Array.Resize(ref _slots, _slotCount * 2);

            _slots[_slotCount++] = new SlotEntry { Key = key, Value = value };
            if (value is WindowExtension hook)
                AddHook(hook);
        }

        private void AddHook(WindowExtension extension)
        {
            if (_hooked is null)
                _hooked = new WindowExtension[2];
            else if (_hookedCount == _hooked.Length)
                Array.Resize(ref _hooked, _hookedCount * 2);

            _hooked[_hookedCount++] = extension;
            if (extension is WindowInputObserver observer)
                Observers = observer.AddTo(Observers, host);
        }

        private void RemoveHook(WindowExtension extension)
        {
            Observers?.Remove(extension);
            if (_hooked is null)
                return;
            for (int i = 0; i < _hookedCount; i++)
            {
                if (ReferenceEquals(_hooked[i], extension))
                {
                    for (int j = i + 1; j < _hookedCount; j++)
                        _hooked[j - 1] = _hooked[j];
                    _hooked[--_hookedCount] = null!;
                    return;
                }
            }
        }
    }
}

/// <summary>
/// A node that floats above the window for the focused node, such as a text box's selection handle: a press on it reaches
/// it even when the press light-dismisses the window's popups, and leaves focus where it is.
/// </summary>
internal interface IActsForFocusedNode
{
    /// <summary>Whether <paramref name="hit"/> is such a node or inside one.</summary>
    static bool IsIn(Node? hit)
    {
        for (Node? node = hit; node is not null; node = node.Parent)
        {
            if (node is IActsForFocusedNode)
                return true;
        }

        return false;
    }
}
