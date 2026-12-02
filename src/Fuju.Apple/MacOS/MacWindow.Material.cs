using Fuju.Apple.Interop;
using Fuju.Platform;

namespace Fuju.Apple.MacOS;

/// <summary>System materials behind a popup's content (<see cref="IPlatformWindow.SetMaterial"/>).</summary>
/// <remarks>
/// <para>
/// <b>The view.</b> The popup reads only <see cref="Backdrop.MacOS"/>. The first request puts a plain container view in
/// the panel as its content view, with the material's view and the Metal view above it: an <c>NSVisualEffectView</c>
/// with the stated material and blending mode, always active (a popup's panel never becomes key), its layer's corner
/// radius clipping it to the shape; or, for Liquid Glass, an <c>NSGlassEffectView</c> with the stated style and tint and
/// the shape's corner radius, with no content view of its own. The view takes the requested rectangle (kept at its
/// distance from the top as the panel resizes), the request's appearance (Aqua or Dark Aqua: the content's theme, not
/// the system's) and the request's opacity as its alpha. A solid request hides it. Changes are made in a
/// <c>CATransaction</c> without implicit animations, before the frame that presents the content.
/// </para>
/// <para>
/// <b>Support.</b> For a window, <see cref="MaterialSupport.Full"/> when a macOS material is stated (AppKit handles reduce
/// transparency itself there). For a popup, <see cref="MaterialSupport.Full"/> when one is stated,
/// <see cref="MaterialSupport.None"/> while
/// "Reduce transparency" is on (<c>accessibilityDisplayShouldReduceTransparency</c>), when AppKit would draw the
/// effect view as an opaque grey of its own instead of the core's fallback colour. A change of the setting arrives with
/// <c>NSWorkspaceAccessibilityDisplayOptionsDidChangeNotification</c>, which the appearance observer already follows;
/// every popup with a material is then told (<see cref="IWindowEvents.OnMaterialSupportChanged"/>).
/// </para>
/// <para>
/// <b>Corners.</b> A layer has one corner radius: unequal radii use the largest on every rounded corner
/// (<c>maskedCorners</c> leaves the square ones square). Fluent's presenters round all four corners alike.
/// </para>
/// </remarks>
internal sealed unsafe partial class MacWindow
{
    private const long EffectStateActive = 1;
    private const nuint AutoresizingMinYMargin = 8;

    private static List<MacWindow>? s_materialWindows; // Popups with an effect view, told when reduce transparency changes.

    private MaterialViews? _materialViews; // Reached from Dispose only through this abstract type.
    private nint _materialContainer;
    private nint _materialView;
    private bool _materialIsGlass;
    private MaterialRequest _appliedMaterial; // What the effect view shows; Material None before the first.

    private static class MaterialSel // Its own selectors: FeatureSel's static constructor would bring every window feature's (about 3 KB).
    {
        internal static readonly nint SetMaterial = ObjC.Sel("setMaterial:"u8);
        internal static readonly nint SetStyle = ObjC.Sel("setStyle:"u8);
        internal static readonly nint SetTintColor = ObjC.Sel("setTintColor:"u8);
        internal static readonly nint RemoveFromSuperview = ObjC.Sel("removeFromSuperview"u8);
        internal static readonly nint ColorWithSrgb = ObjC.Sel("colorWithSRGBRed:green:blue:alpha:"u8);
        internal static readonly nint SetBlendingMode = ObjC.Sel("setBlendingMode:"u8);
        internal static readonly nint SetState = ObjC.Sel("setState:"u8);
        internal static readonly nint SetAutoresizingMask = ObjC.Sel("setAutoresizingMask:"u8);
        internal static readonly nint AddSubview = ObjC.Sel("addSubview:"u8);
        internal static readonly nint SetAccessibilityElement = ObjC.Sel("setAccessibilityElement:"u8);
        internal static readonly nint SetFrame = ObjC.Sel("setFrame:"u8);
        internal static readonly nint SetHidden = ObjC.Sel("setHidden:"u8);
        internal static readonly nint SetAlphaValue = ObjC.Sel("setAlphaValue:"u8);
        internal static readonly nint SetAppearance = ObjC.Sel("setAppearance:"u8);
        internal static readonly nint AppearanceNamed = ObjC.Sel("appearanceNamed:"u8);
        internal static readonly nint SetCornerRadius = ObjC.Sel("setCornerRadius:"u8);
        internal static readonly nint SetMasksToBounds = ObjC.Sel("setMasksToBounds:"u8);
        internal static readonly nint SetMaskedCorners = ObjC.Sel("setMaskedCorners:"u8);
        internal static readonly nint Begin = ObjC.Sel("begin"u8);
        internal static readonly nint Commit = ObjC.Sel("commit"u8);
        internal static readonly nint SetDisableActions = ObjC.Sel("setDisableActions:"u8);
        internal static readonly nint SharedWorkspace = ObjC.Sel("sharedWorkspace"u8);
        internal static readonly nint ShouldReduceTransparency = ObjC.Sel("accessibilityDisplayShouldReduceTransparency"u8);
    }

    /// <summary>The effect view behind the content, for tests; zero before the first request.</summary>
    internal nint MaterialView => _materialView;

    /// <inheritdoc />
    public MaterialSupport GetMaterialSupport(in Backdrop backdrop)
    {
        if (backdrop.MacOS.Kind == MacBackdropKind.None)
            return MaterialSupport.None;
        return _popupRole is { } role ? role.MaterialSupport() : MaterialSupport.Full;
    }

    private MaterialSupport PopupMaterialSupport()
    {
        if (_popupRequest.Opaque)
            return MaterialSupport.None;
        nint workspace = Msg.Id(ObjC.Class("NSWorkspace"u8), MaterialSel.SharedWorkspace);
        return Msg.Bool(workspace, MaterialSel.ShouldReduceTransparency) != 0 ? MaterialSupport.None : MaterialSupport.Full;
    }

    /// <inheritdoc />
    public void SetMaterial(in MaterialRequest request)
    {
        if (_closed || _popupOwner is null)
            return;
        MacBackdrop mac = request.Backdrop.MacOS;
        if (mac.Kind == MacBackdropKind.None)
        {
            if (_materialView != 0)
                Msg.Void(_materialView, MaterialSel.SetHidden, (byte)1);
            return;
        }

        nint transaction = ObjC.Class("CATransaction"u8);
        Msg.Void(transaction, MaterialSel.Begin);
        Msg.Void(transaction, MaterialSel.SetDisableActions, (byte)1);
        bool glass = mac.Kind == MacBackdropKind.Glass;
        if (_materialView == 0)
            CreateMaterialView(glass);
        else if (glass != _materialIsGlass)
            ReplaceMaterialView(glass);

        nint view = _materialView;
        Rect b = request.Bounds;
        double height = Msg.Rect(_materialContainer, AppKit.Sel.Bounds).Size.Height;
        Msg.Void(view, MaterialSel.SetFrame, new CGRect(b.X, height - b.Y - b.Height, b.Width, b.Height));
        Msg.Void(view, MaterialSel.SetAlphaValue, (double)Math.Clamp(request.Opacity, 0, 1));

        // The rest changes rarely (theme, presenter): only the frame and alpha are set each frame of an entrance.
        MaterialRequest last = _appliedMaterial;
        if (mac != last.Backdrop.MacOS || request.IsDark != last.IsDark || request.Radii != last.Radii)
        {
            nint name = Foundation.NewString(request.IsDark ? "NSAppearanceNameDarkAqua" : "NSAppearanceNameAqua");
            Msg.Void(view, MaterialSel.SetAppearance, Msg.Id(ObjC.Class("NSAppearance"u8), MaterialSel.AppearanceNamed, name));
            ObjC.Release(name);

            CornerRadii r = request.Radii;
            float radius = MathF.Max(MathF.Max(r.TopLeft, r.TopRight), MathF.Max(r.BottomLeft, r.BottomRight));
            if (glass)
            {
                Msg.Void(view, MaterialSel.SetStyle, (long)mac.GlassStyle);
                Msg.Void(view, MaterialSel.SetTintColor, mac.GlassTint is { } tint
                    ? Msg.Id(ObjC.Class("NSColor"u8), MaterialSel.ColorWithSrgb, (double)tint.R, (double)tint.G, (double)tint.B, (double)tint.A)
                    : 0);
                Msg.Void(view, MaterialSel.SetCornerRadius, (double)radius); // NSGlassEffectView.cornerRadius: all corners.
            }
            else
            {
                Msg.Void(view, MaterialSel.SetMaterial, (long)mac.Material);
                Msg.Void(view, MaterialSel.SetBlendingMode, (long)mac.Blending);
                nint layer = Msg.Id(view, AppKit.Sel.Layer);
                Msg.Void(layer, MaterialSel.SetCornerRadius, (double)radius);
                Msg.Void(layer, MaterialSel.SetMasksToBounds, (byte)1);

                // kCALayerMinXMinYCorner and friends, in the layer's own (bottom-up) coordinates: MinY is the bottom.
                nuint corners = (r.BottomLeft > 0 ? 1u : 0u) | (r.BottomRight > 0 ? 2u : 0u) | (r.TopLeft > 0 ? 4u : 0u) | (r.TopRight > 0 ? 8u : 0u);
                Msg.Void(layer, MaterialSel.SetMaskedCorners, corners);
            }
        }

        _appliedMaterial = request;
        Msg.Void(view, MaterialSel.SetHidden, (byte)0);
        Msg.Void(transaction, MaterialSel.Commit);
    }

    /// <summary>A new material view of the kind asked for, not accessible to assistive technologies.</summary>
    private static nint NewMaterialView(bool glass)
    {
        nint view = Msg.Id(Msg.Id(ObjC.Class(glass ? "NSGlassEffectView"u8 : "NSVisualEffectView"u8), Foundation.Sel.Alloc), AppKit.Sel.InitWithFrame, default(CGRect));
        if (!glass)
        {
            Msg.Void(view, MaterialSel.SetState, EffectStateActive);
            Msg.Void(view, AppKit.Sel.SetWantsLayer, (byte)1);
        }

        Msg.Void(view, MaterialSel.SetAutoresizingMask, AutoresizingMinYMargin);
        Msg.Void(view, MaterialSel.SetAccessibilityElement, (byte)0);
        return view;
    }

    /// <summary>The kind changed (vibrancy and glass): a new view in the old one's place, below the Metal view.</summary>
    private void ReplaceMaterialView(bool glass)
    {
        Msg.Void(_materialView, MaterialSel.RemoveFromSuperview);
        ObjC.Release(_materialView);
        _materialView = NewMaterialView(glass);
        _materialIsGlass = glass;
        Msg.Void(_materialContainer, MaterialSel.AddSubview, _materialView);
        ObjC.Retain(_view); // Back on top.
        Msg.Void(_view, MaterialSel.RemoveFromSuperview);
        Msg.Void(_materialContainer, MaterialSel.AddSubview, _view);
        ObjC.Release(_view);
        _appliedMaterial = default;
    }

    /// <summary>Puts a container behind the Metal view and the effect view in it, below the Metal view.</summary>
    private void CreateMaterialView(bool glass)
    {
        CGRect bounds = Msg.Rect(_view, AppKit.Sel.Bounds);
        _materialContainer = Msg.Id(Msg.Id(ObjC.Class("NSView"u8), Foundation.Sel.Alloc), AppKit.Sel.InitWithFrame, bounds);
        _materialView = NewMaterialView(glass);
        _materialIsGlass = glass;

        // Neither is anything to assistive technologies (the popup's own view answers them), and the Metal view, above
        // both and as large as the container, takes every hit.
        Msg.Void(_materialContainer, MaterialSel.SetAccessibilityElement, (byte)0);

        ObjC.Retain(_view);
        Msg.Void(_window, AppKit.Sel.SetContentView, _materialContainer);
        Msg.Void(_materialContainer, MaterialSel.AddSubview, _materialView);
        Msg.Void(_view, MaterialSel.SetAutoresizingMask, AutoresizingWidthAndHeight);
        Msg.Void(_materialContainer, MaterialSel.AddSubview, _view);
        ObjC.Release(_view);

        if (s_materialWindows is null)
        {
            s_materialWindows = [];
            MacAppearance.OptionsChanged += OnDisplayOptionsChanged;
        }

        s_materialWindows.Add(this);
        _materialViews = new EffectViews(this);
    }

    private abstract class MaterialViews
    {
        public abstract void Release(nint dispose);
    }

    private sealed class EffectViews(MacWindow window) : MaterialViews
    {
        public override void Release(nint dispose) => window.ReleaseMaterial(dispose);
    }

    /// <summary>A display option may have changed: every open popup with a material asks again.</summary>
    private static void OnDisplayOptionsChanged()
    {
        List<MacWindow> windows = s_materialWindows!;
        for (int i = windows.Count - 1; i >= 0; i--)
        {
            if (windows[i]._closed)
                windows.RemoveAt(i);
        }

        foreach (MacWindow window in windows.ToArray())
            window._events.OnMaterialSupportChanged();
    }

    /// <summary>Releases the material's views with the window (<paramref name="dispose"/>: release or autorelease).</summary>
    private void ReleaseMaterial(nint dispose)
    {
        s_materialWindows?.Remove(this);
        Msg.Id(_materialView, dispose);
        Msg.Id(_materialContainer, dispose);
        _materialView = 0;
        _materialContainer = 0;
        _materialViews = null;
    }
}
