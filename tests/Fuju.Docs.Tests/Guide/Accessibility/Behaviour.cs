using Fuju;
using Fuju.Accessibility;
using Fuju.Graphics;
using Fuju.Theming;
using static Fuju.UI;

namespace Accessibility;

// snippet: behaviour
// A dial drawn on a canvas. To a screen reader it is a slider: the behaviour object describes it and carries out
// increment and decrement, through the same state the pointer changes.
public sealed partial class Dial : Component, ISemanticBehaviour
{
    [State] public partial int Level { get; set; } = 5;

    protected override Node Build() =>
        Canvas(c => c.FillCircle(new Point(c.Size.Width / 2, c.Size.Height / 2), 4 + Level * 2, c.Resolve(FluentColors.AccentFillColorDefault)))
            .Width(48).Height(48)
            .OnPointerPressed(e => Level = Math.Min(10, Level + 1))
            .Semantics(this)
            .AccessibleName("Volume");

    void ISemanticBehaviour.Describe(SemanticsBuilder semantics) =>
        semantics.Role(SemanticRole.Slider).Range(Level, 0, 10, 1).Actions(SemanticActions.Increment | SemanticActions.Decrement);

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request)
    {
        switch (request.Action)
        {
            case SemanticAction.Increment:
                Level = Math.Min(10, Level + 1);
                return true;
            case SemanticAction.Decrement:
                Level = Math.Max(0, Level - 1);
                return true;
            default:
                return false; // Everything else goes to the node's own handling.
        }
    }
}
// endsnippet: behaviour
