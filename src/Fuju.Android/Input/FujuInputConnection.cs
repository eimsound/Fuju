using Android.OS;
using Android.Text;
using Android.Views;
using Android.Views.InputMethods;
using Fuju.Platform;
using Java.Lang;

namespace Fuju.Android.Input;

/// <summary>
/// Connects Android's soft keyboard and IME (<see cref="BaseInputConnection"/>) to <see cref="AndroidWindow"/>'s
/// composition and text input callbacks.
/// </summary>
/// <remarks>
/// As on iOS and macOS, the input method sees its composition but not the text around the caret, which is the core's.
/// What would act on that text is turned off: suggestions and autocorrection (a keyboard that cannot see the word
/// before the caret suggests and commits the wrong one) and automatic capitals.
/// </remarks>
internal sealed class FujuInputConnection : BaseInputConnection
{
    private readonly AndroidWindow _window;
    private bool _composing;
    private string _composingText = "";

    public FujuInputConnection(View targetView, AndroidWindow window)
        : base(targetView, fullEditor: false)
    {
        _window = window;
    }

    public bool IsComposing => _composing;

    public override bool SetComposingText(ICharSequence? text, int newCursorPosition)
    {
        string value = text?.ToString() ?? "";
        if (value.Length == 0)
        {
            if (_composing)
            {
                _composing = false;
                _composingText = "";
                _window.OnInputMethodCompositionEnd();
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

    public override bool CommitText(ICharSequence? text, int newCursorPosition)
    {
        string value = text?.ToString() ?? "";
        bool wasComposing = _composing;
        _composing = false;
        _composingText = "";
        if (value.Length > 0)
            _window.OnInputMethodCommit(value.AsSpan(), endComposition: wasComposing);
        else if (wasComposing)
            _window.OnInputMethodCompositionEnd();
        return true;
    }

    public override bool FinishComposingText()
    {
        if (!_composing)
            return true;
        string pending = _composingText;
        _composing = false;
        _composingText = "";
        if (pending.Length > 0)
            _window.OnInputMethodCommit(pending.AsSpan(), endComposition: true);
        else
            _window.OnInputMethodCompositionEnd();
        return true;
    }

    public override bool DeleteSurroundingText(int beforeLength, int afterLength)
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

    public override bool DeleteSurroundingTextInCodePoints(int beforeLength, int afterLength) =>
        DeleteSurroundingText(beforeLength, afterLength);

    /// <summary>No automatic capitals: the text before the caret, which decides them, is not known here.</summary>
    public override CapitalizationMode GetCursorCapsMode(CapitalizationMode reqModes) => 0;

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

    internal static InputTypes InputTypeFor(TextInputPurpose purpose) => purpose switch
    {
        TextInputPurpose.MultilineText => InputTypes.ClassText | InputTypes.TextFlagMultiLine | InputTypes.TextFlagNoSuggestions,
        TextInputPurpose.Password => InputTypes.ClassText | InputTypes.TextVariationPassword,
        TextInputPurpose.Number => InputTypes.ClassNumber | InputTypes.NumberFlagDecimal | InputTypes.NumberFlagSigned,
        TextInputPurpose.Phone => InputTypes.ClassPhone,
        TextInputPurpose.Email => InputTypes.ClassText | InputTypes.TextVariationEmailAddress | InputTypes.TextFlagNoSuggestions,
        TextInputPurpose.Url => InputTypes.ClassText | InputTypes.TextVariationUri | InputTypes.TextFlagNoSuggestions,
        _ => InputTypes.ClassText | InputTypes.TextFlagNoSuggestions,
    };

    internal static ImeFlags ImeOptionsFor(TextInputPurpose purpose) => purpose switch
    {
        TextInputPurpose.Search => (ImeFlags)ImeAction.Search | ImeFlags.NoExtractUi | ImeFlags.NoFullscreen,
        TextInputPurpose.Url => (ImeFlags)ImeAction.Go | ImeFlags.NoExtractUi | ImeFlags.NoFullscreen,
        TextInputPurpose.Email or TextInputPurpose.Phone or TextInputPurpose.Number => (ImeFlags)ImeAction.Done | ImeFlags.NoExtractUi | ImeFlags.NoFullscreen,
        TextInputPurpose.MultilineText => (ImeFlags)ImeAction.None | ImeFlags.NoExtractUi | ImeFlags.NoFullscreen,
        _ => (ImeFlags)ImeAction.Done | ImeFlags.NoExtractUi | ImeFlags.NoFullscreen,
    };
}
