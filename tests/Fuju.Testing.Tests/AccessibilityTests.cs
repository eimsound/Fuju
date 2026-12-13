using Fuju.Accessibility;
using Fuju.Fluent;
using static Fuju.UI;

namespace Fuju.Testing.Tests;

/// <summary>Testing an application's accessibility through UITest, without an assistive technology.</summary>
[TestClass]
public sealed class AccessibilityTests
{
    [TestMethod]
    public void TheCounterReadsAsAScreenReaderSeesItAndAButtonPressesThroughIt()
    {
        using var ui = UITest.Mount(() => new Counter());
        AccessibleElement window = ui.Accessibility;
        Assert.AreEqual(SemanticRole.Window, window.Role);
        AccessibleElement plus = ui.FindAccessible(SemanticRole.Button, "+");
        Assert.AreEqual("plus", plus.TestId, "The test identifier is what UI Automation and macOS expose as the element's identifier.");
        Assert.IsTrue(plus.Bounds.Width > 0 && plus.Bounds.Height > 0);
        Assert.IsTrue(ui.PerformAccessibilityAction(plus, SemanticAction.Click));
        Assert.AreEqual("Clicked 1 times", ui.FindAccessible(SemanticRole.Label).Value);
        Assert.IsGreaterThan(0, ui.Window.Accessibility!.Changes, "The change was sent to the platform.");
    }

    [TestMethod]
    public void ACustomActionRunsByItsNameAndAMissingOneListsThoseOffered()
    {
        var done = new List<string>();
        using var ui = UITest.Mount(() => Column(
            Text("Message from Ana").TestId("row").AccessibleAction("Archive", () => done.Add("archive")).AccessibleAction("Delete", () => done.Add("delete")),
            Button("Plain", () => { }).TestId("plain")));
        AccessibleElement row = ui.AccessibleElementOf(ui.FindByTestId("row"))!;
        Assert.IsTrue(ui.PerformAccessibilityAction(row, "Delete"));
        CollectionAssert.AreEqual(new[] { "delete" }, done);

        var missing = Assert.ThrowsExactly<UITestException>(() => ui.PerformAccessibilityAction(row, "Reply"));
        Assert.AreEqual("The element offers no custom action named \"Reply\"; it offers \"Archive\", \"Delete\".", missing.Message);
        var none = Assert.ThrowsExactly<UITestException>(() => ui.PerformAccessibilityAction(ui.FindAccessible(SemanticRole.Button, "Plain"), "Reply"));
        StringAssert.EndsWith(none.Message, "; it offers none.");
    }

    [TestMethod]
    public void AuditAsksThatLandmarksOfOneKindAndCustomActionsOfOneElementBeToldApart()
    {
        using (UITest good = UITest.Mount(() => Column(
            Column(Button("Home", () => { })).Role(SemanticRole.Navigation).AccessibleName("Main menu"),
            Column(Button("Next", () => { })).Role(SemanticRole.Navigation).AccessibleName("Pages"),
            Column(Text("Only one")).Role(SemanticRole.Complementary),
            Text("Row").AccessibleAction("Archive", () => { }).AccessibleAction("Delete", () => { }))))
            good.Audit();

        using var ui = UITest.Mount(() => Column(
            Column(Button("Home", () => { })).Role(SemanticRole.Navigation).TestId("first"),
            Column(Button("Next", () => { })).Role(SemanticRole.Navigation).TestId("second"),
            Column(Text("a")).Role(SemanticRole.Search).AccessibleName("Find"),
            Column(Text("b")).Role(SemanticRole.Search).AccessibleName("Find"),
            Text("Row").TestId("row").AccessibleAction("Delete", () => { }).AccessibleAction("Delete", () => { })));
        var e = Assert.ThrowsExactly<UITestException>(ui.Audit);
        StringAssert.StartsWith(e.Message, "The window fails its audit in 5 places:");
        StringAssert.Contains(e.Message, "is one of 2 Navigation landmarks and has no name of its own (none)");
        StringAssert.Contains(e.Message, "is one of 2 Search landmarks and has no name of its own (\"Find\" is repeated)");
        StringAssert.Contains(e.Message, "Label, the node TextNode \"row\" offers two custom actions named \"Delete\"");
    }

    [TestMethod]
    public void AnApplicationNamesEachOfItsNavigationLandmarksThroughTheControlsThatMakeThem()
    {
        NavigationEntry[] items = [FluentUI.NavigationViewItem("inbox", "Inbox"), FluentUI.NavigationViewItem("sent", "Sent")];
        foreach (NavigationPaneMode mode in new[] { NavigationPaneMode.Left, NavigationPaneMode.Top })
        {
            Node Page(bool named) => FluentUI.NavigationView(() => "inbox", _ => { }, items, () => Column(
                    FluentUI.PagerControl(5, () => 0, _ => { }).AccessibleName(named ? "Messages pages" : null)),
                paneMode: mode).PaneAccessibleName(named ? "Folders" : null);

            using (UITest unnamed = UITest.Mount(() => Page(false), new Size(1200, 600)))
            {
                var e = Assert.ThrowsExactly<UITestException>(unnamed.Audit);
                StringAssert.Contains(e.Message, "is one of 2 Navigation landmarks");
            }

            using UITest ui = UITest.Mount(() => Page(true), new Size(1200, 600));
            ui.Audit();
            Assert.AreEqual("Folders", ui.FindAccessible(SemanticRole.Navigation, "Folders").Name);
        }
    }
}
