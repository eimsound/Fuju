extern alias ios;

using ios::Foundation;
using ios::UIKit;

namespace Fuju.iOS;

/// <summary>
/// UIKit <see cref="IUIWindowSceneDelegate"/> that starts the <see cref="App"/> session and connects its
/// <see cref="UIWindow"/>, <see cref="FujuViewController"/> and <see cref="iOSPlatform"/>.
/// </summary>
[Register("FujuSceneDelegate")]
public sealed class FujuSceneDelegate : UIResponder, IUIWindowSceneDelegate
{
    private iOSPlatform? _platform;
    private AppSession? _session;

    /// <inheritdoc/>
    [Export("window")]
    public UIWindow? Window { get; set; }

    /// <summary>Connects the scene and starts the Fuju main window when the platform has an application factory.</summary>
    [Export("scene:willConnectToSession:options:")]
    public void WillConnect(UIScene scene, UISceneSession session, UISceneConnectionOptions connectionOptions)
    {
        if (scene is not UIWindowScene windowScene)
            return;

        StartInScene(windowScene);
        _platform?.OpenUrlContexts(connectionOptions.UrlContexts); // The document the application was started to open.
    }

    /// <summary>Delivers the documents the system opens in the running application.</summary>
    [Export("scene:openURLContexts:")]
    public void OpenUrlContexts(UIScene scene, NSSet<UIOpenUrlContext> urlContexts) => _platform?.OpenUrlContexts(urlContexts);

    internal void StartInScene(UIWindowScene windowScene)
    {
        if (_session is not null)
            return;

        Func<App>? factory = iOSPlatform.PendingAppFactory;
        if (factory is null)
            return;

        var uiWindow = new UIWindow(windowScene);
        _platform = new iOSPlatform(uiWindow);
        Window = uiWindow;

        try
        {
            _session = App.Start(factory(), _platform);
            _session.OpenMainWindow();
        }
        catch (Exception e)
        {
            // UIKit drops an exception thrown out of connecting a scene and leaves an empty window on the screen; an
            // application that cannot start ends, with the exception in the crash report and the device log.
            Environment.FailFast("The application failed to start.", e);
        }
    }

    /// <summary>Notifies the Fuju window when the scene becomes active.</summary>
    [Export("sceneDidBecomeActive:")]
    public void DidBecomeActive(UIScene scene) => _platform?.Window?.OnSceneActiveChanged(true);

    /// <summary>Notifies the Fuju window when the scene resigns active focus.</summary>
    [Export("sceneWillResignActive:")]
    public void WillResignActive(UIScene scene) => _platform?.Window?.OnSceneActiveChanged(false);

    /// <summary>Pauses rendering when the scene moves to the background.</summary>
    [Export("sceneDidEnterBackground:")]
    public void DidEnterBackground(UIScene scene) => _platform?.Window?.OnSceneActiveChanged(false);

    /// <summary>Tears down the Fuju session and platform when the scene disconnects.</summary>
    [Export("sceneDidDisconnect:")]
    public void DidDisconnect(UIScene scene)
    {
        _session?.Dispose();
        _session = null;
        _platform?.Dispose();
        _platform = null;
        Window = null;
    }
}
