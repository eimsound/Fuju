using Fuju.Apple.Interop;

namespace Fuju.Apple.MacOS;

/// <summary>The AppKit and QuartzCore selectors, classes and constants used by the macOS platform layer.</summary>
internal static class AppKit
{
    private static bool s_loaded;

    /// <summary>
    /// Loads AppKit and QuartzCore. Their classes are looked up by name, so nothing else guarantees
    /// that the images are in the process (on the JIT runtime nothing does).
    /// </summary>
    internal static void EnsureLoaded()
    {
        if (s_loaded)
            return;
        UIFramework.EnsureLoaded();
        LibSystem.LoadFramework(Libraries.QuartzCore);
        s_loaded = true;
    }

    internal static class Sel
    {
        // NSApplication
        internal static readonly nint SharedApplication = ObjC.Sel("sharedApplication"u8);
        internal static readonly nint SetActivationPolicy = ObjC.Sel("setActivationPolicy:"u8);
        internal static readonly nint SetDelegate = ObjC.Sel("setDelegate:"u8);
        internal static readonly nint SetMainMenu = ObjC.Sel("setMainMenu:"u8);
        internal static readonly nint Run = ObjC.Sel("run"u8);
        internal static readonly nint Stop = ObjC.Sel("stop:"u8);
        internal static readonly nint Terminate = ObjC.Sel("terminate:"u8);
        internal static readonly nint PostEventAtStart = ObjC.Sel("postEvent:atStart:"u8);
        internal static readonly nint OtherEvent = ObjC.Sel("otherEventWithType:location:modifierFlags:timestamp:windowNumber:context:subtype:data1:data2:"u8);
        internal static readonly nint PerformSelectorWithObjectAfterDelay = ObjC.Sel("performSelector:withObject:afterDelay:"u8);

        // Menus
        internal static readonly nint AddItem = ObjC.Sel("addItem:"u8);
        internal static readonly nint SetSubmenu = ObjC.Sel("setSubmenu:"u8);
        internal static readonly nint InitWithTitleActionKeyEquivalent = ObjC.Sel("initWithTitle:action:keyEquivalent:"u8);
        internal static readonly nint ProcessInfo = ObjC.Sel("processInfo"u8);
        internal static readonly nint ProcessName = ObjC.Sel("processName"u8);
        internal static readonly nint MainBundle = ObjC.Sel("mainBundle"u8);
        internal static readonly nint BundlePath = ObjC.Sel("bundlePath"u8);
        internal static readonly nint ObjectForInfoDictionaryKey = ObjC.Sel("objectForInfoDictionaryKey:"u8);

        // NSWindow
        internal static readonly nint InitWithContentRect = ObjC.Sel("initWithContentRect:styleMask:backing:defer:"u8);
        internal static readonly nint SetReleasedWhenClosed = ObjC.Sel("setReleasedWhenClosed:"u8);
        internal static readonly nint SetTitle = ObjC.Sel("setTitle:"u8);
        internal static readonly nint Center = ObjC.Sel("center"u8);
        internal static readonly nint SetContentView = ObjC.Sel("setContentView:"u8);
        internal static readonly nint MakeKeyAndOrderFront = ObjC.Sel("makeKeyAndOrderFront:"u8);
        internal static readonly nint OrderFrontRegardless = ObjC.Sel("orderFrontRegardless"u8);
        internal static readonly nint Close = ObjC.Sel("close"u8);
        internal static readonly nint BackingScaleFactor = ObjC.Sel("backingScaleFactor"u8);
        internal static readonly nint SetContentSize = ObjC.Sel("setContentSize:"u8);

        // NSView
        internal static readonly nint InitWithFrame = ObjC.Sel("initWithFrame:"u8);
        internal static readonly nint SetLayer = ObjC.Sel("setLayer:"u8);
        internal static readonly nint SetWantsLayer = ObjC.Sel("setWantsLayer:"u8);
        internal static readonly nint Bounds = ObjC.Sel("bounds"u8);
        internal static readonly nint Window = ObjC.Sel("window"u8);
        internal static readonly nint InLiveResize = ObjC.Sel("inLiveResize"u8);
        internal static readonly nint ConvertPointFromView = ObjC.Sel("convertPoint:fromView:"u8);
        internal static readonly nint ConvertRectToBacking = ObjC.Sel("convertRectToBacking:"u8);
        internal static readonly nint AddTrackingArea = ObjC.Sel("addTrackingArea:"u8);
        internal static readonly nint InitWithRectOptionsOwnerUserInfo = ObjC.Sel("initWithRect:options:owner:userInfo:"u8);
        internal static readonly nint DisplayLinkWithTargetSelector = ObjC.Sel("displayLinkWithTarget:selector:"u8);

        // NSEvent
        internal static readonly nint LocationInWindow = ObjC.Sel("locationInWindow"u8);
        internal static readonly nint ButtonNumber = ObjC.Sel("buttonNumber"u8);

        // CADisplayLink
        internal static readonly nint AddToRunLoopForMode = ObjC.Sel("addToRunLoop:forMode:"u8);
        internal static readonly nint SetPaused = ObjC.Sel("setPaused:"u8);
        internal static readonly nint Invalidate = ObjC.Sel("invalidate"u8);
        internal static readonly nint TargetTimestamp = ObjC.Sel("targetTimestamp"u8);

        // CALayer
        internal static readonly nint Layer = ObjC.Sel("layer"u8);
        internal static readonly nint SetContentsScale = ObjC.Sel("setContentsScale:"u8);

        // NSObject
        internal static readonly nint Release = ObjC.Sel("release"u8);
        internal static readonly nint Autorelease = ObjC.Sel("autorelease"u8);

        // Keyboard: NSEvent, NSString, NSResponder, NSTextInputContext
        internal static readonly nint KeyCode = ObjC.Sel("keyCode"u8);
        internal static readonly nint ModifierFlags = ObjC.Sel("modifierFlags"u8);
        internal static readonly nint Characters = ObjC.Sel("characters"u8);
        internal static readonly nint CharactersIgnoringModifiers = ObjC.Sel("charactersIgnoringModifiers"u8);
        internal static readonly nint IsARepeat = ObjC.Sel("isARepeat"u8);
        internal static readonly nint CharacterAtIndex = ObjC.Sel("characterAtIndex:"u8);
        internal static readonly nint InputContext = ObjC.Sel("inputContext"u8);
        internal static readonly nint HandleEvent = ObjC.Sel("handleEvent:"u8);
        internal static readonly nint DiscardMarkedText = ObjC.Sel("discardMarkedText"u8);
        internal static readonly nint InvalidateCharacterCoordinates = ObjC.Sel("invalidateCharacterCoordinates"u8);
        internal static readonly nint MakeFirstResponder = ObjC.Sel("makeFirstResponder:"u8);
        internal static readonly nint Array = ObjC.Sel("array"u8);
        internal static readonly nint InitWithString = ObjC.Sel("initWithString:"u8);

        // Mouse and scroll: NSEvent
        internal static readonly nint ClickCount = ObjC.Sel("clickCount"u8);
        internal static readonly nint ScrollingDeltaX = ObjC.Sel("scrollingDeltaX"u8);
        internal static readonly nint ScrollingDeltaY = ObjC.Sel("scrollingDeltaY"u8);
        internal static readonly nint HasPreciseScrollingDeltas = ObjC.Sel("hasPreciseScrollingDeltas"u8);
        internal static readonly nint Phase = ObjC.Sel("phase"u8);
        internal static readonly nint MomentumPhase = ObjC.Sel("momentumPhase"u8);
        internal static readonly nint Magnification = ObjC.Sel("magnification"u8);
        internal static readonly nint Timestamp = ObjC.Sel("timestamp"u8);
        internal static readonly nint Rotation = ObjC.Sel("rotation"u8);

        // Focus and geometry: NSWindow, NSApplication, NSView
        internal static readonly nint IsKeyWindow = ObjC.Sel("isKeyWindow"u8);
        internal static readonly nint IsActive = ObjC.Sel("isActive"u8);
        internal static readonly nint ConvertRectToView = ObjC.Sel("convertRect:toView:"u8);
        internal static readonly nint ConvertRectToScreen = ObjC.Sel("convertRectToScreen:"u8);
        internal static readonly nint ConvertRectFromScreen = ObjC.Sel("convertRectFromScreen:"u8);
        internal static readonly nint MouseLocationOutsideOfEventStream = ObjC.Sel("mouseLocationOutsideOfEventStream"u8);

        // NSCursor
        internal static readonly nint Set = ObjC.Sel("set"u8);
        internal static readonly nint Hide = ObjC.Sel("hide"u8);
        internal static readonly nint Unhide = ObjC.Sel("unhide"u8);
        internal static readonly nint CurrentCursor = ObjC.Sel("currentCursor"u8);
        internal static readonly nint ArrowCursor = ObjC.Sel("arrowCursor"u8);
        internal static readonly nint PointingHandCursor = ObjC.Sel("pointingHandCursor"u8);
        internal static readonly nint IBeamCursor = ObjC.Sel("IBeamCursor"u8);
        internal static readonly nint IBeamCursorForVerticalLayout = ObjC.Sel("IBeamCursorForVerticalLayout"u8);
        internal static readonly nint CrosshairCursor = ObjC.Sel("crosshairCursor"u8);
        internal static readonly nint OpenHandCursor = ObjC.Sel("openHandCursor"u8);
        internal static readonly nint ClosedHandCursor = ObjC.Sel("closedHandCursor"u8);
        internal static readonly nint OperationNotAllowedCursor = ObjC.Sel("operationNotAllowedCursor"u8);
        internal static readonly nint DragCopyCursor = ObjC.Sel("dragCopyCursor"u8);
        internal static readonly nint DragLinkCursor = ObjC.Sel("dragLinkCursor"u8);
        internal static readonly nint ContextualMenuCursor = ObjC.Sel("contextualMenuCursor"u8);
        internal static readonly nint ColumnResizeCursor = ObjC.Sel("columnResizeCursor"u8);
        internal static readonly nint RowResizeCursor = ObjC.Sel("rowResizeCursor"u8);
        internal static readonly nint ZoomInCursor = ObjC.Sel("zoomInCursor"u8);
        internal static readonly nint ZoomOutCursor = ObjC.Sel("zoomOutCursor"u8);
        internal static readonly nint FrameResizeCursorFromPositionInDirections = ObjC.Sel("frameResizeCursorFromPosition:inDirections:"u8);

        // NSPasteboard
        internal static readonly nint GeneralPasteboard = ObjC.Sel("generalPasteboard"u8);
        internal static readonly nint ClearContents = ObjC.Sel("clearContents"u8);
        internal static readonly nint SetStringForType = ObjC.Sel("setString:forType:"u8);
        internal static readonly nint StringForType = ObjC.Sel("stringForType:"u8);
        internal static readonly nint DataForType = ObjC.Sel("dataForType:"u8);
        internal static readonly nint SetDataForType = ObjC.Sel("setData:forType:"u8);
    }

    // NSEventPhase
    internal const nuint EventPhaseBegan = 1 << 0;
    internal const nuint EventPhaseStationary = 1 << 1;
    internal const nuint EventPhaseChanged = 1 << 2;
    internal const nuint EventPhaseEnded = 1 << 3;
    internal const nuint EventPhaseCancelled = 1 << 4;
    internal const nuint EventPhaseMayBegin = 1 << 5;

    // NSCursorFrameResizePosition and NSCursorFrameResizeDirections
    internal const nuint FrameResizeTop = 1 << 0;
    internal const nuint FrameResizeLeft = 1 << 1;
    internal const nuint FrameResizeRight = 1 << 3;
    internal const nuint FrameResizeDirectionsAll = 3;

    internal const nuint TrackingCursorUpdate = 0x04;
    internal const nuint TrackingActiveInActiveApp = 0x40;

    internal const nuint WindowStyleMaskTitled = 1 << 0;
    internal const nuint WindowStyleMaskClosable = 1 << 1;
    internal const nuint WindowStyleMaskMiniaturizable = 1 << 2;
    internal const nuint WindowStyleMaskResizable = 1 << 3;
    internal const nuint BackingStoreBuffered = 2;
    internal const long ActivationPolicyRegular = 0;
    internal const long ActivationPolicyAccessory = 1;
    internal const nuint EventTypeLeftMouseDown = 1;
    internal const nuint EventTypeRightMouseDown = 3;
    internal const nuint EventTypeOtherMouseDown = 25;
    internal const nuint EventTypeLeftMouseDragged = 6;
    internal const nuint EventTypeRightMouseDragged = 7;
    internal const nuint EventTypeOtherMouseDragged = 27;
    internal const nuint EventTypeApplicationDefined = 15;
    internal const nuint TerminateCancel = 0;
    internal const nuint TerminateNow = 1;

    internal const nuint TrackingMouseEnteredAndExited = 0x01;
    internal const nuint TrackingMouseMoved = 0x02;
    internal const nuint TrackingActiveAlways = 0x80;
    internal const nuint TrackingInVisibleRect = 0x200;
}
