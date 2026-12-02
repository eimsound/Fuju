using Fuju;
using Fuju.Platform;
using Fuju.Testing;

namespace ControlsContainers.Tests;

[TestClass]
public sealed class ContainersTests
{
    [TestMethod]
    public void TheButtonsScrollToTheEndAndBack()
    {
        using var ui = UITest.Mount(() => new LongPage(), new Size(400, 300));
        ScrollViewNode scroll = ui.Find<ScrollViewNode>();

        ui.Click(ui.FindByText("Go to the end"));
        Assert.AreEqual(scroll.MaxScrollOffset.Y, scroll.ScrollOffset.Y, "the last line is brought into view");

        ui.Click(ui.FindByText("Back to the top"));
        Assert.IsTrue(scroll.IsScrollAnimating, "the way back glides");
        ui.RunAnimations();
        Assert.AreEqual(0f, scroll.ScrollOffset.Y, 0.01f);
    }

    [TestMethod]
    public void ScrollBarsFollowTheSystemsAlwaysShowSetting()
    {
        using var ui = UITest.Mount(() => new LongPage(), new Size(400, 300));
        ScrollViewNode scroll = ui.Find<ScrollViewNode>();
        Assert.IsFalse(scroll.VerticalBar!.IsAlwaysShown, "bars hide by default");

        ui.Appearance = ui.Appearance with { ScrollBars = ScrollBarMode.AlwaysShown };
        ui.RunUntilIdle();
        Assert.IsTrue(scroll.VerticalBar.IsAlwaysShown, "the user's setting keeps them shown");
    }

    [TestMethod]
    public void AnUnselectedTabsContentIsDestroyedAndBuiltAgain()
    {
        using var ui = UITest.Mount(() => new Settings());
        ui.Click(ui.FindByText("Click"));
        ui.FindByText("Clicked 1 times");

        ui.Click(ui.FindByText("Advanced"));
        ui.FindByText("Advanced settings");
        Assert.IsEmpty(ui.FindAll<ClickCounter>(), "the General page is gone");

        ui.Click(ui.FindByText("General"));
        ui.FindByText("Clicked 0 times");
    }

    [TestMethod]
    public void KeyedTabsAddAndCloseThroughTheApplicationsList()
    {
        using var ui = UITest.Mount(() => new Documents());
        Documents documents = ui.Find<Documents>();
        ui.FindByText("Editing Notes");

        ui.Click(ui.Find<KeyedTabViewNode<Document, int>>().AddButton!);
        Assert.HasCount(3, documents.Open);
        ui.FindByText("Editing Untitled");

        // Control+F4 asks to close the selected tab; the tab at its index (here the new last one) is then selected.
        ui.Press(Key.FromNamed(NamedKey.F4), KeyModifiers.Control);
        Assert.HasCount(2, documents.Open);
        Assert.AreEqual(2, documents.SelectedId);
        ui.FindByText("Editing Plans");
    }

    [TestMethod]
    public void ADraggedTabIsMovedInTheApplicationsList()
    {
        using var ui = UITest.Mount(() => new Documents());
        Documents documents = ui.Find<Documents>();

        ui.Drag(ui.FindByText("Plans"), ui.FindByText("Notes"));
        Assert.AreEqual("Plans", documents.Open[0].Name, "dropped on the first tab, it moves there");
    }

    [TestMethod]
    public void ClosingTheSelectedTabAfterADragSelectsItsNeighbour()
    {
        using var ui = UITest.Mount(() => new Documents());
        Documents documents = ui.Find<Documents>();
        ui.Click(ui.FindByText("Plans"));
        ui.Drag(ui.FindByText("Plans"), ui.FindByText("Notes"));

        ui.Press(Key.FromNamed(NamedKey.F4), KeyModifiers.Control);
        Assert.HasCount(1, documents.Open);
        Assert.AreEqual(1, documents.SelectedId, "the component's Close selects the tab now at the closed one's index");
        ui.FindByText("Editing Notes");
    }

    [TestMethod]
    public void TheDividerMovesWithTheKeyboardAndKeepsItsMinimums()
    {
        using var ui = UITest.Mount(() => new Browser(), new Size(600, 300));
        Browser browser = ui.Find<Browser>();

        ui.Tab();
        ui.Press(Key.FromNamed(NamedKey.ArrowRight));
        Assert.AreEqual(208f, browser.SidebarWidth, "an arrow moves it 8 px");

        ui.Press(Key.FromNamed(NamedKey.Home));
        Assert.AreEqual(120f, browser.SidebarWidth, "Home goes to the start pane's minimum");
    }

    [TestMethod]
    public void DraggingTheDividerStopsAtTheMinimums()
    {
        using var ui = UITest.Mount(() => new Browser(), new Size(600, 300));
        Browser browser = ui.Find<Browser>();
        ui.Tab();
        Node divider = ui.FocusedNode!;

        ui.Drag(divider, new Point(300, 150));
        Assert.AreEqual(300f, browser.SidebarWidth, 1f);

        ui.Drag(divider, new Point(10, 150));
        Assert.AreEqual(120f, browser.SidebarWidth, "the start pane's minimum");

        ui.Drag(divider, new Point(590, 150));
        Assert.IsLessThanOrEqualTo(400f, browser.SidebarWidth, "the end pane keeps its 200 px");
    }

    [TestMethod]
    public void TheListJumpsToAnItemByKey()
    {
        var names = new List<string>();
        for (int i = 0; i < 999; i++)
            names.Add($"Name {i:D3}");
        names.Add("Zoe");
        using var ui = UITest.Mount(() => new Contacts(names), new Size(400, 300));
        Assert.IsEmpty(ui.FindAll<TextNode>().FindAll(t => t.Content == "Zoe"), "not created while far out of view");

        ui.Click(ui.FindByText("Jump to Zoe"));
        ui.FindByText("Zoe");
        Assert.AreEqual(999, ui.Find<ListNode<string, string>>().LastVisibleIndex);
    }

    [TestMethod]
    public void TheExpandersContentIsCreatedWhenItFirstOpens()
    {
        using var ui = UITest.Mount(() => new Options());
        Assert.IsEmpty(ui.FindAllContainingText("Verbose logging"));

        ui.Click(ui.FindByText("Advanced options"));
        ui.RunAnimations(); // The content slides out from behind the header.
        ui.Click(ui.FindByText("Verbose logging"));
        Assert.IsTrue(ui.Find<Options>().Verbose);
    }

    [TestMethod]
    public void SelectorBarSwitchesViews()
    {
        using var ui = UITest.Mount(() => new MediaLibrary());
        Assert.IsNotNull(ui.FindByText("Showing all files"));

        ui.Click(ui.FindByText("Shared"));
        ui.RunAnimations();
        Assert.AreEqual(2, ui.Find<MediaLibrary>().View);
        Assert.IsNotNull(ui.FindByText("Showing shared files"));
    }

    [TestMethod]
    public void SplitViewTogglesPaneAndUpdatesContent()
    {
        using var ui = UITest.Mount(() => new DrawerLayout());
        Assert.IsFalse(ui.Find<DrawerLayout>().PaneOpen);

        ui.Click(ui.FindByText("Menu"));
        ui.RunAnimations();
        Assert.IsTrue(ui.Find<DrawerLayout>().PaneOpen);

        ui.Click(ui.FindByText("Close"));
        ui.RunAnimations();
        Assert.IsFalse(ui.Find<DrawerLayout>().PaneOpen);
    }

    [TestMethod]
    public void PagerControlNavigatesPages()
    {
        using var ui = UITest.Mount(() => new SearchResults());
        Assert.IsNotNull(ui.FindByText("Page 1 of 12"));

        ui.Click(ui.FindByText("12"));
        Assert.AreEqual(11, ui.Find<SearchResults>().PageIndex);
        Assert.IsNotNull(ui.FindByText("Page 12 of 12"));
    }

    [TestMethod]
    public void AnnotatedScrollBarJumpsScrollerToSectionLabel()
    {
        using var ui = UITest.Mount(() => new AnnotatedDirectory(), new Size(340, 220));
        ScrollViewNode scroller = ui.Find<ScrollViewNode>();

        ui.Click(ui.FindByText("M"));
        Assert.AreEqual(400f, scroller.ScrollOffset.Y, 0.5f);
    }

    [TestMethod]
    public void DraggingAKeyedTabOutOpensANewWindow()
    {
        using var ui = UITest.Mount(() => new DetachableDocuments(), new Size(600, 300));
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
            Assert.AreEqual("Plans", ui.Platform.Windows[1].Title);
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
}
