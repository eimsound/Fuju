using Fuju.Accessibility;
using Fuju.Fluent;
using Fuju.Input;
using Fuju.Platform;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class TagTests
{
    [TestMethod]
    public void ATagsLabelFollowsWhatItReadsAndATagShowsAnyContent()
    {
        var label = new Signal<string>("New");
        var on = new Signal<bool>(false);
        int dismissed = 0;
        TextNode inside = null!, reference = null!;
        using var ui = Fuju.Testing.UITest.Mount(() => Column(
            Tag(Slot(() => label.Value)),
            ToggleTag(Slot(() => label.Value + " only"), () => on.Value, v => on.Value = v),
            reference = Text("Ada").FontSize(12),
            Tag(Slot(() => Row(inside = Text("Ada"))), onDismiss: () => dismissed++),
            ToggleTag(Slot(() => Row(Icon(Glyphs.Search), Text("Pinned"))), () => on.Value, v => on.Value = v)), new Size(300, 300));
        label.Value = "Neu";
        ui.RunUntilIdle();
        Assert.IsTrue(ui.Accessibility.DescendantsAndSelf().Any(e => e.Value == "Neu"), "the tag's text");
        ui.FindAccessible(SemanticRole.Button, "Neu only");
        Assert.AreEqual(reference.Bounds.Size, inside.Bounds.Size, "text in a tag is 12 px");
        Assert.IsTrue(ui.PerformAccessibilityAction(ui.FindAccessible(SemanticRole.Button, "Close"), SemanticAction.Click));
        Assert.AreEqual(1, dismissed);
        Assert.IsTrue(ui.PerformAccessibilityAction(ui.FindAccessible(SemanticRole.Button, "Pinned"), SemanticAction.Click));
        Assert.IsTrue(on.Value);
    }

    [TestMethod]
    public void AToggleTagIsDismissedByItsButtonOrAKeyWithoutToggling()
    {
        var on = new Signal<bool>(false);
        int dismissed = 0;
        RowLayout tag = null!;
        using var ui = Fuju.Testing.UITest.Mount(() => tag = ToggleTag("Draft", () => on.Value, v => on.Value = v, onDismiss: () => dismissed++), new Size(300, 100));
        ui.Click(ui.FindByText("Draft"));
        Assert.IsTrue(on.Value);
        ui.Click(tag.Children[^1]);
        Assert.AreEqual(1, dismissed);
        Assert.IsTrue(on.Value, "the button is not the tag");
        ui.FindAccessible(SemanticRole.Button, "Draft");
        Assert.IsTrue(ui.PerformAccessibilityAction(ui.FindAccessible(SemanticRole.Button, "Close"), SemanticAction.Click));
        tag.Focus();
        ui.Press(Key.Delete);
        tag.Children[^1].Focus();
        ui.Press(Key.Backspace);
        Assert.AreEqual(4, dismissed);
        Assert.IsTrue(on.Value);
    }
}
