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
            ui.Expect("semantic-tree-tree").IsAbsent();
            ui.Click("semantic-tree-read");
            ui.AdvanceTime(TimeSpan.FromMilliseconds(50));
            ui.Expect("semantic-tree-tree").IsVisible();
            Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Content.EndsWith(" elements", StringComparison.Ordinal) && t.Content != "0 elements"));

            ui.Type("semantic-tree-filter", "navigation");
            ui.Expect("semantic-tree-matches").Exists();
            Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Spans.Length > 0 && t.Spans[0].Text == "navigation"), "The pane is a navigation landmark.");
        }
    }
}
