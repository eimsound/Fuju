using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;

namespace Fuju.Apple.Tests.Support;

/// <summary>
/// Synthesised AppKit mouse events, handed straight to a window's content view. Sending them through
/// the window instead would make it key and activate the application, taking focus from the user.
/// </summary>
internal static unsafe class NativeEvents
{
    // NSEventType values.
    public const nuint LeftMouseDown = 1;
    public const nuint LeftMouseUp = 2;
    public const nuint RightMouseDown = 3;
    public const nuint RightMouseUp = 4;
    public const nuint MouseMoved = 5;
    public const nuint LeftMouseDragged = 6;
    public const nuint MouseExited = 9;

    /// <summary><c>+[NSEvent mouseEventWithType:location:modifierFlags:timestamp:windowNumber:context:eventNumber:clickCount:pressure:]</c>.</summary>
    /// <param name="type">The event type.</param>
    /// <param name="x">The x position in window coordinates.</param>
    /// <param name="y">The y position in window coordinates, whose origin is at the bottom-left of the content.</param>
    /// <param name="windowNumber">The window's number.</param>
    public static nint Mouse(nuint type, double x, double y, nint windowNumber)
    {
        var send = (delegate* unmanaged<nint, nint, nuint, CGPoint, nuint, double, long, nint, long, long, float, nint>)
            LibSystem.Symbol("objc_msgSend"u8);
        return send(ObjC.Class("NSEvent"u8), ObjC.Sel("mouseEventWithType:location:modifierFlags:timestamp:windowNumber:context:eventNumber:clickCount:pressure:"u8),
            type, new CGPoint(x, y), 0, 0, windowNumber, 0, 0, 1, 1);
    }

    /// <summary><c>+[NSEvent enterExitEventWithType:location:modifierFlags:timestamp:windowNumber:context:eventNumber:trackingNumber:userData:]</c> for an exit.</summary>
    public static nint Exit(double x, double y, nint windowNumber)
    {
        var send = (delegate* unmanaged<nint, nint, nuint, CGPoint, nuint, double, long, nint, long, long, nint, nint>)
            LibSystem.Symbol("objc_msgSend"u8);
        return send(ObjC.Class("NSEvent"u8), ObjC.Sel("enterExitEventWithType:location:modifierFlags:timestamp:windowNumber:context:eventNumber:trackingNumber:userData:"u8),
            MouseExited, new CGPoint(x, y), 0, 0, windowNumber, 0, 0, 0, 0);
    }

    public const nuint KeyDownType = 10;
    public const nuint KeyUpType = 11;
    public const nuint FlagsChangedType = 12;

    /// <summary>
    /// <c>+[NSEvent keyEventWithType:location:modifierFlags:timestamp:windowNumber:context:characters:charactersIgnoringModifiers:isARepeat:keyCode:]</c>.
    /// </summary>
    public static nint Key(nuint type, ushort keyCode, string characters, string charactersIgnoringModifiers, nuint flags = 0, bool repeat = false, nint windowNumber = 0)
    {
        var send = (delegate* unmanaged<nint, nint, nuint, CGPoint, nuint, double, nint, nint, nint, nint, byte, ushort, nint>)
            LibSystem.Symbol("objc_msgSend"u8);
        nint chars = Foundation.NewString(characters);
        nint ignoring = Foundation.NewString(charactersIgnoringModifiers);
        nint ev = send(ObjC.Class("NSEvent"u8),
            ObjC.Sel("keyEventWithType:location:modifierFlags:timestamp:windowNumber:context:characters:charactersIgnoringModifiers:isARepeat:keyCode:"u8),
            type, default, flags, 0, windowNumber, 0, chars, ignoring, repeat ? (byte)1 : (byte)0, keyCode);
        ObjC.Release(chars);
        ObjC.Release(ignoring);
        return ev;
    }

    /// <summary>Calls the view's handler for a mouse event at a point in top-left logical window coordinates.</summary>
    public static void Deliver(MacWindow window, ReadOnlySpan<byte> selector, nuint type, Point point)
    {
        nint number = (nint)Msg.Int(window.NativeWindow, ObjC.Sel("windowNumber"u8));
        double y = window.Size.Height - point.Y;
        Msg.Void(window.NativeView, ObjC.Sel(selector), Mouse(type, point.X, y, number));
    }

    /// <summary>A primary-button click at a point in top-left logical window coordinates: move, press, release.</summary>
    public static void Click(MacWindow window, Point point)
    {
        Deliver(window, "mouseMoved:"u8, MouseMoved, point);
        Deliver(window, "mouseDown:"u8, LeftMouseDown, point);
        Deliver(window, "mouseUp:"u8, LeftMouseUp, point);
    }
}
