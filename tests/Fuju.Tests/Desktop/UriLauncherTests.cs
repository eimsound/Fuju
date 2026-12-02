using Fuju.Platform;
using Fuju.Testing;
using static Fuju.UI;

namespace Fuju.Tests.Desktop;

/// <summary>
/// <see cref="UriLauncher"/>: which URIs reach the platform (absolute ones of an allowed scheme, in their escaped
/// form, with the window that asked), and what is reported without a platform that opens them.
/// </summary>
[TestClass]
public sealed class UriLauncherTests
{
    /// <summary>Runs <paramref name="open"/> from a click, as an application would, and returns its result.</summary>
    private static bool Click(UITest ui, Func<Task<bool>> open)
    {
        Task<bool>? result = null;
        ui.Find<Probe>().Open = () => result = open();
        ui.Click(ui.FindByText("Open"));
        Assert.IsNotNull(result);
        Assert.IsTrue(result.IsCompletedSuccessfully);
        return result.Result;
    }

    private sealed class Probe : Component
    {
        public Action? Open;

        protected override Node Build() => Button("Open", () => Open?.Invoke());
    }

    [TestMethod]
    public void OnlyWebAndMailAddressesAreOpenedByDefault()
    {
        using var ui = UITest.Mount(() => new Probe());

        Assert.IsTrue(Click(ui, () => UriLauncher.Open("https://example.com/a b?q=ü")));
        Assert.IsTrue(Click(ui, () => UriLauncher.Open(new Uri("HTTP://example.com"))));
        Assert.IsTrue(Click(ui, () => UriLauncher.Open("mailto:someone@example.com")));

        Assert.IsFalse(Click(ui, () => UriLauncher.Open("file:///Applications/Calculator.app")));
        Assert.IsFalse(Click(ui, () => UriLauncher.Open("/usr/bin/true")));
        Assert.IsFalse(Click(ui, () => UriLauncher.Open(@"C:\Windows\System32\calc.exe")));
        Assert.IsFalse(Click(ui, () => UriLauncher.Open(@"\\server\share\run.exe")));
        Assert.IsFalse(Click(ui, () => UriLauncher.Open("javascript:alert(1)")));
        Assert.IsFalse(Click(ui, () => UriLauncher.Open("ms-settings:privacy")));
        Assert.IsFalse(Click(ui, () => UriLauncher.Open("docs/page.html")));
        Assert.IsFalse(Click(ui, () => UriLauncher.Open("")));
        Assert.IsFalse(Click(ui, () => UriLauncher.Open(new Uri("page.html", UriKind.Relative))));

        CollectionAssert.AreEqual(
            new[] { "https://example.com/a%20b?q=%C3%BC", "http://example.com/", "mailto:someone@example.com" },
            ui.Platform.OpenedUris.Select(uri => uri.AbsoluteUri).ToArray());
    }

    [TestMethod]
    public void TheSchemesTheCallerNamesReplaceTheDefaults()
    {
        using var ui = UITest.Mount(() => new Probe());

        Assert.IsTrue(Click(ui, () => UriLauncher.Open("tel:+15550100", "tel", "sms")));
        Assert.IsTrue(Click(ui, () => UriLauncher.Open(new Uri("file:///tmp/report.pdf"), "FILE")));
        Assert.IsFalse(Click(ui, () => UriLauncher.Open("https://example.com", "tel")));
        Assert.IsFalse(Click(ui, () => UriLauncher.Open("tel:+15550100", [])));
        Assert.IsFalse(Click(ui, () => UriLauncher.Open(new Uri("page.html", UriKind.Relative), "https")));

        CollectionAssert.AreEqual(
            new[] { "tel:+15550100", "file:///tmp/report.pdf" },
            ui.Platform.OpenedUris.Select(uri => uri.AbsoluteUri).ToArray());
    }

    [TestMethod]
    public void WithoutAPlatformThatOpensUrisTheCallReportsItAndDoesNotFail()
    {
        Assert.IsFalse(UriLauncher.IsSupported, "no application runs");
        Assert.IsFalse(UriLauncher.Open("https://example.com").Result);

        using var ui = UITest.Mount(() => new Probe());
        bool supported = false;
        Click(ui, () => Task.FromResult(supported = UriLauncher.IsSupported));
        Assert.IsTrue(supported);

        ui.Platform.CanOpenUris = false;
        Click(ui, () => Task.FromResult(supported = UriLauncher.IsSupported));
        Assert.IsFalse(supported);
        Assert.IsFalse(Click(ui, () => UriLauncher.Open("https://example.com")));
        Assert.AreEqual(0, ui.Platform.OpenedUris.Count);
    }
}
