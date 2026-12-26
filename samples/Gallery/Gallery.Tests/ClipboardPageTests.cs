using Fuju.Testing;
using Gallery;

namespace Gallery.Tests;

/// <summary>Copying a selection and pasting a copied image on the clipboard page.</summary>
[TestClass]
public sealed class ClipboardPageTests
{
    [TestMethod]
    public void MovingFocusToTheCopyButtonKeepsTheSelection()
    {
        (UITest ui, AppState state) = GalleryHarness.Mount();
        using (ui)
        {
            GalleryHarness.Show(ui, state, "clipboard");
            ui.Click("clipboard-select-all");
            ui.Click("clipboard-selection-copy");
            ui.Expect("clipboard-selection-status").HasText("Copied");
            Assert.AreEqual("Build 42 — 编译完成 ✅\nReady for review.", ui.Platform.TestClipboard.Text);
        }
    }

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
