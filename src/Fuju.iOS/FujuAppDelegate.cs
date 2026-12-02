extern alias ios;

using ios::Foundation;
using ios::ObjCRuntime;
using ios::UIKit;

namespace Fuju.iOS;

/// <summary>
/// UIKit <see cref="UIApplicationDelegate"/> registered by <see cref="iOSPlatform.RunApplication"/>, routing scene
/// lifecycle to <see cref="FujuSceneDelegate"/>.
/// </summary>
[Register("FujuAppDelegate")]
public sealed class FujuAppDelegate : UIApplicationDelegate
{
    private iOSPlatform? _fallbackPlatform;
    private AppSession? _fallbackSession;

    /// <summary>Configures newly connected window scenes to use <see cref="FujuSceneDelegate"/>.</summary>
    public override UISceneConfiguration GetConfiguration(UIApplication application, UISceneSession connectingSceneSession, UISceneConnectionOptions options)
    {
        var configuration = new UISceneConfiguration("Default Configuration", connectingSceneSession.Role)
        {
            DelegateType = typeof(FujuSceneDelegate),
        };
        return configuration;
    }

    /// <summary>Starts the application directly if no <c>UIApplicationSceneManifest</c> is declared in <c>Info.plist</c>.</summary>
    public override bool FinishedLaunching(UIApplication application, NSDictionary? launchOptions)
    {
        if (iOSPlatform.PendingAppFactory is { } factory && NSBundle.MainBundle.ObjectForInfoDictionary("UIApplicationSceneManifest") is null)
        {
#pragma warning disable CA1422 // Legacy pre-scene fallback only runs when UIApplicationSceneManifest is absent.
            var window = new UIWindow(UIScreen.MainScreen.Bounds);
#pragma warning restore CA1422
            _fallbackPlatform = new iOSPlatform(window);
            Window = window;
            _fallbackSession = App.Start(factory(), _fallbackPlatform);
            _fallbackSession.OpenMainWindow();
            _fallbackPlatform.Window?.OnSceneActiveChanged(true);
        }

        return true;
    }

    /// <summary>Tears down any fallback session when the application terminates.</summary>
    public override void WillTerminate(UIApplication application)
    {
        _fallbackSession?.Dispose();
        _fallbackSession = null;
        _fallbackPlatform?.Dispose();
        _fallbackPlatform = null;
    }
}
