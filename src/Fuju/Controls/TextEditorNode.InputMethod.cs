using Fuju.Input;
using Fuju.Platform;

namespace Fuju;

/// <summary>The text around the caret, as the input method sees and edits it (<see cref="TextInputContent"/>).</summary>
public sealed partial class TextEditorNode
{
    // A password keeps its text to itself: the input method sees only its composition, and its suggestions stay off.
    TextInputContent ITextInputTarget.Content => _editor.IsPassword
        ? default
        : new TextInputContent(_editor.Document.Length, _editor.Anchor, _editor.Caret, _editor.CompositionStart, _editor.CompositionLength, _editor.Owner.CurrentVersion);

    string ITextInputTarget.ReadText(int start, int length)
    {
        if (_editor.IsPassword)
            return "";
        start = Math.Max(0, start);
        return _editor.Document.GetText(start, (int)Math.Min((long)start + Math.Max(0, length), int.MaxValue));
    }

    void ITextInputTarget.ReplaceText(int start, int length, ReadOnlySpan<char> text)
    {
        _interpretPerformed = true;
        if (!IsEffectivelyEnabled || _editor.IsPassword)
            return;
        PrepareForInput();
        start = Math.Max(0, start);
        _editor.ReplaceFromInputMethod(start, (int)Math.Min((long)start + Math.Max(0, length), int.MaxValue), text);
    }

    void ITextInputTarget.SelectText(int anchor, int caret)
    {
        _interpretPerformed = true;
        if (!IsEffectivelyEnabled)
            return;
        PrepareForInput();
        _editor.SelectFromInputMethod(anchor, caret);
    }
}
