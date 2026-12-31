using Fuju.Graphics;
using Fuju.Imaging;
using Fuju.Platform;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Typography;
using static Fuju.UI;

namespace Fuju.Tests.Desktop;

/// <summary>
/// <see cref="SystemNotification"/> through the optional platform interface: on a platform without notifications
/// (nothing happens, and nothing fails), on one whose system cannot serve the process, and on a fake that has them (the
/// request handed over, an activation running in the scope of the code that showed the notification, and withdrawal).
/// </summary>
[TestClass]
public sealed class SystemNotificationTests
{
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
    private sealed class NotifyingApp(Action started) : App
    {
        protected override Window MainWindow() => new("Main", () => Text("Main"));

        protected override void OnStarted() => started();
    }

    [TestMethod]
    public void AnActivationRunsTheActionInTheScopeOfTheCodeThatShowedTheNotification()
    {
        using var platform = new NotifyingPlatform();
        var m = new Model();
        SystemNotification? withdrawn = null;
        var app = new NotifyingApp(() =>
        {
            _ = SystemNotification.Show("Title", activated: () => m.Record("activated"));
            withdrawn = SystemNotification.Show("Other", activated: () => m.Record("withdrawn"));
            _ = SystemNotification.Show("None");
        });
        platform.Inner.Script = p =>
        {
            var main = (WindowHost)p.Windows[0].Events;
            platform.Shown[0].Events.OnActivated();
            CollectionAssert.AreEqual(new[] { "activated" }, m.Ran);
            Assert.AreSame(main, m.RanIn, "shown in OnStarted: the main window's scope");

            platform.Shown[2].Events.OnActivated();
            Assert.HasCount(1, m.Ran, "a notification without an action runs nothing");

            withdrawn!.Withdraw();
            platform.Shown[1].Events.OnActivated();
            Assert.HasCount(1, m.Ran, "nothing runs once the notification is withdrawn");

            p.Windows[0].Events.OnCloseRequested();
        };
        App.Run(app, platform);

        // Reported after the scope has gone: the action runs outside every window's code.
        using var second = new NotifyingPlatform();
        Scope? scope = null;
        var later = new NotifyingApp(() => { });
        second.Inner.Script = p =>
        {
            scope = new Scope();
            Scope.Activation activation = scope.Enter();
            try
            {
                _ = SystemNotification.Show("Title", activated: () => m.Record("later"));
            }
            finally
            {
                Scope.Exit(activation);
            }

            scope.Dispose();
            second.Shown[0].Events.OnActivated();
            Assert.AreEqual("later", m.Ran[^1]);
            Assert.IsTrue(m.RanOutsideScopes, "once the scope has gone, outside every window's code");
            p.Windows[0].Events.OnCloseRequested();
        };
        App.Run(later, second);
    }

    [TestMethod]
    public void ANotificationThatIsNotShownSaysSoOnceWithTheReason()
    {
        // No notifications at all: reported before Show returns.
        var plain = new TestPlatform();
        var reasons = new List<string>();
        var app = new NotifyingApp(() => SystemNotification.Show("Title", notShown: reasons.Add));
        plain.Script = p => p.Windows[0].Events.OnCloseRequested();
        App.Run(app, plain);
        Assert.HasCount(1, reasons);
        StringAssert.Contains(reasons[0], "IsSupported");

        // The system cannot serve the process.
        using (var declining = new NotifyingPlatform { Available = false })
        {
            reasons.Clear();
            declining.Inner.Script = p => p.Windows[0].Events.OnCloseRequested();
            App.Run(new NotifyingApp(() => SystemNotification.Show("Title", notShown: reasons.Add)), declining);
            Assert.HasCount(1, reasons, "once, though the platform returned nothing");
        }

        // The system refuses later, in the scope of the code that showed it, once; not after Withdraw.
        using var platform = new NotifyingPlatform();
        var m = new Model();
        SystemNotification? withdrawn = null;
        var later = new NotifyingApp(() =>
        {
            SystemNotification.Show("Title", notShown: reason => m.Record("not shown: " + reason));
            withdrawn = SystemNotification.Show("Other", notShown: reason => m.Record("withdrawn"));
            SystemNotification.Show("No callback");
        });
        platform.Inner.Script = p =>
        {
            var main = (WindowHost)p.Windows[0].Events;
            platform.Shown[0].Events.OnNotShown("Not allowed");
            platform.Shown[0].Events.OnNotShown("Again");
            CollectionAssert.AreEqual(new[] { "not shown: Not allowed" }, m.Ran);
            Assert.AreSame(main, m.RanIn);

            withdrawn!.Withdraw();
            platform.Shown[1].Events.OnNotShown("Not allowed");
            platform.Shown[2].Events.OnNotShown("Not allowed");
            Assert.HasCount(1, m.Ran);
            p.Windows[0].Events.OnCloseRequested();
        };
        App.Run(later, platform);
    }

    private static void WaitFor(TestPlatform p, Func<bool> condition)
    {
        long end = Environment.TickCount64 + 30_000;
        while (!condition())
        {
            Assert.IsTrue(Environment.TickCount64 < end, "timed out");
            p.WaitForPost(TimeSpan.FromMilliseconds(50));
            p.DrainPosted();
        }
    }

    [TestMethod]
    public void APictureIsLoadedOffTheUiThreadAndAButtonRunsItsActionInTheScopeThatShowedIt()
    {
        using var platform = new NotifyingPlatform { Images = true, MostButtons = 2 };
        platform.Inner.ImageDecoder = new FakeImageDecoder();
        var m = new Model();
        SystemNotification? withdrawn = null;
        // The pictures, the unreadable one too, are read only once the script has seen that nothing is shown.
        using var looked = new ManualResetEventSlim();
        ImageSource Held(byte[] data, string key) => ImageSource.FromStream(() =>
        {
            looked.Wait(TimeSpan.FromSeconds(30));
            return new MemoryStream(data);
        }, key);
        ImageSource picture = Held(FakeImageDecoder.Encode(80, 40, Color.Rgb(1, 2, 3)), "picture");
        NotificationButton[] buttons =
        [
            new("Open", () => m.Record("open")) { OpensApplication = true },
            new("Archive", () => m.Record("archive")),
            new("Mute", () => m.Record("mute")),
        ];
        var app = new NotifyingApp(() =>
        {
            Assert.IsTrue(SystemNotification.SupportsImages);
            Assert.AreEqual(2, SystemNotification.MaximumButtons);
            SystemNotification.Show(new NotificationContent("Title")
            {
                Body = "Body",
                Image = picture,
                ImageDescription = "A picture",
                Buttons = buttons,
                Activated = () => m.Record("activated"),
            });
            withdrawn = SystemNotification.Show(new NotificationContent("Withdrawn") { Image = picture });
            withdrawn.Withdraw();
            SystemNotification.Show(new NotificationContent("Broken") { Image = Held([1, 2, 3], "broken") });
        });
        platform.Inner.Script = p =>
        {
            var main = (WindowHost)p.Windows[0].Events;
            Assert.IsEmpty(platform.Shown, "nothing is shown before the picture has loaded");
            looked.Set();
            WaitFor(p, () => platform.Shown.Count == 2 && Array.Exists(platform.Pictures, picture => picture.Disposed));

            FakeNotification shown = platform.Shown.Single(n => n.Request.Title == "Title");
            Assert.AreEqual("Body", shown.Request.Body);
            Assert.AreEqual("A picture", shown.Request.ImageDescription);
            var image = (FakePicture)shown.Request.Image!;
            Assert.AreEqual(new PixelSize(20, 10), image.Size, "fitted into what the system shows");
            Assert.IsFalse(image.Disposed);
            Assert.IsTrue(Array.TrueForAll(platform.Pictures, picture => picture.Thread != Environment.CurrentManagedThreadId), "off the UI thread");
            Assert.HasCount(2, shown.Request.Buttons, "no more buttons than the system shows");
            Assert.IsTrue(shown.Request.Buttons[0].OpensApplication);

            FakeNotification broken = platform.Shown.Single(n => n.Request.Title == "Broken");
            Assert.IsNull(broken.Request.Image, "shown without a picture that cannot be read");

            shown.Events.OnButtonInvoked(1);
            CollectionAssert.AreEqual(new[] { "archive" }, m.Ran);
            Assert.AreSame(main, m.RanIn);
            shown.Events.OnButtonInvoked(7);
            Assert.HasCount(1, m.Ran, "a button there is not");
            p.Windows[0].Events.OnCloseRequested();
        };
        App.Run(app, platform);
    }

    [TestMethod]
    public void WhereTheSystemHasNoPicturesOrButtonsTheNotificationIsShownWithoutThem()
    {
        using var platform = new NotifyingPlatform();
        var reasons = new List<string>();
        var app = new NotifyingApp(() =>
        {
            Assert.IsFalse(SystemNotification.SupportsImages);
            Assert.AreEqual(0, SystemNotification.MaximumButtons);
            SystemNotification.Show(new NotificationContent("Title")
            {
                Image = ImageSource.FromBytes(FakeImageDecoder.Encode(8, 8, Color.Rgb(1, 2, 3))),
                Buttons = [new NotificationButton("Open")],
                NotShown = reasons.Add,
            });
        });
        platform.Inner.Script = p =>
        {
            Assert.HasCount(1, platform.Shown, "shown at once, since there is nothing to load");
            Assert.IsNull(platform.Shown[0].Request.Image);
            Assert.IsEmpty(platform.Shown[0].Request.Buttons);
            Assert.IsEmpty(platform.Pictures);
            Assert.IsEmpty(reasons, "leaving them out is no refusal");
            p.Windows[0].Events.OnCloseRequested();
        };
        App.Run(app, platform);
        Assert.IsFalse(SystemNotification.SupportsImages, "no application runs");
        Assert.AreEqual(0, SystemNotification.MaximumButtons);
    }

    // ---- Fakes ----

    /// <summary>A test platform with notifications, which records what it is asked to show.</summary>
    private sealed class NotifyingPlatform : IPlatform, IPlatformNotifications, IDisposable
    {
        public TestPlatform Inner { get; } = new();

        public bool Available { get; set; } = true;

        public List<FakeNotification> Shown { get; } = [];

        public ITextSystem TextSystem => Inner.TextSystem;

        public IClipboard? Clipboard => Inner.Clipboard;

        public KeyModifiers PrimaryModifier => Inner.PrimaryModifier;

        public SystemAppearance Appearance => Inner.Appearance;

        public IImageDecoder? ImageDecoder => Inner.ImageDecoder;

        public bool CanShowNotifications => Available;

        public IPlatformWindow CreateWindow(in WindowOptions options, IWindowEvents events) => Inner.CreateWindow(options, events);

        public void Run(Action onReady) => Inner.Run(onReady);

        public void Quit() => Inner.Quit();

        public void Post(Action action) => Inner.Post(action);

        public void ObserveAppearance(Action? changed) => Inner.ObserveAppearance(changed);

        public bool Images { get; init; }

        public int MostButtons { get; init; }

        private readonly List<FakePicture> _pictures = [];

        /// <summary>The pictures prepared so far, on whichever thread.</summary>
        public FakePicture[] Pictures
        {
            get
            {
                lock (_pictures)
                    return [.. _pictures];
            }
        }

        public bool ShowsNotificationImages => Images;

        public int MaximumNotificationButtons => MostButtons;

        public PixelSize NotificationImagePixelSize => new(20, 20);

        public object? PrepareNotificationImage(DecodedImage image)
        {
            var picture = new FakePicture(new PixelSize(image.Width, image.Height), Environment.CurrentManagedThreadId);
            lock (_pictures)
                _pictures.Add(picture);
            return picture;
        }

        public IPlatformNotification? ShowNotification(string title, string? body, INotificationEvents events) =>
            ShowNotification(new NotificationRequest(title) { Body = body }, events);

        public IPlatformNotification? ShowNotification(NotificationRequest request, INotificationEvents events)
        {
            if (!Available)
                return null;
            var notification = new FakeNotification(request, events);
            Shown.Add(notification);
            return notification;
        }

        public void Dispose() => Inner.Dispose();
    }

    private sealed class FakePicture(PixelSize size, int thread) : IDisposable
    {
        public PixelSize Size => size;

        public int Thread => thread;

        public bool Disposed { get; private set; }

        public void Dispose() => Disposed = true;
    }

    private sealed class FakeNotification(NotificationRequest request, INotificationEvents events) : IPlatformNotification
    {
        public NotificationRequest Request => request;

        public INotificationEvents Events => events;

        public void Withdraw() { }
    }
}
