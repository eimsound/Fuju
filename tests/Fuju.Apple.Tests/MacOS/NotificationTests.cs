using System.Runtime.InteropServices;
using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;
using Fuju.Apple.Tests.Support;
using Fuju.Platform;

namespace Fuju.Apple.Tests.MacOS;

/// <summary>
/// System notifications on macOS (<see cref="MacNotifications"/>), without the notification centre: the test host is
/// not an application bundle, so the decision is that it cannot be served and nothing reaches the centre (no
/// permission dialog, no notification). The content built for the framework is read back, and the delegate is handed
/// a response and a presentation directly.
/// </summary>
[TestClass]
public sealed unsafe partial class NotificationTests
{
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(30);

    private static class Sel
    {
        internal static readonly nint Title = ObjC.Sel("title"u8);
        internal static readonly nint Body = ObjC.Sel("body"u8);
        internal static readonly nint Sound = ObjC.Sel("sound"u8);
    }

    [LibraryImport(Libraries.ObjC)]
    private static partial void* class_getMethodImplementation(nint cls, nint selector);

    private sealed class Events : INotificationEvents
    {
        public int Activations;
        public List<string> NotShown { get; } = [];

        public void OnActivated() => Activations++;

        public void OnNotShown(string reason) => NotShown.Add(reason);
    }

    private static void OnMain(Action action) => MainThread.Invoke(() =>
    {
        using (ObjC.AutoreleasePool())
            action();
    }, TestTimeout);

    [TestMethod]
    public void OnlyAnApplicationBundleWithAnIdentifierIsServed()
    {
        Assert.IsTrue(MacNotifications.CanServe("dev.fuju.gallery", "/Applications/Fuju Gallery.app"));
        Assert.IsTrue(MacNotifications.CanServe("dev.fuju.gallery", "/Users/u/out/Fuju Gallery.APP/"));
        Assert.IsFalse(MacNotifications.CanServe(null, "/Applications/Fuju Gallery.app"), "a bundle without an identifier");
        Assert.IsFalse(MacNotifications.CanServe("", "/Applications/Fuju Gallery.app"));
        Assert.IsFalse(MacNotifications.CanServe("com.example.tool", "/usr/local/bin"), "an executable embedding an Info.plist is no bundle");
        Assert.IsFalse(MacNotifications.CanServe(null, "/usr/local/share/dotnet"), "dotnet run: the host's directory");
        Assert.IsFalse(MacNotifications.CanServe("x", null));
    }

    [TestMethod]
    public void ARefusedPermissionReportsEachWaitingNotificationAsNotShownOnce()
    {
        Assert.AreEqual("Notifications are not allowed for this application", MacNotifications.RefusalReason("Notifications are not allowed for this application"), "the system's words");
        Assert.AreEqual(MacNotifications.DeniedReason, MacNotifications.RefusalReason(null), "the user said no");
        Assert.AreEqual(MacNotifications.DeniedReason, MacNotifications.RefusalReason(" "));

        OnMain(() =>
        {
            var refused = new Events();
            var withdrawn = new Events();
            MacNotifications.Notification first = MacNotifications.Track("Title", null, refused);
            MacNotifications.Notification second = MacNotifications.Track("Other", null, withdrawn);
            MacNotifications.Wait(first);
            MacNotifications.Wait(second);
            second.Withdraw();
            int before = MacNotifications.ShownCount;

            MacNotifications.DropWaiting("Notifications are not allowed for this application");
            CollectionAssert.AreEqual(new[] { "Notifications are not allowed for this application" }, refused.NotShown);
            Assert.IsEmpty(withdrawn.NotShown, "not after Withdraw");
            Assert.AreEqual(before - 1, MacNotifications.ShownCount, "the refused one is forgotten");

            first.Refuse("Again");
            first.Activate();
            Assert.HasCount(1, refused.NotShown, "once");
            Assert.AreEqual(0, refused.Activations);
        });
    }

    [TestMethod]
    public void TheTestHostIsNoBundleSoNothingIsShownAndNothingFails()
    {
        using var platform = new ApplePlatform();
        var events = new Events();
        OnMain(() =>
        {
            var notifications = (IPlatformNotifications)platform;
            Assert.IsFalse(notifications.CanShowNotifications);
            Assert.IsNull(notifications.ShowNotification("Title", "Body", events));
            Assert.AreEqual(0, MacNotifications.ShownCount);
        });
    }

    [TestMethod]
    public void TheContentHasTheTitleTheBodyAndTheDefaultSound()
    {
        OnMain(() =>
        {
            nint content = MacNotifications.CreateContent("Export finished", "report.pdf is ready.");
            try
            {
                Assert.AreEqual("Export finished", Foundation.ToManaged(Msg.Id(content, Sel.Title)));
                Assert.AreEqual("report.pdf is ready.", Foundation.ToManaged(Msg.Id(content, Sel.Body)));
                Assert.AreNotEqual(0, Msg.Id(content, Sel.Sound));
            }
            finally
            {
                ObjC.Release(content);
            }

            content = MacNotifications.CreateContent("Title only", null);
            try
            {
                Assert.AreEqual("", Foundation.ToManaged(Msg.Id(content, Sel.Body)) ?? "", "no body");
            }
            finally
            {
                ObjC.Release(content);
            }
        });
    }

    [TestMethod]
    public void TheDelegateRunsTheActivationOfAClickOnceAndShowsNotificationsInFront()
    {
        var events = new Events();
        var other = new Events();
        OnMain(() =>
        {
            nint cls = MacNotifications.DelegateClass;
            nint handler = Msg.Id(Msg.Id(cls, Foundation.Sel.Alloc), Foundation.Sel.Init);
            var didReceive = (delegate* unmanaged<nint, nint, nint, nint, nint, void>)class_getMethodImplementation(cls, MacNotifications.Sel.DidReceive);
            var willPresent = (delegate* unmanaged<nint, nint, nint, nint, nint, void>)class_getMethodImplementation(cls, MacNotifications.Sel.WillPresent);
            var completions = new Completions();
            void* block = Blocks.WithInteger(completions, &Completions.Record);
            try
            {
                MacNotifications.Notification shown = MacNotifications.Track("Title", null, events);
                MacNotifications.Notification dismissed = MacNotifications.Track("Other", null, other);

                nint response = FakeResponse.Create(dismissed.Identifier, "com.apple.UNNotificationDismissActionIdentifier");
                didReceive(handler, MacNotifications.Sel.DidReceive, 0, response, (nint)block);
                Assert.AreEqual(0, other.Activations, "dismissing is no activation");
                Assert.AreEqual(1, completions.Calls, "the completion handler is called");

                response = FakeResponse.Create("fuju.1.999", MacNotifications.DefaultActionIdentifier);
                didReceive(handler, MacNotifications.Sel.DidReceive, 0, response, (nint)block);
                Assert.AreEqual(0, events.Activations, "a notification of another run");

                response = FakeResponse.Create(shown.Identifier, MacNotifications.DefaultActionIdentifier);
                didReceive(handler, MacNotifications.Sel.DidReceive, 0, response, (nint)block);
                Assert.AreEqual(1, events.Activations, "a click activates");
                didReceive(handler, MacNotifications.Sel.DidReceive, 0, response, (nint)block);
                Assert.AreEqual(1, events.Activations, "once");
                Assert.AreEqual(4, completions.Calls);

                dismissed.Withdraw();
                response = FakeResponse.Create(dismissed.Identifier, MacNotifications.DefaultActionIdentifier);
                didReceive(handler, MacNotifications.Sel.DidReceive, 0, response, (nint)block);
                Assert.AreEqual(0, other.Activations, "nothing once withdrawn");

                willPresent(handler, MacNotifications.Sel.WillPresent, 0, 0, (nint)block);
                Assert.AreEqual(6, completions.Calls);
                Assert.AreEqual((nint)MacNotifications.PresentationOptions, completions.Last, "banner, list and sound in front");
                Assert.AreEqual((nint)0b11010, completions.Last);
            }
            finally
            {
                Blocks.Release(block);
                ObjC.Release(handler);
            }
        });
    }

    /// <summary>Hands the notifications' delegate a click on a notification, as the notification centre does; for other tests.</summary>
    internal static void Click(string identifier)
    {
        nint cls = MacNotifications.DelegateClass;
        nint handler = Msg.Id(Msg.Id(cls, Foundation.Sel.Alloc), Foundation.Sel.Init);
        var didReceive = (delegate* unmanaged<nint, nint, nint, nint, nint, void>)class_getMethodImplementation(cls, MacNotifications.Sel.DidReceive);
        var completions = new Completions();
        void* block = Blocks.WithInteger(completions, &Completions.Record);
        try
        {
            didReceive(handler, MacNotifications.Sel.DidReceive, 0, FakeResponse.Create(identifier, MacNotifications.DefaultActionIdentifier), (nint)block);
        }
        finally
        {
            Blocks.Release(block);
            ObjC.Release(handler);
        }
    }

    private sealed class Completions
    {
        public int Calls;
        public nint Last;

        public static void Record(object state, nint argument)
        {
            var self = (Completions)state;
            self.Calls++;
            self.Last = argument;
        }
    }

    /// <summary>
    /// An object that answers as a <c>UNNotificationResponse</c> does for the delegate: its notification's request has
    /// an identifier, and it has an action identifier. The framework's own responses cannot be made outside it.
    /// </summary>
    private static class FakeResponse
    {
        private static nint s_class;
        private static nint s_identifierOffset;
        private static nint s_actionOffset;

        public static nint Create(string identifier, string action)
        {
            if (s_class == 0)
            {
                ObjC.ClassBuilder builder = ObjC.DefineClass(ObjC.Class("NSObject"u8), "FujuTestNotificationResponse"u8);
                builder.AddPointerIvar("fujuIdentifier"u8);
                builder.AddPointerIvar("fujuAction"u8);
                builder.AddMethod(MacNotifications.Sel.Notification, (delegate* unmanaged<nint, nint, nint>)&Self, "@@:"u8);
                builder.AddMethod(MacNotifications.Sel.Request, (delegate* unmanaged<nint, nint, nint>)&Self, "@@:"u8);
                builder.AddMethod(MacNotifications.Sel.Identifier, (delegate* unmanaged<nint, nint, nint>)&Identifier, "@@:"u8);
                builder.AddMethod(MacNotifications.Sel.ActionIdentifier, (delegate* unmanaged<nint, nint, nint>)&Action, "@@:"u8);
                s_class = builder.Register();
                s_identifierOffset = ObjC.IvarOffset(s_class, "fujuIdentifier"u8);
                s_actionOffset = ObjC.IvarOffset(s_class, "fujuAction"u8);
            }

            // Kept for the rest of the test run, with the strings it holds: a handful of small objects.
            nint response = Msg.Id(Msg.Id(s_class, Foundation.Sel.Alloc), Foundation.Sel.Init);
            *(nint*)(response + s_identifierOffset) = Foundation.NewString(identifier);
            *(nint*)(response + s_actionOffset) = Foundation.NewString(action);
            return response;
        }

        [UnmanagedCallersOnly]
        private static nint Self(nint self, nint cmd) => self;

        [UnmanagedCallersOnly]
        private static nint Identifier(nint self, nint cmd) => *(nint*)(self + s_identifierOffset);

        [UnmanagedCallersOnly]
        private static nint Action(nint self, nint cmd) => *(nint*)(self + s_actionOffset);
    }
}
