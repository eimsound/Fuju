extern alias ios;

using ios::Foundation;
using ios::UIKit;

namespace Fuju.iOS;

/// <summary>
/// UIKit <see cref="IUIWindowSceneDelegate"/> of every window scene of a Fuju application: each scene shows one Fuju
/// window. The first scene starts the <see cref="App"/> session and shows its main window; a scene the application asked
/// for shows the window it opened; a scene the system opens of its own accord (a new window from iPadOS's menus) shows
/// another window from the main window's description. The scene's disconnection closes its window.
/// </summary>
[Register("FujuSceneDelegate")]
public sealed class FujuSceneDelegate : UIResponder, IUIWindowSceneDelegate
{
    /// <inheritdoc/>
    [Export("window")]
    public UIWindow? Window { get; set; }

    /// <summary>The Fuju window the scene shows, until either goes.</summary>
    internal iOSWindow? FujuWindow { get; set; }

    /// <summary>Connects the scene to its Fuju window, starting the application with the first.</summary>
    [Export("scene:willConnectToSession:options:")]
    public void WillConnect(UIScene scene, UISceneSession session, UISceneConnectionOptions connectionOptions)
    {
        if (scene is not UIWindowScene windowScene)
            return;
        iOSPlatform.ConnectScene(this, windowScene, connectionOptions);
        iOSPlatform.OpenUrlContexts(connectionOptions.UrlContexts); // The documents the scene was opened to show.
    }

    /// <summary>Delivers the documents the system opens in the running application.</summary>
    [Export("scene:openURLContexts:")]
    public void OpenUrlContexts(UIScene scene, NSSet<UIOpenUrlContext> urlContexts) => iOSPlatform.OpenUrlContexts(urlContexts);

    /// <summary>The scene has the focus: its window is focused.</summary>
    [Export("sceneDidBecomeActive:")]
    public void DidBecomeActive(UIScene scene) => FujuWindow?.OnSceneStateChanged(UISceneActivationState.ForegroundActive);

    /// <summary>The scene loses the focus and stays in sight: its window loses the focus.</summary>
    [Export("sceneWillResignActive:")]
    public void WillResignActive(UIScene scene) => FujuWindow?.OnSceneStateChanged(UISceneActivationState.ForegroundInactive);

    /// <summary>The scene comes back from the background: its window can be seen again.</summary>
    [Export("sceneWillEnterForeground:")]
    public void WillEnterForeground(UIScene scene) => FujuWindow?.OnSceneStateChanged(UISceneActivationState.ForegroundInactive);

    /// <summary>The scene went to the background: its window is occluded, and stops drawing.</summary>
    [Export("sceneDidEnterBackground:")]
    public void DidEnterBackground(UIScene scene) => FujuWindow?.OnSceneStateChanged(UISceneActivationState.Background);

    /// <summary>Closes the Fuju window when the scene disconnects: the user closed it, or the system let it go.</summary>
    [Export("sceneDidDisconnect:")]
    public void DidDisconnect(UIScene scene)
    {
        iOSWindow? window = FujuWindow;
        FujuWindow = null;
        window?.OnSceneDisconnected();
        Window = null;
    }
}
