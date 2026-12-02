using Fuju;
using Fuju.Input;
using Fuju.Testing;

namespace DesktopIntegration.Tests;

[TestClass]
public sealed class OpeningUriTests
{
    [TestMethod]
    public void TheLinkAndTheButtonOpenTheirAddresses()
    {
        using var ui = UITest.Mount(() => new About());

        ui.Tab(); // the link
        ui.Press(Key.Enter);
        ui.Click(ui.FindByText("Write to us"));

        CollectionAssert.AreEqual(
            new[] { "https://example.com/docs", "mailto:hello@example.com" },
            ui.Platform.OpenedUris.Select(uri => uri.AbsoluteUri).ToArray());
        Assert.AreEqual("", ui.FindByTestId<TextNode>("status").Content);
    }

    [TestMethod]
    public void ASystemThatCannotOpenUrisSaysSo()
    {
        using var ui = UITest.Mount(() => new About());
        ui.Platform.CanOpenUris = false;

        ui.Click(ui.FindByText("Write to us"));

        Assert.AreEqual(0, ui.Platform.OpenedUris.Count);
        Assert.AreEqual("No mail program answered", ui.FindByTestId<TextNode>("status").Content);
    }

    [TestMethod]
    public void ASchemeTheCallerNamesIsOpened()
    {
        using var ui = UITest.Mount(() => new Contact("+15550100"));

        ui.Click(ui.FindByText("Call"));

        Assert.AreEqual("tel:+15550100", ui.Platform.OpenedUris.Single().AbsoluteUri);
    }
}
