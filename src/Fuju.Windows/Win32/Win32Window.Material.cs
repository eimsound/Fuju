using System.Numerics;
using Fuju.Platform;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>System materials behind a popup's content (<see cref="IPlatformWindow.SetMaterial"/>): acrylic.</summary>
/// <remarks>
/// <para>
/// <b>Mechanism.</b> WinUI 3 gives a windowed menu its acrylic through a system visual that carries the brush of a
/// <c>DesktopAcrylicController</c>, clipped to the content's rounded corners and moved with the popup's animations
/// (<c>CPopup::ApplyRootRoundedCornerClipToSystemBackdrop</c>). That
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
/// <b>First use.</b> The system compiles the effect after the visual is shown, without blocking and without saying when it
/// is done, and draws nothing for it meanwhile. A popup shown while that may be going on has a second sprite below the
/// acrylic, in the same shape, filled with the solid colour the content has without a material
/// (<see cref="MaterialRequest.Fallback"/>), so that text never stands on nothing; the acrylic covers it once it is there.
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

    /// <summary>
    /// How long after an acrylic brush is first made for a tint a popup keeps the solid colour below its acrylic. Ours:
    /// the system compiles a new effect in about a tenth of a second and says nothing when it has.
    /// </summary>
    private const long EffectCompileMilliseconds = 2000;

    private static MaterialTint[] s_preparedTints = [];
    private static long[] s_preparedAt = [];

    /// <summary>Whether the system may still be compiling the effect for a tint: it was first asked for a moment ago, or is now.</summary>
    private static bool MayBeCompiling(MaterialTint tint)
    {
        long now = Environment.TickCount64;
        for (int i = 0; i < s_preparedTints.Length; i++)
        {
            if (s_preparedTints[i] == tint)
                return now - s_preparedAt[i] < EffectCompileMilliseconds;
        }

        Array.Resize(ref s_preparedTints, s_preparedTints.Length + 1);
        Array.Resize(ref s_preparedAt, s_preparedAt.Length + 1);
        s_preparedTints[^1] = tint;
        s_preparedAt[^1] = now;
        return true;
    }

    /// <summary>The acrylic visual of one popup; see the remarks of this part.</summary>
    private sealed class HostBackdropMaterial : MaterialPart
    {
        private readonly Win32Window _window;
        private readonly Layer _acrylic;
        private void* _target;   // IDesktopWindowTarget (as ICompositionTarget)
        private Layer? _solid;   // The fallback colour below the acrylic while the system compiles the effect.
        private Color _solidColor;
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
            _acrylic = new Layer();
            Com.Check(Composition.CallIn(_target, CompositionSlots.ICompositionTarget_put_Root, _acrylic.Visual), "ICompositionTarget::put_Root");
        }

        public override bool Shown => _shown;

        public override void Apply(in MaterialRequest request)
        {
            Request = request;
            if (request.Backdrop.Windows.Material != WindowsMaterial.Acrylic)
            {
                if (_shown)
                {
                    _acrylic.Show(false);
                    _solid?.Show(false);
                }

                _shown = false;
                return;
            }

            if (!_hasBrush || request.Tint != _tint)
            {
                SetBrush(request.Tint);
                _tint = request.Tint;
                _hasBrush = true;
            }

            // The acrylic is opaque where it is drawn, so the colour below it goes unseen as soon as the effect is there.
            float scale = _window._scale;
            bool solid = MayBeCompiling(request.Tint);
            if (solid)
                PlaceSolid(request, scale);
            else
                _solid?.Show(false);
            _acrylic.Place(request, scale);
            _acrylic.Show(true);
            _shown = true;
        }

        /// <summary>Shows the fallback colour in the material's shape, below the acrylic.</summary>
        private void PlaceSolid(in MaterialRequest request, float scale)
        {
            // Opaque, as the core's own fallback fill is; a content without such a background gets the tint's colour.
            Color color = request.Fallback.A >= 1 ? request.Fallback : request.Tint.TintColor.WithAlpha(1);
            bool created = _solid is null;
            Layer layer = _solid ??= new Layer();
            if (created || color != _solidColor)
            {
                layer.SetColor(color);
                _solidColor = color;
            }

            layer.Place(request, scale);
            layer.Show(true);
            if (created)
                PutBelowAcrylic(layer);
        }

        /// <summary>Makes a container of the two layers the target's root, the acrylic on top.</summary>
        private void PutBelowAcrylic(Layer solid)
        {
            void* container = null, root = null, children = null;
            try
            {
                Com.Check(Composition.CallOut(SystemCompositor.Compositor, CompositionSlots.ICompositor_CreateContainerVisual, &container), "ICompositor::CreateContainerVisual");
                Com.Check(Composition.CallOut(container, CompositionSlots.IContainerVisual_get_Children, &children), "IContainerVisual::get_Children");
                root = Com.Query(container, CompositionIids.IVisual);

                // The container first: a visual has one parent, and the acrylic leaves the target's root for it.
                Com.Check(Composition.CallIn(_target, CompositionSlots.ICompositionTarget_put_Root, root), "ICompositionTarget::put_Root");
                Com.Check(Composition.CallIn(children, CompositionSlots.IVisualCollection_InsertAtTop, solid.Visual), "IVisualCollection::InsertAtTop");
                Com.Check(Composition.CallIn(children, CompositionSlots.IVisualCollection_InsertAtTop, _acrylic.Visual), "IVisualCollection::InsertAtTop");
            }
            finally
            {
                Com.Release(children);
                Com.Release(root);
                Com.Release(container); // The target keeps it.
            }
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
                Com.Check(Composition.CallIn(_acrylic.Sprite, CompositionSlots.ISpriteVisual_put_Brush, brush), "ISpriteVisual::put_Brush");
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
            _solid?.Release();
            _acrylic.Release();
            Com.Release(ref _target);
        }
    }

    /// <summary>A sprite visual in the shape of a material request.</summary>
    private sealed class Layer
    {
        private void* _sprite;   // ISpriteVisual
        private void* _visual;   // IVisual of the sprite
        private void* _clip;     // ICompositionClip
        private float _clipWidth, _clipHeight, _clipScale;
        private CornerRadii _clipRadii;
        private bool? _shown;

        public Layer()
        {
            void* sprite = null;
            Com.Check(Composition.CallOut(SystemCompositor.Compositor, CompositionSlots.ICompositor_CreateSpriteVisual, &sprite), "ICompositor::CreateSpriteVisual");
            _sprite = sprite;
            _visual = Com.Query(sprite, CompositionIids.IVisual);
        }

        public void* Sprite => _sprite;

        public void* Visual => _visual;

        public void Show(bool shown)
        {
            if (_shown == shown)
                return;
            Composition.PutBool(_visual, CompositionSlots.IVisual_put_IsVisible, shown);
            _shown = shown;
        }

        /// <summary>Fills the sprite with one colour.</summary>
        public void SetColor(Color color)
        {
            var c = new UIColor { A = Channel(color.A), R = Channel(color.R), G = Channel(color.G), B = Channel(color.B) };
            void* colorBrush = null;
            Com.Check(Composition.CreateColorBrush(SystemCompositor.Compositor, c, &colorBrush), "ICompositor::CreateColorBrushWithColor");
            void* brush = Com.Query(colorBrush, CompositionIids.ICompositionBrush);
            Com.Release(colorBrush);
            int hr = Composition.CallIn(_sprite, CompositionSlots.ISpriteVisual_put_Brush, brush);
            Com.Release(brush);
            Com.Check(hr, "ISpriteVisual::put_Brush");
        }

        private static byte Channel(float value) => (byte)MathF.Round(Math.Clamp(value, 0, 1) * 255);

        public void Place(in MaterialRequest request, float s)
        {
            Rect b = request.Bounds;
            float width = b.Width * s, height = b.Height * s;
            Composition.PutVector3(_visual, CompositionSlots.IVisual_put_Offset, new Vector3(b.X * s, b.Y * s, 0));
            Composition.PutFloat(_visual, CompositionSlots.IVisual_put_Opacity, Math.Clamp(request.Opacity, 0, 1));

            // The size and the clip change only when the content resizes: an entrance moves and fades the visual.
            CornerRadii r = request.Radii;
            if (_clip != null && width == _clipWidth && height == _clipHeight && r == _clipRadii && s == _clipScale)
                return;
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

        public void Release()
        {
            Com.Release(ref _clip);
            Com.Release(ref _visual);
            Com.Release(ref _sprite);
        }
    }
}
