using Fuju.Testing;
using Gallery.Pages;

namespace Gallery.Tests;

[TestClass]
public sealed class ExampleSourceTests
{
    [TestMethod]
    public void GalleryCodeViewCopiesExactGeneratedExampleSource()
    {
        (UITest ui, AppState state) = GalleryHarness.Mount();
        using (ui)
        {
            GalleryHarness.Show(ui, state, "svg");
            ui.Click("code-copy:svg-text");

            StringAssert.StartsWith(SvgPage.FromText.SourceCode, "public sealed partial class FromText");
            Assert.AreEqual(SvgPage.FromText.SourceCode, ui.Platform.TestClipboard.Text);
        }
    }
}
