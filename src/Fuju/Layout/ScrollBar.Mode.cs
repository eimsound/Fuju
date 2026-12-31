using System.Numerics;
using Fuju.Platform;

namespace Fuju;

// The system's "always show scroll bars" setting (ScrollBarMode). Kept apart from the bar's own timeline: the only
// hooks there are Pinned and the contract wait, which both hold while _alwaysShown is set.
public sealed partial class ScrollBar
{
    private bool _alwaysShown;

    /// <summary>
    /// The window's scroll-bar setting changed: every node with scroll bars (scrolling containers, lists, the scrollers of text areas)
    /// lays them out again. Set as the window's hook by the first bar created.
    /// </summary>
    private static void OnScrollBarsChanged(WindowHost host)
    {
        if (host.Root is { } root)
            Invalidate(root);
        foreach (Node overlay in host.OverlayRoots)
            Invalidate(overlay);

        static void Invalidate(Node node)
        {
            if (node is Scroller)
                node.InvalidateLayoutFromOutside();
            foreach (Node child in node.Children)
                Invalidate(child);
        }
    }

    /// <summary>Whether the bar never hides, as the system's setting asks (<see cref="ScrollBarMode"/>); it is then always expanded.</summary>
    public bool IsAlwaysShown => _alwaysShown;

    /// <summary>
    /// Applies the window's scroll-bar setting, after the container has placed the bar: a bar that never hides shows
    /// its expanded look at once (WinUI goes to <c>Expanded</c> and stays there); back to auto-hiding, it contracts and
    /// hides after the usual waits.
    /// </summary>
    internal void ApplyMode(ScrollBarMode mode)
    {
        bool always = mode != ScrollBarMode.AutoHide;
        if (always)
        {
            if (_alwaysShown && _shown && _expanded && !_visibility.Active && !_extras.Active && !_width.Active)
                return;
            _alwaysShown = true;
            _visibility.Stop();
            _extras.Stop();
            _width.Stop();
            _visibility.Value = _extras.Value = _width.Value = Vector4.One;
            _shown = _expanded = true;
            _hideAt = _expandAt = _contractAt = long.MaxValue;
            InvalidatePaint();
            return;
        }

        if (!_alwaysShown)
            return;
        _alwaysShown = false;
        if (ShowingHost is not { } host)
            return;
        if (!_pointerOver)
            _contractAt = Later(Look.ContractDelay);
        _hideAt = Later(Look.HideDelay);
        Schedule(host);
    }
}
