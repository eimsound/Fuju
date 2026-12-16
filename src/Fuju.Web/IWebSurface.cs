using Fuju.Platform;
using Fuju.Web.Interop;

namespace Fuju.Web;

/// <summary>
/// A web platform canvas surface (a <see cref="WebWindow"/> or a <see cref="WebPopup"/>) that receives frame,
/// geometry, pointer, wheel, context and dismissal notifications from the page.
/// </summary>
internal interface IWebSurface : IPlatformDropTarget
{
    WebDropTarget? DropTarget { get; set; }

    void IPlatformDropTarget.EnableDrop(IDropEvents events)
    {
        DropTarget = new WebDropTarget(events);
        Browser.fuju_web_enable_drop(Id);
    }

    /// <summary>The page's numeric identifier for this surface.</summary>
    int Id { get; }

    /// <summary>Whether this surface has been closed.</summary>
    bool IsClosed { get; }

    void DeliverFrame(TimeSpan time);

    void DeliverResize(double cssWidth, double cssHeight, int pixelWidth, int pixelHeight, double ratio);

    void DeliverPointer(int kind, uint pointerId, int type, int button, int clickCount, double x, double y, int modifiers, TimeSpan time);

    void DeliverWheel(double x, double y, double deltaX, double deltaY, int deltaMode, bool notched, int modifiers, TimeSpan time);

    void DeliverPinch(in PinchEvent pinchEvent);

    void DeliverContext(bool restored);

    void DeliverCloseRequested();

    void OnGpuLost();

    void OnGpuRestored();

    void OnEffectValidationFailed();
}

/// <summary>A window or popup capable of owning child <see cref="WebPopup"/> surfaces.</summary>
internal interface IWebPopupOwner
{
    int Id { get; }

    int RootWindowId { get; }

    int ZIndex { get; }

    /// <summary>The page's device pixels per CSS pixel, which a popup's placement is rounded to.</summary>
    float Scale { get; }

    bool IsClosed { get; }

    void RegisterPopup(WebPopup popup);

    void UnregisterPopup(WebPopup popup);

    void ForwardPopupTextInput(WebPopup sourcePopup, in TextInputState state, Point surfaceOffsetInRoot);
}
