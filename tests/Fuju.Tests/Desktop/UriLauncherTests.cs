using Fuju.Platform;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Desktop;

/// <summary>
/// Which URIs <see cref="UriLauncher"/> passes to the platform and which window owns each request.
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

        const string Https = "https://example.com/a b?q=ü";
        var http = new Uri("HTTP://example.com");
        const string Mail = "mailto:someone@example.com";
        Assert.IsTrue(Click(ui, () => UriLauncher.Open(Https)));
        Assert.IsTrue(Click(ui, () => UriLauncher.Open(http)));
        Assert.IsTrue(Click(ui, () => UriLauncher.Open(Mail)));

        Assert.IsFalse(Click(ui, () => UriLauncher.Open("file:///Applications/Calculator.app")));
        Assert.IsFalse(Click(ui, () => UriLauncher.Open("/usr/bin/true")));
        Assert.IsFalse(Click(ui, () => UriLauncher.Open(@"C:\Windows\System32\calc.exe")));
        Assert.IsFalse(Click(ui, () => UriLauncher.Open(@"\\server\share\run.exe")));
        Assert.IsFalse(Click(ui, () => UriLauncher.Open("javascript:alert(1)")));
        Assert.IsFalse(Click(ui, () => UriLauncher.Open("ms-settings:privacy")));
        Assert.IsFalse(Click(ui, () => UriLauncher.Open("docs/page.html")));
        Assert.IsFalse(Click(ui, () => UriLauncher.Open("")));
        Assert.IsFalse(Click(ui, () => UriLauncher.Open(new Uri("page.html", UriKind.Relative))));

        CollectionAssert.AreEqual(new[] { new Uri(Https), http, new Uri(Mail) }, ui.Platform.OpenedUris);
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
            Assert.AreSame(mainWindow, recording.Calls[0].Owner);

            popupOpen.Value = true;
            mainWindow.Settle();
            p.DrainPosted();
            Assert.HasCount(2, p.Windows);
            TestWindow popupWindow = p.Windows[1];
            popupWindow.Settle();
            popupWindow.Click(popupBtn);
            Assert.AreSame(mainWindow, recording.Calls[1].Owner, "popup call resolves to host top-level window");

            popupOpen.Value = false;
            mainWindow.Settle();
            p.DrainPosted();

            // Outside any window handler scope -> null owner.
            Assert.IsTrue(UriLauncher.Open("https://example.com/outside").Result);
            Assert.IsNull(recording.Calls[2].Owner);

            // Inside a closed window handler scope: still launches, passing null owner rather than a closed window.
            mainWindow.Click(closeAndOpenBtn);
            Assert.IsNotNull(closedWindowTask);
            Assert.IsTrue(closedWindowTask.Result);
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
