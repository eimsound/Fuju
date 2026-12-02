using System.Runtime.InteropServices;
using CounterFixture;
using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;
using Fuju.Apple.Tests.Support;

namespace Fuju.Apple.Tests.EndToEnd;

/// <summary>
/// The counter's accessibility on a real window, read back the way the system reads it: through NSAccessibility
/// (the methods AppKit's accessibility server calls on the view and the elements AccessKit returns), and through the
/// Accessibility API (<c>AXUIElement</c>) from another thread, which is what VoiceOver and the Accessibility Inspector
/// use. The second needs the test process to be trusted for accessibility (System Settings, Privacy &amp; Security,
/// Accessibility); without that it is inconclusive.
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

    private static readonly nint Children = ObjC.Sel("accessibilityChildren"u8);
    private static readonly nint Role = ObjC.Sel("accessibilityRole"u8);
    private static readonly nint Label = ObjC.Sel("accessibilityLabel"u8);
    private static readonly nint Title = ObjC.Sel("accessibilityTitle"u8);
    private static readonly nint Value = ObjC.Sel("accessibilityValue"u8);
    private static readonly nint Press = ObjC.Sel("accessibilityPerformPress"u8);
    private static readonly nint Count = ObjC.Sel("count"u8);
    private static readonly nint ObjectAtIndex = ObjC.Sel("objectAtIndex:"u8);
    private static readonly nint Description = ObjC.Sel("description"u8);

    private static string? Text(nint element, nint selector)
    {
        nint value = Msg.Id(element, selector);
        if (value == 0)
            return null;
        // accessibilityValue may be a number or a string: its description is its text either way.
        return Foundation.ToManaged(Msg.Id(value, Description));
    }

    /// <summary>The element tree below the view as lines "role 'label' = value".</summary>
    private static void Describe(nint element, int depth, List<string> lines, List<(string Line, nint Element)> elements)
    {
        nint children = Msg.Id(element, Children);
        if (children == 0)
            return;
        nuint count = Msg.UInt(children, Count);
        for (nuint i = 0; i < count; i++)
        {
            nint child = Msg.Id(children, ObjectAtIndex, i);
            string line = new string(' ', depth * 2) + Text(child, Role) + " '" + (Text(child, Title) is { Length: > 0 } t ? t : Text(child, Label)) + "'" + (Text(child, Value) is { } v ? " = " + v : "");
            lines.Add(line);
            elements.Add((line, child));
            Describe(child, depth + 1, lines, elements);
        }
    }

    [TestMethod]
    public void NSAccessibilityShowsTheCounterAndItsButtonPressesThroughTheClickPath()
    {
        using var platform = new ApplePlatform();
        MacWindow? window = null;
        Counter? counter = null;
        List<string> before = [], after = [];
        bool pressed = false, createdBeforeAsking = true;
        Exception? failure = null;

        MainThread.Invoke(() =>
        {
            var timers = new List<IDisposable>
            {
                RunLoopTimer.After(10, platform.Quit),
                RunLoopTimer.After(0.3, () =>
                {
                    try
                    {
                        window = MacApplication.Instance.Windows[0];
                        counter = (Counter)((WindowHost)window.Events).Root!;
                        createdBeforeAsking = window.Accessibility!.IsCreated;
                        var elements = new List<(string, nint)>();
                        Describe(window.NativeView, 0, before, elements);
                        foreach ((string line, nint element) in elements)
                        {
                            if (line.Contains("AXButton '+'", StringComparison.Ordinal))
                                pressed = Msg.Bool(element, Press) != 0;
                        }
                    }
                    catch (Exception e)
                    {
                        failure = e;
                    }
                }),
            };
            // The press reaches the counter through the click path on a later turn of the run loop: wait for it, up to
            // five seconds, then read the tree again and close.
            var clock = System.Diagnostics.Stopwatch.StartNew();
            void AfterThePress()
            {
                if (counter is null || (counter.Count == 0 && clock.Elapsed.TotalSeconds < 5))
                {
                    timers.Add(RunLoopTimer.After(0.05, AfterThePress));
                    return;
                }

                try
                {
                    Describe(window!.NativeView, 0, after, []);
                }
                catch (Exception e)
                {
                    failure = e;
                }

                Msg.Void(window!.NativeWindow, ObjC.Sel("performClose:"u8), 0);
            }
            timers.Add(RunLoopTimer.After(0.4, AfterThePress));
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

        if (failure is not null)
            throw new AssertFailedException(failure.ToString());
        Console.WriteLine(string.Join('\n', before));
        Assert.IsFalse(createdBeforeAsking, "AccessKit's adapter did not exist until the view was asked.");
        Assert.AreEqual("AXGroup ''", before[0], "the window's element (AccessKit shows a window's root as a group in its view)");
        CollectionAssert.Contains(before, "  AXStaticText '' = Clicked 0 times");
        CollectionAssert.Contains(before, "  AXButton '-'");
        CollectionAssert.Contains(before, "  AXButton '+'");
        Assert.IsTrue(pressed, "the press was accepted");
        Assert.AreEqual(1, counter!.Count, "the press went through the click path");
        CollectionAssert.Contains(after, "  AXStaticText '' = Clicked 1 times");
    }

    // ---- The Accessibility API, from another process ----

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
