using Android.Text;
using Android.Views;
using Android.Views.InputMethods;
using Fuju.Platform;
using Java.Lang;
using System.Runtime.Versioning;

namespace Fuju.Android.Input;

/// <summary>
/// Connects Android's soft keyboard and IME (<see cref="BaseInputConnection"/>) to <see cref="AndroidWindow"/>'s
/// composition and text input callbacks.
/// </summary>
/// <remarks>
/// The input method sees the text box's text (<see cref="TextInputContent"/>), offsets the core's UTF-16 ones: it reads
/// around the caret, puts a word back in composition (<c>setComposingRegion</c>), replaces and deletes around the caret,
/// moves the selection and asks whether a capital is due, as with an <c>EditText</c>. It reads at most
/// <see cref="ReadLimit"/> characters at a time, a window around the caret, so a long document costs it no more than a
/// short one. A text box that keeps its text to itself (a password box) shows the input method its composition alone,
/// and what would act on the text it cannot see is off: suggestions, autocorrection and automatic capitals.
/// </remarks>
internal sealed class FujuInputConnection : BaseInputConnection
{
    /// <summary>
    /// The most text read at once, and the window of text around the selection the input method gets when it starts.
    /// Source: Android's <c>EditorInfo.MEMORY_EFFICIENT_TEXT_LENGTH</c>, the size <c>setInitialSurroundingText</c> keeps.
    /// </summary>
    internal const int ReadLimit = 2048;

    private readonly AndroidWindow _window;
    private bool _composing;
    private string _composingText = "";
    private int _extractToken = -1; // The extracted-text request being monitored, or -1.

    public FujuInputConnection(View targetView, AndroidWindow window)
        : base(targetView, fullEditor: false)
    {
        _window = window;
    }

    public bool IsComposing => _composing;

    // ---- Composition ----

    public override bool SetComposingText(ICharSequence? text, int newCursorPosition)
    {
        string value = text?.ToString() ?? "";
        using AndroidWindow.InputMethodCall call = _window.FromInputMethod();
        if (value.Length == 0)
        {
            if (_composing)
            {
                // Empty composing text replaces the composing text: it is gone, and what it replaced with it.
                _composing = false;
                _composingText = "";
                _window.OnInputMethodCommit(default, endComposition: true, always: true);
            }
            return true;
        }

        if (!_composing)
        {
            _composing = true;
            _window.OnInputMethodCompositionStart();
        }

        _composingText = value;
        int caret = newCursorPosition > 0
            ? System.Math.Min(value.Length + newCursorPosition - 1, value.Length)
            : System.Math.Clamp(-newCursorPosition, 0, value.Length);
        _window.OnInputMethodCompositionUpdate(value.AsSpan(), caret, 0, []);
        return true;
    }

    /// <summary>The input method puts text already there back in composition: the word it suggests for again.</summary>
    public override bool SetComposingRegion(int start, int end)
    {
        if (!_window.ShowsText)
            return false;
        using AndroidWindow.InputMethodCall call = _window.FromInputMethod();
        CommitAsItStands();
        if (start > end)
            (start, end) = (end, start);
        TextInputContent content = _window.TextContent;
        start = System.Math.Clamp(start, 0, content.Length);
        end = System.Math.Clamp(end, start, content.Length);
        if (start == end)
            return true;
        string text = _window.ReadText(start, end - start);
        int caret = content.Caret;
        _window.OnInputMethodSelect(start, end);
        _composing = true;
        _composingText = text;
        _window.OnInputMethodCompositionStart();
        // The caret stays where it was, inside the composition or at one of its ends.
        _window.OnInputMethodCompositionUpdate(text.AsSpan(), System.Math.Clamp(caret - start, 0, text.Length), 0, []);
        return true;
    }

    public override bool CommitText(ICharSequence? text, int newCursorPosition)
    {
        string value = text?.ToString() ?? "";
        using AndroidWindow.InputMethodCall call = _window.FromInputMethod();
        bool wasComposing = _composing;
        _composing = false;
        _composingText = "";
        if (value.Length > 0 || wasComposing)
            _window.OnInputMethodCommit(value.AsSpan(), endComposition: wasComposing, always: true);
        return true;
    }

    public override bool FinishComposingText()
    {
        if (!_composing)
            return true;
        using AndroidWindow.InputMethodCall call = _window.FromInputMethod();
        CommitAsItStands();
        return true;
    }

    /// <summary>The composition, as it stands, becomes text.</summary>
    private void CommitAsItStands()
    {
        if (!_composing)
            return;
        string pending = _composingText;
        _composing = false;
        _composingText = "";
        _window.OnInputMethodCommit(pending.AsSpan(), endComposition: true, always: true);
    }

    /// <summary>The core ended the composition itself (a tap elsewhere): the input method learns it from the selection.</summary>
    internal void ForgetComposition()
    {
        _composing = false;
        _composingText = "";
    }

    // ---- The text around the caret ----

    public override ICharSequence? GetTextBeforeCursorFormatted(int n, GetTextFlags flags)
    {
        if (!_window.ShowsText)
            return new Java.Lang.String("");
        int end = _window.TextContent.SelectionStart;
        int start = System.Math.Max(0, end - System.Math.Clamp(n, 0, ReadLimit));
        return new Java.Lang.String(_window.ReadWholeCharacters(ref start, end));
    }

    public override ICharSequence? GetTextAfterCursorFormatted(int n, GetTextFlags flags)
    {
        if (!_window.ShowsText)
            return new Java.Lang.String("");
        int start = _window.TextContent.SelectionEnd;
        int end = System.Math.Min(_window.TextContent.Length, start + System.Math.Clamp(n, 0, ReadLimit));
        return new Java.Lang.String(_window.ReadWholeCharacters(ref start, end));
    }

    public override ICharSequence? GetSelectedTextFormatted(GetTextFlags flags)
    {
        if (!_window.ShowsText)
            return null;
        TextInputContent content = _window.TextContent;
        int length = content.SelectionEnd - content.SelectionStart;
        if (length == 0)
            return null;
        // More than a window's worth is refused, as an editor may: the input method does without it.
        return length > ReadLimit ? null : new Java.Lang.String(_window.ReadText(content.SelectionStart, length));
    }

    public override ExtractedText? GetExtractedText(ExtractedTextRequest? request, GetTextFlags flags)
    {
        if (!_window.ShowsText)
            return null;
        if (((int)flags & 1) != 0) // GET_EXTRACTED_TEXT_MONITOR: changes follow through updateExtractedText.
            _extractToken = request?.Token ?? 0;
        int limit = request is { HintMaxChars: > 0 } ? System.Math.Min(request.HintMaxChars, ReadLimit) : ReadLimit;
        return Extract(limit);
    }

    /// <summary>A window of the text around the selection, at most <paramref name="limit"/> characters, as extracted text.</summary>
    private ExtractedText Extract(int limit)
    {
        TextInputContent content = _window.TextContent;
        (int start, int end) = WindowAround(content, limit);
        string text = _window.ReadWholeCharacters(ref start, end);
        return new ExtractedText
        {
            Text = new Java.Lang.String(text),
            StartOffset = start,
            SelectionStart = content.SelectionStart - start,
            SelectionEnd = content.SelectionEnd - start,
            PartialStartOffset = -1,
            PartialEndOffset = -1,
            Flags = _window.TextPurpose == TextInputPurpose.MultilineText ? 0 : ExtractedTextFlags.SingleLine,
        };
    }

    /// <summary>A window of the text with the selection in it, at most <paramref name="limit"/> long unless the selection is longer.</summary>
    internal static (int Start, int End) WindowAround(in TextInputContent content, int limit)
    {
        int selectionStart = content.SelectionStart, selectionEnd = content.SelectionEnd;
        int room = System.Math.Max(0, limit - (selectionEnd - selectionStart));
        int start = System.Math.Max(0, selectionStart - (room / 2));
        int end = System.Math.Min(content.Length, selectionEnd + room - (selectionStart - start));
        start = System.Math.Max(0, System.Math.Min(start, end - System.Math.Max(limit, selectionEnd - selectionStart)));
        return (start, end);
    }

    /// <summary>After a change: the input method that monitors the extracted text gets it again.</summary>
    internal void ReportExtractedText(InputMethodManager imm, View view)
    {
        if (_extractToken >= 0 && _window.ShowsText)
            imm.UpdateExtractedText(view, _extractToken, Extract(ReadLimit));
    }

    public override bool SetSelection(int start, int end)
    {
        if (!_window.ShowsText)
            return base.SetSelection(start, end);
        using AndroidWindow.InputMethodCall call = _window.FromInputMethod();
        CommitAsItStands();
        _window.OnInputMethodSelect(start, end);
        return true;
    }

    /// <summary>
    /// The input method replaces a range with its suggestion (Android 14 on): what the composition holds stays, the
    /// range becomes the text, and the caret goes where it says, as <c>finishComposingText</c>, <c>setSelection</c> and
    /// <c>commitText</c> would leave it.
    /// </summary>
    [SupportedOSPlatform("android34.0")]
    public override bool ReplaceText(int start, int end, ICharSequence? text, int newCursorPosition, TextAttribute? textAttribute)
    {
        if (!_window.ShowsText)
            return false;
        using AndroidWindow.InputMethodCall call = _window.FromInputMethod();
        CommitAsItStands();
        if (start > end)
            (start, end) = (end, start);
        int length = _window.TextContent.Length;
        start = System.Math.Clamp(start, 0, length);
        end = System.Math.Clamp(end, start, length);
        string value = text?.ToString() ?? "";
        _window.OnInputMethodReplace(start, end - start, value);
        int caret = newCursorPosition > 0 ? start + value.Length + newCursorPosition - 1 : start + newCursorPosition;
        caret = System.Math.Clamp(caret, 0, _window.TextContent.Length);
        _window.OnInputMethodSelect(caret, caret);
        return true;
    }

    /// <summary>
    /// The text around the selection, the composition and whether a capital is due, at once (Android 13 on), for an
    /// input method starting or resynchronising.
    /// </summary>
    [SupportedOSPlatform("android33.0")]
    public override TextSnapshot? TakeSnapshot()
    {
        if (!_window.ShowsText)
            return null;
        TextInputContent content = _window.TextContent;
        (int start, int end) = WindowAround(content, ReadLimit);
        SurroundingText around = new(new Java.Lang.String(_window.ReadWholeCharacters(ref start, end)),
            content.SelectionStart - start, content.SelectionEnd - start, start);
        CapitalizationMode caps = GetCursorCapsMode(
            CapitalizationMode.Characters | CapitalizationMode.Words | CapitalizationMode.Sentences);
        return new TextSnapshot(around, content.CompositionStart, content.CompositionEnd, (int)caps);
    }

    /// <summary>
    /// An input method reports a correction it makes itself through the other calls; a text view only flashes it, and a
    /// text box takes it as done.
    /// </summary>
    public override bool CommitCorrection(CorrectionInfo? correctionInfo) => true;

    public override bool DeleteSurroundingText(int beforeLength, int afterLength)
    {
        using AndroidWindow.InputMethodCall call = _window.FromInputMethod();
        if (!_window.ShowsText)
        {
            if (_composing)
            {
                _composing = false;
                _composingText = "";
                _window.OnInputMethodCompositionEnd();
                return true;
            }

            for (int i = 0; i < beforeLength; i++)
                _window.OnInputMethodCommand(TextCommand.DeleteBackward);
            for (int i = 0; i < afterLength; i++)
                _window.OnInputMethodCommand(TextCommand.DeleteForward);
            return true;
        }

        CommitAsItStands();
        TextInputContent content = _window.TextContent;
        int after = System.Math.Clamp(afterLength, 0, content.Length - content.SelectionEnd);
        if (after > 0)
            _window.OnInputMethodReplace(content.SelectionEnd, after, default);
        int before = System.Math.Clamp(beforeLength, 0, content.SelectionStart);
        if (before > 0)
            _window.OnInputMethodReplace(content.SelectionStart - before, before, default);
        return true;
    }

    public override bool DeleteSurroundingTextInCodePoints(int beforeLength, int afterLength)
    {
        if (!_window.ShowsText)
            return DeleteSurroundingText(beforeLength, afterLength);
        // Code points to UTF-16 units, over the text around the selection.
        TextInputContent content = _window.TextContent;
        int readBefore = System.Math.Min(content.SelectionStart, System.Math.Clamp(beforeLength, 0, ReadLimit) * 2);
        string before = _window.ReadText(content.SelectionStart - readBefore, readBefore);
        string after = _window.ReadText(content.SelectionEnd, System.Math.Clamp(afterLength, 0, ReadLimit) * 2);
        int beforeUnits = 0;
        for (int i = before.Length; i > 0 && beforeLength > 0; beforeLength--)
        {
            int step = i >= 2 && char.IsSurrogatePair(before[i - 2], before[i - 1]) ? 2 : 1;
            i -= step;
            beforeUnits += step;
        }

        int afterUnits = 0;
        for (int i = 0; i < after.Length && afterLength > 0; afterLength--)
        {
            int step = i + 1 < after.Length && char.IsSurrogatePair(after[i], after[i + 1]) ? 2 : 1;
            i += step;
            afterUnits += step;
        }

        return DeleteSurroundingText(beforeUnits, afterUnits);
    }

    /// <summary>
    /// Whether a capital is due at the caret, from the text before it, as <c>EditText</c> answers; never where the
    /// purpose takes no capitals or the text is not shown.
    /// </summary>
    public override CapitalizationMode GetCursorCapsMode(CapitalizationMode reqModes)
    {
        if (!_window.ShowsText || _window.TextPurpose is not (TextInputPurpose.Text or TextInputPurpose.MultilineText))
            return 0;
        int end = _window.TextContent.SelectionStart;
        int start = System.Math.Max(0, end - 256); // Ours: enough to reach back over spaces and quotes to a sentence's end.
        string before = _window.ReadText(start, end - start);
        return TextUtils.GetCapsMode(before, before.Length, reqModes);
    }

    /// <summary>The input method's own Cut, Copy, Paste and Select All (a clipboard bar, a long press on a key).</summary>
    public override bool PerformContextMenuAction(int id)
    {
        TextCommand command = id switch
        {
            global::Android.Resource.Id.SelectAll => TextCommand.SelectAll,
            global::Android.Resource.Id.Cut => TextCommand.Cut,
            global::Android.Resource.Id.Copy => TextCommand.Copy,
            global::Android.Resource.Id.Paste => TextCommand.Paste,
            _ => TextCommand.None,
        };
        if (command == TextCommand.None)
            return false;
        _window.OnInputMethodCommand(command);
        return true;
    }

    public override bool PerformEditorAction(ImeAction actionCode)
    {
        int action = (int)actionCode;
        if (action is (int)ImeAction.Done or (int)ImeAction.Go or (int)ImeAction.Search or (int)ImeAction.Send or (int)ImeAction.Next)
        {
            _window.OnInputMethodEnter();
            return true;
        }
        return base.PerformEditorAction(actionCode);
    }

    public override void CloseConnection()
    {
        ResetComposition();
        _extractToken = -1;
        base.CloseConnection();
    }

    internal void ResetComposition()
    {
        if (!_composing)
            return;
        _composing = false;
        _composingText = "";
        _window.OnInputMethodCompositionEnd();
    }

    /// <summary>
    /// The input type for a purpose, as an <c>EditText</c> declared for it has: free text gets suggestions,
    /// autocorrection and a capital at the start of each sentence; addresses and searches their own kind, whose
    /// keyboards neither correct nor capitalise; a password nothing. Without the text (<paramref name="showsText"/> false)
    /// suggestions are off.
    /// </summary>
    internal static InputTypes InputTypeFor(TextInputPurpose purpose, bool showsText)
    {
        InputTypes noText = showsText ? 0 : InputTypes.TextFlagNoSuggestions;
        InputTypes prose = showsText ? InputTypes.TextFlagCapSentences | InputTypes.TextFlagAutoCorrect : InputTypes.TextFlagNoSuggestions;
        return purpose switch
        {
            TextInputPurpose.MultilineText => InputTypes.ClassText | InputTypes.TextFlagMultiLine | prose,
            TextInputPurpose.Password => InputTypes.ClassText | InputTypes.TextVariationPassword,
            TextInputPurpose.Number => InputTypes.ClassNumber | InputTypes.NumberFlagDecimal | InputTypes.NumberFlagSigned,
            TextInputPurpose.Phone => InputTypes.ClassPhone,
            TextInputPurpose.Email => InputTypes.ClassText | InputTypes.TextVariationEmailAddress | noText,
            TextInputPurpose.Url => InputTypes.ClassText | InputTypes.TextVariationUri | noText,
            TextInputPurpose.Search => InputTypes.ClassText | noText,
            _ => InputTypes.ClassText | prose,
        };
    }

    internal static ImeFlags ImeOptionsFor(TextInputPurpose purpose) => purpose switch
    {
        TextInputPurpose.Search => (ImeFlags)ImeAction.Search | ImeFlags.NoExtractUi | ImeFlags.NoFullscreen,
        TextInputPurpose.Url => (ImeFlags)ImeAction.Go | ImeFlags.NoExtractUi | ImeFlags.NoFullscreen,
        TextInputPurpose.Email or TextInputPurpose.Phone or TextInputPurpose.Number => (ImeFlags)ImeAction.Done | ImeFlags.NoExtractUi | ImeFlags.NoFullscreen,
        TextInputPurpose.MultilineText => (ImeFlags)ImeAction.None | ImeFlags.NoExtractUi | ImeFlags.NoFullscreen,
        _ => (ImeFlags)ImeAction.Done | ImeFlags.NoExtractUi | ImeFlags.NoFullscreen,
    };
}
