using System.Runtime.InteropServices;

namespace Fuju.Windows.Interop;

/// <summary>
/// The functions toast notifications use besides the Windows Runtime's: the registry, the COM class object that
/// receives activations, and the executable's icon. All exist on Windows 10.
/// </summary>
internal static unsafe partial class NotificationApi
{
    [LibraryImport(Libraries.Ole32)]
    internal static partial int CoRegisterClassObject(Guid* classId, void* factory, uint context, uint flags, uint* cookie);

    [LibraryImport(Libraries.Ole32)]
    internal static partial int CoRevokeClassObject(uint cookie);

    /// <summary>Deletes a key with its values and subkeys. Returns a Win32 error code.</summary>
    [LibraryImport(Libraries.Advapi32)]
    internal static partial int RegDeleteTreeW(nint key, char* subKey);

    /// <summary>Extracts an icon of a file at a size: the low word of <paramref name="sizes"/> for the large icon.</summary>
    [LibraryImport(Libraries.Shell32)]
    internal static partial int SHDefExtractIconW(char* iconFile, int index, uint flags, nint* large, nint* small, uint sizes);
}

/// <summary>
/// Vtable slots from the Windows SDK's <c>windows.ui.notifications.h</c>, <c>windows.data.xml.dom.h</c>,
/// <c>notificationactivationcallback.h</c> and <c>unknwn.h</c> (10.0.26100); a runtime interface's six
/// <c>IInspectable</c> slots come first.
/// </summary>
internal static class NotificationSlots
{
    public const int IToastNotificationManagerStatics_CreateToastNotifierWithId = 7;
    public const int IToastNotificationManagerStatics2_get_History = 6;
    public const int IToastNotificationHistory_RemoveGroupedTagWithId = 8;
    public const int IToastNotificationHistory2_GetHistoryWithId = 7;
    public const int IToastNotificationVectorView_get_Size = 7;
    public const int IToastNotifier_Show = 6;
    public const int IToastNotifier_Hide = 7;
    public const int IToastNotifier_get_Setting = 8;
    public const int IToastNotificationFactory_CreateToastNotification = 6;
    public const int IToastNotification_get_Content = 6;
    public const int IToastNotification2_put_Tag = 6;
    public const int IToastNotification2_get_Tag = 7;
    public const int IToastNotification2_put_Group = 8;
    public const int IToastNotification2_get_Group = 9;
    public const int IXmlDocumentIO_LoadXml = 6;
    public const int IXmlNodeSerializer_GetXml = 6;
    public const int IClassFactory_CreateInstance = 3; // overload HRESULT(IUnknown*, REFIID, void**)
    public const int IClassFactory_LockServer = 4;
    public const int INotificationActivationCallback_Activate = 3;
}

/// <summary>Interface ids, named as the headers name the interfaces.</summary>
internal static class NotificationIids
{
    public static readonly Guid IToastNotificationManagerStatics = new(0x50ac103f, 0xd235, 0x4598, 0xbb, 0xef, 0x98, 0xfe, 0x4d, 0x1a, 0x3a, 0xd4);
    public static readonly Guid IToastNotificationManagerStatics2 = new(0x7ab93c52, 0x0e48, 0x4750, 0xba, 0x9d, 0x1a, 0x41, 0x13, 0x98, 0x18, 0x47);
    public static readonly Guid IToastNotificationHistory2 = new(0x3bc3d253, 0x2f31, 0x4092, 0x91, 0x29, 0x8a, 0xd5, 0xab, 0xf0, 0x67, 0xda);
    public static readonly Guid IToastNotificationFactory = new(0x04124b20, 0x82c6, 0x4229, 0xb1, 0x09, 0xfd, 0x9e, 0xd4, 0x66, 0x2b, 0x53);
    public static readonly Guid IToastNotification = new(0x997e2675, 0x059e, 0x4e60, 0x8b, 0x06, 0x17, 0x60, 0x91, 0x7c, 0x8b, 0x80);
    public static readonly Guid IToastNotification2 = new(0x9dfb9fd1, 0x143a, 0x490e, 0x90, 0xbf, 0xb9, 0xfb, 0xa7, 0x13, 0x2d, 0xe7);
    public static readonly Guid IXmlDocument = new(0xf7f3a506, 0x1e87, 0x42d6, 0xbc, 0xfb, 0xb8, 0xc8, 0x09, 0xfa, 0x54, 0x94);
    public static readonly Guid IXmlDocumentIO = new(0x6cd0e74e, 0xee65, 0x4489, 0x9e, 0xbf, 0xca, 0x43, 0xe8, 0x7b, 0xa6, 0x37);
    public static readonly Guid IXmlNodeSerializer = new(0x5cc5b382, 0xe6dd, 0x4991, 0xab, 0xef, 0x06, 0xd8, 0xd2, 0xe7, 0xbd, 0x0c);
    public static readonly Guid IClassFactory = new(0x00000001, 0x0000, 0x0000, 0xc0, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x46);
    public static readonly Guid INotificationActivationCallback = new(0x53e31837, 0x6600, 0x4a81, 0x93, 0x95, 0x75, 0xcf, 0xfe, 0x74, 0x6f, 0x94);
}

/// <summary>Constants from <c>wtypesbase.h</c>, <c>combaseapi.h</c>, <c>winnt.h</c>, <c>winerror.h</c>, <c>shellapi.h</c> and <c>windows.ui.notifications.h</c>, with the headers' names.</summary>
internal static class NotificationConstants
{
    public const uint CLSCTX_LOCAL_SERVER = 4;
    public const uint REGCLS_MULTIPLEUSE = 1;
    public const uint REG_SZ = 1;
    public const uint GENERIC_WRITE = 0x40000000;
    public const int CLASS_E_NOAGGREGATION = unchecked((int)0x80040110);
    public const int E_NOINTERFACE = unchecked((int)0x80004002);

    // NotificationSetting (windows.ui.notifications.h): whether the notifier may show toasts.
    public const int NotificationSetting_Enabled = 0;
    public const int NotificationSetting_DisabledForApplication = 1;
    public const int NotificationSetting_DisabledForUser = 2;
    public const int NotificationSetting_DisabledByGroupPolicy = 3;
    public const int NotificationSetting_DisabledByManifest = 4;
}
