using Android.Content;
using Android.Content.PM;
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
public abstract partial class FujuActivity : global::Android.App.Activity
{
    private FujuSurfaceView? _surfaceView;

    /// <summary>Creates the application instance, when this activity is the one that starts it.</summary>
    protected abstract App CreateApp();

    /// <summary>
    /// The activity another window of the application starts; the default is this activity's own class. An activity
    /// that runs as a single task (one in an application that opens documents) has one instance, and names another
    /// activity of the application here.
    /// </summary>
    protected virtual Type WindowActivity => GetType();

    /// <summary>The activity another window starts (<see cref="WindowActivity"/>).</summary>
    internal Type WindowActivityType => WindowActivity;

    /// <summary>The window the activity shows, until either goes.</summary>
    internal AndroidWindow? FujuWindow { get; set; }

    /// <summary>Whether the platform started this activity for a window, in a task of its own.</summary>
    internal bool StartedForWindow { get; private set; }

    /// <summary>Whether the activity is between <c>onStart</c> and <c>onStop</c>: the user can see it.</summary>
    internal bool IsStarted { get; private set; }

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
        if (savedInstanceState is null)
            AndroidPlatform.Shared.OpenIntent(Intent); // Held until the application has started.
    }

    /// <inheritdoc/>
    /// <remarks>
    /// A document another application opens in this one while it runs (the activity is a single task then), or a tap on
    /// one of the application's notifications (see <c>AndroidNotifications</c>).
    /// </remarks>
    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        if (intent is null)
            return;
        Intent = intent;
        AndroidPlatform.Shared.OpenIntent(intent);
        AndroidPlatform.Shared.OnIntent(intent);
    }

    private void OnFirstSurfaceReady(ISurfaceHolder holder, int width, int height)
    {
        if (FujuWindow is null && !IsFinishing)
            AndroidPlatform.Shared.OnFirstSurface(this, holder, width, height, CreateApp);
    }

    /// <inheritdoc/>
    /// <remarks>The activity can be seen: its window is no longer occluded.</remarks>
    protected override void OnStart()
    {
        base.OnStart();
        IsStarted = true;
        FujuWindow?.OnActivityStartedChanged(true);
    }

    /// <inheritdoc/>
    /// <remarks>The activity can no longer be seen (another covers it, or the user left the application): its window is occluded.</remarks>
    protected override void OnStop()
    {
        IsStarted = false;
        FujuWindow?.OnActivityStartedChanged(false);
        base.OnStop();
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
    /// <remarks>The answer to the notification permission's request (see <c>AndroidNotifications</c>).</remarks>
    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Permission[] grantResults)
    {
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
        if (requestCode == AndroidNotifications.PermissionRequestCode)
            AndroidPlatform.Shared.OnNotificationPermissionResult(grantResults.Length > 0 && grantResults[0] == Permission.Granted);
    }

    /// <inheritdoc/>
    protected override void OnDestroy()
    {
        CancelPendingResults();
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
