using System.Runtime.InteropServices;
using Fuju.Platform;

namespace Fuju.Accessibility.AccessKit;

/// <summary>
/// The callbacks AccessKit's adapters call, as <see cref="AccessibilityTree"/> hands them to the platforms: each
/// finds its tree through the user data (a <see cref="GCHandle"/>), and none lets an exception reach AccessKit's
/// frames (the library aborts on a panic, and an exception cannot cross them anyway): a failure is posted to the UI
/// thread, where the platform's error handling takes it.
/// </summary>
internal static unsafe class AccessKitBridge
{
    private static SemanticTree? TreeOf(nint userdata) =>
        userdata == 0 ? null : GCHandle.FromIntPtr(userdata).Target as SemanticTree;

    /// <summary>The activation handler, on the UI thread: builds the tree and returns it whole.</summary>
    [UnmanagedCallersOnly]
    internal static nint Activate(nint userdata)
    {
        SemanticTree? tree = null;
        try
        {
            tree = TreeOf(userdata);
            if (tree is null)
                return 0;
            tree.AssistiveTechnologyAttached();
            tree.Activate();
            return tree.IsActive ? AccessKitWriter.Write(tree, full: true) : 0;
        }
        catch (Exception e)
        {
            tree?.ReportFailure(e);
            return 0;
        }
    }

    /// <summary>The activation handler, from any thread: posts the activation; AccessKit waits for the full tree.</summary>
    [UnmanagedCallersOnly]
    internal static nint ActivateLater(nint userdata)
    {
        SemanticTree? tree = null;
        try
        {
            tree = TreeOf(userdata);
            tree?.AssistiveTechnologyAttached();
            tree?.RequestActivation();
        }
        catch (Exception e)
        {
            tree?.ReportFailure(e);
        }

        return 0;
    }

    /// <summary>The action handler, from any thread: the request is read and freed here, and carried out on the UI thread.</summary>
    [UnmanagedCallersOnly]
    internal static void Act(nint request, nint userdata)
    {
        SemanticTree? tree = null;
        try
        {
            tree = TreeOf(userdata);
            if (tree is null)
                AccessKitNative.ActionRequestFree(request);
            else
                tree.PostAccessKitAction(request);
        }
        catch (Exception e)
        {
            tree?.ReportFailure(e);
        }
    }

    /// <summary>The deactivation handler, from any thread.</summary>
    [UnmanagedCallersOnly]
    internal static void Deactivated(nint userdata)
    {
        SemanticTree? tree = null;
        try
        {
            tree = TreeOf(userdata);
            tree?.Deactivate();
        }
        catch (Exception e)
        {
            tree?.ReportFailure(e);
        }
    }

    /// <summary>The update factory of <c>update_if_active</c>, on the UI thread: the changes since the last update.</summary>
    [UnmanagedCallersOnly]
    internal static nint Update(nint userdata)
    {
        SemanticTree? tree = null;
        try
        {
            tree = TreeOf(userdata);
            // The factory must not return null; an empty update with the current focus is valid.
            return tree is null ? AccessKitNative.TreeUpdateWithCapacityAndFocus(0, 0) : AccessKitWriter.Write(tree, full: false);
        }
        catch (Exception e)
        {
            tree?.ReportFailure(e);
            return AccessKitNative.TreeUpdateWithCapacityAndFocus(0, tree?.FocusId ?? 0);
        }
    }
}
