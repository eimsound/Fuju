using System.Runtime.InteropServices;

namespace Fuju.Accessibility.AccessKit;

/// <summary>
/// AccessKit's C interface (<c>native/include/accesskit/accesskit.h</c>, accesskit-c 0.24.0 over accesskit 0.25) in
/// Fuju's native library: the platform-independent part, which builds nodes and tree updates and reads action
/// requests. The platform adapters' functions are bound in the platform assemblies. Only the functions the writer
/// calls are declared; under Native AOT the linker keeps AccessKit only in applications that reach them.
/// </summary>
/// <remarks>
/// Every enum of the header is a <c>uint8_t</c>, passed here as <see cref="byte"/>; C's <c>bool</c> is one byte; node
/// identifiers are <c>uint64_t</c>; <c>size_t</c> is <see cref="nuint"/>. Strings go through the <c>_with_length</c>
/// setters with UTF-8 bytes, which AccessKit copies. The sizes of the structs below, the offsets of the action request's
/// fields and some of the enum values are checked against the header by
/// <c>AccessKitTests.TheBindingsMatchTheHeader</c> (<c>Fuju.Native.Tests</c>).
/// </remarks>
internal static unsafe partial class AccessKitNative
{
    private const string Library = "fuju_native";

    [StructLayout(LayoutKind.Sequential)]
    public struct AkAffine
    {
        public double A, B, C, D, E, F;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct AkRect
    {
        public double X0, Y0, X1, Y1;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PointD
    {
        public double X, Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct TextPosition
    {
        public ulong Node;
        public nuint CharacterIndex;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct TextSelection
    {
        public TextPosition Anchor;
        public TextPosition Focus;
    }

    /// <summary><c>accesskit_tree_id</c>: 16 bytes of a UUID, aligned as bytes.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct TreeId
    {
        public fixed byte Bytes[16];
    }

    /// <summary><c>accesskit_action_data</c>: a C enum tag and a union whose largest member is a text selection (32 bytes).</summary>
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    public struct ActionData
    {
        [FieldOffset(0)] public int Tag;
        [FieldOffset(8)] public int CustomAction;
        [FieldOffset(8)] public byte* Value;
        [FieldOffset(8)] public double NumericValue;
        [FieldOffset(8)] public byte ScrollUnit;
        [FieldOffset(8)] public byte ScrollHint;
        [FieldOffset(8)] public PointD Point;
        [FieldOffset(8)] public TextSelection Selection;
    }

    /// <summary><c>accesskit_opt_action_data</c>.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 48)]
    public struct OptActionData
    {
        [FieldOffset(0)] public byte HasValue;
        [FieldOffset(8)] public ActionData Value;
    }

    /// <summary><c>accesskit_action_request</c>: the action at 0, the tree identifier's bytes at 1, the node at 24, the data at 32.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 80)]
    public struct ActionRequest
    {
        [FieldOffset(0)] public byte Action;
        [FieldOffset(1)] public TreeId TargetTree;
        [FieldOffset(24)] public ulong TargetNode;
        [FieldOffset(32)] public OptActionData Data;
    }

    // Action data tags (accesskit_action_data_Tag).
    public const int DataCustomAction = 0, DataValue = 1, DataNumericValue = 2, DataScrollUnit = 3, DataScrollHint = 4,
        DataScrollToPoint = 5, DataSetScrollOffset = 6, DataSetTextSelection = 7;

    // ---- Nodes ----

    [LibraryImport(Library, EntryPoint = "accesskit_node_new")]
    public static partial nint NodeNew(byte role);

    [LibraryImport(Library, EntryPoint = "accesskit_node_free")]
    public static partial void NodeFree(nint node);

    [LibraryImport(Library, EntryPoint = "accesskit_node_debug")]
    public static partial byte* NodeDebug(nint node);

    [LibraryImport(Library, EntryPoint = "accesskit_string_free")]
    public static partial void StringFree(byte* value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_add_action")]
    public static partial void AddAction(nint node, byte action);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_label_with_length")]
    public static partial void SetLabel(nint node, byte* value, nuint length);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_description_with_length")]
    public static partial void SetDescription(nint node, byte* value, nuint length);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_value_with_length")]
    public static partial void SetValue(nint node, byte* value, nuint length);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_placeholder_with_length")]
    public static partial void SetPlaceholder(nint node, byte* value, nuint length);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_role_description_with_length")]
    public static partial void SetRoleDescription(nint node, byte* value, nuint length);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_state_description_with_length")]
    public static partial void SetStateDescription(nint node, byte* value, nuint length);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_keyboard_shortcut_with_length")]
    public static partial void SetKeyboardShortcut(nint node, byte* value, nuint length);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_url_with_length")]
    public static partial void SetUrl(nint node, byte* value, nuint length);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_language_with_length")]
    public static partial void SetLanguage(nint node, byte* value, nuint length);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_author_id_with_length")]
    public static partial void SetAuthorId(nint node, byte* value, nuint length);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_numeric_value")]
    public static partial void SetNumericValue(nint node, double value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_min_numeric_value")]
    public static partial void SetMinNumericValue(nint node, double value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_max_numeric_value")]
    public static partial void SetMaxNumericValue(nint node, double value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_numeric_value_step")]
    public static partial void SetNumericValueStep(nint node, double value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_numeric_value_jump")]
    public static partial void SetNumericValueJump(nint node, double value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_toggled")]
    public static partial void SetToggled(nint node, byte value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_selected")]
    public static partial void SetSelected(nint node, byte value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_expanded")]
    public static partial void SetExpanded(nint node, byte value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_disabled")]
    public static partial void SetDisabled(nint node);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_read_only")]
    public static partial void SetReadOnly(nint node);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_required")]
    public static partial void SetRequired(nint node);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_is_spelling_error")]
    public static partial void SetIsSpellingError(nint node);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_is_grammar_error")]
    public static partial void SetIsGrammarError(nint node);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_is_search_match")]
    public static partial void SetIsSearchMatch(nint node);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_is_suggestion")]
    public static partial void SetIsSuggestion(nint node);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_modal")]
    public static partial void SetModal(nint node);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_busy")]
    public static partial void SetBusy(nint node);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_hidden")]
    public static partial void SetHidden(nint node);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_multiselectable")]
    public static partial void SetMultiselectable(nint node);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_visited")]
    public static partial void SetVisited(nint node);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_clips_children")]
    public static partial void SetClipsChildren(nint node);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_live_atomic")]
    public static partial void SetLiveAtomic(nint node);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_invalid")]
    public static partial void SetInvalid(nint node, byte value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_live")]
    public static partial void SetLive(nint node, byte value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_orientation")]
    public static partial void SetOrientation(nint node, byte value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_text_direction")]
    public static partial void SetTextDirection(nint node, byte value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_has_popup")]
    public static partial void SetHasPopup(nint node, byte value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_level")]
    public static partial void SetLevel(nint node, nuint value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_position_in_set")]
    public static partial void SetPositionInSet(nint node, nuint value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_size_of_set")]
    public static partial void SetSizeOfSet(nint node, nuint value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_row_index")]
    public static partial void SetRowIndex(nint node, nuint value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_column_index")]
    public static partial void SetColumnIndex(nint node, nuint value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_row_count")]
    public static partial void SetRowCount(nint node, nuint value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_column_count")]
    public static partial void SetColumnCount(nint node, nuint value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_row_span")]
    public static partial void SetRowSpan(nint node, nuint value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_column_span")]
    public static partial void SetColumnSpan(nint node, nuint value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_scroll_x")]
    public static partial void SetScrollX(nint node, double value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_scroll_x_min")]
    public static partial void SetScrollXMin(nint node, double value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_scroll_x_max")]
    public static partial void SetScrollXMax(nint node, double value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_scroll_y")]
    public static partial void SetScrollY(nint node, double value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_scroll_y_min")]
    public static partial void SetScrollYMin(nint node, double value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_scroll_y_max")]
    public static partial void SetScrollYMax(nint node, double value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_children")]
    public static partial void SetChildren(nint node, nuint length, ulong* values);

    [LibraryImport(Library, EntryPoint = "accesskit_node_push_labelled_by")]
    public static partial void PushLabelledBy(nint node, ulong item);

    [LibraryImport(Library, EntryPoint = "accesskit_node_push_described_by")]
    public static partial void PushDescribedBy(nint node, ulong item);

    [LibraryImport(Library, EntryPoint = "accesskit_node_push_controlled")]
    public static partial void PushControlled(nint node, ulong item);

    [LibraryImport(Library, EntryPoint = "accesskit_node_push_detail")]
    public static partial void PushDetail(nint node, ulong item);

    [LibraryImport(Library, EntryPoint = "accesskit_node_push_flow_to")]
    public static partial void PushFlowTo(nint node, ulong item);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_aria_current")]
    public static partial void SetAriaCurrent(nint node, byte value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_sort_direction")]
    public static partial void SetSortDirection(nint node, byte value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_error_message")]
    public static partial void SetErrorMessage(nint node, ulong value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_active_descendant")]
    public static partial void SetActiveDescendant(nint node, ulong value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_transform")]
    public static partial void SetTransform(nint node, AkAffine value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_bounds")]
    public static partial void SetBounds(nint node, AkRect value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_character_lengths")]
    public static partial void SetCharacterLengths(nint node, nuint length, byte* values);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_character_positions")]
    public static partial void SetCharacterPositions(nint node, nuint length, float* values);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_character_widths")]
    public static partial void SetCharacterWidths(nint node, nuint length, float* values);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_word_starts")]
    public static partial void SetWordStarts(nint node, nuint length, byte* values);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_previous_on_line")]
    public static partial void SetPreviousOnLine(nint node, ulong value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_next_on_line")]
    public static partial void SetNextOnLine(nint node, ulong value);

    [LibraryImport(Library, EntryPoint = "accesskit_node_set_text_selection")]
    public static partial void SetTextSelection(nint node, TextSelection value);

    [LibraryImport(Library, EntryPoint = "accesskit_custom_action_new")]
    public static partial nint CustomActionNew(int id);

    [LibraryImport(Library, EntryPoint = "accesskit_custom_action_set_description_with_length")]
    public static partial void CustomActionSetDescription(nint action, byte* value, nuint length);

    [LibraryImport(Library, EntryPoint = "accesskit_node_push_custom_action")]
    public static partial void PushCustomAction(nint node, nint action);

    // ---- Tree updates ----

    [LibraryImport(Library, EntryPoint = "accesskit_tree_update_with_capacity_and_focus")]
    public static partial nint TreeUpdateWithCapacityAndFocus(nuint capacity, ulong focus);

    [LibraryImport(Library, EntryPoint = "accesskit_tree_update_push_node")]
    public static partial void TreeUpdatePushNode(nint update, ulong id, nint node);

    [LibraryImport(Library, EntryPoint = "accesskit_tree_update_set_tree_info")]
    public static partial void TreeUpdateSetTreeInfo(nint update, nint tree);

    [LibraryImport(Library, EntryPoint = "accesskit_tree_update_free")]
    public static partial void TreeUpdateFree(nint update);

    [LibraryImport(Library, EntryPoint = "accesskit_tree_update_debug")]
    public static partial byte* TreeUpdateDebug(nint update);

    [LibraryImport(Library, EntryPoint = "accesskit_tree_info_new")]
    public static partial nint TreeInfoNew(ulong root);

    [LibraryImport(Library, EntryPoint = "accesskit_tree_info_set_toolkit_name_with_length")]
    public static partial void TreeInfoSetToolkitName(nint tree, byte* value, nuint length);

    [LibraryImport(Library, EntryPoint = "accesskit_action_request_free")]
    public static partial void ActionRequestFree(nint request);
}
