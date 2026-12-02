namespace Fuju;

/// <summary>
/// An empty node that takes a share of a row's or column's free space. Created with <c>UI.Spacer</c>.
/// </summary>
/// <remarks>
/// It grows with a factor of one unless <c>.Grow(...)</c> says otherwise, and has no size of its own:
/// outside rows and columns, or where the axis is unbounded, it takes only its minimum. It paints
/// nothing unless decorated.
/// </remarks>
public sealed class SpacerNode : Node
{
    /// <summary>Creates a spacer with a grow factor of one.</summary>
    public SpacerNode()
    {
        GrowFactor = 1;
    }
}
