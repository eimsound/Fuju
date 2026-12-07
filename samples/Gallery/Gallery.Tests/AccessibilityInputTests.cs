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
            ui.ExpectText("Not read yet").IsVisible();
            ui.Click("semantic-tree-read");
            ui.AdvanceTime(TimeSpan.FromMilliseconds(50));
            ui.Expect("semantic-tree-tree").IsVisible();
            ui.ExpectText("Not read yet").IsAbsent();
            ui.ExpectText("0 elements").IsAbsent();

            ui.Type("semantic-tree-filter", "navigation");
            ui.Expect("semantic-tree-matches").Exists();
            ui.Within("semantic-tree-matches").ExpectText("navigation  \"Pages\"").IsVisible(); // The pane is a navigation landmark.
        }
    }
}
