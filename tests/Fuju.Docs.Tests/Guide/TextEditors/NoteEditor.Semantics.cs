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

    /// <summary>What a checker found in the text: spelling errors, a search's matches, diagnostics.</summary>
    public IReadOnlyList<TextAnnotation> Annotations
    {
        get => _annotations;
        set
        {
            _annotations = value;
            _semanticText?.Invalidate(); // The lines are read again, cut where an annotation starts and ends.
        }
    }

    private IReadOnlyList<TextAnnotation> _annotations = [];

    private sealed class NoteText(NoteEditor editor) : TextLayoutSemanticText
    {
        protected override TextLayout Layout => editor._layout;

        // Those over the paragraph, in whole-text indices; as many as there are, however many fit.
        protected override int GetAnnotations(int paragraph, Span<TextAnnotation> annotations)
        {
            int start = editor._document.ParagraphStart(paragraph), end = start + editor._document.ParagraphText(paragraph).Length;
            int count = 0;
            foreach (TextAnnotation annotation in editor._annotations)
            {
                if (annotation.Start < end && annotation.End > start)
                {
                    if (count < annotations.Length)
                        annotations[count] = annotation;
                    count++;
                }
            }

            return count;
        }
    }
}
// endsnippet: semantics
