extern alias ios;

using ios::CoreGraphics;
using ios::Foundation;
using Fuju.Platform;
using ios::ObjCRuntime;
using ios::UIKit;

namespace Fuju.iOS;

/// <summary>System materials behind a popup's content (<see cref="IPlatformWindow.SetMaterial"/>).</summary>
/// <remarks>
/// <para>
/// <b>The view.</b> The popup reads only <see cref="Backdrop.IOS"/>. The first request puts a view the size of the
/// popup's view, clipping to its bounds, just below it in the main window's view, with a <c>UIVisualEffectView</c> in it:
/// a <c>UIBlurEffect</c> of the stated style, or a <c>UIGlassEffect</c> of the stated style and tint. The effect view
/// takes the requested rectangle and corner radii (<c>cornerConfiguration</c>, each corner its own), the request's
/// appearance (the content's theme, not the system's) and the request's opacity as its alpha; it follows the popup's
/// view when the popup is placed again, and shows when the popup does, after its first frame. A solid request hides
/// it. Neither view takes touches or is anything to VoiceOver.
/// </para>
/// <para>
/// <b>Support.</b> <see cref="MaterialSupport.Full"/> for a popup that is not opaque when an iOS material is stated;
/// <see cref="MaterialSupport.None"/> while "Reduce Transparency" is on, when UIKit would draw the effect as an opaque
/// colour of its own instead of the core's fallback colour, and for Liquid Glass where the system has no
/// <c>UIGlassEffect</c> (looked for once). A change of the setting tells every popup that asked
/// (<see cref="IWindowEvents.OnMaterialSupportChanged"/>). The main window fills the screen and nothing of the system's
/// is behind it: its backdrop is <see cref="MaterialSupport.None"/>, the solid colour.
/// </para>
/// </remarks>
internal sealed partial class iOSWindow
{
    private static List<iOSWindow>? s_materialWindows; // Popups that asked for a material, told when Reduce Transparency changes.
    private static NSObject? s_transparencyObserver;
    private static int s_hasGlass; // 0 not looked for, 1 present, 2 absent.

    private PopupMaterialView? _material; // Reached from the window's own code only through this abstract type.

    /// <inheritdoc />
    public MaterialSupport GetMaterialSupport(in Backdrop backdrop)
    {
        IOSBackdropKind kind = backdrop.IOS.Kind;
        if (kind == IOSBackdropKind.None || _popupOwner is null || _popupRequest.Opaque || _closed)
            return MaterialSupport.None;
        WatchTransparency();
        if (kind == IOSBackdropKind.Glass && !HasGlass)
            return MaterialSupport.None;
        return UIAccessibility.IsReduceTransparencyEnabled ? MaterialSupport.None : MaterialSupport.Full;
    }

    /// <inheritdoc />
    public void SetMaterial(in MaterialRequest request)
    {
        if (_closed || _popupOwner is null)
            return;
        IOSBackdrop ios = request.Backdrop.IOS;
        if (ios.Kind == IOSBackdropKind.None || (ios.Kind == IOSBackdropKind.Glass && !HasGlass))
        {
            _material?.Hide();
            return;
        }

        (_material ??= new EffectView(this)).Apply(request);
    }

    /// <summary>Whether the system has Liquid Glass for views (<c>UIGlassEffect</c>).</summary>
    private static bool HasGlass
    {
        get
        {
            if (s_hasGlass == 0)
                s_hasGlass = (nint)Class.GetHandle("UIGlassEffect") != 0 ? 1 : 2;
            return s_hasGlass == 1;
        }
    }

    /// <summary>Puts this popup among those told when Reduce Transparency changes.</summary>
    private void WatchTransparency()
    {
        if (s_materialWindows is null)
        {
            s_materialWindows = [];
            s_transparencyObserver = UIApplication.Notifications.ObserveReduceTransparencyStatusDidChange((_, _) => OnTransparencyChanged());
        }

        if (!s_materialWindows.Contains(this))
            s_materialWindows.Add(this);
    }

    /// <summary>Reduce Transparency changed: every open popup that asked for a material asks again.</summary>
    private static void OnTransparencyChanged()
    {
        List<iOSWindow> windows = s_materialWindows!;
        windows.RemoveAll(static w => w._closed);
        foreach (iOSWindow window in windows.ToArray())
            window._events.OnMaterialSupportChanged();
    }

    /// <summary>The popup's view moved or was resized: its material goes with it.</summary>
    private void SetPopupFrame(CGRect frame)
    {
        _view.Frame = frame;
        _material?.Move();
    }

    /// <summary>The popup closes: its material's views leave the main window's view.</summary>
    private void RemoveMaterial()
    {
        s_materialWindows?.Remove(this);
        _material?.Remove();
        _material = null;
    }

    private abstract class PopupMaterialView
    {
        public abstract void Apply(in MaterialRequest request);

        public abstract void Hide();

        public abstract void Move();

        public abstract void OnPopupShown();

        public abstract void Remove();
    }

    private sealed class EffectView : PopupMaterialView
    {
        private readonly iOSWindow _window;
        private readonly UIView _clip;
        private readonly UIVisualEffectView _effect;
        private MaterialRequest _applied; // What the effect view shows; kind None before the first.
        private bool _wanted;

        public EffectView(iOSWindow window)
        {
            _window = window;
            _clip = new UIView(window._view.Frame)
            {
                ClipsToBounds = true, // Outside the popup's surface the material is cut off, as the content is.
                UserInteractionEnabled = false,
                AccessibilityElementsHidden = true,
                BackgroundColor = UIColor.Clear,
                Hidden = true,
            };
            _effect = new UIVisualEffectView((UIVisualEffect?)null)
            {
                UserInteractionEnabled = false,
                AccessibilityElementsHidden = true,
            };
            _clip.AddSubview(_effect);
            window._view.Superview?.InsertSubviewBelow(_clip, window._view);
        }

        public override void Apply(in MaterialRequest request)
        {
            IOSBackdrop ios = request.Backdrop.IOS;
            MaterialRequest last = _applied;
            if (ios != last.Backdrop.IOS || request.IsDark != last.IsDark)
            {
                _effect.OverrideUserInterfaceStyle = request.IsDark ? UIUserInterfaceStyle.Dark : UIUserInterfaceStyle.Light;
                if (ios.Kind == IOSBackdropKind.Glass)
                {
                    UIGlassEffect glass = UIGlassEffect.Create(ios.GlassStyle == IOSGlassStyle.Clear ? UIGlassEffectStyle.Clear : UIGlassEffectStyle.Regular);
                    if (ios.GlassTint is { } tint)
                        glass.TintColor = UIColor.FromRGBA(tint.R, tint.G, tint.B, tint.A);
                    _effect.Effect = glass;
                }
                else
                {
                    _effect.Effect = UIBlurEffect.FromStyle((UIBlurEffectStyle)(long)ios.BlurStyle);
                }
            }

            if (request.Radii != last.Radii || ios.Kind != last.Backdrop.IOS.Kind)
            {
                CornerRadii r = request.Radii;
                _effect.CornerConfiguration = UICornerConfiguration.CreateCorners(
                    UICornerRadius.CreateFixed(r.TopLeft), UICornerRadius.CreateFixed(r.TopRight),
                    UICornerRadius.CreateFixed(r.BottomLeft), UICornerRadius.CreateFixed(r.BottomRight));
                _effect.ClipsToBounds = ios.Kind == IOSBackdropKind.Blur; // A blur is cut to the corners; the glass shapes itself.
            }

            Rect b = request.Bounds;
            _effect.Frame = new CGRect(b.X, b.Y, b.Width, b.Height);
            _effect.Alpha = Math.Clamp(request.Opacity, 0, 1);
            _applied = request;
            _wanted = true;
            Move();
            _clip.Hidden = _window._view.Hidden;
        }

        public override void Hide()
        {
            _wanted = false;
            _clip.Hidden = true;
        }

        public override void Move() => _clip.Frame = _window._view.Frame;

        public override void OnPopupShown()
        {
            if (_wanted)
                _clip.Hidden = false;
        }

        public override void Remove()
        {
            _clip.RemoveFromSuperview();
            _effect.Dispose();
            _clip.Dispose();
        }
    }
}
