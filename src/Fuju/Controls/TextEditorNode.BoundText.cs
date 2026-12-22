using Fuju.Editing;
using Fuju.Typography;

namespace Fuju;

/// <summary>
/// How a text box bound to a string (<c>TextField(() =&gt; Title, v =&gt; Title = v)</c>, and <c>TextArea</c> and
/// <c>PasswordBox</c> alike) takes a value that something else changed: other code, another window, another person.
/// </summary>
public static class TextBinding
{
    /// <summary>
    /// Whether a bound text box keeps its caret and selection in the text when its value changes from outside: a function
    /// the box calls at each such change. Where there is none, the default, or it returns <see langword="false"/>, the
    /// whole text is replaced and the caret goes to its end. Where it returns <see langword="true"/>, only the part that
    /// differs is replaced, and the caret and the selection move with the text that stays.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Provide it for a window, an area or one text box, where the node is created; the popups and windows declared below
    /// the node take it too. The answer counts for the change it is asked about: what the function reads may be set
    /// together with the value, in either order. A new answer alone changes nothing.
    /// </para>
    /// <para>
    /// Text inserted at the caret goes after it, and text inserted at an end of the selection stays out of it. A caret in
    /// the part that was replaced goes to the end of what replaced it. The part replaced is always whole characters. The
    /// view stays where it is, and follows the caret of a focused box that was showing it.
    /// </para>
    /// <para>
    /// As when the whole text is replaced, a change clears the box's undo history and gives up what an input method is
    /// composing, and nothing is written back to the value. A value that is the text already changes nothing, the
    /// composition included.
    /// </para>
    /// <para>
    /// It is about the binding alone: assigning <see cref="TextEditorNode.Text"/> replaces the whole text, and a change
    /// handler that rewrites what the user typed has the result shown as without it.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// new Editor().Provide(TextBinding.KeepsSelection, () => Session.IsShared)
    /// </code>
    /// </example>
    public static ContextKey<Func<bool>?> KeepsSelection { get; } = new(null)
    {
        OnProvide = static _ => TextEditorNode.InstallChangedPart(),
    };
}

// The part of a bound value that differs, replaced alone. Installed by the first node that provides
// TextBinding.KeepsSelection, so an application that does not use it carries none of this.
public sealed partial class TextEditorNode
{
    private static Func<TextEditorNode, string, bool>? s_replaceChangedPart;

    internal static void InstallChangedPart() => s_replaceChangedPart ??= static (field, value) => field.ReplaceChangedPart(value);

    /// <summary>
    /// Shows a value from outside, where <see cref="TextBinding.KeepsSelection"/> says so, by replacing the part of the
    /// text that differs from it.
    /// </summary>
    /// <returns>Whether the field shows the value; if not, nothing changed and the whole text is to be replaced.</returns>
    private bool ReplaceChangedPart(string value)
    {
        // Within the field's own edit the value is what the change handler made of it, which the edit shows.
        if (_pushing || !IsMounted)
            return false;
        Computation? tracking = Computation.Current;
        bool fromNativeEdit = _fromNativeEdit;
        Computation.Current = null; // The binding follows its value alone, not what decides how it is shown.
        _pushing = _fromNativeEdit = true; // Not the user's edit, and a native field is given the result once, at the end.
        try
        {
            // Asked now rather than provided as a value: a provided value that follows state is updated by a binding of its
            // own, which may run after this one.
            if (TextBinding.KeepsSelection.Get(this)?.Invoke() != true)
                return false;
            value = AsStored(value);
            string text = _editor.CommittedText;
            if (string.Equals(value, text, StringComparison.Ordinal))
                return true;
            bool reveal = _revealCaret || (IsFocused && IsCaretInView());
            bool revealInAncestors = _revealInAncestors;
            using (Document.BeginEdit()) // One change to who hears of it, with the selection as it ends up.
            {
                // Back to the selection the composition started over. The input method's next update composes there again,
                // wherever the change moves it.
                _editor.EndComposition();
                (int start, int end, int inserted) = ChangedPart(_editor.Breaker, text, value);
                int anchor = _editor.Anchor, caret = _editor.Caret;
                bool upstream = _editor.IsUpstream;
                MoveRange(ref anchor, ref caret, start, end, inserted);

                // A drag that selects goes on from the text it began at.
                if (_granularity == 1)
                    _dragAnchorStart = _dragAnchorEnd = anchor;
                else
                    MoveRange(ref _dragAnchorStart, ref _dragAnchorEnd, start, end, inserted);

                Document.Replace(start, end, value.Substring(start, inserted));
                Document.ClearUndoHistory();
                _editor.Select(anchor, caret, upstream);
                _revealCaret = reveal;
                _revealInAncestors = revealInAncestors;
            }

            PushNativeTextAndSelection();
            return true;
        }
        finally
        {
            _pushing = false;
            _fromNativeEdit = fromNativeEdit;
            Computation.Current = tracking;
        }
    }

    /// <summary>A value as the document stores it: <c>\n</c> for each line break, or none in a single-line field.</summary>
    private string AsStored(string value)
    {
        var stored = new ParagraphBuffer();
        stored.Load(value);
        if (_editor.IsMultiline)
            return stored.ToString();
        if (stored.ParagraphCount == 1)
            return value;
        var line = new System.Text.StringBuilder(value.Length);
        for (int p = 0; p < stored.ParagraphCount; p++)
            line.Append(stored.ParagraphText(p));
        return line.ToString();
    }

    /// <summary>Whether the view shows the caret, if only in part.</summary>
    private bool IsCaretInView()
    {
        if (_textSystem is null)
            return false;
        Rect caret = CaretRectInView();
        return caret.X > -1 && caret.X < _contentSize.Width + 1 && caret.Bottom > 0 && caret.Y < _contentSize.Height;
    }

    /// <summary>
    /// The one range that differs between two texts, from <c>Start</c> to <c>End</c> in the first and <c>Inserted</c> long
    /// in the second. Both have a grapheme boundary at each of its ends, so that outside it a boundary of the first is one
    /// of the second.
    /// </summary>
    private static (int Start, int End, int Inserted) ChangedPart(TextBreaker breaker, ReadOnlySpan<char> before, ReadOnlySpan<char> after)
    {
        // From a boundary on, a text divides the same way whatever comes before it. So both are stepped through from one
        // they share, the start of the line, a cluster at a time: first over the clusters they have in common.
        int prefix = before.CommonPrefixLength(after);
        int start = before[..prefix].LastIndexOf('\n') + 1;
        while (start < prefix)
        {
            int next = breaker.NextGrapheme(before[start..], 0);
            if (start + next > prefix || breaker.NextGrapheme(after[start..], 0) != next)
                break;
            start += next;
        }

        int suffix = 0;
        int shorter = Math.Min(before.Length, after.Length) - start;
        while (suffix < shorter && before[before.Length - 1 - suffix] == after[after.Length - 1 - suffix])
            suffix++;

        // Then on, each by what is left of it, until they meet in the text both end with.
        int left = before.Length - start, leftAfter = after.Length - start;
        while (left != leftAfter || left > suffix)
        {
            if (left >= leftAfter)
                left -= breaker.NextGrapheme(before[^left..], 0);
            else
                leftAfter -= breaker.NextGrapheme(after[^leftAfter..], 0);
        }

        return (start, before.Length - left, after.Length - left - start);
    }

    /// <summary>
    /// Moves a selection, or a caret, with the text around a range that <paramref name="inserted"/> characters replaced:
    /// what stays of the selected text stays selected.
    /// </summary>
    private static void MoveRange(ref int anchor, ref int caret, int start, int end, int inserted)
    {
        int delta = inserted - (end - start);
        if (anchor != caret)
        {
            int from = Math.Min(anchor, caret), to = Math.Max(anchor, caret);
            from = from >= end ? from + delta : from <= start ? from : start + inserted;
            to = to <= start ? to : to >= end ? to + delta : start;
            if (from < to)
            {
                (anchor, caret) = anchor < caret ? (from, to) : (to, from);
                return;
            }
        }

        anchor = caret = caret <= start ? caret : caret >= end ? caret + delta : start + inserted;
    }
}
