namespace Fuju.Docs.Tests.Snippets;

/// <summary>The pages under docs/ hold exactly the code of the regions they name.</summary>
[TestClass]
public sealed class SnippetTests
{
    [TestMethod]
    public void EveryPageMatchesItsSources()
    {
        string root = SnippetSync.FindRoot(AppContext.BaseDirectory);
        bool write = Environment.GetEnvironmentVariable(SnippetSync.UpdateVariable) == "1";
        List<string> problems = SnippetSync.Run(root, write);
        if (problems.Count > 0)
            Assert.Fail(string.Join('\n', problems));
    }
}
