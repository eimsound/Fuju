using Fuju.Apple.Interop;

namespace Fuju.Apple;

/// <summary>
/// The location's permission: CoreLocation's authorisation, read from a <c>CLLocationManager</c> made on the main
/// thread, whose delegate hears every change (<c>locationManagerDidChangeAuthorization:</c>), the user's answer among
/// them. The same on macOS and iOS.
/// </summary>
/// <remarks>
/// The framework is opened when the permission is first read and its classes are found by name, and the delegate's
/// class is made at run time: an application that never reads the location's permission keeps none of this and is
/// not linked to CoreLocation, so nothing in it makes a store ask why it wants the location.
/// </remarks>
internal sealed unsafe class AppleLocationPermission : PermissionSource
{
    private static readonly nint s_authorizationStatus = ObjC.Sel("authorizationStatus"u8);
    private static readonly nint s_requestWhenInUse = ObjC.Sel("requestWhenInUseAuthorization"u8);
    private static readonly nint s_setDelegate = ObjC.Sel("setDelegate:"u8);
    private static readonly nint s_didChangeAuthorization = ObjC.Sel("locationManagerDidChangeAuthorization:"u8);

    internal const string CoreLocation = "/System/Library/Frameworks/CoreLocation.framework/CoreLocation";

    private static AppleLocationPermission? s_current; // The delegate's target: one manager per process.
    private static nint s_delegateClass;

    private readonly nint _manager;
    private readonly bool _declared;
    private PermissionStatus _status;
    private TaskCompletionSource<PermissionStatus>? _request;

    /// <param name="declared">Whether the application's Info.plist describes the use; without it the system does not ask.</param>
    /// <param name="settings">The settings page where the user changes the permission, where the platform has none of its own.</param>
    internal AppleLocationPermission(bool declared, Uri? settings)
    {
        LibSystem.LoadFramework(CoreLocation);
        _declared = declared;
        SettingsUri = settings;
        if (s_delegateClass == 0)
        {
            ObjC.ClassBuilder builder = ObjC.DefineClass(ObjC.Class("NSObject"u8), "FujuLocationAuthorizationDelegate"u8);
            builder.AddMethod(s_didChangeAuthorization, (delegate* unmanaged<nint, nint, nint, void>)&DidChangeAuthorization, "v@:@"u8);
            s_delegateClass = builder.Register();
        }

        s_current = this;
        _manager = Msg.Id(Msg.Id(ObjC.Class("CLLocationManager"u8), Foundation.Sel.Alloc), Foundation.Sel.Init);
        _status = ReadManager();
        nint handler = Msg.Id(Msg.Id(s_delegateClass, Foundation.Sel.Alloc), Foundation.Sel.Init);
        Msg.Void(_manager, s_setDelegate, handler); // Not retained by the manager; both live as long as the process.
    }

    /// <inheritdoc/>
    public override Uri? SettingsUri { get; }

    /// <inheritdoc/>
    public override PermissionStatus Query() => _status = ReadManager();

    private PermissionStatus ReadManager() => Read((int)Msg.Int(_manager, s_authorizationStatus), _declared);

    /// <summary>The status for a <c>CLAuthorizationStatus</c>; not determined is denied where the system would not ask.</summary>
    internal static PermissionStatus Read(int status, bool declared) => status switch
    {
        0 => declared ? PermissionStatus.NotDetermined : PermissionStatus.Denied,
        1 => PermissionStatus.Restricted,
        3 or 4 => PermissionStatus.Granted,
        _ => PermissionStatus.Denied,
    };

    /// <inheritdoc/>
    public override Task<PermissionStatus> RequestAsync()
    {
        PermissionStatus status = Query();
        if (status != PermissionStatus.NotDetermined)
            return Task.FromResult(status);
        if (_request is { } open)
            return open.Task;
        _request = new TaskCompletionSource<PermissionStatus>(TaskCreationOptions.RunContinuationsAsynchronously);
        Msg.Void(_manager, s_requestWhenInUse);
        return _request.Task;
    }

    /// <summary>The manager's status changed, or the manager has just been made; on the main thread.</summary>
    private void OnChanged()
    {
        PermissionStatus before = _status;
        PermissionStatus status = ReadManager();
        _status = status;
        if (status != PermissionStatus.NotDetermined && _request is { } request)
        {
            _request = null;
            request.TrySetResult(status);
        }

        if (status != before)
            NotifyChanged();
    }

    [System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void DidChangeAuthorization(nint self, nint cmd, nint manager)
    {
        try
        {
            s_current?.OnChanged();
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }
}
