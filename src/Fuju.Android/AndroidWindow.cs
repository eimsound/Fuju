using System.Runtime.InteropServices;
using System.Text;
using Android.Content;
using Android.Graphics;
using Android.OS;
using Android.Views;
using Android.Views.InputMethods;
using Fuju.Android.Input;
using Fuju.Android.Interop;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Wgpu;
using Fuju.Wgpu.Interop;
using Java.Interop;
using AndroidInsets = Android.Graphics.Insets;
using AndroidKeycode = Android.Views.Keycode;
using AndroidKeyEvent = Android.Views.KeyEvent;
using FujuKeyEvent = Fuju.Platform.KeyEvent;
using AndroidSurface = Android.Views.Surface;

namespace Fuju.Android;

/// <summary>
/// A window of the application, shown in an activity of its own (<see cref="FujuActivity"/>) by a
/// <see cref="FujuSurfaceView"/> and rendered by <see cref="WgpuRenderer"/> on <see cref="WGPUSurface"/> from
/// <c>ANativeWindow</c>, with its own input, popups, accessibility, safe area and keyboard insets.
/// </summary>
/// <remarks>
/// A window opened beside others has no activity until the one it started is created (<see cref="AndroidPlatform"/>):
/// until then it draws nothing, and its size is the one it was described with.
/// </remarks>
internal sealed unsafe partial class AndroidWindow : IPlatformWindow
{
    // Source: standard Android mouse scroll wheel notch distance in dp (~48 dp, matches ViewConfiguration/Wayland).
    private const float ScrollPixelsPerTick = 48f;

    private readonly AndroidPlatform _platform;
    private FujuSurfaceView? _view;
    private FujuActivity? _activity;
    private int _activityRequestId;
    private bool _activityStarted;
    private bool _activityGone;
    private bool? _isDark;
    private readonly IWindowEvents _events;
    private readonly WgpuContext _context;
    private readonly WgpuRenderer _renderer;
    private readonly FrameCallback _frameCallback;
    private Java.Lang.Runnable? _delayedFrame; // Posted to the main looper for RequestFrameAfter.

    private nint _nativeWindow;
    private FrameRateCategory _frameRateCategory; // What the core last said the content needs (SetFrameRateHint),
    private float _frameRateFps; // with the content's rate.
    private float _highestRefreshRate; // The display's, at the current resolution; 0 until first needed.
    private PixelSize _pixelSize;
    private Size _size;
    private float _scale;
    private Edges _safeAreaInsets;
    private Edges _keyboardInsets;
    private bool _surfaceReady;
    private bool _frameRequested;
    private bool _frameScheduled;
    private bool _focused;
    private bool _occluded; // The window's activity is stopped, or it has none yet.
    private bool _fullScreen;
    private bool _closed;
    private bool _disposed;

    private TextInputState _textInput;
    private FujuInputConnection? _inputConnection;
    private (int SelectionStart, int SelectionEnd, int CompositionStart, int CompositionEnd) _reportedSelection = (-1, -1, -1, -1);
    private int _imeCalls; // Inside a call from the input method.
    private AndroidAccessibility? _accessibility;
    private TapCounter _clickCounter;

    /// <summary>Creates a window shown in <paramref name="activity"/>, whose surface exists.</summary>
    public AndroidWindow(AndroidPlatform platform, FujuActivity activity, ISurfaceHolder holder, int widthPx, int heightPx, IWindowEvents events)
    {
        FujuSurfaceView view = activity.SurfaceView!;
        _platform = platform;
        _view = view;
        _activity = activity;
        activity.FujuWindow = this;
        _events = events;
        _frameCallback = new FrameCallback(this);

        _scale = ReadScale(view);
        _pixelSize = new PixelSize(Math.Max(1, widthPx), Math.Max(1, heightPx));
        _size = new Size(_pixelSize.Width / _scale, _pixelSize.Height / _scale);

        _context = platform.ContextFor(holder, out _nativeWindow, out WGPUSurface wgpuSurface);
        _renderer = WgpuRenderer.ForSurface(_context, wgpuSurface, _pixelSize, WGPUPresentMode.Fifo, transparent: false);
        _renderer.ContentsLost = () => _events.OnRendererReset();
        _surfaceReady = true;

        view.AttachWindow(this);
        view.RequestFocus();
        _focused = view.HasWindowFocus;
        _occluded = !activity.IsStarted;

        if (view.RootWindowInsets is { } initialInsets)
            ReadInsets(initialInsets, notify: false);
    }

    /// <summary>
    /// Creates a window that waits for an activity of its own (<see cref="StartActivity"/>), drawing with the device the
    /// other windows draw with.
    /// </summary>
    public AndroidWindow(AndroidPlatform platform, in WindowOptions options, IWindowEvents events)
    {
        _platform = platform;
        _events = events;
        _frameCallback = new FrameCallback(this);
        _scale = ReadScale(platform.LaunchingActivity?.SurfaceView);
        _size = new Size(Math.Max(1f, options.Size.Width), Math.Max(1f, options.Size.Height));
        _pixelSize = new PixelSize(Math.Max(1, (int)MathF.Round(_size.Width * _scale)), Math.Max(1, (int)MathF.Round(_size.Height * _scale)));
        _context = platform.SharedContext!;
        _renderer = WgpuRenderer.ForPendingSurface(_context, _pixelSize, WGPUPresentMode.Fifo, transparent: false);
        _renderer.ContentsLost = () => _events.OnRendererReset();
        _occluded = true; // Until its activity starts.
    }

    /// <summary>The number in the intent with which the window started its activity; zero before it does.</summary>
    internal int ActivityRequestId => _activityRequestId;

    /// <summary>Whether the window is shown in an activity.</summary>
    internal bool HasActivity => _activity is not null;

    /// <summary>The activity the window is shown in, while it is.</summary>
    internal FujuActivity? Activity => _activity;

    /// <summary>Whether the window has closed.</summary>
    internal bool IsClosed => _closed;

    /// <summary>
    /// Starts an activity of the window's own, once, in a task of its own beside the activity in front: the system
    /// recommends <c>FLAG_ACTIVITY_LAUNCH_ADJACENT</c> with <c>FLAG_ACTIVITY_NEW_TASK</c> and
    /// <c>FLAG_ACTIVITY_MULTIPLE_TASK</c> for another instance of an activity in multi-window mode, and
    /// <c>FLAG_ACTIVITY_NEW_DOCUMENT</c> gives it its own entry among the recent tasks. A refusal closes the window.
    /// </summary>
    internal void StartActivity()
    {
        if (_closed || _activityStarted || _activity is not null || IsPopup || _platform.LaunchingActivity is not { } from)
            return;
        _activityStarted = true;
        _activityRequestId = _platform.NextWindowId();
        var intent = new Intent(from, from.WindowActivityType);
        intent.PutExtra(AndroidPlatform.WindowIdExtra, _activityRequestId);
        intent.AddFlags(ActivityFlags.LaunchAdjacent | ActivityFlags.NewTask | ActivityFlags.MultipleTask | ActivityFlags.NewDocument);
        try
        {
            from.StartActivity(intent);
        }
        catch (ActivityNotFoundException)
        {
            Close();
        }
    }

    /// <summary>The activity the window started has been created: the window shows in it from now on.</summary>
    internal void AttachActivity(FujuActivity activity, FujuSurfaceView view)
    {
        if (_closed)
            return;
        _activity = activity;
        _view = view;
        activity.FujuWindow = this;
        view.AttachWindow(this);
        AttachDragListener(view);
        view.RequestFocus();
        if (_isDark is { } isDark)
            SetAppearance(isDark);
        if (_fullScreen)
        {
            ApplyFullScreen();
            UpdateBackCallback();
        }

        if (AndroidAccessibility.IsSupported && _accessibility is { } accessibility)
        {
            accessibility.AttachView(view);
            view.AttachAccessibility(accessibility);
        }
        OnActivityStartedChanged(activity.IsStarted);
        // The surface follows: SurfaceCreated gives the renderer its surface, SurfaceChanged the window's size.
    }

    /// <summary>The window's activity is being destroyed (the user closed it, or the system let it go): the window closes.</summary>
    internal void OnActivityDestroyed()
    {
        _activityGone = true;
        Close();
        OnSurfaceDestroyed();
    }

    /// <inheritdoc/>
    /// <remarks>Brings the window's task to the front; a window still without an activity, opened hidden, starts one.</remarks>
    public void Activate()
    {
        if (_closed || IsPopup)
            return;
        if (_activity is not { } activity)
        {
            StartActivity();
            return;
        }

        if (activity.GetSystemService(Context.ActivityService) is global::Android.App.ActivityManager manager)
        {
            foreach (global::Android.App.ActivityManager.AppTask task in manager.AppTasks ?? [])
            {
                if (task.TaskInfo?.TaskId == activity.TaskId)
                {
                    task.MoveToFront();
                    return;
                }
            }
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Showing a window that opened hidden starts its activity. An activity's task cannot be hidden: hiding a window that
    /// has one leaves it on the screen.
    /// </remarks>
    public void SetVisible(bool visible)
    {
        if (visible)
            StartActivity();
    }

    /// <inheritdoc/>
    public Size Size => _size;

    /// <inheritdoc/>
    public float Scale => _scale;

    /// <inheritdoc/>
    public PixelSize PixelSize => _pixelSize;

    /// <inheritdoc/>
    public IRenderer Renderer => _renderer;

    /// <inheritdoc/>
    public nint NativeHandle => _view?.Handle ?? 0;

    /// <inheritdoc/>
    public bool IsFocused => _focused;

    /// <inheritdoc/>
    public Edges SafeAreaInsets => _safeAreaInsets;

    /// <inheritdoc/>
    public Edges KeyboardInsets => _keyboardInsets;

    internal bool IsTextInputActive => _textInput.IsActive;

    /// <inheritdoc/>
    /// <remarks>
    /// The surface's frame rate vote (<c>ANativeWindow_setFrameRate</c>), from which the system picks the display's
    /// refresh rate: the display's highest for fast motion, 60 for ordinary animations, the content's rate with
    /// fixed-source compatibility for a video, and no vote once nothing moves, which Android asks of a visible surface
    /// that is not being drawn to.
    /// </remarks>
    public void SetFrameRateHint(FrameRateCategory category, float framesPerSecond)
    {
        _frameRateCategory = category;
        _frameRateFps = framesPerSecond;
        ApplyFrameRate();
    }

    private void ApplyFrameRate()
    {
        if (_nativeWindow == 0 || _closed)
            return;
        bool atLeast = OperatingSystem.IsAndroidVersionAtLeast(36); // FRAME_RATE_COMPATIBILITY_AT_LEAST: "for UIs, animations, scrolling and fling".
        sbyte ui = atLeast ? AndroidNative.FrameRateCompatibilityAtLeast : AndroidNative.FrameRateCompatibilityDefault;
        (float rate, sbyte compatibility) = _frameRateCategory switch
        {
            FrameRateCategory.High => (HighestRefreshRate(), ui),
            FrameRateCategory.Normal => (60f, ui), // Source: Android's adaptive refresh rate guide: "Normal", "often set to 60 Hz".
            FrameRateCategory.Content => (_frameRateFps, AndroidNative.FrameRateCompatibilityFixedSource), // Source: the frame rate guide, for video.
            _ => (0f, AndroidNative.FrameRateCompatibilityDefault),
        };
        AndroidNative.ANativeWindow_setFrameRate(_nativeWindow, rate, compatibility);
    }

    /// <summary>The highest refresh rate the display offers at its current resolution.</summary>
    private float HighestRefreshRate()
    {
        if (_highestRefreshRate > 0)
            return _highestRefreshRate;
        float highest = 60;
        if (_view?.Display is { } display && display.GetMode() is { } current)
        {
            foreach (Display.Mode mode in display.GetSupportedModes() ?? [])
            {
                if (mode.PhysicalWidth == current.PhysicalWidth && mode.PhysicalHeight == current.PhysicalHeight)
                    highest = Math.Max(highest, mode.RefreshRate);
            }
        }

        return _highestRefreshRate = highest;
    }

    /// <inheritdoc/>
    /// <remarks>The view's long-press haptic, as a long click gives, subject to the user's touch-feedback setting.</remarks>
    public void PerformLongPressFeedback() => Root._view?.PerformHapticFeedback(FeedbackConstants.LongPress);

    /// <inheritdoc/>
    public void RequestFrame()
    {
        if (_closed)
            return;
        _frameRequested = true;
        if (_surfaceReady && !_frameScheduled)
            ScheduleFrame();
    }

    /// <inheritdoc/>
    /// <remarks>
    /// A runnable posted to the main looper with the delay (on the uptime clock the choreographer's frame times are on),
    /// replaced by each later request, that asks for a frame when it runs. Until then no frame callback is posted.
    /// </remarks>
    public void RequestFrameAfter(TimeSpan delay)
    {
        if (_closed)
            return;
        Handler? handler = _view?.Handler;
        if (delay <= TimeSpan.Zero || handler is null)
        {
            RequestFrame();
            return;
        }

        _delayedFrame ??= new Java.Lang.Runnable(RequestFrame);
        handler.RemoveCallbacks(_delayedFrame);
        handler.PostDelayed(_delayedFrame, (long)Math.Ceiling(delay.TotalMilliseconds));
    }

    /// <inheritdoc/>
    public void Close()
    {
        if (_closed)
            return;
        ClosePopups();
        _closed = true;
        _frameRequested = false;
        _surfaceReady = false;
        CancelFrame();
        if (_delayedFrame is not null)
            _view?.Handler?.RemoveCallbacks(_delayedFrame);
        _inputConnection?.ResetComposition();
        _view?.DetachWindow();
        if (IsPopup)
        {
            ClosePopupView();
        }
        else
        {
            UpdateBackCallback();
            LeaveActivity();
        }

        _events.OnClosed();
    }

    /// <summary>
    /// The window closed: it leaves its activity, which finishes unless the user or the system is already finishing it,
    /// taking with it the task the platform started for the window.
    /// </summary>
    private void LeaveActivity()
    {
        if (_activity is not { } activity)
            return;
        _activity = null;
        if (ReferenceEquals(activity.FujuWindow, this))
            activity.FujuWindow = null;
        if (_activityGone || activity.IsFinishing)
            return;
        if (activity.StartedForWindow)
            activity.FinishAndRemoveTask();
        else
            activity.Finish();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
            return;
        Close();
        _disposed = true;

        _accessibility?.Dispose();
        _accessibility = null;

        // Release WgpuRenderer (and its WGPUSurface) strictly BEFORE releasing ANativeWindow.
        _renderer.Dispose();
        ReleaseNativeWindow();
        if (!IsPopup)
            _platform.OnWindowDisposed(this); // The last window to go takes the device every window draws with.

        // Not disposed: the input method may still call the connection as it lets it go (finishComposingText), and a
        // call to a disposed peer recurses until the stack overflows. A closed window ignores what it is told; the
        // collector takes the connection once the input method has let it go.
        _inputConnection = null;
        _frameCallback.Dispose();
        _delayedFrame?.Dispose();
    }

    /// <inheritdoc/>
    public void SetTitle(string title)
    {
    }

    /// <inheritdoc/>
    public void SetCursor(CursorShape cursor)
    {
    }

    /// <inheritdoc/>
    public void SetTextInput(in TextInputState state)
    {
        if (_closed || RouteTextInput(state))
            return;
        ApplyTextInput(state);
    }

    private void ApplyTextInput(in TextInputState state)
    {
        if (_closed)
            return;
        TextInputState previous = _textInput;
        _textInput = state;

        if (_view is not { } view)
            return;
        var imm = view.Context?.GetSystemService(Context.InputMethodService) as InputMethodManager;
        if (state.IsActive)
        {
            if (!previous.IsActive)
                view.RequestFocus();
            if (!previous.IsActive || state.Purpose != previous.Purpose || state.Content.IsAvailable != previous.Content.IsAvailable)
            {
                _reportedSelection = (-1, -1, -1, -1);
                imm?.RestartInput(view);
            }
            else if (imm is not null)
            {
                ReportSelection(imm, view, state.Content, previous.Content);
            }
        }
        else if (previous.IsActive)
        {
            _inputConnection?.ResetComposition();
            imm?.HideSoftInputFromWindow(view.WindowToken, HideSoftInputFlags.None);
            imm?.RestartInput(view);
        }
    }

    /// <summary>
    /// Tells the input method where the selection and the composition are after every change, its own included, as an
    /// <c>EditText</c> does (<c>InputMethodManager.updateSelection</c>), and gives the extracted text again to one that
    /// monitors it. A composition the core ended by itself (a tap elsewhere) is forgotten here; the input method learns
    /// it from the selection.
    /// </summary>
    private void ReportSelection(InputMethodManager imm, FujuSurfaceView view, in TextInputContent content, in TextInputContent previous)
    {
        if (!content.IsAvailable)
            return;
        if (_imeCalls == 0 && content.CompositionLength == 0 && _inputConnection is { IsComposing: true } connection)
            connection.ForgetComposition();
        var selection = (content.SelectionStart, content.SelectionEnd, content.CompositionStart, content.CompositionEnd);
        if (selection == _reportedSelection && content.Version == previous.Version)
            return;
        if (selection != _reportedSelection)
        {
            _reportedSelection = selection;
            imm.UpdateSelection(view, selection.SelectionStart, selection.SelectionEnd, selection.CompositionStart, selection.CompositionEnd);
        }

        _inputConnection?.ReportExtractedText(imm, view);
    }

    /// <inheritdoc/>
    public void ShowSoftKeyboard()
    {
        if (_popupOwner is not null)
        {
            if (!_closed)
                Root.ShowSoftKeyboard();
            return;
        }
        if (_closed || !_textInput.IsActive || _view is not { } view)
            return;
        view.RequestFocus();
        (view.Context?.GetSystemService(Context.InputMethodService) as InputMethodManager)?.ShowSoftInput(view, ShowFlags.Implicit);
    }

    /// <inheritdoc/>
    public IPlatformAccessibility? ConnectAccessibility(AccessibilityTree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);
        if (!AndroidAccessibility.IsSupported || _closed)
            return null;
        if (_accessibility is null)
        {
            _accessibility = new AndroidAccessibility(tree, _view, _scale);
            _view?.AttachAccessibility(_accessibility);
        }
        return _accessibility;
    }

    /// <inheritdoc/>
    public void SetAppearance(bool isDark)
    {
        if (_closed || IsPopup)
            return;
        _isDark = isDark;
        if (_activity?.Window?.InsetsController is not { } controller)
            return;
        int mask = (int)(WindowInsetsControllerAppearance.LightStatusBars | WindowInsetsControllerAppearance.LightNavigationBars);
        int value = isDark ? 0 : mask;
        controller.SetSystemBarsAppearance(value, mask);
    }

    /// <inheritdoc/>
    public WindowState State => _fullScreen ? WindowState.FullScreen : WindowState.Normal;

    /// <inheritdoc/>
    /// <remarks>
    /// The window has its whole activity already: full screen hides the system bars, which a swipe from the edge shows for
    /// a moment (the system's sticky immersive mode), and the back gesture leaves it. Any other state is the normal one.
    /// </remarks>
    public void SetState(WindowState state)
    {
        if (_closed || IsPopup)
            return;
        bool fullScreen = state == WindowState.FullScreen;
        if (fullScreen != _fullScreen)
        {
            _fullScreen = fullScreen;
            ApplyFullScreen();
            UpdateBackCallback();
        }

        _events.OnStateChanged(State);
    }

    /// <summary>The state the window opens in, before it reports any.</summary>
    internal void OpenIn(WindowState state)
    {
        if (state != WindowState.FullScreen)
            return;
        _fullScreen = true;
        ApplyFullScreen();
        UpdateBackCallback();
    }

    private void ApplyFullScreen()
    {
        if (_activity?.Window?.InsetsController is not { } controller)
            return;
        if (_fullScreen)
        {
            controller.SystemBarsBehavior = (int)WindowInsetsControllerBehavior.ShowTransientBarsBySwipe;
            controller.Hide(WindowInsets.Type.SystemBars());
        }
        else
        {
            controller.Show(WindowInsets.Type.SystemBars());
        }
    }

    // ---- Surface lifecycle ----

    internal void OnSurfaceCreated(ISurfaceHolder holder)
    {
        if (_closed || _disposed || _surfaceReady)
            return;

        if (holder.Surface is not { IsValid: true } surface)
            return;

        nint nativeWindow = AndroidNative.ANativeWindow_fromSurface(JniEnvironment.EnvironmentPointer, surface.Handle);
        if (nativeWindow == 0)
            return;

        WGPUSurfaceSourceAndroidNativeWindow source = new()
        {
            Chain = new WGPUChainedStruct { SType = WGPUSType.SurfaceSourceAndroidNativeWindow },
            Window = (void*)nativeWindow,
        };
        WGPUSurface wgpuSurface = _context.CreateSurface(&source.Chain);
        if (wgpuSurface.IsNull)
        {
            AndroidNative.ANativeWindow_release(nativeWindow);
            return;
        }

        _nativeWindow = nativeWindow;
        ApplyFrameRate(); // A new surface has no vote of its own yet.
        _renderer.AttachSurface(wgpuSurface);
        _surfaceReady = true;
        _renderer.Resize(_pixelSize);
        _events.OnRendererReset();
        if (_frameRequested && !_frameScheduled)
            ScheduleFrame();
    }

    internal void OnSurfaceChanged(ISurfaceHolder holder, int width, int height)
    {
        if (_closed || _disposed || width <= 0 || height <= 0)
            return;

        if (!_surfaceReady)
            OnSurfaceCreated(holder);

        UpdateGeometry(width, height, ReadScale(_view));
        if (!IsPopup && _view is { RootWindowInsets: { } insets })
            ReadInsets(insets, notify: true); // A window that waited for its activity reads its insets once it has a size.
    }

    internal void OnSurfaceDestroyed()
    {
        if (_disposed)
            return;
        _surfaceReady = false;
        CancelFrame();
        // Release WgpuRenderer's WGPUSurface strictly BEFORE ANativeWindow_release.
        _renderer.ReleaseSurface();
        ReleaseNativeWindow();
    }

    internal void OnDensityChanged()
    {
        if (_closed || _disposed)
            return;
        UpdateGeometry(_pixelSize.Width, _pixelSize.Height, ReadScale(_view));
    }

    private void UpdateGeometry(int widthPx, int heightPx, float scale)
    {
        PixelSize pixelSize = new(Math.Max(1, widthPx), Math.Max(1, heightPx));
        Size size = new(pixelSize.Width / scale, pixelSize.Height / scale);
        if (pixelSize == _pixelSize && scale == _scale && size == _size)
            return;

        bool scaleChanged = scale != _scale;
        _pixelSize = pixelSize;
        _scale = scale;
        _size = size;
        if (scaleChanged && AndroidAccessibility.IsSupported)
            _accessibility?.OnScaleChanged(scale);

        _renderer.Resize(_pixelSize);
        _events.OnResize(_size, _scale);
        if (!IsPopup)
            RequestPopupsClose();
    }

    // ---- Focus & insets ----

    /// <inheritdoc/>
    /// <remarks>
    /// While the window's activity is stopped (from <c>onStop</c> to <c>onStart</c>): another activity covers it, the
    /// user went home or to another application, or the screen is off. An activity in the foreground that lost the focus
    /// to a dialog, the notification shade or another application beside it in split screen is started, so its window
    /// is seen. A window waiting for its activity is occluded.
    /// </remarks>
    public bool IsOccluded => _occluded;

    /// <summary>The window's activity started or stopped.</summary>
    internal void OnActivityStartedChanged(bool started)
    {
        if (_closed || started != _occluded)
            return;
        _occluded = !started;
        _events.OnOcclusionChanged(!started);
    }

    internal void OnFocusChanged(bool focused)
    {
        if (_closed || focused == _focused)
            return;
        _focused = focused;
        _events.OnFocusChanged(focused);
    }

    internal void OnApplyWindowInsets(WindowInsets insets)
    {
        if (_closed || IsPopup)
            return;
        ReadInsets(insets, notify: true);
    }

    private void ReadInsets(WindowInsets insets, bool notify)
    {
        AndroidInsets safe = insets.GetInsets(WindowInsets.Type.SystemBars() | WindowInsets.Type.DisplayCutout());
        AndroidInsets ime = insets.GetInsets(WindowInsets.Type.Ime());
        Edges nextSafe = new(safe.Left / _scale, safe.Top / _scale, safe.Right / _scale, safe.Bottom / _scale);
        Edges nextKeyboard = new(ime.Left / _scale, ime.Top / _scale, ime.Right / _scale, ime.Bottom / _scale);
        if (nextSafe == _safeAreaInsets && nextKeyboard == _keyboardInsets)
            return;

        _safeAreaInsets = nextSafe;
        _keyboardInsets = nextKeyboard;
        if (notify)
        {
            _events.OnSafeAreaChanged();
            if (!_closed)
                PlacePopupsAgain();
        }
    }

    // ---- Frame loop ----

    private void ScheduleFrame()
    {
        if (_frameScheduled || !_surfaceReady || _closed)
            return;
        if (Choreographer.Instance is { } choreographer)
        {
            _frameScheduled = true;
            choreographer.PostFrameCallback(_frameCallback);
        }
    }

    /// <summary>Takes back a posted frame callback: one whose peer is disposed would fail when the choreographer ran it.</summary>
    private void CancelFrame()
    {
        if (!_frameScheduled)
            return;
        _frameScheduled = false;
        Choreographer.Instance?.RemoveFrameCallback(_frameCallback);
    }

    private void DoFrame(long frameTimeNanos)
    {
        _frameScheduled = false;
        if (_closed || !_surfaceReady || !_frameRequested)
            return;

        _frameRequested = false;
        _events.OnFrame(TimeSpan.FromTicks(frameTimeNanos / 100));
    }

    // ---- Input: touch, mouse, keys, IME ----

    /// <summary>
    /// The clock of the frames' timestamps, now, which an event's time is on as well. Source: Choreographer.FrameCallback,
    /// "The time in nanoseconds when the frame started being rendered, in the System.nanoTime() timebase"; MotionEvent's
    /// getEventTime, "in the SystemClock.uptimeMillis() time base". Both count CLOCK_MONOTONIC, which stops while the
    /// device sleeps.
    /// </summary>
    public TimeSpan? FrameClockNow => TimeSpan.FromTicks(Java.Lang.JavaSystem.NanoTime() / 100);

    internal bool OnTouchEvent(MotionEvent ev)
    {
        if (_closed)
            return false;
        _dragGesture?.Observe(ev);

        int action = (int)ev.ActionMasked;
        int actionIndex = ev.ActionIndex;
        TimeSpan time = TimeSpan.FromMilliseconds(ev.EventTime);
        KeyModifiers modifiers = AndroidKeyMap.Modifiers(ev.MetaState);

        switch (action)
        {
            case (int)MotionEventActions.Down when !TakesTouchAt(ev.GetX(actionIndex), ev.GetY(actionIndex)):
                return false;

            case (int)MotionEventActions.Down:
            case (int)MotionEventActions.PointerDown:
                DispatchPointer(ev, actionIndex, PointerEventKind.Down, time, modifiers);
                return true;

            case (int)MotionEventActions.Move:
                for (int i = 0; i < ev.PointerCount; i++)
                    DispatchPointer(ev, i, PointerEventKind.Move, time, modifiers);
                return true;

            case (int)MotionEventActions.Up:
            case (int)MotionEventActions.PointerUp:
                DispatchPointer(ev, actionIndex, PointerEventKind.Up, time, modifiers);
                return true;

            case (int)MotionEventActions.Cancel:
                for (int i = 0; i < ev.PointerCount; i++)
                    DispatchPointer(ev, i, PointerEventKind.Cancel, time, modifiers);
                return true;

            default:
                return false;
        }
    }

    internal bool OnGenericMotionEvent(MotionEvent ev)
    {
        if (_closed)
            return false;

        int action = (int)ev.ActionMasked;
        if (action == (int)MotionEventActions.Scroll)
        {
            Point position = new(ev.GetX() / _scale, ev.GetY() / _scale);
            float h = ev.GetAxisValue(Axis.Hscroll);
            float v = ev.GetAxisValue(Axis.Vscroll);
            if (h != 0 || v != 0)
            {
                var scroll = new ScrollEvent(position, h * ScrollPixelsPerTick, -v * ScrollPixelsPerTick)
                {
                    IsPrecise = false,
                    Phase = ScrollPhase.None,
                    Modifiers = AndroidKeyMap.Modifiers(ev.MetaState),
                    Time = TimeSpan.FromMilliseconds(ev.EventTime),
                };
                _events.OnScroll(scroll);
            }
            return true;
        }

        if (action is (int)MotionEventActions.HoverMove or (int)MotionEventActions.HoverEnter or (int)MotionEventActions.HoverExit)
        {
            PointerEventKind kind = action == (int)MotionEventActions.HoverExit ? PointerEventKind.Leave : PointerEventKind.Move;
            DispatchPointer(ev, 0, kind, TimeSpan.FromMilliseconds(ev.EventTime), AndroidKeyMap.Modifiers(ev.MetaState));
            return true;
        }

        return false;
    }

    private void DispatchPointer(MotionEvent ev, int index, PointerEventKind kind, TimeSpan time, KeyModifiers modifiers)
    {
        PointerType pointerType = (int)ev.GetToolType(index) switch
        {
            (int)MotionEventToolType.Stylus or (int)MotionEventToolType.Eraser => PointerType.Pen,
            (int)MotionEventToolType.Mouse => PointerType.Mouse,
            _ => PointerType.Touch,
        };

        uint pointerId = pointerType == PointerType.Mouse ? 0u : (uint)(ev.GetPointerId(index) + 1);
        Point position = new(ev.GetX(index) / _scale, ev.GetY(index) / _scale);

        PointerButton button = PointerButton.None;
        if (kind is PointerEventKind.Down or PointerEventKind.Up)
        {
            button = pointerType == PointerType.Mouse
                ? ButtonFromState(ev)
                : PointerButton.Primary;
        }

        int clickCount = 0;
        switch (kind)
        {
            case PointerEventKind.Down:
                clickCount = _clickCounter.Press(time, position, pointerType, button, TapSettings());
                break;
            case PointerEventKind.Move:
                _clickCounter.Move(position);
                break;
            case PointerEventKind.Up:
                clickCount = Math.Max(1, _clickCounter.Release(time, pointerType, button));
                break;
            case PointerEventKind.Cancel:
                _clickCounter.Cancel();
                break;
        }

        PointerEvent pointerEvent = new(kind, position, button)
        {
            PointerType = pointerType,
            PointerId = pointerId,
            ClickCount = clickCount,
            Modifiers = modifiers,
            Time = time,
        };
        _events.OnPointer(in pointerEvent);
    }

    private static PointerButton ButtonFromState(MotionEvent ev)
    {
        int btn = (int)ev.ActionButton;
        if (btn == (int)MotionEventButtonState.Secondary)
            return PointerButton.Secondary;
        if (btn == (int)MotionEventButtonState.Tertiary)
            return PointerButton.Middle;

        int state = (int)ev.ButtonState;
        if ((state & (int)MotionEventButtonState.Secondary) != 0)
            return PointerButton.Secondary;
        if ((state & (int)MotionEventButtonState.Tertiary) != 0)
            return PointerButton.Middle;
        return PointerButton.Primary;
    }

    internal bool OnKey(KeyEventKind kind, AndroidKeyEvent ev)
    {
        if (_closed)
            return false;
        if (ev.KeyCode == AndroidKeycode.Back && OnBackKey(kind))
            return true;

        FujuKeyEvent keyEvent = AndroidKeyMap.Translate(ev, kind);
        bool handled = _events.OnKey(keyEvent);

        if (!handled && kind == KeyEventKind.Down && !_closed && _textInput.IsActive &&
            keyEvent.Key.IsCharacter && (keyEvent.Modifiers & (KeyModifiers.Control | KeyModifiers.Meta)) == 0)
        {
            Rune rune = new(keyEvent.Key.CodePoint);
            Span<char> chars = stackalloc char[2];
            int count = rune.EncodeToUtf16(chars);
            _events.OnTextInput(chars[..count]);
            return true;
        }

        return handled;
    }

    internal IInputConnection? CreateInputConnection(EditorInfo? outAttrs)
    {
        if (_closed)
            return null;
        if (outAttrs is not null)
        {
            TextInputContent content = _textInput.Content;
            outAttrs.InputType = FujuInputConnection.InputTypeFor(_textInput.Purpose, ShowsText);
            outAttrs.ImeOptions = FujuInputConnection.ImeOptionsFor(_textInput.Purpose);
            if (ShowsText)
            {
                // The selection and a window of text around it, so that the input method starts knowing both.
                outAttrs.InitialSelStart = content.SelectionStart;
                outAttrs.InitialSelEnd = content.SelectionEnd;
                (int start, int end) = FujuInputConnection.WindowAround(content, FujuInputConnection.ReadLimit);
                outAttrs.SetInitialSurroundingSubText(ReadWholeCharacters(ref start, end), start);
                _reportedSelection = (content.SelectionStart, content.SelectionEnd, content.CompositionStart, content.CompositionEnd);
            }
        }
        return _view is null ? null : _inputConnection ??= new FujuInputConnection(_view, this);
    }

    // ---- The text as the input method sees it ----

    /// <summary>Whether the input method sees the text box's text; otherwise (a password box) only its composition.</summary>
    internal bool ShowsText => _textInput.IsActive && _textInput.Content.IsAvailable;

    /// <summary>The text box's length, selection, composition and version, as the core last reported them.</summary>
    internal TextInputContent TextContent => _textInput.Content;

    internal TextInputPurpose TextPurpose => _textInput.Purpose;

    /// <summary>The characters of a range of the text box's text.</summary>
    internal string ReadText(int start, int length) => _closed || length <= 0 ? "" : _events.ReadText(start, length);

    /// <summary>
    /// The text from <paramref name="start"/> to <paramref name="end"/> for the input method, less a surrogate pair cut
    /// by either end; <paramref name="start"/> moves past a half it leaves out.
    /// </summary>
    internal string ReadWholeCharacters(ref int start, int end)
    {
        string text = ReadText(start, end - start);
        (int from, int to) = WholeCharacters.Trim(text, start, _textInput.Content.Length);
        start += from;
        return from == 0 && to == text.Length ? text : text.Substring(from, to - from);
    }

    /// <summary>Marks a call from the input method, for <see cref="ReportSelection"/>.</summary>
    internal InputMethodCall FromInputMethod() => new(this);

    internal readonly ref struct InputMethodCall
    {
        private readonly AndroidWindow _window;

        public InputMethodCall(AndroidWindow window)
        {
            _window = window;
            window._imeCalls++;
        }

        public void Dispose() => _window._imeCalls--;
    }

    /// <summary>Committed text; <paramref name="always"/> reports empty text too, which deletes what a composition replaced.</summary>
    internal void OnInputMethodCommit(ReadOnlySpan<char> text, bool endComposition, bool always = false)
    {
        if (_closed)
            return;
        if (!text.IsEmpty || always)
            _events.OnTextInput(text);
        if (endComposition && !_closed)
            _events.OnCompositionEnd();
    }

    /// <summary>The input method moves the selection.</summary>
    internal void OnInputMethodSelect(int anchor, int caret)
    {
        if (!_closed)
            _events.OnTextSelect(anchor, caret);
    }

    /// <summary>The input method replaces a range of the text around the caret, or deletes it.</summary>
    internal void OnInputMethodReplace(int start, int length, ReadOnlySpan<char> text)
    {
        if (!_closed)
            _events.OnTextReplace(start, length, text);
    }

    internal void OnInputMethodCompositionStart()
    {
        if (!_closed)
            _events.OnCompositionStart();
    }

    internal void OnInputMethodCompositionUpdate(ReadOnlySpan<char> text, int caret, int selectionLength, ReadOnlySpan<CompositionClause> clauses)
    {
        if (!_closed)
            _events.OnCompositionUpdate(text, caret, selectionLength, clauses);
    }

    internal void OnInputMethodCompositionEnd()
    {
        if (!_closed)
            _events.OnCompositionEnd();
    }

    internal void OnInputMethodCommand(TextCommand command)
    {
        if (!_closed)
            _events.OnTextCommand(command, extendSelection: false);
    }

    internal void OnInputMethodEnter()
    {
        if (_closed)
            return;
        var down = new FujuKeyEvent(KeyEventKind.Down, KeyCode.Enter, Key.Enter, KeyModifiers.None);
        var up = new FujuKeyEvent(KeyEventKind.Up, KeyCode.Enter, Key.Enter, KeyModifiers.None);
        _events.OnKey(down);
        if (!_closed)
            _events.OnKey(up);
    }

    // ---- Helpers ----

    /// <summary>A surface for <paramref name="holder"/> on <paramref name="context"/>, the device the windows share.</summary>
    internal static WGPUSurface CreateSurface(WgpuContext context, ISurfaceHolder holder, out nint nativeWindow)
    {
        if (holder.Surface is not { IsValid: true } surface)
            throw new InvalidOperationException("Android SurfaceHolder has no valid surface.");
        nativeWindow = AndroidNative.ANativeWindow_fromSurface(JniEnvironment.EnvironmentPointer, surface.Handle);
        if (nativeWindow == 0)
            throw new InvalidOperationException("ANativeWindow_fromSurface returned null.");
        WGPUSurfaceSourceAndroidNativeWindow source = new()
        {
            Chain = new WGPUChainedStruct { SType = WGPUSType.SurfaceSourceAndroidNativeWindow },
            Window = (void*)nativeWindow,
        };
        WGPUSurface wgpuSurface = context.CreateSurface(&source.Chain);
        if (wgpuSurface.IsNull)
        {
            AndroidNative.ANativeWindow_release(nativeWindow);
            nativeWindow = 0;
            throw new InvalidOperationException("The device cannot present to this window's surface.");
        }

        return wgpuSurface;
    }

    internal static (nint NativeWindow, WGPUSurface Surface, WgpuContext Context) CreateContextAndSurface(ISurfaceHolder holder)
    {
        AndroidSurface? surface = holder.Surface;
        if (surface is null || !surface.IsValid)
            throw new InvalidOperationException("Android SurfaceHolder has no valid surface.");

        nint nativeWindow = AndroidNative.ANativeWindow_fromSurface(JniEnvironment.EnvironmentPointer, surface.Handle);
        if (nativeWindow == 0)
            throw new InvalidOperationException("ANativeWindow_fromSurface returned null.");

        WgpuContext? context = null;
        try
        {
            WGPUSurfaceSourceAndroidNativeWindow source = new()
            {
                Chain = new WGPUChainedStruct { SType = WGPUSType.SurfaceSourceAndroidNativeWindow },
                Window = (void*)nativeWindow,
            };
            context = WgpuContext.ForSurface(WgpuDisplay.None, &source.Chain, out WGPUSurface wgpuSurface);
            return (nativeWindow, wgpuSurface, context);
        }
        catch
        {
            context?.Dispose();
            AndroidNative.ANativeWindow_release(nativeWindow);
            throw;
        }
    }

    private void ReleaseNativeWindow()
    {
        nint window = _nativeWindow;
        _nativeWindow = 0;
        if (window != 0)
            AndroidNative.ANativeWindow_release(window);
    }

    private static float ReadScale(View? view)
    {
        float density = (view?.Resources ?? global::Android.App.Application.Context.Resources)?.DisplayMetrics?.Density ?? 1f;
        return density > 0 && float.IsFinite(density) ? density : 1f;
    }

    private sealed class FrameCallback(AndroidWindow window) : Java.Lang.Object, Choreographer.IFrameCallback
    {
        public void DoFrame(long frameTimeNanos) => window.DoFrame(frameTimeNanos);
    }
}
