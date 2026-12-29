using Fuju.Accessibility;
using Fuju.Platform;
using Fuju.Tests.Fakes;

namespace Fuju.Tests.Controls;

/// <summary>Stepping time and finding parts in the control tests.</summary>
internal static class ControlTestSupport
{
    /// <summary>Delivers frames until the window is idle, through animations longer than <see cref="TestWindow.Settle"/> allows.</summary>
    public static int Finish(Harness ui, int limit = 400) => ui.Window.Settle(limit);

    /// <summary>Delivers up to a number of frames (16 ms each) while the window asks for them.</summary>
    public static int Step(Harness ui, int frames)
    {
        int delivered = 0;
        while (delivered < frames && ui.Window.Frame())
            delivered++;
        return delivered;
    }

    /// <summary>Asks for a frame and delivers it, so that time passes even while nothing animates.</summary>
    public static void Tick(Harness ui, int frames = 1)
    {
        for (int i = 0; i < frames; i++)
        {
            ui.Window.RequestFrame();
            ui.Window.Frame();
        }
    }

    public static void PressKey(Harness ui, NamedKey key, KeyModifiers modifiers = KeyModifiers.None)
    {
        ui.Window.Press(key, modifiers);
        Finish(ui);
    }

    public static void Click(Harness ui, Node node)
    {
        ui.Window.Click(node);
        Finish(ui);
    }

    public static void Hover(Harness ui, Node node)
    {
        Point center = UITest.CenterOf(node);
        ui.Window.Move(center.X, center.Y);
        Finish(ui);
    }

    /// <summary>The accessible elements with a role, and a name if given.</summary>
    public static List<AccessibleElement> FindAllAccessible(this Harness ui, SemanticRole role, string? name = null)
    {
        Finish(ui);
        return [.. ui.Host.ReadAccessibility()!.DescendantsAndSelf().Where(e => e.Role == role && (name is null || e.Name == name))];
    }

    /// <summary>The one accessible element with a role and a name.</summary>
    public static AccessibleElement FindAccessible(this Harness ui, SemanticRole role, string name) => ui.FindAllAccessible(role, name).Single();

    /// <summary>The first node of a type at or below a node, in tree order.</summary>
    public static T Find<T>(Node root, Func<T, bool>? match = null)
        where T : Node =>
        TryFind(root, match) ?? throw new AssertFailedException("No " + typeof(T).Name + " found.");

    public static T? TryFind<T>(Node root, Func<T, bool>? match = null)
        where T : Node
    {
        if (root is T t && (match is null || match(t)))
            return t;
        foreach (Node child in root.Children)
        {
            if (TryFind(child, match) is { } found)
                return found;
        }

        return null;
    }

    /// <summary>What assistive technologies are told about a node of the window or of one of its popups.</summary>
    public static SemanticProperties Semantics(Harness ui, Node node)
    {
        ui.Host.Semantics!.Activate();
        Finish(ui);
        return SemanticTree.Find(node)?.Properties ?? throw new AssertFailedException("The node is no element.");
    }
}
