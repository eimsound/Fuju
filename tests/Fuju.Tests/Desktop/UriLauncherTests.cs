using Fuju.Platform;
using Fuju.Testing;
using Fuju.Tests.Fakes;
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

    [TestMethod]
    public void OpenPassesTopLevelOwnerForWindowOrPopupAndNullOutsideOrClosed()
    {
        using var inner = new TestPlatform();
        var recording = new OwnerRecordingPlatform(inner);
        var popupOpen = new Signal<bool>(false);
        StackLayout mainBtn = null!;
        StackLayout popupBtn = null!;
        StackLayout closeAndOpenBtn = null!;
        Task<bool>? closedWindowTask = null;

        var app = new OwnerTestApp(() => Column(
            mainBtn = Button("Main", () => _ = UriLauncher.Open("https://example.com/main")),
            closeAndOpenBtn = Button("CloseAndOpen", () =>
            {
                WindowHost.Ambient!.Close();
                closedWindowTask = UriLauncher.Open("https://example.com/closed");
            }),
            ShowPopup(() => popupOpen.Value, () =>
                popupBtn = Button("Pop", () => _ = UriLauncher.Open("https://example.com/popup")))));

        inner.Script = p =>
        {
            TestWindow mainWindow = p.Windows[0];
            mainWindow.Settle();

            mainWindow.Click(mainBtn);
            Assert.HasCount(1, recording.Calls);
            Assert.AreSame(mainWindow, recording.Calls[0].Owner);

            popupOpen.Value = true;
            mainWindow.Settle();
            p.DrainPosted();
            Assert.HasCount(2, p.Windows);
            TestWindow popupWindow = p.Windows[1];
            popupWindow.Settle();
            popupWindow.Click(popupBtn);
            Assert.HasCount(2, recording.Calls);
            Assert.AreSame(mainWindow, recording.Calls[1].Owner, "popup call resolves to host top-level window");

            popupOpen.Value = false;
            mainWindow.Settle();
            p.DrainPosted();

            // Outside any window handler scope -> null owner.
            Assert.IsTrue(UriLauncher.Open("https://example.com/outside").Result);
            Assert.HasCount(3, recording.Calls);
            Assert.IsNull(recording.Calls[2].Owner);

            // Inside a closed window handler scope: still launches, passing null owner rather than a closed window.
            mainWindow.Click(closeAndOpenBtn);
            Assert.IsNotNull(closedWindowTask);
            Assert.IsTrue(closedWindowTask.Result);
            Assert.HasCount(4, recording.Calls);
            Assert.IsNull(recording.Calls[3].Owner);
        };

        App.Run(app, recording);
        Assert.HasCount(4, recording.Calls);
    }

    private sealed class OwnerTestApp(Func<Node> content) : App
    {
        protected override Window MainWindow() => Window("Main", new Size(300, 200), content);
    }

    private sealed class OwnerRecordingPlatform(TestPlatform inner) : IPlatform, IPlatformUriLauncher
    {
        public List<(Uri Uri, IPlatformWindow? Owner)> Calls { get; } = [];
        public bool CanOpenUris => true;
        public Fuju.Typography.ITextSystem TextSystem => inner.TextSystem;
        public IClipboard? Clipboard => inner.Clipboard;
        public KeyModifiers PrimaryModifier => inner.PrimaryModifier;
        public SystemAppearance Appearance => inner.Appearance;
        public IPlatformWindow CreateWindow(in WindowOptions options, IWindowEvents events) => inner.CreateWindow(options, events);
        public void Run(Action onReady) => inner.Run(onReady);
        public void Quit() => inner.Quit();
        public void Post(Action action) => inner.Post(action);
        public void ObserveAppearance(Action? changed) => inner.ObserveAppearance(changed);
        public Task<bool> OpenUriAsync(Uri uri, IPlatformWindow? owner)
        {
            Calls.Add((uri, owner));
            return Task.FromResult(true);
        }
    }
}
