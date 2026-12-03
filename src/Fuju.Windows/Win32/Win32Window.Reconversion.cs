using Fuju.Platform;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>
/// The text around the caret, as IMM32's input methods ask for it in <c>WM_IME_REQUEST</c>: reconversion of text
/// already in the box and the document feed that gives predictions their context.
/// </summary>
/// <remarks>
/// <para>
/// Both answer with a <see cref="RECONVERTSTRING"/>: the text from up to <see cref="TextAroundCaret"/> UTF-16 code units
/// before the range concerned to as many after it (read through <see cref="IWindowEvents.ReadText"/>, so a long document
/// costs no more than that), with the range marked in it. Asked with no buffer, the window answers the size it needs;
/// with a buffer, it fills it and answers the same size. An element that keeps its text to itself (a password box,
/// whose content is not available) is answered nothing, as is a request while text input is inactive.
/// </para>
/// <para>
/// <c>IMR_RECONVERTSTRING</c> marks the selection as the composition and target (an empty one at the caret, where the
/// input method chooses the word itself); it is refused during a composition and for a selection longer than
/// <see cref="TextAroundCaret"/>. The input method may then move the range (to the whole word, say) and confirms it with
/// <c>IMR_CONFIRMRECONVERTSTRING</c>, which selects it through <see cref="IWindowEvents.OnTextSelect"/> if the text has
/// not changed since it was read; the reconversion's composition then replaces the selection, and cancelling it brings
/// the text back, as any composition over a selection does. <c>IMR_DOCUMENTFEED</c> marks the composition, or with none
/// an empty composition at the selection's start and the selection as the target.
/// </para>
/// </remarks>
internal sealed unsafe partial class Win32Window
{
    /// <summary>How much text before and after the range concerned an input method is given, in UTF-16 code units.</summary>
    internal const int TextAroundCaret = 1024; // Ours: a paragraph or two of context, a bounded read.

    // The text last given for reconversion: where it starts in the element's text, its length, and the text's version
    // then; -1 when there is none to confirm.
    private int _reconversionStart = -1;
    private int _reconversionLength;
    private int _reconversionVersion;

    /// <summary>
    /// Answers <c>IMR_RECONVERTSTRING</c>, <c>IMR_CONFIRMRECONVERTSTRING</c> and <c>IMR_DOCUMENTFEED</c>; false for
    /// requests (and refusals) left to <c>DefWindowProc</c>, which answers zero.
    /// </summary>
    private bool AnswerTextRequest(nint request, nint lParam, out nint result)
    {
        result = 0;
        TextInputContent content = _textInput.Content;
        if (_closed || !_textInput.IsActive || !content.IsAvailable)
            return false;
        RECONVERTSTRING* answer = (RECONVERTSTRING*)lParam;
        switch (request)
        {
            case Imm32.IMR_RECONVERTSTRING:
            {
                if (_imeComposing || content.CompositionLength > 0)
                    return false;
                int start = content.SelectionStart, length = content.SelectionEnd - start;
                result = FillTextRequest(answer, content, start, length, start, length, remember: true);
                return result != 0;
            }
            case Imm32.IMR_DOCUMENTFEED:
            {
                bool composing = content.CompositionLength > 0;
                int start = composing ? content.CompositionStart : content.SelectionStart;
                int length = composing ? content.CompositionLength : content.SelectionEnd - start;
                result = FillTextRequest(answer, content, start, composing ? length : 0, start, length, remember: false);
                return result != 0;
            }
            case Imm32.IMR_CONFIRMRECONVERTSTRING:
                result = ConfirmReconversion(answer, content) ? 1 : 0;
                return true;
        }
        return false;
    }

    /// <summary>
    /// Fills <paramref name="answer"/> with the text around a composition range and a target range (offsets in the
    /// element's text); with no buffer, only the size. Answers the size in bytes, or zero if the request cannot be met.
    /// </summary>
    private nint FillTextRequest(RECONVERTSTRING* answer, in TextInputContent content, int compositionStart, int compositionLength,
        int targetStart, int targetLength, bool remember)
    {
        int first = Math.Min(compositionStart, targetStart);
        int last = Math.Max(compositionStart + compositionLength, targetStart + targetLength);
        if (first < 0 || last > content.Length || last - first > TextAroundCaret)
            return 0;
        int start = Math.Max(0, first - TextAroundCaret);
        int end = Math.Min(content.Length, last + TextAroundCaret);
        string text = _events.ReadText(start, end - start);
        if (_closed)
            return 0;
        // A surrogate pair cut by either end of the read is left out.
        int from = 0, to = text.Length;
        if (start > 0 && to > 0 && char.IsLowSurrogate(text[0]))
            from = 1;
        if (start + to < content.Length && to > from && char.IsHighSurrogate(text[to - 1]))
            to--;
        int origin = start + from;
        int length = to - from;
        if (length == 0 || first < origin || last > origin + length)
            return 0; // No text, or less than the element reports.

        uint size = (uint)(sizeof(RECONVERTSTRING) + length * sizeof(char));
        if (answer == null)
            return (nint)size;
        if (answer->Size < size)
            return 0;
        answer->Version = 0;
        answer->StrLen = (uint)length;
        answer->StrOffset = (uint)sizeof(RECONVERTSTRING);
        answer->CompStrLen = (uint)compositionLength;
        answer->CompStrOffset = (uint)((compositionStart - origin) * sizeof(char));
        answer->TargetStrLen = (uint)targetLength;
        answer->TargetStrOffset = (uint)((targetStart - origin) * sizeof(char));
        text.AsSpan(from, length).CopyTo(new Span<char>((byte*)answer + sizeof(RECONVERTSTRING), length));
        if (remember)
        {
            _reconversionStart = origin;
            _reconversionLength = length;
            _reconversionVersion = content.Version;
        }
        return (nint)size;
    }

    /// <summary>
    /// <c>IMR_CONFIRMRECONVERTSTRING</c>: selects the composition range the input method settled on in the text last
    /// given for reconversion, if that text is still the element's.
    /// </summary>
    private bool ConfirmReconversion(RECONVERTSTRING* range, in TextInputContent content)
    {
        int origin = _reconversionStart;
        if (range == null || origin < 0 || _imeComposing || content.Version != _reconversionVersion ||
            range->StrLen != (uint)_reconversionLength || range->CompStrOffset % sizeof(char) != 0)
            return false;
        long start = range->CompStrOffset / sizeof(char);
        long end = start + range->CompStrLen;
        if (end > _reconversionLength || origin + end > content.Length)
            return false;
        _reconversionStart = -1;
        _events.OnTextSelect(origin + (int)start, origin + (int)end);
        return true;
    }

    /// <summary>The text given for reconversion can no longer be confirmed (text input stopped).</summary>
    private void ForgetReconversion() => _reconversionStart = -1;
}
