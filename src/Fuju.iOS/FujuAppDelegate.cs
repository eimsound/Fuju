extern alias ios;

using ios::Foundation;
using ios::UIKit;

namespace Fuju.iOS;

/// <summary>
/// UIKit <see cref="UIApplicationDelegate"/> registered by <see cref="iOSPlatform.RunApplication"/>, routing scene
/// lifecycle to <see cref="FujuSceneDelegate"/>. Every Fuju application declares its window scene: the build merges
/// <c>UIApplicationSceneManifest</c> into its <c>Info.plist</c> (<c>Fuju.iOS.Scene.plist</c>).
/// </summary>
[Register("FujuAppDelegate")]
public sealed class FujuAppDelegate : UIApplicationDelegate
{
    /// <summary>Configures newly connected window scenes to use <see cref="FujuSceneDelegate"/>.</summary>
    public override UISceneConfiguration GetConfiguration(UIApplication application, UISceneSession connectingSceneSession, UISceneConnectionOptions options) =>
        new("Default Configuration", connectingSceneSession.Role)
        {
            DelegateType = typeof(FujuSceneDelegate),
        };

    /// <summary>The system ends the application while it runs: the application ends inside the notice (<see cref="iOSPlatform.ObserveTermination"/>).</summary>
    public override void WillTerminate(UIApplication application) => iOSPlatform.OnWillTerminate();
}
