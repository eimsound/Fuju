using Fuju.Testing;
using Gallery;

namespace Gallery.Tests;

/// <summary>The clipboard page's image example: copying puts a PNG on the clipboard and pasting shows it.</summary>
[TestClass]
public sealed class ClipboardPageTests
{
    [TestMethod]
    public void TheImageExampleCopiesAPngAndPastesItBack()
    {
        (UITest ui, AppState state) = GalleryHarness.Mount();
        using (ui)
        {
            GalleryHarness.Show(ui, state, "clipboard");
            Assert.IsFalse(ui.Platform.TestClipboard.HasImage);

            ui.Click("clipboard-image-copy");
            Assert.IsTrue(ui.Platform.TestClipboard.HasImage, "copying put a PNG on the clipboard");
            ui.Expect("clipboard-image-status").ContainsText("Copied");

            ui.Click("clipboard-image-paste");
            ui.Expect("clipboard-image-status").ContainsText("Pasted");
            ui.Expect("clipboard-image-pasted").Exists();

            ui.Platform.TestClipboard.Image = null;
            ui.Click("clipboard-image-paste");
            ui.Expect("clipboard-image-status").ContainsText("No image");
            ui.Expect("clipboard-image-pasted").IsAbsent();
        }
    }
}
