using Fuju.Graphics;
using Fuju.Imaging;
using Fuju.Platform;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Typography;
using static Fuju.UI;

namespace Fuju.Tests.Desktop;

/// <summary>
/// <see cref="TrayIcon"/> through the optional platform interface: on a platform without a tray (nothing happens, and
/// the application ends with its last window) and on a fake with one (the description and its changes handed over, the
/// image decoded to fit the tray, disposal and the application's end removing the icon, the platform's activations and
/// choices running in the creator's scope, and <see cref="TrayIcon.KeepsApplicationRunning"/>).
/// </summary>
[TestClass]
public sealed class TrayIconTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private static ImageSource Picture(int width, int height, Color color) =>
        ImageSource.FromBytes(FakeImageDecoder.Encode(width, height, color));

    private sealed class Model
    {
        public readonly List<string> Ran = [];
        public WindowHost? RanIn;
        public bool RanOutsideScopes;

        public void Record(string what)
        {
            Ran.Add(what);
            RanIn = WindowHost.Ambient;
            RanOutsideScopes = Scope.CurrentScope is null;
        }
    }

    /// <summary>An application whose start-up hook runs <see cref="Started"/>.</summary>
    private sealed class TrayApp(Action started) : App
    {
        protected override Window MainWindow() => new("Main", () => Text("Main"));

        protected override void OnStarted() => started();
    }

    [TestMethod]
    public void TheDescriptionAndItsChangesReachThePlatformAndDisposalRemovesTheIcon()
    {
        using var platform = new TrayPlatform { IconPixels = new PixelSize(32, 32), IconScale = 2 };
        // The first decode waits until the script has seen the icon without its image.
        using var decoded = new ManualResetEventSlim();
        ((FakeImageDecoder)platform.Inner.ImageDecoder!).Gate = decoded;
        MenuEntry[] menu = [MenuFlyoutItem("Open", () => { }), MenuFlyoutSeparator(), MenuFlyoutItem("Quit", () => { })];
        MenuEntry[] other = [MenuFlyoutItem("Show", () => { })];
        TrayIcon? icon = null;
        var app = new TrayApp(() => icon = new TrayIcon
        {
            Icon = Picture(64, 32, new Color(1, 0, 0, 1)),
            ToolTip = "Sync",
            Menu = menu,
            IsTemplate = true,
        });
        platform.Inner.Script = p =>
        {
            FakeTrayIcon fake = platform.Icons[0];
            Assert.IsEmpty(fake.Images, "nothing is shown before the image has loaded");
            Assert.AreEqual("Sync", fake.ToolTip);
            Assert.AreSame(menu, fake.Menu, "the description, unchanged");
            Assert.IsTrue(fake.IsTemplate);

            decoded.Set();
            WaitFor(p, () => fake.Images.Count == 1);
            Assert.IsTrue(icon!.IsShown);
            (DecodedImage? image, Size size) = fake.Images[0];
            Assert.AreEqual(new PixelSize(32, 16), new PixelSize(image!.Width, image.Height), "decoded to fit the tray's size, keeping the aspect ratio");
            Assert.AreEqual(new Size(64, 32), size, "the natural size in logical pixels");

            icon.ToolTip = "Synced";
            icon.Menu = other;
            icon.IsTemplate = false;
            Assert.AreEqual("Synced", fake.ToolTip);
            Assert.AreSame(other, fake.Menu);
            Assert.IsFalse(fake.IsTemplate);

            icon.Icon = Picture(8, 8, new Color(0, 0, 1, 1));
            WaitFor(p, () => fake.Images.Count == 2);
            Assert.AreEqual(8, fake.Images[1].Image!.Width, "a smaller image is not scaled up");

            platform.IconPixels = new PixelSize(16, 16);
            icon.Icon = Picture(64, 64, new Color(0, 1, 0, 1));
            WaitFor(p, () => fake.Images.Count == 3);
            Assert.AreEqual(16, fake.Images[2].Image!.Width);
            fake.Events.OnIconSizeChanged();
            WaitFor(p, () => fake.Images.Count == 4);
            Assert.AreEqual(new Size(64, 64), fake.Images[3].Size, "decoded again after the tray's size changed");

            icon.Icon = null;
            Assert.HasCount(5, fake.Images);
            Assert.IsNull(fake.Images[4].Image, "no image takes the icon out of the tray");
            Assert.IsFalse(icon.IsShown);

            icon.Dispose();
            Assert.IsTrue(fake.IsDisposed);
            icon.ToolTip = "Later";
            Assert.AreEqual("Synced", fake.ToolTip, "nothing reaches the platform after disposal");
            p.Windows[0].Events.OnCloseRequested();
        };
        App.Run(app, platform);
    }

    [TestMethod]
    public void TheMenusDirectionFollowsTheWindowThatMadeTheIconAndThenTheMainWindowOpenedAfterIt()
    {
        using var platform = new TrayPlatform();
        TrayIcon? icon = null;
        var app = new TrayApp(() => icon = new TrayIcon { Icon = Picture(16, 16, new Color(1, 0, 0, 1)), KeepsApplicationRunning = true });
        platform.Inner.Script = p =>
        {
            FakeTrayIcon fake = platform.Icons[0];
            Assert.AreEqual(LayoutDirection.LeftToRight, fake.Direction);
            var first = (WindowHost)p.Windows[0].Events;
            first.AppWindow.Direction = LayoutDirection.RightToLeft;
            Reactive.Flush();
            Assert.AreEqual(LayoutDirection.RightToLeft, fake.Direction);

            WaitFor(p, () => icon!.IsShown);
            p.Windows[0].Events.OnCloseRequested();
            Assert.AreEqual(LayoutDirection.RightToLeft, fake.Direction, "kept while no window is open");
            App.Current.ShowMainWindow();
            var second = (WindowHost)p.Windows[^1].Events;
            Assert.AreNotSame(first, second);
            Reactive.Flush();
            Assert.AreEqual(LayoutDirection.LeftToRight, fake.Direction);
            second.AppWindow.Direction = LayoutDirection.RightToLeft;
            Reactive.Flush();
            Assert.AreEqual(LayoutDirection.RightToLeft, fake.Direction);

            icon!.Dispose();
            second.AppWindow.Direction = LayoutDirection.LeftToRight;
            Reactive.Flush();
            Assert.AreEqual(LayoutDirection.RightToLeft, fake.Direction, "nothing reaches the platform after disposal");
            p.Windows[^1].Events.OnCloseRequested();
        };
        App.Run(app, platform);
    }

    [TestMethod]
    public void ActivationsAndChoicesRunInTheScopeOfTheCodeThatCreatedTheIcon()
    {
        using var platform = new TrayPlatform();
        var m = new Model();
        MenuEntry[] menu =
        [
            MenuFlyoutItem("Open", () => m.Record("open")),
            MenuFlyoutItem("Disabled", () => m.Record("disabled"), isEnabled: () => false),
            MenuFlyoutSeparator(),
        ];
        TrayIcon? icon = null;
        var app = new TrayApp(() => icon = new TrayIcon { Menu = menu, Activated = () => m.Record("activated") });
        WindowHost? main = null;
        platform.Inner.Script = p =>
        {
            main = (WindowHost)p.Windows[0].Events;
            ITrayIconEvents events = platform.Icons[0].Events;

            events.OnActivated();
            CollectionAssert.AreEqual(new[] { "activated" }, m.Ran);
            Assert.AreSame(main, m.RanIn, "created in OnStarted: the main window's scope");

            events.OnMenuEntryChosen(menu[0]);
            events.OnMenuEntryChosen(menu[1]);
            events.OnMenuEntryChosen(menu[2]);
            CollectionAssert.AreEqual(new[] { "activated", "open" }, m.Ran, "a disabled entry and a separator run nothing");
            Assert.AreSame(main, m.RanIn);

            icon!.KeepsApplicationRunning = true;
            icon.Icon = Picture(16, 16, new Color(1, 0, 0, 1));
            WaitFor(p, () => icon.IsShown);
            p.Windows[0].Events.OnCloseRequested();
            Assert.IsFalse(p.QuitRequested);

            events.OnActivated();
            Assert.AreEqual("activated", m.Ran[^1]);
            Assert.IsTrue(m.RanOutsideScopes, "once the scope has gone, outside every window's code");

            icon.Dispose();
            events.OnActivated();
            Assert.HasCount(3, m.Ran, "nothing runs once the icon is disposed");
        };
        App.Run(app, platform);
    }

    [TestMethod]
    public void AShownIconThatKeepsTheApplicationRunningOutlivesTheLastWindowUntilItGoesOrTheApplicationQuits()
    {
        using var platform = new TrayPlatform();
        TrayIcon? keeping = null, other = null;
        var app = new TrayApp(() =>
        {
            keeping = new TrayIcon { Icon = Picture(16, 16, new Color(1, 0, 0, 1)), KeepsApplicationRunning = true };
            other = new TrayIcon { Icon = Picture(16, 16, new Color(0, 0, 1, 1)) };
        });
        platform.Inner.Script = p =>
        {
            WaitFor(p, () => keeping!.IsShown && other!.IsShown);
            p.Windows[0].Events.OnCloseRequested();
            Assert.IsFalse(p.QuitRequested, "a shown icon that keeps the application running");

            keeping!.Icon = null;
            Assert.IsTrue(p.QuitRequested, "once no shown icon keeps it running, the application ends");
        };
        App.Run(app, platform);

        using var second = new TrayPlatform();
        Task<bool>? quitting = null;
        app = new TrayApp(() => keeping = new TrayIcon { Icon = Picture(16, 16, new Color(1, 0, 0, 1)), KeepsApplicationRunning = true });
        second.Inner.Script = p =>
        {
            WaitFor(p, () => keeping!.IsShown);
            p.Windows[0].Events.OnCloseRequested();
            Assert.IsFalse(p.QuitRequested);
            quitting = App.Current.Quit(3);
            p.DrainPosted();
            Assert.IsTrue(p.QuitRequested, "App.Quit ends an application with no window");
        };
        Assert.AreEqual(3, App.Run(app, second));
        Assert.IsTrue(quitting!.Result);
        Assert.IsTrue(second.Icons[0].IsDisposed);

        using var third = new TrayPlatform();
        app = new TrayApp(() => keeping = new TrayIcon { Icon = Picture(16, 16, new Color(1, 0, 0, 1)), KeepsApplicationRunning = true });
        third.Inner.Script = p =>
        {
            WaitFor(p, () => keeping!.IsShown);
            p.Windows[0].Events.OnCloseRequested();
            Assert.IsFalse(p.QuitRequested);
            keeping!.Dispose();
            Assert.IsTrue(p.QuitRequested, "disposing the last icon that kept it running ends the application");
        };
        App.Run(app, third);
    }

    [TestMethod]
    public void WhereTheSystemShowsIconsOnlySometimesTheIconKeepsTheApplicationRunningOnlyWhileItIsShown()
    {
        using var platform = new TrayPlatform { ShowsIcons = false };
        TrayIcon? keeping = null;
        bool? supportedAtStart = null;
        var app = new TrayApp(() =>
        {
            supportedAtStart = TrayIcon.IsSupported;
            keeping = new TrayIcon { Icon = Picture(16, 16, new Color(1, 0, 0, 1)), KeepsApplicationRunning = true };
        });
        platform.Inner.Script = p =>
        {
            FakeTrayIcon fake = platform.Icons[0];
            fake.IsShown = false;
            WaitFor(p, () => fake.Images.Count == 1);
            Assert.IsFalse(keeping!.IsShown, "an image, but the system does not show it");
            Assert.IsFalse(fake.Activates, "no action");
            keeping.Activated = () => { };
            Assert.IsTrue(fake.Activates);

            platform.ShowsIcons = true;
            fake.IsShown = true;
            fake.Events.OnShownChanged();
            Assert.IsTrue(TrayIcon.IsSupported, "read when asked");
            Assert.IsTrue(keeping.IsShown);
            p.Windows[0].Events.OnCloseRequested();
            Assert.IsFalse(p.QuitRequested, "shown: the icon keeps the application running");

            platform.ShowsIcons = false;
            fake.IsShown = false;
            fake.Events.OnShownChanged();
            Assert.IsTrue(p.QuitRequested, "no longer shown: nothing is left to come back through, and the application ends");
        };
        App.Run(app, platform);
        Assert.IsFalse(supportedAtStart);

        using var second = new TrayPlatform { ShowsIcons = false };
        app = new TrayApp(() => keeping = new TrayIcon { Icon = Picture(16, 16, new Color(1, 0, 0, 1)), KeepsApplicationRunning = true });
        second.Inner.Script = p =>
        {
            FakeTrayIcon fake = second.Icons[0];
            fake.IsShown = false;
            WaitFor(p, () => fake.Images.Count == 1);
            p.Windows[0].Events.OnCloseRequested();
            Assert.IsTrue(p.QuitRequested, "the last window closed while the icon was not shown");
        };
        App.Run(app, second);
    }

    [TestMethod]
    public void ATitleWaitsForTheFirstImageAndKeepsTheApplicationRunningAloneOnlyWhereTheSystemShowsIt()
    {
        using var platform = new TrayPlatform { ShowsTitleAlone = true };
        using var decoded = new ManualResetEventSlim();
        ((FakeImageDecoder)platform.Inner.ImageDecoder!).Gate = decoded;
        TrayIcon? icon = null;
        var app = new TrayApp(() => icon = new TrayIcon { Icon = Picture(16, 16, new Color(1, 0, 0, 1)), Title = "3", KeepsApplicationRunning = true });
        platform.Inner.Script = p =>
        {
            FakeTrayIcon fake = platform.Icons[0];
            Assert.IsNull(fake.Title, "the title waits for the first image, so that the icon appears whole");
            Assert.IsFalse(icon!.IsShown);

            decoded.Set();
            WaitFor(p, () => fake.Images.Count == 1);
            Assert.AreEqual("3", fake.Title);
            icon.Title = "";
            Assert.IsNull(fake.Title, "empty is none");
            icon.Title = "4";
            Assert.AreEqual("4", fake.Title);

            p.Windows[0].Events.OnCloseRequested();
            icon.Icon = null;
            Assert.IsTrue(icon.IsShown, "the title alone is shown where the system shows it");
            Assert.IsFalse(p.QuitRequested);
            icon.Icon = Picture(16, 16, new Color(0, 0, 1, 1));
            Assert.AreEqual("4", fake.Title, "a shown title stays while a new image loads");
            Assert.IsTrue(icon.IsShown);
            WaitFor(p, () => fake.Images.Count == 3);
            icon.Icon = null;
            icon.Title = null;
            Assert.IsTrue(p.QuitRequested, "neither image nor title: nothing keeps the application running");
        };
        App.Run(app, platform);

        using var second = new TrayPlatform();
        app = new TrayApp(() => icon = new TrayIcon { Icon = Picture(16, 16, new Color(1, 0, 0, 1)), Title = "3", KeepsApplicationRunning = true });
        second.Inner.Script = p =>
        {
            FakeTrayIcon fake = second.Icons[0];
            WaitFor(p, () => fake.Images.Count == 1);
            p.Windows[0].Events.OnCloseRequested();
            Assert.IsFalse(p.QuitRequested);
            icon!.Icon = null;
            Assert.AreEqual("3", fake.Title, "the platform keeps the title");
            Assert.IsFalse(icon.IsShown, "a system that shows no title alone shows nothing");
            Assert.IsTrue(p.QuitRequested);
        };
        App.Run(app, second);
    }

    [TestMethod]
    public void AsyncIconLoadingDropsStaleGenerationsAndPreservesImageOnFailure()
    {
        using var gate = new ManualResetEventSlim();
        using var platform = new TrayPlatform();
        var decoder = (FakeImageDecoder)platform.Inner.ImageDecoder!;
        var app = new TrayApp(() => { });

        platform.Inner.Script = p =>
        {
            TrayIcon icon = new() { KeepsApplicationRunning = true };

            // Only the gated load is outstanding. Its UI continuation runs even for a stale or failed load.
            void FinishLoad()
            {
                p.DrainPosted();
                gate.Set();
                Assert.IsTrue(p.WaitForPost(Timeout), "The image load did not post its continuation.");
                p.DrainPosted();
                gate.Reset();
            }

            // The replacement finishes before the original.
            decoder.Gate = gate;
            icon.Icon = Picture(32, 32, new Color(1, 0, 0, 1));
            Assert.IsTrue(decoder.Waiting.Wait(Timeout));

            decoder.Gate = null;
            icon.Icon = Picture(8, 8, new Color(0, 1, 0, 1));
            WaitFor(p, () => platform.Icons[0].Images.Count == 1);
            Assert.AreEqual(8, platform.Icons[0].Images[0].Image!.Width);

            FinishLoad();
            Assert.HasCount(1, platform.Icons[0].Images, "The original image must not replace its successor.");

            // Invalid data fails in the header reader, before the decoder's gate.
            icon.Icon = ImageSource.FromStream(() =>
            {
                gate.Wait();
                return new MemoryStream([1, 2, 3]);
            }, "invalid");
            FinishLoad();
            Assert.HasCount(1, platform.Icons[0].Images);
            Assert.IsTrue(icon.IsShown);

            // Clearing the icon while it loads keeps it hidden.
            decoder.Gate = gate;
            icon.Icon = Picture(16, 16, new Color(0, 0, 1, 1));
            Assert.IsTrue(decoder.Waiting.Wait(Timeout));
            icon.Icon = null;
            Assert.HasCount(2, platform.Icons[0].Images);
            Assert.IsNull(platform.Icons[0].Images[1].Image);
            Assert.IsFalse(icon.IsShown);
            FinishLoad();
            Assert.HasCount(2, platform.Icons[0].Images, "A late image must not restore a cleared icon.");

            // Disposal also discards the pending image.
            icon.Icon = Picture(12, 12, new Color(1, 1, 0, 1));
            Assert.IsTrue(decoder.Waiting.Wait(Timeout));
            icon.Dispose();
            FinishLoad();
            Assert.HasCount(2, platform.Icons[0].Images);

            p.Windows[0].Events.OnCloseRequested();
        };

        App.Run(app, platform);
    }

    /// <summary>Runs what is posted (the decoded image's continuation) until the condition holds.</summary>
    private static void WaitFor(TestPlatform platform, Func<bool> condition)
    {
        long deadline = Environment.TickCount64 + (long)Timeout.TotalMilliseconds;
        while (!condition())
        {
            if (Environment.TickCount64 > deadline)
                throw new TimeoutException("The condition did not hold in time.");
            platform.WaitForPost(TimeSpan.FromMilliseconds(50));
            platform.DrainPosted();
        }
    }

    // ---- Fakes ----

    /// <summary>A test platform with a tray, whose icons record what they are given.</summary>
    private sealed class TrayPlatform : IPlatform, IPlatformTrayIcons, IDisposable
    {
        public TestPlatform Inner { get; } = new() { ImageDecoder = new FakeImageDecoder() };

        public List<FakeTrayIcon> Icons { get; } = [];

        public PixelSize IconPixels { get; set; } = new(16, 16);

        public float IconScale { get; set; } = 1;

        public bool ShowsIcons { get; set; } = true;

        public bool ShowsTrayIcons => ShowsIcons;

        public bool ShowsTitleAlone { get; set; }

        public bool ShowsTitleWithoutImage => ShowsTitleAlone;

        public ITextSystem TextSystem => Inner.TextSystem;

        public IClipboard? Clipboard => Inner.Clipboard;

        public KeyModifiers PrimaryModifier => Inner.PrimaryModifier;

        public SystemAppearance Appearance => Inner.Appearance;

        public IImageDecoder? ImageDecoder => Inner.ImageDecoder;

        public PixelSize TrayIconPixelSize => IconPixels;

        public float TrayIconScale => IconScale;

        public IPlatformWindow CreateWindow(in WindowOptions options, IWindowEvents events) => Inner.CreateWindow(options, events);

        public void Run(Action onReady) => Inner.Run(onReady);

        public void Quit() => Inner.Quit();

        public void Post(Action action) => Inner.Post(action);

        public void ObserveAppearance(Action? changed) => Inner.ObserveAppearance(changed);

        public IPlatformTrayIcon CreateTrayIcon(ITrayIconEvents events)
        {
            var icon = new FakeTrayIcon(events);
            Icons.Add(icon);
            return icon;
        }

        public void Dispose() => Inner.Dispose();
    }

    private sealed class FakeTrayIcon(ITrayIconEvents events) : IPlatformTrayIcon
    {
        public ITrayIconEvents Events => events;

        public List<(DecodedImage? Image, Size Size)> Images { get; } = [];

        public string? ToolTip { get; private set; }

        public string? Title { get; private set; }

        public MenuEntry[]? Menu { get; private set; }

        public bool IsTemplate { get; private set; }

        public LayoutDirection Direction { get; private set; }

        public void SetMenuDirection(LayoutDirection direction) => Direction = direction;

        public bool IsDisposed { get; private set; }

        public bool IsShown { get; set; } = true;

        public bool Activates { get; private set; }

        public void SetActivates(bool activates) => Activates = activates;

        public void SetImage(DecodedImage? image, Size size) => Images.Add((image, size));

        public void SetToolTip(string? text) => ToolTip = text;

        public void SetTitle(string? text) => Title = text;

        public void SetMenu(MenuEntry[]? items) => Menu = items;

        public void SetTemplate(bool template) => IsTemplate = template;

        public void Dispose() => IsDisposed = true;
    }
}
