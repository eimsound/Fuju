using System.Globalization;
using Fuju.Accessibility;
using Fuju.Testing;
using Gallery;

namespace Gallery.Tests;

/// <summary>
/// The checks every page of the registry gets, so that a new page is covered without a new test: it mounts, it lays
/// out without overlap or cut text in light, dark, high contrast and right to left, every control on it responds, and
/// a frame of it in the steady state allocates nothing.
/// </summary>
[TestClass]
public sealed class EveryPageTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void TheRegistryHasPagesWithUniqueIdentifiers()
    {
        Assert.IsGreaterThan(3, PageRegistry.All.Length);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (PageInfo page in PageRegistry.All)
            Assert.IsTrue(ids.Add(page.Id), "Two pages have the identifier " + page.Id);
    }

    [TestMethod]
    [DataRow(Environment.Light)]
    [DataRow(Environment.Dark)]
    [DataRow(Environment.HighContrast)]
    [DataRow(Environment.RightToLeft)]
    public void EveryPageMountsAndLaysOutCleanly(Environment environment)
    {
        (UITest ui, AppState state) = GalleryHarness.Mount(environment);
        using (ui)
        {
            var failures = new List<string>();
            foreach (PageInfo page in PageRegistry.All)
            {
                try
                {
                    GalleryHarness.Show(ui, state, page.Id);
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
        (UITest ui, AppState state)? session = GalleryHarness.Mount();
        try
        {
            foreach (PageInfo page in PageRegistry.All)
            {
                session ??= GalleryHarness.Mount();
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
                                for (int wait = 1; ; wait++)
                                {
                                    ui.AdvanceTime(TimeSpan.FromMilliseconds(Toast.DefaultDurationMilliseconds));
                                    ui.RunUntilIdle();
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
                            ui.RunUntilIdle();
                            ui.AdvanceTime(TimeSpan.FromMilliseconds(350)); // As a user waits for what the click animates (Expand/Collapse up to 333 ms).
                            // Close whatever the click opened, and come back if it navigated.
                            ui.Press(Key.Escape);
                            ui.RunUntilIdle();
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

    [TestMethod]
    public void AFrameOfEveryPageInTheSteadyStateAllocatesNothing()
    {
        var failures = new List<string>();
        (UITest ui, AppState state) = GalleryHarness.Mount();
        using (ui)
        {
            foreach (PageInfo page in PageRegistry.All)
            {
                GalleryHarness.Show(ui, state, page.Id);
                // The steady state: wait deterministically for any mount-time async work or images on this page.
                if (page.Id == "async")
                {
                    ui.RunUntil(() =>
                        ui.TryFind(n => n is TextNode t && t.Content.StartsWith("Loaded at ", StringComparison.Ordinal)) is not null &&
                        ui.TryFind(n => n is TextNode t && t.Content == "16 found") is not null);
                }
                else
                {
                    ui.RunUntilIdle();
                }

                if (ui.FindAll<ImageNode>().Exists(static img => img.LoadState == ImageLoadState.Loading))
                    ui.RunUntil(() => ui.FindAll<ImageNode>().TrueForAll(static img => img.LoadState is ImageLoadState.Loaded or ImageLoadState.Failed));
                // Each round moves the pointer over the page's title, over something inside the page's content (the first
                // example, or the content itself) and over the page's navigation item, each a hover change and a repaint,
                // scrolls the page a few pixels down and back (a replay of moved content), and runs frames in between, in
                // which whatever the page animates advances.
                Node a = ui.FindByTestId("page-title");
                Node b = ui.FindByTestId("nav:" + page.Id);
                Node scroller = ui.FindByTestId("page:" + page.Id);
                Node content = ((PageView)scroller.Parent!).Content;
                Node inside = FirstExample(content) ?? content;
                GalleryHarness.Reveal(ui, b);
                void Round()
                {
                    ui.Hover(a);
                    ui.Window.Frame();
                    ui.Window.Move(InsideTop(inside));
                    ui.Window.Frame();
                    ui.Scroll(scroller, 0, 4);
                    ui.Window.Frame();
                    ui.Scroll(scroller, 0, -4);
                    ui.Window.Frame();
                    ui.Hover(b);
                    ui.Window.Frame();
                }

                // Warm every call site (the progress page animates its ring through a full cycle before reaching steady state).
                int warmup = page.Id == "progress" ? 12 : 3;
                for (int i = 0; i < warmup; i++)
                    Round();

                int frames = ui.Window.FramesDelivered;
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 5; i++)
                    Round();
                long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
                Assert.IsGreaterThan(10, ui.Window.FramesDelivered - frames, page.Id + ": the rounds delivered frames");
                TestContext.WriteLine(page.Id + ": " + bytes.ToString(CultureInfo.InvariantCulture) + " bytes in 5 rounds");
                if (bytes != 0)
                    failures.Add(page.Id + ": " + bytes.ToString(CultureInfo.InvariantCulture) + " bytes");
            }
        }

        Assert.IsEmpty(failures, string.Join("; ", failures));
    }

    /// <summary>A point inside a node near its top start corner, kept inside the window.</summary>
    private static Point InsideTop(Node node)
    {
        Rect bounds = UITest.BoundsOf(node);
        return new Point(bounds.X + Math.Min(24, bounds.Width / 2), Math.Min(bounds.Y + 24, GalleryHarness.WindowSize.Height - 8));
    }

    /// <summary>The first example card in a page's content, or <see langword="null"/>.</summary>
    private static Node? FirstExample(Node node)
    {
        if (node.TestIdentifier is { } id && id.Contains('-', StringComparison.Ordinal) && node.Children.Length > 0)
            return node;
        foreach (Node child in node.Children)
        {
            if (FirstExample(child) is { } found)
                return found;
        }

        return null;
    }
}
