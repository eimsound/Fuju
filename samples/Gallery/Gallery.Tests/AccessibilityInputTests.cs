using Fuju.Testing;
using Gallery;

namespace Gallery.Tests;

/// <summary>The gallery's accessibility and text input examples.</summary>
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
    public void AMessageKeepsTheChosenSamAndTheNextDraftStartsEmpty()
    {
        using var ui = UITest.Mount(() => new Pages.InlineContentPage.Mentions());
        ui.Type("mentions-draft", "Hi @sa");
        ui.ExpectText("Sam · Design").IsVisible();
        ui.Press(Key.ArrowDown);
        ui.Press(Key.Enter);
        var box = ui.FindByTestId<TextEditorNode>("mentions-draft");
        Assert.AreEqual("Hi \uFFFC", box.Text);
        ui.Click(ui.FindByText("@Sam"));
        ui.Expect("mentions-profile").HasText("Sam · Engineering (s2)");
        Assert.IsTrue(box.IsFocused);
        ui.Type(" @s");
        ui.Click(ui.FindByText("Sam · Design"));
        Assert.AreEqual("Hi \uFFFC \uFFFC", box.Text);
        ui.Click("mentions-send");
        Assert.AreEqual("", box.Text);
        var sent = ui.Find<Pages.InlineContentPage.Mentions>().Sent;
        Assert.AreEqual("Hi @Sam @Sam", sent.ToPlainText());
        Assert.AreEqual("s2", ((Pages.InlineContentPage.Mentions.Person)sent.Segments[1].Token!.Value).Id);
        Assert.AreEqual("s1", ((Pages.InlineContentPage.Mentions.Person)sent.Segments[3].Token!.Value).Id);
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
