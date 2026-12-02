using System.Text;
using Fuju.Linux.Interop;
using Fuju.Linux.Wayland.Interop;
using Fuju.Linux.Wayland.Protocols;
using Fuju.Platform;

namespace Fuju.Linux.Wayland;

/// <summary>
/// The seat's <c>zwp_text_input_v3</c>: tells the compositor's input method where text goes and maps its answers onto
/// the contract's composition protocol.
/// </summary>
/// <remarks>
/// <para>
/// The compositor sends <c>enter</c> for the surface that has the keyboard focus. While the focused window takes text
/// (<see cref="IPlatformWindow.SetTextInput"/>), the object is enabled, with the content type of the element and the
/// caret rectangle, and each change is committed; when it stops taking text, it is disabled.
/// </para>
/// <para>
/// Answers arrive as <c>preedit_string</c>, <c>commit_string</c> and <c>delete_surrounding_text</c> followed by
/// <c>done</c>, and are applied at <c>done</c>: committed text is reported through
/// <see cref="IWindowEvents.OnTextInput"/>, then the preedit as the composition (its UTF-8 cursor offsets converted to
/// UTF-16). An empty preedit after a non-empty one ends the composition, after the committed text if there is any.
/// The platform sends no surrounding text, so deletions of surrounding text are not applied (an input method that
/// relies on them, for reconversion, cannot do it).
/// </para>
/// <para>
/// With an input method active, the compositor routes key presses to it first and forwards to the application only
/// those it does not consume: on Wayland, the input method sees a key before <see cref="IWindowEvents.OnKey"/> does.
/// </para>
/// </remarks>
internal sealed unsafe class WaylandTextInput : WaylandListener, IDisposable
{
    private readonly WaylandDisplay _display;
    private readonly WaylandSeat _seat;
    private nint _textInput;
    private WaylandWindow? _entered;
    private WaylandWindow? _enteredPopup; // The popup whose surface was entered (a grabbing popup with the focus), if not _entered's.
    private bool _enabled;
    private uint _commits;

    // Pending state until done.
    private string? _pendingPreedit;
    private int _pendingCursorBegin;
    private int _pendingCursorEnd;
    private string? _pendingCommit;
    private bool _hadPreedit;

    public WaylandTextInput(WaylandDisplay display, WaylandSeat seat, nint textInput)
        : base(display.Platform)
    {
        _display = display;
        _seat = seat;
        _textInput = textInput;
        Listen(textInput);
    }

    /// <summary>The window the compositor sent <c>enter</c> for.</summary>
    public WaylandWindow? Entered => _entered;

    /// <summary>Whether the object is enabled.</summary>
    public bool IsEnabled => _enabled;

    /// <summary>The window's text input state changed (or it was entered): enable, update or disable.</summary>
    public void Update(WaylandWindow window, in TextInputState state)
    {
        if (_textInput == 0 || window != _entered)
            return;
        if (state.IsActive)
        {
            if (!_enabled)
            {
                ZwpTextInputV3.Enable(_textInput);
                _enabled = true;
            }
            (uint hint, uint purpose) = ContentType(state.Purpose);
            ZwpTextInputV3.SetContentType(_textInput, hint, purpose);
            Rect caret = state.CaretBounds;
            if (_enteredPopup is { } popup)
            {
                // The state is in the root window's coordinates; the rectangle is in those of the surface entered.
                Point origin = popup.SurfaceOriginInRoot();
                caret = new Rect(caret.X - origin.X, caret.Y - origin.Y, caret.Width, caret.Height);
            }
            ZwpTextInputV3.SetCursorRectangle(_textInput, (int)MathF.Floor(caret.X), (int)MathF.Floor(caret.Y),
                Math.Max(1, (int)MathF.Ceiling(caret.Width)), Math.Max(1, (int)MathF.Ceiling(caret.Height)));
            ZwpTextInputV3.Commit(_textInput);
            _commits++;
        }
        else if (_enabled)
        {
            ZwpTextInputV3.Disable(_textInput);
            ZwpTextInputV3.Commit(_textInput);
            _commits++;
            _enabled = false;
            _hadPreedit = false;
        }
    }

    public void OnWindowDestroyed(WaylandWindow window)
    {
        if (_entered == window)
        {
            _entered = null;
            _enteredPopup = null;
            _enabled = false;
        }
        else if (_enteredPopup == window)
        {
            _enteredPopup = null; // The compositor moves the focus back, with a leave and an enter.
        }
    }

    public void Dispose()
    {
        if (_textInput != 0)
            ZwpTextInputV3.Destroy(_textInput);
        _textInput = 0;
        ReleaseHandle();
    }

    internal static (uint Hint, uint Purpose) ContentType(TextInputPurpose purpose) => purpose switch
    {
        TextInputPurpose.MultilineText => (ZwpTextInputV3.ContentHint.Multiline, ZwpTextInputV3.ContentPurpose.Normal),
        TextInputPurpose.Password => (ZwpTextInputV3.ContentHint.HiddenText | ZwpTextInputV3.ContentHint.SensitiveData, ZwpTextInputV3.ContentPurpose.Password),
        TextInputPurpose.Number => (ZwpTextInputV3.ContentHint.None, ZwpTextInputV3.ContentPurpose.Number),
        TextInputPurpose.Phone => (ZwpTextInputV3.ContentHint.None, ZwpTextInputV3.ContentPurpose.Phone),
        TextInputPurpose.Email => (ZwpTextInputV3.ContentHint.None, ZwpTextInputV3.ContentPurpose.Email),
        TextInputPurpose.Url => (ZwpTextInputV3.ContentHint.None, ZwpTextInputV3.ContentPurpose.Url),
        TextInputPurpose.Search => (ZwpTextInputV3.ContentHint.None, ZwpTextInputV3.ContentPurpose.Normal),
        _ => (ZwpTextInputV3.ContentHint.None, ZwpTextInputV3.ContentPurpose.Normal),
    };

    protected override void OnEvent(nint proxy, uint opcode, WlArgument* args)
    {
        switch (opcode)
        {
            case ZwpTextInputV3.Events.Enter:
            {
                // A popup's text input is its root window's (LinuxWindow's popup part), wherever the compositor sends it.
                WaylandWindow? surface = _display.WindowOf(args[0].O);
                _entered = surface?.FocusRoot;
                _enteredPopup = surface != _entered ? surface : null;
                _enabled = false;
                if (_entered is not null)
                    Update(_entered, _entered.TextInputState);
                return;
            }
            case ZwpTextInputV3.Events.Leave:
            {
                // The compositor has disabled the object for the surface; the composition is gone with the focus.
                WaylandWindow? window = _entered;
                _entered = null;
                _enteredPopup = null;
                _enabled = false;
                _hadPreedit = false;
                _pendingPreedit = _pendingCommit = null;
                window?.OnTextInputLeft();
                return;
            }
            case ZwpTextInputV3.Events.PreeditString:
                _pendingPreedit = args[0].S == null ? null : Utf8(args[0].S);
                _pendingCursorBegin = args[1].I;
                _pendingCursorEnd = args[2].I;
                return;
            case ZwpTextInputV3.Events.CommitString:
                _pendingCommit = args[0].S == null ? null : Utf8(args[0].S);
                return;
            case ZwpTextInputV3.Events.DeleteSurroundingText:
                return;
            case ZwpTextInputV3.Events.Done:
                Apply();
                return;
        }
    }

    private void Apply()
    {
        string? commit = _pendingCommit;
        string? preedit = _pendingPreedit;
        int begin = _pendingCursorBegin;
        int end = _pendingCursorEnd;
        _pendingCommit = _pendingPreedit = null;
        WaylandWindow? window = _entered;
        if (window is null || !window.TextInputState.IsActive)
            return;

        bool hasPreedit = !string.IsNullOrEmpty(preedit);
        if (!string.IsNullOrEmpty(commit))
        {
            // Accepted text first; the composition ends after it unless a new preedit follows at once.
            window.OnInputMethodCommit(commit, endComposition: !hasPreedit);
        }
        if (hasPreedit)
        {
            // Offsets are bytes of UTF-8; -1 for both hides the cursor (shown here as a caret at the end).
            int start = begin < 0 ? preedit!.Length : Utf16Offset(preedit!, begin);
            int stop = end < 0 ? start : Utf16Offset(preedit!, end);
            window.OnInputMethodPreedit(preedit!, Math.Min(start, stop), Math.Abs(stop - start));
        }
        else if (_hadPreedit && string.IsNullOrEmpty(commit))
        {
            window.OnInputMethodPreedit("", 0, 0);
        }
        _hadPreedit = hasPreedit;
    }

    /// <summary>The UTF-16 offset of a UTF-8 byte offset into <paramref name="text"/>.</summary>
    internal static int Utf16Offset(string text, int utf8Offset)
    {
        int bytes = 0;
        for (int i = 0; i < text.Length; i++)
        {
            if (bytes >= utf8Offset)
                return i;
            char c = text[i];
            if (char.IsHighSurrogate(c) && i + 1 < text.Length)
            {
                bytes += 4;
                i++;
            }
            else
            {
                bytes += c < 0x80 ? 1 : c < 0x800 ? 2 : 3;
            }
        }
        return text.Length;
    }

    private static string Utf8(byte* text) => Encoding.UTF8.GetString(text, (int)Libc.strlen(text));
}
