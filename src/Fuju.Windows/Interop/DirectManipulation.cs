namespace Fuju.Windows.Interop;

/// <summary>
/// DirectManipulation (<c>directmanipulation.h</c>): the system component that recognises a precision touchpad's pans
/// and pinches. Only what the window's touchpad viewport calls (<c>Win32/Win32Window.Touchpad.cs</c>).
/// </summary>
internal static unsafe class DirectManipulation
{
    public static readonly Guid ClsidManager = new(0x54e211b6, 0x3650, 0x4f75, 0x83, 0x34, 0xfa, 0x35, 0x95, 0x98, 0xe1, 0xc5);
    public static readonly Guid IidManager = new(0xfbf5d3b4, 0x70c7, 0x4163, 0x93, 0x22, 0x5a, 0x6f, 0x66, 0x0d, 0x6f, 0xbc);
    public static readonly Guid IidUpdateManager = new(0xb0ae62fd, 0xbe34, 0x46e7, 0x9c, 0xaa, 0xd3, 0x61, 0xfa, 0xcb, 0xb9, 0xcc);
    public static readonly Guid IidViewport = new(0x28b85a3d, 0x60a0, 0x48bd, 0x9b, 0xa1, 0x5c, 0xe8, 0xd9, 0xea, 0x3a, 0x6d);
    public static readonly Guid IidViewportEventHandler = new(0x952121da, 0xd69f, 0x45f9, 0xb0, 0xf9, 0xf2, 0x39, 0x44, 0x32, 0x1a, 0x6d);

    // Slots, after IUnknown's three.
    public const int Manager_Activate = 3;
    public const int Manager_Deactivate = 4;
    public const int Manager_GetUpdateManager = 7;
    public const int Manager_CreateViewport = 8;
    public const int UpdateManager_Update = 5;
    public const int Viewport_Enable = 3;
    public const int Viewport_Disable = 4;
    public const int Viewport_SetContact = 5;
    public const int Viewport_SetViewportRect = 12;
    public const int Viewport_ZoomToRect = 13;
    public const int Viewport_SetViewportOptions = 19;
    public const int Viewport_ActivateConfiguration = 22;
    public const int Viewport_AddEventHandler = 25;
    public const int Viewport_RemoveEventHandler = 26;
    public const int Viewport_Stop = 29;
    public const int Viewport_Abandon = 30;
    public const int Content_GetContentTransform = 9;
    public const int ViewportEventHandler_OnViewportStatusChanged = 3;
    public const int ViewportEventHandler_OnViewportUpdated = 4;
    public const int ViewportEventHandler_OnContentUpdated = 5;
    public const int ViewportEventHandler_MethodCount = 6;

    // DIRECTMANIPULATION_STATUS.
    public const int StatusRunning = 3;
    public const int StatusInertia = 4;
    public const int StatusReady = 5;

    // DIRECTMANIPULATION_CONFIGURATION.
    public const int ConfigurationInteraction = 0x1;
    public const int ConfigurationTranslationX = 0x2;
    public const int ConfigurationTranslationY = 0x4;
    public const int ConfigurationScaling = 0x10;
    public const int ConfigurationTranslationInertia = 0x20;
    public const int ConfigurationRailsX = 0x100;
    public const int ConfigurationRailsY = 0x200;

    /// <summary><c>DIRECTMANIPULATION_VIEWPORT_OPTIONS_MANUALUPDATE</c>.</summary>
    public const int ViewportOptionsManualUpdate = 0x2;

    public static int Activate(void* manager, nint window) =>
        ((delegate* unmanaged[Stdcall]<void*, nint, int>)Com.Slot(manager, Manager_Activate))(manager, window);

    public static int Deactivate(void* manager, nint window) =>
        ((delegate* unmanaged[Stdcall]<void*, nint, int>)Com.Slot(manager, Manager_Deactivate))(manager, window);

    public static int GetUpdateManager(void* manager, Guid* iid, void** result) =>
        ((delegate* unmanaged[Stdcall]<void*, Guid*, void**, int>)Com.Slot(manager, Manager_GetUpdateManager))(manager, iid, result);

    public static int CreateViewport(void* manager, nint window, Guid* iid, void** result) =>
        ((delegate* unmanaged[Stdcall]<void*, void*, nint, Guid*, void**, int>)Com.Slot(manager, Manager_CreateViewport))(manager, null, window, iid, result);

    public static int Update(void* updateManager) =>
        ((delegate* unmanaged[Stdcall]<void*, void*, int>)Com.Slot(updateManager, UpdateManager_Update))(updateManager, null);

    public static int Enable(void* viewport) =>
        ((delegate* unmanaged[Stdcall]<void*, int>)Com.Slot(viewport, Viewport_Enable))(viewport);

    public static int Disable(void* viewport) =>
        ((delegate* unmanaged[Stdcall]<void*, int>)Com.Slot(viewport, Viewport_Disable))(viewport);

    public static int SetContact(void* viewport, uint pointerId) =>
        ((delegate* unmanaged[Stdcall]<void*, uint, int>)Com.Slot(viewport, Viewport_SetContact))(viewport, pointerId);

    public static int SetViewportRect(void* viewport, RECT* rect) =>
        ((delegate* unmanaged[Stdcall]<void*, RECT*, int>)Com.Slot(viewport, Viewport_SetViewportRect))(viewport, rect);

    public static int ZoomToRect(void* viewport, float left, float top, float right, float bottom, int animate) =>
        ((delegate* unmanaged[Stdcall]<void*, float, float, float, float, int, int>)Com.Slot(viewport, Viewport_ZoomToRect))(viewport, left, top, right, bottom, animate);

    public static int SetViewportOptions(void* viewport, int options) =>
        ((delegate* unmanaged[Stdcall]<void*, int, int>)Com.Slot(viewport, Viewport_SetViewportOptions))(viewport, options);

    public static int ActivateConfiguration(void* viewport, int configuration) =>
        ((delegate* unmanaged[Stdcall]<void*, int, int>)Com.Slot(viewport, Viewport_ActivateConfiguration))(viewport, configuration);

    public static int AddEventHandler(void* viewport, nint window, void* handler, uint* cookie) =>
        ((delegate* unmanaged[Stdcall]<void*, nint, void*, uint*, int>)Com.Slot(viewport, Viewport_AddEventHandler))(viewport, window, handler, cookie);

    public static int RemoveEventHandler(void* viewport, uint cookie) =>
        ((delegate* unmanaged[Stdcall]<void*, uint, int>)Com.Slot(viewport, Viewport_RemoveEventHandler))(viewport, cookie);

    public static int Stop(void* viewport) =>
        ((delegate* unmanaged[Stdcall]<void*, int>)Com.Slot(viewport, Viewport_Stop))(viewport);

    public static int Abandon(void* viewport) =>
        ((delegate* unmanaged[Stdcall]<void*, int>)Com.Slot(viewport, Viewport_Abandon))(viewport);

    /// <summary>The content's transform: six floats, of which the first is the scale and the last two the translation, in pixels.</summary>
    public static int GetContentTransform(void* content, float* matrix) =>
        ((delegate* unmanaged[Stdcall]<void*, float*, uint, int>)Com.Slot(content, Content_GetContentTransform))(content, matrix, 6);
}
