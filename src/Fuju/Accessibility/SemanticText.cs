using Fuju.Typography;

namespace Fuju.Accessibility;

/// <summary>
/// Text a node draws itself, exposed line by line: what a screen reader reads by character, word and line, where it
/// shows each character, and where the selection is. A code editor, a terminal or a rich text editor written outside
/// the core gives its text through it, as the core's text boxes give theirs.
/// </summary>
/// <remarks>
/// <para>
/// <b>Attaching.</b> A node type returns it from <see cref="Node.SemanticText"/>; an application attaches one to any
/// node with <c>.SemanticText(text)</c>. The node becomes an element, a text input by its role hint or a
/// <c>.Role(...)</c> (<see cref="SemanticRole.MultilineTextInput"/> for an editor, <see cref="SemanticRole.Document"/>
/// for text to read).
/// </para>
/// <para>
/// <b>The text</b> is a <see cref="TextSource"/>: paragraphs in whole-text indices, the indices of the selection the
/// node describes (<see cref="SemanticsBuilder.TextSelection"/>) and of the requests it carries out
/// (<see cref="SemanticAction.SetTextSelection"/>, <see cref="SemanticAction.ReplaceSelectedText"/>), which arrive as
/// whole-text indices whatever line an assistive technology named. A paragraph is shown as one line or, wrapped, as
/// several (<see cref="LineCount"/>, <see cref="LineStart"/>). Characters (grapheme clusters) and words are found by the
/// core, with the rules its text boxes step by (<see cref="Editing.TextBoundaries"/>), so that a screen reader's next
/// word is the caret's.
/// </para>
/// <para>
/// <b>A large document</b> exposes the lines near the view (<see cref="ExposedParagraphs"/>), never the whole text, and
/// the paragraphs that hold the selection's ends wherever they are, so that the caret is always in a line an assistive
/// technology knows. A line keeps its element while its paragraph keeps its index, so a scroll sends only the lines
/// that come into view and those that leave it. What lies outside the exposed lines is not in the tree: a screen
/// reader reads and searches what is exposed, and reading on moves the view (the application scrolls as the caret
/// moves), as it does in a browser's virtualised editor.
/// </para>
/// <para>
/// <b>Kept current.</b> The lines are read again after the node's layout and after <see cref="Invalidate"/>, which an
/// editor calls when its text, its view or its lines change without a layout (a scroll it draws itself). Only lines
/// whose text or geometry changed are sent; reading lines that did not change allocates nothing. Nothing runs while no
/// assistive technology is attached.
/// </para>
/// </remarks>
public abstract class SemanticText
{
    private Node? _owner;

    /// <summary>The node the text belongs to, once the semantic tree read it.</summary>
    protected Node? Owner => _owner;

    /// <summary>The text, or <see langword="null"/> while there is none to expose (before the first layout).</summary>
    public abstract TextSource? Source { get; }

    /// <summary>
    /// The paragraphs whose lines are exposed, from <c>First</c> up to but not including <c>Last</c>: all by default; a
    /// large document gives those in and near the view. The paragraphs holding the selection's ends are exposed as well.
    /// </summary>
    protected internal virtual (int First, int Last) ExposedParagraphs => Source is { } source ? (0, source.ParagraphCount) : (0, 0);

    /// <summary>The number of lines a paragraph is shown as: 1 unless it wraps.</summary>
    /// <param name="paragraph">The paragraph.</param>
    protected internal virtual int LineCount(int paragraph) => 1;

    /// <summary>Where a line starts, as an index in its paragraph's text: 0 for the first line.</summary>
    /// <param name="paragraph">The paragraph.</param>
    /// <param name="line">The line, from 0 to <see cref="LineCount"/> - 1.</param>
    protected internal virtual int LineStart(int paragraph, int line) => 0;

    /// <summary>Where a line is, in the node's own coordinates (its top-left corner at 0, 0), as last laid out and drawn.</summary>
    /// <param name="paragraph">The paragraph.</param>
    /// <param name="line">The line.</param>
    protected internal abstract Rect LineBounds(int paragraph, int line);

    /// <summary>
    /// Where one character of a line is across the line, in the node's own coordinates: the left edge of the box it
    /// takes and its width (0 for one that takes no room).
    /// </summary>
    /// <param name="paragraph">The paragraph.</param>
    /// <param name="line">The line.</param>
    /// <param name="start">The character's first index in the whole text.</param>
    /// <param name="end">The index after its last.</param>
    protected internal abstract (float Left, float Width) CharacterBounds(int paragraph, int line, int start, int end);

    /// <summary>Whether a paragraph reads right to left.</summary>
    /// <param name="paragraph">The paragraph.</param>
    protected internal virtual bool IsRightToLeft(int paragraph) => false;

    /// <summary>
    /// The annotations on a paragraph's text: spelling and grammar errors, search matches, suggestions, diagnostics.
    /// None by default.
    /// </summary>
    /// <param name="paragraph">The paragraph.</param>
    /// <param name="annotations">Where to write them, in any order; they may overlap, and one that crosses paragraphs is given for each.</param>
    /// <returns>
    /// How many the paragraph has. When that is more than <paramref name="annotations"/> holds, write as many as fit:
    /// the method is called again with room for all.
    /// </returns>
    /// <remarks>
    /// Read with the lines: call <see cref="Invalidate"/> when the annotations change (a checker finished, the search
    /// changed). A line is exposed in parts cut where an annotation starts or ends, each part carrying the annotations
    /// over it. Writing them must not allocate, so that reading lines that did not change allocates nothing.
    /// </remarks>
    protected internal virtual int GetAnnotations(int paragraph, Span<TextAnnotation> annotations) => 0;

    /// <summary>
    /// Tells the semantic tree that the lines changed in a way it cannot see: the text, the view, the annotations, or where
    /// lines are drawn, without a layout of the node. Does nothing while no assistive technology is attached.
    /// </summary>
    public void Invalidate()
    {
        if (_owner is { } owner)
            owner.Host?.ActiveSemantics?.OnSemanticTextChanged(owner);
    }

    /// <summary>The breaker that finds characters and words; the core's text boxes give their own.</summary>
    internal virtual TextBreaker Breaker => UnicodeTextBreaker.Instance;

    /// <summary>Whether the text moves as one word, as a password box's does.</summary>
    internal virtual bool IsOneWord => false;

    /// <summary>
    /// The alternative text a screen reader reads for an inline object. Its entire name occupies one position
    /// in the document. The default leaves the original character in the line.
    /// </summary>
    /// <param name="index">The UTF-16 index of a U+FFFC in the whole text.</param>
    /// <returns>The object's name, or <see langword="null"/> for a literal U+FFFC or an unnamed object.</returns>
    protected internal virtual string? ObjectText(int index) => null;

    /// <summary>Binds the text to the node it belongs to.</summary>
    internal void Attach(Node owner) => _owner = owner;
}
