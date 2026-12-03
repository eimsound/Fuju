using Android.Content.Res;
using Android.OS;
using Android.Views;

namespace Fuju.Android;

/// <summary>
/// An activity of a Fuju <see cref="App"/>: each shows one of its windows. The first starts the application and shows
/// its main window; an activity started for a window the application opened shows that window; one the system starts of
/// its own accord shows another window from the main window's description. Finishing the activity closes its window.
/// Subclasses generated from <c>[Main]</c> override <see cref="CreateApp"/>.
/// </summary>
public abstract class FujuActivity : global::Android.App.Activity
{
    private FujuSurfaceView? _surfaceView;

    /// <summary>Creates the application instance, when this activity is the one that starts it.</summary>
    protected abstract App CreateApp();

    /// <summary>The window the activity shows, until either goes.</summary>
    internal AndroidWindow? FujuWindow { get; set; }

    /// <summary>Whether the platform started this activity for a window, in a task of its own.</summary>
    internal bool StartedForWindow { get; private set; }

    /// <inheritdoc/>
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        RequestWindowFeature(WindowFeatures.NoTitle); // The application draws all of its window, title bar included.

        if (!OperatingSystem.IsAndroidVersionAtLeast(35))
        {
#pragma warning disable CA1422 // Edge-to-edge is enabled by default on API 35+; API 30-34 requires SetDecorFitsSystemWindows(false).
            Window?.SetDecorFitsSystemWindows(false);
#pragma warning restore CA1422
        }

        _surfaceView = new FujuSurfaceView(this);
        int windowId = Intent?.GetIntExtra(AndroidPlatform.WindowIdExtra, 0) ?? 0;
        StartedForWindow = windowId != 0;
        if (AndroidPlatform.Shared.ConnectActivity(this, _surfaceView, windowId))
            _surfaceView.FirstSurfaceReady = OnFirstSurfaceReady;
        SetContentView(_surfaceView);
    }

    private void OnFirstSurfaceReady(ISurfaceHolder holder, int width, int height)
    {
        if (FujuWindow is null && !IsFinishing)
            AndroidPlatform.Shared.OnFirstSurface(this, holder, width, height, CreateApp);
    }

    /// <summary>The surface view the activity shows its window in.</summary>
    internal FujuSurfaceView? SurfaceView => _surfaceView;

    /// <inheritdoc/>
    public override void OnWindowFocusChanged(bool hasFocus)
    {
        base.OnWindowFocusChanged(hasFocus);
        FujuWindow?.OnFocusChanged(hasFocus);
    }

    /// <inheritdoc/>
    public override bool DispatchTouchEvent(MotionEvent? ev)
    {
        if (ev is not null)
            FujuWindow?.OnActivityTouch(ev);
        return base.DispatchTouchEvent(ev);
    }

    /// <inheritdoc/>
    public override void OnConfigurationChanged(Configuration newConfig)
    {
        base.OnConfigurationChanged(newConfig);
        AndroidPlatform.Shared.NotifyAppearanceChanged();
        FujuWindow?.OnDensityChanged();
    }

    /// <inheritdoc/>
    protected override void OnDestroy()
    {
        if (_surfaceView is not null)
            _surfaceView.FirstSurfaceReady = null;
        AndroidWindow? window = FujuWindow;
        FujuWindow = null;
        window?.OnActivityDestroyed();
        _surfaceView?.Dispose();
        _surfaceView = null;
        base.OnDestroy();
    }
}
