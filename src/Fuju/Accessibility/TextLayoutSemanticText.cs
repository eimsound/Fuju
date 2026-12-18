using Fuju.Typography;

namespace Fuju.Accessibility;

/// <summary>
/// The <see cref="SemanticText"/> of text laid out by a <see cref="TextLayout"/>: its lines, their bounds and the
/// place of each character, read from the layout. An editor that lays its text out with a <see cref="TextLayout"/>
/// derives from it and says which layout and where it is drawn; the core's text boxes and selectable text do.
/// </summary>
/// <remarks>
/// <para>
/// Nothing is exposed while the layout is behind its source (a text changed and not laid out since): the layout that
/// follows reads the lines again. A layout a line limit cut short exposes the paragraphs it laid out.
/// </para>
/// <para>
/// Every paragraph is exposed unless <see cref="SemanticText.ExposedParagraphs"/> is overridden. An editor of a large
/// document, lazily shaped (<see cref="TextLayout.UseLazyShaping"/>), overrides it to give the paragraphs in and near
/// its view: listing them all would shape them all. Annotations are the editor's
/// (<see cref="SemanticText.GetAnnotations"/>).
/// </para>
/// </remarks>
public abstract class TextLayoutSemanticText : SemanticText
{
    /// <summary>The laid-out text, or <see langword="null"/> before the first layout.</summary>
    protected abstract TextLayout? Layout { get; }

    /// <summary>
    /// Where the layout's origin is in the node's own coordinates: the node's padding, less how far the node has
    /// scrolled its text. The node's top-left corner by default.
    /// </summary>
    protected virtual Point Origin => default;

    /// <inheritdoc/>
    public sealed override TextSource? Source =>
        Layout is { ParagraphCount: > 0 } layout &&
        (layout.ParagraphCount == layout.Source.ParagraphCount || (layout.IsTruncated && layout.ParagraphCount < layout.Source.ParagraphCount))
            ? layout.Source is Editing.MaskedSource masked ? masked.Hidden : layout.Source // A character a password shows for a moment is not read out.
            : null;

    /// <inheritdoc/>
    protected internal override (int First, int Last) ExposedParagraphs => Layout is { } layout ? (0, layout.ParagraphCount) : (0, 0);

    /// <inheritdoc/>
    protected internal sealed override int LineCount(int paragraph) => Math.Max(1, Layout!.Paragraph(paragraph).Lines.Length);

    // A paragraph not broken into lines yet (inserted since the layout) is read as one line at its start.
    /// <inheritdoc/>
    protected internal sealed override int LineStart(int paragraph, int line) =>
        Layout!.Paragraph(paragraph).Lines is { Length: > 0 } lines ? lines[Math.Min(line, lines.Length - 1)].Start : 0;

    /// <inheritdoc/>
    protected internal sealed override bool IsRightToLeft(int paragraph) => Layout!.Paragraph(paragraph).IsRightToLeft;

    /// <inheritdoc/>
    protected internal sealed override Rect LineBounds(int paragraph, int line)
    {
        TextLayout layout = Layout!;
        ParagraphLayout laid = layout.Paragraph(paragraph);
        Point origin = Origin;
        if (laid.Lines.IsEmpty)
            return new Rect(origin.X, origin.Y + (float)layout.ParagraphTop(paragraph), 0, 0);
        ref readonly LayoutLine row = ref laid.Lines[Math.Min(line, laid.Lines.Length - 1)];
        return new Rect(origin.X + layout.LineLeft(laid, row), origin.Y + (float)layout.ParagraphTop(paragraph) + row.Top, row.FullWidth, row.Height);
    }

    /// <inheritdoc/>
    protected internal sealed override (float Left, float Width) CharacterBounds(int paragraph, int line, int start, int end)
    {
        TextLayout layout = Layout!;
        float x0 = layout.CaretRect(start, upstream: false).X;
        float x1 = layout.CaretRect(end, upstream: true).X; // the end of this line's last character, not the next line's start
        return (Origin.X + MathF.Min(x0, x1), MathF.Abs(x1 - x0));
    }
}
