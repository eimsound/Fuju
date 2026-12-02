using System.Numerics;
using Fuju.Platform;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>System materials behind a popup's content (<see cref="IPlatformWindow.SetMaterial"/>): acrylic.</summary>
/// <remarks>
/// <para>
/// <b>Mechanism.</b> WinUI 3 gives a windowed menu its acrylic through a system visual that carries the brush of a
/// <c>DesktopAcrylicController</c>, clipped to the content's rounded corners and moved with the popup's animations
/// (<c>docs/design-notes/popup-system-backdrop.md</c>, <c>CPopup::ApplyRootRoundedCornerClipToSystemBackdrop</c>). That
/// controller belongs to the Windows App SDK; the window-level system backdrop (<c>DWMSBT_TRANSIENTWINDOW</c>) covers the
/// whole window, margin and all, and draws its inactive fallback on a window that is never activated, as a popup is.
/// So this does what the controller does inside the system compositor, with documented API: a
/// <c>Windows.UI.Composition</c> sprite visual in a desktop window target below the DirectComposition target the
/// renderer draws into, filled by an effect brush over <c>Compositor.CreateHostBackdropBrush</c> (enabled for a Win32
/// window by <c>DWMWA_USE_HOSTBACKDROPBRUSH</c>), clipped by a rounded <c>RectangleClip</c>, placed, sized and faded
/// from each request.
/// </para>
/// <para>
/// <b>Recipe.</b> WinUI's acrylic (<c>AcrylicBrush.cpp</c>) over the shell's host backdrop, which is already blurred
/// (WinUI 2 uses it "directly": no Gaussian blur stage): a luminosity blend with the tint colour at the luminosity
/// opacity, then a colour blend with the tint colour at the tint opacity, with WinUI's swapped D2D blend modes
/// (<c>COLOR</c> for the luminosity step, <c>LUMINOSITY</c> for the tint step). The 2 % noise texture is not drawn.
/// </para>
/// <para>
/// <b>Support.</b> <see cref="MaterialSupport.Full"/> for a popup with alpha while transparency effects are on
/// (<c>EnableTransparency</c> under <c>Themes\Personalize</c>, the setting <c>UISettings.AdvancedEffectsEnabled</c>
/// reports) and the battery saver is off (<c>SYSTEM_POWER_STATUS.SystemStatusFlag</c>), WinUI's material policy; else
/// <see cref="MaterialSupport.None"/>. A popup with a material asks the core again on <c>WM_SETTINGCHANGE</c>.
/// </para>
/// </remarks>
internal sealed unsafe partial class Win32Window
{
    private static bool s_compositionFailed; // Windows.UI.Composition failed once: no materials in this process.
    private MaterialPart? _materialPart;

    /// <summary>Whether the popup's material visual is shown, for tests.</summary>
    internal bool MaterialShown => _materialPart?.Shown ?? false;

    /// <summary>The last material request applied, for tests.</summary>
    internal MaterialRequest AppliedMaterial => _materialPart?.Request ?? default;

    /// <inheritdoc />
    public MaterialSupport GetMaterialSupport(in Backdrop backdrop)
    {
        WindowsMaterial material = backdrop.Windows.Material;
        if (material == WindowsMaterial.None)
            return MaterialSupport.None;
        if (_popupRole is { } role)
            return role.MaterialSupport(material);
        // DWM's own fallback covers the settings; where it refused the system backdrop there is none to show.
        return _surface is not null && !_systemBackdropRefused ? MaterialSupport.Full : MaterialSupport.None;
    }

    private MaterialSupport PopupMaterialSupport(WindowsMaterial material)
    {
        // Behind a popup only acrylic, WinUI's material for transient surfaces; Mica is for long-lived windows.
        if (material != WindowsMaterial.Acrylic || _popupRequest.Opaque || s_compositionFailed ||
            (_platform.ForcedFallbacks & SystemFallbacks.PopupMaterial) != 0)
            return MaterialSupport.None;
        return TransparencyEffectsOn() ? MaterialSupport.Full : MaterialSupport.None;
    }

    /// <summary>Whether the user's transparency effects are on and the battery saver is off.</summary>
    internal static bool TransparencyEffectsOn()
    {
        if (Advapi32.TryReadDword(Advapi32.HKEY_CURRENT_USER, "Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize\0",
                "EnableTransparency\0", out uint enabled) && enabled == 0)
            return false;
        Kernel32.SYSTEM_POWER_STATUS power = default;
        return Kernel32.GetSystemPowerStatus(&power) == 0 || (power.SystemStatusFlag & 1) == 0;
    }

    /// <inheritdoc />
    public void SetMaterial(in MaterialRequest request)
    {
        if (_closed || _popupOwner is null || _popupRequest.Opaque)
            return;
        try
        {
            if (_materialPart is null)
            {
                if (request.Backdrop.Windows.Material != WindowsMaterial.Acrylic || s_compositionFailed ||
                    (_platform.ForcedFallbacks & SystemFallbacks.PopupMaterial) != 0)
                    return;
                _materialPart = new HostBackdropMaterial(this);
            }

            _materialPart.Apply(request);
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            // The system compositor refused (no desktop session, an effect it cannot compile): no material from now
            // on, and the core paints the fallback colour.
            s_compositionFailed = true;
            _materialPart?.Release();
            _materialPart = null;
            _events.OnMaterialSupportChanged();
        }
    }

    private abstract class MaterialPart
    {
        public MaterialRequest Request;

        public abstract bool Shown { get; }

        public abstract void Apply(in MaterialRequest request);

        public abstract void Release();
    }

    /// <summary>The acrylic visual of one popup; see the remarks of this part.</summary>
    private sealed class HostBackdropMaterial : MaterialPart
    {
        private readonly Win32Window _window;
        private void* _target;   // IDesktopWindowTarget (as ICompositionTarget)
        private void* _sprite;   // ISpriteVisual
        private void* _visual;   // IVisual of the sprite
        private void* _clip;     // ICompositionClip
        private float _clipWidth, _clipHeight, _clipScale;
        private CornerRadii _clipRadii;
        private MaterialTint _tint;
        private bool _hasBrush;
        private bool _shown;

        public HostBackdropMaterial(Win32Window window)
        {
            _window = window;
            int on = 1;
            Com.Check(Dwmapi.DwmSetWindowAttribute(window._window, Dwmapi.DWMWA_USE_HOSTBACKDROPBRUSH, &on, sizeof(int)), "DwmSetWindowAttribute(DWMWA_USE_HOSTBACKDROPBRUSH)");

            void* compositor = SystemCompositor.Compositor;
            void* interop = Com.Query(compositor, CompositionIids.ICompositorDesktopInterop);
            if (interop == null)
                Com.Fail(Ole.E_NOINTERFACE, "QueryInterface(ICompositorDesktopInterop)"); // No desktop window targets: no material.
            void* desktopTarget = null;
            try
            {
                // Below the renderer's DirectComposition target, which is the window's topmost one.
                Com.Check(Composition.CreateDesktopWindowTarget(interop, window._window, topmost: false, &desktopTarget), "ICompositorDesktopInterop::CreateDesktopWindowTarget");
            }
            finally
            {
                Com.Release(interop);
            }

            _target = Com.Query(desktopTarget, CompositionIids.ICompositionTarget);
            Com.Release(desktopTarget);
            void* sprite = null;
            Com.Check(Composition.CallOut(compositor, CompositionSlots.ICompositor_CreateSpriteVisual, &sprite), "ICompositor::CreateSpriteVisual");
            _sprite = sprite;
            _visual = Com.Query(sprite, CompositionIids.IVisual);
            Com.Check(Composition.CallIn(_target, CompositionSlots.ICompositionTarget_put_Root, _visual), "ICompositionTarget::put_Root");
        }

        public override bool Shown => _shown;

        public override void Apply(in MaterialRequest request)
        {
            Request = request;
            if (request.Backdrop.Windows.Material != WindowsMaterial.Acrylic)
            {
                if (_shown)
                    Composition.PutBool(_visual, CompositionSlots.IVisual_put_IsVisible, false);
                _shown = false;
                return;
            }

            if (!_hasBrush || request.Tint != _tint)
            {
                SetBrush(request.Tint);
                _tint = request.Tint;
                _hasBrush = true;
            }

            float s = _window._scale;
            Rect b = request.Bounds;
            float width = b.Width * s, height = b.Height * s;
            Composition.PutVector3(_visual, CompositionSlots.IVisual_put_Offset, new Vector3(b.X * s, b.Y * s, 0));
            Composition.PutFloat(_visual, CompositionSlots.IVisual_put_Opacity, Math.Clamp(request.Opacity, 0, 1));

            // The size and the clip change only when the content resizes: an entrance moves and fades the visual.
            CornerRadii r = request.Radii;
            if (_clip == null || width != _clipWidth || height != _clipHeight || r != _clipRadii || s != _clipScale)
            {
                Composition.PutVector2(_visual, CompositionSlots.IVisual_put_Size, new Vector2(width, height));
                void* compositor7 = Com.Query(SystemCompositor.Compositor, CompositionIids.ICompositor7);
                if (compositor7 == null)
                    Com.Fail(Ole.E_NOINTERFACE, "QueryInterface(ICompositor7)"); // No rounded clips (before Windows 10 version 2004): no material.
                void* rectangle = null;
                try
                {
                    Com.Check(Composition.CreateRectangleClip(compositor7, 0, 0, width, height,
                        new Vector2(r.TopLeft * s), new Vector2(r.TopRight * s), new Vector2(r.BottomRight * s), new Vector2(r.BottomLeft * s), &rectangle),
                        "ICompositor7::CreateRectangleClip");
                }
                finally
                {
                    Com.Release(compositor7);
                }

                void* clip = Com.Query(rectangle, CompositionIids.ICompositionClip);
                Com.Release(rectangle);
                Composition.CallIn(_visual, CompositionSlots.IVisual_put_Clip, clip);
                Com.Release(ref _clip);
                _clip = clip;
                _clipWidth = width;
                _clipHeight = height;
                _clipRadii = r;
                _clipScale = s;
            }

            if (!_shown)
                Composition.PutBool(_visual, CompositionSlots.IVisual_put_IsVisible, true);
            _shown = true;
        }

        /// <summary>WinUI's acrylic effect over the host backdrop, as the sprite's brush.</summary>
        private void SetBrush(MaterialTint tint)
        {
            void* compositor = SystemCompositor.Compositor;
            Vector4 rgb = new(tint.TintColor.R, tint.TintColor.G, tint.TintColor.B, 0);
            void* backdrop = SystemCompositor.SourceParameter("Backdrop");
            void* luminosityColor = GraphicsEffects.Flood(rgb with { W = Math.Clamp(tint.LuminosityOpacity, 0, 1) });
            void* tintColor = GraphicsEffects.Flood(rgb with { W = MathF.Round(Math.Clamp(tint.TintOpacity, 0, 1) * 255) / 255 });

            // WinUI notes that BlendEffectMode's Color and Luminosity are swapped, and asks for Color to get a luminosity blend.
            void* luminosity = GraphicsEffects.Blend(CompositionConstants.D2D1_BLEND_MODE_COLOR, backdrop, luminosityColor);
            void* tinted = GraphicsEffects.Blend(CompositionConstants.D2D1_BLEND_MODE_LUMINOSITY, luminosity, tintColor);
            Com.Release(backdrop);
            Com.Release(luminosityColor);
            Com.Release(tintColor);
            Com.Release(luminosity);

            void* factory = null, effectBrush = null, hostBackdrop = null;
            void* compositor3 = Com.Query(compositor, CompositionIids.ICompositor3);
            nint name = WinRT.String("Backdrop");
            try
            {
                Com.Check(Composition.CallInOut(compositor, CompositionSlots.ICompositor_CreateEffectFactory, tinted, &factory), "ICompositor::CreateEffectFactory");
                Com.Check(Composition.CallOut(factory, CompositionSlots.ICompositionEffectFactory_CreateBrush, &effectBrush), "ICompositionEffectFactory::CreateBrush");
                Com.Check(Composition.CallOut(compositor3, CompositionSlots.ICompositor3_CreateHostBackdropBrush, &hostBackdrop), "ICompositor3::CreateHostBackdropBrush");
                void* source = Com.Query(hostBackdrop, CompositionIids.ICompositionBrush);
                Composition.SetSourceParameter(effectBrush, name, source);
                Com.Release(source);
                void* brush = Com.Query(effectBrush, CompositionIids.ICompositionBrush);
                Com.Check(Composition.CallIn(_sprite, CompositionSlots.ISpriteVisual_put_Brush, brush), "ISpriteVisual::put_Brush");
                Com.Release(brush);
            }
            finally
            {
                WinRT.WindowsDeleteString(name);
                Com.Release(tinted);
                Com.Release(factory);
                Com.Release(effectBrush);
                Com.Release(hostBackdrop);
                Com.Release(compositor3);
            }
        }

        public override void Release()
        {
            if (_target != null)
                Composition.CallIn(_target, CompositionSlots.ICompositionTarget_put_Root, null);
            Com.Release(ref _clip);
            Com.Release(ref _visual);
            Com.Release(ref _sprite);
            Com.Release(ref _target);
        }
    }
}
