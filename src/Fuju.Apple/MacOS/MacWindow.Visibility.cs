using Fuju.Apple.Interop;
using Fuju.Platform;

namespace Fuju.Apple.MacOS;

/// <summary>Hiding a <see cref="MacWindow"/>, showing it again and activating it.</summary>
/// <remarks>
/// <para>
/// <b>Hiding</b> orders the window out (<c>orderOut:</c>): it leaves the screen, the window cycle (Cmd+`) and the Dock's
/// list of windows, and keeps its frame, its state and its content. A window minimised when it is hidden leaves the Dock
/// too, and is minimised again when it shows. <b>Showing</b> orders it in again with <c>orderFront:</c>, which neither
/// makes it key nor activates the application: in an application that is not active, it comes back in front of the
/// application's other windows but behind the active application's. While it is ordered out the view's display link
/// does not fire, so frames wait until it shows.
/// </para>
/// <para>
/// <b>Activating</b> deminiaturises the window, makes it key and orders it front (<c>makeKeyAndOrderFront:</c>), and asks
/// for the application to be activated (<c>NSApplication.activate</c>). Since macOS 14 activation is cooperative: the
/// system activates the application when the user's last action was with it (a click on its status item, its
/// notification, its Dock icon or one of its windows) and otherwise leaves the active application in front, without
/// reporting a refusal. A click on a notification activates the application by itself.
/// </para>
/// <para>
/// A window opened hidden (<see cref="WindowOptions.Hidden"/>) is shown the first time as it would have opened: its state
/// and remembered placement are applied then.
/// </para>
/// </remarks>
internal sealed partial class MacWindow
{
    private bool _hidden;       // Ordered out at the application's request.
    private bool _openedHidden; // Opened hidden and not shown yet: the first show applies what opening would have.
    private bool _hiddenMinimized;
    private bool _occluded;     // No part of the window is visible on any screen, as AppKit last reported.

    private const nuint OcclusionStateVisible = 1 << 1; // NSWindowOcclusionStateVisible

    private static class VisibilitySel
    {
        internal static readonly nint OrderOut = ObjC.Sel("orderOut:"u8);
        internal static readonly nint OrderFront = ObjC.Sel("orderFront:"u8);
        internal static readonly nint IsMiniaturized = ObjC.Sel("isMiniaturized"u8);
        internal static readonly nint Miniaturize = ObjC.Sel("miniaturize:"u8);
        internal static readonly nint Deminiaturize = ObjC.Sel("deminiaturize:"u8);
        internal static readonly nint Activate = ObjC.Sel("activate"u8);
        internal static readonly nint OcclusionState = ObjC.Sel("occlusionState"u8);
    }

    /// <summary>Whether the window is hidden at the application's request, for tests and the Dock's reopen request.</summary>
    internal bool IsHiddenByApplication => _hidden;

    /// <summary>How many times activating a window asked for the application to be activated; for tests, which never let it.</summary>
    internal static int ApplicationActivationRequests { get; private set; }

    /// <inheritdoc />
    /// <remarks>
    /// From <c>NSWindow.occlusionState</c>, read when AppKit sends <c>windowDidChangeOcclusionState:</c>: a window
    /// covered entirely by other windows, ordered out, minimised, on another Space, on a screen that sleeps, or of an
    /// application the user hid is occluded.
    /// </remarks>
    public bool IsOccluded => _occluded;

    /// <summary>AppKit reported a change of the window's occlusion state; tells the core when it changed.</summary>
    internal void OnOcclusionMayHaveChanged()
    {
        if (_closed)
            return;
        bool occluded = ((nuint)Msg.Id(_window, VisibilitySel.OcclusionState) & OcclusionStateVisible) == 0; // An NSUInteger.
        if (occluded == _occluded)
            return;
        _occluded = occluded;
        _events.OnOcclusionChanged(occluded);
    }

    void IWindowFeatureTarget.UseHidden()
    {
        _hidden = true;
        _openedHidden = true;
    }

    /// <inheritdoc />
    public void SetVisible(bool visible)
    {
        if (_closed || _popupOwner is not null || visible != _hidden)
            return;
        if (!visible)
        {
            _hidden = true;
            ClosePopups(); // The core closed them already; any left go with the window.
            _hiddenMinimized = Msg.Bool(_window, VisibilitySel.IsMiniaturized) != 0;
            Msg.Void(_window, VisibilitySel.OrderOut, 0);
            return;
        }

        _hidden = false;
        if (_openedHidden)
        {
            ShowFirstTime(activate: false);
            return;
        }

        Msg.Void(_window, VisibilitySel.OrderFront, 0);
        if (_hiddenMinimized)
            Msg.Void(_window, VisibilitySel.Miniaturize, 0);
        _hiddenMinimized = false;
        OnStateMayHaveChanged();
    }

    /// <inheritdoc />
    public void Activate()
    {
        if (_closed || _popupOwner is not null)
            return;
        _hidden = false;
        _hiddenMinimized = false;
        if (_openedHidden)
        {
            ShowFirstTime(activate: true);
            return;
        }

        if (Msg.Bool(_window, VisibilitySel.IsMiniaturized) != 0)
            Msg.Void(_window, VisibilitySel.Deminiaturize, 0);
        Msg.Void(_window, AppKit.Sel.MakeKeyAndOrderFront, 0);
        ActivateApplication();
        OnStateMayHaveChanged();
    }

    /// <summary>The first show of a window opened hidden: as it would have opened, then in its initial or remembered state.</summary>
    private void ShowFirstTime(bool activate)
    {
        _openedHidden = false;
        if (activate)
        {
            Msg.Void(_window, AppKit.Sel.MakeKeyAndOrderFront, 0);
            ActivateApplication();
        }
        else
        {
            Msg.Void(_window, VisibilitySel.OrderFront, 0);
        }

        _startup?.AfterShow();
        KeepButtons();
        OnStateMayHaveChanged();
    }

    private void ActivateApplication()
    {
        ApplicationActivationRequests++;
        if (!MacApplication.OpensWindowsInactive)
            Msg.Void(_application.NativeApplication, VisibilitySel.Activate);
    }
}
