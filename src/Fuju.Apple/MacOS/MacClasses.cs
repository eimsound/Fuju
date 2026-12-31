using System.Runtime.InteropServices;
using Fuju.Apple.Interop;
using Fuju.Platform;

namespace Fuju.Apple.MacOS;

/// <summary>
/// The Objective-C classes AppKit calls back into, defined at run time: the application delegate,
/// the window delegate and the content view. Their methods are the <c>[UnmanagedCallersOnly]</c>
/// functions below.
/// </summary>
/// <remarks>
/// <para>
/// Each instance stores a <see cref="GCHandle"/> to its managed owner in an instance variable,
/// read with one pointer load per callback. The owner clears it before the handle is freed, so a
/// callback arriving late finds zero and does nothing.
/// </para>
/// <para>
/// Every callback catches all exceptions and hands them to <see cref="CallbackErrors"/>: an exception
/// must never unwind into AppKit's frames.
/// </para>
/// </remarks>
internal static unsafe class MacClasses
{
    internal static class Sel
    {
        internal static readonly nint ApplicationDidFinishLaunching = ObjC.Sel("applicationDidFinishLaunching:"u8);
        internal static readonly nint ApplicationShouldTerminate = ObjC.Sel("applicationShouldTerminate:"u8);
        internal static readonly nint ApplicationShouldHandleReopen = ObjC.Sel("applicationShouldHandleReopen:hasVisibleWindows:"u8);
        internal static readonly nint FujuReady = ObjC.Sel("fujuReady:"u8);
        internal static readonly nint FujuReturnToDock = ObjC.Sel("fujuReturnToDock:"u8);

        internal static readonly nint WindowShouldClose = ObjC.Sel("windowShouldClose:"u8);
        internal static readonly nint WindowWillClose = ObjC.Sel("windowWillClose:"u8);
        internal static readonly nint WindowWillMove = ObjC.Sel("windowWillMove:"u8);
        internal static readonly nint SendEvent = ObjC.Sel("sendEvent:"u8);
        internal static readonly nint Type = ObjC.Sel("type"u8);
        internal static readonly nint ContentView = ObjC.Sel("contentView"u8);
        internal static readonly nint Frame = ObjC.Sel("frame"u8);
        internal static readonly nint Delegate = ObjC.Sel("delegate"u8);
        internal static readonly nint WindowWillStartLiveResize = ObjC.Sel("windowWillStartLiveResize:"u8);
        internal static readonly nint WindowDidMiniaturize = ObjC.Sel("windowDidMiniaturize:"u8);
        internal static readonly nint WindowDidDeminiaturize = ObjC.Sel("windowDidDeminiaturize:"u8);
        internal static readonly nint WindowDidResize = ObjC.Sel("windowDidResize:"u8);
        internal static readonly nint WindowDidMove = ObjC.Sel("windowDidMove:"u8);
        internal static readonly nint WindowDidEnterFullScreen = ObjC.Sel("windowDidEnterFullScreen:"u8);
        internal static readonly nint WindowDidExitFullScreen = ObjC.Sel("windowDidExitFullScreen:"u8);
        internal static readonly nint WindowDidChangeOcclusionState = ObjC.Sel("windowDidChangeOcclusionState:"u8);

        internal static readonly nint IsFlipped = ObjC.Sel("isFlipped"u8);
        internal static readonly nint AcceptsFirstMouse = ObjC.Sel("acceptsFirstMouse:"u8);
        internal static readonly nint SetFrameSize = ObjC.Sel("setFrameSize:"u8);
        internal static readonly nint ViewWillStartLiveResize = ObjC.Sel("viewWillStartLiveResize"u8);
        internal static readonly nint ViewDidEndLiveResize = ObjC.Sel("viewDidEndLiveResize"u8);
        internal static readonly nint ViewDidChangeBackingProperties = ObjC.Sel("viewDidChangeBackingProperties"u8);
        internal static readonly nint MouseDown = ObjC.Sel("mouseDown:"u8);
        internal static readonly nint MouseUp = ObjC.Sel("mouseUp:"u8);
        internal static readonly nint RightMouseDown = ObjC.Sel("rightMouseDown:"u8);
        internal static readonly nint RightMouseUp = ObjC.Sel("rightMouseUp:"u8);
        internal static readonly nint OtherMouseDown = ObjC.Sel("otherMouseDown:"u8);
        internal static readonly nint OtherMouseUp = ObjC.Sel("otherMouseUp:"u8);
        internal static readonly nint MouseMoved = ObjC.Sel("mouseMoved:"u8);
        internal static readonly nint MouseDragged = ObjC.Sel("mouseDragged:"u8);
        internal static readonly nint RightMouseDragged = ObjC.Sel("rightMouseDragged:"u8);
        internal static readonly nint OtherMouseDragged = ObjC.Sel("otherMouseDragged:"u8);
        internal static readonly nint MouseExited = ObjC.Sel("mouseExited:"u8);
        internal static readonly nint FujuDisplayLinkFired = ObjC.Sel("fujuDisplayLinkFired:"u8);

        internal static readonly nint ApplicationDidBecomeActive = ObjC.Sel("applicationDidBecomeActive:"u8);
        internal static readonly nint ApplicationDidResignActive = ObjC.Sel("applicationDidResignActive:"u8);
        internal static readonly nint WindowDidBecomeKey = ObjC.Sel("windowDidBecomeKey:"u8);
        internal static readonly nint WindowDidResignKey = ObjC.Sel("windowDidResignKey:"u8);

        internal static readonly nint AcceptsFirstResponder = ObjC.Sel("acceptsFirstResponder"u8);
        internal static readonly nint KeyDown = ObjC.Sel("keyDown:"u8);
        internal static readonly nint KeyUp = ObjC.Sel("keyUp:"u8);
        internal static readonly nint FlagsChanged = ObjC.Sel("flagsChanged:"u8);
        internal static readonly nint ScrollWheel = ObjC.Sel("scrollWheel:"u8);
        internal static readonly nint MagnifyWithEvent = ObjC.Sel("magnifyWithEvent:"u8);
        internal static readonly nint RotateWithEvent = ObjC.Sel("rotateWithEvent:"u8);
        internal static readonly nint CursorUpdate = ObjC.Sel("cursorUpdate:"u8);

        // NSTextInputClient
        internal static readonly nint InsertTextReplacementRange = ObjC.Sel("insertText:replacementRange:"u8);
        internal static readonly nint DoCommandBySelector = ObjC.Sel("doCommandBySelector:"u8);

        // The standard edit actions a menu item sends to the first responder.
        internal static readonly nint Copy = ObjC.Sel("copy:"u8);
        internal static readonly nint Cut = ObjC.Sel("cut:"u8);
        internal static readonly nint Paste = ObjC.Sel("paste:"u8);
        internal static readonly nint Action = ObjC.Sel("action"u8);
        internal static readonly nint SelectAll = ObjC.Sel("selectAll:"u8);
        internal static readonly nint Undo = ObjC.Sel("undo:"u8);
        internal static readonly nint Redo = ObjC.Sel("redo:"u8);
        internal static readonly nint Delete = ObjC.Sel("delete:"u8);
        internal static readonly nint ValidateUserInterfaceItem = ObjC.Sel("validateUserInterfaceItem:"u8);
        internal static readonly nint SetMarkedTextSelectedRangeReplacementRange = ObjC.Sel("setMarkedText:selectedRange:replacementRange:"u8);
        internal static readonly nint UnmarkText = ObjC.Sel("unmarkText"u8);
        internal static readonly nint SelectedRange = ObjC.Sel("selectedRange"u8);
        internal static readonly nint MarkedRange = ObjC.Sel("markedRange"u8);
        internal static readonly nint HasMarkedText = ObjC.Sel("hasMarkedText"u8);
        internal static readonly nint AttributedSubstringForProposedRangeActualRange = ObjC.Sel("attributedSubstringForProposedRange:actualRange:"u8);
        internal static readonly nint ValidAttributesForMarkedText = ObjC.Sel("validAttributesForMarkedText"u8);
        internal static readonly nint FirstRectForCharacterRangeActualRange = ObjC.Sel("firstRectForCharacterRange:actualRange:"u8);
        internal static readonly nint CharacterIndexForPoint = ObjC.Sel("characterIndexForPoint:"u8);
    }

    /// <summary>The selectors of <c>NSTextInputClient</c>'s required methods, all of which the view implements.</summary>
    internal static readonly string[] TextInputClientSelectors =
    [
        "insertText:replacementRange:", "doCommandBySelector:", "setMarkedText:selectedRange:replacementRange:", "unmarkText",
        "selectedRange", "markedRange", "hasMarkedText", "attributedSubstringForProposedRange:actualRange:",
        "validAttributesForMarkedText", "firstRectForCharacterRange:actualRange:", "characterIndexForPoint:",
    ];

    private static bool s_registered;
    private static nint s_applicationDelegate;
    private static nint s_windowDelegate;
    private static nint s_window;
    private static nint s_windowSuperclass;
    private static nint s_view;
    private static nint s_viewSuperclass;
    private static nint s_applicationOwnerOffset;
    private static nint s_windowDelegateOwnerOffset;
    private static nint s_viewOwnerOffset;

    /// <summary>The application delegate class, <c>FujuApplicationDelegate</c>.</summary>
    internal static nint ApplicationDelegate
    {
        get
        {
            EnsureRegistered();
            return s_applicationDelegate;
        }
    }

    /// <summary>The window delegate class, <c>FujuWindowDelegate</c>.</summary>
    internal static nint WindowDelegate
    {
        get
        {
            EnsureRegistered();
            return s_windowDelegate;
        }
    }

    /// <summary>
    /// The class of a window that is not a popup, <c>FujuWindow</c>: an <c>NSWindow</c> that asks its popups to close on a
    /// press above its content, on the system's title bar, which reaches no view of Fuju's.
    /// </summary>
    internal static nint Window
    {
        get
        {
            EnsureRegistered();
            return s_window;
        }
    }

    /// <summary>The content view class, <c>FujuView</c>: an <c>NSView</c> hosting a <c>CAMetalLayer</c>.</summary>
    internal static nint View
    {
        get
        {
            EnsureRegistered();
            return s_view;
        }
    }

    /// <summary>Stores the owner handle of an application delegate instance.</summary>
    internal static void SetApplicationOwner(nint instance, nint handle) => *(nint*)(instance + s_applicationOwnerOffset) = handle;

    /// <summary>Stores the owner handle of a window delegate instance.</summary>
    internal static void SetWindowDelegateOwner(nint instance, nint handle) => *(nint*)(instance + s_windowDelegateOwnerOffset) = handle;

    /// <summary>Stores the owner handle of a view instance.</summary>
    internal static void SetViewOwner(nint instance, nint handle) => *(nint*)(instance + s_viewOwnerOffset) = handle;

    private static void EnsureRegistered()
    {
        if (s_registered)
            return;

        AppKit.EnsureLoaded();
        nint nsObject = ObjC.Class("NSObject"u8);

        ObjC.ClassBuilder app = ObjC.DefineClass(nsObject, "FujuApplicationDelegate"u8);
        app.AddPointerIvar("fujuOwner"u8);
        app.AddMethod(Sel.ApplicationDidFinishLaunching, (delegate* unmanaged<nint, nint, nint, void>)&ApplicationDidFinishLaunching, "v@:@"u8);
        app.AddMethod(Sel.ApplicationShouldTerminate, (delegate* unmanaged<nint, nint, nint, nuint>)&ApplicationShouldTerminate, "Q@:@"u8);
        app.AddMethod(Sel.ApplicationShouldHandleReopen, (delegate* unmanaged<nint, nint, nint, byte, byte>)&ApplicationShouldHandleReopen, "B@:@B"u8);
        app.AddMethod(Sel.FujuReady, (delegate* unmanaged<nint, nint, nint, void>)&FujuReady, "v@:@"u8);
        app.AddMethod(Sel.FujuReturnToDock, (delegate* unmanaged<nint, nint, nint, void>)&FujuReturnToDock, "v@:@"u8);
        app.AddMethod(Sel.ApplicationDidBecomeActive, (delegate* unmanaged<nint, nint, nint, void>)&ApplicationActiveChanged, "v@:@"u8);
        app.AddMethod(Sel.ApplicationDidResignActive, (delegate* unmanaged<nint, nint, nint, void>)&ApplicationActiveChanged, "v@:@"u8);
        // Only in an application that declares document types: AppKit otherwise answers a request to open files with its
        // own error, as for any application that opens none, and the application carries none of this.
        if (MacApplication.OpensFiles)
            app.AddMethod(ObjC.Sel("application:openURLs:"u8), (delegate* unmanaged<nint, nint, nint, nint, void>)&ApplicationOpenUrls, "v@:@@"u8);
        s_applicationDelegate = app.Register();
        s_applicationOwnerOffset = ObjC.IvarOffset(s_applicationDelegate, "fujuOwner"u8);

        ObjC.ClassBuilder window = ObjC.DefineClass(nsObject, "FujuWindowDelegate"u8);
        window.AddPointerIvar("fujuOwner"u8);
        window.AddMethod(Sel.WindowShouldClose, (delegate* unmanaged<nint, nint, nint, byte>)&WindowShouldClose, "B@:@"u8);
        window.AddMethod(Sel.WindowWillClose, (delegate* unmanaged<nint, nint, nint, void>)&WindowWillClose, "v@:@"u8);
        window.AddMethod(Sel.WindowWillMove, (delegate* unmanaged<nint, nint, nint, void>)&WindowDismissesPopups, "v@:@"u8);
        window.AddMethod(Sel.WindowWillStartLiveResize, (delegate* unmanaged<nint, nint, nint, void>)&WindowDismissesPopups, "v@:@"u8);
        window.AddMethod(Sel.WindowDidMiniaturize, (delegate* unmanaged<nint, nint, nint, void>)&WindowDidMiniaturize, "v@:@"u8);
        window.AddMethod(Sel.WindowDidDeminiaturize, (delegate* unmanaged<nint, nint, nint, void>)&WindowStateMayHaveChanged, "v@:@"u8);
        window.AddMethod(Sel.WindowDidResize, (delegate* unmanaged<nint, nint, nint, void>)&WindowStateMayHaveChanged, "v@:@"u8);
        window.AddMethod(Sel.WindowDidEnterFullScreen, (delegate* unmanaged<nint, nint, nint, void>)&WindowFullScreenTransitionEnded, "v@:@"u8);
        window.AddMethod(Sel.WindowDidExitFullScreen, (delegate* unmanaged<nint, nint, nint, void>)&WindowFullScreenTransitionEnded, "v@:@"u8);
        window.AddMethod(Sel.WindowDidMove, (delegate* unmanaged<nint, nint, nint, void>)&WindowDidMove, "v@:@"u8);
        window.AddMethod(Sel.WindowDidBecomeKey, (delegate* unmanaged<nint, nint, nint, void>)&WindowKeyChanged, "v@:@"u8);
        window.AddMethod(Sel.WindowDidResignKey, (delegate* unmanaged<nint, nint, nint, void>)&WindowKeyChanged, "v@:@"u8);
        window.AddMethod(Sel.WindowDidChangeOcclusionState, (delegate* unmanaged<nint, nint, nint, void>)&WindowOcclusionChanged, "v@:@"u8);
        s_windowDelegate = window.Register();
        s_windowDelegateOwnerOffset = ObjC.IvarOffset(s_windowDelegate, "fujuOwner"u8);

        s_windowSuperclass = ObjC.Class("NSWindow"u8);
        ObjC.ClassBuilder owner = ObjC.DefineClass(s_windowSuperclass, "FujuWindow"u8);
        owner.AddMethod(Sel.SendEvent, (delegate* unmanaged<nint, nint, nint, void>)&WindowSendEvent, "v@:@"u8);
        s_window = owner.Register();

        s_viewSuperclass = ObjC.Class("NSView"u8);
        ObjC.ClassBuilder view = ObjC.DefineClass(s_viewSuperclass, "FujuView"u8);
        view.AddPointerIvar("fujuOwner"u8);
        view.AddMethod(Sel.IsFlipped, (delegate* unmanaged<nint, nint, byte>)&IsFlipped, "B@:"u8);
        view.AddMethod(Sel.AcceptsFirstMouse, (delegate* unmanaged<nint, nint, nint, byte>)&AcceptsFirstMouse, "B@:@"u8);
        view.AddMethod(Sel.SetFrameSize, (delegate* unmanaged<nint, nint, CGSize, void>)&SetFrameSize, "v@:{CGSize=dd}"u8);
        view.AddMethod(Sel.ViewWillStartLiveResize, (delegate* unmanaged<nint, nint, void>)&ViewWillStartLiveResize, "v@:"u8);
        view.AddMethod(Sel.ViewDidEndLiveResize, (delegate* unmanaged<nint, nint, void>)&ViewDidEndLiveResize, "v@:"u8);
        view.AddMethod(Sel.ViewDidChangeBackingProperties, (delegate* unmanaged<nint, nint, void>)&ViewDidChangeBackingProperties, "v@:"u8);
        view.AddMethod(Sel.MouseDown, (delegate* unmanaged<nint, nint, nint, void>)&MouseDown, "v@:@"u8);
        view.AddMethod(Sel.MouseUp, (delegate* unmanaged<nint, nint, nint, void>)&MouseUp, "v@:@"u8);
        view.AddMethod(Sel.RightMouseDown, (delegate* unmanaged<nint, nint, nint, void>)&RightMouseDown, "v@:@"u8);
        view.AddMethod(Sel.RightMouseUp, (delegate* unmanaged<nint, nint, nint, void>)&RightMouseUp, "v@:@"u8);
        view.AddMethod(Sel.OtherMouseDown, (delegate* unmanaged<nint, nint, nint, void>)&OtherMouseDown, "v@:@"u8);
        view.AddMethod(Sel.OtherMouseUp, (delegate* unmanaged<nint, nint, nint, void>)&OtherMouseUp, "v@:@"u8);
        view.AddMethod(Sel.MouseMoved, (delegate* unmanaged<nint, nint, nint, void>)&MouseMoved, "v@:@"u8);
        view.AddMethod(Sel.MouseDragged, (delegate* unmanaged<nint, nint, nint, void>)&MouseMoved, "v@:@"u8);
        view.AddMethod(Sel.RightMouseDragged, (delegate* unmanaged<nint, nint, nint, void>)&MouseMoved, "v@:@"u8);
        view.AddMethod(Sel.OtherMouseDragged, (delegate* unmanaged<nint, nint, nint, void>)&MouseMoved, "v@:@"u8);
        view.AddMethod(Sel.MouseExited, (delegate* unmanaged<nint, nint, nint, void>)&MouseExited, "v@:@"u8);
        view.AddMethod(Sel.FujuDisplayLinkFired, (delegate* unmanaged<nint, nint, nint, void>)&DisplayLinkFired, "v@:@"u8);
        view.AddMethod(Sel.AcceptsFirstResponder, (delegate* unmanaged<nint, nint, byte>)&AcceptsFirstResponder, "B@:"u8);
        view.AddMethod(Sel.KeyDown, (delegate* unmanaged<nint, nint, nint, void>)&KeyDown, "v@:@"u8);
        view.AddMethod(Sel.KeyUp, (delegate* unmanaged<nint, nint, nint, void>)&KeyUp, "v@:@"u8);
        view.AddMethod(Sel.FlagsChanged, (delegate* unmanaged<nint, nint, nint, void>)&FlagsChanged, "v@:@"u8);
        view.AddMethod(Sel.ScrollWheel, (delegate* unmanaged<nint, nint, nint, void>)&ScrollWheel, "v@:@"u8);
        view.AddMethod(Sel.MagnifyWithEvent, (delegate* unmanaged<nint, nint, nint, void>)&MagnifyWithEvent, "v@:@"u8);
        view.AddMethod(Sel.RotateWithEvent, (delegate* unmanaged<nint, nint, nint, void>)&RotateWithEvent, "v@:@"u8);
        view.AddMethod(Sel.CursorUpdate, (delegate* unmanaged<nint, nint, nint, void>)&CursorUpdate, "v@:@"u8);
        view.AddMethod(Sel.InsertTextReplacementRange, (delegate* unmanaged<nint, nint, nint, NSRange, void>)&InsertText, "v@:@{_NSRange=QQ}"u8);
        view.AddMethod(Sel.DoCommandBySelector, (delegate* unmanaged<nint, nint, nint, void>)&DoCommandBySelector, "v@::"u8);
        foreach (nint action in (ReadOnlySpan<nint>)[Sel.Copy, Sel.Cut, Sel.Paste, Sel.SelectAll, Sel.Undo, Sel.Redo, Sel.Delete])
            view.AddMethod(action, (delegate* unmanaged<nint, nint, nint, void>)&EditAction, "v@:@"u8);
        view.AddMethod(Sel.ValidateUserInterfaceItem, (delegate* unmanaged<nint, nint, nint, byte>)&ValidateUserInterfaceItem, "B@:@"u8);
        view.AddMethod(Sel.SetMarkedTextSelectedRangeReplacementRange, (delegate* unmanaged<nint, nint, nint, NSRange, NSRange, void>)&SetMarkedText,
            "v@:@{_NSRange=QQ}{_NSRange=QQ}"u8);
        view.AddMethod(Sel.UnmarkText, (delegate* unmanaged<nint, nint, void>)&UnmarkText, "v@:"u8);
        view.AddMethod(Sel.SelectedRange, (delegate* unmanaged<nint, nint, NSRange>)&SelectedRange, "{_NSRange=QQ}@:"u8);
        view.AddMethod(Sel.MarkedRange, (delegate* unmanaged<nint, nint, NSRange>)&MarkedRange, "{_NSRange=QQ}@:"u8);
        view.AddMethod(Sel.HasMarkedText, (delegate* unmanaged<nint, nint, byte>)&HasMarkedText, "B@:"u8);
        view.AddMethod(Sel.AttributedSubstringForProposedRangeActualRange, (delegate* unmanaged<nint, nint, NSRange, NSRange*, nint>)&AttributedSubstring,
            "@@:{_NSRange=QQ}^{_NSRange=QQ}"u8);
        view.AddMethod(Sel.ValidAttributesForMarkedText, (delegate* unmanaged<nint, nint, nint>)&ValidAttributesForMarkedText, "@@:"u8);
        view.AddMethod(Sel.FirstRectForCharacterRangeActualRange, (delegate* unmanaged<nint, nint, NSRange, NSRange*, CGRect>)&FirstRectForCharacterRange,
            "{CGRect={CGPoint=dd}{CGSize=dd}}@:{_NSRange=QQ}^{_NSRange=QQ}"u8);
        view.AddMethod(Sel.CharacterIndexForPoint, (delegate* unmanaged<nint, nint, CGPoint, nuint>)&CharacterIndexForPoint, "Q@:{CGPoint=dd}"u8);
        view.AddProtocol("NSTextInputClient"u8);
        s_view = view.Register();
        s_viewOwnerOffset = ObjC.IvarOffset(s_view, "fujuOwner"u8);

        s_registered = true;
    }

    private static T? Owner<T>(nint instance, nint offset)
        where T : class
    {
        nint handle = *(nint*)(instance + offset);
        return handle == 0 ? null : GCHandle.FromIntPtr(handle).Target as T;
    }

    private static MacApplication? ApplicationOf(nint self) => Owner<MacApplication>(self, s_applicationOwnerOffset);

    private static MacWindow? WindowOfDelegate(nint self) => Owner<MacWindow>(self, s_windowDelegateOwnerOffset);

    private static MacWindow? WindowOfView(nint self) => Owner<MacWindow>(self, s_viewOwnerOffset);

    /// <summary>The window a content view belongs to, for methods added to the view class later (accessibility).</summary>
    internal static MacWindow? OwnerOfView(nint view) => WindowOfView(view);

    /// <summary>The content view's superclass, <c>NSView</c>, for methods added later that call it.</summary>
    internal static nint ViewSuperclass => s_viewSuperclass;

    // ---- Application delegate ------------------------------------------------------------------

    [UnmanagedCallersOnly]
    private static void ApplicationDidFinishLaunching(nint self, nint cmd, nint notification)
    {
        try
        {
            ApplicationOf(self)?.OnLaunched();
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void FujuReturnToDock(nint self, nint cmd, nint argument)
    {
        try
        {
            ApplicationOf(self)?.OnReturnToDock();
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void FujuReady(nint self, nint cmd, nint argument)
    {
        try
        {
            ApplicationOf(self)?.OnReady();
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void ApplicationOpenUrls(nint self, nint cmd, nint application, nint urls)
    {
        try
        {
            ApplicationOf(self)?.OnOpenUrls(urls);
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    [UnmanagedCallersOnly]
    private static nuint ApplicationShouldTerminate(nint self, nint cmd, nint sender)
    {
        // Quit (Cmd+Q, the Dock, the menu) ends the event loop instead of the process, so that
        // IPlatform.Run returns and the application shuts down through its own code; while the core observes quit
        // requests it asks the application's windows first (MacApplication.OnTerminateRequested).
        try
        {
            if (ApplicationOf(self)?.OnTerminateRequested() == true)
                return AppKit.TerminateNow; // The end of the user's session: the application has ended.
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
        return AppKit.TerminateCancel;
    }

    [UnmanagedCallersOnly]
    private static byte ApplicationShouldHandleReopen(nint self, nint cmd, nint sender, byte hasVisibleWindows)
    {
        // YES lets AppKit do its own handling (deminiaturise a window); NO when the core showed a hidden window.
        try
        {
            if (ApplicationOf(self)?.OnReopenRequested() == true)
                return 0;
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }

        return 1;
    }

    [UnmanagedCallersOnly]
    private static void ApplicationActiveChanged(nint self, nint cmd, nint notification)
    {
        try
        {
            ApplicationOf(self)?.OnActiveChanged();
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    // ---- Window delegate -----------------------------------------------------------------------

    [UnmanagedCallersOnly]
    private static void WindowKeyChanged(nint self, nint cmd, nint notification)
    {
        try
        {
            WindowOfDelegate(self)?.OnFocusMayHaveChanged();
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    [UnmanagedCallersOnly]
    private static byte WindowShouldClose(nint self, nint cmd, nint sender)
    {
        try
        {
            WindowOfDelegate(self)?.OnCloseButton();
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
        return 0; // The core decides; IPlatformWindow.Close closes.
    }

    [UnmanagedCallersOnly]
    private static void WindowDidMiniaturize(nint self, nint cmd, nint notification)
    {
        try
        {
            MacWindow? window = WindowOfDelegate(self);
            window?.RequestPopupsClose();
            window?.OnStateMayHaveChanged();
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void WindowFullScreenTransitionEnded(nint self, nint cmd, nint notification)
    {
        try
        {
            WindowOfDelegate(self)?.OnFullScreenTransitionEnded();
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void WindowStateMayHaveChanged(nint self, nint cmd, nint notification)
    {
        try
        {
            WindowOfDelegate(self)?.OnStateMayHaveChanged();
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void WindowOcclusionChanged(nint self, nint cmd, nint notification)
    {
        try
        {
            WindowOfDelegate(self)?.OnOcclusionMayHaveChanged();
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void WindowDidMove(nint self, nint cmd, nint notification)
    {
        try
        {
            WindowOfDelegate(self)?.OnMoved();
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    /// <summary>
    /// <c>sendEvent:</c> of a window: a press of any button above the content view (the system's title bar, whose
    /// presses no view of Fuju's sees) asks the window's popups to close, as a press on its content does through the
    /// core. A press that starts a drag of the window asks again through <c>windowWillMove:</c>, which is harmless.
    /// </summary>
    [UnmanagedCallersOnly]
    private static void WindowSendEvent(nint self, nint cmd, nint ev)
    {
        try
        {
            nuint type = Msg.UInt(ev, Sel.Type);
            if (type is AppKit.EventTypeLeftMouseDown or AppKit.EventTypeRightMouseDown or AppKit.EventTypeOtherMouseDown)
            {
                CGRect content = Msg.Rect(Msg.Id(self, Sel.ContentView), Sel.Frame);
                if (Msg.Point(ev, AppKit.Sel.LocationInWindow).Y >= content.Origin.Y + content.Size.Height)
                    WindowOfDelegate(Msg.Id(self, Sel.Delegate))?.RequestPopupsClose();
            }
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }

        Msg.Super super = new() { Receiver = self, SuperClass = s_windowSuperclass };
        Msg.SuperVoid(&super, cmd, ev);
    }

    [UnmanagedCallersOnly]
    private static void WindowDismissesPopups(nint self, nint cmd, nint notification)
    {
        try
        {
            WindowOfDelegate(self)?.RequestPopupsClose();
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void WindowWillClose(nint self, nint cmd, nint notification)
    {
        try
        {
            WindowOfDelegate(self)?.OnWindowWillClose();
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    // ---- View ----------------------------------------------------------------------------------

    [UnmanagedCallersOnly]
    private static byte IsFlipped(nint self, nint cmd) => 1; // Origin at the top-left, like the scene.

    [UnmanagedCallersOnly]
    private static byte AcceptsFirstMouse(nint self, nint cmd, nint ev) => 1; // A click that activates the window is delivered too.

    [UnmanagedCallersOnly]
    private static void SetFrameSize(nint self, nint cmd, CGSize size)
    {
        try
        {
            Msg.Super super = new() { Receiver = self, SuperClass = s_viewSuperclass };
            Msg.SuperVoid(&super, cmd, size);
            WindowOfView(self)?.OnGeometryChanged();
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void ViewWillStartLiveResize(nint self, nint cmd)
    {
        try
        {
            Msg.Super super = new() { Receiver = self, SuperClass = s_viewSuperclass };
            Msg.SuperVoid(&super, cmd);
            WindowOfView(self)?.OnLiveResize(true);
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void ViewDidEndLiveResize(nint self, nint cmd)
    {
        try
        {
            Msg.Super super = new() { Receiver = self, SuperClass = s_viewSuperclass };
            Msg.SuperVoid(&super, cmd);
            WindowOfView(self)?.OnLiveResize(false);
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void ViewDidChangeBackingProperties(nint self, nint cmd)
    {
        try
        {
            WindowOfView(self)?.OnGeometryChanged();
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void MouseDown(nint self, nint cmd, nint ev) => Pointer(self, ev, PointerEventKind.Down, PointerButton.Primary);

    [UnmanagedCallersOnly]
    private static void MouseUp(nint self, nint cmd, nint ev) => Pointer(self, ev, PointerEventKind.Up, PointerButton.Primary);

    [UnmanagedCallersOnly]
    private static void RightMouseDown(nint self, nint cmd, nint ev) => Pointer(self, ev, PointerEventKind.Down, PointerButton.Secondary);

    [UnmanagedCallersOnly]
    private static void RightMouseUp(nint self, nint cmd, nint ev) => Pointer(self, ev, PointerEventKind.Up, PointerButton.Secondary);

    [UnmanagedCallersOnly]
    private static void OtherMouseDown(nint self, nint cmd, nint ev) => OtherButton(self, ev, PointerEventKind.Down);

    [UnmanagedCallersOnly]
    private static void OtherMouseUp(nint self, nint cmd, nint ev) => OtherButton(self, ev, PointerEventKind.Up);

    [UnmanagedCallersOnly]
    private static void MouseMoved(nint self, nint cmd, nint ev) => Pointer(self, ev, PointerEventKind.Move, PointerButton.None);

    [UnmanagedCallersOnly]
    private static void MouseExited(nint self, nint cmd, nint ev) => Pointer(self, ev, PointerEventKind.Leave, PointerButton.None);

    [UnmanagedCallersOnly]
    private static void DisplayLinkFired(nint self, nint cmd, nint displayLink)
    {
        try
        {
            WindowOfView(self)?.OnDisplayLink(displayLink);
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    // ---- Keyboard, scrolling and the cursor --------------------------------------------------------

    [UnmanagedCallersOnly]
    private static byte AcceptsFirstResponder(nint self, nint cmd) => 1;

    [UnmanagedCallersOnly]
    private static void KeyDown(nint self, nint cmd, nint ev)
    {
        try
        {
            WindowOfView(self)?.OnKeyDown(ev);
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void KeyUp(nint self, nint cmd, nint ev)
    {
        try
        {
            WindowOfView(self)?.OnKeyUp(ev);
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void FlagsChanged(nint self, nint cmd, nint ev)
    {
        try
        {
            WindowOfView(self)?.OnFlagsChanged(ev);
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void ScrollWheel(nint self, nint cmd, nint ev)
    {
        try
        {
            WindowOfView(self)?.OnScroll(ev);
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void MagnifyWithEvent(nint self, nint cmd, nint ev)
    {
        try
        {
            WindowOfView(self)?.OnMagnify(ev);
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void RotateWithEvent(nint self, nint cmd, nint ev)
    {
        try
        {
            WindowOfView(self)?.OnRotate(ev);
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void CursorUpdate(nint self, nint cmd, nint ev)
    {
        try
        {
            WindowOfView(self)?.ApplyCursor();
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    // ---- NSTextInputClient ---------------------------------------------------------------------

    [UnmanagedCallersOnly]
    private static void InsertText(nint self, nint cmd, nint text, NSRange replacementRange)
    {
        try
        {
            WindowOfView(self)?.InsertText(text, replacementRange);
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    /// <summary>Editing commands (<c>deleteBackward:</c>, <c>insertNewline:</c>, ...) from the key bindings, for the focused text box.</summary>
    [UnmanagedCallersOnly]
    private static void DoCommandBySelector(nint self, nint cmd, nint selector)
    {
        try
        {
            WindowOfView(self)?.DoCommand(selector);
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    /// <summary>A standard edit action sent to the first responder by a menu item (<c>copy:</c>, <c>paste:</c>, ...).</summary>
    [UnmanagedCallersOnly]
    private static void EditAction(nint self, nint cmd, nint sender)
    {
        try
        {
            TextCommand command = cmd == Sel.Copy ? TextCommand.Copy
                : cmd == Sel.Cut ? TextCommand.Cut
                : cmd == Sel.Paste ? TextCommand.Paste
                : cmd == Sel.SelectAll ? TextCommand.SelectAll
                : cmd == Sel.Undo ? TextCommand.Undo
                : cmd == Sel.Redo ? TextCommand.Redo
                : TextCommand.DeleteSelection;
            WindowOfView(self)?.PerformAction(command);
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    /// <summary><c>validateUserInterfaceItem:</c>: which of the edit actions are enabled.</summary>
    [UnmanagedCallersOnly]
    private static byte ValidateUserInterfaceItem(nint self, nint cmd, nint item)
    {
        try
        {
            return WindowOfView(self)?.ValidatesTextAction(isPaste: Msg.Id(item, Sel.Action) == Sel.Paste) == true ? (byte)1 : (byte)0;
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
            return 0;
        }
    }

    [UnmanagedCallersOnly]
    private static void SetMarkedText(nint self, nint cmd, nint text, NSRange selectedRange, NSRange replacementRange)
    {
        try
        {
            WindowOfView(self)?.SetMarkedText(text, selectedRange, replacementRange);
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void UnmarkText(nint self, nint cmd)
    {
        try
        {
            WindowOfView(self)?.UnmarkText();
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    [UnmanagedCallersOnly]
    private static NSRange SelectedRange(nint self, nint cmd)
    {
        try
        {
            return WindowOfView(self)?.SelectedRange ?? new NSRange(0, 0);
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
            return new NSRange(0, 0);
        }
    }

    [UnmanagedCallersOnly]
    private static NSRange MarkedRange(nint self, nint cmd)
    {
        try
        {
            return WindowOfView(self)?.MarkedRange ?? new NSRange(NSRange.NotFound, 0);
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
            return new NSRange(NSRange.NotFound, 0);
        }
    }

    [UnmanagedCallersOnly]
    private static byte HasMarkedText(nint self, nint cmd)
    {
        try
        {
            return WindowOfView(self)?.HasMarkedText == true ? (byte)1 : (byte)0;
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
            return 0;
        }
    }

    [UnmanagedCallersOnly]
    private static nint AttributedSubstring(nint self, nint cmd, NSRange range, NSRange* actualRange)
    {
        try
        {
            return WindowOfView(self)?.AttributedSubstring(range, actualRange) ?? 0;
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
            return 0;
        }
    }

    [UnmanagedCallersOnly]
    private static nint ValidAttributesForMarkedText(nint self, nint cmd)
    {
        try
        {
            return WindowOfView(self)?.MarkedTextAttributes() ?? 0; // So that input methods mark their clauses.
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
            return 0;
        }
    }

    [UnmanagedCallersOnly]
    private static CGRect FirstRectForCharacterRange(nint self, nint cmd, NSRange range, NSRange* actualRange)
    {
        try
        {
            return WindowOfView(self)?.FirstRect(range, actualRange) ?? default;
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
            return default;
        }
    }

    [UnmanagedCallersOnly]
    private static nuint CharacterIndexForPoint(nint self, nint cmd, CGPoint point)
    {
        try
        {
            return WindowOfView(self)?.CharacterIndex(point) ?? NSRange.NotFound;
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
            return NSRange.NotFound;
        }
    }

    private static void OtherButton(nint self, nint ev, PointerEventKind kind)
    {
        try
        {
            // Button numbers above 2 (extra mouse buttons) have no PointerButton and are not reported.
            if (Msg.Int(ev, AppKit.Sel.ButtonNumber) == 2)
                WindowOfView(self)?.OnPointer(ev, kind, PointerButton.Middle);
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    private static void Pointer(nint self, nint ev, PointerEventKind kind, PointerButton button)
    {
        try
        {
            WindowOfView(self)?.OnPointer(ev, kind, button);
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }
}
