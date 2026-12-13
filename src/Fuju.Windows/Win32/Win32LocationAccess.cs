using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>
/// The application's access to the location, for <see cref="SystemPermission.Location"/>: the one capability Windows
/// asks a desktop application about. The status is the application's own
/// (<c>AppCapability.Create("location").CheckAccess</c>), which tells an application the user has not answered for
/// from one they allowed; the question is <c>Geolocator.RequestAccessAsync</c>, which Windows shows once for an
/// application and answers from the settings afterwards.
/// </summary>
/// <remarks>
/// The classes are activated by name at run time. Where Windows has no <c>AppCapability</c> (before Windows 10 1809)
/// <see cref="Check"/> is <see langword="null"/> and the privacy settings' switches answer, as for the other
/// capabilities; where the question cannot be asked, the request answers the status.
/// </remarks>
internal static unsafe class Win32LocationAccess
{
    private const string AppCapabilityClass = "Windows.Security.Authorization.AppCapabilityAccess.AppCapability";
    private const string GeolocatorClass = "Windows.Devices.Geolocation.Geolocator";

    // Vtable slots from the Windows SDK's windows.security.authorization.appcapabilityaccess.h,
    // windows.devices.geolocation.h and windows.foundation.h (10.0.26100); IInspectable's six come first.
    private const int IAppCapabilityStatics_Create = 8;
    private const int IAppCapability_CheckAccess = 9;
    private const int IGeolocatorStatics_RequestAccessAsync = 6;
    private const int IAsyncOperation_put_Completed = 6;
    private const int IAsyncOperation_GetResults = 8;
    private const int IAsyncOperationCompletedHandler_Invoke = 3;

    // AppCapabilityAccessStatus.
    private const int AppCapabilityAccessStatus_DeniedBySystem = 0;
    private const int AppCapabilityAccessStatus_NotDeclaredByApp = 1;
    private const int AppCapabilityAccessStatus_DeniedByUser = 2;
    private const int AppCapabilityAccessStatus_UserPromptRequired = 3;
    private const int AppCapabilityAccessStatus_Allowed = 4;

    // GeolocationAccessStatus.
    private const int GeolocationAccessStatus_Allowed = 1;
    private const int GeolocationAccessStatus_Denied = 2;

    private static readonly Guid IAppCapabilityStatics = new(0x7c353e2a, 0x46ee, 0x44e5, 0xaf, 0x3d, 0x6a, 0xd3, 0xfc, 0x49, 0xbd, 0x22);
    private static readonly Guid IGeolocatorStatics = new(0x9a8e7571, 0x2df5, 0x4591, 0x9f, 0x87, 0xeb, 0x5f, 0xd8, 0x94, 0xe9, 0xb7);
    private static readonly Guid IAgileObject = new(0x94ea2b94, 0xe9cc, 0x49e0, 0xc0, 0xff, 0xee, 0x64, 0xca, 0x8f, 0x5b, 0x90);

    // AsyncOperationCompletedHandler<GeolocationAccessStatus>.
    private static readonly Guid CompletedHandler = new(0xf3524c93, 0xe5c7, 0x5b88, 0xbe, 0xdb, 0xd3, 0xe6, 0x37, 0xcf, 0xf2, 0x71);

    private static readonly void** s_handlerVtable = CreateHandlerVtable();

    /// <summary>
    /// The application's access to the location now, or <see langword="null"/> where Windows cannot say (no
    /// <c>AppCapability</c>): not determined until the user has answered Windows' question, denied where they refused
    /// or turned the location off, granted where they allowed it.
    /// </summary>
    internal static PermissionStatus? Check()
    {
        void* statics = null, capability = null;
        nint name = 0;
        try
        {
            if (!TryFactory(AppCapabilityClass, IAppCapabilityStatics, &statics))
                return null;
            name = WinRT.String("location");
            if (((delegate* unmanaged[Stdcall]<void*, nint, void**, int>)Com.Slot(statics, IAppCapabilityStatics_Create))(statics, name, &capability) < 0
                || capability == null)
                return null;
            int access;
            if (((delegate* unmanaged[Stdcall]<void*, int*, int>)Com.Slot(capability, IAppCapability_CheckAccess))(capability, &access) < 0)
                return null;
            return access switch
            {
                AppCapabilityAccessStatus_Allowed => PermissionStatus.Granted,
                AppCapabilityAccessStatus_UserPromptRequired => PermissionStatus.NotDetermined,
                AppCapabilityAccessStatus_DeniedBySystem or AppCapabilityAccessStatus_DeniedByUser or AppCapabilityAccessStatus_NotDeclaredByApp => PermissionStatus.Denied,
                _ => null,
            };
        }
        finally
        {
            if (name != 0)
                WinRT.WindowsDeleteString(name);
            Com.Release(capability);
            Com.Release(statics);
        }
    }

    /// <summary>
    /// Asks Windows for the location, which shows its question where the user has not answered; completes on the UI
    /// thread with the status afterwards. <see langword="null"/> where the question cannot be asked.
    /// </summary>
    /// <param name="platform">The platform whose UI thread this is.</param>
    /// <param name="status">Reads the status once Windows has answered; the answer itself decides only where that is undetermined.</param>
    internal static Task<PermissionStatus>? Request(WindowsPlatform platform, PermissionSource status)
    {
        void* statics = null, operation = null, handler = null;
        try
        {
            if (!TryFactory(GeolocatorClass, IGeolocatorStatics, &statics))
                return null;
            if (((delegate* unmanaged[Stdcall]<void*, void**, int>)Com.Slot(statics, IGeolocatorStatics_RequestAccessAsync))(statics, &operation) < 0
                || operation == null)
                return null;
            var pending = new Pending(platform, operation, status);
            operation = null; // The pending request's now.
            handler = ComObject.Create(s_handlerVtable, pending);
            if (((delegate* unmanaged[Stdcall]<void*, void*, int>)Com.Slot(pending.Operation, IAsyncOperation_put_Completed))(pending.Operation, handler) < 0)
            {
                pending.Abandon();
                return null;
            }

            return pending.Completion.Task;
        }
        finally
        {
            Com.Release(handler);
            Com.Release(operation);
            Com.Release(statics);
        }
    }

    // The Windows Runtime needs an apartment, which the UI thread may not have: as for notifications and images.
    private static bool TryFactory(string className, in Guid iid, void** factory)
    {
        const int RPC_E_CHANGED_MODE = unchecked((int)0x80010106);
        nint cookie;
        int hr = Ole32.CoIncrementMTAUsage(&cookie);
        if (hr < 0 && hr != RPC_E_CHANGED_MODE)
            return false;
        nint name = WinRT.String(className);
        Guid copy = iid;
        try
        {
            return WinRT.RoGetActivationFactory(name, &copy, factory) >= 0 && *factory != null;
        }
        finally
        {
            WinRT.WindowsDeleteString(name);
        }
    }

    /// <summary>A question Windows has not answered yet: the operation, and what completes when its handler runs.</summary>
    private sealed class Pending(WindowsPlatform platform, void* operation, PermissionSource status) : ComOwner(platform)
    {
        private int _answered;

        public void* Operation { get; private set; } = operation;

        public TaskCompletionSource<PermissionStatus> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>The handler ran, on whichever thread Windows chose: the answer is read on the UI thread.</summary>
        public void Answered()
        {
            if (Interlocked.Exchange(ref _answered, 1) == 0)
                Platform!.Post(Finish);
        }

        public void Abandon()
        {
            _answered = 1;
            Free();
        }

        private void Finish()
        {
            int access = 0;
            bool read = ((delegate* unmanaged[Stdcall]<void*, int*, int>)Com.Slot(Operation, IAsyncOperation_GetResults))(Operation, &access) >= 0;
            Free();
            PermissionStatus answer;
            try
            {
                answer = status.Query();
                if (read && answer == PermissionStatus.NotDetermined)
                {
                    answer = access switch
                    {
                        GeolocationAccessStatus_Allowed => PermissionStatus.Granted,
                        GeolocationAccessStatus_Denied => PermissionStatus.Denied,
                        _ => answer,
                    };
                }
            }
            catch (Exception e)
            {
                Completion.TrySetException(e);
                return;
            }

            Completion.TrySetResult(answer);
        }

        private void Free()
        {
            Com.Release(Operation); // And with it the handler, which keeps this object until then.
            Operation = null;
        }
    }

    private static void** CreateHandlerVtable()
    {
        void** table = ComObject.CreateVtable(typeof(Win32LocationAccess), 4);
        table[Com.IUnknown_QueryInterface] = (delegate* unmanaged[Stdcall]<void*, Guid*, void**, int>)&HandlerQueryInterface;
        table[IAsyncOperationCompletedHandler_Invoke] = (delegate* unmanaged[Stdcall]<void*, void*, int, int>)&HandlerInvoke;
        return table;
    }

    // Agile: Windows calls the handler on the thread the answer arrives on, without marshalling.
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int HandlerQueryInterface(void* self, Guid* iid, void** result) =>
        result != null && *iid == IAgileObject ? ComObject.Answer(self, iid, result, IAgileObject) : ComObject.Answer(self, iid, result, CompletedHandler);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int HandlerInvoke(void* self, void* operation, int asyncStatus)
    {
        try
        {
            ComObject.Owner<Pending>(self)?.Answered();
        }
        catch (Exception)
        {
            // Nothing may unwind into the Windows Runtime; a request whose answer cannot be posted stays open.
        }

        return 0;
    }
}
