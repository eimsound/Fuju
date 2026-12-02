using CoreAnimation;
using CoreGraphics;
using Foundation;
using Fuju.Platform;
using ObjCRuntime;
using UIKit;

namespace Fuju.iOS;

/// <summary>
/// Full-bounds <see cref="UIView"/> backed by a <see cref="CAMetalLayer"/>, routing multi-touch, hardware keys,
/// pointer hover/scroll, safe-area changes, software keyboard text input (<see cref="IUIKeyInput"/>) and
/// VoiceOver accessibility for <see cref="iOSWindow"/>.
/// </summary>
internal sealed class FujuMetalView : UIView, IUIKeyInput, IUITextInputTraits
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

    public override void TouchesBegan(NSSet touches, UIEvent? evt)
    {
        base.TouchesBegan(touches, evt);
        _window?.OnTouches(touches, evt, PointerEventKind.Down);
    }

    public override void TouchesMoved(NSSet touches, UIEvent? evt)
    {
        base.TouchesMoved(touches, evt);
        _window?.OnTouches(touches, evt, PointerEventKind.Move);
    }

    public override void TouchesEnded(NSSet touches, UIEvent? evt)
    {
        base.TouchesEnded(touches, evt);
        _window?.OnTouches(touches, evt, PointerEventKind.Up);
    }

    public override void TouchesCancelled(NSSet touches, UIEvent? evt)
    {
        base.TouchesCancelled(touches, evt);
        _window?.OnTouches(touches, evt, PointerEventKind.Cancel);
    }

    public override void PressesBegan(NSSet<UIPress> presses, UIPressesEvent? evt)
    {
        if (_window is { } window && window.OnPresses(presses, KeyEventKind.Down))
            return;
        base.PressesBegan(presses, evt);
    }

    public override void PressesEnded(NSSet<UIPress> presses, UIPressesEvent? evt)
    {
        if (_window is { } window && window.OnPresses(presses, KeyEventKind.Up))
            return;
        base.PressesEnded(presses, evt);
    }

    private void OnHoverGesture(UIHoverGestureRecognizer recognizer)
    {
        CGPoint pt = recognizer.LocationInView(this);
        _window?.OnHover(recognizer.State, pt);
    }

    private void OnScrollGesture(UIPanGestureRecognizer recognizer)
    {
        CGPoint translation = recognizer.TranslationInView(this);
        CGPoint location = recognizer.LocationInView(this);
        _window?.OnScroll(recognizer, location, translation);
        recognizer.SetTranslation(CGPoint.Empty, this);
    }

    // ---- Software keyboard (UIKeyInput / UITextInputTraits) ----

    [Export("hasText")]
    public bool HasText => true;

    [Export("insertText:")]
    public void InsertText(string text) => _window?.OnTextInsert(text);

    [Export("deleteBackward")]
    public void DeleteBackward() => _window?.OnTextDeleteBackward();

    [Export("keyboardType")]
    public UIKeyboardType KeyboardType { get; set; } = UIKeyboardType.Default;

    [Export("returnKeyType")]
    public UIReturnKeyType ReturnKeyType { get; set; } = UIReturnKeyType.Default;

    [Export("autocorrectionType")]
    public UITextAutocorrectionType AutocorrectionType { get; set; } = UITextAutocorrectionType.Default;

    [Export("secureTextEntry")]
    public bool SecureTextEntry { get; set; }

    internal void ApplyTextTraits(TextInputPurpose purpose)
    {
        SecureTextEntry = purpose == TextInputPurpose.Password;
        KeyboardType = purpose switch
        {
            TextInputPurpose.Number => UIKeyboardType.DecimalPad,
            TextInputPurpose.Phone => UIKeyboardType.PhonePad,
            TextInputPurpose.Email => UIKeyboardType.EmailAddress,
            TextInputPurpose.Url => UIKeyboardType.Url,
            _ => UIKeyboardType.Default,
        };
        ReturnKeyType = purpose switch
        {
            TextInputPurpose.Search => UIReturnKeyType.Search,
            TextInputPurpose.Url => UIReturnKeyType.Go,
            TextInputPurpose.MultilineText => UIReturnKeyType.Default,
            _ => UIReturnKeyType.Done,
        };
    }

    // ---- Accessibility (AccessKit iOS) ----

    public override bool IsAccessibilityElement
    {
        get => iOSAccessibility.IsSupported && _accessibility is { } a ? a.IsAccessibilityElement : base.IsAccessibilityElement;
        set => base.IsAccessibilityElement = value;
    }

    public override nint AccessibilityElementCount() =>
        iOSAccessibility.IsSupported && _accessibility?.GetAccessibilityElements() is { } elements
            ? elements.Length
            : base.AccessibilityElementCount();

    public override NSObject? GetAccessibilityElementAt(nint index) =>
        iOSAccessibility.IsSupported && _accessibility?.GetAccessibilityElements() is { } elements && index >= 0 && index < elements.Length
            ? elements[(int)index]
            : base.GetAccessibilityElementAt(index);

    public override NSObject? AccessibilityHitTest(CGPoint point, UIEvent? @event) =>
        iOSAccessibility.IsSupported && _accessibility?.AccessibilityHitTest(point) is { } hit
            ? hit
            : base.AccessibilityHitTest(point, @event);
}
