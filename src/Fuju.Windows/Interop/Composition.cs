using System.Numerics;
using System.Runtime.InteropServices;

namespace Fuju.Windows.Interop;

/// <summary>
/// The part of <c>Windows.UI.Composition</c> the popup material uses, called through vtables: the compositor of the UI
/// thread, a window's desktop target, sprite visuals, rounded rectangle clips, effect brushes and the host backdrop
/// brush. The slots, ids and constants are in <see cref="CompositionSlots"/>, <see cref="CompositionIids"/>,
/// <see cref="CompositionGuids"/> and <see cref="CompositionConstants"/>, with the SDK headers' values.
/// </summary>
internal static unsafe class Composition
{
    internal static int Call(void* obj, int slot) =>
        ((delegate* unmanaged[Stdcall]<void*, int>)Com.Slot(obj, slot))(obj);

    internal static int CallOut(void* obj, int slot, void** result) =>
        ((delegate* unmanaged[Stdcall]<void*, void**, int>)Com.Slot(obj, slot))(obj, result);

    internal static int CallIn(void* obj, int slot, void* value) =>
        ((delegate* unmanaged[Stdcall]<void*, void*, int>)Com.Slot(obj, slot))(obj, value);

    internal static int CallInOut(void* obj, int slot, void* value, void** result) =>
        ((delegate* unmanaged[Stdcall]<void*, void*, void**, int>)Com.Slot(obj, slot))(obj, value, result);

    internal static int PutBool(void* obj, int slot, bool value) =>
        ((delegate* unmanaged[Stdcall]<void*, byte, int>)Com.Slot(obj, slot))(obj, value ? (byte)1 : (byte)0);

    internal static int PutFloat(void* obj, int slot, float value) =>
        ((delegate* unmanaged[Stdcall]<void*, float, int>)Com.Slot(obj, slot))(obj, value);

    internal static int PutVector2(void* obj, int slot, Vector2 value) =>
        ((delegate* unmanaged[Stdcall]<void*, Vector2, int>)Com.Slot(obj, slot))(obj, value);

    internal static int PutVector3(void* obj, int slot, Vector3 value) =>
        ((delegate* unmanaged[Stdcall]<void*, Vector3, int>)Com.Slot(obj, slot))(obj, value);

    /// <summary><c>ICompositor::CreateColorBrushWithColor</c>; <paramref name="argb"/> holds the bytes of a <c>Windows.UI.Color</c>: A, R, G, B.</summary>
    internal static int CreateColorBrush(void* compositor, UIColor argb, void** brush) =>
        ((delegate* unmanaged[Stdcall]<void*, UIColor, void**, int>)Com.Slot(compositor, CompositionSlots.ICompositor_CreateColorBrushWithColor))(compositor, argb, brush);

    internal static int CreateDesktopWindowTarget(void* interop, nint window, bool topmost, void** target) =>
        ((delegate* unmanaged[Stdcall]<void*, nint, int, void**, int>)Com.Slot(interop, CompositionSlots.ICompositorDesktopInterop_CreateDesktopWindowTarget))(interop, window, topmost ? 1 : 0, target);

    internal static int CreateRectangleClip(void* compositor7, float left, float top, float right, float bottom,
        Vector2 topLeft, Vector2 topRight, Vector2 bottomRight, Vector2 bottomLeft, void** clip) =>
        ((delegate* unmanaged[Stdcall]<void*, float, float, float, float, Vector2, Vector2, Vector2, Vector2, void**, int>)
            Com.Slot(compositor7, CompositionSlots.ICompositor7_CreateRectangleClipWithSidesAndRadius))(compositor7, left, top, right, bottom, topLeft, topRight, bottomRight, bottomLeft, clip);

    internal static int SetSourceParameter(void* brush, nint name, void* source) =>
        ((delegate* unmanaged[Stdcall]<void*, nint, void*, int>)Com.Slot(brush, CompositionSlots.ICompositionEffectBrush_SetSourceParameter))(brush, name, source);
}

/// <summary><c>Windows.UI.Color</c> (<c>windows.ui.h</c>), straight alpha.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct UIColor
{
    public byte A;
    public byte R;
    public byte G;
    public byte B;
}

/// <summary>
/// The UI thread's <c>Windows.UI.Composition</c> compositor, created the first time a material is shown, with the
/// dispatcher queue it needs on the thread; both live as long as the process.
/// </summary>
internal static unsafe class SystemCompositor
{
    private static void* s_dispatcherQueueController;
    private static void* s_compositor;          // ICompositor
    private static void* s_propertyValues;      // IPropertyValueStatics
    private static void* s_sourceParameters;    // ICompositionEffectSourceParameterFactory

    /// <summary>The compositor (<c>ICompositor</c>); not AddRef'd.</summary>
    public static void* Compositor
    {
        get
        {
            if (s_compositor == null)
                Create();
            return s_compositor;
        }
    }

    /// <summary><c>IPropertyValueStatics</c>, for effect properties; not AddRef'd.</summary>
    public static void* PropertyValues => s_propertyValues;

    private static void Create()
    {
        if (s_dispatcherQueueController == null)
        {
            void* controller = null;
            var options = new WinRT.DispatcherQueueOptions { Size = (uint)sizeof(WinRT.DispatcherQueueOptions), ThreadType = 2, ApartmentType = 0 };
            Com.Check(WinRT.CreateDispatcherQueueController(options, &controller), "CreateDispatcherQueueController");
            s_dispatcherQueueController = controller;
        }

        s_propertyValues = WinRT.Factory("Windows.Foundation.PropertyValue", CompositionIids.IPropertyValueStatics);
        s_sourceParameters = WinRT.Factory("Windows.UI.Composition.CompositionEffectSourceParameter", CompositionIids.ICompositionEffectSourceParameterFactory);
        s_compositor = WinRT.Activate("Windows.UI.Composition.Compositor", CompositionIids.ICompositor);
    }

    /// <summary>A named source parameter of an effect graph, as an <c>IGraphicsEffectSource</c> the caller releases.</summary>
    public static void* SourceParameter(string name)
    {
        _ = Compositor;
        nint hstring = WinRT.String(name);
        void* parameter = null;
        try
        {
            Com.Check(((delegate* unmanaged[Stdcall]<void*, nint, void**, int>)Com.Slot(s_sourceParameters, CompositionSlots.ICompositionEffectSourceParameterFactory_Create))(
                s_sourceParameters, hstring, &parameter), "CompositionEffectSourceParameter.Create");
        }
        finally
        {
            WinRT.WindowsDeleteString(hstring);
        }

        void* source = Com.Query(parameter, CompositionIids.IGraphicsEffectSource);
        Com.Release(parameter);
        return source;
    }
}

/// <summary>
/// Effect descriptions that <c>Windows.UI.Composition</c> compiles into an effect brush: native objects implementing
/// <c>IGraphicsEffect</c>, <c>IGraphicsEffectSource</c> and <c>IGraphicsEffectD2D1Interop</c> (as Win2D's effects do),
/// for D2D's flood and blend effects. Their data is unmanaged; they hold references to their sources.
/// </summary>
internal static unsafe class GraphicsEffects
{
    private const int E_NOINTERFACE = unchecked((int)0x80004002);
    private const int E_INVALIDARG = unchecked((int)0x80070057);
    private const int E_FAIL = unchecked((int)0x80004005);

    [StructLayout(LayoutKind.Sequential)]
    private struct Effect
    {
        public void** EffectVtable;   // IGraphicsEffect, which is also its IGraphicsEffectSource, IInspectable and IUnknown.
        public void** InteropVtable;  // IGraphicsEffectD2D1Interop.
        public int Count;
        public int IsBlend;
        public uint Mode;
        public Vector4 Color;
        public void* Background;      // Blend sources, AddRef'd IGraphicsEffectSource pointers.
        public void* Foreground;
    }

    private static void** s_effectVtable;
    private static void** s_interopVtable;

    /// <summary>A flood of one colour (<c>ColorSourceEffect</c>), straight alpha, components 0 to 1; one reference, the caller's.</summary>
    public static void* Flood(Vector4 color)
    {
        Effect* e = New();
        e->Color = color;
        return e;
    }

    /// <summary>A blend of <paramref name="foreground"/> over <paramref name="background"/> (<c>BlendEffect</c>); each source gains a reference.</summary>
    public static void* Blend(uint mode, void* background, void* foreground)
    {
        Effect* e = New();
        e->IsBlend = 1;
        e->Mode = mode;
        Com.AddRef(background);
        Com.AddRef(foreground);
        e->Background = background;
        e->Foreground = foreground;
        return e;
    }

    private static Effect* New()
    {
        if (s_effectVtable == null)
            CreateVtables();
        var e = (Effect*)NativeMemory.AllocZeroed((nuint)sizeof(Effect));
        e->EffectVtable = s_effectVtable;
        e->InteropVtable = s_interopVtable;
        e->Count = 1;
        return e;
    }

    private static void CreateVtables()
    {
        var effect = (void**)NativeMemory.Alloc((nuint)(8 * sizeof(void*)));
        effect[0] = (delegate* unmanaged[Stdcall]<Effect*, Guid*, void**, int>)&QueryInterface;
        effect[1] = (delegate* unmanaged[Stdcall]<Effect*, uint>)&AddRef;
        effect[2] = (delegate* unmanaged[Stdcall]<Effect*, uint>)&Release;
        effect[3] = (delegate* unmanaged[Stdcall]<Effect*, uint*, Guid**, int>)&GetIids;
        effect[4] = (delegate* unmanaged[Stdcall]<Effect*, nint*, int>)&GetRuntimeClassName;
        effect[5] = (delegate* unmanaged[Stdcall]<Effect*, int*, int>)&GetTrustLevel;
        effect[6] = (delegate* unmanaged[Stdcall]<Effect*, nint*, int>)&GetName;
        effect[7] = (delegate* unmanaged[Stdcall]<Effect*, nint, int>)&PutName;

        var interop = (void**)NativeMemory.Alloc((nuint)(9 * sizeof(void*)));
        interop[0] = (delegate* unmanaged[Stdcall]<void**, Guid*, void**, int>)&InteropQueryInterface;
        interop[1] = (delegate* unmanaged[Stdcall]<void**, uint>)&InteropAddRef;
        interop[2] = (delegate* unmanaged[Stdcall]<void**, uint>)&InteropRelease;
        interop[3] = (delegate* unmanaged[Stdcall]<void**, Guid*, int>)&GetEffectId;
        interop[4] = (delegate* unmanaged[Stdcall]<void**, char*, uint*, int*, int>)&GetNamedPropertyMapping;
        interop[5] = (delegate* unmanaged[Stdcall]<void**, uint*, int>)&GetPropertyCount;
        interop[6] = (delegate* unmanaged[Stdcall]<void**, uint, void**, int>)&GetProperty;
        interop[7] = (delegate* unmanaged[Stdcall]<void**, uint, void**, int>)&GetSource;
        interop[8] = (delegate* unmanaged[Stdcall]<void**, uint*, int>)&GetSourceCount;
        s_effectVtable = effect;
        s_interopVtable = interop;
    }

    private static Effect* FromInterop(void** self) => (Effect*)(self - 1);

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int QueryInterface(Effect* self, Guid* iid, void** result) => Query(self, iid, result);

    private static int Query(Effect* self, Guid* iid, void** result)
    {
        Guid id = *iid;
        if (id == CompositionIids.IUnknown || id == CompositionIids.IInspectable || id == CompositionIids.IGraphicsEffect || id == CompositionIids.IGraphicsEffectSource)
            *result = &self->EffectVtable;
        else if (id == CompositionIids.IGraphicsEffectD2D1Interop)
            *result = &self->InteropVtable;
        else
        {
            *result = null;
            return E_NOINTERFACE;
        }

        Interlocked.Increment(ref self->Count);
        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static uint AddRef(Effect* self) => (uint)Interlocked.Increment(ref self->Count);

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static uint Release(Effect* self) => Drop(self);

    private static uint Drop(Effect* self)
    {
        int count = Interlocked.Decrement(ref self->Count);
        if (count == 0)
        {
            Com.Release(self->Background);
            Com.Release(self->Foreground);
            NativeMemory.Free(self);
        }

        return (uint)count;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int GetIids(Effect* self, uint* count, Guid** iids)
    {
        *count = 0;
        *iids = null;
        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int GetRuntimeClassName(Effect* self, nint* name)
    {
        *name = 0;
        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int GetTrustLevel(Effect* self, int* level)
    {
        *level = 0; // BaseTrust
        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int GetName(Effect* self, nint* name)
    {
        *name = 0; // The empty string: the graph's properties are not animated by name.
        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int PutName(Effect* self, nint name) => 0;

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int InteropQueryInterface(void** self, Guid* iid, void** result) => Query(FromInterop(self), iid, result);

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static uint InteropAddRef(void** self) => (uint)Interlocked.Increment(ref FromInterop(self)->Count);

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static uint InteropRelease(void** self) => Drop(FromInterop(self));

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int GetEffectId(void** self, Guid* id)
    {
        *id = FromInterop(self)->IsBlend != 0 ? CompositionGuids.CLSID_D2D1Blend : CompositionGuids.CLSID_D2D1Flood;
        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int GetNamedPropertyMapping(void** self, char* name, uint* index, int* mapping) => E_INVALIDARG;

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int GetPropertyCount(void** self, uint* count)
    {
        *count = 1; // D2D1_FLOOD_PROP_COLOR or D2D1_BLEND_PROP_MODE.
        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int GetProperty(void** self, uint index, void** value)
    {
        *value = null;
        Effect* e = FromInterop(self);
        void* statics = SystemCompositor.PropertyValues;
        if (index != 0 || statics == null)
            return E_INVALIDARG;
        void* inspectable = null;
        int hr;
        if (e->IsBlend != 0)
        {
            hr = ((delegate* unmanaged[Stdcall]<void*, uint, void**, int>)Com.Slot(statics, CompositionSlots.IPropertyValueStatics_CreateUInt32))(statics, e->Mode, &inspectable);
        }
        else
        {
            // As Win2D's ColorSourceEffect: the colour as a Vector4 of 0-to-1 components (GRAPHICS_EFFECT_PROPERTY_MAPPING_COLOR_TO_VECTOR4).
            Vector4 color = e->Color;
            hr = ((delegate* unmanaged[Stdcall]<void*, uint, float*, void**, int>)Com.Slot(statics, CompositionSlots.IPropertyValueStatics_CreateSingleArray))(statics, 4, (float*)&color, &inspectable);
        }

        if (hr < 0)
            return hr;
        Guid iid = CompositionIids.IPropertyValue;
        hr = Com.QueryInterface(inspectable, &iid, value);
        Com.Release(inspectable);
        return hr;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int GetSource(void** self, uint index, void** source)
    {
        Effect* e = FromInterop(self);
        void* s = e->IsBlend == 0 ? null : index == 0 ? e->Background : index == 1 ? e->Foreground : null;
        *source = s;
        if (s == null)
            return E_INVALIDARG;
        Com.AddRef(s);
        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int GetSourceCount(void** self, uint* count)
    {
        *count = FromInterop(self)->IsBlend != 0 ? 2u : 0u;
        return 0;
    }
}

/// <summary>
/// Vtable slots from the Windows SDK's <c>windows.ui.composition.h</c>, <c>windows.ui.composition.interop.h</c> and
/// <c>windows.foundation.h</c> (10.0.26100); every runtime interface derives from <c>IInspectable</c>, whose six slots come first.
/// </summary>
internal static class CompositionSlots
{
    // ICompositor
    public const int ICompositor_CreateColorBrushWithColor = 8;
    public const int ICompositor_CreateContainerVisual = 9;
    public const int ICompositor_CreateEffectFactory = 11;
    public const int ICompositor_CreateSpriteVisual = 22;
    // ICompositor3
    public const int ICompositor3_CreateHostBackdropBrush = 6;
    // ICompositor7
    public const int ICompositor7_CreateRectangleClipWithSidesAndRadius = 10;
    // ICompositorDesktopInterop (IUnknown)
    public const int ICompositorDesktopInterop_CreateDesktopWindowTarget = 3;
    // ICompositionTarget
    public const int ICompositionTarget_put_Root = 7;
    // IVisual
    public const int IVisual_put_Clip = 15;
    public const int IVisual_put_IsVisible = 19;
    public const int IVisual_put_Offset = 21;
    public const int IVisual_put_Opacity = 23;
    public const int IVisual_put_Size = 36;
    // IContainerVisual
    public const int IContainerVisual_get_Children = 6;
    // IVisualCollection
    public const int IVisualCollection_InsertAtTop = 9;
    // ISpriteVisual
    public const int ISpriteVisual_put_Brush = 7;
    // ICompositionEffectFactory
    public const int ICompositionEffectFactory_CreateBrush = 6;
    // ICompositionEffectBrush
    public const int ICompositionEffectBrush_SetSourceParameter = 7;
    // ICompositionEffectSourceParameterFactory
    public const int ICompositionEffectSourceParameterFactory_Create = 6;
    // IPropertyValueStatics (windows.foundation.h)
    public const int IPropertyValueStatics_CreateUInt32 = 11;
    public const int IPropertyValueStatics_CreateSingleArray = 33;
}

/// <summary>Interface ids, named as the headers name the interfaces.</summary>
internal static class CompositionIids
{
    public static readonly Guid ICompositor = new(0xb403ca50, 0x7f8c, 0x4e83, 0x98, 0x5f, 0xcc, 0x45, 0x06, 0x00, 0x36, 0xd8);
    public static readonly Guid ICompositor3 = new(0xc9dd8ef0, 0x6eb1, 0x4e3c, 0xa6, 0x58, 0x67, 0x5d, 0x9c, 0x64, 0xd4, 0xab);
    public static readonly Guid ICompositor7 = new(0xd3483fad, 0x9a12, 0x53ba, 0xbf, 0xc8, 0x88, 0xb7, 0xff, 0x79, 0x77, 0xc6);
    public static readonly Guid ICompositorDesktopInterop = new(0x29e691fa, 0x4567, 0x4dca, 0xb3, 0x19, 0xd0, 0xf2, 0x07, 0xeb, 0x68, 0x07);
    public static readonly Guid ICompositionTarget = new(0xa1bea8ba, 0xd726, 0x4663, 0x81, 0x29, 0x6b, 0x5e, 0x79, 0x27, 0xff, 0xa6);
    public static readonly Guid IVisual = new(0x117e202d, 0xa859, 0x4c89, 0x87, 0x3b, 0xc2, 0xaa, 0x56, 0x67, 0x88, 0xe3);
    public static readonly Guid ICompositionBrush = new(0xab0d7608, 0x30c0, 0x40e9, 0xb5, 0x68, 0xb6, 0x0a, 0x6b, 0xd1, 0xfb, 0x46);
    public static readonly Guid ICompositionClip = new(0x1ccd2a52, 0xcfc7, 0x4ace, 0x99, 0x83, 0x14, 0x6b, 0xb8, 0xeb, 0x6a, 0x3c);
    public static readonly Guid ICompositionEffectSourceParameterFactory = new(0xb3d9f276, 0xaba3, 0x4724, 0xac, 0xf3, 0xd0, 0x39, 0x74, 0x64, 0xdb, 0x1c);
    public static readonly Guid IGraphicsEffect = new(0xcb51c0ce, 0x8fe6, 0x4636, 0xb2, 0x02, 0x86, 0x1f, 0xaa, 0x07, 0xd8, 0xf3);
    public static readonly Guid IGraphicsEffectSource = new(0x2d8f9ddc, 0x4339, 0x4eb9, 0x92, 0x16, 0xf9, 0xde, 0xb7, 0x56, 0x58, 0xa2);
    public static readonly Guid IGraphicsEffectD2D1Interop = new(0x2fc57384, 0xa068, 0x44d7, 0xa3, 0x31, 0x30, 0x98, 0x2f, 0xcf, 0x71, 0x77);
    public static readonly Guid IPropertyValueStatics = new(0x629bdbc8, 0xd932, 0x4ff4, 0x96, 0xb9, 0x8d, 0x96, 0xc5, 0xc1, 0xe8, 0x58);
    public static readonly Guid IPropertyValue = new(0x4bd682dd, 0x7554, 0x40e9, 0x9a, 0x9b, 0x82, 0x65, 0x4e, 0xde, 0x7e, 0x62);
    public static readonly Guid IUnknown = new(0x00000000, 0x0000, 0x0000, 0xc0, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x46);
    public static readonly Guid IInspectable = new(0xaf86e2e0, 0xb12d, 0x4c6a, 0x9c, 0x5a, 0xd7, 0xaa, 0x65, 0x10, 0x1e, 0x90);
}

/// <summary>D2D's flood (colour source) and blend effects (<c>d2d1effects.h</c>).</summary>
internal static class CompositionGuids
{
    public static readonly Guid CLSID_D2D1Flood = new(0x61c23c20, 0xae69, 0x4d8e, 0x94, 0xcf, 0x50, 0x07, 0x8d, 0xf6, 0x38, 0xf2);
    public static readonly Guid CLSID_D2D1Blend = new(0x81c5b77b, 0x13f8, 0x4cdd, 0xad, 0x20, 0xc8, 0x90, 0x54, 0x7a, 0xc6, 0x5d);
}

/// <summary>D2D effect properties and blend modes (<c>d2d1effects.h</c>).</summary>
internal static class CompositionConstants
{
    public const uint D2D1_FLOOD_PROP_COLOR = 0;
    public const uint D2D1_BLEND_PROP_MODE = 0;
    public const uint D2D1_BLEND_MODE_COLOR = 22;
    public const uint D2D1_BLEND_MODE_LUMINOSITY = 23;
}
