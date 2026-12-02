using Fuju.Accessibility;
using static Fuju.UI;

namespace Fuju.Tests.Accessibility;

/// <summary>What an application attaches with <c>.Semantics(behaviour)</c>, and the one rule for what is hidden.</summary>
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

    [TestMethod]
    public void TheAttachedBehaviourIsAskedBeforeTheNodesOwnHandling()
    {
        int clicks = 0, own = 0;
        var behaviour = new Taking(() => own++);
        using var ui = UITest.Mount(() => Column(Button("Go", () => clicks++).Semantics(behaviour)));
        AccessibleElement button = ui.FindAccessible(SemanticRole.Button, "Go");
        Assert.IsTrue(ui.PerformAccessibilityAction(button, SemanticAction.Click));
        Assert.AreEqual(1, own);
        Assert.AreEqual(0, clicks, "it took the click");
    }

    private sealed class Taking(Action took) : ISemanticBehaviour
    {
        public void Describe(SemanticsBuilder semantics)
        {
        }

        public bool Perform(Node node, in SemanticActionRequest request)
        {
            if (request.Action != SemanticAction.Click)
                return false;
            took();
            return true;
        }
    }

    [TestMethod]
    public void DecorationIsLeftOutOfTheTreeLikeAccessibilityHiddenNodes()
    {
        using var ui = UITest.Mount(() => Column(
            Icon(Glyphs.Checkmark).TestId("decoration"),
            Icon(Glyphs.Checkmark).AccessibleName("Done").TestId("named"),
            Text("hidden").AccessibilityHidden().TestId("hidden"),
            Text("shown")));

        AccessibleElement root = ui.Accessibility;
        foreach (AccessibleElement element in root.DescendantsAndSelf())
        {
            Assert.IsFalse(element.IsHidden, "nothing in the tree is flagged hidden: " + element.Name);
            Assert.AreNotEqual("decoration", element.TestId);
            Assert.AreNotEqual("hidden", element.TestId);
        }

        Assert.AreEqual("Done", ui.FindAccessible(SemanticRole.Image).Name, "a named icon is an image");
        Assert.IsNull(ui.AccessibleElementOf(ui.FindByTestId("decoration")));
    }
}
