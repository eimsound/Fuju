using Fuju.Accessibility;
using static Fuju.UI;

namespace Fuju.Tests.Accessibility;

/// <summary>What an application attaches with <c>.Semantics(behaviour)</c>.</summary>
[TestClass]
public sealed class ApplicationSemanticsTests
{
    /// <summary>A gauge an application drew itself: a value that assistive technologies can step.</summary>
    private sealed class Gauge : ISemanticBehaviour
    {
        public readonly Signal<int> Level = new(3);

        public void Describe(SemanticsBuilder semantics) =>
            semantics.Role(SemanticRole.Slider).Range(Level.Value, 0, 10, 1).Actions(SemanticActions.Increment | SemanticActions.Decrement);

        public bool Perform(Node node, in SemanticActionRequest request)
        {
            switch (request.Action)
            {
                case SemanticAction.Increment:
                    Level.Value++;
                    return true;
                case SemanticAction.Decrement:
                    Level.Value--;
                    return true;
                default:
                    return false;
            }
        }
    }

    [TestMethod]
    public void AnAttachedBehaviourDescribesTheNodeAndCarriesOutRequests()
    {
        var gauge = new Gauge();
        using var ui = UITest.Mount(() => Column(Stack().Width(80).Height(20).Semantics(gauge).AccessibleName("Volume")));

        AccessibleElement element = ui.FindAccessible(SemanticRole.Slider, "Volume");
        Assert.AreEqual(3, element.Number);

        Assert.IsTrue(ui.PerformAccessibilityAction(element, SemanticAction.Increment));
        Assert.AreEqual(4, gauge.Level.Value);
        Assert.AreEqual(4, ui.FindAccessible(SemanticRole.Slider, "Volume").Number, "the description is tracked");
    }
}
