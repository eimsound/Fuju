using System.Buffers;
using System.Text;
using Fuju.Platform;
using Fuju.Typography;

namespace Fuju.Editing;

/// <summary>
/// The editing commands beyond the key tables' that macOS's key bindings send (<c>NSStandardKeyBindingResponding</c>):
/// logical movement, the deletions to a line or paragraph edge, transposing, the kill buffer, the mark, word case and
/// selecting by unit. Scrolling commands are the text box's.
/// </summary>
internal sealed partial class TextEditor
{
    /// <summary>The kill buffer, shared by every editor as AppKit's is by every text view of an application.</summary>
    private static string s_killBuffer = "";
    private static bool s_lastWasKill;
    private int _mark;

    /// <summary>The kill buffer's text, for tests.</summary>
    internal static string KillBuffer => s_killBuffer;

    private bool ExecuteMore(TextCommand command, bool extend)
    {
        bool kill = command is TextCommand.DeleteToLineEnd or TextCommand.DeleteToParagraphStart or TextCommand.DeleteToMark;
        if (!kill)
            s_lastWasKill = false;
        switch (command)
        {
            case TextCommand.MoveBackward:
            case TextCommand.MoveForward:
            {
                bool forward = command == TextCommand.MoveForward;
                if (HasSelection && !extend)
                {
                    MoveTo(forward ? SelectionEnd : SelectionStart, extend: false);
                    return true;
                }

                int next = forward ? TextBoundaries.NextGrapheme(_document, Breaker, _caret) : TextBoundaries.PreviousGrapheme(_document, Breaker, _caret);
                MoveTo(next, extend);
                return true;
            }

            case TextCommand.MoveWordBackward:
                MoveTo(IsPassword ? 0 : TextBoundaries.PreviousWordStart(_document, Breaker, _caret), extend);
                return true;
            case TextCommand.MoveWordForward:
                MoveTo(IsPassword ? _document.Length : TextBoundaries.NextWordEnd(_document, Breaker, _caret), extend);
                return true;
            case TextCommand.DeleteToLineEnd:
            case TextCommand.DeleteToParagraphStart:
            case TextCommand.DeleteToMark:
            {
                if (IsReadOnly)
                    return true;
                int start, end;
                if (HasSelection)
                {
                    (start, end) = (SelectionStart, SelectionEnd);
                }
                else if (command == TextCommand.DeleteToMark)
                {
                    int mark = Math.Clamp(_mark, 0, _document.Length);
                    (start, end) = (Math.Min(mark, _caret), Math.Max(mark, _caret));
                }
                else if (command == TextCommand.DeleteToLineEnd)
                {
                    start = _caret;
                    end = LineEdge(_caret, _upstream, end: true);
                    if (end == start)
                        end = TextBoundaries.NextGrapheme(_document, Breaker, start); // At the line's end: the line break, or a wrapped line's first character.
                }
                else
                {
                    end = _caret;
                    start = TextBoundaries.ParagraphAt(_document, _caret).Start;
                    if (start == end)
                        start = TextBoundaries.PreviousGrapheme(_document, Breaker, end);
                }

                Kill(start, end, prepend: command == TextCommand.DeleteToParagraphStart);
                if (start != end)
                    Replace(start, end, default, EditKind.Other);
                return true;
            }

            case TextCommand.DeleteSelection:
                if (!IsReadOnly && HasSelection)
                    Replace(SelectionStart, SelectionEnd, default, EditKind.Other);
                return true;
            case TextCommand.Transpose:
                Transpose();
                return true;
            case TextCommand.Yank:
                if (!IsReadOnly && s_killBuffer.Length > 0)
                    Insert(s_killBuffer, EditKind.Other);
                return true;
            case TextCommand.SetMark:
                _mark = _caret;
                return true;
            case TextCommand.SelectToMark:
                Select(Math.Clamp(_mark, 0, _document.Length), _caret);
                return true;
            case TextCommand.SwapWithMark:
            {
                int mark = Math.Clamp(_mark, 0, _document.Length);
                _mark = _caret;
                Select(mark, mark);
                return true;
            }

            case TextCommand.SelectWord:
            {
                (int start, int end) = WordAt(_caret);
                Select(start, end);
                return true;
            }

            case TextCommand.SelectLine:
                Select(LineEdge(_caret, _upstream, end: false), LineEdge(_caret, _upstream, end: true));
                return true;
            case TextCommand.SelectParagraph:
            {
                (int start, int end) = ParagraphAt(_caret);
                Select(start, end);
                return true;
            }

            case TextCommand.UppercaseWord:
            case TextCommand.LowercaseWord:
            case TextCommand.CapitalizeWord:
                ChangeCase(command);
                return true;
            default:
                return false;
        }
    }

    /// <summary>Puts a deleted range in the kill buffer; consecutive kills add to it, as AppKit's do.</summary>
    private void Kill(int start, int end, bool prepend)
    {
        if (IsPassword)
        {
            s_lastWasKill = false;
            return; // A password never reaches the kill buffer, as it never reaches the clipboard.
        }

        // An object leaves its alternative text: the buffer serves every document, and yanks plain text.
        string text = _owner.Inlines?.GetFragment(start, end).ToPlainText() ?? _document.GetText(start, end);
        s_killBuffer = !s_lastWasKill ? text : prepend ? text + s_killBuffer : s_killBuffer + text;
        s_lastWasKill = true;
    }

    /// <summary>A deletion from a key table that AppKit counts as a kill (<c>deleteToEndOfParagraph:</c>, <c>deleteToBeginningOfLine:</c>).</summary>
    private void KillFromTable(int start, int end, bool prepend)
    {
        if (start < end)
            Kill(start, end, prepend);
    }

    private void Transpose()
    {
        if (IsReadOnly || HasSelection || _document.Length < 2)
            return;
        int caret = _caret;
        (int paragraphStart, int paragraphEnd) = TextBoundaries.ParagraphAt(_document, caret);
        paragraphEnd -= _document.SeparatorLength(TextBoundaries.ParagraphOf(_document, caret));
        if (caret >= paragraphEnd)
            caret = TextBoundaries.PreviousGrapheme(_document, Breaker, paragraphEnd); // At the end: the two before.
        if (caret <= paragraphStart)
            return;
        int before = TextBoundaries.PreviousGrapheme(_document, Breaker, caret);
        int after = TextBoundaries.NextGrapheme(_document, Breaker, caret);
        if (before >= caret || after <= caret || after > paragraphEnd)
            return;
        string swapped = _document.GetText(caret, after) + _document.GetText(before, caret);
        ReplaceWithInlines(before, after, swapped, _owner.Inlines?.CaptureSwapped(before, caret, after));
    }

    private void ChangeCase(TextCommand command)
    {
        if (IsReadOnly)
            return;
        (int start, int end) = HasSelection ? (SelectionStart, SelectionEnd) : WordAt(_caret);
        if (end <= start)
            return;
        int anchor = _anchor, caret = _caret;
        bool selected = HasSelection;
        string text = _document.GetText(start, end);
        string changed = command switch
        {
            TextCommand.UppercaseWord => text.ToUpperInvariant(),
            TextCommand.LowercaseWord => text.ToLowerInvariant(),
            _ => Capitalize(text),
        };
        if (string.Equals(text, changed, StringComparison.Ordinal))
            return;
        ReplaceWithInlines(start, end, changed, _owner.Inlines?.Capture(start, end));
        if (selected)
            Select(anchor, caret); // The case changes in place: the selection stays.
    }

    /// <summary>
    /// Upper-cases the first code point of each word and lower-cases the rest, by code point (a letter outside the BMP
    /// is cased; an accent goes on with its letter's word). The invariant culture's mappings keep each code point's
    /// UTF-16 length, so the text keeps its length.
    /// </summary>
    private static string Capitalize(string text) => string.Create(text.Length, text, static (span, source) =>
    {
        bool startOfWord = true;
        for (int i = 0; i < source.Length;)
        {
            if (Rune.DecodeFromUtf16(source.AsSpan(i), out Rune rune, out int used) != OperationStatus.Done)
            {
                span[i] = source[i];
                i++;
                startOfWord = true;
                continue;
            }

            Rune cased = startOfWord ? Rune.ToUpperInvariant(rune) : Rune.ToLowerInvariant(rune);
            if (cased.Utf16SequenceLength != used)
                cased = rune;
            cased.EncodeToUtf16(span[i..]);
            startOfWord = TextBoundaries.WordClassAt(source, i) != TextBoundaries.LetterClass;
            i += used;
        }
    });
}
