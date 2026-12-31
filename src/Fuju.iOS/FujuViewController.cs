extern alias ios;

using ios::CoreGraphics;
using ios::UIKit;

namespace Fuju.iOS;

/// <summary>
/// Root <see cref="UIViewController"/> of a Fuju window's scene: installs the window's <see cref="FujuMetalView"/> as
/// its view and forwards status bar, trait collection and appearance transitions.
/// </summary>
internal sealed class FujuViewController : UIViewController
{
    private readonly FujuMetalView _metalView;
    private UIStatusBarStyle _statusBarStyle = UIStatusBarStyle.Default;
    private bool _fullScreen;

    public FujuViewController()
    {
        _metalView = new FujuMetalView(CGRect.Empty);
    }

    internal FujuMetalView MetalView => _metalView;

    /// <summary>The window whose view this is, until it closes.</summary>
    internal iOSWindow? Window { get; set; }

    public override void LoadView() => View = _metalView;

    public override void ViewDidAppear(bool animated)
    {
        base.ViewDidAppear(animated);
        Window?.OnViewDidAppear();
    }

    public override void ViewDidLayoutSubviews()
    {
        base.ViewDidLayoutSubviews();
        Window?.OnGeometryChanged();
    }

    public override UIStatusBarStyle PreferredStatusBarStyle() => _statusBarStyle;

    public override bool PrefersStatusBarHidden() => _fullScreen;

    public override bool PrefersHomeIndicatorAutoHidden => _fullScreen;

    /// <summary>Hides the status bar, and the home indicator once the screen is left alone, or shows them again.</summary>
    internal void SetFullScreen(bool fullScreen)
    {
        _fullScreen = fullScreen;
        SetNeedsStatusBarAppearanceUpdate();
        SetNeedsUpdateOfHomeIndicatorAutoHidden();
    }

    internal void SetStatusBarAppearance(bool isDark)
    {
        _statusBarStyle = isDark ? UIStatusBarStyle.LightContent : UIStatusBarStyle.DarkContent;
        SetNeedsStatusBarAppearanceUpdate();
    }

#pragma warning disable CA1422 // Compatibility override when running or compiling trait change tracking cleanly across iOS SDKs.
    public override void TraitCollectionDidChange(UITraitCollection? previousTraitCollection)
    {
        base.TraitCollectionDidChange(previousTraitCollection);
        Window?.OnTraitsChanged();
    }
#pragma warning restore CA1422
}
