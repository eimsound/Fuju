using Android.Content;
using Android.Content.PM;
using Android.Content.Res;
using Android.OS;
using Android.Views;

namespace Fuju.Android;

/// <summary>
/// Hosts a Fuju <see cref="App"/> inside an Android <see cref="global::Android.App.Activity"/>.
/// Subclasses generated from <c>[Main]</c> override <see cref="CreateApp"/>.
/// </summary>
public abstract class FujuActivity : global::Android.App.Activity
{
    private FujuSurfaceView? _surfaceView;
    private AndroidPlatform? _platform;
    private AppSession? _session;
    private bool _opened;

    /// <summary>Creates the application instance to host in this activity.</summary>
    protected abstract App CreateApp();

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
        _platform = new AndroidPlatform(this, _surfaceView);
        _session = App.Start(CreateApp(), _platform);

        _surfaceView.FirstSurfaceReady = OnFirstSurfaceReady;
        SetContentView(_surfaceView);
        if (savedInstanceState is null)
            _platform.OpenIntent(Intent); // Held until the application has started.
    }

    /// <inheritdoc/>
    /// <remarks>A document another application opens in this one while it runs (the activity is a single task then).</remarks>
    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        Intent = intent;
        _platform?.OpenIntent(intent);
    }

    private void OnFirstSurfaceReady(ISurfaceHolder holder, int width, int height)
    {
        if (_opened || _platform is null || _session is null)
            return;
        _opened = true;
        _platform.SetInitialSurface(holder, width, height);
        _session.OpenMainWindow();
    }

    /// <inheritdoc/>
    public override void OnWindowFocusChanged(bool hasFocus)
    {
        base.OnWindowFocusChanged(hasFocus);
        _platform?.Window?.OnFocusChanged(hasFocus);
    }

    /// <inheritdoc/>
    public override bool DispatchTouchEvent(MotionEvent? ev)
    {
        if (ev is not null)
            _platform?.Window?.OnActivityTouch(ev);
        return base.DispatchTouchEvent(ev);
    }

    /// <inheritdoc/>
    public override void OnConfigurationChanged(Configuration newConfig)
    {
        base.OnConfigurationChanged(newConfig);
        _platform?.NotifyAppearanceChanged();
        _platform?.Window?.OnDensityChanged();
    }

    /// <inheritdoc/>
    /// <remarks>A tap on one of the application's notifications arrives here (see <c>AndroidNotifications</c>).</remarks>
    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        if (intent is not null)
        {
            Intent = intent;
            _platform?.OnIntent(intent);
        }
    }

    /// <inheritdoc/>
    /// <remarks>The answer to the notification permission's request (see <c>AndroidNotifications</c>).</remarks>
    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Permission[] grantResults)
    {
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
        if (requestCode == AndroidNotifications.PermissionRequestCode)
            _platform?.OnNotificationPermissionResult(grantResults.Length > 0 && grantResults[0] == Permission.Granted);
    }

    /// <inheritdoc/>
    protected override void OnDestroy()
    {
        if (_surfaceView is not null)
            _surfaceView.FirstSurfaceReady = null;
        _session?.Dispose();
        _session = null;
        _platform?.Dispose();
        _platform = null;
        _surfaceView?.Dispose();
        _surfaceView = null;
        base.OnDestroy();
    }
}
