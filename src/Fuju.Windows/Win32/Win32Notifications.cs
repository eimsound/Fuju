using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Fuju.Platform;
using Fuju.Windows.Imaging;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>
/// System notifications as toasts in the notification centre (<c>Windows.UI.Notifications</c>), for
/// <see cref="IPlatformNotifications"/>, shown as the application's own: under its name and icon, and activated in the
/// running application.
/// </summary>
/// <remarks>
/// <para>
/// <b>Identity.</b> The notification centre shows a toast under an application user model id. A packaged application
/// has one; an unpackaged executable has none unless it is given one, either by a Start-menu shortcut that carries
/// it or by a registration under <c>HKEY_CURRENT_USER\Software\Classes\AppUserModelId\&lt;id&gt;</c>. A shortcut
/// would add an entry to the user's Start menu, so the registration is used, as the Windows App SDK does for
/// unpackaged applications. The id is the application's own identifier (<see cref="ApplicationIdentity"/>): the
/// one it declares for the other systems (<c>FujuApplicationId</c>, else <c>FujuBundleIdentifier</c>), which the
/// build compiles into the executable, else the program's name. The registration holds three
/// string values: <c>DisplayName</c>, the executable's file description (else its product name, else its file name);
/// <c>IconUri</c>, a PNG of the executable's icon saved as <c>%LOCALAPPDATA%\&lt;id&gt;\NotificationIcon.png</c>
/// (left out when the executable has no icon); and <c>CustomActivator</c>, the class id that receives activations.
/// They are written when the application first shows a notification, each time it runs, so they follow the
/// executable's current name and icon.
/// </para>
/// <para>
/// <b>Refusal.</b> Before each toast the notifier's setting (<c>IToastNotifier::get_Setting</c>) is read: where
/// notifications are turned off for the application or the user, by policy or by the manifest, nothing is shown and
/// the notification reports <see cref="INotificationEvents.OnNotShown"/> with a description of the setting
/// (<see cref="RefusalReason"/>). A notifier that cannot be set up, or a toast that <c>Show</c> rejects, reports the
/// error's message.
/// </para>
/// <para>
/// <b>Removal.</b> When the platform is disposed (the application ends), the key and the icon (with the application's
/// folder, if nothing else is in it) are removed if the
/// notification centre holds none of the application's notifications any more; otherwise they stay, so that those
/// notifications keep the application's name and icon, and the next run that ends with none left removes them. The
/// system's own per-application notification settings, which the user changes in Settings, are the system's and are
/// left alone.
/// </para>
/// <para>
/// <b>Activation.</b> A toast's activation reaches the class whose id the registration names
/// (<c>INotificationActivationCallback</c>), whether the user clicks the toast on the screen or later in the
/// notification centre. While the application runs, a class object registered with <c>CoRegisterClassObject</c>
/// receives it and posts it to the UI thread. Nothing is registered to start the executable, so activating a
/// notification after the application has ended only dismisses it. A toast's launch arguments name this run
/// (<c>fuju:&lt;group&gt;:&lt;tag&gt;</c>); its group names this run and its tag the notification, which is how it
/// is withdrawn from the notification centre (<c>ToastNotificationHistory</c>).
/// </para>
/// <para>
/// <b>Picture and buttons.</b> The picture is an <c>image</c> below the text, by the address of a PNG written to
/// <c>%LOCALAPPDATA%\&lt;id&gt;\Notifications</c>. The notification centre reads the file again whenever it shows the toast, so
/// the file stays until the notification is answered or withdrawn; those of toasts the user dismissed, and of earlier
/// runs, are deleted when the notification centre holds none of the application's notifications (on the first
/// notification of a run and at its end). A button is an <c>action</c> whose arguments are the launch arguments with the
/// button's index after them (<c>fuju:&lt;group&gt;:&lt;tag&gt;:&lt;index&gt;</c>), activated through the same class object.
/// </para>
/// <para>
/// Everything used here exists on Windows 10: the Windows Runtime classes are activated by name at run time, and
/// <c>version.dll</c> is looked up at run time rather than imported.
/// </para>
/// </remarks>
internal sealed unsafe class Win32Notifications : IDisposable
{
    /// <summary>Where the registrations live under <c>HKEY_CURRENT_USER</c>.</summary>
    internal const string RegistrationRoot = "Software\\Classes\\AppUserModelId";

    /// <summary>The most buttons a toast has.</summary>
    internal const int MaximumButtons = 5; // Source: the toast content schema: up to five action elements.

    /// <summary>
    /// The size a picture is fitted into. Ours: twice the 364 pixels a toast is wide at 100 %, which keeps the file well
    /// below the size limits of toast images.
    /// </summary>
    internal const int ImagePixels = 728;

    /// <summary>Where the pictures of the toasts in the notification centre are; null without a local application data folder.</summary>
    internal static string? ImageFolder => ApplicationIdentity.DataFolder is { } folder ? Path.Combine(folder, "Notifications") : null;

    private const int RPC_E_CHANGED_MODE = unchecked((int)0x80010106);

    private static volatile Win32Notifications? s_current; // Receives the activations of the registered class object.

    private readonly WindowsPlatform _platform;
    private readonly Dictionary<string, Toast> _shown = new(StringComparer.Ordinal);
    private readonly string _group;
    private string? _appId;
    private string? _iconPath;
    private void* _notifier;      // IToastNotifier
    private void* _toastFactory;  // IToastNotificationFactory
    private uint _cookie;
    private int _next;
    private bool _ready;
    private bool _failed;
    private bool _disposed;

    internal Win32Notifications(WindowsPlatform platform)
    {
        _platform = platform;
        // Ours: a group per run, eight hex digits, so that a tag of this run never replaces an earlier run's toast and
        // tag and group stay within the 16 characters early Windows 10 allows.
        _group = "f" + ((uint)Random.Shared.Next()).ToString("x7", CultureInfo.InvariantCulture)[..7];
    }

    /// <summary>Whether a notification can still be shown: until setting up the notifier has failed.</summary>
    internal bool IsAvailable => !_failed && !_disposed;

    /// <summary>The group of this run's toasts; for tests.</summary>
    internal string Group => _group;

    /// <summary>The notifications shown and not yet activated or withdrawn; for tests.</summary>
    internal int ShownCount => _shown.Count;

    /// <summary>Shows a toast; null if the notifier could not be set up or the toast not shown.</summary>
    internal IPlatformNotification? Show(NotificationRequest request, INotificationEvents events)
    {
        var image = request.Image as NotificationImageFile;
        IPlatformNotification? shown = Show(request, image, events);
        if (shown is null)
            image?.Dispose();
        return shown;
    }

    private Toast? Show(NotificationRequest request, NotificationImageFile? image, INotificationEvents events)
    {
        if (!IsAvailable)
            return null;
        try
        {
            EnsureReady();
        }
        catch (Exception e) when (e is COMException or IOException or UnauthorizedAccessException)
        {
            _failed = true;
            events.OnNotShown("The notification centre could not be set up for this application: " + e.Message);
            return null;
        }

        int setting;
        if (((delegate* unmanaged[Stdcall]<void*, int*, int>)Com.Slot(_notifier, NotificationSlots.IToastNotifier_get_Setting))(_notifier, &setting) >= 0
            && RefusalReason(setting) is { } refused)
        {
            events.OnNotShown(refused);
            return null;
        }

        string tag = (++_next).ToString(CultureInfo.InvariantCulture);
        void* toast = null;
        try
        {
            toast = CreateToast(ToastXml(request.Title, request.Body, Launch(_group, tag), image?.Path, request.ImageDescription, request.Buttons), tag, _group, _toastFactory);
            Com.Check(((delegate* unmanaged[Stdcall]<void*, void*, int>)Com.Slot(_notifier, NotificationSlots.IToastNotifier_Show))(_notifier, toast), "IToastNotifier.Show");
        }
        catch (COMException e)
        {
            Com.Release(toast);
            events.OnNotShown(e.Message);
            return null;
        }

        var shown = new Toast(this, tag, toast, image, events);
        _shown[tag] = shown;
        return shown;
    }

    /// <summary>
    /// Whether the notifier shows the application's toasts, for <see cref="SystemPermission.Notifications"/>: granted
    /// where it does; denied where the user turned notifications off, for the application or for themselves, and where
    /// the notification centre cannot be set up for the application; restricted where a group policy or the
    /// application's manifest turns them off. Windows asks nothing, so there is no undetermined state.
    /// </summary>
    internal PermissionStatus Status()
    {
        if (!IsAvailable)
            return PermissionStatus.Denied;
        try
        {
            EnsureReady();
        }
        catch (Exception e) when (e is COMException or IOException or UnauthorizedAccessException)
        {
            _failed = true;
            return PermissionStatus.Denied;
        }

        int setting;
        if (((delegate* unmanaged[Stdcall]<void*, int*, int>)Com.Slot(_notifier, NotificationSlots.IToastNotifier_get_Setting))(_notifier, &setting) < 0)
            return PermissionStatus.Granted;
        return setting switch
        {
            NotificationConstants.NotificationSetting_Enabled => PermissionStatus.Granted,
            NotificationConstants.NotificationSetting_DisabledByGroupPolicy or NotificationConstants.NotificationSetting_DisabledByManifest => PermissionStatus.Restricted,
            _ => PermissionStatus.Denied,
        };
    }

    /// <summary>
    /// Why the notifier refuses toasts, for its <c>NotificationSetting</c>; null when it shows them. Windows gives no text
    /// of its own, so these describe the setting.
    /// </summary>
    internal static string? RefusalReason(int setting) => setting switch
    {
        NotificationConstants.NotificationSetting_Enabled => null,
        NotificationConstants.NotificationSetting_DisabledForApplication => "Notifications are turned off for this application (Settings, System, Notifications).",
        NotificationConstants.NotificationSetting_DisabledForUser => "Notifications are turned off for this user (Settings, System, Notifications).",
        NotificationConstants.NotificationSetting_DisabledByGroupPolicy => "Notifications are turned off by a group policy.",
        NotificationConstants.NotificationSetting_DisabledByManifest => "The application's manifest turns notifications off.",
        _ => "Windows does not show this application's notifications (notification setting " + setting.ToString(CultureInfo.InvariantCulture) + ").",
    };

    /// <summary>Tracks a notification as if it had been shown, without a toast; for tests of activation.</summary>
    internal IPlatformNotification Track(INotificationEvents events)
    {
        string tag = (++_next).ToString(CultureInfo.InvariantCulture);
        var shown = new Toast(this, tag, null, null, events);
        _shown[tag] = shown;
        s_current = this;
        return shown;
    }

    /// <summary>The launch arguments of a toast: which run and which notification.</summary>
    internal static string Launch(string group, string tag) => "fuju:" + group + ":" + tag;

    /// <summary>The arguments of a toast's button: its launch arguments and the button's index.</summary>
    internal static string ButtonArguments(string launch, int index) => launch + ":" + index.ToString(CultureInfo.InvariantCulture);

    /// <summary>The longest a toast's activation waits for the UI thread to run it; see <c>ActivationServer.Activate</c>.</summary>
    internal const int ActivationWaitMilliseconds = 5000; // Ours: long enough for a busy UI thread, short enough not to hold COM's thread for long.

    /// <summary>The UI thread: the one that created the notifications.</summary>
    private readonly int _uiThread = Environment.CurrentManagedThreadId;

    /// <summary>
    /// Runs an activation on the UI thread: at once when called there, otherwise posted, returning once it has run or
    /// after <see cref="ActivationWaitMilliseconds"/>; see <c>ActivationServer.Activate</c>.
    /// </summary>
    internal void Deliver(string arguments)
    {
        if (Environment.CurrentManagedThreadId == _uiThread)
        {
            OnActivated(arguments);
            return;
        }

        var done = new ManualResetEventSlim(); // Not disposed: after a timeout the posted action still sets it.
        _platform.Post(() =>
        {
            try
            {
                OnActivated(arguments);
            }
            finally
            {
                done.Set();
            }
        });
        done.Wait(ActivationWaitMilliseconds);
    }

    /// <summary>
    /// An activation with the arguments of the toast or of one of its buttons, on the UI thread: runs what the user chose,
    /// once for a notification.
    /// </summary>
    internal void OnActivated(string arguments)
    {
        string prefix = "fuju:" + _group + ":";
        if (_disposed || !arguments.StartsWith(prefix, StringComparison.Ordinal))
            return;
        ReadOnlySpan<char> tag = arguments.AsSpan(prefix.Length);
        int button = -1;
        int colon = tag.IndexOf(':');
        if (colon >= 0)
        {
            if (!int.TryParse(tag[(colon + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out button))
                return;
            tag = tag[..colon];
        }

        if (_shown.Remove(tag.ToString(), out Toast? toast))
            toast.Activate(button);
    }

    /// <summary>The toast's XML: the generic template with the title, the body and the picture, the launch arguments, and the buttons.</summary>
    internal static string ToastXml(string title, string? body, string launch, string? imagePath = null, string? imageDescription = null,
        NotificationButton[]? buttons = null)
    {
        StringBuilder xml = new();
        xml.Append("<toast launch=\"");
        Escape(xml, launch);
        xml.Append("\"><visual><binding template=\"ToastGeneric\"><text>");
        Escape(xml, title);
        xml.Append("</text>");
        if (body is not null)
        {
            xml.Append("<text>");
            Escape(xml, body);
            xml.Append("</text>");
        }

        if (imagePath is not null)
        {
            xml.Append("<image src=\"");
            Escape(xml, new Uri(imagePath).AbsoluteUri);
            if (!string.IsNullOrEmpty(imageDescription))
            {
                xml.Append("\" alt=\"");
                Escape(xml, imageDescription);
            }

            xml.Append("\"/>");
        }

        xml.Append("</binding></visual>");
        if (buttons is { Length: > 0 })
        {
            xml.Append("<actions>");
            for (int i = 0; i < buttons.Length; i++)
            {
                xml.Append("<action content=\"");
                Escape(xml, buttons[i].Text);
                xml.Append("\" arguments=\"");
                Escape(xml, ButtonArguments(launch, i));
                xml.Append("\"/>");
            }

            xml.Append("</actions>");
        }

        xml.Append("</toast>");
        return xml.ToString();
    }

    /// <summary>A <c>ToastNotification</c> (<c>IToastNotification</c>, one reference) with the XML, the tag and the group.</summary>
    internal static void* CreateToast(string xml, string tag, string group, void* toastFactory)
    {
        void* document = WinRT.Activate("Windows.Data.Xml.Dom.XmlDocument", NotificationIids.IXmlDocumentIO);
        void* xmlDocument = null;
        void* toast = null;
        void* toast2 = null;
        try
        {
            CallString(document, NotificationSlots.IXmlDocumentIO_LoadXml, xml, "XmlDocument.LoadXml");
            xmlDocument = Com.Query(document, NotificationIids.IXmlDocument);
            if (xmlDocument == null)
                Com.Fail(NotificationConstants.E_NOINTERFACE, "QueryInterface(IXmlDocument)");
            Com.Check(((delegate* unmanaged[Stdcall]<void*, void*, void**, int>)Com.Slot(toastFactory, NotificationSlots.IToastNotificationFactory_CreateToastNotification))(
                toastFactory, xmlDocument, &toast), "ToastNotification.CreateToastNotification");
            toast2 = Com.Query(toast, NotificationIids.IToastNotification2);
            if (toast2 == null)
                Com.Fail(NotificationConstants.E_NOINTERFACE, "QueryInterface(IToastNotification2)");
            CallString(toast2, NotificationSlots.IToastNotification2_put_Tag, tag, "ToastNotification.Tag");
            CallString(toast2, NotificationSlots.IToastNotification2_put_Group, group, "ToastNotification.Group");
            void* result = toast;
            toast = null;
            return result;
        }
        finally
        {
            Com.Release(toast2);
            Com.Release(toast);
            Com.Release(xmlDocument);
            Com.Release(document);
        }
    }

    /// <summary>The <c>ToastNotification</c> factory (<c>IToastNotificationFactory</c>, one reference).</summary>
    internal static void* CreateToastFactory() =>
        WinRT.Factory("Windows.UI.Notifications.ToastNotification", NotificationIids.IToastNotificationFactory);

    /// <summary>Calls a method that takes one <c>HSTRING</c>.</summary>
    internal static void CallString(void* obj, int slot, string value, string what)
    {
        nint text = WinRT.String(value);
        try
        {
            Com.Check(((delegate* unmanaged[Stdcall]<void*, nint, int>)Com.Slot(obj, slot))(obj, text), what);
        }
        finally
        {
            WinRT.WindowsDeleteString(text);
        }
    }

    /// <summary>
    /// Writes the registration, registers the class object that receives activations and creates the notifier, once.
    /// </summary>
    private void EnsureReady()
    {
        if (_ready)
            return;
        nint cookie;
        int hr = Ole32.CoIncrementMTAUsage(&cookie); // The Windows Runtime and COM need an apartment; the UI thread may have none.
        if (hr < 0 && hr != RPC_E_CHANGED_MODE)
            Com.Fail(hr, "CoIncrementMTAUsage");

        string executable = Environment.ProcessPath ?? "";
        string appId = ApplicationIdentity.Value;
        Guid activator = ToastRegistration.ActivatorFor(appId);
        string? iconPath = ToastRegistration.IconPath;
        if (iconPath is not null && !ToastRegistration.SaveIcon(executable, iconPath))
            iconPath = null;
        ToastRegistration.Write(RegistrationRoot, appId, ToastRegistration.DisplayNameFor(executable), activator, iconPath);
        _appId = appId;
        _iconPath = iconPath;

        if (ImageFolder is { } images && HistoryCount(appId) == 0)
            DeleteImages(images, earlierRunsOnly: true);

        s_current = this;
        if (_cookie == 0)
        {
            uint registered;
            Com.Check(NotificationApi.CoRegisterClassObject(&activator, ActivationServer.Factory, NotificationConstants.CLSCTX_LOCAL_SERVER,
                NotificationConstants.REGCLS_MULTIPLEUSE, &registered), "CoRegisterClassObject");
            _cookie = registered;
        }

        void* statics = WinRT.Factory("Windows.UI.Notifications.ToastNotificationManager", NotificationIids.IToastNotificationManagerStatics);
        nint id = WinRT.String(appId);
        void* notifier = null;
        try
        {
            Com.Check(((delegate* unmanaged[Stdcall]<void*, nint, void**, int>)Com.Slot(statics, NotificationSlots.IToastNotificationManagerStatics_CreateToastNotifierWithId))(
                statics, id, &notifier), "ToastNotificationManager.CreateToastNotifier");
        }
        finally
        {
            WinRT.WindowsDeleteString(id);
            Com.Release(statics);
        }

        _notifier = notifier;
        _toastFactory = CreateToastFactory();
        _ready = true;
    }

    /// <summary>The application's notifications in the notification centre, or -1 if the centre cannot be asked.</summary>
    internal static int HistoryCount(string appId)
    {
        void* statics = null, history = null, history2 = null, list = null;
        nint id = 0;
        try
        {
            statics = WinRT.Factory("Windows.UI.Notifications.ToastNotificationManager", NotificationIids.IToastNotificationManagerStatics2);
            if (((delegate* unmanaged[Stdcall]<void*, void**, int>)Com.Slot(statics, NotificationSlots.IToastNotificationManagerStatics2_get_History))(statics, &history) < 0)
                return -1;
            history2 = Com.Query(history, NotificationIids.IToastNotificationHistory2);
            if (history2 == null)
                return -1;
            id = WinRT.String(appId);
            if (((delegate* unmanaged[Stdcall]<void*, nint, void**, int>)Com.Slot(history2, NotificationSlots.IToastNotificationHistory2_GetHistoryWithId))(history2, id, &list) < 0)
                return -1;
            uint size;
            if (((delegate* unmanaged[Stdcall]<void*, uint*, int>)Com.Slot(list, NotificationSlots.IToastNotificationVectorView_get_Size))(list, &size) < 0)
                return -1;
            return (int)size;
        }
        catch (COMException)
        {
            return -1;
        }
        finally
        {
            if (id != 0)
                WinRT.WindowsDeleteString(id);
            Com.Release(list);
            Com.Release(history2);
            Com.Release(history);
            Com.Release(statics);
        }
    }

    /// <summary>
    /// Stops receiving activations, and removes the registration and the icon when the notification centre holds none
    /// of the application's notifications.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        if (s_current == this)
            s_current = null;
        if (_cookie != 0)
            NotificationApi.CoRevokeClassObject(_cookie);
        _cookie = 0;
        foreach (Toast toast in _shown.Values)
            toast.Release();
        _shown.Clear();
        Com.Release(ref _notifier);
        Com.Release(ref _toastFactory);
        if (_appId is { } appId && HistoryCount(appId) == 0)
        {
            if (ImageFolder is { } images)
                DeleteImages(images, earlierRunsOnly: false);
            ToastRegistration.Remove(RegistrationRoot, appId, _iconPath);
        }
    }

    /// <summary>
    /// Deletes the pictures of toasts that are no longer in the notification centre, and their folder once it is empty; with
    /// <paramref name="earlierRunsOnly"/> not this run's, one of which belongs to the toast about to be shown.
    /// </summary>
    internal static void DeleteImages(string folder, bool earlierRunsOnly)
    {
        try
        {
            if (!Directory.Exists(folder))
                return;
            foreach (string file in Directory.GetFiles(folder, "*.png"))
            {
                if (!earlierRunsOnly || NotificationImageFile.IsFromEarlierRun(file))
                    NotificationImageFile.Delete(file);
            }

            ToastRegistration.DeleteIfEmpty(folder);
        }
        catch (IOException)
        {
            // In use this moment: the next run that finds no notification left deletes them.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static void Escape(StringBuilder xml, string text)
    {
        foreach (char c in text)
        {
            switch (c)
            {
                case '&': xml.Append("&amp;"); break;
                case '<': xml.Append("&lt;"); break;
                case '>': xml.Append("&gt;"); break;
                case '"': xml.Append("&quot;"); break;
                case '\'': xml.Append("&apos;"); break;
                default: xml.Append(c); break;
            }
        }
    }

    /// <summary>Removes a toast from the screen and from the notification centre.</summary>
    private void Remove(Toast toast)
    {
        if (toast.Native != null && _notifier != null)
            ((delegate* unmanaged[Stdcall]<void*, void*, int>)Com.Slot(_notifier, NotificationSlots.IToastNotifier_Hide))(_notifier, toast.Native); // A toast no longer on the screen fails harmlessly.
        if (_appId is null)
            return;
        void* statics = null, history = null;
        nint tag = 0, group = 0, id = 0;
        try
        {
            statics = WinRT.Factory("Windows.UI.Notifications.ToastNotificationManager", NotificationIids.IToastNotificationManagerStatics2);
            if (((delegate* unmanaged[Stdcall]<void*, void**, int>)Com.Slot(statics, NotificationSlots.IToastNotificationManagerStatics2_get_History))(statics, &history) < 0)
                return;
            tag = WinRT.String(toast.Tag);
            group = WinRT.String(_group);
            id = WinRT.String(_appId);
            ((delegate* unmanaged[Stdcall]<void*, nint, nint, nint, int>)Com.Slot(history, NotificationSlots.IToastNotificationHistory_RemoveGroupedTagWithId))(history, tag, group, id);
        }
        catch (COMException)
        {
            // The notification centre could not be reached: the toast stays, as it would after the application ends.
        }
        finally
        {
            if (tag != 0)
                WinRT.WindowsDeleteString(tag);
            if (group != 0)
                WinRT.WindowsDeleteString(group);
            if (id != 0)
                WinRT.WindowsDeleteString(id);
            Com.Release(history);
            Com.Release(statics);
        }
    }

    /// <summary>One toast of this run.</summary>
    private sealed class Toast(Win32Notifications owner, string tag, void* native, NotificationImageFile? image, INotificationEvents events) : IPlatformNotification
    {
        private void* _native = native;
        private bool _done;

        public string Tag => tag;

        public void* Native => _native;

        /// <summary>The user answered it: with a button, or with the toast itself (-1).</summary>
        public void Activate(int button)
        {
            if (_done)
                return;
            _done = true;
            Release();
            image?.Dispose(); // An answered toast leaves the screen and the notification centre.
            if (button >= 0)
                events.OnButtonInvoked(button);
            else
                events.OnActivated();
        }

        public void Withdraw()
        {
            if (_done)
                return;
            _done = true;
            owner._shown.Remove(tag);
            if (!owner._disposed)
                owner.Remove(this);
            Release();
            image?.Dispose();
        }

        public void Release() => Com.Release(ref _native);
    }

    /// <summary>
    /// The class object registered for the activator's class id (<c>IClassFactory</c>) and the object it hands out
    /// (<c>INotificationActivationCallback</c>): two static native objects, which live as long as the process and
    /// ignore reference counting.
    /// </summary>
    internal static class ActivationServer
    {
        private static void* s_factory;
        private static void* s_callback;

        /// <summary>The class object.</summary>
        public static void* Factory
        {
            get
            {
                if (s_factory == null)
                    Create();
                return s_factory;
            }
        }

        /// <summary>The activation callback.</summary>
        public static void* Callback
        {
            get
            {
                if (s_callback == null)
                    Create();
                return s_callback;
            }
        }

        private static void Create()
        {
            var factoryVtable = (void**)NativeMemory.Alloc((nuint)(5 * sizeof(void*)));
            factoryVtable[0] = (delegate* unmanaged[Stdcall]<void*, Guid*, void**, int>)&FactoryQueryInterface;
            factoryVtable[1] = (delegate* unmanaged[Stdcall]<void*, uint>)&AddRef;
            factoryVtable[2] = (delegate* unmanaged[Stdcall]<void*, uint>)&Release;
            factoryVtable[3] = (delegate* unmanaged[Stdcall]<void*, void*, Guid*, void**, int>)&CreateInstance;
            factoryVtable[4] = (delegate* unmanaged[Stdcall]<void*, int, int>)&LockServer;
            var callbackVtable = (void**)NativeMemory.Alloc((nuint)(4 * sizeof(void*)));
            callbackVtable[0] = (delegate* unmanaged[Stdcall]<void*, Guid*, void**, int>)&CallbackQueryInterface;
            callbackVtable[1] = (delegate* unmanaged[Stdcall]<void*, uint>)&AddRef;
            callbackVtable[2] = (delegate* unmanaged[Stdcall]<void*, uint>)&Release;
            callbackVtable[3] = (delegate* unmanaged[Stdcall]<void*, char*, char*, void*, uint, int>)&Activate;
            var factory = (void***)NativeMemory.Alloc((nuint)sizeof(void*));
            *factory = factoryVtable;
            var callback = (void***)NativeMemory.Alloc((nuint)sizeof(void*));
            *callback = callbackVtable;
            s_callback = callback;
            s_factory = factory;
        }

        private static int Answer(void* self, Guid* iid, void** result, in Guid own)
        {
            if (*iid == CompositionIids.IUnknown || *iid == own)
            {
                *result = self;
                return 0;
            }

            *result = null;
            return NotificationConstants.E_NOINTERFACE;
        }

        [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
        private static int FactoryQueryInterface(void* self, Guid* iid, void** result) => Answer(self, iid, result, NotificationIids.IClassFactory);

        [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
        private static int CallbackQueryInterface(void* self, Guid* iid, void** result) => Answer(self, iid, result, NotificationIids.INotificationActivationCallback);

        [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
        private static uint AddRef(void* self) => 2;

        [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
        private static uint Release(void* self) => 1;

        [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
        private static int CreateInstance(void* self, void* outer, Guid* iid, void** result)
        {
            *result = null;
            if (outer != null)
                return NotificationConstants.CLASS_E_NOAGGREGATION;
            return Answer(s_callback, iid, result, NotificationIids.INotificationActivationCallback);
        }

        [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
        private static int LockServer(void* self, int lockServer) => 0;

        /// <summary>
        /// <c>INotificationActivationCallback::Activate</c>: the user activated a toast of the registered application. It
        /// comes on a thread of COM's or, where the UI thread is in a single-threaded apartment, on the UI thread. On the
        /// UI thread the activation runs at once; from another thread it is posted to the UI thread, and the call waits
        /// until it has run (at most <see cref="ActivationWaitMilliseconds"/>).
        /// </summary>
        /// <remarks>
        /// The notification platform lets the activated process set the foreground window while it calls
        /// <c>Activate</c>, and takes the right back once the call has returned. Waiting keeps the application's own
        /// activation (<c>AppWindow.Activate</c>, whose <c>SetForegroundWindow</c> runs on the UI thread of the same process)
        /// inside that time, so that a click on a toast brings the window to the front.
        /// </remarks>
        [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
        private static int Activate(void* self, char* appUserModelId, char* invokedArgs, void* data, uint count)
        {
            try
            {
                if (s_current is { } current && invokedArgs != null)
                    current.Deliver(new string(invokedArgs));
            }
            catch (Exception)
            {
                // Nothing may unwind into COM; an activation that cannot be posted is dropped.
            }

            return 0;
        }
    }
}

/// <summary>
/// The application's registration with the notification centre (see <see cref="Win32Notifications"/>): its id, name,
/// icon and activator, and where they are written.
/// </summary>
internal static unsafe partial class ToastRegistration
{
    /// <summary>
    /// The size, in pixels, the executable's icon is saved at. Ours: the notification centre shows the icon at 16 to
    /// 32 pixels, at up to twice that on displays with a high scale.
    /// </summary>
    internal const int IconPixels = 64;

    /// <summary>
    /// The class id that receives an application's activations, the same for the same id in every run.
    /// </summary>
    /// <remarks>
    /// Ours: two FNV-1a hashes of the id, one over it forwards and one backwards, marked as a GUID of version 8 (laid
    /// out by its maker) and of the standard variant.
    /// </remarks>
    internal static Guid ActivatorFor(string appId)
    {
        const ulong Offset = 14695981039346656037;
        const ulong Prime = 1099511628211;
        ulong forwards = Offset, backwards = Offset;
        for (int i = 0; i < appId.Length; i++)
        {
            forwards = (forwards ^ appId[i]) * Prime;
            backwards = (backwards ^ appId[appId.Length - 1 - i]) * Prime;
        }

        Span<byte> bytes = stackalloc byte[16];
        BitConverter.TryWriteBytes(bytes, forwards);
        BitConverter.TryWriteBytes(bytes[8..], backwards);
        bytes[7] = (byte)((bytes[7] & 0x0F) | 0x80);
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80);
        return new Guid(bytes);
    }

    /// <summary>
    /// Where the icon is saved: <c>NotificationIcon.png</c> in the application's folder of local application data
    /// (<see cref="ApplicationIdentity.DataFolder"/>); null without one.
    /// </summary>
    internal static string? IconPath => ApplicationIdentity.DataFolder is { } folder ? Path.Combine(folder, "NotificationIcon.png") : null;

    /// <summary>The name the notification centre shows: the executable's file description, else its product name, else its file name.</summary>
    internal static string DisplayNameFor(string executablePath)
    {
        string? name = VersionString(executablePath, "FileDescription") ?? VersionString(executablePath, "ProductName");
        if (!string.IsNullOrWhiteSpace(name))
            return name.Trim();
        name = Path.GetFileNameWithoutExtension(executablePath);
        return name.Length == 0 ? "Application" : name;
    }

    /// <summary>Writes the registration's values under <c>HKEY_CURRENT_USER\&lt;root&gt;\&lt;appId&gt;</c>.</summary>
    internal static void Write(string root, string appId, string displayName, Guid activator, string? iconPath)
    {
        string key = root + "\\" + appId;
        SetString(key, "DisplayName", displayName);
        SetString(key, "CustomActivator", activator.ToString("B"));
        if (iconPath is not null)
            SetString(key, "IconUri", iconPath);
        else
            DeleteValue(key, "IconUri");
    }

    /// <summary>Deletes the registration's key and the icon, then the icon's folder if nothing else is in it.</summary>
    internal static void Remove(string root, string appId, string? iconPath)
    {
        fixed (char* key = root + "\\" + appId + "\0")
            NotificationApi.RegDeleteTreeW(Advapi32.HKEY_CURRENT_USER, key);
        if (iconPath is null)
            return;
        try
        {
            File.Delete(iconPath);
            DeleteIfEmpty(Path.GetDirectoryName(iconPath));
        }
        catch (IOException)
        {
            // In use by the shell this moment: the next run that ends with no notification left removes it.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    /// <summary>Deletes a folder that holds nothing.</summary>
    internal static void DeleteIfEmpty(string? folder)
    {
        if (folder is null || !Directory.Exists(folder))
            return;
        using (IEnumerator<string> entries = Directory.EnumerateFileSystemEntries(folder).GetEnumerator())
        {
            if (entries.MoveNext())
                return;
        }

        Directory.Delete(folder);
    }

    /// <summary>Saves the executable's icon as a PNG of <see cref="IconPixels"/> pixels; false if it has none or it cannot be written.</summary>
    internal static bool SaveIcon(string executablePath, string pngPath)
    {
        nint icon = 0;
        int hr;
        fixed (char* path = executablePath)
            hr = NotificationApi.SHDefExtractIconW(path, 0, 0, &icon, null, IconPixels);
        if (hr != 0 || icon == 0)
            return false; // S_FALSE: the file has no icon.
        void* bitmap = null, stream = null, encoder = null, frame = null;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(pngPath)!);
            void* factory = WicDecoder.Factory();
            if (((delegate* unmanaged[Stdcall]<void*, nint, void**, int>)Com.Slot(factory, WicSlots.IWICImagingFactory_CreateBitmapFromHICON))(factory, icon, &bitmap) < 0
                || Wic.CreateStream(factory, &stream) < 0)
                return false;
            fixed (char* file = pngPath)
            {
                if (((delegate* unmanaged[Stdcall]<void*, char*, uint, int>)Com.Slot(stream, WicSlots.IWICStream_InitializeFromFilename))(stream, file, NotificationConstants.GENERIC_WRITE) < 0)
                    return false;
            }

            Guid png = WicGuids.GUID_ContainerFormatPng;
            if (((delegate* unmanaged[Stdcall]<void*, Guid*, Guid*, void**, int>)Com.Slot(factory, WicSlots.IWICImagingFactory_CreateEncoder))(factory, &png, null, &encoder) < 0
                || ((delegate* unmanaged[Stdcall]<void*, void*, int, int>)Com.Slot(encoder, WicSlots.IWICBitmapEncoder_Initialize))(encoder, stream, WicConstants.WICBitmapEncoderNoCache) < 0
                || ((delegate* unmanaged[Stdcall]<void*, void**, void*, int>)Com.Slot(encoder, WicSlots.IWICBitmapEncoder_CreateNewFrame))(encoder, &frame, null) < 0
                || ((delegate* unmanaged[Stdcall]<void*, void*, int>)Com.Slot(frame, WicSlots.IWICBitmapFrameEncode_Initialize))(frame, null) < 0
                || ((delegate* unmanaged[Stdcall]<void*, void*, void*, int>)Com.Slot(frame, WicSlots.IWICBitmapFrameEncode_WriteSource))(frame, bitmap, null) < 0
                || ((delegate* unmanaged[Stdcall]<void*, int>)Com.Slot(frame, WicSlots.IWICBitmapFrameEncode_Commit))(frame) < 0
                || ((delegate* unmanaged[Stdcall]<void*, int>)Com.Slot(encoder, WicSlots.IWICBitmapEncoder_Commit))(encoder) < 0)
                return false;
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or COMException)
        {
            return false;
        }
        finally
        {
            Com.Release(frame);
            Com.Release(encoder);
            Com.Release(stream);
            Com.Release(bitmap);
            Shell32.DestroyIcon(icon);
        }
    }

    private static void SetString(string key, string name, string value)
    {
        string data = value + "\0";
        fixed (char* sub = key + "\0")
        fixed (char* valueName = name + "\0")
        fixed (char* text = data)
            Advapi32.RegSetKeyValueW(Advapi32.HKEY_CURRENT_USER, sub, valueName, NotificationConstants.REG_SZ, text, (uint)(data.Length * sizeof(char)));
    }

    private static void DeleteValue(string key, string name)
    {
        fixed (char* sub = key + "\0")
        fixed (char* valueName = name + "\0")
            RegDeleteKeyValueW(Advapi32.HKEY_CURRENT_USER, sub, valueName);
    }

    [LibraryImport(Libraries.Advapi32)]
    private static partial int RegDeleteKeyValueW(nint key, char* subKey, char* value);

    /// <summary>
    /// A string of the executable's version resource, in its first language, through <c>version.dll</c>'s functions
    /// looked up at run time; null if there is none.
    /// </summary>
    private static string? VersionString(string executablePath, string name)
    {
        nint module;
        fixed (char* library = "version.dll")
            module = Kernel32.LoadLibraryExW(library, 0, Kernel32.LOAD_LIBRARY_SEARCH_SYSTEM32);
        if (module == 0)
            return null;
        delegate* unmanaged<char*, uint*, uint> getSize;
        delegate* unmanaged<char*, uint, uint, void*, int> getInfo;
        delegate* unmanaged<void*, char*, void**, uint*, int> query;
        fixed (byte* p = "GetFileVersionInfoSizeW\0"u8)
            getSize = (delegate* unmanaged<char*, uint*, uint>)Kernel32.GetProcAddress(module, p);
        fixed (byte* p = "GetFileVersionInfoW\0"u8)
            getInfo = (delegate* unmanaged<char*, uint, uint, void*, int>)Kernel32.GetProcAddress(module, p);
        fixed (byte* p = "VerQueryValueW\0"u8)
            query = (delegate* unmanaged<void*, char*, void**, uint*, int>)Kernel32.GetProcAddress(module, p);
        if (getSize == null || getInfo == null || query == null)
            return null;

        fixed (char* path = executablePath)
        {
            uint handle;
            uint size = getSize(path, &handle);
            if (size == 0)
                return null;
            byte[] block = new byte[size];
            fixed (byte* data = block)
            {
                if (getInfo(path, 0, size, data) == 0)
                    return null;
                void* translation;
                uint length;
                fixed (char* sub = "\\VarFileInfo\\Translation")
                {
                    if (query(data, sub, &translation, &length) == 0 || length < 4)
                        return null;
                }

                ushort language = ((ushort*)translation)[0];
                ushort codePage = ((ushort*)translation)[1];
                string key = "\\StringFileInfo\\" + language.ToString("x4", CultureInfo.InvariantCulture)
                    + codePage.ToString("x4", CultureInfo.InvariantCulture) + "\\" + name;
                void* value;
                fixed (char* sub = key)
                {
                    if (query(data, sub, &value, &length) == 0 || length == 0)
                        return null;
                }

                return new string((char*)value);
            }
        }
    }
}
