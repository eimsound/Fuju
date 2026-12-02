using Fuju.Platform;

namespace Fuju;

/// <summary>
/// The popups a window declares and those it has open: opens and closes them as their conditions say, keeps them next
/// to their anchors, and applies light dismissal. A window has one only once it declares a popup.
/// </summary>
internal sealed class PopupLayer(WindowHost host) : WindowPopups
{
    private readonly List<PopupNode> _declared = [];
    private readonly List<WindowHost> _open = [];
    private List<WindowHost>? _closing;
    private Action<WindowHost>? _finishClosing;
    private List<WindowNode>? _windows; // Desktop windows this window declares.

    /// <summary>Whether any popup of this window is open.</summary>
    public override bool HasOpen => _open.Count > 0;

    /// <summary>The open popups, in the order they opened.</summary>
    public override List<WindowHost> Open => _open;

    /// <summary>How many popups of this window are currently playing their closing animation.</summary>
    public override int ClosingCount => _closing?.Count ?? 0;

    /// <summary>The popups of this window currently playing their closing animation.</summary>
    public override List<WindowHost> Closing => _closing ?? WindowHost.EmptyPopups;

    internal IReadOnlyList<WindowHost> ClosingPopupHosts => _closing ?? WindowHost.EmptyPopups;

    public void Declare(PopupNode node)
    {
        _declared.Add(node);
        if (node.Wanted)
            Changed();
    }

    public void Forget(PopupNode node)
    {
        _declared.Remove(node);
        if (node.Opened is { } popup)
            Close(popup, immediate: true);
        CloseClosingFor(node);
    }

    public void Declare(WindowNode node)
    {
        (_windows ??= []).Add(node);
        if (node.Wanted)
            Changed();
    }

    public void Forget(WindowNode node)
    {
        _windows?.Remove(node);
        node.Close();
    }

    /// <summary>A condition or an anchor changed: the next frame of the window opens, closes or moves popups.</summary>
    public void Changed() => host.RequestFlush();

    /// <summary>After the window's layout: opens what is wanted, closes what is not, and moves popups after their anchors.</summary>
    public override void Update()
    {
        if (_windows is { } windows)
        {
            for (int i = 0; i < windows.Count; i++)
            {
                WindowNode node = windows[i];
                if (node.Wanted && node.Opened is null && host.IsShowing && host.CanOpenWindows)
                    node.Open(host.Platform, host);
                else if (!node.Wanted && node.Opened is not null)
                    node.Close();
            }
        }

        for (int i = 0; i < _declared.Count; i++)
        {
            PopupNode node = _declared[i];
            WindowHost? popup = node.Opened;
            if (node.Wanted && popup is null)
            {
                if (!host.IsShowing || host.IsHidden)
                    continue; // A hidden window opens its popups once it shows again.
                CloseClosingFor(node);
                if (WindowHost.OpenPopup(host, node) is { } opened)
                {
                    node.Opened = opened;
                    _open.Add(opened);
                }
                else
                {
                    node.MarkUnavailable(); // No popups on this platform: not tried again until the condition holds again.
                }
            }
            else if (!node.Wanted && popup is not null)
            {
                Close(popup);
            }
            else if (popup is not null)
            {
                popup.UpdatePopupAnchor();
            }
        }
    }

    /// <summary>The request a popup's node makes now, for content of a size.</summary>
    public PopupRequest RequestFor(PopupNode node, Size content)
    {
        PopupOptions options = node.Options;
        bool rtl = node.AnchorIsRightToLeft;
        PopupSide side = node.OpeningDirection switch
        {
            PopupDirection.Above => PopupSide.Above,
            PopupDirection.Start => rtl ? PopupSide.Right : PopupSide.Left,
            PopupDirection.End => rtl ? PopupSide.Left : PopupSide.Right,
            _ => PopupSide.Below,
        };
        bool horizontal = side is PopupSide.Below or PopupSide.Above;
        PopupAlignment alignment = node.OpeningAlign switch
        {
            PopupAlign.Center => PopupAlignment.Center,
            PopupAlign.End => horizontal && rtl ? PopupAlignment.Leading : PopupAlignment.Trailing,
            _ => horizontal && rtl ? PopupAlignment.Trailing : PopupAlignment.Leading,
        };
        return new PopupRequest(node.AnchorBounds(), content, side, alignment)
        {
            Gap = options.Gap,
            Offset = options.Offset?.Invoke() ?? default, // Read again each time: it may depend on the anchor's laid-out size.
            Margin = Math.Max(0, options.Margin),
            Adjustments = options.Adjustments,
            Opaque = options.Opaque,
            LightDismiss = options.LightDismiss,
        };
    }

    /// <summary>
    /// The window that receives what the keyboard produces: the innermost open popup of this window's chain, or the
    /// window itself.
    /// </summary>
    public override WindowHost KeyboardTarget()
    {
        WindowHost target = host;
        while (target.OpenPopups is { HasOpen: true } layer && Topmost(layer.Open, takesKeyboard: true) is { } next)
            target = next;
        return target;
    }

    /// <summary>The last opened of <paramref name="open"/> that takes the keyboard (or is light-dismissed), if any.</summary>
    internal static WindowHost? Topmost(List<WindowHost> open, bool takesKeyboard)
    {
        for (int i = open.Count - 1; i >= 0; i--)
        {
            PopupOptions? options = open[i].PopupNode?.Options;
            if (options is not null && (takesKeyboard ? options.TakesKeyboard : options.LightDismiss))
                return open[i];
        }

        return null;
    }

    /// <summary>
    /// A press in the window (outside its popups, which have their own windows): light-dismisses every popup it has
    /// open, with their own popups. Returns whether any went, in which case the press does nothing else.
    /// </summary>
    public override bool DismissOnEscape()
    {
        if (Topmost(_open, takesKeyboard: false) is not { } popup)
            return false;
        Dismiss(popup);
        return true;
    }

    public override bool DismissForPress()
    {
        bool any = false;
        for (int i = _open.Count - 1; i >= 0; i--)
        {
            if (i < _open.Count && _open[i].PopupNode is { Options.LightDismiss: true })
            {
                Dismiss(_open[i]);
                any = true;
            }
        }

        return any;
    }

    /// <summary>The window gained or lost the keyboard focus: its popups follow it, and losing it light-dismisses them.</summary>
    public override void OnFocusChanged(bool focused)
    {
        if (!focused)
            DismissForPress();
        for (int i = 0; i < _open.Count; i++)
            _open[i].OnOwnerFocusChanged(focused);
    }

    /// <summary>The window's theme changed: its popups resolve theirs again.</summary>
    public override void OnThemeChanged()
    {
        for (int i = 0; i < _open.Count; i++)
            _open[i].OnAppearanceChanged();
        if (_closing is { } closing)
        {
            for (int i = 0; i < closing.Count; i++)
                closing[i].OnAppearanceChanged();
        }
    }

    /// <summary>The user dismissed a popup: it closes now, and then its node tells the application.</summary>
    public void Dismiss(WindowHost popup)
    {
        PopupNode? node = popup.PopupNode;
        node?.MarkDismissed();
        Close(popup);
        node?.Options.Dismissed?.Invoke();
    }

    /// <summary>Closes every window this window declared and every open or closing popup, the last opened first.</summary>
    public override void CloseAll()
    {
        if (_windows is { } windows)
        {
            for (int i = windows.Count - 1; i >= 0; i--)
            {
                if (i < windows.Count)
                    windows[i].Close();
            }
        }

        if (_closing is { } closing)
        {
            for (int i = closing.Count - 1; i >= 0; i--)
            {
                if (i < closing.Count)
                {
                    WindowHost popup = closing[i];
                    closing.RemoveAt(i);
                    if (!popup.IsClosed)
                        popup.Close();
                }
            }
        }

        for (int i = _open.Count - 1; i >= 0; i--)
        {
            if (i < _open.Count)
                Close(_open[i], immediate: true);
        }
    }

    /// <inheritdoc/>
    public override void CloseForHiddenOwner()
    {
        if (_closing is { } closing)
        {
            for (int i = closing.Count - 1; i >= 0; i--)
            {
                if (i < closing.Count)
                {
                    WindowHost popup = closing[i];
                    closing.RemoveAt(i);
                    if (!popup.IsClosed)
                        popup.Close();
                }
            }
        }

        for (int i = _open.Count - 1; i >= 0; i--)
        {
            if (i >= _open.Count)
                continue;
            WindowHost popup = _open[i];
            PopupNode? node = popup.PopupNode;
            bool dismissed = node is { Options.LightDismiss: true };
            if (dismissed)
                node!.MarkDismissed();
            Close(popup, immediate: true);
            if (dismissed)
                node!.Options.Dismissed?.Invoke();
        }
    }

    /// <summary>A popup of this window has gone, however it closed.</summary>
    public override void OnPopupClosed(WindowHost popup)
    {
        _open.Remove(popup);
        _closing?.Remove(popup);
        if (popup.PopupNode is { } node && node.Opened == popup)
            node.Opened = null;
    }

    private void Close(WindowHost popup, bool immediate = false)
    {
        popup.OpenPopups?.CloseAll();
        _open.Remove(popup);
        if (popup.PopupNode is { } node && node.Opened == popup)
            node.Opened = null;

        if (!immediate && popup.TryBeginPopupClose(_finishClosing ??= FinishClosing))
        {
            (_closing ??= []).Add(popup);
            return;
        }

        popup.Close();
    }

    private void FinishClosing(WindowHost popup)
    {
        _closing?.Remove(popup);
        if (!popup.IsClosed)
            popup.Close();
    }

    private void CloseClosingFor(PopupNode node)
    {
        if (_closing is null)
            return;
        for (int i = _closing.Count - 1; i >= 0; i--)
        {
            WindowHost closing = _closing[i];
            if (closing.PopupNode == node)
            {
                _closing.RemoveAt(i);
                if (!closing.IsClosed)
                    closing.Close();
            }
        }
    }
}
