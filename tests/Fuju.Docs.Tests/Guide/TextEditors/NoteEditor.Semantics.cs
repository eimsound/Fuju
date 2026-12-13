using Fuju;
using Fuju.Accessibility;
using Fuju.Typography;

namespace TextEditorsGuide;

// snippet: semantics
/// <summary>What the editor tells assistive technologies: a text input of several lines, its lines, its selection.</summary>
public sealed partial class NoteEditor
{
    private NoteText? _semanticText;

    protected override SemanticRole SemanticRoleHint => SemanticRole.MultilineTextInput;

    // Read again after each InvalidateSemantics: where the selection is, and the requests the editor takes.
    protected override void DescribeSemantics(SemanticsBuilder semantics) =>
        semantics.TextSelection(_anchor, _caret.Index)
            .Actions(SemanticActions.SetTextSelection | SemanticActions.ReplaceSelectedText);

    protected override bool PerformSemanticAction(in SemanticActionRequest request)
    {
        switch (request.Action)
        {
            case SemanticAction.SetTextSelection: // whole-text indices, whatever line the screen reader named
                _anchor = request.SelectionAnchor;
                MoveTo(new TextPosition(request.SelectionFocus), extend: true);
                return true;
            case SemanticAction.ReplaceSelectedText: // dictation, a correction
                Insert(request.Text ?? "");
                return true;
            default:
                return false;
        }
    }

    // The lines as the layout placed them, read after each layout. The core finds the characters and words.
    protected override SemanticText SemanticText => _semanticText ??= new NoteText(this);

    private sealed class NoteText(NoteEditor editor) : SemanticText
    {
        private TextLayout Layout => editor._layout;

        // Nothing until every paragraph of the document is laid out (an edit not yet laid out).
        public override TextSource? Source => Layout.ParagraphCount == editor._document.ParagraphCount ? editor._document : null;

        protected override int LineCount(int paragraph) => Layout.Paragraph(paragraph).LineCount;

        protected override int LineStart(int paragraph, int line) => Layout.Paragraph(paragraph).Lines[line].Start;

        protected override bool IsRightToLeft(int paragraph) => Layout.Paragraph(paragraph).IsRightToLeft;

        protected override Rect LineBounds(int paragraph, int line)
        {
            ParagraphLayout laid = Layout.Paragraph(paragraph);
            LayoutLine row = laid.Lines[line];
            return new Rect(Layout.LineLeft(laid, row), (float)Layout.ParagraphTop(paragraph) + row.Top, row.FullWidth, row.Height);
        }

        protected override (float Left, float Width) CharacterBounds(int paragraph, int line, int start, int end)
        {
            float x0 = Layout.CaretRect(new TextPosition(start)).X;
            float x1 = Layout.CaretRect(new TextPosition(end, TextAffinity.Upstream)).X; // this line's end, not the next line's start
            return (MathF.Min(x0, x1), MathF.Abs(x1 - x0));
        }
    }
}
// endsnippet: semantics
