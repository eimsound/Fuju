using Fuju.Accessibility;
using Fuju.Animation;
using Fuju.Controls;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Theming;

namespace Fuju;

/// <summary>
/// A text's edit bar: the commands a finger gets on text (a text box's Cut, Copy, Paste and Select All, a selection
/// area's Copy and Select All), short buttons in a row above the selection, as phones show them; only those that apply
/// now are shown. It takes neither the focus nor the keyboard, so the text keeps both. While a finger is on the window
/// or the selection moves (a scroll, a handle's drag) it hides, and it comes back once both have been still a moment,
/// as Android's floating toolbar does. A mouse and the keyboard keep the context menu. Where the system shows the edit
/// menu itself (<see cref="IPlatformEditMenu"/>, iOS), the bar is that menu, shown and hidden at the same moments.
/// </summary>
/// <remarks>Accessibility: the popup's root is a horizontal menu; each command is a menu item (role menu item; Invoke).</remarks>
internal sealed class TextEditBar : IAnimator, ISemanticBehaviour, IEditMenuSource
{
    /// <summary>How long the finger and the selection stay still before the bar shows.</summary>
    internal static readonly TimeSpan ShowDelay = TimeSpan.FromMilliseconds(300); // Source: Android's Editor.showFloatingToolbar waits ViewConfiguration.getDoubleTapTimeout().

    private readonly Node _owner;
    private readonly Func<MenuEntry[]> _commands;
    private readonly Func<Rect?> _selectionBounds;
    private readonly Scope? _ownerScope;
    private readonly Signal<bool> _shown = new(false);
    private readonly Signal<Rect> _around = new(default);
    private WindowHost? _host;
    private bool _open;
    private bool _moved;
    private Rect? _bounds;
    private IPlatformEditMenu? _system;
    private bool _systemShown;
    private TextCommand[] _systemCommands = [];
    private MenuEntry[] _systemEntries = [];
    private EditMenuItem[] _systemItems = [];

    /// <param name="owner">The text box or selection area the bar belongs to.</param>
    /// <param name="commands">Its commands; those whose <see cref="MenuEntry.IsEnabled"/> is false when the bar shows are left out.</param>
    /// <param name="selectionBounds">The selection's bounds in the window, or <see langword="null"/> while it is out of sight.</param>
    public TextEditBar(Node owner, Func<MenuEntry[]> commands, Func<Rect?> selectionBounds)
    {
        _owner = owner;
        _commands = commands;
        _selectionBounds = selectionBounds;
        _ownerScope = Scope.Current;
        PopupNode popup = null!;
        PopupPresenter look = AppTheme.Design.Popups;
        var options = new PopupOptions
        {
            Direction = PopupDirection.Above,
            Align = PopupAlign.Center,
            Gap = 8, // Ours: clear of the selection, so the bar covers none of it.
            Margin = look.ShadowMargin,
            AnchorRect = () => _around.Value,
            LightDismiss = false, // A press elsewhere may be a scroll, after which the bar comes back.
            TakesKeyboard = false,
            Backdrop = look.MenuBackdrop,
        };
        popup = UI.ShowPopup(() => _shown.Value, () => look.AnimateMenu(Build(), popup), options);
        popup.Behaviour = this;
        Popup = popup;
        owner.AttachFragment(popup);
    }

    /// <summary>The bar's popup.</summary>
    public PopupNode Popup { get; }

    /// <summary>Whether the bar is open: shown, or hidden for a moment while the finger or the selection moves.</summary>
    public bool IsOpen => _open;

    /// <summary>The commands it shows, for tests.</summary>
    internal string[] ShownCommands => [.. Applicable().Select(e => e.Text)];

    /// <summary>Opens the bar: it shows once the finger is off the window and the selection is still.</summary>
    public void Open()
    {
        if (_owner.Host is not { } host || Applicable().Count == 0)
        {
            Close();
            return;
        }

        if (_host != host)
        {
            Stop();
            Show(false);
            _host = host;
            _system = host.PlatformWindow as IPlatformEditMenu;
        }

        Tracker.Of(host).Attach(this);
        _open = true;
        _bounds = _selectionBounds();
        if (_bounds is { } bounds)
            _around.Value = bounds;
        Show(false);
        _moved = false;
        Wait();
    }

    /// <summary>Closes the bar.</summary>
    public void Close()
    {
        if (!_open)
            return;
        _open = false;
        Show(false);
        Stop();
        if (_host is { } host)
            Tracker.Find(host)?.Detach(this);
    }

    /// <summary>The selection may have moved (after a layout): the bar hides until it is still again.</summary>
    private void Follow()
    {
        if (!_open)
            return;
        if (_owner.Host != _host)
        {
            Close();
            return;
        }

        Rect? bounds = _selectionBounds();
        if (bounds == _bounds)
            return;
        _bounds = bounds;
        if (bounds is { } moved)
            _around.Value = moved;
        Show(false);
        _moved = true;
        Wait();
    }

    private void Wait()
    {
        if (_host is { } host)
            host.Delays.WakeAt(this, host.Delays.After(ShowDelay));
    }

    private void Stop()
    {
        if (_host is not { } host)
            return;
        host.Delays.Cancel(this);
        host.Clock.Remove(this);
    }

    bool IAnimator.Tick(TimeSpan now, bool reduceMotion)
    {
        if (!_open || _host is not { } host)
            return false;
        if (host.IsTouchDown || _moved)
        {
            _moved = false;
            Wait();
            return false;
        }

        Show(_bounds is not null); // Out of sight, it waits for the selection to come back.
        return false;
    }

    /// <summary>Shows or hides the bar: the drawn one, or the system's edit menu where there is one.</summary>
    private void Show(bool shown)
    {
        if (_system is not { } system)
        {
            _shown.Value = shown;
            return;
        }

        if (shown && _bounds is { } bounds)
        {
            TakeSystemItems();
            _systemShown = true;
            system.ShowEditMenu(bounds, this);
        }
        else if (_systemShown)
        {
            _systemShown = false; // Before hiding: the menu reports its dismissal, which is not the user's.
            system.HideEditMenu();
        }
    }

    /// <summary>Takes the commands that apply now for the system's menu, which reads them while it shows. Internal for tests.</summary>
    internal void TakeSystemItems()
    {
        List<MenuEntry> applicable = Applicable();
        var commands = new List<TextCommand>(applicable.Count);
        _systemEntries = [.. applicable];
        _systemItems = new EditMenuItem[applicable.Count];
        for (int i = 0; i < applicable.Count; i++)
        {
            MenuEntry entry = applicable[i];
            _systemItems[i] = new EditMenuItem(entry.StandardCommand, entry.Text);
            if (entry.StandardCommand != TextCommand.None)
                commands.Add(entry.StandardCommand);
        }

        _systemCommands = [.. commands];
    }

    ReadOnlySpan<TextCommand> IEditMenuSource.EditCommands => _systemCommands;

    ReadOnlySpan<EditMenuItem> IEditMenuSource.EditItems => _systemItems;

    void IEditMenuSource.PerformItem(int index)
    {
        _systemShown = false;
        if ((uint)index < (uint)_systemEntries.Length)
            Invoke(_systemEntries[index]);
    }

    string IEditMenuSource.TitleOf(TextCommand command) => Find(command)?.Text ?? "";

    void IEditMenuSource.Perform(TextCommand command)
    {
        _systemShown = false;
        if (Find(command) is not { } entry)
            return;
        // The system's menu takes the finger itself, so the pick is heard here; a drawn item's is heard as the press it is.
        _owner.Host?.ObserveCommand(command);
        Invoke(entry);
    }

    void IEditMenuSource.OnDismissed()
    {
        if (!_systemShown)
            return;
        _systemShown = false;
        Close();
    }

    private MenuEntry? Find(TextCommand command)
    {
        foreach (MenuEntry entry in Applicable())
        {
            if (entry.StandardCommand == command)
                return entry;
        }

        return null;
    }

    private List<MenuEntry> Applicable()
    {
        var applicable = new List<MenuEntry>();
        foreach (MenuEntry entry in Reactive.Untracked(_commands))
        {
            if (!entry.IsSeparator && !entry.IsHeader && entry is not MenuFlyoutSubItemEntry && (entry.IsEnabled is not { } enabled || Reactive.Untracked(enabled)))
                applicable.Add(entry);
        }

        return applicable;
    }

    private Node Build()
    {
        MenuPresenter look = AppTheme.Design.Menus;
        var row = new RowLayout();
        foreach (MenuEntry entry in Applicable())
        {
            if (row.Children.Length > 0)
                row.Add(look.EditBarSeparator());
            Node item = look.EditBarItem(entry);
            item.Clickable(() => Invoke(entry));
            NodeInput.Of(item).Focusability = Focusability.NotFocusable; // The text keeps the focus.
            item.Interaction.Semantics = entry;
            row.Add(item);
        }

        Node root = look.EditBarSurface(row);
        root.Interaction.Semantics = this;
        return root;
    }

    /// <summary>Runs a command, in the scope of the code that made the bar (see <see cref="MenuBehaviour.OwnerScope"/>), and closes the bar; a command may open it again.</summary>
    private void Invoke(MenuEntry entry)
    {
        Close();
        if (_ownerScope is { IsDisposed: false } scope)
        {
            Scope.Activation activation = scope.Enter();
            try
            {
                entry.Invoke();
            }
            finally
            {
                Scope.Exit(activation);
            }
        }
        else
        {
            entry.Invoke();
        }
    }

    void ISemanticBehaviour.Describe(SemanticsBuilder semantics) => semantics.Role(SemanticRole.Menu).Orientation(Orientation.Horizontal);

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request) => false;

    /// <summary>
    /// A text's selection in the window: <paramref name="local"/>, in <paramref name="node"/>'s coordinates, in the
    /// window's, or <see langword="null"/> when a container around the node that clips hides it.
    /// </summary>
    internal static Rect? InWindow(Node node, Rect local)
    {
        Rect box = node.BoundsInWindow;
        float scale = node.Size.Height > 0 ? box.Height / node.Size.Height : 1f;
        var rect = new Rect(box.X + (local.X * scale), box.Y + (local.Y * scale), local.Width * scale, local.Height * scale);
        for (Node? n = node.Parent; n is not null; n = n.Parent)
        {
            if (!n.ClipsContent)
                continue;
            Rect clip = n.BoundsInWindow;
            float top = Math.Max(rect.Y, clip.Y), bottom = Math.Min(rect.Bottom, clip.Bottom);
            float left = Math.Max(rect.X, clip.X), right = Math.Min(rect.Right, clip.Right);
            if (bottom < top || right < left)
                return null;
            rect = new Rect(left, top, right - left, bottom - top);
        }

        return rect;
    }

    /// <summary>The window's open edit bar (one at a time), which follows its selection after every layout.</summary>
    private sealed class Tracker : WindowExtension
    {
        private static readonly WindowExtensionSlot<Tracker> s_slot = new();

        private TextEditBar? _bar;

        public static Tracker Of(WindowHost host) => host.GetOrCreateExtension(s_slot, static () => new Tracker());

        public static Tracker? Find(WindowHost host) => host.GetExtension(s_slot);

        public void Attach(TextEditBar bar)
        {
            if (_bar is { } previous && previous != bar)
                previous.Close();
            _bar = bar;
        }

        public void Detach(TextEditBar bar)
        {
            if (_bar == bar)
                _bar = null;
        }

        public override void OnAfterLayout() => _bar?.Follow();

        public override void OnClosed() => _bar?.Close();
    }
}
