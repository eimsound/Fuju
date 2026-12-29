using System.Runtime.InteropServices;
using Fuju.Apple.Interop;

namespace Fuju.Apple.MacOS;

/// <summary>
/// <c>NSMenu</c>s built from a menu description (<see cref="MenuEntry"/>, <see cref="MenuBarItem"/>): the application's
/// menus in the main menu, or one context menu. One target object receives every item's action and validation.
/// </summary>
/// <remarks>
/// <para>
/// Each item created here has the target <c>FujuMenuTarget</c>, the action <c>fujuMenuItemChosen:</c> and as its tag
/// the index of its entry in this object. The menus enable their items automatically (<c>autoenablesItems</c>), so
/// AppKit asks the target's <c>validateMenuItem:</c> about every item whenever a menu updates: before it opens and
/// before a key equivalent is looked up. Validation reads the entry's enabled state and sets the check mark of a
/// check or radio item. A top-level item of the menu bar has the target and action as well, so that its
/// <see cref="MenuBarItem.IsEnabled"/> is read the same way; an item with a submenu opens it and sends no action. A
/// header is AppKit's section header (<c>sectionHeaderWithTitle:</c>), which has no target, action or tag.
/// </para>
/// <para>
/// A menu whose entries a function makes (<see cref="MenuBarItem.ItemsSource"/>, <see cref="MenuFlyoutSubItemEntry.ItemsSource"/>)
/// has the target as its delegate: AppKit sends <c>menuNeedsUpdate:</c> before it opens, and its items are then made
/// anew. A menu of the menu bar is filled when the bar is set as well, since AppKit looks for a key equivalent only among
/// the items a menu has; a submenu starts empty, as its entries may go on without end (a folder in a folder).
/// </para>
/// <para>
/// An accelerator becomes the item's key equivalent when it is written as modifiers and a key joined by <c>+</c>
/// (<c>"Ctrl+Shift+S"</c>, <c>"Alt+F2"</c>) or with the system's symbols (<c>"⇧⌘S"</c>); see
/// <see cref="KeyEquivalent"/>. Any other accelerator text is not shown. Icons are not shown.
/// </para>
/// </remarks>
internal sealed unsafe class MacMenu : IDisposable
{
    internal static class Sel
    {
        internal static readonly nint InitWithTitle = ObjC.Sel("initWithTitle:"u8);
        internal static readonly nint SeparatorItem = ObjC.Sel("separatorItem"u8);
        internal static readonly nint SectionHeaderWithTitle = ObjC.Sel("sectionHeaderWithTitle:"u8);
        internal static readonly nint SetTarget = ObjC.Sel("setTarget:"u8);
        internal static readonly nint SetTag = ObjC.Sel("setTag:"u8);
        internal static readonly nint Tag = ObjC.Sel("tag"u8);
        internal static readonly nint SetState = ObjC.Sel("setState:"u8);
        internal static readonly nint SetKeyEquivalentModifierMask = ObjC.Sel("setKeyEquivalentModifierMask:"u8);
        internal static readonly nint MainMenu = ObjC.Sel("mainMenu"u8);
        internal static readonly nint NumberOfItems = ObjC.Sel("numberOfItems"u8);
        internal static readonly nint RemoveItemAtIndex = ObjC.Sel("removeItemAtIndex:"u8);
        internal static readonly nint PopUpMenuPositioningItem = ObjC.Sel("popUpMenuPositioningItem:atLocation:inView:"u8);
        internal static readonly nint Chosen = ObjC.Sel("fujuMenuItemChosen:"u8);
        internal static readonly nint ValidateMenuItem = ObjC.Sel("validateMenuItem:"u8);
        internal static readonly nint MenuNeedsUpdate = ObjC.Sel("menuNeedsUpdate:"u8);
        internal static readonly nint RemoveAllItems = ObjC.Sel("removeAllItems"u8);
        internal static readonly nint SetDelegate = ObjC.Sel("setDelegate:"u8);
        internal static readonly nint SetUserInterfaceLayoutDirection = ObjC.Sel("setUserInterfaceLayoutDirection:"u8);
    }

    // NSEventModifierFlags.
    internal const nuint ShiftKeyMask = 1 << 17;
    internal const nuint ControlKeyMask = 1 << 18;
    internal const nuint OptionKeyMask = 1 << 19;
    internal const nuint CommandKeyMask = 1 << 20;

    // NSControlStateValue.
    internal const long StateOff = 0;
    internal const long StateOn = 1;

    private static nint s_targetClass;
    private static nint s_ownerOffset;
    private static MacMenu? s_bar;

    private readonly Action<MenuEntry> _invoke;
    private readonly List<MenuEntry?> _entries = []; // By tag; null for a top-level item of the menu bar.
    private readonly List<Func<bool>?> _enabled = [];
    private readonly Stack<int> _freeTags = []; // Of items a refilled menu dropped.
    private readonly Dictionary<nint, Filled> _filled = []; // The menus filled as they open, by their NSMenu.
    private Filled? _filling;
    private GCHandle _self;
    private nint _target;

    internal MacMenu(Action<MenuEntry> invoke)
    {
        _invoke = invoke;
        EnsureClass();
        _self = GCHandle.Alloc(this);
        _target = Msg.Id(Msg.Id(s_targetClass, Foundation.Sel.Alloc), Foundation.Sel.Init);
        *(nint*)(_target + s_ownerOffset) = GCHandle.ToIntPtr(_self);
    }

    /// <summary>The target class, <c>FujuMenuTarget</c>; for the signature tests.</summary>
    internal static nint TargetClass
    {
        get
        {
            EnsureClass();
            return s_targetClass;
        }
    }

    /// <summary>The menus of the menu bar last set, for tests; null when none are set.</summary>
    internal static MacMenu? Bar => s_bar;

    /// <summary>The object every item sends its action to.</summary>
    internal nint Target => _target;

    /// <summary>
    /// Replaces the application's menus in the main menu with <paramref name="items"/>, after the application menu at
    /// index 0. Main thread only.
    /// </summary>
    internal static void SetBar(nint application, MenuBarItem[] items, Action<MenuEntry> invoke)
    {
        using (ObjC.AutoreleasePool())
        {
            nint main = Msg.Id(application, Sel.MainMenu);
            for (long count = Msg.Int(main, Sel.NumberOfItems); count > 1; count--)
                Msg.Void(main, Sel.RemoveItemAtIndex, count - 1);
            s_bar?.Dispose();
            s_bar = null;
            if (items.Length == 0)
                return;

            var bar = new MacMenu(invoke);
            for (int i = 0; i < items.Length; i++)
            {
                MenuBarItem barItem = items[i];
                nint top = bar.NewItem(barItem.Title, null, null, barItem.IsEnabled);
                nint menu = barItem.ItemsSource is { } source // The menu bar shows the submenu's title.
                    ? bar.BuildFilled(barItem.Title, source, rightToLeft: false)
                    : bar.Build(barItem.Title, barItem.Items);
                if (barItem.ItemsSource is not null)
                    bar.Fill(menu); // AppKit looks for a key equivalent in the items a menu has, without asking its delegate for them.
                Msg.Void(top, AppKit.Sel.SetSubmenu, menu);
                Msg.Void(main, AppKit.Sel.AddItem, top);
                ObjC.Release(menu);
                ObjC.Release(top);
            }

            s_bar = bar;
        }
    }

    /// <summary>
    /// Builds a menu from entries, with a +1 reference the caller releases; laid out from right to left, with its
    /// submenus, when <paramref name="rightToLeft"/> is set, and otherwise in the application's direction.
    /// </summary>
    internal nint Build(string title, MenuEntry[] entries, bool rightToLeft = false)
    {
        nint menu = NewMenu(title, rightToLeft);
        Add(menu, entries, rightToLeft);
        return menu;
    }

    /// <summary>Makes a menu that <paramref name="source"/> fills each time it is about to show, with a +1 reference the caller releases.</summary>
    private nint BuildFilled(string title, Func<MenuEntry[]> source, bool rightToLeft)
    {
        nint menu = NewMenu(title, rightToLeft);
        _filled.Add(menu, new Filled(source, rightToLeft));
        _filling?.Menus.Add(menu);
        Msg.Void(menu, Sel.SetDelegate, _target);
        return menu;
    }

    /// <summary>Makes a filled menu's items anew.</summary>
    private void Fill(nint menu)
    {
        if (!_filled.TryGetValue(menu, out Filled? filled))
            return;
        MenuEntry[] entries = filled.Source(); // First: the old items stay if it throws.
        Msg.Void(menu, Sel.RemoveAllItems);
        Forget(filled);
        Filled? outer = _filling;
        _filling = filled;
        try
        {
            Add(menu, entries, filled.RightToLeft);
        }
        finally
        {
            _filling = outer;
        }
    }

    /// <summary>Frees the tags of a filled menu's items and of the filled menus inside it, which went with them.</summary>
    private void Forget(Filled filled)
    {
        foreach (int tag in filled.Tags)
        {
            _entries[tag] = null;
            _enabled[tag] = null;
            _freeTags.Push(tag);
        }

        filled.Tags.Clear();
        foreach (nint inner in filled.Menus)
        {
            if (_filled.Remove(inner, out Filled? gone))
                Forget(gone);
        }

        filled.Menus.Clear();
    }

    /// <summary>A menu whose entries a function makes: the function, and the tags and filled menus its items have now.</summary>
    private sealed class Filled(Func<MenuEntry[]> source, bool rightToLeft)
    {
        public Func<MenuEntry[]> Source { get; } = source;

        public bool RightToLeft { get; } = rightToLeft;

        public List<int> Tags { get; } = [];

        public List<nint> Menus { get; } = [];
    }

    private static nint NewMenu(string title, bool rightToLeft)
    {
        nint nsTitle = Foundation.NewString(title);
        nint menu = Msg.Id(Msg.Id(ObjC.Class("NSMenu"u8), Foundation.Sel.Alloc), Sel.InitWithTitle, nsTitle);
        ObjC.Release(nsTitle);
        if (rightToLeft)
            Msg.Void(menu, Sel.SetUserInterfaceLayoutDirection, 1L); // NSUserInterfaceLayoutDirectionRightToLeft
        return menu;
    }

    private void Add(nint menu, MenuEntry[] entries, bool rightToLeft)
    {
        for (int i = 0; i < entries.Length; i++)
        {
            MenuEntry entry = entries[i];
            if (entry is MenuFlyoutSeparatorEntry)
            {
                Msg.Void(menu, AppKit.Sel.AddItem, Msg.Id(ObjC.Class("NSMenuItem"u8), Sel.SeparatorItem));
                continue;
            }

            if (entry is MenuFlyoutHeaderEntry)
            {
                // AppKit's own header (macOS 14): drawn as one, not selectable, with no action.
                nint text = Foundation.NewString(entry.Text);
                Msg.Void(menu, AppKit.Sel.AddItem, Msg.Id(ObjC.Class("NSMenuItem"u8), Sel.SectionHeaderWithTitle, text));
                ObjC.Release(text);
                continue;
            }

            nint item = NewItem(entry.Text, entry.Accelerator, entry, entry.IsEnabled);
            if (entry is MenuFlyoutSubItemEntry sub)
            {
                nint submenu = sub.ItemsSource is { } source
                    ? BuildFilled(sub.Text, source, rightToLeft)
                    : Build(sub.Text, sub.Items, rightToLeft);
                Msg.Void(item, AppKit.Sel.SetSubmenu, submenu);
                ObjC.Release(submenu);
            }

            Msg.Void(menu, AppKit.Sel.AddItem, item);
            ObjC.Release(item);
        }
    }

    /// <summary>Stops answering the items' actions and validation and releases the target.</summary>
    public void Dispose()
    {
        if (_target == 0)
            return;
        *(nint*)(_target + s_ownerOffset) = 0;
        ObjC.Release(_target);
        _target = 0;
        _self.Free();
    }

    /// <summary>
    /// Reads an accelerator's text as a key equivalent: the characters of its key and the modifier flags; null when
    /// the text is not one.
    /// </summary>
    /// <remarks>
    /// The text is modifiers and a key joined by <c>+</c>, the modifiers in any order and case: <c>Ctrl</c>, <c>Cmd</c>,
    /// <c>Command</c>, <c>Meta</c> or <c>⌘</c> for Command (<c>Ctrl</c> as the system's primary modifier, as
    /// <see cref="KeyModifiers.Primary"/> is: a menu described once for every system writes <c>"Ctrl+S"</c>);
    /// <c>Control</c> or <c>⌃</c> for the Control key; <c>Alt</c>, <c>Option</c>,
    /// <c>Opt</c> or <c>⌥</c>; <c>Shift</c> or <c>⇧</c>. The symbols may also come directly before the key without
    /// <c>+</c> (<c>⇧⌘S</c>). The key is one character (a letter is matched in lower case, with Shift as a modifier),
    /// or one of <c>F1</c> to <c>F20</c>, <c>Enter</c>, <c>Return</c>, <c>Tab</c>, <c>Space</c>, <c>Esc</c>,
    /// <c>Escape</c>, <c>Backspace</c>, <c>Delete</c>, <c>Del</c>, <c>Insert</c>, <c>Home</c>, <c>End</c>,
    /// <c>PageUp</c>, <c>PageDown</c>, <c>Up</c>, <c>Down</c>, <c>Left</c>, <c>Right</c>, and the arrows <c>↑</c>,
    /// <c>↓</c>, <c>←</c>, <c>→</c>. <c>Delete</c> is the key that deletes backwards, as on a Mac keyboard;
    /// <c>Del</c> deletes forwards.
    /// </remarks>
    internal static string? KeyEquivalent(string? accelerator, out nuint modifiers)
    {
        modifiers = 0;
        if (string.IsNullOrWhiteSpace(accelerator))
            return null;
        ReadOnlySpan<char> rest = accelerator.AsSpan().Trim();
        while (true)
        {
            int plus = rest.Length > 1 ? rest[..^1].IndexOf('+') : -1; // A final '+' is the key itself.
            if (plus < 0)
                break;
            nuint modifier = Modifier(rest[..plus].Trim());
            if (modifier == 0)
                return null;
            modifiers |= modifier;
            rest = rest[(plus + 1)..].Trim();
        }

        while (rest.Length > 1 && Modifier(rest[..1]) is var symbol && symbol != 0)
        {
            modifiers |= symbol;
            rest = rest[1..];
        }

        return Key(rest);
    }

    private static nuint Modifier(ReadOnlySpan<char> name)
    {
        if (name.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) || name.Equals("Cmd", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("Command", StringComparison.OrdinalIgnoreCase) || name.Equals("Meta", StringComparison.OrdinalIgnoreCase) ||
            name.SequenceEqual("⌘"))
            return CommandKeyMask; // Ctrl is the primary modifier: Command on Apple systems.
        if (name.Equals("Control", StringComparison.OrdinalIgnoreCase) || name.SequenceEqual("⌃"))
            return ControlKeyMask;
        if (name.Equals("Alt", StringComparison.OrdinalIgnoreCase) || name.Equals("Option", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("Opt", StringComparison.OrdinalIgnoreCase) || name.SequenceEqual("⌥"))
            return OptionKeyMask;
        if (name.Equals("Shift", StringComparison.OrdinalIgnoreCase) || name.SequenceEqual("⇧"))
            return ShiftKeyMask;
        return 0;
    }

    private static string? Key(ReadOnlySpan<char> key)
    {
        if (key.Length == 1)
            return key[0] is '↑' ? "\uF700" : key[0] is '↓' ? "\uF701" : key[0] is '←' ? "\uF702" : key[0] is '→' ? "\uF703"
                : char.IsControl(key[0]) || char.IsWhiteSpace(key[0]) ? null : char.ToLowerInvariant(key[0]).ToString();
        if (key.Length is 2 or 3 && key[0] is 'F' or 'f' && char.IsAsciiDigit(key[1]) && (key.Length == 2 || char.IsAsciiDigit(key[2])))
        {
            int f = key.Length == 2 ? key[1] - '0' : ((key[1] - '0') * 10) + (key[2] - '0');
            if (f is >= 1 and <= 20)
                return ((char)(0xF704 + f - 1)).ToString(); // NSF1FunctionKey and on.
        }

        return Named(key, "Enter") || Named(key, "Return") ? "\r"
            : Named(key, "Tab") ? "\t"
            : Named(key, "Space") ? " "
            : Named(key, "Esc") || Named(key, "Escape") ? "\u001B"
            : Named(key, "Backspace") || Named(key, "Delete") ? "\b" // NSBackspaceCharacter: the key that deletes backwards.
            : Named(key, "Del") ? "\uF728" // NSDeleteFunctionKey: forward delete.
            : Named(key, "Insert") ? "\uF727"
            : Named(key, "Home") ? "\uF729"
            : Named(key, "End") ? "\uF72B"
            : Named(key, "PageUp") ? "\uF72C"
            : Named(key, "PageDown") ? "\uF72D"
            : Named(key, "Up") ? "\uF700"
            : Named(key, "Down") ? "\uF701"
            : Named(key, "Left") ? "\uF702"
            : Named(key, "Right") ? "\uF703"
            : null;
    }

    private static bool Named(ReadOnlySpan<char> key, string name) => key.Equals(name, StringComparison.OrdinalIgnoreCase);

    /// <summary>Creates an item sending its action to the target, with a +1 reference the caller releases.</summary>
    private nint NewItem(string title, string? accelerator, MenuEntry? entry, Func<bool>? enabled)
    {
        string? key = KeyEquivalent(accelerator, out nuint modifiers);
        nint nsTitle = Foundation.NewString(title);
        nint nsKey = Foundation.NewString(key ?? string.Empty);
        nint item = Msg.Id(Msg.Id(ObjC.Class("NSMenuItem"u8), Foundation.Sel.Alloc), AppKit.Sel.InitWithTitleActionKeyEquivalent,
            nsTitle, Sel.Chosen, nsKey);
        ObjC.Release(nsKey);
        ObjC.Release(nsTitle);
        if (key is not null)
            Msg.Void(item, Sel.SetKeyEquivalentModifierMask, modifiers);
        Msg.Void(item, Sel.SetTarget, _target);
        if (!_freeTags.TryPop(out int tag))
        {
            tag = _entries.Count;
            _entries.Add(null);
            _enabled.Add(null);
        }

        Msg.Void(item, Sel.SetTag, (long)tag);
        _entries[tag] = entry;
        _enabled[tag] = enabled;
        _filling?.Tags.Add(tag);
        return item;
    }

    private bool Validate(nint item)
    {
        long tag = Msg.Int(item, Sel.Tag);
        if ((ulong)tag >= (ulong)_entries.Count)
            return false;
        switch (_entries[(int)tag])
        {
            case ToggleMenuFlyoutItemEntry toggle:
                Msg.Void(item, Sel.SetState, toggle.IsChecked() ? StateOn : StateOff);
                break;
            case RadioMenuFlyoutItemEntry radio:
                Msg.Void(item, Sel.SetState, radio.IsSelected() ? StateOn : StateOff);
                break;
        }

        return _enabled[(int)tag] is not { } enabled || enabled();
    }

    private void Choose(nint item)
    {
        long tag = Msg.Int(item, Sel.Tag);
        if ((ulong)tag < (ulong)_entries.Count && _entries[(int)tag] is { } entry)
            _invoke(entry);
    }

    private static MacMenu? Owner(nint target)
    {
        nint handle = *(nint*)(target + s_ownerOffset);
        return handle == 0 ? null : GCHandle.FromIntPtr(handle).Target as MacMenu;
    }

    private static void EnsureClass()
    {
        if (s_targetClass != 0)
            return;
        AppKit.EnsureLoaded();
        ObjC.ClassBuilder builder = ObjC.DefineClass(ObjC.Class("NSObject"u8), "FujuMenuTarget"u8);
        builder.AddPointerIvar("fujuOwner"u8);
        builder.AddMethod(Sel.Chosen, (delegate* unmanaged<nint, nint, nint, void>)&Chosen, "v@:@"u8);
        builder.AddMethod(Sel.ValidateMenuItem, (delegate* unmanaged<nint, nint, nint, byte>)&ValidateMenuItem, "B@:@"u8);
        builder.AddMethod(Sel.MenuNeedsUpdate, (delegate* unmanaged<nint, nint, nint, void>)&MenuNeedsUpdate, "v@:@"u8);
        s_targetClass = builder.Register();
        s_ownerOffset = ObjC.IvarOffset(s_targetClass, "fujuOwner"u8);
    }

    [UnmanagedCallersOnly]
    private static void Chosen(nint self, nint cmd, nint item)
    {
        try
        {
            Owner(self)?.Choose(item);
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void MenuNeedsUpdate(nint self, nint cmd, nint menu)
    {
        try
        {
            Owner(self)?.Fill(menu);
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    [UnmanagedCallersOnly]
    private static byte ValidateMenuItem(nint self, nint cmd, nint item)
    {
        try
        {
            return Owner(self)?.Validate(item) == true ? (byte)1 : (byte)0;
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
            return 0;
        }
    }
}
