using Fuju.Accessibility;

namespace Fuju;

// What the built-in node types of the controls expose of themselves. Behaviours (checkable, selectable, adjustable)
// describe after these, and the application's modifiers after both.

public sealed partial class ImageNode
{
    // An image is decoration until it has a name: then it is an image with that name (and its role from .Role). Decoration
    // is not an element at all (SemanticTree.IsExposed); one the application described without naming it is flagged hidden.
    /// <inheritdoc/>
    protected internal override SemanticRole SemanticRoleHint => SemanticRole.Image;

    /// <inheritdoc/>
    protected internal override void DescribeSemantics(SemanticsBuilder semantics)
    {
        if (SemanticsDataOrNull is not { HasName: true })
            semantics.Hidden();
    }
}

public sealed partial class IconNode
{
    // An icon is decoration unless the application names it; inside a button its name is the button's. As for images,
    // decoration is not an element.
    /// <inheritdoc/>
    protected internal override SemanticRole SemanticRoleHint => SemanticRole.Image;

    /// <inheritdoc/>
    protected internal override void DescribeSemantics(SemanticsBuilder semantics)
    {
        if (SemanticsDataOrNull is not { HasName: true })
            semantics.Hidden();
    }
}

internal sealed partial class HyperlinkNode
{
    // A link inside a text: clickable, named by its span's text.
    /// <inheritdoc/>
    protected internal override SemanticRole SemanticRoleHint => SemanticRole.Link;

    /// <inheritdoc/>
    protected internal override void DescribeSemantics(SemanticsBuilder semantics) => semantics.Name(HyperlinkSpan.Text);
}

internal sealed partial class TextFieldButton
{
    // The clear and reveal buttons of a text field: buttons with their names, which are not Tab stops.
    /// <inheritdoc/>
    protected internal override void DescribeSemantics(SemanticsBuilder semantics) =>
        semantics.Role(SemanticRole.Button).Name(_pressed is null ? ControlStrings.Current.Delete : ControlStrings.Current.ShowPassword); // Source: Microsoft.UI.Xaml.Common.rc, UIA_TEXTBOX_DELETE and UIA_PASSWORDBOX_REVEAL.
}

public sealed partial class SplitPanelNode
{
    private sealed partial class SplitDivider
    {
        // A splitter whose value is the start pane's size in logical pixels; Increment and Decrement step as the arrows do.
        /// <inheritdoc/>
        protected internal override SemanticRole SemanticRoleHint => SemanticRole.Splitter;

        /// <inheritdoc/>
        protected internal override void DescribeSemantics(SemanticsBuilder semantics) =>
            semantics.Orientation(panel._vertical ? Orientation.Horizontal : Orientation.Vertical)
                .Range(panel.StartSize, 0, double.NaN, KeyboardStep)
                .Actions(SemanticActions.Increment | SemanticActions.Decrement);

        /// <inheritdoc/>
        protected internal override bool PerformSemanticAction(in SemanticActionRequest request)
        {
            switch (request.Action)
            {
                case SemanticAction.Increment:
                    panel.Write(panel.StartSize + KeyboardStep);
                    return true;
                case SemanticAction.Decrement:
                    panel.Write(panel.StartSize - KeyboardStep);
                    return true;
                case SemanticAction.SetValue when double.IsFinite(request.Number):
                    panel.Write((float)request.Number);
                    return true;
                default:
                    return false;
            }
        }
    }
}
