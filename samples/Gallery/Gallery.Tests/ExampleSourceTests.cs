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
    public void SvgExampleSourceMatchesExactDedentedRawString()
    {
        string expected = """"
            public sealed partial class FromText : Component
            {
                private static readonly SvgSource Sun = SvgSource.FromText(
                    """
                    <svg xmlns="http://www.w3.org/2000/svg" width="64" height="64" viewBox="0 0 64 64">
                      <circle cx="32" cy="32" r="14" fill="#FFB900"/>
                      <g stroke="#FFB900" stroke-width="4" stroke-linecap="round">
                        <path d="M32 4v8M32 52v8M4 32h8M52 32h8M12 12l6 6M46 46l6 6M12 52l6-6M46 18l6-6"/>
                      </g>
                    </svg>
                    """);

                protected override Node Build() => Row(Image(Sun).Width(64).Height(64).AccessibleName("Sun"));
            }
            """".ReplaceLineEndings("\n");

        Assert.AreEqual(expected, SvgPage.FromText.SourceCode);
    }

    [TestMethod]
    public void ButtonsExampleSourceMatchesExactDedentedClass()
    {
        string expected = """
            public sealed partial class Kinds : Component
            {
                [State] public partial int Clicks { get; set; }

                protected override Node Build() => Column(
                    Row(
                        Button("Standard", () => Clicks++),
                        AccentButton("Accent", () => Clicks++),
                        SubtleButton("Subtle", () => Clicks++)).Gap(8),
                    Text(() => $"Clicked {Clicks} times").TestId("buttons-clicks"))
                    .Gap(12);
            }
            """.ReplaceLineEndings("\n");

        Assert.AreEqual(expected, ButtonsPage.Kinds.SourceCode);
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
