using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Fuju.Accessibility;
using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;
using Fuju.Apple.Tests.Support;
using static Fuju.UI;

namespace Fuju.Apple.Tests.EndToEnd;

/// <summary>
/// A window whose content keeps changing (items added, removed and moved, a branch switched, a popup opened and
/// closed, a list scrolled, a field edited, a labelled field whose label comes and goes) while an out-of-process
/// Accessibility API client walks its tree again and again. Every change goes through AccessKit's consumer, which
/// aborts the process on an inconsistent update: the test passing is the check, with the last walk's content.
/// </summary>
[TestClass]
public sealed partial class AccessibilityChurnTests
{
    [LibraryImport("/System/Library/Frameworks/ApplicationServices.framework/ApplicationServices")]
    private static partial byte AXIsProcessTrusted();

    private static string Source([System.Runtime.CompilerServices.CallerFilePath] string path = "") =>
        System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path)!, "AXClient", "axclient.c");

    private sealed class Model : Observable
    {
        public int Step { get => Get(ref field); set => Set(ref field, value); }

        public string Text { get => Get(ref field); set => Set(ref field, value); } = "";

        public bool Agree { get => Get(ref field); set => Set(ref field, value); }

        public StateList<int> Items { get; } = new();
    }

    private sealed class ChurnApp(Model model, Action<ListNode<int, int>> list) : App
    {
        // The test ends by closing the window: on macOS the application would otherwise run on in the Dock.
        protected override bool QuitsWithLastWindow => true;

        protected override Window MainWindow() => Window("Churn", new Size(320, 420), () =>
        {
            Node anchor = Button("Menu", () => { });
            TextNode label = Text("Name");
            int[] many = Enumerable.Range(0, 1000).ToArray();
            ListNode<int, int> items = List(() => many, i => i, i => Text("Row " + i.ToString(CultureInfo.InvariantCulture)).Height(20));
            list(items);
            return Column(
                anchor,
                ShowPopup(() => model.Step % 4 >= 2, () => Column(Button("Popup item", () => { })).Role(SemanticRole.Menu), new PopupOptions { Anchor = anchor, LightDismiss = false }),
                CheckBox("Agree", () => model.Agree, v => model.Agree = v),
                Show(() => model.Step % 3 != 0, () => label),
                TextField(() => model.Text, v => model.Text = v).LabelledBy(label),
                For(() => model.Items, i => i, i => Button("Item " + i.ToString(CultureInfo.InvariantCulture), () => { })),
                Dynamic(() => (model.Step % 5) switch { 0 => Text("zero"), 1 => Button("one", () => { }), 2 => Slider(() => 3, _ => { }), _ => null }),
                items.Height(120));
        });
    }

    [TestMethod]
    public void ChangesWhileAnAssistiveTechnologyReadsKeepTheTreeConsistent()
    {
        if (AXIsProcessTrusted() == 0 || !File.Exists("/usr/bin/clang"))
        {
            Assert.Inconclusive("The test process is not trusted for accessibility, or clang is missing.");
            return;
        }

        string dir = Directory.CreateTempSubdirectory("fuju-axchurn").FullName;
        string client = System.IO.Path.Combine(dir, "axclient");
        try
        {
            using (var build = Process.Start("/usr/bin/clang", $"-framework ApplicationServices -o \"{client}\" \"{Source()}\""))
            {
                build.WaitForExit();
                Assert.AreEqual(0, build.ExitCode);
            }

            var model = new Model();
            ListNode<int, int>? list = null;
            using var platform = new ApplePlatform();
            Process? reader = null;
            var random = new Random(3);
            MainThread.Invoke(() =>
            {
                var timers = new List<IDisposable>
                {
                    RunLoopTimer.After(15, platform.Quit),
                    RunLoopTimer.After(0.3, () =>
                    {
                        var start = new ProcessStartInfo(client, $"{Environment.ProcessId} --passes 16") { RedirectStandardOutput = true };
                        reader = Process.Start(start);
                    }),
                    RunLoopTimer.After(5, () => Msg.Void(MacApplication.Instance.Windows[0].NativeWindow, ObjC.Sel("performClose:"u8), 0)),
                };
                for (int i = 0; i < 40; i++)
                {
                    int step = i;
                    timers.Add(RunLoopTimer.After(0.35 + step * 0.1, () =>
                    {
                        model.Step = step;
                        model.Agree = !model.Agree;
                        model.Text += "x";
                        if (random.Next(3) == 0 && model.Items.Count > 0)
                            model.Items.RemoveAt(random.Next(model.Items.Count));
                        else
                            model.Items.Add(step);
                        if (model.Items.Count > 2 && step % 4 == 0)
                            model.Items.Move(0, model.Items.Count - 1);
                        list?.ScrollToIndex(step * 20);
                    }));
                }

                try
                {
                    App.Run(new ChurnApp(model, l => list = l), platform);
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

            int passes = output.Split("== pass", StringSplitOptions.None).Length - 1;
            Console.WriteLine($"{passes} walks; the last:\n" + output[output.LastIndexOf("== pass", StringComparison.Ordinal)..]);
            Assert.IsGreaterThanOrEqualTo(10, passes, output);
            StringAssert.Contains(output, "AXCheckBox 'Agree'");
            StringAssert.Contains(output, "AXTextField");
            StringAssert.Contains(output, "Row ");
            StringAssert.Contains(output, "Popup item");
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
