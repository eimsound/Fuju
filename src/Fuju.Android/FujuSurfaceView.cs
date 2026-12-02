using Android.Content;
using Android.Graphics;
using Android.Runtime;
using Android.Views;
using Android.Views.Accessibility;
using Android.Views.InputMethods;
using Fuju.Android.Input;

namespace Fuju.Android;

/// <summary>
/// Full-screen <see cref="SurfaceView"/> backing an <see cref="AndroidWindow"/>: forwards surface lifecycle, window
/// insets, touch/pointer, scroll, keyboard, IME and accessibility callbacks.
/// </summary>
internal sealed class FujuSurfaceView : SurfaceView, ISurfaceHolderCallback, View.IOnApplyWindowInsetsListener
{
    private AndroidWindow? _window;
    private AndroidAccessibility? _accessibility;

    public FujuSurfaceView(Context context)
        : base(context)
    {
        Focusable = true;
        FocusableInTouchMode = true;
        SetFitsSystemWindows(false);
        ImportantForAccessibility = ImportantForAccessibility.Yes;
        Holder?.AddCallback(this);
        SetOnApplyWindowInsetsListener(this);
    }

    /// <summary>Called once the first non-empty surface is created, before a window is attached.</summary>
    internal Action<ISurfaceHolder, int, int>? FirstSurfaceReady { get; set; }

    internal void AttachWindow(AndroidWindow window) => _window = window;

    internal void DetachWindow() => _window = null;

    /// <summary>The window the view shows, until it goes.</summary>
    internal AndroidWindow? Window => _window;

    internal void AttachAccessibility(AndroidAccessibility accessibility) => _accessibility = accessibility;

    internal void DetachAccessibility() => _accessibility = null;

    public void SurfaceCreated(ISurfaceHolder holder) => _window?.OnSurfaceCreated(holder);

    public void SurfaceChanged(ISurfaceHolder holder, [GeneratedEnum] Format format, int width, int height)
    {
        if (_window is { } window)
        {
            window.OnSurfaceChanged(holder, width, height);
            return;
        }

        if (width > 0 && height > 0 && FirstSurfaceReady is { } ready)
        {
            FirstSurfaceReady = null;
            ready(holder, width, height);
        }
    }

    public void SurfaceDestroyed(ISurfaceHolder holder) => _window?.OnSurfaceDestroyed();

    public WindowInsets OnApplyWindowInsets(View v, WindowInsets insets)
    {
        _window?.OnApplyWindowInsets(insets);
        return insets;
    }

    public override bool OnCheckIsTextEditor() => _window?.IsTextInputActive ?? false;

    public override IInputConnection? OnCreateInputConnection(EditorInfo? outAttrs) =>
        _window?.CreateInputConnection(outAttrs);

    public override bool OnTouchEvent(MotionEvent? e) =>
        e is not null && _window is { } window ? window.OnTouchEvent(e) : base.OnTouchEvent(e);

    public override bool OnGenericMotionEvent(MotionEvent? e) =>
        e is not null && _window is { } window ? window.OnGenericMotionEvent(e) : base.OnGenericMotionEvent(e);

    public override bool OnKeyDown([GeneratedEnum] Keycode keyCode, KeyEvent? e) =>
        e is not null && _window is { } window && window.OnKey(Platform.KeyEventKind.Down, e)
            ? true
            : base.OnKeyDown(keyCode, e);

    public override bool OnKeyUp([GeneratedEnum] Keycode keyCode, KeyEvent? e) =>
        e is not null && _window is { } window && window.OnKey(Platform.KeyEventKind.Up, e)
            ? true
            : base.OnKeyUp(keyCode, e);

    protected override bool DispatchHoverEvent(MotionEvent? e)
    {
        if (AndroidAccessibility.IsSupported && e is not null && _accessibility is { } accessibility && accessibility.OnHoverEvent(e))
            return true;
        return base.DispatchHoverEvent(e);
    }

    public override AccessibilityNodeProvider? AccessibilityNodeProvider =>
        AndroidAccessibility.IsSupported && _accessibility is { } accessibility
            ? accessibility.Provider
            : base.AccessibilityNodeProvider;
}
