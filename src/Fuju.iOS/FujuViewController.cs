extern alias ios;

using ios::CoreGraphics;
using ios::Foundation;
using ios::UIKit;

namespace Fuju.iOS;

/// <summary>
/// Root <see cref="UIViewController"/> for a Fuju iOS scene: installs <see cref="FujuMetalView"/> as its view and
/// forwards status bar, trait collection and appearance transitions.
/// </summary>
internal sealed class FujuViewController : UIViewController
{
    private readonly iOSPlatform _platform;
    private readonly FujuMetalView _metalView;
    private UIStatusBarStyle _statusBarStyle = UIStatusBarStyle.Default;

    public FujuViewController(iOSPlatform platform)
    {
        _platform = platform;
        _metalView = new FujuMetalView(CGRect.Empty);
    }

    internal FujuMetalView MetalView => _metalView;

    public override void LoadView() => View = _metalView;

    public override void ViewDidAppear(bool animated)
    {
        base.ViewDidAppear(animated);
        _platform.Window?.OnViewDidAppear();
    }

    public override void ViewDidLayoutSubviews()
    {
        base.ViewDidLayoutSubviews();
        _platform.Window?.OnGeometryChanged();
    }

    public override UIStatusBarStyle PreferredStatusBarStyle() => _statusBarStyle;

    internal void SetStatusBarAppearance(bool isDark)
    {
        _statusBarStyle = isDark ? UIStatusBarStyle.LightContent : UIStatusBarStyle.DarkContent;
        SetNeedsStatusBarAppearanceUpdate();
    }

#pragma warning disable CA1422 // Compatibility override when running or compiling trait change tracking cleanly across iOS SDKs.
    public override void TraitCollectionDidChange(UITraitCollection? previousTraitCollection)
    {
        base.TraitCollectionDidChange(previousTraitCollection);
        _platform.NotifyAppearanceChanged();
    }
#pragma warning restore CA1422
}
