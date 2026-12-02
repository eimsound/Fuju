using System.Runtime.InteropServices;
using CounterFixture;
using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;
using Fuju.Apple.Tests.Support;

namespace Fuju.Apple.Tests.EndToEnd;

/// <summary>
/// The counter's accessibility on a real window, read back the way the system reads it: through the Accessibility API
/// (<c>AXUIElement</c>) from another process, which is what VoiceOver and the Accessibility Inspector use. It needs the
/// test process to be trusted for accessibility (System Settings, Privacy &amp; Security, Accessibility); without that
/// it is inconclusive.
/// </summary>
[TestClass]
public sealed unsafe partial class CounterAccessibilityTests
{
    private const string ApplicationServices = "/System/Library/Frameworks/ApplicationServices.framework/ApplicationServices";
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(30);

    private sealed class SmallCounterApp : App
    {
        // The test ends by closing the window: on macOS the application would otherwise run on in the Dock.
        protected override bool QuitsWithLastWindow => true;

        protected override Window MainWindow() => Window("Counter", new Size(260, 140), () => new Counter());
    }

    [LibraryImport(ApplicationServices)]
    private static partial byte AXIsProcessTrusted();

    private static string AXClientSource([System.Runtime.CompilerServices.CallerFilePath] string path = "") =>
        System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path)!, "AXClient", "axclient.c");

    [TestMethod]
    public void TheAccessibilityApiReadsTheCounterAndPressesItsButtonFromAnotherProcess()
    {
        if (AXIsProcessTrusted() == 0)
        {
            Assert.Inconclusive("The test process is not trusted for accessibility (System Settings, Privacy & Security, Accessibility).");
            return;
        }

        string source = AXClientSource();
        if (!File.Exists(source) || !File.Exists("/usr/bin/clang"))
        {
            Assert.Inconclusive("The AX client's source or clang is missing.");
            return;
        }

        string dir = Directory.CreateTempSubdirectory("fuju-axclient").FullName;
        string client = System.IO.Path.Combine(dir, "axclient");
        try
        {
            using (var build = System.Diagnostics.Process.Start("/usr/bin/clang", $"-framework ApplicationServices -o \"{client}\" \"{source}\""))
            {
                build.WaitForExit();
                Assert.AreEqual(0, build.ExitCode, "the AX client compiled");
            }

            using var platform = new ApplePlatform();
            Counter? counter = null;
            string output = "";
            System.Diagnostics.Process? reader = null;
            MainThread.Invoke(() =>
            {
                var timers = new List<IDisposable>
                {
                    RunLoopTimer.After(10, platform.Quit),
                    RunLoopTimer.After(0.3, () =>
                    {
                        counter = (Counter)((WindowHost)MacApplication.Instance.Windows[0].Events).Root!;
                        var start = new System.Diagnostics.ProcessStartInfo(client, $"{Environment.ProcessId} +") { RedirectStandardOutput = true };
                        reader = System.Diagnostics.Process.Start(start);
                    }),
                    RunLoopTimer.After(3, () => Msg.Void(MacApplication.Instance.Windows[0].NativeWindow, ObjC.Sel("performClose:"u8), 0)),
                };
                try
                {
                    App.Run(new SmallCounterApp(), platform);
                }
                finally
                {
                    foreach (IDisposable timer in timers)
                        timer.Dispose();
                }
            }, TestTimeout);
            output = reader!.StandardOutput.ReadToEnd();
            reader.WaitForExit();
            reader.Dispose();
            Console.WriteLine(output);
            if (output.StartsWith("untrusted", StringComparison.Ordinal))
            {
                Assert.Inconclusive("The AX client is not trusted for accessibility.");
                return;
            }

            int after = output.IndexOf("== after", StringComparison.Ordinal);
            Assert.IsGreaterThan(0, after, output);
            string first = output[..after], second = output[after..];
            StringAssert.Contains(first, "AXButton '+'");
            StringAssert.Contains(first, "AXButton '-'");
            StringAssert.Contains(first, "= Clicked 0 times");
            StringAssert.Contains(first, "press '+': 0");
            StringAssert.Contains(second, "= Clicked 1 times");
            Assert.AreEqual(1, counter!.Count, "the press went through the click path");
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
