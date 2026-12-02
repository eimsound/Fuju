using Fuju.Graphics;
using Fuju.Platform;

namespace Fuju.Linux.Platform;

/// <summary>What popups and their owners share on both backends: ownership, closing, dismissal and text input.</summary>
/// <remarks>
/// <para>
/// <b>Ownership.</b> A popup knows its owner (a window or another popup), and an owner its open popups. Closing a window
/// closes its popups first, the last opened first, so that child popups always go before their parents.
/// </para>
/// <para>
/// <b>Text input.</b> A popup never has the keyboard focus: its owner keeps it and receives the keys, which the core
/// passes on. A popup's text-input state therefore goes to the window at the root of its chain, its caret moved by the
/// popup's offset from that window's content, and is applied there until the popup stops taking text or closes; then
/// the window's own state applies again.
/// </para>
/// <para>
/// The popup side of this is reached only through <see cref="PopupLink"/>, whose one implementation only a popup
/// creates, so that Native AOT drops it from applications without popups.
/// </para>
/// </remarks>
internal abstract partial class LinuxWindow
{
    private PopupLink? _popupLink;      // Set on a popup: its owner.
    private List<LinuxWindow>? _popups; // This window's open popups, in the order they opened.
    private TextInputState _ownTextInput;
    private LinuxWindow? _textInputPopup; // The popup whose text-input state applies instead of the window's own.

    /// <summary>Whether this window is a popup of another.</summary>
    internal bool IsPopup => _popupLink is not null;

    /// <summary>The window or popup that owns this popup; null for a window.</summary>
    internal LinuxWindow? PopupOwner => _popupLink?.Owner;

    /// <summary>The open popups of this window, for tests.</summary>
    internal int OpenPopupCount => _popups?.Count ?? 0;

    /// <summary>This window's open popups, in the order they opened, or null if it never had one.</summary>
    internal List<LinuxWindow>? OpenPopups => _popups;

    /// <summary>The window at the root of this window's popup chain (the window itself if it is not a popup).</summary>
    internal LinuxWindow PopupRoot
    {
        get
        {
            LinuxWindow root = this;
            while (root._popupLink is { } link)
                root = link.Owner;
            return root;
        }
    }

    /// <summary>Where this window's surface begins in the content of the window at the root of its popup chain.</summary>
    internal Point SurfaceOriginInRoot()
    {
        LinuxWindow window = this;
        float x = 0, y = 0;
        while (window._popupLink is { } link)
        {
            Point origin = window.SurfaceOriginInOwner;
            x += origin.X;
            y += origin.Y;
            window = link.Owner;
        }
        return new Point(x, y);
    }

    /// <summary>
    /// For a popup: where its surface's top-left corner is, in logical pixels of its owner's content. Used to move a
    /// popup's caret into the owner's coordinates.
    /// </summary>
    protected virtual Point SurfaceOriginInOwner => default;

    /// <summary>Makes this window a popup of <paramref name="owner"/>; called by a backend's popup constructor.</summary>
    protected void AttachToOwner(LinuxWindow owner)
    {
        _popupLink = new OwnedPopup(this, owner);
        (owner._popups ??= []).Add(this);
        Platform.AddWindow(this);
    }

    /// <summary>Asks every popup of this window to close, as the system dismissing them (the owner moved, was resized, ...).</summary>
    protected void RequestPopupsClose()
    {
        if (_popups is not { Count: > 0 } popups)
            return;
        for (int i = popups.Count - 1; i >= 0; i--)
        {
            if (i < popups.Count)
                popups[i].ReportCloseRequested();
        }
    }

    /// <summary>Closes this window's popups, the last opened first.</summary>
    private void ClosePopups()
    {
        if (_popups is not { Count: > 0 } popups)
            return;
        for (int i = popups.Count - 1; i >= 0; i--)
        {
            if (i < popups.Count)
                popups[i].Close();
        }
    }

    /// <summary>A text-input state from this window's content: true if a popup's routing took it.</summary>
    private bool RouteTextInput(in TextInputState state)
    {
        if (_popupLink is { } link)
        {
            link.ForwardTextInput(state);
            return true;
        }
        _ownTextInput = state;
        return _textInputPopup is not null; // A popup's state applies until it stops.
    }

    /// <summary>On the window at the root of a popup chain: a popup's text-input state, already in this window's coordinates.</summary>
    private void OnPopupTextInput(LinuxWindow popup, in TextInputState state)
    {
        if (_closed)
            return;
        if (state.IsActive)
        {
            _textInputPopup = popup;
            ApplyOwnTextInput(state);
        }
        else if (_textInputPopup == popup)
        {
            _textInputPopup = null;
            ApplyOwnTextInput(_ownTextInput);
        }
    }

    /// <summary>A popup has closed: it leaves its owner's list, and its text-input state stops applying.</summary>
    private void OnPopupDetached(LinuxWindow popup)
    {
        _popups?.Remove(popup);
        if (_textInputPopup == popup)
        {
            _textInputPopup = null;
            if (!_closed)
                ApplyOwnTextInput(_ownTextInput);
        }
    }

    /// <summary>What only a popup does; see the remarks of this part.</summary>
    private abstract class PopupLink
    {
        public abstract LinuxWindow Owner { get; }

        public abstract void ForwardTextInput(in TextInputState state);

        public abstract void Detach();
    }

    private sealed class OwnedPopup(LinuxWindow popup, LinuxWindow owner) : PopupLink
    {
        public override LinuxWindow Owner => owner;

        public override void ForwardTextInput(in TextInputState state)
        {
            // Up to the window at the root of the chain, adding each popup's offset from its owner.
            Point origin = popup.SurfaceOriginInRoot();
            Rect caret = state.CaretBounds;
            popup.PopupRoot.OnPopupTextInput(popup, state with { CaretBounds = new Rect(caret.X + origin.X, caret.Y + origin.Y, caret.Width, caret.Height) });
        }

        public override void Detach()
        {
            // The chain's root may hold this popup's state; the direct owner holds it in its list.
            LinuxWindow root = owner;
            while (root._popupLink is { } link)
                root = link.Owner;
            if (root != owner)
                root.OnPopupDetached(popup);
            owner.OnPopupDetached(popup);
        }
    }
}
