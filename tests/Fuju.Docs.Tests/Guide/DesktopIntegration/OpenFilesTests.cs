using Fuju;
using Fuju.Testing;

namespace DesktopIntegration.Tests;

[TestClass]
public sealed class OpenFilesTests
{
    [TestMethod]
    public void AFileTheSystemOpensWithTheApplicationIsReadIntoTheMainWindow()
    {
        string path = Path.Combine(Path.GetTempPath(), "fuju-docs-" + Guid.NewGuid().ToString("N") + ".md");
        File.WriteAllText(path, "# Notes");
        try
        {
            UITest.Run(new MarkdownApp(), ui =>
            {
                ui.Platform.RequestOpenFromSystem(FileItem.FromPath(path));
                ui.RunUntil(() => ui.FindByTestId<TextNode>("body").Content == "# Notes");
                Assert.AreEqual(Path.GetFileName(path), ui.FindByTestId<TextNode>("title").Content);
            });
        }
        finally
        {
            File.Delete(path);
        }
    }
}
