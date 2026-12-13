using System.Runtime.InteropServices;
using Fuju.Apple.Interop;
using Fuju.Platform;

namespace Fuju.Apple.MacOS;

/// <summary>
/// Notifications in Notification Centre through the UserNotifications framework (<c>UNUserNotificationCenter</c>), for
/// <see cref="IPlatformNotifications"/>. One per process, as the notification centre is.
/// </summary>
/// <remarks>
/// <para>
/// <b>Who can use it.</b> The framework serves application bundles only: it finds the application through its bundle
/// identifier, and <c>+[UNUserNotificationCenter currentNotificationCenter]</c> raises an Objective-C exception, which
/// ends the process, in a program that is not one (an executable started by <c>dotnet run</c>). So nothing of the
/// framework is touched unless the main bundle is an <c>.app</c> with a bundle identifier (<see cref="CanServe"/>),
/// and <see cref="IPlatformNotifications.CanShowNotifications"/> is <see langword="false"/> otherwise.
/// </para>
/// <para>
/// <b>Permission.</b> Each notification first asks for authorisation (alerts and sounds,
/// <c>requestAuthorizationWithOptions:completionHandler:</c>): the first time the system asks the user, afterwards it
/// answers at once with the user's current choice, which the user can change in System Settings at any time.
/// Notifications wait until the answer comes back to the main thread; then they are added
/// if the user allows notifications and dropped if not, as the system drops them for an application the user has
/// not allowed. A dropped notification reports <see cref="INotificationEvents.OnNotShown"/> with the error's
/// description where the answer carries one (the system answers "not allowed" at once for a process it does not let
/// notify, such as an application run from a temporary directory), else <see cref="DeniedReason"/>.
/// </para>
/// <para>
/// <b>The delegate.</b> A <c>FujuNotificationDelegate</c> is the centre's delegate from the first notification on. It
/// lets a notification show as a banner, in the list and with its sound while the application is in front (the
/// system shows none for the frontmost application unless its delegate says so), and it reports a click on a
/// notification (the default action) as <see cref="INotificationEvents.OnActivated"/>. The system activates the
/// application as it does for every click on a notification.
/// </para>
/// <para>
/// <b>Content.</b> A notification is a <c>UNNotificationRequest</c> with no trigger, so it is delivered at once, whose
/// content has the title, the body and the default sound. Its identifier names this process
/// (<c>fuju.&lt;process id&gt;.&lt;n&gt;</c>), so that a notification left in Notification Centre by an earlier run is
/// never taken for one of this run's.
/// </para>
/// </remarks>
internal static unsafe class MacNotifications
{
    internal static class Sel
    {
        internal static readonly nint MainBundle = ObjC.Sel("mainBundle"u8);
        internal static readonly nint BundleIdentifier = ObjC.Sel("bundleIdentifier"u8);
        internal static readonly nint BundlePath = ObjC.Sel("bundlePath"u8);
        internal static readonly nint CurrentNotificationCenter = ObjC.Sel("currentNotificationCenter"u8);
        internal static readonly nint SetDelegate = ObjC.Sel("setDelegate:"u8);
        internal static readonly nint RequestAuthorization = ObjC.Sel("requestAuthorizationWithOptions:completionHandler:"u8);
        internal static readonly nint AddRequest = ObjC.Sel("addNotificationRequest:withCompletionHandler:"u8);
        internal static readonly nint RemoveDelivered = ObjC.Sel("removeDeliveredNotificationsWithIdentifiers:"u8);
        internal static readonly nint RemovePending = ObjC.Sel("removePendingNotificationRequestsWithIdentifiers:"u8);
        internal static readonly nint SetTitle = ObjC.Sel("setTitle:"u8);
        internal static readonly nint SetBody = ObjC.Sel("setBody:"u8);
        internal static readonly nint SetSound = ObjC.Sel("setSound:"u8);
        internal static readonly nint DefaultSound = ObjC.Sel("defaultSound"u8);
        internal static readonly nint RequestWithIdentifier = ObjC.Sel("requestWithIdentifier:content:trigger:"u8);
        internal static readonly nint ArrayWithObject = ObjC.Sel("arrayWithObject:"u8);
        internal static readonly nint ActionIdentifier = ObjC.Sel("actionIdentifier"u8);
        internal static readonly nint Notification = ObjC.Sel("notification"u8);
        internal static readonly nint Request = ObjC.Sel("request"u8);
        internal static readonly nint Identifier = ObjC.Sel("identifier"u8);
        internal static readonly nint WillPresent = ObjC.Sel("userNotificationCenter:willPresentNotification:withCompletionHandler:"u8);
        internal static readonly nint DidReceive = ObjC.Sel("userNotificationCenter:didReceiveNotificationResponse:withCompletionHandler:"u8);
    }

    /// <summary><c>UNAuthorizationOptionSound | UNAuthorizationOptionAlert</c>.</summary>
    internal const long AuthorizationOptions = (1 << 1) | (1 << 2);

    /// <summary><c>UNNotificationPresentationOptionSound | UNNotificationPresentationOptionList | UNNotificationPresentationOptionBanner</c>.</summary>
    internal const nuint PresentationOptions = (1 << 1) | (1 << 3) | (1 << 4);

    /// <summary>The value of <c>UNNotificationDefaultActionIdentifier</c>: the user clicked the notification.</summary>
    internal const string DefaultActionIdentifier = "com.apple.UNNotificationDefaultActionIdentifier";

    private static int s_canServe = -1; // -1 not decided, 0 no, 1 yes.
    private static nint s_center;
    private static nint s_delegate;
    private static nint s_delegateClass;
    private static int s_next;
    private static bool s_asking;
    private static readonly Dictionary<string, Notification> s_shown = new(StringComparer.Ordinal);
    private static readonly List<Notification> s_waiting = [];

    /// <summary>Whether the process runs from an application bundle, which the framework can serve; decided once.</summary>
    internal static bool IsAvailable
    {
        get
        {
            if (s_canServe < 0)
            {
                using (ObjC.AutoreleasePool())
                {
                    nint bundle = Msg.Id(ObjC.Class("NSBundle"u8), Sel.MainBundle);
                    s_canServe = bundle != 0 && CanServe(Foundation.ToManaged(Msg.Id(bundle, Sel.BundleIdentifier)),
                        Foundation.ToManaged(Msg.Id(bundle, Sel.BundlePath))) ? 1 : 0;
                }
            }

            return s_canServe == 1;
        }
    }

    /// <summary>
    /// Whether a process whose main bundle has <paramref name="bundleIdentifier"/> and lies at
    /// <paramref name="bundlePath"/> can use the notification centre: an application bundle (<c>.app</c>) with an
    /// identifier. A plain executable's main bundle is its directory, without an identifier unless its executable
    /// embeds an <c>Info.plist</c>, and never an application bundle.
    /// </summary>
    internal static bool CanServe(string? bundleIdentifier, string? bundlePath) =>
        !string.IsNullOrEmpty(bundleIdentifier) && MacApplication.IsApplicationBundle(bundlePath);

    /// <summary>The notifications shown and not yet withdrawn or activated, by identifier; for tests.</summary>
    internal static int ShownCount => s_shown.Count;

    /// <summary>The delegate's class, <c>FujuNotificationDelegate</c>; for the signature tests.</summary>
    internal static nint DelegateClass
    {
        get
        {
            EnsureDelegateClass();
            return s_delegateClass;
        }
    }

    /// <summary>Shows a notification, once the user has allowed them; null where the process cannot be served.</summary>
    internal static IPlatformNotification? Show(string title, string? body, INotificationEvents events)
    {
        if (!IsAvailable)
            return null;
        var notification = Track(title, body, events);
        s_waiting.Add(notification);
        if (!s_asking)
            Ask();
        return notification;
    }

    /// <summary>A notification known by its identifier, not yet given to the framework; for <see cref="Show"/> and tests.</summary>
    internal static Notification Track(string title, string? body, INotificationEvents events)
    {
        string identifier = "fuju." + Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture) + "."
            + (++s_next).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var notification = new Notification(identifier, title, body, events);
        s_shown[identifier] = notification;
        return notification;
    }

    /// <summary>
    /// A <c>UNMutableNotificationContent</c> with the title, the body and the default sound, with a +1 reference. Needs
    /// no bundle and no permission.
    /// </summary>
    internal static nint CreateContent(string title, string? body)
    {
        LibSystem.LoadFramework(Libraries.UserNotifications);
        nint content = Msg.Id(Msg.Id(ObjC.Class("UNMutableNotificationContent"u8), Foundation.Sel.Alloc), Foundation.Sel.Init);
        SetString(content, Sel.SetTitle, title);
        if (body is not null)
            SetString(content, Sel.SetBody, body);
        Msg.Void(content, Sel.SetSound, Msg.Id(ObjC.Class("UNNotificationSound"u8), Sel.DefaultSound));
        return content;
    }

    /// <summary>
    /// The delegate's handling of a response: a click on one of this run's notifications (the default action) runs its
    /// activation, once, on the main thread.
    /// </summary>
    internal static void OnResponse(string? identifier, string? actionIdentifier)
    {
        if (identifier is null || actionIdentifier != DefaultActionIdentifier)
            return;
        if (!s_shown.Remove(identifier, out Notification? notification))
            return;
        notification.Activate();
    }

    internal static nint Center
    {
        get
        {
            if (s_center != 0)
                return s_center;
            LibSystem.LoadFramework(Libraries.UserNotifications);
            s_center = ObjC.Retain(Msg.Id(ObjC.Class("UNUserNotificationCenter"u8), Sel.CurrentNotificationCenter));
            EnsureDelegateClass();
            s_delegate = Msg.Id(Msg.Id(s_delegateClass, Foundation.Sel.Alloc), Foundation.Sel.Init);
            Msg.Void(s_center, Sel.SetDelegate, s_delegate); // The centre does not retain its delegate; this one lives as long as the process.
            return s_center;
        }
    }

    private static void Ask()
    {
        s_asking = true;
        void* block = Blocks.WithBoolean(new object(), &OnAuthorized);
        try
        {
            Msg.Void(Center, Sel.RequestAuthorization, AuthorizationOptions, (nint)block);
        }
        finally
        {
            Blocks.Release(block);
        }
    }

    /// <summary>The reason a notification is not shown when the system refuses without an error of its own.</summary>
    internal const string DeniedReason = "The user has not allowed this application's notifications (System Settings, Notifications).";

    /// <summary>
    /// The answer to the authorisation request, on a queue of the framework's: handled on the main thread. The error's
    /// description is read here, while the framework keeps the error alive.
    /// </summary>
    private static void OnAuthorized(object state, bool granted, nint error)
    {
        if (granted)
        {
            MainThreadQueue.Post(AddWaiting);
            return;
        }

        string reason = RefusalReason(error == 0 ? null : Foundation.ToManaged(Msg.Id(error, Foundation.Sel.LocalizedDescription)));
        MainThreadQueue.Post(() => DropWaiting(reason));
    }

    /// <summary>The reason a refused notification reports: the system's description of its error, else <see cref="DeniedReason"/>.</summary>
    internal static string RefusalReason(string? errorDescription) =>
        string.IsNullOrWhiteSpace(errorDescription) ? DeniedReason : errorDescription;

    private static void AddWaiting()
    {
        s_asking = false;
        Notification[] waiting = [.. s_waiting];
        s_waiting.Clear();
        using (ObjC.AutoreleasePool())
        {
            foreach (Notification notification in waiting)
                notification.Add();
        }
    }

    /// <summary>Drops the notifications waiting for permission, each reporting that it is not shown; also for tests.</summary>
    internal static void DropWaiting(string reason)
    {
        s_asking = false;
        Notification[] waiting = [.. s_waiting];
        s_waiting.Clear();
        foreach (Notification notification in waiting)
        {
            s_shown.Remove(notification.Identifier);
            notification.Refuse(reason);
        }
    }

    /// <summary>Queues a tracked notification for the permission's answer without asking; for tests.</summary>
    internal static void Wait(Notification notification) => s_waiting.Add(notification);

    private static void SetString(nint obj, nint selector, string value)
    {
        nint text = Foundation.NewString(value);
        Msg.Void(obj, selector, text);
        ObjC.Release(text);
    }

    private static void EnsureDelegateClass()
    {
        if (s_delegateClass != 0)
            return;
        LibSystem.LoadFramework(Libraries.UserNotifications);
        ObjC.ClassBuilder builder = ObjC.DefineClass(ObjC.Class("NSObject"u8), "FujuNotificationDelegate"u8);
        builder.AddMethod(Sel.WillPresent, (delegate* unmanaged<nint, nint, nint, nint, nint, void>)&WillPresent, "v@:@@@?"u8);
        builder.AddMethod(Sel.DidReceive, (delegate* unmanaged<nint, nint, nint, nint, nint, void>)&DidReceive, "v@:@@@?"u8);
        try
        {
            builder.AddProtocol("UNUserNotificationCenterDelegate"u8);
        }
        catch (InvalidOperationException)
        {
            // The centre asks its delegate whether it responds to each method, not whether it adopts the protocol.
        }

        s_delegateClass = builder.Register();
    }

    /// <summary>A notification is about to show while the application is in front: as a banner, in the list, with its sound.</summary>
    [UnmanagedCallersOnly]
    private static void WillPresent(nint self, nint cmd, nint center, nint notification, nint completion)
    {
        try
        {
            Blocks.Invoke(completion, PresentationOptions);
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    /// <summary>The user answered a notification: a click runs its activation on the main thread.</summary>
    [UnmanagedCallersOnly]
    private static void DidReceive(nint self, nint cmd, nint center, nint response, nint completion)
    {
        try
        {
            string? action = Foundation.ToManaged(Msg.Id(response, Sel.ActionIdentifier));
            nint request = Msg.Id(Msg.Id(response, Sel.Notification), Sel.Request);
            string? identifier = Foundation.ToManaged(Msg.Id(request, Sel.Identifier));
            if (LibSystem.IsMainThread)
                OnResponse(identifier, action);
            else
                MainThreadQueue.Post(() => OnResponse(identifier, action));
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
        finally
        {
            Blocks.Invoke(completion);
        }
    }

    /// <summary>One notification of this run.</summary>
    internal sealed class Notification(string identifier, string title, string? body, INotificationEvents events) : IPlatformNotification
    {
        private bool _added;
        private bool _done;

        public string Identifier => identifier;

        /// <summary>Gives the notification to the framework, which delivers it at once.</summary>
        public void Add()
        {
            if (_done)
                return;
            _added = true;
            nint content = CreateContent(title, body);
            nint id = Foundation.NewString(identifier);
            nint request = Msg.Id(ObjC.Class("UNNotificationRequest"u8), Sel.RequestWithIdentifier, id, content, (nint)0);
            Msg.Void(Center, Sel.AddRequest, request, (nint)0);
            ObjC.Release(id);
            ObjC.Release(content);
        }

        public void Activate()
        {
            if (_done)
                return;
            _done = true;
            events.OnActivated();
        }

        /// <summary>The system refused it: reported once, unless it was withdrawn first.</summary>
        public void Refuse(string reason)
        {
            if (_done)
                return;
            _done = true;
            events.OnNotShown(reason);
        }

        public void Withdraw()
        {
            if (_done)
                return;
            _done = true;
            s_shown.Remove(identifier);
            s_waiting.Remove(this);
            if (!_added)
                return;
            using (ObjC.AutoreleasePool())
            {
                nint id = Foundation.NewString(identifier);
                nint list = Msg.Id(ObjC.Class("NSArray"u8), Sel.ArrayWithObject, id);
                Msg.Void(Center, Sel.RemovePending, list);
                Msg.Void(Center, Sel.RemoveDelivered, list);
                ObjC.Release(id);
            }
        }
    }
}
