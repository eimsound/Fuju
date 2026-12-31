using Fuju.Accessibility;
using Fuju.Controls;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>
/// A control that shows a title above its frame and a description below it, given with <c>.Header(...)</c> and
/// <c>.HelpText(...)</c>: a combo box, a date or time picker, a <see cref="FieldNode"/>.
/// </summary>
public interface IHeaderedControl
{
    /// <summary>The title above the control, which also names it; <see langword="null"/> for none.</summary>
    ContentSlot? HeaderContent { get; set; }

    /// <summary>The description below the control, which also describes it to assistive technologies; <see langword="null"/> for none.</summary>
    ContentSlot? DescriptionContent { get; set; }
}

/// <summary>
/// Any control with a title above it, a validation message and a description below it: Fluent 2's <c>Field</c>. Made by
/// <see cref="FluentUI.Field"/>.
/// </summary>
/// <remarks>
/// <para>
/// For a control that shows none of these itself: a check box, a group of radio buttons, a slider, a switch, a color picker.
/// A text box, a number box, a combo box and the date and time pickers have their own, whose border turns red with an error;
/// a Fluent 2 check box, radio button, slider and switch look the same with an error, which the message shows.
/// </para>
/// <para>
/// Accessibility: the title names the control, the message and then the description describe it, and an error marks it
/// invalid. A control with a name of its own, such as a check box's label, keeps it, and the title describes it too. A control that is no element itself (a layout around several) becomes a group.
/// </para>
/// </remarks>
public sealed partial class FieldNode : Layout, IHeaderedControl
{
    private readonly PickerBands _bands;

    internal FieldNode(Node control)
    {
        Control = control;
        _bands = new PickerBands(this, control, AddChild, static _ => { });
        AddChild(control);
        control.Semantics(DescribeControl);
    }

    /// <summary>The control.</summary>
    public Node Control { get; }

    /// <inheritdoc/>
    public ContentSlot? HeaderContent
    {
        get => _bands.Header;
        set => _bands.Header = value;
    }

    /// <inheritdoc/>
    public ContentSlot? DescriptionContent
    {
        get => _bands.HelpText;
        set => _bands.HelpText = value;
    }

    /// <summary>The validation, shown below the control; <see cref="Validation.None"/> for none.</summary>
    public Validation ValidationStatus
    {
        get => _bands.Status;
        set
        {
            _bands.Status = value;
            Control.InvalidateSemantics();
        }
    }

    /// <summary>The control itself, without what is around it.</summary>
    protected override Rect FrameBounds => _bands.FrameOf(Bounds.Width, Bounds.Height);

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints) => _bands.Arrange(children, constraints);

    private void DescribeControl(SemanticsBuilder semantics)
    {
        bool namesItself = semantics.CurrentName is not null ||
            (semantics.CurrentRole is SemanticRole.CheckBox or SemanticRole.RadioButton or SemanticRole.Button or SemanticRole.Link && HasText(Control));
        _bands.Describe(semantics, namesItself);
        if (semantics.CurrentRole is SemanticRole.None or SemanticRole.GenericContainer)
            semantics.Role(SemanticRole.Group);
    }

    private static bool HasText(Node node)
    {
        if (node is TextNode { Content.Length: > 0 })
            return true;
        foreach (Node child in node.Children)
        {
            if (HasText(child))
                return true;
        }

        return false;
    }
}

public static partial class FluentUI
{
    /// <summary>
    /// Puts a title, a validation message and a description around a control that shows none itself: Fluent 2's <c>Field</c>.
    /// Give them with <c>.Header(...)</c>, <c>.Validation(...)</c> and <c>.HelpText(...)</c>.
    /// </summary>
    /// <param name="control">The control, in no other parent.</param>
    /// <example><c>Field(CheckBox("I accept", () =&gt; Accepts, v =&gt; Accepts = v)).Validation(() =&gt; Accepts ? Validation.None : Validation.Error("Accept the terms to go on."))</c></example>
    public static FieldNode Field(Node control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return new FieldNode(control);
    }
}

public static partial class FluentModifiers
{
    /// <summary>Shows a validation message below the control, after an icon of its state; <see cref="Validation.None"/> removes it.</summary>
    /// <remarks>The message describes the control to assistive technologies, and an error marks it invalid.</remarks>
    [Modifier]
    public static FieldNode Validation(this FieldNode node, Validation validation)
    {
        node.ValidationStatus = validation;
        return node;
    }

    /// <summary>Shows a title above the control, as WinUI's <c>Header</c> and a text box's; it is also the control's accessible name.</summary>
    /// <param name="node">The control.</param>
    /// <param name="text">
    /// The text, or other content in its style. The control is then named by the name given with the content, or else by the
    /// text inside it.
    /// </param>
    public static T Header<T>(this T node, ContentSlot text)
        where T : Node, IHeaderedControl
    {
        ArgumentNullException.ThrowIfNull(node);
        node.HeaderContent = text;
        return node;
    }

    /// <summary>Shows a title that follows a tracked function; empty for none.</summary>
    /// <param name="node">The control.</param>
    /// <param name="text">Reads the text.</param>
    public static T Header<T>(this T node, Func<string> text)
        where T : Node, IHeaderedControl =>
        node.Header((ContentSlot)text);

    /// <summary>
    /// Shows a description below the control, under its validation message, as WinUI's <c>Description</c> and a text box's
    /// <c>.HelpText(...)</c>; it also describes the control to assistive technologies.
    /// </summary>
    /// <param name="node">The control.</param>
    /// <param name="text">The text, or other content in its style, such as a text with a link.</param>
    public static T HelpText<T>(this T node, ContentSlot text)
        where T : Node, IHeaderedControl
    {
        ArgumentNullException.ThrowIfNull(node);
        node.DescriptionContent = text;
        return node;
    }

    /// <summary>Shows a description that follows a tracked function; empty for none.</summary>
    /// <param name="node">The control.</param>
    /// <param name="text">Reads the text.</param>
    public static T HelpText<T>(this T node, Func<string> text)
        where T : Node, IHeaderedControl =>
        node.HelpText((ContentSlot)text);
}
