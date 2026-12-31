using Fuju.Imaging;
using Fuju.Platform;
using Fuju.Windows.Interop;
using Fuju.Windows.Win32;

namespace Fuju.Windows.Tests.Win32;

/// <summary>
/// Toast notifications (<see cref="Win32Notifications"/>) without the notification centre, in session 0: the
/// registration written and removed under a key of the tests' own, the toast's content built and read back without
/// showing it, and an activation delivered to the registered class's callback directly. No toast is shown, and nothing
/// is left in the registry or on disk.
/// </summary>
[TestClass]
public sealed unsafe class NotificationTests
{
    private const uint RRF_RT_REG_SZ = 0x00000002;

    private sealed class Events : INotificationEvents
    {
        public int Activations;

        public int Button = -1;

        public Action? Ran;

        public void OnButtonInvoked(int index) => Button = index;

        public void OnActivated()
        {
            Activations++;
            Ran?.Invoke();
        }
    }

    private static string? ReadString(string key, string name)
    {
        char* buffer = stackalloc char[1024];
        uint size = 1024 * sizeof(char);
        int status;
        fixed (char* sub = key)
        fixed (char* value = name)
            status = Advapi32.RegGetValueW(Advapi32.HKEY_CURRENT_USER, sub, value, RRF_RT_REG_SZ, null, buffer, &size);
        return status == Advapi32.ERROR_SUCCESS ? new string(buffer) : null;
    }

    private static bool KeyExists(string key)
    {
        nint handle;
        int status;
        fixed (char* sub = key)
            status = Advapi32.RegOpenKeyExW(Advapi32.HKEY_CURRENT_USER, sub, 0, 0x20019 /* KEY_READ */, &handle);
        if (status == Advapi32.ERROR_SUCCESS)
            Advapi32.RegCloseKey(handle);
        return status == Advapi32.ERROR_SUCCESS;
    }

    [TestMethod]
    public void TheRegistrationIsWrittenAndRemovedWithTheIconAndItsEmptyFolder()
    {
        string tests = @"Software\Fuju.Windows.Tests-" + Environment.ProcessId;
        string root = tests + @"\AppUserModelId";
        string folder = Path.Combine(Path.GetTempPath(), "notification-test-" + Environment.ProcessId);
        string icon = Path.Combine(folder, "NotificationIcon.png");
        string key = root + @"\Example.NotificationTest";
        try
        {
            // shell32.dll: a file with an icon on every Windows (the test executable has none of its own).
            Assert.IsTrue(ToastRegistration.SaveIcon(Path.Combine(Environment.SystemDirectory, "shell32.dll"), icon), "the file has an icon");
            byte[] png = File.ReadAllBytes(icon);
            CollectionAssert.AreEqual(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G' }, png[..4]);

            Guid activator = ToastRegistration.ActivatorFor("Example.NotificationTest");
            ToastRegistration.Write(root, "Example.NotificationTest", "Notification Test", activator, icon);
            Assert.AreEqual("Notification Test", ReadString(key, "DisplayName"));
            Assert.AreEqual(activator.ToString("B"), ReadString(key, "CustomActivator"));
            Assert.AreEqual(icon, ReadString(key, "IconUri"));

            ToastRegistration.Write(root, "Example.NotificationTest", "Renamed", activator, null);
            Assert.AreEqual("Renamed", ReadString(key, "DisplayName"));
            Assert.IsNull(ReadString(key, "IconUri"), "an executable without an icon has none");

            ToastRegistration.Remove(root, "Example.NotificationTest", icon);
            Assert.IsFalse(KeyExists(key), "the key is removed");
            Assert.IsFalse(File.Exists(icon), "the icon is removed");
            Assert.IsFalse(Directory.Exists(folder), "with its folder, which held nothing else");
        }
        finally
        {
            fixed (char* sub = tests)
                NotificationApi.RegDeleteTreeW(Advapi32.HKEY_CURRENT_USER, sub);
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    public void TheToastHasTheTitleTheBodyTheLaunchArgumentsTheTagAndTheGroup()
    {
        string xml = Win32Notifications.ToastXml("A & B", "<body> \"quoted\"", Win32Notifications.Launch("f1234567", "7"));
        Assert.AreEqual(1, Win32Notifications.ToastXml("Title", null, "x").Split("<text>").Length - 1, "no body, no second line");

        nint cookie;
        Ole32.CoIncrementMTAUsage(&cookie);
        void* factory = Win32Notifications.CreateToastFactory();
        void* toast = null, toast2 = null, content = null, serializer = null;
        try
        {
            toast = Win32Notifications.CreateToast(xml, "7", "f1234567", factory);
            Assert.IsTrue(toast != null);
            Assert.AreEqual(0, ((delegate* unmanaged[Stdcall]<void*, void**, int>)Com.Slot(toast, NotificationSlots.IToastNotification_get_Content))(toast, &content));
            serializer = Com.Query(content, NotificationIids.IXmlNodeSerializer);
            nint text = 0;
            Assert.AreEqual(0, ((delegate* unmanaged[Stdcall]<void*, nint*, int>)Com.Slot(serializer, NotificationSlots.IXmlNodeSerializer_GetXml))(serializer, &text));
            string read = WinRT.ToManaged(text);
            WinRT.WindowsDeleteString(text);
            StringAssert.Contains(read, "launch=\"fuju:f1234567:7\"");
            StringAssert.Contains(read, "template=\"ToastGeneric\"");
            StringAssert.Contains(read, "<text>A &amp; B</text>");
            StringAssert.Contains(read, "<text>&lt;body&gt; \"quoted\"</text>");

            toast2 = Com.Query(toast, NotificationIids.IToastNotification2);
            nint tag = 0, group = 0;
            Assert.AreEqual(0, ((delegate* unmanaged[Stdcall]<void*, nint*, int>)Com.Slot(toast2, NotificationSlots.IToastNotification2_get_Tag))(toast2, &tag));
            Assert.AreEqual(0, ((delegate* unmanaged[Stdcall]<void*, nint*, int>)Com.Slot(toast2, NotificationSlots.IToastNotification2_get_Group))(toast2, &group));
            Assert.AreEqual("7", WinRT.ToManaged(tag));
            Assert.AreEqual("f1234567", WinRT.ToManaged(group));
            WinRT.WindowsDeleteString(tag);
            WinRT.WindowsDeleteString(group);
        }
        finally
        {
            Com.Release(serializer);
            Com.Release(content);
            Com.Release(toast2);
            Com.Release(toast);
            Com.Release(factory);
        }
    }

    [TestMethod]
    public void AnActivationDeliveredToTheCallbackRunsTheActionOnceOnTheUiThreadBeforeTheCallReturns()
    {
        using var platform = new WindowsPlatform();
        using var notifications = new Win32Notifications(platform);
        var shown = new Events();
        var withdrawn = new Events();
        var fromCom = new Events();
        _ = notifications.Track(shown);
        IPlatformNotification second = notifications.Track(withdrawn);
        _ = notifications.Track(fromCom);
        second.Withdraw();

        // The class object hands out the callback, as COM asks it to for the notification centre.
        void* factory = Win32Notifications.ActivationServer.Factory;
        void* callback = null;
        Guid iid = NotificationIids.INotificationActivationCallback;
        Assert.AreEqual(0, ((delegate* unmanaged[Stdcall]<void*, void*, Guid*, void**, int>)Com.Slot(factory, NotificationSlots.IClassFactory_CreateInstance))(factory, null, &iid, &callback));
        Assert.IsTrue(callback != null);
        Guid other = NotificationIids.IClassFactory;
        void* none = null;
        Assert.AreEqual(NotificationConstants.E_NOINTERFACE, ((delegate* unmanaged[Stdcall]<void*, void*, Guid*, void**, int>)Com.Slot(factory, NotificationSlots.IClassFactory_CreateInstance))(factory, null, &other, &none));

        string otherGroup = notifications.Group == "f0000000" ? "f0000001" : "f0000000";
        Deliver(callback, Win32Notifications.Launch(otherGroup, "1"));
        Assert.AreEqual(0, shown.Activations, "another run's toast");
        Deliver(callback, Win32Notifications.Launch(notifications.Group, "2")); // Withdrawn.
        Deliver(callback, Win32Notifications.Launch(notifications.Group, "1"));
        Deliver(callback, Win32Notifications.Launch(notifications.Group, "1"));
        Assert.AreEqual(1, shown.Activations, "called on the UI thread (a single-threaded apartment's): run at once, once");
        Assert.AreEqual(0, withdrawn.Activations);

        // From a thread of COM's: posted to the UI thread, and the call returns once it has run there, while the
        // notification platform still lets the process take the foreground.
        int seenOnReturn = -1;
        int ranOn = -1;
        fromCom.Ran = () => ranOn = Environment.CurrentManagedThreadId;
        int uiThread = Environment.CurrentManagedThreadId;
        nint callbackPointer = (nint)callback;
        platform.Run(() => Task.Run(() =>
        {
            Deliver((void*)callbackPointer, Win32Notifications.Launch(notifications.Group, "3"));
            seenOnReturn = fromCom.Activations;
            platform.Post(platform.Quit);
        }));
        Assert.AreEqual(1, seenOnReturn, "run before the call returned");
        Assert.AreEqual(uiThread, ranOn, "on the UI thread");
        Assert.AreEqual(0, notifications.ShownCount);
    }

    [TestMethod]
    public void ThePictureAndTheButtonsAreInTheToastAndTheSystemReadsThem()
    {
        string launch = Win32Notifications.Launch("f1234567", "7");
        string xml = Win32Notifications.ToastXml("Title", "Body", launch, @"C:\A folder\picture.png", "A \"view\"",
            [new NotificationButton("Open & read"), new NotificationButton("Mute")]);
        StringAssert.Contains(xml, "<image src=\"file:///C:/A%20folder/picture.png\" alt=\"A &quot;view&quot;\"/></binding>");
        StringAssert.Contains(xml, "<actions><action content=\"Open &amp; read\" arguments=\"fuju:f1234567:7:0\"/><action content=\"Mute\" arguments=\"fuju:f1234567:7:1\"/></actions></toast>");

        nint cookie;
        Ole32.CoIncrementMTAUsage(&cookie);
        void* factory = Win32Notifications.CreateToastFactory();
        void* toast = null;
        try
        {
            toast = Win32Notifications.CreateToast(xml, "7", "f1234567", factory);
            Assert.IsTrue(toast != null, "well-formed");
        }
        finally
        {
            Com.Release(toast);
            Com.Release(factory);
        }
    }

    [TestMethod]
    public void AButtonRunsItsActionOnceInPlaceOfTheActivation()
    {
        using var platform = new WindowsPlatform();
        using var notifications = new Win32Notifications(platform);
        var events = new Events();
        _ = notifications.Track(events);
        string launch = Win32Notifications.Launch(notifications.Group, "1");
        notifications.OnActivated(launch + ":x");
        Assert.AreEqual(-1, events.Button, "no button's arguments");
        notifications.OnActivated(Win32Notifications.ButtonArguments(launch, 1));
        Assert.AreEqual(1, events.Button);
        notifications.OnActivated(Win32Notifications.ButtonArguments(launch, 0));
        notifications.OnActivated(launch);
        Assert.AreEqual(1, events.Button, "answered once");
        Assert.AreEqual(0, events.Activations);
    }

    [TestMethod]
    public void PicturesOfEarlierRunsAreDeletedAndTheFolderOnceItIsEmpty()
    {
        string folder = Path.Combine(Path.GetTempPath(), "notification-images-" + Environment.ProcessId);
        try
        {
            NotificationImageFile image = NotificationImageFile.Write(folder, new DecodedImage(1, 1, 1, 1, [new ImageFrame([255, 0, 0, 255], 0)]));
            string earlier = Path.Combine(folder, "000000000000-1.png");
            File.WriteAllBytes(earlier, [1]);

            Win32Notifications.DeleteImages(folder, earlierRunsOnly: true);
            Assert.IsFalse(File.Exists(earlier));
            Assert.IsTrue(File.Exists(image.Path), "this run's stays");

            Win32Notifications.DeleteImages(folder, earlierRunsOnly: false);
            Assert.IsFalse(Directory.Exists(folder));
            image.Dispose(); // Gone already: nothing happens.
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>Calls <c>INotificationActivationCallback::Activate</c> as the notification centre does.</summary>
    private static void Deliver(void* callback, string arguments)
    {
        var activate = (delegate* unmanaged[Stdcall]<void*, char*, char*, void*, uint, int>)Com.Slot(callback, NotificationSlots.INotificationActivationCallback_Activate);
        fixed (char* args = arguments)
            Assert.AreEqual(0, activate(callback, null, args, null, 0));
    }
}
