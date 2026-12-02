using Fuju.Platform;

namespace Fuju.Linux.X11;

/// <summary>The X11 window's side of the input method (<see cref="X11InputMethod"/>).</summary>
internal sealed partial class X11Window
{
    /// <summary>The state field of the X key event being handled (the modifiers before it, as X reports them).</summary>
    private ushort _keyState;

    /// <summary>An input method's accepted text: typed, then a composition in progress ends.</summary>
    public void OnInputMethodCommit(ReadOnlySpan<char> text) => CommitText(text);

    /// <summary>An input method's preedit changed, with its clauses if it marks any; an empty one ends its composition without text.</summary>
    public void OnInputMethodPreedit(ReadOnlySpan<char> text, int selectionStart, int selectionLength, ReadOnlySpan<CompositionClause> clauses = default)
    {
        // An input method's empty preedit does not end a dead-key sequence of the compose table.
        if (text.Length == 0 && !IsInputMethodComposing)
            return;
        UpdateComposition(text, selectionStart, selectionLength, platform: false, clauses);
    }

    /// <summary>A key the input method sends back (<c>ForwardKeyEvent</c>).</summary>
    public void OnInputMethodKey(in KeyEvent keyEvent, bool reported, ReadOnlySpan<char> text) =>
        ReportForwardedKey(keyEvent, reported, text);

    protected override bool ForwardToInputMethod(uint keycode, uint keysym, KeyModifiers modifiers, bool pressed) =>
        _display.InputMethod is { } inputMethod &&
        inputMethod.ProcessKey(this, keycode, keysym, _keyState, pressed, reported: !pressed || !IsComposing);

    protected override void ResetInputMethod() => _display.InputMethod?.Reset(this);
}
