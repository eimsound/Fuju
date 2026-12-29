using Fuju.Accessibility;
using Fuju.Fluent;
using Fuju.Testing;
using static Fuju.Fluent.FluentUI;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class BreadcrumbBarTests
{
    [TestMethod]
    public void LeadingItemsCollapseIntoTheMenuAndTheCurrentOneStays()
    {
        var width = new Signal<float>(600);
        BreadcrumbBarNode<string> bar = null!;
        (string Item, int Index) clicked = default;
        using var ui = UITest.Mount(() => Stack(Stack(bar = BreadcrumbBar(() => ["Home", "Documents", "Reports", "Annual"],
            (item, index) => clicked = (item, index))).Width(() => width.Value)), new Size(700, 100));
        Assert.AreEqual(0, bar.CollapsedCount);
        Assert.IsFalse(bar.EllipsisButton.IsEffectivelyVisible);

        width.Value = 10;
        ui.RunUntilIdle();
        Assert.AreEqual(3, bar.CollapsedCount);
        Assert.IsTrue(bar.EllipsisButton.IsEffectivelyVisible);
        ui.Click(bar.EllipsisButton);
        ui.Click(ui.FindByRole(SemanticRole.MenuItem, "Documents"));
        Assert.AreEqual(("Documents", 1), clicked);

        width.Value = 600;
        ui.RunUntilIdle();
        Assert.AreEqual(0, bar.CollapsedCount);
    }

    [TestMethod]
    public void AnItemThatStaysInTheTrailKeepsItsButtonAndFocus()
    {
        var path = new StateList<string> { "Home", "Documents", "Reports" };
        using var ui = UITest.Mount(() => BreadcrumbBar(() => path, (_, _) => { }), new Size(700, 100));
        var home = (Node)ui.FindAccessible(SemanticRole.Button, "Home").Node!;
        Assert.IsTrue(home.Focus());

        path.Add("Annual");
        ui.RunUntilIdle();
        Assert.AreSame(home, ui.FindAccessible(SemanticRole.Button, "Home").Node);
        Assert.IsTrue(home.IsFocused);
        ui.FindAccessible(SemanticRole.Button, "Reports"); // No longer the current one, so a button.
    }
}
