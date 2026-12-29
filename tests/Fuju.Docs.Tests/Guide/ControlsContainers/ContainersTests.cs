using Fuju;
using Fuju.Platform;
using Fuju.Testing;

namespace ControlsContainers.Tests;

[TestClass]
public sealed class ContainersTests
{
    [TestMethod]
    public void EveryExampleRuns()
    {
        using (var ui = UITest.Mount(() => new LongPage(), new Size(400, 300)))
            ui.Click(ui.FindByText("Go to the end"));

        var place = new Signal<Point>(new Point(0, 500));
        using (var ui = UITest.Mount(() => new Article(place), new Size(400, 300)))
        {
            ScrollViewNode page = ui.Find<ScrollViewNode>();
            Assert.AreEqual(500, page.ScrollOffset.Y);
            page.ScrollBy(0, 100);
            ui.RunUntilIdle();
            Assert.AreEqual(600, place.Value.Y);
        }

        using (var ui = UITest.Mount(() => new Settings()))
        {
            ui.Click(ui.FindByText("Click"));
            ui.Click(ui.FindByText("Advanced"));
            Assert.IsEmpty(ui.FindAll<ClickCounter>());
        }

        using (var ui = UITest.Mount(() => new Documents()))
        {
            ui.Click(ui.Find<KeyedTabViewNode<Document, int>>().AddButton!);
            Assert.HasCount(3, ui.Find<Documents>().Open);
        }

        using (var ui = UITest.Mount(() => new Reports(), new Size(600, 300)))
        {
            ui.Click(ui.FindByText("Refresh"));
            Assert.AreEqual(1, ui.Find<Reports>().Refreshes);
        }

        using (var ui = UITest.Mount(() => new TwoStrips(), new Size(800, 300)))
        {
            Rect budget = ui.FindByText("Budget").BoundsInWindow;
            ui.Drag(ui.FindByText("Notes"), new Point(budget.X, budget.Y));
            TwoStrips strips = ui.Find<TwoStrips>();
            CollectionAssert.AreEqual(new[] { "Notes", "Budget" }, strips.Right.Select(d => d.Name).ToArray());
            CollectionAssert.AreEqual(new[] { "Plans" }, strips.Left.Select(d => d.Name).ToArray());
        }

        using (var ui = UITest.Mount(() => new Browser(), new Size(600, 300)))
        {
            ui.Tab();
            ui.Drag(ui.FocusedNode!, new Point(300, 150));
            Assert.AreEqual(300f, ui.Find<Browser>().SidebarWidth, 1f);
        }

        using (var ui = UITest.Mount(() => new Workbench(), new Size(600, 300)))
        {
            ui.Tab();
            ui.Press(Key.FromNamed(NamedKey.End));
            Assert.AreEqual(300f, ui.Find<Workbench>().ToolsWidth);
        }

        using (var ui = UITest.Mount(() => new Contacts(["Alice", "Zoe"]), new Size(400, 300)))
            ui.Click(ui.FindByText("Jump to Zoe"));

        using (var ui = UITest.Mount(() => new Steps(), new Size(400, 300)))
        {
            ui.Click(ui.FindByText("Next"));
            Assert.AreEqual(300f, ui.Find<ScrollViewNode>().ScrollOffset.X);
        }

        using (var ui = UITest.Mount(() => new Options()))
        {
            ui.Click(ui.FindByText("Advanced options"));
            ui.RunAnimations();
            ui.Click(ui.FindByText("Verbose logging"));
            Assert.IsTrue(ui.Find<Options>().Verbose);
        }

        using (var ui = UITest.Mount(() => new Downloads()))
        {
            ui.Click(ui.FindByText("Downloads"));
            ui.RunAnimations();
            ui.Click(ui.FindByText("Add"));
            Assert.IsTrue(ui.FindByText("1 waiting").IsMounted);
        }

        using (var ui = UITest.Mount(() => new Question()))
        {
            ui.Click(ui.FindByText("Can I change my plan later?"));
            ui.RunAnimations();
            Assert.IsTrue(ui.FindByText("Yes, at any time.").IsMounted);
        }

        using (var ui = UITest.Mount(() => new NetworkSettings(), new Size(500, 400)))
        {
            ui.Click(ui.FindByText("DNS servers"));
            ui.RunAnimations();
            ui.Click(ui.FindByText("Add"));
            ui.RunAnimations();
            Assert.IsTrue(ui.FindByText("new.example.com").IsMounted);
        }

        using (var ui = UITest.Mount(() => new MediaLibrary()))
        {
            ui.Click(ui.FindByText("Shared"));
            ui.RunAnimations();
            Assert.AreEqual(2, ui.Find<MediaLibrary>().View);
        }

        using (var ui = UITest.Mount(() => new Channels()))
        {
            ui.Click("random");
            Assert.AreEqual("random", ui.Find<Channels>().Current);
        }

        using (var ui = UITest.Mount(() => new Sidebar()))
        {
            ui.Tab();
            ui.Press(NamedKey.ArrowDown);
            ui.RunAnimations();
            Assert.AreEqual("Drafts", ui.Find<Sidebar>().Current);
        }

        using (var ui = UITest.Mount(() => new DrawerLayout()))
        {
            ui.Click(ui.FindByText("Menu"));
            ui.RunAnimations();
            Assert.IsTrue(ui.Find<DrawerLayout>().PaneOpen);
        }

        using (var ui = UITest.Mount(() => new Mailbox()))
        {
            ui.Find<SplitViewNode>().PaneResizeGrip!.Focus();
            ui.Press(Key.FromNamed(NamedKey.End));
            Assert.AreEqual(400, ui.Find<Mailbox>().PaneWidth);
            ui.Click(ui.FindByText("Folders"));
            ui.RunAnimations();
            Assert.AreEqual(48, ui.Find<SplitViewNode>().PaneLength);
        }

        using (var ui = UITest.Mount(() => new SearchResults()))
        {
            ui.Click(ui.FindByText("12"));
            Assert.AreEqual(11, ui.Find<SearchResults>().PageIndex);
        }

        using (var ui = UITest.Mount(() => new PhotoPager()))
        {
            ui.Find<PipsPagerNode>().Focus();
            ui.Press(Key.FromNamed(NamedKey.End));
            Assert.AreEqual(11, ui.Find<PhotoPager>().Photo);
        }

        using (var ui = UITest.Mount(() => new AnnotatedDirectory(), new Size(340, 220)))
            ui.Click(ui.FindByText("M"));

        using (var ui = UITest.Mount(() => new LibraryToolbar(), new Size(260, 100)))
        {
            ui.Click(ui.FindByRole(Fuju.Accessibility.SemanticRole.Button, "More"));
            ui.Click(ui.FindByText("Select all"));
            ui.RunAnimations();
            Assert.AreEqual(12, ui.Find<LibraryToolbar>().Selected);
        }

        using (var ui = UITest.Mount(() => new PathBar(), new Size(500, 100)))
        {
            ui.Click(ui.FindByText("Home"));
            Assert.HasCount(1, ui.Find<PathBar>().Path);
        }

        using (var ui = UITest.Mount(() => new DetachableDocuments(), new Size(600, 300)))
        {
            try
            {
                Node plans = ui.FindByText("Plans");
                Point start = UITest.CenterOf(plans);
                Point outside = new(start.X, plans.BoundsInWindow.Bottom + 80f);
                ui.Window.Move(start);
                ui.Window.Down(start);
                ui.Window.Move(outside);
                ui.Window.Up(outside);
                ui.RunUntilIdle();
                Assert.HasCount(2, ui.Platform.Windows);
            }
            finally
            {
                for (int i = ui.Platform.Windows.Count - 1; i >= 1; i--)
                {
                    if (!ui.Platform.Windows[i].IsClosed)
                        ui.Platform.Windows[i].Close();
                }
            }
        }

        using (var ui = UITest.Mount(() => new MailApp(), new Size(1200, 400)))
        {
            ui.Click(ui.FindByText("Folders"));
            ui.RunAnimations();
            ui.Click(ui.FindByText("Sent"));
            Assert.AreEqual("sent", ui.Find<MailApp>().Page);
        }

        using (var ui = UITest.Mount(() => new Library(), new Size(1200, 400)))
        {
            ui.Click("mine");
            ui.RunAnimations();
            ui.Click("work");
            Assert.AreEqual("work", ui.Find<Library>().Page);
        }

        using (var ui = UITest.Mount(() => new Team(), new Size(1200, 400)))
        {
            ui.Click(ui.FindByText("Online"));
            Assert.AreEqual("noa", ui.Find<Team>().Current);
        }
    }
}
