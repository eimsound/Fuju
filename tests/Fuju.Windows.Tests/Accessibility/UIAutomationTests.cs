using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using CounterFixture;
using Fuju.Testing;
using Fuju.Windows.Interop;
using Fuju.Windows.Win32;

namespace Fuju.Windows.Tests.Accessibility;

/// <summary>
/// AccessKit's Windows adapter read back by Microsoft's UI Automation client (Windows PowerShell's
/// UIAutomationClient, in another process, as Narrator is): the counter's semantic tree, from Fuju.Testing's platform,
/// answers <c>WM_GETOBJECT</c> for a hidden plain window, so that this runs in session 0, where no swap chain can be
/// created. The client is uia-check.ps1, beside this file.
/// </summary>
[TestClass]
public sealed unsafe class UIAutomationTests
{
    private static Win32Accessibility? s_accessibility;

    [UnmanagedCallersOnly]
    private static nint WindowProcedure(nint window, uint message, nint wParam, nint lParam)
    {
        if (message == User32.WM_GETOBJECT && s_accessibility is { } accessibility && accessibility.TryHandleGetObject(wParam, lParam, out nint result))
            return result;
        return User32.DefWindowProcW(window, message, wParam, lParam);
    }

    private static string Script([CallerFilePath] string path = "") =>
        System.IO.Path.GetFullPath(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path)!, "uia-check.ps1"));

    [TestMethod]
    public void UIAutomationReadsMenusTablesAndTreesAndFollowsUpdates()
    {
        if (!OperatingSystem.IsWindows())
            return;
        int[] rows = Enumerable.Range(0, 2000).ToArray();
        using var ui = UITest.Mount(() => Fuju.UI.Column(
            Fuju.Fluent.FluentUI.Button("File").MenuFlyout(Fuju.UI.MenuFlyoutItem("Save", () => { }), Fuju.UI.ToggleMenuFlyoutItem("Bold", () => true, _ => { })),
            Fuju.Fluent.FluentUI.ComboBox(() => "Two", _ => { }, ["One", "Two"]),
            Fuju.Fluent.FluentUI.CheckBox("Agree", () => false, _ => { }),
            Fuju.Fluent.FluentUI.Slider(() => 30, _ => { }, 0, 100),
            Fuju.UI.TableView(() => rows, r => r, Fuju.UI.TableViewColumn<int>("Number", r => Fuju.UI.Text(r.ToString(System.Globalization.CultureInfo.InvariantCulture)))).Height(120)),
            new Size(400, 500));
        string text = RunClient(ui, "-Expand \"File\"", deliver: true);
        StringAssert.Contains(text, "Button 'File'");
        StringAssert.Contains(text, "CheckBox 'Agree'");
        StringAssert.Contains(text, "toggle=Off");
        StringAssert.Contains(text, "range=30");
        StringAssert.Contains(text, "ComboBox");
        StringAssert.Contains(text, "DataGrid");
        int after = text.IndexOf("== tree after", StringComparison.Ordinal);
        Assert.IsGreaterThan(0, after, text);
        StringAssert.Contains(text[after..], "MenuItem 'Save'", "the menu the invoke opened arrived through AccessKit's update");
    }

    [TestMethod]
    public void UIAutomationReadsTheCounterAndInvokesItsButton()
    {
        if (!OperatingSystem.IsWindows())
            return;
        using var ui = UITest.Mount(() => new Counter());
        Counter counter = (Counter)ui.Root;
        string text = RunClient(ui, "-Invoke \"+\"", deliver: false);
        StringAssert.Contains(text, "Button '+'");
        StringAssert.Contains(text, "Button '-'");
        StringAssert.Contains(text, "Text 'Clicked 0 times'");
        StringAssert.Contains(text, "invoked '+'");
        Assert.AreEqual(1, counter.Count, "UI Automation's Invoke went through the click path.");
    }

    /// <summary>
    /// Answers UI Automation for the mounted content through a hidden window, runs the client with its action arguments
    /// (<paramref name="actions"/>: <c>-Invoke</c>, <c>-Expand</c>) while pumping the window's messages, and returns what it printed. With
    /// <paramref name="deliver"/> the tree's changes go to AccessKit's adapter, as on a real window.
    /// </summary>
    private static string RunClient(UITest ui, string actions, bool deliver)
    {
        string script = Script();
        if (!File.Exists(script))
            Assert.Inconclusive("The UI Automation script is not where the source says: " + script);
        Fuju.Platform.AccessibilityTree tree = ui.Window.Accessibility!.Tree;
        fixed (char* name = "FujuUIAutomationTest")
        fixed (char* title = "Test")
        {
            var windowClass = new WNDCLASSEXW
            {
                Size = (uint)sizeof(WNDCLASSEXW),
                WndProc = &WindowProcedure,
                ClassName = name,
            };
            User32.RegisterClassExW(&windowClass);
            nint hwnd = User32.CreateWindowExW(0, name, title, 0x00CF0000 /* WS_OVERLAPPEDWINDOW */, 0, 0, 300, 200, 0, 0, 0, null);
            Assert.AreNotEqual((nint)0, hwnd);
            s_accessibility = new Win32Accessibility(null, hwnd, focused: false, scale: 1, tree);
            if (deliver)
                ui.Window.Accessibility.Delivery = _ => s_accessibility?.TreeChanged();
            try
            {
                var start = new ProcessStartInfo("powershell.exe", $"-NoProfile -ExecutionPolicy Bypass -File \"{script}\" -Handle {hwnd} {actions}")
                {
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                };
                using Process client = Process.Start(start)!;
                Task<string> output = client.StandardOutput.ReadToEndAsync();
                Task<string> error = client.StandardError.ReadToEndAsync();
                var deadline = Stopwatch.StartNew();
                MSG message;
                while (!client.HasExited && deadline.Elapsed < TimeSpan.FromSeconds(60))
                {
                    // The window's thread answers UI Automation (WM_GETOBJECT, and its calls on the providers); the actions
                    // AccessKit receives are posted to the test platform and run here, with the frames they cause.
                    while (User32.PeekMessageW(&message, 0, 0, 0, 1) != 0)
                        User32.DispatchMessageW(&message);
                    ui.Platform.DrainPosted();
                    for (int i = 0; i < ui.Platform.Windows.Count; i++)
                        ui.Platform.Windows[i].Frame();
                    Thread.Sleep(5);
                }

                ui.Platform.DrainPosted();
                ui.RunUntilIdle();
                string text = output.Result;
                Console.WriteLine(text + error.Result);
                return text;
            }
            finally
            {
                ui.Window.Accessibility.Delivery = null;
                s_accessibility.Dispose();
                s_accessibility = null;
                User32.DestroyWindow(hwnd);
            }
        }
    }
}
