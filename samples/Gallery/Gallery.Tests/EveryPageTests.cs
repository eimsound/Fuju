using System.Globalization;
using Fuju.Accessibility;
using Fuju.Testing;
using Gallery;

namespace Gallery.Tests;

/// <summary>
/// The checks every page of the registry gets, so that a new page is covered without a new test: it mounts, it lays
/// out without overlap or cut text in light, dark, high contrast and right to left, it passes its audit (a test
/// identifier on one node, every control named), and every control on it responds.
/// </summary>
[TestClass]
public sealed class EveryPageTests
{
    // Page sweeps inspect the settled controls. Step across animations in 50 ms frames.
    private static readonly TimeSpan FrameInterval = TimeSpan.FromMilliseconds(50);

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(Environment.Light)]
    [DataRow(Environment.Dark)]
    [DataRow(Environment.HighContrast)]
    [DataRow(Environment.RightToLeft)]
    public void EveryPageMountsAndLaysOutCleanly(Environment environment)
    {
        (UITest ui, AppState state) = GalleryHarness.Mount(environment, frameInterval: FrameInterval);
        using (ui)
        {
            var failures = new List<string>();
            foreach (PageInfo page in PageRegistry.All)
            {
                try
                {
                    GalleryHarness.Show(ui, state, page.Id);
                    ui.Audit();
                    Node content = GalleryHarness.PageContent(ui, page.Id);
                    foreach (string problem in GalleryHarness.LayoutProblems(ui, content))
                        failures.Add(page.Id + ": " + problem);
                }
                catch (Exception exception)
                {
                    failures.Add(page.Id + ": threw " + exception);
                }
            }

            foreach (string failure in failures)
                TestContext.WriteLine(failure);
            Assert.IsEmpty(failures, failures.Count.ToString(CultureInfo.InvariantCulture) + " problems; the first: " + (failures.Count > 0 ? failures[0] : ""));
        }
    }

    [TestMethod]
    public void EveryControlOnEveryPageResponds()
    {
        var failures = new List<string>();
        int clicked = 0;
        (UITest ui, AppState state)? session = GalleryHarness.Mount(frameInterval: FrameInterval);
        try
        {
            foreach (PageInfo page in PageRegistry.All)
            {
                session ??= GalleryHarness.Mount(frameInterval: FrameInterval);
                (UITest ui, AppState state) = session.Value;
                bool resetAfter = page.Id is "settings" or "navigation" or "themes" or "direction";
                try
                {
                    GalleryHarness.Show(ui, state, page.Id);
                    Node content = GalleryHarness.PageContent(ui, page.Id);
                    // The targets are read again after every click: a click can open a dialog, navigate or rebuild part
                    // of the page, and elements read before it are then stale. Each is clicked with the pointer, after
                    // being scrolled into view, as a user would.
                    int count = GalleryHarness.Clickables(ui, content).Count;
                    for (int index = 0; index < count; index++)
                    {
                        List<AccessibleElement> targets = GalleryHarness.Clickables(ui, GalleryHarness.PageContent(ui, page.Id));
                        if (index >= targets.Count)
                            break;
                        AccessibleElement target = targets[index];
                        if (!ResponsesAreSafe(page.Id, target))
                            continue;
                        if (target.Node is not { IsMounted: true } node || !node.IsVisible)
                            continue;
                        try
                        {
                            GalleryHarness.Reveal(ui, node);
                            Rect bounds = UITest.BoundsOf(node);
                            if (bounds.Width <= 0 || bounds.Height <= 0)
                                continue;
                            try
                            {
                                ui.Click(node);
                            }
                            catch (UITestException covered) when (covered.Message.Contains("covered", StringComparison.Ordinal) && target.Role == SemanticRole.Link)
                            {
                                // A link that wraps onto two lines has a box whose centre lies on the text between its two
                                // parts: act as an assistive technology would.
                                TestContext.WriteLine(page.Id + ": link " + target.Name + " clicked through its accessible action: " + covered.Message);
                                Assert.IsTrue(ui.PerformAccessibilityAction(target, SemanticAction.Click), "Not handled: " + target.Name);
                            }
                            catch (UITestException covered) when (covered.Message.Contains("covered", StringComparison.Ordinal))
                            {
                                // Toasts raised by earlier clicks on the page lie over it (four at a time, the rest
                                // waiting their turn): wait until they have gone, as a user would, then click again.
                                TestContext.WriteLine(page.Id + ": " + (target.Name ?? target.TestId) + " clicked once the toasts had gone: " + covered.Message);
                                // A toast stays while the pointer is over it: the pointer moves away first.
                                ui.Window.Move(new Point(1, 1));
                                for (int wait = 1; ; wait++)
                                {
                                    ui.AdvanceTime(TimeSpan.FromMilliseconds(Toast.DefaultDurationMilliseconds));
                                    GalleryHarness.Reveal(ui, node);
                                    try
                                    {
                                        ui.Click(node);
                                        break;
                                    }
                                    catch (UITestException) when (wait < 8)
                                    {
                                    }
                                }
                            }

                            clicked++;
                            ui.AdvanceTime(TimeSpan.FromMilliseconds(350)); // As a user waits for what the click animates (Expand/Collapse up to 333 ms).
                            // An example that hides the window shows it again by itself. Nothing in it is laid out or clicked before that.
                            ui.RunUntil(() => ui.Window.IsVisible);
                            // Close whatever the click opened, and come back if it navigated.
                            ui.Press(Key.Escape);
                            if (state.CurrentPage != page.Id)
                                GalleryHarness.Show(ui, state, page.Id);
                        }
                        catch (NotSupportedException) when (GalleryHarness.ImageDecoder is null)
                        {
                            // Loading an image on a test platform without a decoder (Windows decodes with WIC in the
                            // application only): the control responded, the platform cannot do the rest.
                            clicked++;
                        }
                        catch (Exception exception)
                        {
                            failures.Add(page.Id + ": clicking " + (target.Name ?? target.TestId ?? "?") + " threw " + exception.Message);
                        }
                    }
                }
                catch (Exception exception)
                {
                    failures.Add(page.Id + ": threw " + exception);
                    resetAfter = true;
                }

                if (resetAfter)
                {
                    session.Value.ui.Dispose();
                    session = null;
                }
            }
        }
        finally
        {
            session?.ui.Dispose();
        }

        foreach (string failure in failures)
            TestContext.WriteLine(failure);
        TestContext.WriteLine("clicked " + clicked.ToString(CultureInfo.InvariantCulture) + " controls");
        Assert.IsEmpty(failures, failures.Count > 0 ? failures[0] : "");
        Assert.IsGreaterThan(0, clicked, "The traversal must reach interactive controls.");
    }

    /// <summary>Controls the generic click pass leaves alone: they quit or would wait for the system.</summary>
    // Quitting ends the application (UITest.Run tests it); the Dock switch (inside "tray-icon-dock") sets
    // App.Current.ShowsInDock, and a mounted tree has no running application.
    private static bool ResponsesAreSafe(string page, AccessibleElement element)
    {
        if (element.TestId is "caption-close" or "settings-quit")
            return false;
        for (Node? node = element.Node; node is not null; node = node.Parent)
        {
            if (node.TestIdentifier == "tray-icon-dock")
                return false;
        }

        return true;
    }
}
