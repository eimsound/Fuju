using Fuju.Linux.Interop;

namespace Fuju.Linux.Xkb;

/// <summary>
/// libxkbcommon (and, for X11, libxkbcommon-x11), opened at run time: keymaps, keyboard state, keysyms and compose
/// sequences. The libraries are loaded when a keyboard first appears.
/// </summary>
internal static unsafe class XkbCommon
{
    public const int XKB_KEYMAP_FORMAT_TEXT_V1 = 1;
    public const int XKB_STATE_MODS_EFFECTIVE = 1 << 3;
    public const int XKB_STATE_LAYOUT_EFFECTIVE = 1 << 7;
    public const uint XKB_MOD_INVALID = 0xFFFFFFFF;

    public const int XKB_COMPOSE_FEED_IGNORED = 0;
    public const int XKB_COMPOSE_FEED_ACCEPTED = 1;
    public const int XKB_COMPOSE_NOTHING = 0;
    public const int XKB_COMPOSE_COMPOSING = 1;
    public const int XKB_COMPOSE_COMPOSED = 2;
    public const int XKB_COMPOSE_CANCELLED = 3;

    public const ushort XKB_X11_MIN_MAJOR_XKB_VERSION = 1;
    public const ushort XKB_X11_MIN_MINOR_XKB_VERSION = 0;

    public static delegate* unmanaged<int, nint> ContextNew;
    public static delegate* unmanaged<nint, void> ContextUnref;
    public static delegate* unmanaged<nint, byte*, nuint, int, int, nint> KeymapNewFromBuffer;
    public static delegate* unmanaged<nint, void> KeymapUnref;
    public static delegate* unmanaged<nint, byte*, uint> KeymapModGetIndex;
    public static delegate* unmanaged<nint, uint, int> KeymapKeyRepeats;
    public static delegate* unmanaged<nint, uint> KeymapNumLayouts;
    public static delegate* unmanaged<nint, uint, uint, uint, uint**, int> KeymapKeyGetSymsByLevel;
    public static delegate* unmanaged<nint, nint> StateNew;
    public static delegate* unmanaged<nint, void> StateUnref;
    public static delegate* unmanaged<nint, uint, uint, uint, uint, uint, uint, int> StateUpdateMask;
    public static delegate* unmanaged<nint, uint, uint> StateKeyGetOneSym;
    public static delegate* unmanaged<nint, uint, uint> StateKeyGetUtf32;
    public static delegate* unmanaged<nint, uint, uint> StateKeyGetLayout;
    public static delegate* unmanaged<nint, uint, int, int> StateModIndexIsActive;
    public static delegate* unmanaged<uint, uint> KeysymToUtf32;
    public static delegate* unmanaged<nint, byte*, int, nint> ComposeTableNewFromLocale;
    public static delegate* unmanaged<nint, void> ComposeTableUnref;
    public static delegate* unmanaged<nint, int, nint> ComposeStateNew;
    public static delegate* unmanaged<nint, void> ComposeStateUnref;
    public static delegate* unmanaged<nint, uint, int> ComposeStateFeed;
    public static delegate* unmanaged<nint, void> ComposeStateReset;
    public static delegate* unmanaged<nint, int> ComposeStateGetStatus;
    public static delegate* unmanaged<nint, byte*, nuint, int> ComposeStateGetUtf8;

    // libxkbcommon-x11
    public static delegate* unmanaged<nint, ushort, ushort, int, ushort*, ushort*, byte*, byte*, int> X11SetupXkbExtension;
    public static delegate* unmanaged<nint, int> X11GetCoreKeyboardDeviceId;
    public static delegate* unmanaged<nint, nint, int, int, nint> X11KeymapNewFromDevice;
    public static delegate* unmanaged<nint, nint, int, nint> X11StateNewFromDevice;

    private static string? s_error;
    private static bool s_loaded;
    private static string? s_x11Error;
    private static bool s_x11Loaded;

    /// <summary>Loads libxkbcommon once; returns why it could not, or null.</summary>
    public static string? Load()
    {
        if (s_loaded)
            return s_error;
        s_loaded = true;
        SharedLibrary lib = SharedLibrary.Open(Libraries.XkbCommon);
        ContextNew = (delegate* unmanaged<int, nint>)lib.Symbol("xkb_context_new"u8);
        ContextUnref = (delegate* unmanaged<nint, void>)lib.Symbol("xkb_context_unref"u8);
        KeymapNewFromBuffer = (delegate* unmanaged<nint, byte*, nuint, int, int, nint>)lib.Symbol("xkb_keymap_new_from_buffer"u8);
        KeymapUnref = (delegate* unmanaged<nint, void>)lib.Symbol("xkb_keymap_unref"u8);
        KeymapModGetIndex = (delegate* unmanaged<nint, byte*, uint>)lib.Symbol("xkb_keymap_mod_get_index"u8);
        KeymapKeyRepeats = (delegate* unmanaged<nint, uint, int>)lib.Symbol("xkb_keymap_key_repeats"u8);
        KeymapNumLayouts = (delegate* unmanaged<nint, uint>)lib.Symbol("xkb_keymap_num_layouts"u8);
        KeymapKeyGetSymsByLevel = (delegate* unmanaged<nint, uint, uint, uint, uint**, int>)lib.Symbol("xkb_keymap_key_get_syms_by_level"u8);
        StateNew = (delegate* unmanaged<nint, nint>)lib.Symbol("xkb_state_new"u8);
        StateUnref = (delegate* unmanaged<nint, void>)lib.Symbol("xkb_state_unref"u8);
        StateUpdateMask = (delegate* unmanaged<nint, uint, uint, uint, uint, uint, uint, int>)lib.Symbol("xkb_state_update_mask"u8);
        StateKeyGetOneSym = (delegate* unmanaged<nint, uint, uint>)lib.Symbol("xkb_state_key_get_one_sym"u8);
        StateKeyGetUtf32 = (delegate* unmanaged<nint, uint, uint>)lib.Symbol("xkb_state_key_get_utf32"u8);
        StateKeyGetLayout = (delegate* unmanaged<nint, uint, uint>)lib.Symbol("xkb_state_key_get_layout"u8);
        StateModIndexIsActive = (delegate* unmanaged<nint, uint, int, int>)lib.Symbol("xkb_state_mod_index_is_active"u8);
        KeysymToUtf32 = (delegate* unmanaged<uint, uint>)lib.Symbol("xkb_keysym_to_utf32"u8);
        ComposeTableNewFromLocale = (delegate* unmanaged<nint, byte*, int, nint>)lib.Symbol("xkb_compose_table_new_from_locale"u8);
        ComposeTableUnref = (delegate* unmanaged<nint, void>)lib.Symbol("xkb_compose_table_unref"u8);
        ComposeStateNew = (delegate* unmanaged<nint, int, nint>)lib.Symbol("xkb_compose_state_new"u8);
        ComposeStateUnref = (delegate* unmanaged<nint, void>)lib.Symbol("xkb_compose_state_unref"u8);
        ComposeStateFeed = (delegate* unmanaged<nint, uint, int>)lib.Symbol("xkb_compose_state_feed"u8);
        ComposeStateReset = (delegate* unmanaged<nint, void>)lib.Symbol("xkb_compose_state_reset"u8);
        ComposeStateGetStatus = (delegate* unmanaged<nint, int>)lib.Symbol("xkb_compose_state_get_status"u8);
        ComposeStateGetUtf8 = (delegate* unmanaged<nint, byte*, nuint, int>)lib.Symbol("xkb_compose_state_get_utf8"u8);
        return s_error = lib.Error;
    }

    /// <summary>Loads libxkbcommon-x11 once (after <see cref="Load"/>); returns why it could not, or null.</summary>
    public static string? LoadX11()
    {
        if (Load() is string error)
            return error;
        if (s_x11Loaded)
            return s_x11Error;
        s_x11Loaded = true;
        SharedLibrary lib = SharedLibrary.Open(Libraries.XkbCommonX11);
        X11SetupXkbExtension = (delegate* unmanaged<nint, ushort, ushort, int, ushort*, ushort*, byte*, byte*, int>)lib.Symbol("xkb_x11_setup_xkb_extension"u8);
        X11GetCoreKeyboardDeviceId = (delegate* unmanaged<nint, int>)lib.Symbol("xkb_x11_get_core_keyboard_device_id"u8);
        X11KeymapNewFromDevice = (delegate* unmanaged<nint, nint, int, int, nint>)lib.Symbol("xkb_x11_keymap_new_from_device"u8);
        X11StateNewFromDevice = (delegate* unmanaged<nint, nint, int, nint>)lib.Symbol("xkb_x11_state_new_from_device"u8);
        return s_x11Error = lib.Error;
    }
}
