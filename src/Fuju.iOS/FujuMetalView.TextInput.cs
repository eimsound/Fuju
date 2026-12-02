extern alias ios;

using ios::CoreGraphics;
using ios::Foundation;
using Fuju.Platform;
using ios::UIKit;

namespace Fuju.iOS;

/// <summary>
/// The keyboard's side of the view: <see cref="IUITextInput"/>, through which the software keyboard, a hardware
/// keyboard's text and input methods (marked text: pinyin, kana, Hangul) reach <see cref="iOSWindow"/>.
/// </summary>
/// <remarks>
/// As on macOS, the document the keyboard sees is the marked text alone: it composes, and its candidates sit at the
/// caret the core reported, but it does not see the text around the caret. Features that read that text (autocorrection,
/// spell checking, automatic capitals, smart punctuation) are off, because they would act on text they cannot see.
/// </remarks>
internal sealed partial class FujuMetalView : IUITextInput, IUITextInputTraits
{
    private UITextInputStringTokenizer? _tokenizer;

    // ---- UIKeyInput ----

    [Export("hasText")]
    public bool HasText => true; // Backspace stays enabled: the text box's text is not the document's.

    [Export("insertText:")]
    public void InsertText(string text) => _window?.OnTextInsert(text);

    [Export("deleteBackward")]
    public void DeleteBackward() => _window?.OnTextDeleteBackward();

    // ---- UITextInputTraits ----

    [Export("keyboardType")]
    public UIKeyboardType KeyboardType { get; set; } = UIKeyboardType.Default;

    [Export("returnKeyType")]
    public UIReturnKeyType ReturnKeyType { get; set; } = UIReturnKeyType.Default;

    [Export("secureTextEntry")]
    public bool SecureTextEntry { get; set; }

    [Export("autocorrectionType")]
    public UITextAutocorrectionType AutocorrectionType { get; set; } = UITextAutocorrectionType.No;

    [Export("spellCheckingType")]
    public UITextSpellCheckingType SpellCheckingType { get; set; } = UITextSpellCheckingType.No;

    [Export("autocapitalizationType")]
    public UITextAutocapitalizationType AutocapitalizationType { get; set; } = UITextAutocapitalizationType.None;

    [Export("smartQuotesType")]
    public UITextSmartQuotesType SmartQuotesType { get; set; } = UITextSmartQuotesType.No;

    [Export("smartDashesType")]
    public UITextSmartDashesType SmartDashesType { get; set; } = UITextSmartDashesType.No;

    [Export("smartInsertDeleteType")]
    public UITextSmartInsertDeleteType SmartInsertDeleteType { get; set; } = UITextSmartInsertDeleteType.No;

    internal void ApplyTextTraits(TextInputPurpose purpose)
    {
        SecureTextEntry = purpose == TextInputPurpose.Password;
        KeyboardType = purpose switch
        {
            TextInputPurpose.Number => UIKeyboardType.DecimalPad,
            TextInputPurpose.Phone => UIKeyboardType.PhonePad,
            TextInputPurpose.Email => UIKeyboardType.EmailAddress,
            TextInputPurpose.Url => UIKeyboardType.Url,
            _ => UIKeyboardType.Default,
        };
        ReturnKeyType = purpose switch
        {
            TextInputPurpose.Search => UIReturnKeyType.Search,
            TextInputPurpose.Url => UIReturnKeyType.Go,
            TextInputPurpose.MultilineText => UIReturnKeyType.Default,
            _ => UIReturnKeyType.Done,
        };
    }

    // ---- UITextInput: the document is the marked text ----

    private string Marked => _window?.MarkedText ?? "";

    // The binding declares these results non-null; the protocol answers nil for none.

    [Export("markedTextRange")]
    public UITextRange MarkedTextRange => Marked.Length > 0 ? new FujuTextRange(0, Marked.Length) : null!;

    [Export("selectedTextRange")]
    public UITextRange? SelectedTextRange
    {
        get
        {
            (int start, int length) = _window?.MarkedSelection ?? default;
            return new FujuTextRange(start, start + length);
        }
        set
        {
            if (value is FujuTextRange range)
                _window?.SelectInMarkedText(range.StartOffset, range.EndOffset - range.StartOffset);
        }
    }

    [Export("markedTextStyle")]
    public NSDictionary? MarkedTextStyle { get; set; }

    [Export("beginningOfDocument")]
    public UITextPosition BeginningOfDocument => new FujuTextPosition(0);

    [Export("endOfDocument")]
    public UITextPosition EndOfDocument => new FujuTextPosition(Marked.Length);

    [Export("inputDelegate")]
    public NSObject? WeakInputDelegate { get; set; }

    internal IUITextInputDelegate? InputDelegate => WeakInputDelegate as IUITextInputDelegate;

    [Export("tokenizer")]
    public NSObject WeakTokenizer => _tokenizer ??= new UITextInputStringTokenizer(this);

    [Export("textInputView")]
    public UIView TextInputView => this;

    [Export("selectionAffinity")]
    public UITextStorageDirection SelectionAffinity { get; set; } = UITextStorageDirection.Forward;

    [Export("textInRange:")]
    public string TextInRange(UITextRange range)
    {
        string marked = Marked;
        if (range is not FujuTextRange r)
            return "";
        int start = Math.Clamp(r.StartOffset, 0, marked.Length);
        int end = Math.Clamp(r.EndOffset, start, marked.Length);
        return marked[start..end];
    }

    [Export("replaceRange:withText:")]
    public void ReplaceText(UITextRange range, string text) => _window?.OnTextInsert(text);

    [Export("setMarkedText:selectedRange:")]
    public void SetMarkedText(string? markedText, NSRange selectedRange) =>
        _window?.OnSetMarkedText(markedText ?? "", (int)Math.Min(selectedRange.Location, int.MaxValue), (int)Math.Min(selectedRange.Length, int.MaxValue));

    [Export("unmarkText")]
    public void UnmarkText() => _window?.OnUnmarkText();

    [Export("textRangeFromPosition:toPosition:")]
    public UITextRange GetTextRange(UITextPosition fromPosition, UITextPosition toPosition)
    {
        int from = Offset(fromPosition), to = Offset(toPosition);
        return new FujuTextRange(Math.Min(from, to), Math.Max(from, to));
    }

    [Export("positionFromPosition:offset:")]
    public UITextPosition GetPosition(UITextPosition fromPosition, nint offset)
    {
        long target = Offset(fromPosition) + (long)offset;
        return target >= 0 && target <= Marked.Length ? new FujuTextPosition((int)target) : null!;
    }

    [Export("positionFromPosition:inDirection:offset:")]
    public UITextPosition GetPosition(UITextPosition fromPosition, UITextLayoutDirection inDirection, nint offset) => inDirection switch
    {
        UITextLayoutDirection.Right => GetPosition(fromPosition, offset),
        UITextLayoutDirection.Left => GetPosition(fromPosition, -offset),
        _ => null!, // The marked text is one line.
    };

    [Export("comparePosition:toPosition:")]
    public NSComparisonResult ComparePosition(UITextPosition first, UITextPosition second) =>
        Offset(first).CompareTo(Offset(second)) switch
        {
            < 0 => NSComparisonResult.Ascending,
            > 0 => NSComparisonResult.Descending,
            _ => NSComparisonResult.Same,
        };

    [Export("offsetFromPosition:toPosition:")]
    public nint GetOffsetFromPosition(UITextPosition fromPosition, UITextPosition toPosition) => Offset(toPosition) - Offset(fromPosition);

    [Export("positionWithinRange:farthestInDirection:")]
    public UITextPosition GetPositionWithinRange(UITextRange range, UITextLayoutDirection direction) =>
        direction is UITextLayoutDirection.Left or UITextLayoutDirection.Up ? range.Start : range.End;

    [Export("characterRangeByExtendingPosition:inDirection:")]
    public UITextRange GetCharacterRange(UITextPosition byExtendingPosition, UITextLayoutDirection direction)
    {
        int at = Offset(byExtendingPosition);
        return direction is UITextLayoutDirection.Left or UITextLayoutDirection.Up
            ? new FujuTextRange(Math.Max(0, at - 1), at)
            : new FujuTextRange(at, Math.Min(Marked.Length, at + 1));
    }

    [Export("baseWritingDirectionForPosition:inDirection:")]
    public NSWritingDirection GetBaseWritingDirection(UITextPosition position, UITextStorageDirection direction) => NSWritingDirection.Natural;

    [Export("setBaseWritingDirection:forRange:")]
    public void SetBaseWritingDirectionforRange(NSWritingDirection writingDirection, UITextRange range)
    {
    }

    [Export("firstRectForRange:")]
    public CGRect GetFirstRectForRange(UITextRange range) => CaretRect();

    [Export("caretRectForPosition:")]
    public CGRect GetCaretRectForPosition(UITextPosition? position) => CaretRect();

    [Export("selectionRectsForRange:")]
    public UITextSelectionRect[] GetSelectionRects(UITextRange range) => [];

    [Export("closestPositionToPoint:")]
    public UITextPosition GetClosestPositionToPoint(CGPoint point) => new FujuTextPosition(Marked.Length);

    [Export("closestPositionToPoint:withinRange:")]
    public UITextPosition GetClosestPositionToPoint(CGPoint point, UITextRange withinRange) => withinRange.End;

    [Export("characterRangeAtPoint:")]
    public UITextRange GetCharacterRangeAtPoint(CGPoint point) => new FujuTextRange(Marked.Length, Marked.Length);

    private CGRect CaretRect()
    {
        Rect caret = _window?.CaretBounds ?? default;
        return new CGRect(caret.X, caret.Y, Math.Max(caret.Width, 1), caret.Height);
    }

    private static int Offset(UITextPosition? position) => position is FujuTextPosition p ? p.Offset : 0;

    /// <summary>
    /// Tells the keyboard the document changed under it (the core ended a composition, or the caret moved), so that it
    /// drops its candidates and asks again.
    /// </summary>
    internal void NotifyDocumentChanged()
    {
        IUITextInputDelegate? inputDelegate = InputDelegate;
        inputDelegate?.TextWillChange(this);
        inputDelegate?.TextDidChange(this);
    }

    /// <summary>Tells the keyboard the selection moved (the caret went elsewhere), so that it places its candidates again.</summary>
    internal void NotifySelectionChanged()
    {
        IUITextInputDelegate? inputDelegate = InputDelegate;
        inputDelegate?.SelectionWillChange(this);
        inputDelegate?.SelectionDidChange(this);
    }
}

/// <summary>A place in the marked text, in UTF-16 code units.</summary>
internal sealed class FujuTextPosition(int offset) : UITextPosition
{
    public int Offset { get; } = offset;
}

/// <summary>A range of the marked text, in UTF-16 code units.</summary>
internal sealed class FujuTextRange(int start, int end) : UITextRange
{
    public int StartOffset { get; } = start;

    public int EndOffset { get; } = end;

    public override UITextPosition Start => new FujuTextPosition(StartOffset);

    public override UITextPosition End => new FujuTextPosition(EndOffset);

    public override bool IsEmpty => StartOffset == EndOffset;
}
