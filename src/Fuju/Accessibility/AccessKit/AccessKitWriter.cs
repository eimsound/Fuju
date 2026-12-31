using System.Text;
using static Fuju.Accessibility.AccessKit.AccessKitNative;
using Fuju.Graphics;

namespace Fuju.Accessibility.AccessKit;

/// <summary>
/// Turns the semantic tree into AccessKit tree updates, and AccessKit's action requests into
/// <see cref="SemanticActionRequest"/>s. The only code that knows AccessKit's numbering; the tree itself does not.
/// </summary>
/// <remarks>
/// AccessKit takes every pushed node whole, so an update carries each changed element with all its values, its
/// children's identifiers, its transform and its bounds. Elements that left the tree are simply no longer anyone's
/// child: AccessKit drops them itself.
/// </remarks>
internal static unsafe class AccessKitWriter
{
    private const string ToolkitName = "Fuju";

    [ThreadStatic] private static byte[]? t_utf8;
    [ThreadStatic] private static ulong[]? t_ids;
    [ThreadStatic] private static List<SemanticRecord>? t_records;

    /// <summary>Writes the elements to send as a tree update (the whole tree when <paramref name="full"/>); the caller owns the result.</summary>
    public static nint Write(SemanticTree tree, bool full)
    {
        if (tree.Root is not { } root)
            return TreeUpdateWithCapacityAndFocus(0, tree.SentFocus); // Never null: AccessKit's factory must return an update.
        full |= tree.NeedsFullUpdate;
        List<SemanticRecord> records = t_records ??= [];
        ReadOnlySpan<SemanticRecord> update = tree.TakeUpdate(full, records);
        nint result = TreeUpdateWithCapacityAndFocus((nuint)update.Length, tree.FocusId);
        if (full)
        {
            nint info = TreeInfoNew(root.Id);
            WithUtf8(ToolkitName, info, &TreeInfoSetToolkitName);
            TreeUpdateSetTreeInfo(result, info);
        }

        foreach (SemanticRecord record in update)
            TreeUpdatePushNode(result, record.Id, WriteNode(record, tree.CoordinateScale, tree.DescribesFocusAction));
        records.Clear();
        return result;
    }

    /// <summary>Makes the AccessKit node of one element.</summary>
    private static nint WriteNode(SemanticRecord record, float coordinateScale, bool describesFocusAction)
    {
        SemanticProperties p = record.Properties;
        nint node = NodeNew(Role(record.Kind == SemanticRecordKind.TextRun ? SemanticRole.TextRun : p.Role));

        WithUtf8(p.Name, node, &SetLabel);
        WithUtf8(Description(p), node, &SetDescription);
        WithUtf8(p.Value, node, &SetValue);
        WithUtf8(p.Placeholder, node, &SetPlaceholder);
        WithUtf8(p.RoleDescription, node, &SetRoleDescription);
        WithUtf8(p.StateDescription, node, &SetStateDescription);
        WithUtf8(p.KeyboardShortcut, node, &SetKeyboardShortcut);
        WithUtf8(p.Url, node, &SetUrl);
        WithUtf8(p.Language, node, &SetLanguage);
        WithUtf8(p.AuthorId, node, &SetAuthorId);

        if (!double.IsNaN(p.Number))
            SetNumericValue(node, p.Number);
        if (!double.IsNaN(p.Minimum))
            SetMinNumericValue(node, p.Minimum);
        if (!double.IsNaN(p.Maximum))
            SetMaxNumericValue(node, p.Maximum);
        if (!double.IsNaN(p.Step))
            SetNumericValueStep(node, p.Step);
        if (!double.IsNaN(p.Jump))
            SetNumericValueJump(node, p.Jump);

        if (p.Toggled != SemanticProperties.Unset)
            SetToggled(node, p.Toggled switch { SemanticProperties.True => 1, SemanticProperties.Mixed => 2, _ => 0 }); // ACCESSKIT_TOGGLED_*
        if (p.Selected != SemanticProperties.Unset)
            SetSelected(node, p.Selected == SemanticProperties.True ? (byte)1 : (byte)0);
        if (p.Expanded != SemanticProperties.Unset)
            SetExpanded(node, p.Expanded == SemanticProperties.True ? (byte)1 : (byte)0);

        SemanticFlags flags = p.Flags;
        if ((flags & SemanticFlags.Disabled) != 0)
            SetDisabled(node);
        if ((flags & SemanticFlags.ReadOnly) != 0)
            SetReadOnly(node);
        if ((flags & SemanticFlags.Required) != 0)
            SetRequired(node);
        if ((flags & SemanticFlags.Modal) != 0)
            SetModal(node);
        if ((flags & SemanticFlags.Busy) != 0)
            SetBusy(node);
        if ((flags & SemanticFlags.Hidden) != 0)
            SetHidden(node);
        if ((flags & SemanticFlags.Multiselectable) != 0)
            SetMultiselectable(node);
        if ((flags & SemanticFlags.Visited) != 0)
            SetVisited(node);
        if ((flags & SemanticFlags.ClipsChildren) != 0)
            SetClipsChildren(node);
        if ((flags & SemanticFlags.Invalid) != 0)
            SetInvalid(node, 0); // ACCESSKIT_INVALID_TRUE
        if (p.Live != LiveRegion.Off)
        {
            SetLive(node, (byte)p.Live); // ACCESSKIT_LIVE_OFF, _POLITE, _ASSERTIVE: the same order.
            if ((flags & SemanticFlags.LiveAtomic) != 0)
                SetLiveAtomic(node);
        }

        if (p.Orientation != 0)
            SetOrientation(node, (byte)(p.Orientation - 1)); // ACCESSKIT_ORIENTATION_HORIZONTAL, _VERTICAL.
        if (p.TextDirection != 0)
            SetTextDirection(node, (byte)(p.TextDirection - 1)); // ACCESSKIT_TEXT_DIRECTION_LEFT_TO_RIGHT, _RIGHT_TO_LEFT.
        if (p.HasPopup != 0)
            SetHasPopup(node, (byte)(p.HasPopup - 1)); // ACCESSKIT_HAS_POPUP_MENU ... _DIALOG: PopupKind's order.

        // AccessKit counts levels and positions from zero (ARIA, and Fuju's model, from one), and keeps the size of
        // a set on its container rather than on each item.
        if (p.Level > 0)
            SetLevel(node, (nuint)(p.Level - 1));
        if (p.PositionInSet > 0)
            SetPositionInSet(node, (nuint)(p.PositionInSet - 1));
        // On the nearest container AccessKit keeps (it filters generic containers out, and looks for the size upwards).
        if (p.Role is not (SemanticRole.GenericContainer or SemanticRole.None) && SetSize(record) is > 0 and int setSize)
            SetSizeOfSet(node, (nuint)setSize);
        if (p.RowIndex >= 0)
            SetRowIndex(node, (nuint)p.RowIndex);
        if (p.ColumnIndex >= 0)
            SetColumnIndex(node, (nuint)p.ColumnIndex);
        if (p.RowCount >= 0)
            SetRowCount(node, (nuint)p.RowCount);
        if (p.ColumnCount >= 0)
            SetColumnCount(node, (nuint)p.ColumnCount);
        if (p.RowSpan > 0)
            SetRowSpan(node, (nuint)p.RowSpan);
        if (p.ColumnSpan > 0)
            SetColumnSpan(node, (nuint)p.ColumnSpan);

        if (!double.IsNaN(p.ScrollX))
        {
            SetScrollX(node, p.ScrollX);
            SetScrollXMin(node, 0);
            SetScrollXMax(node, p.ScrollXMax);
        }

        if (!double.IsNaN(p.ScrollY))
        {
            SetScrollY(node, p.ScrollY);
            SetScrollYMin(node, 0);
            SetScrollYMax(node, p.ScrollYMax);
        }

        SemanticActions actions = p.Actions;
        if (!describesFocusAction)
            actions &= ~SemanticActions.Focus;
        for (int bit = 0; actions != 0; bit++, actions = (SemanticActions)((uint)actions >> 1))
        {
            if (((uint)actions & 1) != 0)
                AddAction(node, Action((SemanticAction)bit));
        }

        foreach (SemanticCustomAction custom in p.CustomActions)
        {
            nint action = CustomActionNew(custom.Id);
            WithUtf8(custom.Name, action, &CustomActionSetDescription);
            PushCustomAction(node, action);
        }

        if (p.Current != 0)
            SetAriaCurrent(node, p.Current); // ACCESSKIT_ARIA_CURRENT_TRUE (1) ... _TIME: SemanticCurrent's order, after FALSE.
        if (p.SortDirection != 0)
            SetSortDirection(node, (byte)(p.SortDirection - 1)); // ACCESSKIT_SORT_DIRECTION_*: SortDirection's order.

        foreach (SemanticRelationTarget relation in p.Relations)
        {
            // Only a target that is an element, or holds one, and has been sent: AccessKit aborts on a relation to an unknown node.
            if (SemanticTree.RelationElement(relation.Target) is not { Sent: true, Dropped: false } element)
                continue;
            delegate*<nint, ulong, void> write = relation.Relation switch
            {
                SemanticRelation.LabelledBy => &PushLabelledBy,
                SemanticRelation.DescribedBy => &PushDescribedBy,
                SemanticRelation.Controls => &PushControlled,
                SemanticRelation.Details => &PushDetail,
                SemanticRelation.ErrorMessage => &SetErrorMessage,
                SemanticRelation.FlowsTo => &PushFlowTo,
                _ => &SetActiveDescendant,
            };
            write(node, element.Id);
        }

        WriteChildren(record, node);
        WriteGeometry(record, node, coordinateScale);
        if (record.Run is { } run)
        {
            WriteRun(run, node);
            if (record.PreviousOnLine is { Dropped: false } previous)
                SetPreviousOnLine(node, previous.Id);
            if (record.NextOnLine is { Dropped: false } next)
                SetNextOnLine(node, next.Id);
        }
        if (p.SelectionFocus >= 0 && SelectionOf(record, p.SelectionAnchor, p.SelectionFocus) is { } selection)
            SetTextSelection(node, selection);
        return node;
    }

    /// <summary>The size of the set of an element's items, looking through generic containers (a table's or tree's body).</summary>
    private static int SetSize(SemanticRecord record)
    {
        for (int i = 0; i < record.ChildCount; i++)
        {
            SemanticRecord child = record.Children[i];
            if (child.Properties.SizeOfSet > 0)
                return child.Properties.SizeOfSet;
            if (child.Properties.Role == SemanticRole.GenericContainer && SetSize(child) is > 0 and int inner)
                return inner;
        }

        return 0;
    }

    private static void WriteChildren(SemanticRecord record, nint node)
    {
        int count = record.ChildCount;
        if (count == 0)
            return;
        ulong[] ids = t_ids is { } buffer && buffer.Length >= count ? buffer : t_ids = new ulong[Math.Max(count, 64)];
        for (int i = 0; i < count; i++)
            ids[i] = record.Children[i].Id;
        fixed (ulong* values = ids)
            SetChildren(node, (nuint)count, values);
    }

    private static void WriteGeometry(SemanticRecord record, nint node, float coordinateScale)
    {
        if (record.Kind == SemanticRecordKind.Window)
        {
            if (coordinateScale != 1)
                SetTransform(node, new AkAffine { A = coordinateScale, D = coordinateScale });
        }
        else if (!record.Transform.IsIdentity)
        {
            // AccessKit's affine maps x' = a·x + c·y + e, y' = b·x + d·y + f.
            AffineTransform t = record.Transform;
            SetTransform(node, new AkAffine { A = t.M11, B = t.M12, C = t.M21, D = t.M22, E = t.OffsetX, F = t.OffsetY });
        }

        if (record.Kind != SemanticRecordKind.Announcement)
            SetBounds(node, new AkRect { X1 = record.Width, Y1 = record.Height });
    }

    /// <summary>The system whose adapter AccessKit runs: what the writer says in words depends on what it reads.</summary>
    internal enum Platform : byte { Windows, Other }

    /// <summary>The system written for: the one running, or another a test writes for.</summary>
    internal static Platform Target { get; set; } = OperatingSystem.IsWindows() ? Platform.Windows : Platform.Other;

    /// <summary>
    /// The description sent to AccessKit. Every part of the model is also sent in its own property; what no adapter
    /// reads in a property of its own, and only that, is added in words in the user's language
    /// (<see cref="ControlStrings"/>), so that a screen reader that reads the description says it and none says it twice:
    /// <list type="bullet">
    /// <item>an invalid element's error message, or "Invalid entry" when it names none (no adapter reads
    /// <c>invalid</c> or <c>error_message</c>);</item>
    /// <item>the state description (no adapter reads <c>state_description</c>), except beside a toggled state, which
    /// says itself, as on the web page's mirror;</item>
    /// <item>the description, or the text of what describes it, dropped when it repeats the name;</item>
    /// <item>except on Windows, which reads them as ARIA properties: what is current ("Current page") and how a header
    /// sorts ("Sorted ascending").</item>
    /// </list>
    /// Only the description is added to, never the name or the value, which other tools (voice control, switch access)
    /// match against. Android's adapter reads no description at all: there none of it is heard.
    /// </summary>
    private static string? Description(SemanticProperties p)
    {
        ControlStrings strings = p.Strings ?? ControlStrings.English;
        string? described = SemanticTree.ExposedDescription(p.Description ?? SemanticTree.RelationText(p, SemanticRelation.DescribedBy),
            p.Name ?? SemanticTree.RelationText(p, SemanticRelation.LabelledBy));
        string? error = (p.Flags & SemanticFlags.Invalid) == 0 ? null : SemanticTree.RelationText(p, SemanticRelation.ErrorMessage) ?? strings.InvalidEntry;
        if (string.Equals(error, described, StringComparison.Ordinal))
            error = null; // An error message that also describes the element is said once.
        string? state = p.Toggled == SemanticProperties.Unset ? p.StateDescription : null;
        string? description = Join(error, Join(state, described));
        if (Target != Platform.Windows)
        {
            if (p.Current != 0)
                description = Join(description, CurrentText(strings, (SemanticCurrent)(p.Current - 1)));
            if (p.SortDirection is 1 or 2 && p.Role is SemanticRole.ColumnHeader or SemanticRole.RowHeader)
                description = Join(description, p.SortDirection == 1 ? strings.SortedAscending : strings.SortedDescending);
        }
        return description;
    }

    private static string? Join(string? first, string? second) =>
        string.IsNullOrEmpty(first) ? (string.IsNullOrEmpty(second) ? null : second)
        : string.IsNullOrEmpty(second) ? first
        : string.Concat(first, ", ", second);

    private static string CurrentText(ControlStrings strings, SemanticCurrent current) => current switch
    {
        SemanticCurrent.Page => strings.CurrentPage,
        SemanticCurrent.Step => strings.CurrentStep,
        SemanticCurrent.Location => strings.CurrentLocation,
        SemanticCurrent.Date => strings.CurrentDate,
        SemanticCurrent.Time => strings.CurrentTime,
        _ => strings.CurrentItem,
    };

    /// <summary>A text run's text and the geometry of its characters; AccessKit counts each character's length in UTF-8 bytes.</summary>
    private static void WriteRun(TextRunData run, nint node)
    {
        WithUtf8(run.Text, node, &SetValue);
        int count = run.CharacterCount;
        byte[] lengths = Utf8Buffer(count);
        int offset = 0;
        for (int i = 0; i < count; i++)
        {
            int length = (run.TextLengths ?? run.Lengths)[i];
            lengths[i] = (byte)Math.Min(255, Encoding.UTF8.GetByteCount(run.Text.AsSpan(offset, length)));
            offset += length;
        }

        fixed (byte* values = lengths)
            SetCharacterLengths(node, (nuint)count, values);
        fixed (float* positions = run.Positions)
            SetCharacterPositions(node, (nuint)count, positions);
        fixed (float* widths = run.Widths)
            SetCharacterWidths(node, (nuint)count, widths);
        fixed (byte* starts = run.WordStarts)
            SetWordStarts(node, (nuint)run.WordCount, starts);
        SetTextDirection(node, run.RightToLeft ? (byte)1 : (byte)0);

        // The four annotations AccessKit has a flag for; it has none for a diagnostic, nor for an annotation's note.
        foreach (TextAnnotation annotation in run.Annotations)
        {
            switch (annotation.Kind)
            {
                case TextAnnotationKind.SpellingError:
                    SetIsSpellingError(node);
                    break;
                case TextAnnotationKind.GrammarError:
                    SetIsGrammarError(node);
                    break;
                case TextAnnotationKind.SearchMatch:
                    SetIsSearchMatch(node);
                    break;
                case TextAnnotationKind.Suggestion:
                    SetIsSuggestion(node);
                    break;
            }
        }
    }

    /// <summary>A selection given in UTF-16 offsets of an element's text, as positions in its text runs.</summary>
    private static TextSelection? SelectionOf(SemanticRecord record, int anchor, int focus)
    {
        if (!TryPosition(record, anchor, out TextPosition a) || !TryPosition(record, focus, out TextPosition f))
            return null;
        return new TextSelection { Anchor = a, Focus = f };

        static bool TryPosition(SemanticRecord record, int offset, out TextPosition position)
        {
            position = default;
            SemanticRecord? last = null;
            for (int i = 0; i < record.ChildCount; i++)
            {
                SemanticRecord child = record.Children[i];
                if (child.Run is not { } run)
                    continue;
                last = child;
                int start = run.Start;
                int index = 0;
                int at = start;
                for (; index < run.CharacterCount && at < offset; index++)
                    at += run.Lengths[index];
                while (index < run.CharacterCount && run.Lengths[index] == 0)
                    index++; // After an object: past the whole of its alternative text.
                int end = start;
                for (int k = 0; k < run.CharacterCount; k++)
                    end += run.Lengths[k];
                // An offset inside the line, or at its end when no line follows it.
                if (offset >= start && (offset < end || i == record.ChildCount - 1 || record.Children[i + 1].Run is null))
                {
                    position = new TextPosition { Node = child.Id, CharacterIndex = (nuint)index };
                    return true;
                }
            }

            if (last is null)
                return false;
            position = new TextPosition { Node = last.Id, CharacterIndex = (nuint)last.Run!.CharacterCount };
            return true;
        }
    }

    private static void WithUtf8(string? text, nint target, delegate*<nint, byte*, nuint, void> set)
    {
        if (text is null)
            return;
        byte[] buffer = Utf8Buffer(Encoding.UTF8.GetMaxByteCount(text.Length));
        int length = Encoding.UTF8.GetBytes(text, buffer);
        fixed (byte* bytes = buffer)
            set(target, bytes, (nuint)length);
    }

    private static byte[] Utf8Buffer(int length)
    {
        if (t_utf8 is { } buffer && buffer.Length >= length)
            return buffer;
        return t_utf8 = new byte[Math.Max(length, 256)];
    }

    // ---- Numbering ----

    /// <summary>AccessKit's role for a semantic role (<c>ACCESSKIT_ROLE_*</c>).</summary>
    internal static byte Role(SemanticRole role) => role switch
    {
        SemanticRole.None or SemanticRole.GenericContainer => 14,
        SemanticRole.Window => 133,
        SemanticRole.Group => 78,
        SemanticRole.Label => 3,
        SemanticRole.Heading => 80,
        SemanticRole.Paragraph => 13,
        SemanticRole.Image => 4,
        SemanticRole.Button => 18,
        SemanticRole.DefaultButton => 19,
        SemanticRole.Link => 5,
        SemanticRole.CheckBox => 15,
        SemanticRole.Switch => 29,
        SemanticRole.RadioButton => 16,
        SemanticRole.RadioGroup => 102,
        SemanticRole.Slider => 113,
        SemanticRole.SpinButton => 114,
        SemanticRole.ProgressIndicator => 101,
        SemanticRole.Meter => 97,
        SemanticRole.TextInput => 17,
        SemanticRole.MultilineTextInput => 31,
        SemanticRole.PasswordInput => 40,
        SemanticRole.SearchInput => 32,
        SemanticRole.NumberInput => 39,
        SemanticRole.ComboBox => 56,
        SemanticRole.EditableComboBox => 57,
        SemanticRole.List => 24,
        SemanticRole.ListItem => 7,
        SemanticRole.ListBox => 87,
        SemanticRole.ListBoxOption => 10,
        SemanticRole.Table => 25,
        SemanticRole.Grid => 76,
        SemanticRole.Row => 6,
        SemanticRole.Cell => 2,
        SemanticRole.GridCell => 77,
        SemanticRole.ColumnHeader => 22,
        SemanticRole.RowHeader => 21,
        SemanticRole.Tree => 129,
        SemanticRole.TreeItem => 9,
        SemanticRole.TreeGrid => 130,
        SemanticRole.TabList => 121,
        SemanticRole.Tab => 120,
        SemanticRole.TabPanel => 122,
        SemanticRole.Menu => 30,
        SemanticRole.MenuBar => 93,
        SemanticRole.MenuItem => 11,
        SemanticRole.MenuItemCheckBox => 94,
        SemanticRole.MenuItemRadio => 95,
        SemanticRole.Toolbar => 127,
        SemanticRole.Tooltip => 128,
        SemanticRole.Dialog => 66,
        SemanticRole.AlertDialog => 45,
        SemanticRole.Alert => 44,
        SemanticRole.Status => 116,
        SemanticRole.ScrollView => 108,
        SemanticRole.ScrollBar => 107,
        SemanticRole.Splitter => 115,
        SemanticRole.Pane => 20,
        SemanticRole.Document => 68,
        SemanticRole.Form => 75,
        SemanticRole.Navigation => 98,
        SemanticRole.Region => 103,
        SemanticRole.Main => 89,
        SemanticRole.Canvas => 51,
        SemanticRole.DisclosureTriangle => 67,
        SemanticRole.TextRun => 1,
        SemanticRole.Banner => 49,
        SemanticRole.ContentInfo => 62,
        SemanticRole.Complementary => 58,
        SemanticRole.Search => 109,
        SemanticRole.Article => 47,
        SemanticRole.Feed => 71,
        SemanticRole.Figure => 73,
        SemanticRole.Caption => 52,
        SemanticRole.Blockquote => 50,
        SemanticRole.Code => 54,
        SemanticRole.Emphasis => 70,
        SemanticRole.Strong => 117,
        SemanticRole.Mark => 90,
        SemanticRole.Deletion => 60,
        SemanticRole.Insertion => 61,
        SemanticRole.Suggestion => 118,
        SemanticRole.Comment => 59,
        SemanticRole.Note => 99,
        SemanticRole.Term => 123,
        SemanticRole.Definition => 63,
        SemanticRole.Time => 124,
        SemanticRole.Math => 92,
        SemanticRole.RowGroup => 23,
        SemanticRole.Log => 88,
        SemanticRole.Timer => 125,
        SemanticRole.Marquee => 91,
        SemanticRole.GraphicsDocument => 136,
        SemanticRole.GraphicsObject => 137,
        SemanticRole.GraphicsSymbol => 138,
        SemanticRole.Application => 46,
        SemanticRole.Terminal => 181,
        SemanticRole.TitleBar => 126,
        SemanticRole.Video => 131,
        SemanticRole.Audio => 48,
        _ => 0,
    };

    /// <summary>AccessKit's action for a semantic action (<c>ACCESSKIT_ACTION_*</c>): the same order, except that AccessKit has one more (setting the sequential focus starting point) before setting the value.</summary>
    internal static byte Action(SemanticAction action) => action switch
    {
        SemanticAction.SetValue => 20,
        SemanticAction.ShowContextMenu => 21,
        _ => (byte)action,
    };

    /// <summary>The semantic action of an AccessKit action, or false for one Fuju does not handle.</summary>
    internal static bool TryAction(byte action, out SemanticAction result)
    {
        result = action switch
        {
            20 => SemanticAction.SetValue,
            21 => SemanticAction.ShowContextMenu,
            _ => (SemanticAction)action,
        };
        return action <= 21 && action != 19;
    }

    // ---- Requests ----

    /// <summary>Reads an AccessKit action request into a semantic one, and frees it.</summary>
    public static bool TryReadRequest(nint pointer, out ulong id, out SemanticActionRequest request)
    {
        request = default;
        id = 0;
        if (pointer == 0)
            return false;
        try
        {
            return Decode((ActionRequest*)pointer, out id, out request);
        }
        finally
        {
            ActionRequestFree(pointer);
        }
    }

    /// <summary>Reads an AccessKit action request without freeing it.</summary>
    internal static bool Decode(ActionRequest* raw, out ulong id, out SemanticActionRequest request)
    {
        request = default;
        {
            id = raw->TargetNode;
            if (!TryAction(raw->Action, out SemanticAction action))
                return false;
            var result = new SemanticActionRequest(action) { Number = double.NaN };
            if (raw->Data.HasValue != 0)
            {
                ref ActionData data = ref raw->Data.Value;
                switch (data.Tag)
                {
                    case DataCustomAction:
                        result = result with { CustomAction = data.CustomAction };
                        break;
                    case DataValue:
                        result = result with { Text = data.Value is null ? "" : Marshalled(data.Value) };
                        break;
                    case DataNumericValue:
                        result = result with { Number = data.NumericValue };
                        break;
                    case DataScrollToPoint or DataSetScrollOffset:
                        result = result with { Point = new Point((float)data.Point.X, (float)data.Point.Y) };
                        break;
                    case DataSetTextSelection:
                        // Positions in text runs; the tree turns them into offsets of the element's text on the UI thread.
                        result = result with
                        {
                            AnchorRun = data.Selection.Anchor.Node,
                            SelectionAnchor = (int)Math.Min(int.MaxValue, (ulong)data.Selection.Anchor.CharacterIndex),
                            FocusRun = data.Selection.Focus.Node,
                            SelectionFocus = (int)Math.Min(int.MaxValue, (ulong)data.Selection.Focus.CharacterIndex),
                        };
                        break;
                }
            }

            request = result;
            return true;
        }

        static string Marshalled(byte* value) => System.Runtime.InteropServices.Marshal.PtrToStringUTF8((nint)value) ?? "";
    }
}
