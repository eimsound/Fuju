using Fuju.Input;
using Fuju.Platform;
using Fuju.Typography;

namespace Fuju;

public sealed partial class TextEditorNode
{
    private bool _interpretPerformed;

    /// <summary>
    /// On a platform whose system interprets keys (macOS), has it decide what this press does, at the text box's own place
    /// in the key's route (after the application's handlers): the text, composition or editing commands it reports
    /// arrive synchronously. The press is handled if any of them applied here; otherwise it goes on up the tree (a
    /// <c>cancelOperation:</c> from <c>Escape</c>, an <c>insertTab:</c>, a line break in a single-line field).
    /// </summary>
    /// <returns>Whether the platform interpreted the press; if not, the core's key table decides.</returns>
    private bool TryInterpret(KeyEventArgs args)
    {
        _interpretPerformed = false;
        if (!args.Host.InterpretKey())
            return false;
        if (_interpretPerformed)
            args.Handled = true;
        _interpretPerformed = false;
        return true;
    }

    bool ITextInputTarget.OnTextCommand(TextCommand command, bool extendSelection)
    {
        if (!IsEffectivelyEnabled || _editor.IsComposing)
            return false;
        PrepareForInput();
        bool performed = PerformCommand(command, extendSelection);
        _interpretPerformed |= performed;
        return performed;
    }

    /// <summary>The commands that move the view and not the caret (macOS's <c>Home</c>, <c>End</c>, <c>Page Up</c> and <c>Page Down</c>).</summary>
    private bool ScrollCommand(TextCommand command)
    {
        if (!_editor.IsMultiline)
            return false;
        TextLayout layout = _editor.Layout;
        double max = Math.Max(0, layout.TotalHeight - _contentSize.Height);
        double page = Math.Max(1, _contentSize.Height * 0.9);
        double line = layout.ParagraphCount > 0 && layout.Paragraph(0).LineCount > 0 ? layout.Paragraph(0).LineAt(0).Height : _size;
        double y = command switch
        {
            TextCommand.ScrollPageUp => _scrollY - page,
            TextCommand.ScrollPageDown => _scrollY + page,
            TextCommand.ScrollLineUp => _scrollY - line,
            TextCommand.ScrollLineDown => _scrollY + line,
            TextCommand.ScrollToStart => 0,
            TextCommand.ScrollToEnd => max,
            _ => CaretCentre(),
        };
        ScrollTo(_scrollX, Math.Clamp(y, 0, max));
        return true;
    }

    private double CaretCentre()
    {
        Rect caret = _editor.Layout.CaretRect(_editor.Caret, _editor.IsUpstream, _scrollY);
        return _scrollY + caret.Y + (caret.Height / 2) - (_contentSize.Height / 2);
    }
}
