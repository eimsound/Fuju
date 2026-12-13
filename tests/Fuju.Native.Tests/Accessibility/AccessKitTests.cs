using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Fuju.Accessibility;
using Fuju.Accessibility.AccessKit;
using Fuju.Tests.Fakes;
using static Fuju.UI;
using IOPath = System.IO.Path;

namespace Fuju.Tests.Accessibility;

/// <summary>
/// The semantic tree written as AccessKit tree updates by the native library itself, and the hand-written AccessKit
/// structs and numbering checked against <c>accesskit.h</c> by a C probe compiled with the system's compiler.
/// </summary>
[TestClass]
public sealed unsafe class AccessKitTests
{
    private static string Debug(nint update)
    {
        byte* text = AccessKitNative.TreeUpdateDebug(update);
        try
        {
            return Marshal.PtrToStringUTF8((nint)text) ?? "";
        }
        finally
        {
            AccessKitNative.StringFree(text);
        }
    }

    private static SemanticTree Open(Func<Node> content, out Harness harness)
    {
        harness = Harness.Open(content, 400, 300);
        SemanticTree tree = harness.Host.Semantics!;
        tree.Activate();
        harness.Settle();
        return tree;
    }

    [TestMethod]
    public void TheFullTreeBecomesAnAccessKitUpdateWithRolesNamesAndGeometry()
    {
        var count = new Signal<int>(0);
        SemanticTree tree = Open(() => Column(Text(() => "Clicked " + count.Value.ToString(CultureInfo.InvariantCulture)), Button("+", () => count.Value++)).Padding(16), out Harness h);
        using (h)
        {
            nint update = AccessKitWriter.Write(tree, full: true);
            string text = Debug(update);
            AccessKitNative.TreeUpdateFree(update);
            StringAssert.Contains(text, "Window");
            StringAssert.Contains(text, "\"Test\"");
            StringAssert.Contains(text, "Label");
            StringAssert.Contains(text, "\"Clicked 0\"");
            StringAssert.Contains(text, "Button");
            StringAssert.Contains(text, "\"+\"");
            StringAssert.Contains(text, "Click");
            StringAssert.Contains(text, "toolkit_name: Some(\"Fuju\")");

            // Delivered as the adapters deliver: AccessKit's update factory, called when the core reports the change.
            string? delivered = null;
            h.Window.Accessibility!.Delivery = t =>
            {
                nint changes = AccessKitWriter.Write((SemanticTree)t, full: false);
                delivered = Debug(changes);
                AccessKitNative.TreeUpdateFree(changes);
            };
            count.Value = 5;
            h.Settle();
            text = delivered ?? "";
            StringAssert.Contains(text, "\"Clicked 5\"");
            Assert.IsFalse(text.Contains("\"+\"", StringComparison.Ordinal), "Only the changed label is in the update: " + text);
        }
    }

    [TestMethod]
    public void ATurnedElementCarriesItsWholeTransform()
    {
        SemanticTree tree = Open(() => Column(Button("Turned", () => { }).Rotate(90)).Padding(16), out Harness h);
        using (h)
        {
            nint update = AccessKitWriter.Write(tree, full: true);
            string text = Debug(update);
            AccessKitNative.TreeUpdateFree(update);
            StringAssert.Contains(text, "Affine([0.0, 1.0, -1.0, 0.0,", "a quarter turn, as AccessKit's a, b, c, d: " + text);
        }
    }

    [TestMethod]
    public void WithoutTheFocusActionNoElementCarriesItAndEveryOtherActionStays()
    {
        SemanticTree tree = Open(() => ScrollView(Column(Button("+", () => { }), Button("-", () => { }))).Height(100), out Harness h);
        using (h)
        {
            nint update = AccessKitWriter.Write(tree, full: true);
            string text = Debug(update);
            AccessKitNative.TreeUpdateFree(update);
            StringAssert.Contains(text, "Focus", "a focusable button carries the focus action by default: " + text);

            tree.DescribesFocusAction = false; // As the iOS platform sets it.
            update = AccessKitWriter.Write(tree, full: true);
            text = Debug(update);
            AccessKitNative.TreeUpdateFree(update);
            Assert.IsFalse(text.Replace("focus: ", "", StringComparison.Ordinal).Contains("Focus", StringComparison.Ordinal), text);
            StringAssert.Contains(text, "Click");
            StringAssert.Contains(text, "ScrollDown");
        }
    }

    [TestMethod]
    public void AnActionRequestIsReadAndCarriedOutOnTheUIThread()
    {
        var count = new Signal<int>(0);
        SemanticTree tree = Open(() => Column(Button("+", () => count.Value++)), out Harness h);
        using (h)
        {
            ulong id = 0;
            for (int i = 0; i < tree.Root!.ChildCount; i++)
                id = tree.Root.Children[i].Id;
            nint request = Marshal.AllocHGlobal(sizeof(AccessKitNative.ActionRequest));
            // Requests from the library are freed with its allocator; this one is the test's own, read without freeing it.
            var raw = new AccessKitNative.ActionRequest { Action = 0, TargetNode = id };
            *(AccessKitNative.ActionRequest*)request = raw;
            Assert.IsTrue(AccessKitWriter.Decode((AccessKitNative.ActionRequest*)request, out ulong target, out SemanticActionRequest action));
            Marshal.FreeHGlobal(request);
            Assert.AreEqual(id, target);
            Assert.AreEqual(SemanticAction.Click, action.Action);
            Assert.IsTrue(tree.Perform(target, action));
            Assert.AreEqual(1, count.Value);
        }
    }

    /// <summary>Two points drawn by one node, each an element with a custom action.</summary>
    private sealed class TwoPoints : SemanticItems
    {
        protected internal override void GetChildren(ulong parent, List<ulong> keys)
        {
            if (parent == 0)
            {
                keys.Add(1);
                keys.Add(2);
            }
        }

        protected internal override void Describe(ulong key, SemanticsBuilder semantics) =>
            semantics.Role(SemanticRole.GraphicsSymbol).Name("Point " + key.ToString(CultureInfo.InvariantCulture)).CustomAction(7, "Inspect");

        protected internal override Rect GetBounds(ulong key) => new((int)key * 10, 0, 8, 8);
    }

    [TestMethod]
    public void RelationsCustomActionsTheCurrentItemSortingAndItemsAreWritten()
    {
        Node? label = null, error = null, next = null;
        // A node that exists before it has an element: shown later.
        Node panel = Text("Panel").Role(SemanticRole.Region).AccessibleName("Panel");
        var showPanel = new Signal<bool>(false);
        var errorText = new Signal<string>("Too large");
        SemanticTree tree = Open(() => Column(
            label = Text("Amount"),
            error = Text(() => errorText.Value),
            Row().Width(20).Height(20).Focusable().Semantics(s => s.Role(SemanticRole.TextInput).Invalid().LabelledBy(label).ErrorMessage(error)
                .Controls(panel).FlowsTo(next).Current(SemanticCurrent.Step)),
            Text("Name").Semantics(s => s.Role(SemanticRole.ColumnHeader).Sort(SortDirection.Descending)),
            Text("Row").AccessibleAction("Archive", () => { }),
            Row().Width(30).Height(10).Role(SemanticRole.Figure).AccessibleName("Chart").SemanticItems(new TwoPoints()),
            Show(() => showPanel.Value, () => panel),
            next = Button("Next", () => { })), out Harness h);
        AccessKitWriter.Platform target = AccessKitWriter.Target;
        AccessKitWriter.Target = AccessKitWriter.Platform.Linux;
        using (h)
        try
        {
            nint update = AccessKitWriter.Write(tree, full: true);
            string text = Debug(update);
            AccessKitNative.TreeUpdateFree(update);
            ulong labelId = SemanticTree.Find(label!)!.Id, errorId = SemanticTree.Find(error!)!.Id, nextId = SemanticTree.Find(next!)!.Id;
            StringAssert.Contains(text, "labelled_by: [#" + labelId.ToString(CultureInfo.InvariantCulture) + "]");
            StringAssert.Contains(text, "error_message: #" + errorId.ToString(CultureInfo.InvariantCulture));
            StringAssert.Contains(text, "flow_to: [#" + nextId.ToString(CultureInfo.InvariantCulture) + "]");
            StringAssert.Contains(text, "aria_current: Step");
            StringAssert.Contains(text, "sort_direction: Descending");
            // What the adapter reads in no property of its own is in the description: the error message of an invalid
            // field, what is current and how a header sorts.
            StringAssert.Contains(text, "description: \"Too large, Current step\"");
            StringAssert.Contains(text, "description: \"Sorted descending\"");
            StringAssert.Contains(text, "description: \"Archive\"");
            StringAssert.Contains(text, "GraphicsSymbol");
            StringAssert.Contains(text, "\"Point 2\"");
            StringAssert.Contains(text, "description: \"Inspect\"");
            StringAssert.Contains(text, "Figure");
            Assert.IsFalse(text.Contains("controls:", StringComparison.Ordinal), "no relation to a node that has no element");

            // The panel gets an element: the field is sent again, now with the relation to it.
            string? delivered = null;
            h.Window.Accessibility!.Delivery = t =>
            {
                nint changes = AccessKitWriter.Write((SemanticTree)t, full: false);
                delivered = Debug(changes);
                AccessKitNative.TreeUpdateFree(changes);
            };
            showPanel.Value = true;
            h.Settle();
            StringAssert.Contains(delivered ?? "", "controls: [#" + SemanticTree.Find(panel)!.Id.ToString(CultureInfo.InvariantCulture) + "]");

            // The error message says something else: the field is sent again with it.
            errorText.Value = "Must be under 100";
            h.Settle();
            StringAssert.Contains(delivered ?? "", "description: \"Must be under 100, Current step\"");
        }
        finally
        {
            AccessKitWriter.Target = target;
        }
    }

    [TestMethod]
    public void WhatASystemReadsInNoPropertyOfItsOwnIsFoldedIntoTheTextItReadsAndNothingTwice()
    {
        Node? label = null, error = null;
        var labelText = new Signal<string>("Amount");
        SemanticTree tree = Open(() => Column(
            label = Text(() => labelText.Value),
            error = Text("Too large"),
            Row().Width(20).Height(20).Focusable().Semantics(s => s.Role(SemanticRole.TextInput).Invalid().LabelledBy(label).ErrorMessage(error)
                .StateDescription("Draft").Current(SemanticCurrent.Step)),
            Row().Width(20).Height(20).Focusable().Semantics(s => s.Role(SemanticRole.TextInput).Name("Code").Invalid()),
            Text("Name").Semantics(s => s.Role(SemanticRole.ColumnHeader).Sort(SortDirection.Descending)),
            Row().Width(20).Height(20).Semantics(s => s.Role(SemanticRole.Group).Name("Colors").Description("Pick one").RoleDescription("palette")),
            Row().Width(20).Height(20).Focusable().Semantics(s => s.Role(SemanticRole.Switch).Name("Wi-Fi").RoleDescription("toggle switch").Toggled(true).StateDescription("Enabled")),
            Row().Width(20).Height(20).Semantics(s => s.Role(SemanticRole.Meter).Name("Signal").Range(3, 0, 5).StateDescription("Strong")),
            Text("Settings").AccessibleCurrent(SemanticCurrent.Page),
            Row().Width(20).Height(20).Focusable().Semantics(s => s.Role(SemanticRole.TextInput).Name("Port").Invalid().DescribedBy(error).ErrorMessage(error))), out Harness h);
        AccessKitWriter.Platform target = AccessKitWriter.Target;
        using (h)
        try
        {
            string Written(AccessKitWriter.Platform platform)
            {
                AccessKitWriter.Target = platform;
                nint update = AccessKitWriter.Write(tree, full: true);
                try
                {
                    return Debug(update);
                }
                finally
                {
                    AccessKitNative.TreeUpdateFree(update);
                }
            }

            // Windows reads the current item and the sort as ARIA properties: they are not said again.
            string windows = Written(AccessKitWriter.Platform.Windows);
            StringAssert.Contains(windows, "description: \"Too large, Draft\"");
            StringAssert.Contains(windows, "description: \"Invalid entry\"");
            Assert.IsFalse(windows.Contains("Current step", StringComparison.Ordinal), windows);
            Assert.IsFalse(windows.Contains("Sorted", StringComparison.Ordinal), windows);
            StringAssert.Contains(windows, "label: \"Colors\"");
            StringAssert.Contains(windows, "description: \"Pick one\"");
            // As on the web page: a toggled element's state says itself, and a range's state description is its value's text.
            Assert.IsFalse(windows.Contains(" description: \"Enabled\"", StringComparison.Ordinal), windows);
            StringAssert.Contains(windows, "value: \"Strong\"");
            // An error message that also describes the field is said once.
            StringAssert.Contains(windows, "label: \"Port\", description: \"Too large\", invalid");
            Assert.IsFalse(windows.Contains("Too large, Too large", StringComparison.Ordinal), windows);

            foreach (AccessKitWriter.Platform desktop in new[] { AccessKitWriter.Platform.MacOS, AccessKitWriter.Platform.Linux })
            {
                string text = Written(desktop);
                StringAssert.Contains(text, "description: \"Too large, Draft, Current step\"");
                StringAssert.Contains(text, "description: \"Sorted descending\"");
                StringAssert.Contains(text, "label: \"Colors\"");
                Assert.IsFalse(text.Contains("label: \"Colors, palette\"", StringComparison.Ordinal), text);
                StringAssert.Contains(text, "description: \"Current page\", value: \"Settings\"");
            }
            // AT-SPI reads a range's value as a number only: its state description stays in the description.
            string linux = Written(AccessKitWriter.Platform.Linux);
            StringAssert.Contains(linux, "description: \"Strong\"");
            Assert.IsFalse(linux.Contains("value: \"Strong\"", StringComparison.Ordinal), linux);
            StringAssert.Contains(Written(AccessKitWriter.Platform.MacOS), "value: \"Strong\"");

            // iOS reads no role description: a plain view's follows its name; a switch's is not, iOS names the role.
            string ios = Written(AccessKitWriter.Platform.IOS);
            StringAssert.Contains(ios, "label: \"Colors, palette\"");
            StringAssert.Contains(ios, "description: \"Pick one\"");
            StringAssert.Contains(ios, "label: \"Wi-Fi\"");
            StringAssert.Contains(ios, "description: \"Too large, Draft, Current step\"");

            // Android reads only the label: the role description and the description follow the name there.
            string android = Written(AccessKitWriter.Platform.Android);
            StringAssert.Contains(android, "label: \"Amount, Too large, Draft, Current step\"");
            StringAssert.Contains(android, "label: \"Code, Invalid entry\"");
            StringAssert.Contains(android, "label: \"Name, Sorted descending\"");
            StringAssert.Contains(android, "label: \"Colors, palette, Pick one\"");
            StringAssert.Contains(android, "label: \"Wi-Fi\"");
            // Android says a label's value in place of its name: what follows the name follows the value there.
            StringAssert.Contains(android, "value: \"Settings, Current page\"");
            StringAssert.Contains(android, "value: \"Strong\"");
            // The structured properties are still sent, for adapters that come to read them.
            StringAssert.Contains(android, "aria_current: Step");
            StringAssert.Contains(android, "sort_direction: Descending");
            StringAssert.Contains(android, "state_description: \"Draft\"");

            // The label's text is in the field's name there: the field is sent again when it changes.
            string? delivered = null;
            h.Window.Accessibility!.Delivery = t =>
            {
                nint changes = AccessKitWriter.Write((SemanticTree)t, full: false);
                delivered = Debug(changes);
                AccessKitNative.TreeUpdateFree(changes);
            };
            labelText.Value = "Total";
            h.Settle();
            StringAssert.Contains(delivered ?? "", "label: \"Total, Too large, Draft, Current step\"");
        }
        finally
        {
            AccessKitWriter.Target = target;
        }
    }

    /// <summary>A thousand lines, ten in view from line 500, 7 px characters.</summary>
    private sealed class FarView : SemanticText
    {
        private readonly Typography.TextSource _source = new ManyLines();

        public override Typography.TextSource Source => _source;

        protected internal override (int First, int Last) ExposedParagraphs => (500, 510);

        protected internal override Rect LineBounds(int paragraph, int line) => new(0, (paragraph - 500) * 10, 70, 10);

        protected internal override (float Left, float Width) CharacterBounds(int paragraph, int line, int start, int end) =>
            ((start - _source.ParagraphStart(paragraph)) * 7, (end - start) * 7);

        private sealed class ManyLines : Typography.TextSource
        {
            public override int ParagraphCount => 1000;

            public override int ParagraphStart(int paragraph) => paragraph * 10;

            public override ReadOnlySpan<char> ParagraphText(int paragraph) => "123456789";

            public override int SeparatorLength(int paragraph) => paragraph < 999 ? 1 : 0;
        }
    }

    [TestMethod]
    public void AnEditorsSelectionFarOutOfViewIsWrittenInTheLinesOfItsEnds()
    {
        // The anchor on line 3 and the caret on line 900, both out of view: their lines are runs, so AccessKit gets a
        // selection between nodes it knows rather than none (or an abort).
        SemanticTree tree = Open(() => Row().Width(100).Height(100).Focusable().SemanticText(new FarView())
            .Semantics(s => s.Role(SemanticRole.MultilineTextInput).TextSelection(32, 9004)), out Harness h);
        using (h)
        {
            nint update = AccessKitWriter.Write(tree, full: true);
            string text = Debug(update);
            AccessKitNative.TreeUpdateFree(update);
            StringAssert.Contains(text, "text_selection: TextSelection { anchor: TextPosition { node: #");
            StringAssert.Contains(text, "character_index: 2 }"); // 32: line 3, character 2
            StringAssert.Contains(text, "character_index: 4 }"); // 9004: line 900, character 4
            Assert.AreEqual(12, CountOf(text, "role: TextRun"), "ten lines in view and the lines of the selection's ends");
        }

        static int CountOf(string text, string part)
        {
            int count = 0;
            for (int i = text.IndexOf(part, StringComparison.Ordinal); i >= 0; i = text.IndexOf(part, i + 1, StringComparison.Ordinal))
                count++;
            return count;
        }
    }

    private sealed class LongLine : SemanticText
    {
        private readonly Typography.TextSource _source = new Line();

        public override Typography.TextSource Source => _source;

        protected internal override Rect LineBounds(int paragraph, int line) => new(0, 0, 600 * 7, 10);

        protected internal override (float Left, float Width) CharacterBounds(int paragraph, int line, int start, int end) =>
            (start * 7, (end - start) * 7);

        private sealed class Line : Typography.TextSource
        {
            private static readonly string s_text = string.Concat(Enumerable.Repeat("word ", 120));

            public override int ParagraphCount => 1;

            public override int ParagraphStart(int paragraph) => 0;

            public override ReadOnlySpan<char> ParagraphText(int paragraph) => s_text;

            public override int SeparatorLength(int paragraph) => 0;
        }
    }

    [TestMethod]
    public void ALineLongerThanARunCanBeIsWrittenAsRunsLinkedAlongTheLine()
    {
        // 600 characters: AccessKit finds a run's word starts by a byte, so the line is three runs, each linked to the
        // runs beside it, which AccessKit reads as one line.
        SemanticTree tree = Open(() => Row().Width(100).Height(100).Focusable().SemanticText(new LongLine())
            .Semantics(s => s.Role(SemanticRole.MultilineTextInput).TextSelection(0, 0)), out Harness h);
        using (h)
        {
            nint update = AccessKitWriter.Write(tree, full: true);
            string text = Debug(update);
            AccessKitNative.TreeUpdateFree(update);
            ulong[] runs = [.. FindRuns(tree)];
            Assert.HasCount(3, runs);
            StringAssert.Contains(text, $"next_on_line: #{runs[1]}");
            StringAssert.Contains(text, $"next_on_line: #{runs[2]}");
            StringAssert.Contains(text, $"previous_on_line: #{runs[0]}");
            StringAssert.Contains(text, $"previous_on_line: #{runs[1]}");
        }

        static IEnumerable<ulong> FindRuns(SemanticTree tree)
        {
            var stack = new Stack<SemanticRecord>([tree.Root!]);
            var found = new List<ulong>();
            while (stack.TryPop(out SemanticRecord? record))
            {
                if (record.Kind == SemanticRecordKind.TextRun)
                    found.Add(record.Id);
                for (int i = record.ChildCount - 1; i >= 0; i--)
                    stack.Push(record.Children[i]);
            }

            return found;
        }
    }

    [TestMethod]
    public void TheBindingsMatchTheHeader()
    {
        string header = IOPath.Combine(RepositoryRoot(), "native", "include", "accesskit");
        string dir = Directory.CreateTempSubdirectory("fuju-accesskit-probe").FullName;
        try
        {
            string source = IOPath.Combine(dir, "probe.c");
            // Every role, by AccessKit's name for it.
            var roles = new StringBuilder();
            foreach (SemanticRole role in Enum.GetValues<SemanticRole>())
                roles.Append("P(\"ROLE_").Append(role).Append("\", ACCESSKIT_ROLE_").Append(AccessKitRoleName(role)).Append(");\n");
            File.WriteAllText(source, """
                #include <stdio.h>
                #include <stddef.h>
                #include "accesskit.h"
                #define P(name, value) printf("%s %lld\n", name, (long long)(value))
                int main(void) {
                    P("sizeof_action_request", sizeof(struct accesskit_action_request));
                    P("action", offsetof(struct accesskit_action_request, action));
                    P("target_tree", offsetof(struct accesskit_action_request, target_tree));
                    P("target_node", offsetof(struct accesskit_action_request, target_node));
                    P("data", offsetof(struct accesskit_action_request, data));
                    P("sizeof_opt_action_data", sizeof(struct accesskit_opt_action_data));
                    P("opt_value", offsetof(struct accesskit_opt_action_data, value));
                    P("sizeof_action_data", sizeof(struct accesskit_action_data));
                    P("data_value", offsetof(struct accesskit_action_data, value));
                    P("sizeof_text_selection", sizeof(struct accesskit_text_selection));
                    P("sizeof_affine", sizeof(struct accesskit_affine));
                    P("sizeof_rect", sizeof(struct accesskit_rect));
                    P("SET_VALUE", ACCESSKIT_ACTION_SET_VALUE);
                    P("SHOW_CONTEXT_MENU", ACCESSKIT_ACTION_SHOW_CONTEXT_MENU);
                    P("SET_TEXT_SELECTION", ACCESSKIT_ACTION_SET_TEXT_SELECTION);
                    P("DATA_SET_TEXT_SELECTION", ACCESSKIT_ACTION_DATA_SET_TEXT_SELECTION);
                    ROLES
                    P("TOGGLED_MIXED", ACCESSKIT_TOGGLED_MIXED);
                    P("LIVE_ASSERTIVE", ACCESSKIT_LIVE_ASSERTIVE);
                    P("HAS_POPUP_DIALOG", ACCESSKIT_HAS_POPUP_DIALOG);
                    P("ARIA_CURRENT_TRUE", ACCESSKIT_ARIA_CURRENT_TRUE);
                    P("ARIA_CURRENT_TIME", ACCESSKIT_ARIA_CURRENT_TIME);
                    P("SORT_DIRECTION_OTHER", ACCESSKIT_SORT_DIRECTION_OTHER);
                    return 0;
                }
                """.Replace("ROLES", roles.ToString(), StringComparison.Ordinal));
            string exe = IOPath.Combine(dir, OperatingSystem.IsWindows() ? "probe.exe" : "probe");
            CompileProbe(dir, header, source, exe);
            var values = new Dictionary<string, long>();
            foreach (string line in Run(exe, "").Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
            {
                string[] parts = line.Split(' ');
                values[parts[0]] = long.Parse(parts[1], CultureInfo.InvariantCulture);
            }

            Assert.AreEqual(values["sizeof_action_request"], sizeof(AccessKitNative.ActionRequest));
            Assert.AreEqual(values["action"], Offset(nameof(AccessKitNative.ActionRequest.Action)));
            Assert.AreEqual(values["target_tree"], Offset(nameof(AccessKitNative.ActionRequest.TargetTree)));
            Assert.AreEqual(values["target_node"], Offset(nameof(AccessKitNative.ActionRequest.TargetNode)));
            Assert.AreEqual(values["data"], Offset(nameof(AccessKitNative.ActionRequest.Data)));
            Assert.AreEqual(values["sizeof_opt_action_data"], sizeof(AccessKitNative.OptActionData));
            Assert.AreEqual(8L, values["opt_value"]);
            Assert.AreEqual(values["sizeof_action_data"], sizeof(AccessKitNative.ActionData));
            Assert.AreEqual(8L, values["data_value"]);
            Assert.AreEqual(values["sizeof_text_selection"], sizeof(AccessKitNative.TextSelection));
            Assert.AreEqual(values["sizeof_affine"], sizeof(AccessKitNative.AkAffine));
            Assert.AreEqual(values["sizeof_rect"], sizeof(AccessKitNative.AkRect));
            Assert.AreEqual(values["SET_VALUE"], AccessKitWriter.Action(SemanticAction.SetValue));
            Assert.AreEqual(values["SHOW_CONTEXT_MENU"], AccessKitWriter.Action(SemanticAction.ShowContextMenu));
            Assert.AreEqual(values["SET_TEXT_SELECTION"], AccessKitWriter.Action(SemanticAction.SetTextSelection));
            Assert.AreEqual(AccessKitNative.DataSetTextSelection, values["DATA_SET_TEXT_SELECTION"]);
            foreach (SemanticRole role in Enum.GetValues<SemanticRole>())
                Assert.AreEqual(values["ROLE_" + role], AccessKitWriter.Role(role), role.ToString());
            Assert.AreEqual(2, values["TOGGLED_MIXED"]);
            Assert.AreEqual((long)LiveRegion.Assertive, values["LIVE_ASSERTIVE"]);
            Assert.AreEqual((long)PopupKind.Dialog, values["HAS_POPUP_DIALOG"]);
            Assert.AreEqual(1 + (long)SemanticCurrent.Item, values["ARIA_CURRENT_TRUE"]);
            Assert.AreEqual(1 + (long)SemanticCurrent.Time, values["ARIA_CURRENT_TIME"]);
            Assert.AreEqual((long)SortDirection.Other, values["SORT_DIRECTION_OTHER"]);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }

        // AccessKit's name for a role: the same words, except where Fuju's role is ARIA's.
        static string AccessKitRoleName(SemanticRole role)
        {
            if (role is SemanticRole.None)
                return "GENERIC_CONTAINER";
            if (role is SemanticRole.Deletion or SemanticRole.Insertion)
                return "CONTENT_" + role.ToString().ToUpperInvariant();
            string name = role.ToString();
            var snake = new StringBuilder();
            for (int i = 0; i < name.Length; i++)
            {
                if (i > 0 && char.IsUpper(name[i]))
                    snake.Append('_');
                snake.Append(char.ToUpperInvariant(name[i]));
            }

            return snake.ToString();
        }

        static long Offset(string field)
        {
            var value = default(AccessKitNative.ActionRequest);
            byte* start = (byte*)&value;
            return field switch
            {
                nameof(AccessKitNative.ActionRequest.Action) => (byte*)&value.Action - start,
                nameof(AccessKitNative.ActionRequest.TargetTree) => (byte*)&value.TargetTree - start,
                nameof(AccessKitNative.ActionRequest.TargetNode) => (byte*)&value.TargetNode - start,
                _ => (byte*)&value.Data - start,
            };
        }
    }

    private static void CompileProbe(string dir, string header, string source, string exe)
    {
        if (FindClang() is { } clang)
        {
            Run(clang, $"-I\"{header}\" -o \"{exe}\" \"{source}\"");
            return;
        }

        if (OperatingSystem.IsWindows())
        {
            string vswhere = IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                "Microsoft Visual Studio", "Installer", "vswhere.exe");
            if (File.Exists(vswhere))
            {
                string vs = Run(vswhere, "-latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath").Trim();
                string vcvars = IOPath.Combine(vs, "VC", "Auxiliary", "Build", "vcvars64.bat");
                if (File.Exists(vcvars))
                {
                    string cmd = IOPath.Combine(dir, "build.cmd");
                    File.WriteAllText(cmd, $"@echo off\r\ncall \"{vcvars}\" >nul || exit /b 1\r\ncl /nologo /I\"{header}\" \"{source}\" /Fe:\"{exe}\"\r\n");
                    Run("cmd.exe", $"/c \"{cmd}\"");
                    return;
                }
            }
        }

        Assert.Fail("No C compiler (clang, cc, or MSVC cl.exe) found to verify AccessKit header layouts.");
    }

    private static string? FindClang()
    {
        if (OperatingSystem.IsWindows())
        {
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string llvm = IOPath.Combine(pf, "LLVM", "bin", "clang.exe");
            if (File.Exists(llvm))
                return llvm;
            if (FindOnPath("clang.exe") is { } pathClang)
                return pathClang;
            return null;
        }

        foreach (string candidate in new[] { "/usr/bin/clang", "/usr/bin/cc" })
        {
            if (File.Exists(candidate))
                return candidate;
        }

        return FindOnPath("clang") ?? FindOnPath("cc");
    }

    private static string? FindOnPath(string name)
    {
        string? envPath = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrEmpty(envPath))
            return null;
        foreach (string entry in envPath.Split(IOPath.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            string candidate = IOPath.Combine(entry.Trim('"'), name);
            if (File.Exists(candidate))
                return candidate;
        }

        return null;
    }

    private static string Run(string file, string arguments)
    {
        using var process = Process.Start(new ProcessStartInfo(file, arguments) { RedirectStandardOutput = true, RedirectStandardError = true })!;
        string output = process.StandardOutput.ReadToEnd();
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
            throw new InvalidOperationException(file + " failed: " + error);
        return output;
    }

    private static string RepositoryRoot([CallerFilePath] string path = "")
    {
        for (string? dir = AppContext.BaseDirectory; dir is not null; dir = IOPath.GetDirectoryName(dir))
        {
            if (Directory.Exists(IOPath.Combine(dir, "native", "include", "accesskit")))
                return dir;
        }

        return IOPath.GetFullPath(IOPath.Combine(IOPath.GetDirectoryName(path)!, "..", "..", ".."));
    }
}
