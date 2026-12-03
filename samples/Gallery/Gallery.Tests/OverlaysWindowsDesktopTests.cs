using Fuju.Testing;
using Gallery;

namespace Gallery.Tests;

/// <summary>Defect regression for dialog closing and tree refresh.</summary>
[TestClass]
public sealed class OverlaysWindowsDesktopTests
{
    private static (UITest Ui, AppState State) Open(string page)
    {
        (UITest ui, AppState state) = GalleryHarness.Mount();
        GalleryHarness.Show(ui, state, page);
        return (ui, state);
    }

    /// <summary>
    /// After a dialog closes, the window's elements are read again and take clicks. (An element read before the dialog
    /// opened is stale afterwards: the window's records were dropped while it was inert. The generic click pass must
    /// read the elements again after each click.)
    /// </summary>
    [TestMethod]
    public void TheWindowTakesClicksAgainOnceTheDialogsExitHasRun()
    {
        (UITest ui, _) = Open("dialog");
        using (ui)
        {
            ui.Click(ui.FindByTestId("dialog-shorthand-open"));
            ui.Press(Key.Escape);
            ui.RunUntilIdle();
            ui.AdvanceTime(TimeSpan.FromMilliseconds(500));
            Fuju.Accessibility.AccessibleElement button = ui.AccessibleElementOf(ui.FindByTestId("dialog-full-open"))!;
            Assert.IsTrue(ui.PerformAccessibilityAction(button, Fuju.Accessibility.SemanticAction.Click));
            ui.RunUntilIdle();
            Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Content == "Install the update?"));
        }
    }
}
