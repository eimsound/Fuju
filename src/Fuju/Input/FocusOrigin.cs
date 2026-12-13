namespace Fuju.Input;

/// <summary>
/// Where focus comes from, which decides whether it is shown as keyboard focus (the <c>FocusVisible</c> style) and
/// whether it is scrolled into view: WinUI's <c>FocusState</c> given to <c>Control.Focus</c>, and the web's
/// <c>:focus-visible</c> heuristic with <c>focus({ preventScroll })</c>.
/// </summary>
public enum FocusOrigin : byte
{
    /// <summary>
    /// The program, on its own account (a dialog focusing its first field): shown as keyboard focus when the user last
    /// used the keyboard, and scrolled into view.
    /// </summary>
    Program,

    /// <summary>
    /// A pointer: a press the node handles itself, or focus a control passes on for a press (an editor focused as it is
    /// pressed). Never shown as keyboard focus, and never scrolled: the press was where the user was looking.
    /// </summary>
    Pointer,

    /// <summary>
    /// The keyboard: a control moving focus with arrow keys among its parts, or a shortcut that focuses a field. Shown as
    /// keyboard focus, and scrolled into view.
    /// </summary>
    Keyboard,
}
