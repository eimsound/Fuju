using Fuju.Styling;
using Fuju.Controls;
using Fuju.Graphics;
using Fuju.Theming;

namespace Fuju.Fluent;

public static partial class FluentUI
{
    /// <summary>
    /// A 1 px divider in <c>DividerStrokeColorDefault</c> (WindowText in high contrast), as WinUI's app-bar and menu
    /// separators draw: horizontal by default, filling the width it is given; vertical, the height. It is not
    /// focusable and takes no input.
    /// </summary>
    /// <param name="orientation">The line's direction.</param>
    /// <remarks>Accessibility: role separator.</remarks>
    public static SeparatorNode Separator(Orientation orientation = Orientation.Horizontal) => new(orientation);
}

/// <summary>A separator; see <see cref="FluentUI.Separator"/>.</summary>
public sealed partial class SeparatorNode : Node
{
    private static ColorToken s_colour;

    internal SeparatorNode(Orientation orientation)
    {
        FlowOrientation = orientation;
    }

    /// <summary>The line's direction.</summary>
    public Orientation FlowOrientation { get; }

    /// <inheritdoc/>
    protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) =>
        FlowOrientation == Orientation.Horizontal
            ? constraints.Constrain(new Size(constraints.HasBoundedWidth ? constraints.MaxWidth : 0, 1))
            : constraints.Constrain(new Size(1, constraints.HasBoundedHeight ? constraints.MaxHeight : 0));

    /// <inheritdoc/>
    protected override void PaintContent(PaintContext context)
    {
        if (!s_colour.IsDefined)
            s_colour = ColorToken.DefineAlias(FluentColors.DividerStrokeColorDefault, HighContrastRole.WindowText);
        Edges padding = ResolvedPadding;
        float width = Bounds.Size.Width - padding.Left - padding.Right;
        float height = Bounds.Size.Height - padding.Top - padding.Bottom;
        if (width > 0 && height > 0)
            context.FillRect(new Rect(padding.Left, padding.Top, width, height), context.Theme.Get(s_colour));
    }
}
