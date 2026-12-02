using System.Runtime.CompilerServices;
using Fuju.Windows.Interop;
using static Fuju.Windows.Direct3D.Slots;

namespace Fuju.Windows.Direct3D;

/// <summary>
/// The surface of a window whose content has alpha: a composition swap chain shown through DirectComposition.
/// </summary>
/// <remarks>
/// <para>
/// A swap chain created for a window (<c>CreateSwapChainForHwnd</c>) cannot be transparent: the desktop window manager
/// ignores its alpha. A window that shows what is behind it (a popup with rounded corners and a shadow, a window over
/// Mica or Acrylic, a fully transparent window) is created with <c>WS_EX_NOREDIRECTIONBITMAP</c> and gets a swap chain
/// for composition instead (<c>CreateSwapChainForComposition</c>, premultiplied alpha, stretch scaling, which
/// composition swap chains require), set as the content of a DirectComposition visual that is the root of a target for
/// the window. The scene is drawn exactly as for an opaque window; the clear colour's alpha, already premultiplied by
/// the renderer, is what lets the background through.
/// </para>
/// <para>
/// The DirectComposition device is created on the Direct3D device's DXGI device, so it is created again with the swap
/// chain after a device loss (the renderer re-creates every surface of its own the same way; nothing here asks the core
/// to do anything).
/// </para>
/// </remarks>
public sealed unsafe partial class D3D11Renderer
{
    private readonly CompositionPart? _composition; // Only a transparent surface has one: what only it does, so others do not keep it.
    private IDCompositionDevice* _compositionDevice;
    private void* _compositionTarget;
    private IDCompositionVisual* _compositionVisual;

    /// <summary>Whether the surface is a composition swap chain whose alpha the desktop composes, for tests.</summary>
    internal bool IsTransparent => _composition is not null;

    /// <summary>
    /// Creates a renderer whose surface for <paramref name="window"/> has alpha: a composition swap chain shown through
    /// DirectComposition. The window must have been created with <c>WS_EX_NOREDIRECTIONBITMAP</c>.
    /// </summary>
    /// <remarks>
    /// Top-level windows use <paramref name="topmost"/> = <see langword="false"/> so DWM system backdrops (Mica/Acrylic)
    /// sit behind the swap chain while hosted Win32 child windows (such as WebView2) render above it; popups pass
    /// <see langword="true"/> so the swap chain stays above <c>Win32Window.Material</c>'s bottommost desktop target.
    /// </remarks>
    internal static D3D11Renderer ForTransparentWindow(nint window, PixelSize size, bool topmost = false)
    {
        if (window == 0)
            throw new ArgumentException("A window handle is required.", nameof(window));
        return new D3D11Renderer(D3D11Context.Shared, window, size, new CompositionSurface(topmost));
    }

    /// <summary>What a transparent surface does differently, called from code every renderer runs.</summary>
    private abstract class CompositionPart
    {
        public abstract void CreateSwapChain(D3D11Renderer renderer, ref DXGI_SWAP_CHAIN_DESC1 desc, void** swapChain);

        public abstract void Attach(D3D11Renderer renderer, IDXGISwapChain2* swapChain);

        public abstract void Release(D3D11Renderer renderer);
    }

    private sealed class CompositionSurface(bool topmost) : CompositionPart
    {
        public override void CreateSwapChain(D3D11Renderer renderer, ref DXGI_SWAP_CHAIN_DESC1 desc, void** swapChain) =>
            renderer.CreateCompositionSwapChain(ref desc, swapChain);

        public override void Attach(D3D11Renderer renderer, IDXGISwapChain2* swapChain) => renderer.AttachCompositionContent(swapChain, topmost);

        public override void Release(D3D11Renderer renderer) => renderer.ReleaseComposition();
    }

    private void CreateCompositionSwapChain(ref DXGI_SWAP_CHAIN_DESC1 desc, void** swapChain)
    {
        desc.AlphaMode = D3D.DXGI_ALPHA_MODE_PREMULTIPLIED;
        desc.Scaling = D3D.DXGI_SCALING_STRETCH;
        Com.Check(_context.Factory->CreateSwapChainForComposition(_context.Device, ref desc, swapChain), "IDXGIFactory2::CreateSwapChainForComposition");
    }

    /// <summary>Shows a new swap chain in the window: a DirectComposition device, target and visual on the current device.</summary>
    private void AttachCompositionContent(IDXGISwapChain2* swapChain, bool topmost)
    {
        ReleaseComposition();
        void* dxgiDevice = null;
        Guid dxgiIid = Iids.IDXGIDevice;
        Com.Check(Com.QueryInterface(_context.Device, &dxgiIid, &dxgiDevice), "QueryInterface(IDXGIDevice)");
        IDCompositionDevice* device = null;
        Guid deviceIid = Iids.IDCompositionDevice;
        int hr = DComp.DCompositionCreateDevice(dxgiDevice, &deviceIid, (void**)&device);
        Com.Release(dxgiDevice);
        Com.Check(hr, "DCompositionCreateDevice");
        _compositionDevice = device;

        void* target = null;
        Com.Check(device->CreateTargetForHwnd(_window, topmost ? 1 : 0, &target), "IDCompositionDevice::CreateTargetForHwnd");
        _compositionTarget = target;
        IDCompositionVisual* visual = null;
        Com.Check(device->CreateVisual(&visual), "IDCompositionDevice::CreateVisual");
        _compositionVisual = visual;
        Com.Check(visual->SetContent(swapChain), "IDCompositionVisual::SetContent");
        Com.Check(((IDCompositionTarget*)target)->SetRoot(visual), "IDCompositionTarget::SetRoot");
        Com.Check(device->Commit(), "IDCompositionDevice::Commit");
    }

    private void ReleaseComposition()
    {
        if (_compositionTarget != null)
            ((IDCompositionTarget*)_compositionTarget)->SetRoot(null);
        Com.Release(ref _compositionVisual);
        Com.Release(ref _compositionTarget);
        if (_compositionDevice != null)
            _compositionDevice->Commit();
        Com.Release(ref _compositionDevice);
    }
}

/// <summary><c>IDCompositionDevice</c>.</summary>
internal unsafe struct IDCompositionDevice
{
    public void** Vtbl;

    private IDCompositionDevice* This => (IDCompositionDevice*)Unsafe.AsPointer(ref this);

    public int Commit() => ((delegate* unmanaged[Stdcall]<IDCompositionDevice*, int>)Vtbl[IDCompositionDevice_Commit])(This);

    /// <summary>The target of a window; <paramref name="topmost"/> is a BOOL: above the window's own (absent) content.</summary>
    public int CreateTargetForHwnd(nint window, int topmost, void** target) =>
        ((delegate* unmanaged[Stdcall]<IDCompositionDevice*, nint, int, void**, int>)Vtbl[IDCompositionDevice_CreateTargetForHwnd])(This, window, topmost, target);

    public int CreateVisual(IDCompositionVisual** visual) =>
        ((delegate* unmanaged[Stdcall]<IDCompositionDevice*, IDCompositionVisual**, int>)Vtbl[IDCompositionDevice_CreateVisual])(This, visual);
}

/// <summary><c>IDCompositionTarget</c>.</summary>
internal unsafe struct IDCompositionTarget
{
    public void** Vtbl;

    private IDCompositionTarget* This => (IDCompositionTarget*)Unsafe.AsPointer(ref this);

    public int SetRoot(IDCompositionVisual* visual) =>
        ((delegate* unmanaged[Stdcall]<IDCompositionTarget*, IDCompositionVisual*, int>)Vtbl[IDCompositionTarget_SetRoot])(This, visual);
}

/// <summary><c>IDCompositionVisual</c>.</summary>
internal unsafe struct IDCompositionVisual
{
    public void** Vtbl;

    private IDCompositionVisual* This => (IDCompositionVisual*)Unsafe.AsPointer(ref this);

    public int SetContent(void* content) =>
        ((delegate* unmanaged[Stdcall]<IDCompositionVisual*, void*, int>)Vtbl[IDCompositionVisual_SetContent])(This, content);
}
