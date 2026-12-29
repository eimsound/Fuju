using Fuju.Input;
using Fuju.Platform;

namespace Fuju;

/// <summary>The text around the caret, as the input method sees and edits it (<see cref="TextInputContent"/>).</summary>
public sealed partial class TextEditorNode
{
    // A password keeps its text to itself: the input method sees only its composition, and its suggestions stay off.
    TextInputContent ITextInputTarget.Content => _editor.IsPassword
        ? default
        : new TextInputContent(_editor.Document.Length, _editor.Anchor, _editor.Caret, _editor.CompositionStart, _editor.CompositionLength, _editor.Version);

    string ITextInputTarget.ReadText(int start, int length)
    {
        if (_editor.IsPassword)
            return "";
        start = Math.Max(0, start);
        return _editor.Document.GetText(start, (int)Math.Min((long)start + Math.Max(0, length), int.MaxValue));
    }

    void ITextInputTarget.ReplaceText(int start, int length, ReadOnlySpan<char> text)
    {
        if (!IsEffectivelyEnabled || _editor.IsPassword || _nativeField is not null)
            return;
        PrepareForInput();
        start = Math.Max(0, start);
        _editor.ReplaceFromInputMethod(start, (int)Math.Min((long)start + Math.Max(0, length), int.MaxValue), text);
    }

    Rect ITextInputTarget.TextBounds(int start, int length)
    {
        Span<Rect> first = stackalloc Rect[1];
        ((ITextInputTarget)this).TextBounds(start, length, first);
        return first[0];
    }

    // A password shows the input method its caret and nothing of where its characters are.
    int ITextInputTarget.TextBounds(int start, int length, Span<Rect> lines)
    {
        if (lines.IsEmpty)
            return 0;
        if (_editor.IsPassword)
        {
            lines[0] = ((ITextInputTarget)this).CaretBounds;
            return 1;
        }

        PrepareForInput();
        start = Math.Max(0, start);
        int count = _editor.LineBounds(start, (int)Math.Min((long)start + Math.Max(0, length), int.MaxValue), lines, _scrollY);
        Edges padding = ResolvedPadding;
        float x = ViewportLeft(padding, IsRightToLeft) - _scrollX, y = TextTop(padding);
        for (int i = 0; i < count; i++)
        {
            Rect line = lines[i];
            lines[i] = new Rect(x + line.X, y + line.Y, Math.Max(1, line.Width), line.Height);
        }

        return count;
    }

    int ITextInputTarget.HitTestText(Point point)
    {
        if (_editor.IsPassword || point.X < 0 || point.Y < 0 || point.X >= Size.Width || point.Y >= Size.Height)
            return -1;
        PrepareForInput();
        Edges padding = ResolvedPadding;
        return _editor.CharacterAt(new Point(point.X - ViewportLeft(padding, IsRightToLeft) + _scrollX, point.Y - TextTop(padding)), _scrollY);
    }

    void ITextInputTarget.SelectText(int anchor, int caret)
    {
        if (!IsEffectivelyEnabled || _nativeField is not null)
            return;
        PrepareForInput();
        _editor.SelectFromInputMethod(anchor, caret);
    }
}
