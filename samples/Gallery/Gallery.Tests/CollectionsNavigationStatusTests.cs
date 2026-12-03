using Fuju.Accessibility;
using Fuju.Testing;

namespace Gallery.Tests;

/// <summary>
/// Defect regressions across the collections, navigation and status controls.
/// </summary>
[TestClass]
public sealed class CollectionsNavigationStatusTests
{
    /// <summary>
    /// An info bar shown through its own <c>isOpen</c> with an action opens a second time: each opening builds a new bar
    /// around the same action node, which takes it from the closed one (it used to throw "The node already has a parent").
    /// </summary>
    [TestMethod]
    public void AnInfoBarWithAnActionOpensAgain()
    {
        var open = new Signal<bool>(true);
        using UITest ui = UITest.Mount(() => Fuju.Fluent.FluentUI.InfoBar(InfoBarSeverity.Warning, "Title", "Message", () => open.Value, () => open.Value = false,
            Fuju.Fluent.FluentUI.Button("Retry", () => { })), new Size(400, 120));
        open.Value = false;
        ui.RunUntilIdle();
        open.Value = true;
        ui.RunUntilIdle();
        Assert.IsNotNull(ui.TryFind(n => n is TextNode { Content: "Retry" }));
    }

    /// <summary>
    /// A screen reader that activates a button whose handler calls <c>Toast.Show(message)</c> gets the toast, as a pointer
    /// click does (the handler used to run outside the window's input handling and outside the node's scope, so
    /// <c>Toast.Show</c> found no window).
    /// </summary>
    [TestMethod]
    public void AToastShownByAScreenReadersClickAppears()
    {
        using UITest ui = UITest.Mount(() => Fuju.Fluent.FluentUI.Button("Save", () => Toast.Show("Saved.")), new Size(400, 300));
        AccessibleElement button = ui.FindAccessible(SemanticRole.Button, "Save");
        Assert.IsTrue(ui.PerformAccessibilityAction(button, SemanticAction.Click));
        ui.AdvanceTime(TimeSpan.FromMilliseconds(700));
        Assert.IsNotNull(ui.TryFind(n => n is TextNode { Content: "Saved." }));
    }
}
