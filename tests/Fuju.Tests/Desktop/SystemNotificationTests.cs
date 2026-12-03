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
            if (!Available)
                return null;
            var notification = new FakeNotification(events);
            Shown.Add(notification);
            return notification;
        }

        public void Dispose() => Inner.Dispose();
    }

    private sealed class FakeNotification(INotificationEvents events) : IPlatformNotification
    {
        public INotificationEvents Events => events;

        public void Withdraw() { }
    }
}
