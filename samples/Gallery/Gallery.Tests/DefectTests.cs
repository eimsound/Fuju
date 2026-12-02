using Fuju.Testing;
using static Fuju.UI;

namespace Gallery.Tests;

/// <summary>
/// Reproductions of defects the gallery found in the framework's controls, kept as regression tests now that they are
/// fixed. (The reproductions found with each page are in that page's test file.)
/// </summary>
[TestClass]
public sealed class DefectTests
{
    /// <summary>
    /// A content dialog with a short text is as tall as its content (WinUI sizes the dialog to its content between its
    /// minimum and maximum height). Its card was a column whose scrolled content grew, and a column with a growing child
    /// fills its axis, so the card took its maximum height (756, or the window's) whatever it held.
    /// </summary>
    [TestMethod]
    public void AShortContentDialogFitsItsContent()
    {
        ContentDialogOperation? operation = null;
        using UITest ui = UITest.Mount(() => Button("Ask", () => operation = Dialog.Show("Delete file?", "The file will be moved to the bin.", "Delete", null, "Cancel")), new Size(1280, 840));
        ui.Click(ui.FindByText("Ask"));
        ui.RunAnimations();

        Node? card = null;
        for (Node? n = ui.FindByText("The file will be moved to the bin."); n is not null; n = n.Parent)
        {
            if (n is ScrollViewNode)
                card = n.Parent;
        }

        Assert.IsNotNull(card);
        Assert.IsLessThan(320f, UITest.BoundsOf(card!).Height, "A title, a sentence and a row of buttons need less than 320 px.");
        Assert.IsNotNull(operation);
    }
}
