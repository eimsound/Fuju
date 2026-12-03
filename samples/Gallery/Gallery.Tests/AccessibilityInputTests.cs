using Fuju.Testing;
using Gallery;

namespace Gallery.Tests;

/// <summary>The semantic tree inspector page reads the gallery's own tree and filters it.</summary>
[TestClass]
public sealed class AccessibilityInputTests
{
    private static (UITest Ui, AppState State) Open(string page)
    {
        (UITest ui, AppState state) = GalleryHarness.Mount();
        GalleryHarness.Show(ui, state, page);
        return (ui, state);
    }

    [TestMethod]
    public void TheSemanticTreePageReadsTheGallerysOwnTree()
    {
        (UITest ui, _) = Open("semantic-tree");
        using (ui)
        {
            Assert.IsNull(ui.TryFind(n => n.TestIdentifier == "semantic-tree-tree"));
            ui.Click(ui.FindByTestId("semantic-tree-read"));
            ui.RunUntilIdle();
            ui.AdvanceTime(TimeSpan.FromMilliseconds(50));
            Node tree = ui.FindByTestId("semantic-tree-tree");
            Assert.IsTrue(tree.IsVisible);
            Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Content.EndsWith(" elements", StringComparison.Ordinal) && t.Content != "0 elements"));

            ui.Type(ui.FindByTestId("semantic-tree-filter"), "navigation");
            ui.RunUntilIdle();
            Assert.IsNotNull(ui.TryFind(n => n.TestIdentifier == "semantic-tree-matches"));
            Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Spans.Length > 0 && t.Spans[0].Text == "navigation"), "The pane is a navigation landmark.");
        }
    }
}
