using System.Runtime.InteropServices;
using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;
using Fuju.Apple.Tests.Support;
using Fuju.Imaging;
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

    [LibraryImport(Libraries.ObjC)]
    private static partial void* class_getMethodImplementation(nint cls, nint selector);

    private sealed class Events : INotificationEvents
    {
        public int Activations;
        public int Button = -1;

        public void OnActivated() => Activations++;

        public void OnButtonInvoked(int index) => Button = index;

        public void OnNotShown(string reason)
        {
        }
    }

    private static void OnMain(Action action) => MainThread.Invoke(() =>
    {
        using (ObjC.AutoreleasePool())
            action();
    }, TestTimeout);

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
                MacNotifications.Notification shown = MacNotifications.Track(new NotificationRequest("Title"), events);
                MacNotifications.Notification dismissed = MacNotifications.Track(new NotificationRequest("Other"), other);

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
                Assert.AreEqual((nint)0b11010, completions.Last, "banner, list and sound in front");
            }
            finally
            {
                Blocks.Release(block);
                ObjC.Release(handler);
            }
        });
    }

    [TestMethod]
    public void AButtonOfTheNotificationRunsItsActionOnceInPlaceOfTheActivation()
    {
        var events = new Events();
        OnMain(() =>
        {
            MacNotifications.Notification shown = MacNotifications.Track(new NotificationRequest("Title"), events);
            MacNotifications.OnResponse(shown.Identifier, "button.0");
            MacNotifications.OnResponse(shown.Identifier, MacNotifications.ButtonPrefix + "x");
            Assert.AreEqual(-1, events.Button, "actions that are not a button's");
            MacNotifications.OnResponse(shown.Identifier, MacNotifications.ButtonPrefix + "1");
            Assert.AreEqual(1, events.Button);
            MacNotifications.OnResponse(shown.Identifier, MacNotifications.ButtonPrefix + "0");
            MacNotifications.OnResponse(shown.Identifier, MacNotifications.DefaultActionIdentifier);
            Assert.AreEqual(1, events.Button, "answered once");
            Assert.AreEqual(0, events.Activations);
        });
    }

    [TestMethod]
    public void ThePictureIsAttachedAndTheButtonsAreTheActionsOfACategory()
    {
        string folder = Path.Combine(Path.GetTempPath(), "notification-test-" + Environment.ProcessId);
        try
        {
            using var file = NotificationImageFile.Write(folder, new DecodedImage(2, 1, 2, 1, [new ImageFrame([255, 0, 0, 255, 0, 0, 255, 255], 0)]));
            OnMain(() =>
            {
                nint content = MacNotifications.CreateContent("Title", "Body", file.Path);
                nint attachments = Msg.Id(content, ObjC.Sel("attachments"u8));
                Assert.AreEqual((nint)1, Msg.Id(attachments, ObjC.Sel("count"u8)), "the framework takes the PNG");
                ObjC.Release(content);

                nint category = MacNotifications.CreateCategory("test", [new NotificationButton("Open") { OpensApplication = true }, new NotificationButton("Mute")]);
                nint actions = Msg.Id(category, ObjC.Sel("actions"u8));
                Assert.AreEqual((nint)2, Msg.Id(actions, ObjC.Sel("count"u8)));
                nint open = Msg.Id(actions, ObjC.Sel("objectAtIndex:"u8), 0), mute = Msg.Id(actions, ObjC.Sel("objectAtIndex:"u8), 1);
                Assert.AreEqual("Open", Foundation.ToManaged(Msg.Id(open, ObjC.Sel("title"u8))));
                Assert.AreEqual(MacNotifications.ButtonPrefix + "1", Foundation.ToManaged(Msg.Id(mute, MacNotifications.Sel.Identifier)));
                Assert.AreEqual((nint)4, Msg.Id(open, ObjC.Sel("options"u8)), "brings the application to the front");
                Assert.AreEqual((nint)0, Msg.Id(mute, ObjC.Sel("options"u8)));
            });
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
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
