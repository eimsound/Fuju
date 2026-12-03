using Fuju.Testing;
using Gallery.Pages;

namespace Gallery.Tests;

/// <summary>
/// Verifies that the gallery's generated <see cref="IExample.SourceCode"/> properties follow the shared snippet
/// formatting rules and reach the UI copy button intact under both JIT and Native AOT.
/// </summary>
[TestClass]
public sealed class ExampleSourceTests
{
    [TestMethod]
    public void GeneratedExampleSourcesFollowSharedSnippetFormatting()
    {
        AssertCleanSource<ButtonsPage.Kinds>("Kinds");
        AssertCleanSource<SvgPage.FromText>("FromText");
        AssertCleanSource<ControlFamilyPage.NumberBoxExample>("NumberBoxExample");
        AssertCleanSource<EnterExitPage.TimingExample>("TimingExample");
        AssertCleanSource<WindowsPage.Second>("Second");
    }

    [TestMethod]
    public void GalleryCodeViewCopiesExactGeneratedExampleSource()
    {
        (UITest ui, AppState state) = GalleryHarness.Mount();
        using (ui)
        {
            GalleryHarness.Show(ui, state, "svg");
            Node copy = ui.Within("svg-text").FindByTestId("code-copy");
            GalleryHarness.Reveal(ui, copy);
            ui.Click(copy);
            ui.RunUntilIdle();

            Assert.AreEqual(SvgPage.FromText.SourceCode, ui.Platform.TestClipboard.Text);
        }
    }

    private static void AssertCleanSource<T>(string className)
        where T : IExample
    {
        string source = T.SourceCode;
        Assert.IsFalse(string.IsNullOrEmpty(source), className + ": source must not be empty.");
        Assert.IsFalse(source.Contains("[Example", StringComparison.Ordinal), className + ": [Example] must be stripped.");
        Assert.IsFalse(source.Contains('\r', StringComparison.Ordinal), className + ": source must use LF line endings.");
        Assert.IsFalse(char.IsWhiteSpace(source[0]), className + ": leading whitespace/blank lines must be stripped.");
        Assert.IsFalse(char.IsWhiteSpace(source[source.Length - 1]), className + ": trailing whitespace/blank lines must be stripped.");
        StringAssert.StartsWith(source, "public sealed partial class " + className);

        foreach (string line in source.Split('\n'))
            Assert.AreEqual(line.TrimEnd(), line, className + ": line has trailing whitespace.");
    }
}
