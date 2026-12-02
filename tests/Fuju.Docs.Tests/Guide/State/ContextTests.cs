using Fuju;
using Fuju.Testing;

namespace State.Tests;

[TestClass]
public sealed class ContextTests
{
    [TestMethod]
    public void ADescendantFollowsTheValueItsAncestorProvides()
    {
        using var ui = UITest.Mount(() => new MailShell());
        Assert.AreEqual("Signed out", ui.FindByTestId<TextNode>("who").Content);

        var shell = ui.Find<MailShell>();
        shell.SignedIn = new Account { Name = "Ada" };
        ui.RunUntilIdle();
        Assert.AreEqual("Ada", ui.FindByTestId<TextNode>("who").Content);

        shell.SignedIn!.Name = "Ada Lovelace";
        ui.RunUntilIdle();
        Assert.AreEqual("Ada Lovelace", ui.FindByTestId<TextNode>("who").Content);
    }
}
