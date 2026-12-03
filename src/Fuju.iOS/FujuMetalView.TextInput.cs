extern alias ios;

using ios::CoreGraphics;
using ios::Foundation;
using ios::ObjCRuntime;
using Fuju.Platform;
using ios::UIKit;

namespace Fuju.iOS;

/// <summary>
/// The keyboard's side of the view: <see cref="IUITextInput"/>, through which the software keyboard, a hardware
/// keyboard's text and input methods (marked text: pinyin, kana, Hangul) reach <see cref="iOSWindow"/>.
/// </summary>
/// <remarks>
/// The keyboard's document is the text box's text (<see cref="TextInputContent"/>), offsets the core's UTF-16 ones, read
/// when the keyboard asks: so it suggests, corrects, capitalises the start of a sentence and replaces words through
/// <c>replaceRange:withText:</c>, as in a <c>UITextField</c>. A text box that keeps its text to itself (a password box)
/// shows the keyboard its marked text alone, and what would act on the text it cannot see is off. A range's rectangle
/// is where its first line is shown and a point's position the character under it (<see cref="IWindowEvents.ReadTextBounds"/>,
/// <see cref="IWindowEvents.HitTestText"/>); the caret's rectangle is the caret.
/// </remarks>
internal sealed partial class FujuMetalView : IUITextInput, IUITextInputTraits
{
    private UITextInputStringTokenizer? _tokenizer;

    // ---- UIKeyInput ----

    [Export("hasText")]
    public bool HasText => _window is not { ShowsText: true } window || window.DocumentLength > 0; // Without the text, Backspace stays enabled.

    [Export("insertText:")]
    public void InsertText(string text) => _window?.OnTextInsert(text);

    [Export("deleteBackward")]
    public void DeleteBackward() => _window?.OnTextDeleteBackward();

    // ---- The standard edit actions: the edit menu, a hardware keyboard's shortcuts, the keyboard's buttons ----

    public override bool CanPerform(Selector action, NSObject? withSender) =>
        _window?.CanPerformEditAction(action) ?? base.CanPerform(action, withSender);

    public override void Cut(NSObject? sender) => _window?.PerformEditAction(TextCommand.Cut);

    public override void Copy(NSObject? sender) => _window?.PerformEditAction(TextCommand.Copy);

    public override void Paste(NSObject? sender) => _window?.PerformEditAction(TextCommand.Paste);

    public override void SelectAll(NSObject? sender) => _window?.PerformEditAction(TextCommand.SelectAll);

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

    // Inline predictions arrive as marked text the system draws grey; a text box would draw them as a composition.
    [Export("inlinePredictionType")]
    public UITextInlinePredictionType InlinePredictionType { get; set; } = UITextInlinePredictionType.No;

    /// <summary>
    /// The keyboard for a purpose, as a <c>UITextField</c> configured for it has: free text gets suggestions,
    /// autocorrection, spell checking, smart punctuation and a capital at the start of each sentence; addresses, numbers
    /// and search queries none of the capitals and corrections; a password nothing at all, as secure text entry has.
    /// Without the text (<paramref name="showsText"/> false) everything that would act on it is off.
    /// </summary>
    internal void ApplyTextTraits(TextInputPurpose purpose, bool showsText)
    {
        SecureTextEntry = purpose == TextInputPurpose.Password;
        KeyboardType = purpose switch
        {
            TextInputPurpose.Number => UIKeyboardType.DecimalPad,
            TextInputPurpose.Phone => UIKeyboardType.PhonePad,
            TextInputPurpose.Email => UIKeyboardType.EmailAddress,
            TextInputPurpose.Url => UIKeyboardType.Url,
            TextInputPurpose.Search => UIKeyboardType.WebSearch,
            _ => UIKeyboardType.Default,
        };
        ReturnKeyType = purpose switch
        {
            TextInputPurpose.Search => UIReturnKeyType.Search,
            TextInputPurpose.Url => UIReturnKeyType.Go,
            TextInputPurpose.MultilineText => UIReturnKeyType.Default,
            _ => UIReturnKeyType.Done,
        };

        bool prose = showsText && purpose is TextInputPurpose.Text or TextInputPurpose.MultilineText;
        bool corrects = prose || (showsText && purpose == TextInputPurpose.Search);
        AutocorrectionType = corrects ? UITextAutocorrectionType.Yes : UITextAutocorrectionType.No;
        SpellCheckingType = corrects ? UITextSpellCheckingType.Yes : UITextSpellCheckingType.No;
        AutocapitalizationType = prose ? UITextAutocapitalizationType.Sentences : UITextAutocapitalizationType.None;
        SmartQuotesType = prose ? UITextSmartQuotesType.Yes : UITextSmartQuotesType.No;
        SmartDashesType = prose ? UITextSmartDashesType.Yes : UITextSmartDashesType.No;
        SmartInsertDeleteType = prose ? UITextSmartInsertDeleteType.Yes : UITextSmartInsertDeleteType.No;
    }

    // ---- UITextInput: the document is the text box's text (or, without it, the marked text) ----

    private int Length => _window?.DocumentLength ?? 0;

    // The binding declares these results non-null; the protocol answers nil for none.

    [Export("markedTextRange")]
    public UITextRange MarkedTextRange
    {
        get
        {
            (int start, int end) = _window?.MarkedRange ?? (-1, -1);
            return start >= 0 ? new FujuTextRange(start, end) : null!;
        }
    }

    [Export("selectedTextRange")]
    public UITextRange? SelectedTextRange
    {
        get
        {
            (int start, int end) = _window?.SelectedRange ?? default;
            return new FujuTextRange(start, end);
        }
        set
        {
            if (value is FujuTextRange range)
                _window?.OnSelectRange(range.StartOffset, range.EndOffset);
        }
    }

    [Export("markedTextStyle")]
    public NSDictionary? MarkedTextStyle { get; set; }

    [Export("beginningOfDocument")]
    public UITextPosition BeginningOfDocument => new FujuTextPosition(0);

    [Export("endOfDocument")]
    public UITextPosition EndOfDocument => new FujuTextPosition(Length);

    [Export("inputDelegate")]
    public NSObject? WeakInputDelegate { get; set; }

    // UIKit's delegate is a private class: its managed wrapper is a plain NSObject, so the protocol's own wrapper is asked for.
    internal IUITextInputDelegate? InputDelegate => WeakInputDelegate is { } d
        ? d as IUITextInputDelegate ?? ios::ObjCRuntime.Runtime.GetINativeObject<IUITextInputDelegate>(d.Handle, false)
        : null;

    [Export("tokenizer")]
    public NSObject WeakTokenizer => _tokenizer ??= new UITextInputStringTokenizer(this);

    [Export("textInputView")]
    public UIView TextInputView => this;

    [Export("selectionAffinity")]
    public UITextStorageDirection SelectionAffinity { get; set; } = UITextStorageDirection.Forward;

    [Export("textInRange:")]
    public string TextInRange(UITextRange range)
    {
        if (range is not FujuTextRange r || _window is not { } window)
            return "";
        int length = window.DocumentLength;
        int start = Math.Clamp(r.StartOffset, 0, length);
        return window.TextIn(start, Math.Clamp(r.EndOffset, start, length));
    }

    [Export("replaceRange:withText:")]
    public void ReplaceText(UITextRange range, string text)
    {
        if (range is FujuTextRange r)
            _window?.OnReplaceRange(Math.Clamp(r.StartOffset, 0, Length), Math.Clamp(r.EndOffset, 0, Length), text ?? "");
    }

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
        return target >= 0 && target <= Length ? new FujuTextPosition((int)target) : null!;
    }

    [Export("positionFromPosition:inDirection:offset:")]
    public UITextPosition GetPosition(UITextPosition fromPosition, UITextLayoutDirection inDirection, nint offset) => inDirection switch
    {
        UITextLayoutDirection.Right => GetPosition(fromPosition, offset),
        UITextLayoutDirection.Left => GetPosition(fromPosition, -offset),
        _ => null!, // Lines are the core's: no position above or below is known here.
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
            : new FujuTextRange(at, Math.Min(Length, at + 1));
    }

    [Export("baseWritingDirectionForPosition:inDirection:")]
    public NSWritingDirection GetBaseWritingDirection(UITextPosition position, UITextStorageDirection direction) => NSWritingDirection.Natural;

    [Export("setBaseWritingDirection:forRange:")]
    public void SetBaseWritingDirectionforRange(NSWritingDirection writingDirection, UITextRange range)
    {
    }

    [Export("firstRectForRange:")]
    public CGRect GetFirstRectForRange(UITextRange range) =>
        range is FujuTextRange r && _window is { } window ? Visible(window.TextBounds(r.StartOffset, r.EndOffset)) : CaretRect();

    [Export("caretRectForPosition:")]
    public CGRect GetCaretRectForPosition(UITextPosition? position) => CaretRect();

    [Export("selectionRectsForRange:")]
    public UITextSelectionRect[] GetSelectionRects(UITextRange range) => [];

    [Export("closestPositionToPoint:")]
    public UITextPosition GetClosestPositionToPoint(CGPoint point) =>
        new FujuTextPosition(_window?.TextIndexAt(point) ?? _window?.SelectedRange.End ?? 0);

    [Export("closestPositionToPoint:withinRange:")]
    public UITextPosition GetClosestPositionToPoint(CGPoint point, UITextRange withinRange)
    {
        if (withinRange is not FujuTextRange r || _window?.TextIndexAt(point) is not { } at)
            return withinRange.End;
        return new FujuTextPosition(Math.Clamp(at, r.StartOffset, r.EndOffset));
    }

    [Export("characterRangeAtPoint:")]
    public UITextRange GetCharacterRangeAtPoint(CGPoint point)
    {
        if (_window?.TextIndexAt(point) is { } at)
            return new FujuTextRange(at, Math.Min(at + 1, Length));
        int caret = _window?.SelectedRange.End ?? 0;
        return new FujuTextRange(caret, caret);
    }

    private CGRect CaretRect() => Visible(_window?.CaretBounds ?? default);

    private static CGRect Visible(Rect bounds) => new(bounds.X, bounds.Y, Math.Max(bounds.Width, 1), bounds.Height);

    private static int Offset(UITextPosition? position) => position is FujuTextPosition p ? p.Offset : 0;

    /// <summary>
    /// Tells the keyboard the document changed under it (the core ended a composition, a binding or an undo changed the
    /// text), so that it drops its candidates and reads the text again.
    /// </summary>
    internal void NotifyDocumentChanged()
    {
        IUITextInputDelegate? inputDelegate = InputDelegate;
        inputDelegate?.TextWillChange(this);
        inputDelegate?.TextDidChange(this);
    }

    /// <summary>Tells the keyboard the selection moved (a tap, a key), so that it reads around the caret and places its candidates again.</summary>
    internal void NotifySelectionChanged()
    {
        IUITextInputDelegate? inputDelegate = InputDelegate;
        inputDelegate?.SelectionWillChange(this);
        inputDelegate?.SelectionDidChange(this);
    }
}

/// <summary>A place in the keyboard's document, in UTF-16 code units.</summary>
internal sealed class FujuTextPosition(int offset) : UITextPosition
{
    public int Offset { get; } = offset;
}

/// <summary>A range of the keyboard's document, in UTF-16 code units.</summary>
internal sealed class FujuTextRange(int start, int end) : UITextRange
{
    public int StartOffset { get; } = start;

    public int EndOffset { get; } = end;

    public override UITextPosition Start => new FujuTextPosition(StartOffset);

    public override UITextPosition End => new FujuTextPosition(EndOffset);

    public override bool IsEmpty => StartOffset == EndOffset;
}
