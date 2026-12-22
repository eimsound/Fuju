using Fuju.Accessibility;
using Fuju.Platform;

namespace Fuju;

/// <summary>
/// A <see cref="WindowExtension"/> that also hears of everything the user does in the window: the pointer, scrolling,
/// a pinch, the keyboard, text and an input method, a drop, and an assistive technology's actions. It only listens: it
/// cannot handle or stop an input, and what the application does by itself (scrolling, moving focus, setting a value)
/// is not reported. It overrides only the calls it uses, and is attached as any extension is
/// (<see cref="WindowHost.GetOrCreateExtension{T}(WindowExtensionSlot{T}, Func{WindowHost, T})"/>).
/// </summary>
/// <remarks>
/// <para>
/// <b>Each input is reported once, to the observers of the window that takes it.</b> A popup is a window of its own: a
/// key, text or a composition goes to the popup that holds the keyboard, although the system gives it to the window
/// that opened the popup; and the pointer in the margin around a popup's content goes to the window under it. A press
/// outside a popup that only closes it is an input of the window it lands in, and so is its release. To hear a window's
/// popups too, attach an observer to each of <see cref="WindowHost.OpenPopupHosts"/> from
/// <see cref="WindowExtension.OnAfterLayout"/>: a popup is there in the frame that opens it, before any input reaches it.
/// </para>
/// <para>
/// A call comes before anything handles the input, whether or not something handles it later; only a composition's start
/// and end come once the text field has them. What the input is for is then what the window says:
/// <see cref="WindowHost.HitTest(Point)"/> at its position for the pointer, scrolling and a pinch,
/// <see cref="WindowHost.FocusedNode"/> for keys and text. The window looks for no node on an observer's behalf, and
/// reporting allocates nothing.
/// </para>
/// <para>
/// <see cref="WindowExtension.OnPointerPressed"/> and <see cref="WindowExtension.OnKeyDown"/>, which every extension has,
/// differ: a press in a popup's margin reaches the extensions of both windows, and a key a popup takes reaches none.
/// </para>
/// </remarks>
public abstract class WindowInputObserver : WindowExtension
{
    /// <summary>Creates an observer.</summary>
    protected WindowInputObserver()
    {
    }

    /// <summary>
    /// Joins a window's observers, the first with a new list. Virtual so that Native AOT keeps the list only in an
    /// application with an observer: where no class derives from this one, nothing can call the body.
    /// </summary>
    internal virtual WindowHost.InputObservers AddTo(WindowHost.InputObservers? observers, WindowHost host)
    {
        var list = (WindowHost.ObserverList?)observers ?? new WindowHost.ObserverList(host);
        list.Add(this);
        return list;
    }

    /// <summary>
    /// Called for every event of a mouse, a pen or a finger: a press, a release, a move, leaving the window, and a press
    /// the system or a drag took over (<see cref="PointerEventKind.Cancel"/>). Fingers that pan or pinch are reported as
    /// the pointers they are; the glide after a pan is not an input.
    /// </summary>
    /// <param name="pointerEvent">The event, in the window's coordinates.</param>
    public virtual void OnPointer(in PointerEvent pointerEvent)
    {
    }

    /// <summary>
    /// Called for every scroll of a wheel or a trackpad, with the momentum the system adds once the fingers have left
    /// (<see cref="ScrollEvent.IsMomentum"/>), whether or not anything under the pointer scrolls.
    /// </summary>
    /// <param name="scrollEvent">The scroll, in the window's coordinates.</param>
    public virtual void OnScroll(in ScrollEvent scrollEvent)
    {
    }

    /// <summary>Called for every step of a trackpad's pinch or rotation, whether or not anything under the pointer takes it.</summary>
    /// <param name="pinchEvent">The pinch, in the window's coordinates.</param>
    public virtual void OnPinch(in PinchEvent pinchEvent)
    {
    }

    /// <summary>
    /// Called for every key pressed, repeated or released, a modifier key alone included. A key that types gives its
    /// text as well (<see cref="OnTextInput"/>).
    /// </summary>
    /// <param name="keyEvent">The key, with the modifiers held.</param>
    public virtual void OnKey(in KeyEvent keyEvent)
    {
    }

    /// <summary>
    /// Called when the system's text input edits the focused text field: text typed, accepted by an input method or put in
    /// place of other text by it (an autocorrection, a suggestion), or an editing command (an on-screen keyboard's delete
    /// key, <c>Paste</c> in the system's menu bar or edit menu). The text itself is not given.
    /// </summary>
    public virtual void OnTextInput()
    {
    }

    /// <summary>Called when an input method has started to compose text in the focused text field.</summary>
    public virtual void OnCompositionStarted()
    {
    }

    /// <summary>
    /// Called once the composition is over, however it ended: accepted, given up, or ended because the field or the
    /// window lost focus. Every <see cref="OnCompositionStarted"/> is followed by one while the window is open.
    /// </summary>
    public virtual void OnCompositionEnded()
    {
    }

    /// <summary>
    /// Called when the user drops something on a node that takes it, before the node's drop handler runs. A drop nothing
    /// takes is not reported, nor is a drag on its way.
    /// </summary>
    /// <param name="target">The node that receives the drop.</param>
    /// <param name="position">Where it was dropped, in the window's coordinates.</param>
    public virtual void OnDrop(Node target, Point position)
    {
    }

    /// <summary>
    /// Called when an assistive technology asks an element to do something (a screen reader's click, a new value, a
    /// scroll), before the element does it.
    /// </summary>
    /// <param name="target">The element's node.</param>
    /// <param name="action">What it is asked to do.</param>
    public virtual void OnAccessibilityAction(Node target, SemanticAction action)
    {
    }
}
