namespace Fuju;

/// <summary>
/// Content of a node of one's own that takes part in the selection of the <see cref="SelectionArea"/> around it, as
/// text does: an image, a formula, a chart with a caption. Attach it with <c>.SelectionParticipant(participant)</c>.
/// </summary>
/// <remarks>
/// <para>
/// The content has positions 0 to <see cref="Length"/>, and the area's selection gives it a range of them. Its place in
/// the selection's order is its node's place in the tree (document order: a parent before its children, children in
/// order); a participant's own subtree is not searched for other participants. Points and rectangles are in the
/// coordinates of the node it is attached to, from its top-left corner.
/// </para>
/// <para>
/// The area draws nothing for it: <see cref="SetSelection"/> tells it which part is selected, and it draws its own
/// highlight (in <see cref="Theming.ThemeColors.SelectionBackground"/>, say), repainting its node when the part changes.
/// The members with a body treat the content as one unit, as an image is; override them for content with parts.
/// </para>
/// </remarks>
public interface ISelectionParticipant
{
    /// <summary>The number of positions after the first: 1 for content selected as one unit.</summary>
    int Length { get; }

    /// <summary>The position nearest a point, which may lie outside the node (a drag past its edge).</summary>
    /// <param name="point">The point, from the node's top-left corner.</param>
    int HitTest(Point point);

    /// <summary>The rectangles that cover the content from <paramref name="start"/> to <paramref name="end"/>, from the node's top-left corner.</summary>
    /// <param name="start">The first position.</param>
    /// <param name="end">The position after the last.</param>
    /// <param name="rects">Receives the rectangles.</param>
    /// <returns>How many were written.</returns>
    int GetRects(int start, int end, Span<Rect> rects);

    /// <summary>Which part is selected now, from <paramref name="start"/> to <paramref name="end"/>; equal when none is.</summary>
    /// <param name="start">The first selected position.</param>
    /// <param name="end">The position after the last selected one.</param>
    void SetSelection(int start, int end);

    /// <summary>Appends the content from <paramref name="start"/> to <paramref name="end"/> as it is copied: its plain text, and other formats if it has them.</summary>
    /// <param name="start">The first position.</param>
    /// <param name="end">The position after the last.</param>
    /// <param name="content">What is being copied.</param>
    void GetContent(int start, int end, SelectionContent content);

    /// <summary>The word around a position, which a double click selects. By default the whole content.</summary>
    (int Start, int End) WordAt(int position) => (0, Length);

    /// <summary>The paragraph around a position, which a triple click selects. By default the whole content.</summary>
    (int Start, int End) ParagraphAt(int position) => (0, Length);

    /// <summary>
    /// Where a keyboard movement from a position ends inside the content; the position itself when it cannot move,
    /// and the selection then goes on to the next participant. By default to the end going forward and the start
    /// going back.
    /// </summary>
    /// <param name="position">Where it starts.</param>
    /// <param name="movement">How far it goes.</param>
    /// <param name="forward">Whether it goes forward in the content's order (to the right in left-to-right text).</param>
    int Move(int position, SelectionMovement movement, bool forward) => forward ? Length : 0;
}

/// <summary>How far a keyboard movement goes inside a <see cref="ISelectionParticipant"/>.</summary>
public enum SelectionMovement : byte
{
    /// <summary>One character (a grapheme cluster).</summary>
    Character,

    /// <summary>Forward to the start of the next word, as Windows' <c>Control</c>+<c>Right</c>; back to the start of a word.</summary>
    Word,

    /// <summary>Forward to the end of a word, as macOS's <c>Option</c>+<c>Right</c>; back to the start of a word.</summary>
    WordEnd,

    /// <summary>To the end of the paragraph going forward, to its start going back.</summary>
    Paragraph,
}
