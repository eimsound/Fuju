using Fuju.Imaging;
using Fuju.Platform;
using Fuju.Testing;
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
    public void WithoutNotificationsTheCallsDoNothingAndReportNoError()
    {
        Assert.IsFalse(SystemNotification.IsSupported, "no application runs");
        Assert.ThrowsExactly<InvalidOperationException>(() => SystemNotification.Show("Title"));

        var platform = new TestPlatform();
        bool? supported = null;
        SystemNotification? shown = null;
        var app = new NotifyingApp(() =>
        {
            supported = SystemNotification.IsSupported;
            shown = SystemNotification.Show("Title", "Body", () => { });
            shown.Withdraw();
        });
        platform.Script = p => p.Windows[0].Events.OnCloseRequested();
        Assert.AreEqual(0, App.Run(app, platform));
        Assert.IsFalse(supported);
        Assert.IsNotNull(shown);
        Assert.IsFalse(shown.IsDelivered);
        Assert.IsTrue(shown.IsWithdrawn);
        Assert.AreEqual("Title", shown.Title);
        Assert.AreEqual("Body", shown.Body);
    }

    [TestMethod]
    public void WhereTheSystemCannotServeTheProcessNothingIsShown()
    {
        using var platform = new NotifyingPlatform { Available = false };
        bool? supported = null;
        SystemNotification? shown = null;
        var app = new NotifyingApp(() =>
        {
            supported = SystemNotification.IsSupported;
            shown = SystemNotification.Show("Title");
        });
        platform.Inner.Script = p => p.Windows[0].Events.OnCloseRequested();
        App.Run(app, platform);
        Assert.IsFalse(supported);
        Assert.IsFalse(shown!.IsDelivered);
        Assert.AreEqual(1, platform.Requests, "the platform was asked and declined");
        Assert.IsEmpty(platform.Shown);
    }

    [TestMethod]
    public void TheRequestReachesThePlatformAndWithdrawalRemovesTheNotification()
    {
        using var platform = new NotifyingPlatform();
        bool? supported = null;
        SystemNotification? first = null, second = null;
        var app = new NotifyingApp(() =>
        {
            supported = SystemNotification.IsSupported;
            first = SystemNotification.Show("Export finished", "report.pdf is ready.");
            second = SystemNotification.Show("Title only", "");
        });
        platform.Inner.Script = p =>
        {
            Assert.HasCount(2, platform.Shown);
            Assert.AreEqual("Export finished", platform.Shown[0].Title);
            Assert.AreEqual("report.pdf is ready.", platform.Shown[0].Body);
            Assert.AreEqual("Title only", platform.Shown[1].Title);
            Assert.IsNull(platform.Shown[1].Body, "an empty text is none");
            Assert.IsTrue(first!.IsDelivered);

            first.Withdraw();
            Assert.AreEqual(1, platform.Shown[0].Withdrawals);
            Assert.IsTrue(first.IsWithdrawn);
            first.Withdraw();
            Assert.AreEqual(1, platform.Shown[0].Withdrawals, "withdrawn once");
            Assert.AreEqual(0, platform.Shown[1].Withdrawals);
            p.Windows[0].Events.OnCloseRequested();
        };
        App.Run(app, platform);
        Assert.IsTrue(supported);
        Assert.AreEqual(0, platform.Shown[1].Withdrawals, "the application's end leaves the system's notifications to the system");
        Assert.IsFalse(second!.IsWithdrawn);
    }

    [TestMethod]
    public void AnActivationRunsTheActionInTheScopeOfTheCodeThatShowedTheNotification()
    {
        using var platform = new NotifyingPlatform();
        var m = new Model();
        SystemNotification? shown = null, withdrawn = null;
        var app = new NotifyingApp(() =>
        {
            shown = SystemNotification.Show("Title", activated: () => m.Record("activated"));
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
                shown = SystemNotification.Show("Title", activated: () => m.Record("later"));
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

    // ---- Fakes ----

    /// <summary>A test platform with notifications, which records what it is asked to show.</summary>
    private sealed class NotifyingPlatform : IPlatform, IPlatformNotifications, IDisposable
    {
        public TestPlatform Inner { get; } = new();

        public bool Available { get; set; } = true;

        public int Requests { get; private set; }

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

        public IPlatformNotification? ShowNotification(string title, string? body, INotificationEvents events)
        {
            Requests++;
            if (!Available)
                return null;
            var notification = new FakeNotification(title, body, events);
            Shown.Add(notification);
            return notification;
        }

        public void Dispose() => Inner.Dispose();
    }

    private sealed class FakeNotification(string title, string? body, INotificationEvents events) : IPlatformNotification
    {
        public string Title => title;

        public string? Body => body;

        public INotificationEvents Events => events;

        public int Withdrawals { get; private set; }

        public void Withdraw() => Withdrawals++;
    }
}
