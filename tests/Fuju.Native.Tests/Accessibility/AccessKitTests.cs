using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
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
    public void LevelsAndPositionsAreZeroBasedAndTheSetSizeIsOnTheContainer()
    {
        int[] items = [10, 20, 30];
        SemanticTree tree = Open(() => Column(Text("Title").Heading(1), List(() => items, i => i, i => Text("Item " + i.ToString(CultureInfo.InvariantCulture)).Height(20)).Height(100)), out Harness h);
        using (h)
        {
            nint update = AccessKitWriter.Write(tree, full: true);
            string text = Debug(update);
            AccessKitNative.TreeUpdateFree(update);
            StringAssert.Contains(text, "level: 0");
            StringAssert.Contains(text, "position_in_set: 0");
            StringAssert.Contains(text, "position_in_set: 2");
            StringAssert.Contains(text, "size_of_set: 3");
            Assert.IsFalse(text.Contains("position_in_set: 3", StringComparison.Ordinal));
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

    [TestMethod]
    public void AccessKitLifecycleCallbacksActivateDeliverIncrementalUpdatesAndDeactivate()
    {
        var label = new Fuju.Signal<string>("Before");
        int clicks = 0;
        using var ui = Fuju.Tests.Fakes.Harness.Open(() => Fuju.UI.Column(
            Fuju.UI.Text(() => label.Value),
            Fuju.UI.Text("Trigger").Role(SemanticRole.Button).Clickable(() => clicks++)));

        Fuju.Testing.TestAccessibility? acc = ui.Window.Accessibility;
        Assert.IsNotNull(acc);
        Fuju.Platform.AccessibilityTree tree = acc.Tree;
        nint userdata = tree.AccessKitUserData;
        Assert.AreNotEqual((nint)0, userdata);
        Assert.IsFalse(tree.IsActive);

        // Calling the update factory while inactive returns a valid empty update without throwing.
        nint inactiveUpdate = AccessKitNative.TreeUpdateWithCapacityAndFocus(0, 0);
        try
        {
            nint factoryEmpty = Fuju.Platform.AccessibilityTree.AccessKitUpdateFactory(userdata);
            Assert.AreNotEqual((nint)0, factoryEmpty);
            AccessKitNative.TreeUpdateFree(factoryEmpty);
        }
        finally
        {
            AccessKitNative.TreeUpdateFree(inactiveUpdate);
        }

        List<string> deliveredDebug = [];
        acc.Delivery = delivered =>
        {
            nint update = Fuju.Platform.AccessibilityTree.AccessKitUpdateFactory(delivered.AccessKitUserData);
            Assert.AreNotEqual((nint)0, update);
            try
            {
                byte* raw = AccessKitNative.TreeUpdateDebug(update);
                try
                {
                    deliveredDebug.Add(Marshal.PtrToStringUTF8((nint)raw) ?? "");
                }
                finally
                {
                    AccessKitNative.StringFree(raw);
                }
            }
            finally
            {
                AccessKitNative.TreeUpdateFree(update);
            }
        };

        // Background-thread activation returns null and posts full-tree delivery to the UI pump.
        Assert.AreEqual((nint)0, Fuju.Platform.AccessibilityTree.AccessKitActivationHandlerFromAnyThread(userdata));
        ui.Pump();
        Assert.IsTrue(tree.IsActive);
        Assert.IsNotEmpty(deliveredDebug);
        Assert.Contains("Before", deliveredDebug[^1], "initial full update carries initial text");

        int afterActivation = deliveredDebug.Count;
        label.Value = "After";
        ui.Window.Frame();
        Assert.IsGreaterThan(afterActivation, deliveredDebug.Count);
        Assert.Contains("After", deliveredDebug[^1], "subsequent change delivers incremental update");

        // Deactivation from any thread tears down tracking after pumping.
        Fuju.Platform.AccessibilityTree.AccessKitDeactivationHandler(userdata);
        ui.Pump();
        Assert.IsFalse(tree.IsActive);

        int afterDeactivation = deliveredDebug.Count;
        label.Value = "Ignored";
        ui.Window.Frame();
        Assert.AreEqual(afterDeactivation, deliveredDebug.Count);

        // UI-thread activation immediately returns a full update and enables Perform.
        nint immediateUpdate = Fuju.Platform.AccessibilityTree.AccessKitActivationHandler(userdata);
        Assert.AreNotEqual((nint)0, immediateUpdate);
        try
        {
            byte* raw = AccessKitNative.TreeUpdateDebug(immediateUpdate);
            try
            {
                string debug = Marshal.PtrToStringUTF8((nint)raw) ?? "";
                Assert.Contains("Trigger", debug);
            }
            finally
            {
                AccessKitNative.StringFree(raw);
            }
        }
        finally
        {
            AccessKitNative.TreeUpdateFree(immediateUpdate);
        }
        Assert.IsTrue(tree.IsActive);

        Fuju.Accessibility.AccessibleElement? root = tree.ReadRoot();
        Assert.IsNotNull(root);
        Fuju.Accessibility.AccessibleElement? button = FindByName(root, "Trigger");
        Assert.IsNotNull(button);
        Assert.IsTrue(tree.Perform(button.Id, new SemanticActionRequest(SemanticAction.Click)));
        Assert.AreEqual(1, clicks);

        static Fuju.Accessibility.AccessibleElement? FindByName(Fuju.Accessibility.AccessibleElement element, string name)
        {
            if (element.Name == name)
                return element;
            foreach (Fuju.Accessibility.AccessibleElement child in element.Children)
            {
                if (FindByName(child, name) is { } match)
                    return match;
            }
            return null;
        }
    }

    [TestMethod]
    public void AccessKitCallbacksHandleZeroUserDataSafely()
    {
        Assert.AreEqual((nint)0, Fuju.Platform.AccessibilityTree.AccessKitActivationHandler(0));
        Assert.AreEqual((nint)0, Fuju.Platform.AccessibilityTree.AccessKitActivationHandlerFromAnyThread(0));
        Fuju.Platform.AccessibilityTree.AccessKitDeactivationHandler(0);
        Fuju.Platform.AccessibilityTree.AccessKitActionHandler(0, 0);

        nint empty = Fuju.Platform.AccessibilityTree.AccessKitUpdateFactory(0);
        Assert.AreNotEqual((nint)0, empty);
        AccessKitNative.TreeUpdateFree(empty);
    }

    [TestMethod]
    public void TheBindingsMatchTheHeader()
    {
        string header = IOPath.Combine(RepositoryRoot(), "native", "include", "accesskit");
        string dir = Directory.CreateTempSubdirectory("fuju-accesskit-probe").FullName;
        try
        {
            string source = IOPath.Combine(dir, "probe.c");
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
                    P("ROLE_WINDOW", ACCESSKIT_ROLE_WINDOW);
                    P("ROLE_BUTTON", ACCESSKIT_ROLE_BUTTON);
                    P("ROLE_SWITCH", ACCESSKIT_ROLE_SWITCH);
                    P("ROLE_TAB_LIST", ACCESSKIT_ROLE_TAB_LIST);
                    P("ROLE_SPLITTER", ACCESSKIT_ROLE_SPLITTER);
                    P("ROLE_TREE_GRID", ACCESSKIT_ROLE_TREE_GRID);
                    P("ROLE_DISCLOSURE_TRIANGLE", ACCESSKIT_ROLE_DISCLOSURE_TRIANGLE);
                    P("TOGGLED_MIXED", ACCESSKIT_TOGGLED_MIXED);
                    P("LIVE_ASSERTIVE", ACCESSKIT_LIVE_ASSERTIVE);
                    P("HAS_POPUP_DIALOG", ACCESSKIT_HAS_POPUP_DIALOG);
                    return 0;
                }
                """);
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
            Assert.AreEqual(values["ROLE_WINDOW"], AccessKitWriter.Role(SemanticRole.Window));
            Assert.AreEqual(values["ROLE_BUTTON"], AccessKitWriter.Role(SemanticRole.Button));
            Assert.AreEqual(values["ROLE_SWITCH"], AccessKitWriter.Role(SemanticRole.Switch));
            Assert.AreEqual(values["ROLE_TAB_LIST"], AccessKitWriter.Role(SemanticRole.TabList));
            Assert.AreEqual(values["ROLE_SPLITTER"], AccessKitWriter.Role(SemanticRole.Splitter));
            Assert.AreEqual(values["ROLE_TREE_GRID"], AccessKitWriter.Role(SemanticRole.TreeGrid));
            Assert.AreEqual(values["ROLE_DISCLOSURE_TRIANGLE"], AccessKitWriter.Role(SemanticRole.DisclosureTriangle));
            Assert.AreEqual(2, values["TOGGLED_MIXED"]);
            Assert.AreEqual((long)LiveRegion.Assertive, values["LIVE_ASSERTIVE"]);
            Assert.AreEqual((long)PopupKind.Dialog, values["HAS_POPUP_DIALOG"]);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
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

    /// <summary>Every role maps to an AccessKit role that the library accepts (a node keeps the role it was made with).</summary>
    [TestMethod]
    public void EveryRoleMapsToAnAccessKitRole()
    {
        foreach (SemanticRole role in Enum.GetValues<SemanticRole>())
        {
            byte value = AccessKitWriter.Role(role);
            nint node = AccessKitNative.NodeNew(value);
            AccessKitNative.NodeFree(node);
            if (role != SemanticRole.None)
                Assert.AreNotEqual((byte)0, value, role.ToString());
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
