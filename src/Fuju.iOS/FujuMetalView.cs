extern alias ios;

using ios::CoreAnimation;
using ios::CoreGraphics;
using ios::Foundation;
using Fuju.Platform;
using ios::ObjCRuntime;
using ios::UIKit;

namespace Fuju.iOS;

/// <summary>
/// Full-bounds <see cref="UIView"/> backed by a <see cref="CAMetalLayer"/>, routing multi-touch, hardware keys,
/// pointer hover/scroll, safe-area changes, the keyboard's text and input methods (<see cref="IUITextInput"/>, in
/// <c>FujuMetalView.TextInput.cs</c>) and VoiceOver accessibility for <see cref="iOSWindow"/>.
/// </summary>
internal sealed partial class FujuMetalView : UIView
{
    private iOSWindow? _window;
    private iOSAccessibility? _accessibility;

    public FujuMetalView(CGRect frame)
        : base(frame)
    {
        MultipleTouchEnabled = true;
        UserInteractionEnabled = true;
        AutoresizingMask = UIViewAutoresizing.FlexibleWidth | UIViewAutoresizing.FlexibleHeight;

        var hover = new UIHoverGestureRecognizer(OnHoverGesture);
        AddGestureRecognizer(hover);

        var panScroll = new UIPanGestureRecognizer(OnScrollGesture)
        {
            MinimumNumberOfTouches = 0,
            MaximumNumberOfTouches = 0,
            AllowedScrollTypesMask = UIScrollTypeMask.Discrete | UIScrollTypeMask.Continuous,
        };
        AddGestureRecognizer(panScroll);

        // A trackpad's pinch and rotation, recognised together. Fingers on the screen are not these recognizers': the
        // core recognises their pinch from the touches themselves.
        var pinch = new UIPinchGestureRecognizer(OnPinchGesture)
        {
            AllowedTouchTypes = [new NSNumber((long)UITouchType.IndirectPointer)],
            ShouldRecognizeSimultaneously = static (_, other) => other is UIRotationGestureRecognizer,
        };
        AddGestureRecognizer(pinch);
        var rotation = new UIRotationGestureRecognizer(OnRotationGesture)
        {
            AllowedTouchTypes = [new NSNumber((long)UITouchType.IndirectPointer)],
            ShouldRecognizeSimultaneously = static (_, other) => other is UIPinchGestureRecognizer,
        };
        AddGestureRecognizer(rotation);
    }

    [Export("layerClass")]
    public static Class LayerClass => new(typeof(CAMetalLayer));

    internal CAMetalLayer MetalLayer => (CAMetalLayer)Layer;

    internal void AttachWindow(iOSWindow window) => _window = window;

    internal void DetachWindow() => _window = null;

    internal void AttachAccessibility(iOSAccessibility accessibility) => _accessibility = accessibility;

    internal void DetachAccessibility() => _accessibility = null;

    public override bool CanBecomeFirstResponder => true;

    public override void LayoutSubviews()
    {
        base.LayoutSubviews();
        _window?.OnGeometryChanged();
    }

    public override void SafeAreaInsetsDidChange()
    {
        base.SafeAreaInsetsDidChange();
        _window?.OnSafeAreaInsetsChanged();
    }

    public override bool PointInside(CGPoint point, UIEvent? uievent) =>
        base.PointInside(point, uievent) && (_window is not { } window || window.TakesTouchAt(point));

    // A touch that lands on another view inside this one (an embedded web view) is a press outside the popups.
    public override UIView? HitTest(CGPoint point, UIEvent? uievent)
    {
        UIView? hit = base.HitTest(point, uievent);
        if (hit is not null and not FujuMetalView && uievent is { Type: UIEventType.Touches } && _window is { } window)
            window.OnTouchOnOtherView(uievent.Timestamp);
        return hit;
    }

    // The touches are the view's own: not passed on to the next responder, which for a popup's view is the main
    // window's view, where the same touch would land again as a press outside the popup.
    public override void TouchesBegan(NSSet touches, UIEvent? evt)
    {
        _window?.OnTouches(touches, evt, PointerEventKind.Down);
    }

    public override void TouchesMoved(NSSet touches, UIEvent? evt)
    {
        _window?.OnTouches(touches, evt, PointerEventKind.Move);
    }

    public override void TouchesEnded(NSSet touches, UIEvent? evt)
    {
        _window?.OnTouches(touches, evt, PointerEventKind.Up);
    }

    public override void TouchesCancelled(NSSet touches, UIEvent? evt)
    {
        _window?.OnTouches(touches, evt, PointerEventKind.Cancel);
    }

    public override void PressesBegan(NSSet<UIPress> presses, UIPressesEvent? evt)
    {
        // While an input method composes, its keys are its own, as AppKit gives them to the input context.
        if (_window is { IsComposing: false } window && window.OnPresses(presses, KeyEventKind.Down))
            return;
        base.PressesBegan(presses, evt!);
    }

    public override void PressesEnded(NSSet<UIPress> presses, UIPressesEvent? evt)
    {
        if (_window is { IsComposing: false } window && window.OnPresses(presses, KeyEventKind.Up))
            return;
        base.PressesEnded(presses, evt!);
    }

    private void OnHoverGesture(UIHoverGestureRecognizer recognizer)
    {
        CGPoint pt = recognizer.LocationInView(this);
        _window?.OnHover(recognizer.State, pt);
    }

    private void OnPinchGesture(UIPinchGestureRecognizer recognizer) =>
        _window?.OnPinch(recognizer.State, recognizer.LocationInView(this), rotate: false, (float)recognizer.Scale);

    private void OnRotationGesture(UIRotationGestureRecognizer recognizer) =>
        _window?.OnPinch(recognizer.State, recognizer.LocationInView(this), rotate: true, (float)recognizer.Rotation);

    private void OnScrollGesture(UIPanGestureRecognizer recognizer)
    {
        CGPoint translation = recognizer.TranslationInView(this);
        CGPoint location = recognizer.LocationInView(this);
        _window?.OnScroll(recognizer, location, translation);
        recognizer.SetTranslation(CGPoint.Empty, this);
    }

    // ---- Accessibility (AccessKit iOS) ----

    public override bool IsAccessibilityElement
    {
        get => iOSAccessibility.IsSupported && _accessibility is { } a ? a.IsAccessibilityElement : base.IsAccessibilityElement;
        set => base.IsAccessibilityElement = value;
    }

    // UIKit asks the view itself for these (the UIAccessibilityContainer and hit-test informal protocols), the
    // selectors AccessKit's own subclassing adapter overrides.
    [Export("accessibilityElements")]
    public NSArray? AccessKitElements =>
        iOSAccessibility.IsSupported && _accessibility is { } a ? a.GetAccessibilityElements() : null;

    [Export("accessibilityHitTest:")]
    public NSObject? AccessKitHitTest(CGPoint point) =>
        iOSAccessibility.IsSupported && _accessibility is { } a ? a.AccessibilityHitTest(point) : null;
}
