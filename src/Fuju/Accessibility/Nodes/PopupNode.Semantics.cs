using Fuju.Accessibility;

namespace Fuju;

// A popup's content is exposed where the popup is declared: its root is the popup node's content for the semantic
// tree, placed where the popup's surface is (see SemanticTree.ToWindow).
public sealed partial class PopupNode
{
    internal override Node? SemanticContentRoot => Opened is { IsClosed: false, Root: { } root } ? root : null;

    /// <summary>The placement, read without tracking, for the semantic tree's geometry.</summary>
    internal Rect PlacementUntracked => _placement;
}
