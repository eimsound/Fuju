using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;
using Fuju.Apple.Tests.Support;
using static Fuju.UI;

namespace Fuju.Apple.Tests.EndToEnd;

/// <summary>
/// The overlay and data controls on a real window, read by an out-of-process Accessibility API client while a menu,
/// a flyout, a combo box's list and a dialog open and close, a tree item expands and a table scrolls: every update goes
/// through AccessKit's consumer (which aborts on an inconsistent one), and the walks show what NSAccessibility exposes.
/// </summary>
[TestClass]
public sealed partial class OverlayAccessibilityTests
{
    [LibraryImport("/System/Library/Frameworks/ApplicationServices.framework/ApplicationServices")]
    private static partial byte AXIsProcessTrusted();

    private static string Source([System.Runtime.CompilerServices.CallerFilePath] string path = "") =>
        System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path)!, "AXClient", "axclient.c");

    private sealed record Folder(string Name, Folder[] Children);

    private sealed class Parts
    {
        public Node? Menu, Options;
        public ComboBoxNode<string, string>? Combo;
        public TableViewNode<int, int>? Table;
        public TreeViewNode<Folder, string>? Tree;
    }

    private sealed class FormApp(Parts parts, Signal<string?> choice) : App
    {
        // The test ends by closing the window: on macOS the application would otherwise run on in the Dock.
        protected override bool QuitsWithLastWindow => true;

        protected override Window MainWindow() => Window("Overlays", new Size(420, 640), () =>
        {
            int[] rows = Enumerable.Range(0, 2000).ToArray();
            Folder[] roots = [new("Docs", [new("Notes", []), new("Plans", [])]), new("Music", [])];
            return Column(
                parts.Menu = Button("File").MenuFlyout(MenuFlyoutItem("Save", () => { }, accelerator: "Cmd+S"), MenuFlyoutSeparator(),
                    ToggleMenuFlyoutItem("Bold", () => true, _ => { }), MenuFlyoutSubItem("More", MenuFlyoutItem("Deep", () => { }))),
                parts.Options = Button("Options").Flyout(() => Text("Flyout text")),
                Button("Hint", () => { }).ToolTip("Helpful words"),
                parts.Combo = ComboBox(() => choice.Value, v => choice.Value = v, ["One", "Two", "Three"]),
                InfoBar(InfoBarSeverity.Warning, "Careful", "Something happened"),
                parts.Table = TableView(() => rows, r => r, TableViewColumn<int>("Number", r => Text(r.ToString(CultureInfo.InvariantCulture))),
                    TableViewColumn<int>("Square", r => Text((r * r).ToString(CultureInfo.InvariantCulture)))).Height(160),
                parts.Tree = TreeView(() => roots, f => f.Name, f => f.Children, f => Text(f.Name), f => f.Children.Length > 0).Height(120));
        });
    }

    [TestMethod]
    public void MenusDialogsTablesAndTreesReadBackThroughTheAccessibilityApi()
    {
        if (AXIsProcessTrusted() == 0 || !File.Exists("/usr/bin/clang"))
        {
            Assert.Inconclusive("The test process is not trusted for accessibility, or clang is missing.");
            return;
        }

        string dir = Directory.CreateTempSubdirectory("fuju-axoverlays").FullName;
        string client = System.IO.Path.Combine(dir, "axclient");
        try
        {
            using (var build = Process.Start("/usr/bin/clang", $"-framework ApplicationServices -o \"{client}\" \"{Source()}\""))
            {
                build.WaitForExit();
                Assert.AreEqual(0, build.ExitCode);
            }

            var parts = new Parts();
            var choice = new Signal<string?>("Two");
            using var platform = new ApplePlatform();
            Process? reader = null;
            MainThread.Invoke(() =>
            {
                var steps = new (double, Action)[]
                {
                    (0.3, () => reader = Process.Start(new ProcessStartInfo(client, $"{Environment.ProcessId} --passes 18") { RedirectStandardOutput = true })),
                    (0.6, () => MenuBehaviour.Of(parts.Menu!)!.Open()),
                    (1.2, () => MenuBehaviour.Of(parts.Menu!)!.Close()),
                    (1.4, () => FlyoutBehaviour.Of(parts.Options!)!.Open()),
                    (2.0, () => FlyoutBehaviour.Of(parts.Options!)!.Close()),
                    (2.2, () => parts.Combo!.Open()),
                    (2.8, () => { parts.Combo!.Close(); choice.Value = "Three"; }),
                    (3.0, () => parts.Tree!.Toggle(new Folder("Docs", []))),
                    (3.2, () => _ = Dialog.Show(parts.Menu!, new ContentDialog { Title = "Delete?", Content = () => Text("Gone for good."), PrimaryButtonText = "Delete", CloseButtonText = "Cancel" })),
                    (4.0, () => Toast.Show(parts.Menu!, "Saved")),
                };
                var timers = new List<IDisposable> { RunLoopTimer.After(15, platform.Quit) };
                foreach ((double at, Action step) in steps)
                    timers.Add(RunLoopTimer.After(at, step));
                for (int i = 0; i < 10; i++)
                {
                    int n = i;
                    timers.Add(RunLoopTimer.After(0.5 + n * 0.3, () => parts.Table!.Body.ScrollToIndex(n * 150)));
                }

                timers.Add(RunLoopTimer.After(5.5, () => Msg.Void(MacApplication.Instance.Windows[0].NativeWindow, ObjC.Sel("performClose:"u8), 0)));
                try
                {
                    App.Run(new FormApp(parts, choice), platform);
                }
                finally
                {
                    foreach (IDisposable timer in timers)
                        timer.Dispose();
                }
            }, TimeSpan.FromSeconds(30));

            string output = reader!.StandardOutput.ReadToEnd();
            reader.WaitForExit();
            reader.Dispose();
            if (output.StartsWith("untrusted", StringComparison.Ordinal))
            {
                Assert.Inconclusive("The AX client is not trusted for accessibility.");
                return;
            }

            Console.WriteLine(output[..Math.Min(output.Length, 12000)]);
            StringAssert.Contains(output, "AXMenu");
            StringAssert.Contains(output, "'Save'");
            StringAssert.Contains(output, "Flyout text");
            StringAssert.Contains(output, "AXPopUpButton"); // AccessKit shows a combo box that cannot be edited as a pop-up button, as AppKit does.
            StringAssert.Contains(output, "'Careful'");
            StringAssert.Contains(output, "Number");
            StringAssert.Contains(output, "AXOutline");
            StringAssert.Contains(output, "'Delete?'");
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
