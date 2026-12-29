using Fuju.Input;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju;

// Content inside a single-line field's frame, before and after its text.
public sealed partial class TextEditorNode
{
    // Source: Fluent 2's Input (microsoft/fluentui, useInputStyles.styles.ts), medium: the root's gap, spacingHorizontalXXS
    // (2), and the input's own padding of the same, between contentBefore or contentAfter and the text.
    private const float SlotGap = 4;

    private static Style? s_slotStyle;
    private Node? _startContent;
    private Node? _endContent;
    private float _reservedStart;

    // Source: the same file's contentBefore and contentAfter: colorNeutralForeground3, the secondary text's colour, and
    // the disabled text's in a disabled field.
    private static Style SlotStyle
    {
        get
        {
            if (s_slotStyle is null)
            {
                Style style = new Style().Foreground(ThemeColors.ForegroundSecondary).Disabled(static s => s.Foreground(ThemeColors.ForegroundDisabled));
                style.Freeze();
                s_slotStyle = style;
            }

            return s_slotStyle;
        }
    }

    /// <summary>Puts content before the text, in the place of any there.</summary>
    internal void SetStartContent(ContentSlot slot) => SetSlot(ref _startContent, slot);

    /// <summary>Puts content after the text, before the buttons, in the place of any there.</summary>
    internal void SetEndContent(ContentSlot slot) => SetSlot(ref _endContent, slot);

    private void SetSlot(ref Node? place, ContentSlot slot)
    {
        if (_editor.IsMultiline)
            throw new InvalidOperationException("A text area has no content beside its text; place it beside the area.");
        StackLayout content = UI.Stack(slot.ToNode(static text => text.MaxLines(1))).AlignItems(Align.Center);
        content.Style(SlotStyle);
        if (place is not null)
            RemoveChildAt(IndexOfChild(place));
        place = content;
        AddChild(content);
        InvalidateLayout();
    }

    /// <summary>Measures a slot's content: the width it takes with its gap, none while it is empty, and its height.</summary>
    private static float MeasureSlot(LayoutPass pass, Node? content, float maxWidth, ref float height)
    {
        if (content is null)
            return 0;
        content.Measure(pass, new Constraints(0, maxWidth, 0, float.PositiveInfinity));
        if (content.Size.Width <= 0)
            return 0;
        height = Math.Max(height, content.Size.Height);
        return content.Size.Width + pass.Grid.Round(SlotGap);
    }

    /// <summary>
    /// Places a slot's content: its text on the baseline of the field's, and content without text on the middle of the
    /// field's letters.
    /// </summary>
    private void PlaceSlot(LayoutPass pass, Node? content, float x)
    {
        if (content is null)
            return;
        TextLine own = GetFirstLine(), line = content.FirstLine;
        float y = own.IsNone
            ? TextTop(ResolvedPadding)
            : line.IsNone ? own.Middle - (content.Size.Height / 2) : own.Baseline - line.Baseline;
        content.SetPosition(new Point(x, pass.Grid.Round(y)));
    }

    /// <summary>
    /// Whether a window position is on something of the application's inside the field that takes the press itself: a button
    /// in the header, the help text or beside the text. The press then leaves the caret and the selection as they are.
    /// </summary>
    private bool IsOnActingContent(Point window)
    {
        if ((_startContent ?? _endContent ?? _headerContent ?? _descriptionContent ?? _validation?.CustomContent) is null)
            return false;
        for (Node? node = Host?.HitTest(window); node is not null && node != this; node = node.Parent)
        {
            if ((node.InteractionState?.Click is not null || WindowInput.IsFocusable(node)) && node.IsEffectivelyEnabled)
                return true;
        }

        return false;
    }
}

public static partial class TextModifiers
{
    /// <summary>
    /// Shows content inside a single-line field before its text, as Fluent 2's <c>Input</c> has its <c>contentBefore</c>:
    /// a currency sign, a search icon. It is in the secondary text colour, on the text's line; a press on it that nothing in it takes
    /// is the field's. A field shorter than its content grows with it. In right-to-left layout it is on the right.
    /// </summary>
    /// <param name="node">The field; a text area throws <see cref="InvalidOperationException"/>.</param>
    /// <param name="content">A text, or any content. While it has no width it takes no room. A later call replaces it.</param>
    /// <example><c>TextField(() =&gt; Price, v =&gt; Price = v).StartContent("¥")</c></example>
    public static TextEditorNode StartContent(this TextEditorNode node, ContentSlot content)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(content);
        node.SetStartContent(content);
        return node;
    }

    /// <summary>
    /// Shows content inside a single-line field after its text and before its buttons, as Fluent 2's <c>Input</c> has its
    /// <c>contentAfter</c>: a unit, a counter, a progress ring, a button with a text. Otherwise as <see cref="StartContent"/>.
    /// </summary>
    /// <param name="node">The field; a text area throws <see cref="InvalidOperationException"/>.</param>
    /// <param name="content">A text, or any content. While it has no width it takes no room. A later call replaces it.</param>
    /// <example><c>TextField(() =&gt; Weight, v =&gt; Weight = v).EndContent("kg")</c></example>
    public static TextEditorNode EndContent(this TextEditorNode node, ContentSlot content)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(content);
        node.SetEndContent(content);
        return node;
    }
}
