using Fuju;
using Fuju.Input;
using Fuju.Typography;

namespace TextEditorsGuide;

// snippet: bounds
/// <summary>Where a range of the text is shown: the first line for the input method's windows, every line for the rest.</summary>
public sealed partial class NoteEditor
{
    int ITextInputTarget.TextBounds(int start, int length, Span<Rect> lines)
    {
        if (lines.IsEmpty)
            return 0;
        int count = length > 0 ? _layout.GetRangeLineRects(start, start + length, lines) : 0;
        if (count > 0)
            return count;
        lines[0] = _layout.CaretRect(new TextPosition(start)); // an empty range: the caret there
        return 1;
    }

    Rect ITextInputTarget.TextBounds(int start, int length)
    {
        Span<Rect> first = stackalloc Rect[1];
        ((ITextInputTarget)this).TextBounds(start, length, first);
        return first[0];
    }
}
// endsnippet: bounds
