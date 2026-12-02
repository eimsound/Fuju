using Fuju.Testing;
using Fuju.Theming;
using Gallery;

namespace Gallery.Tests;

/// <summary>The gallery's own shell: search, back, the pane, the settings and what they change.</summary>
[TestClass]
public sealed class ShellTests
{
    [TestMethod]
    public void SearchListsMatchingPagesAndEnterOpensTheFirst()
    {
        (UITest ui, AppState state) = GalleryHarness.Mount();
        using (ui)
        {
            ui.Type(ui.FindByTestId("search"), "toggle");
            ui.RunUntilIdle();
            Assert.IsNotNull(ui.TryFind(n => n.TestIdentifier == "search-results"));
            Assert.IsNotNull(ui.TryFind(n => n.TestIdentifier == "nav:toggle-switch"));
            Assert.IsNull(ui.TryFind(n => n.TestIdentifier == "nav:table"), "a page that does not match is not listed");
            ui.Press(Key.Enter);
            ui.RunUntilIdle();
            Assert.AreEqual("buttons", state.CurrentPage, "the first match in navigation order (the toggle buttons on the Buttons page)");
            Assert.AreEqual("", state.Search, "opening a result clears the search");
        }
    }

    [TestMethod]
    public void OnAPhoneASearchShowsItsResultsAndALongTitleWraps()
    {
        (UITest ui, AppState state) = GalleryHarness.Mount(size: new Size(400, 860));
        using (ui)
        {
            ui.Type(ui.FindByTestId("search"), "menus");
            ui.RunUntilIdle();
            ui.AdvanceTime(TimeSpan.FromSeconds(1)); // The pane slides in.
            ui.Click(ui.FindByTestId("nav:menus")); // Throws unless the pane with the results has opened over the page.
            ui.RunUntilIdle();
            Assert.AreEqual("menus", state.CurrentPage);

            Rect title = ui.FindByTestId("page-title").BoundsInWindow;
            Assert.IsLessThanOrEqualTo(400f, title.Right, "the title stays inside the window: " + title);
            Assert.IsGreaterThan(60f, title.Height, "on two lines: " + title);
        }
    }

    [TestMethod]
    public void EscapeClearsTheSearchAndTheShortcutFocusesIt()
    {
        (UITest ui, AppState state) = GalleryHarness.Mount();
        using (ui)
        {
            Assert.IsTrue(ui.PressShortcut(Key.FromCodePoint('f')));
            ui.RunUntilIdle();
            Assert.AreEqual(ui.FindByTestId("search"), ui.FocusedNode);
            ui.Type("grid");
            ui.RunUntilIdle();
            Assert.AreEqual("grid", state.Search);
            ui.Press(Key.Escape);
            ui.RunUntilIdle();
            Assert.AreEqual("", state.Search);
            Assert.IsNull(ui.TryFind(n => n.TestIdentifier == "search-results"));
        }
    }

    [TestMethod]
    public void BackReturnsToThePreviousPages()
    {
        (UITest ui, AppState state) = GalleryHarness.Mount();
        using (ui)
        {
            Assert.IsFalse(ui.FindByTestId("back").IsEnabled || state.CanGoBack);
            ui.Click(ui.FindByTestId("nav:buttons"));
            ui.Click(ui.FindByTestId("nav:slider"));
            Assert.AreEqual("slider", state.CurrentPage);
            ui.Click(ui.FindByTestId("back"));
            ui.RunUntilIdle();
            Assert.AreEqual("buttons", state.CurrentPage);
            ui.Click(ui.FindByTestId("back"));
            ui.RunUntilIdle();
            Assert.AreEqual("home", state.CurrentPage);
            Assert.IsFalse(state.CanGoBack);
        }
    }

    [TestMethod]
    public void ThePaneTogglesToIconsOnlyAndBackWithAnimation()
    {
        (UITest ui, AppState state) = GalleryHarness.Mount();
        using (ui)
        {
            Node pane = ui.FindByTestId("navigation");
            Assert.AreEqual(GalleryTokens.PaneWidth, UITest.BoundsOf(pane).Width, 0.5f);
            ui.Click(ui.FindByTestId("pane-toggle"));
            ui.AdvanceTime(TimeSpan.FromMilliseconds(48));
            float midway = UITest.BoundsOf(pane).Width;
            Assert.IsTrue(midway < GalleryTokens.PaneWidth - 1 && midway > GalleryTokens.CompactPaneWidth + 1, "the width moves through the frames: " + midway);
            ui.RunAnimations();
            Assert.AreEqual(GalleryTokens.CompactPaneWidth, UITest.BoundsOf(pane).Width, 0.5f);
            Assert.IsFalse(state.Settings.PaneOpen);
            Assert.IsFalse(ui.FindByTestId("nav:buttons").Children[0].Children[1].IsVisible, "titles hide in the compact pane");
            foreach (string problem in GalleryHarness.LayoutProblems(ui, pane))
                Assert.Fail(problem);
            ui.Click(ui.FindByTestId("pane-toggle"));
            ui.RunAnimations();
            Assert.AreEqual(GalleryTokens.PaneWidth, UITest.BoundsOf(pane).Width, 0.5f);
        }
    }

    [TestMethod]
    public void SettingsChangeTheThemeAndSurviveARestart()
    {
        Dictionary<string, string> stored;
        (UITest first, AppState state) = GalleryHarness.Mount();
        using (UITest ui = first)
        {
            state.Navigate("settings");
            ui.RunUntilIdle();
            Node theme = ui.FindByTestId("settings-theme");
            ui.Click(ui.FindAll(n => n.Parent is not null && Inside(n, theme) && n is TextNode t && t.Content == "Dark")[0]);
            ui.RunUntilIdle();
            Assert.AreEqual(ThemeVariant.Dark, ui.Theme.Variant);
            Node direction = ui.FindByTestId("settings-direction");
            ui.Click(ui.FindAll(n => Inside(n, direction) && n is TextNode t && t.Content == "Right to left")[0]);
            ui.RunUntilIdle();
            Assert.IsGreaterThan(UITest.BoundsOf(ui.FindByTestId("page-host")).X, UITest.BoundsOf(ui.FindByTestId("navigation")).X, "the pane moves to the right");
            Assert.AreEqual(LayoutDirection.RightToLeft, ui.Host.AppWindow.Direction, "the setting is the window's direction");
            stored = new Dictionary<string, string>(ui.Platform.Settings); // What the system would keep between runs.
        }

        // The next run reads what the first stored (AppSettings, through the platform).
        AppState restarted = null!;
        using (UITest ui = UITest.Mount(() => new GalleryShell(restarted = GalleryHarness.NewState()), GalleryHarness.WindowSize,
            new TestOptions { Settings = stored }))
        {
            Assert.AreEqual(ThemeMode.Dark, restarted.Settings.Theme);
            Assert.AreEqual(LayoutDirection.RightToLeft, restarted.Settings.Direction);
            Assert.AreEqual("settings", restarted.CurrentPage, "the last page is remembered");

            restarted.Settings.Reset();
            ui.RunUntilIdle();
            Assert.AreEqual(ThemeMode.System, restarted.Settings.Theme);
            Assert.AreEqual(ThemeMode.System, AppTheme.Mode);
            Assert.IsFalse(ui.Platform.Settings.ContainsKey("theme"), "a reset forgets the stored value");
        }
    }

    [TestMethod]
    public void ANestedExpanderCanBeOpenedOnceItsParentHasOpened()
    {
        (UITest ui, AppState state) = GalleryHarness.Mount();
        using (ui)
        {
            GalleryHarness.Show(ui, state, "expander");
            Node card = ui.FindByTestId("expander-nested");
            ui.Click(ui.FindAll(n => Inside(n, card) && n is TextNode t && t.Content == "Advanced")[0]);
            ui.RunAnimations();
            TextNode network = ui.FindAll(n => Inside(n, card) && n is TextNode t && t.Content == "Network").Cast<TextNode>().First();
            ui.Click(network);
            ui.RunAnimations();
            Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Content == "Proxy, timeouts and retries."));
        }
    }

    [TestMethod]
    public void NavigationPillStretchesDownwardThenSettlesAndMovesUpward()
    {
        (UITest ui, AppState state) = GalleryHarness.Mount();
        using (ui)
        {
            NavigationPane pane = ui.Find<NavigationPane>();
            Rect initial = pane.CurrentPillRect ?? throw new AssertFailedException("Expected initial pill rect.");
            Assert.IsFalse(pane.IsPillAnimating);
            Assert.AreEqual(16f, initial.Height, 0.05f);

            ui.Click(ui.FindByTestId("nav:slider"));
            ui.AdvanceTime(TimeSpan.FromMilliseconds(96));
            Assert.IsTrue(pane.IsPillAnimating, "pill should animate downward");
            Rect stretchedDown = pane.CurrentPillRect!.Value;
            Assert.IsTrue(stretchedDown.Height > 16.5f, $"expected stretched pill (> 16.5), got {stretchedDown.Height}");

            ui.RunAnimations();
            Assert.IsFalse(pane.IsPillAnimating);
            Assert.AreEqual("slider", state.CurrentPage);
            Rect settledDown = pane.CurrentPillRect!.Value;
            Assert.AreEqual(16f, settledDown.Height, 0.05f);
            Assert.IsTrue(settledDown.Y > initial.Y);

            ui.Click(ui.FindByTestId("nav:buttons"));
            ui.AdvanceTime(TimeSpan.FromMilliseconds(96));
            Assert.IsTrue(pane.IsPillAnimating, "pill should animate upward");
            Rect stretchedUp = pane.CurrentPillRect!.Value;
            Assert.IsTrue(stretchedUp.Height > 16.5f, $"expected upward stretched pill (> 16.5), got {stretchedUp.Height}");

            ui.RunAnimations();
            Assert.IsFalse(pane.IsPillAnimating);
            Assert.AreEqual("buttons", state.CurrentPage);
            Rect settledUp = pane.CurrentPillRect!.Value;
            Assert.AreEqual(16f, settledUp.Height, 0.05f);
            Assert.IsTrue(settledUp.Y < settledDown.Y);
        }
    }

    [TestMethod]
    public void NavigationPillCrossesSeparatorToSettingsAndBackWithoutLayoutIssues()
    {
        (UITest ui, AppState state) = GalleryHarness.Mount();
        using (ui)
        {
            NavigationPane pane = ui.Find<NavigationPane>();
            Rect homePill = pane.CurrentPillRect!.Value;

            ui.Click(ui.FindByTestId("nav:settings"));
            ui.AdvanceTime(TimeSpan.FromMilliseconds(80));
            Assert.IsTrue(pane.IsPillAnimating);
            Assert.IsTrue(pane.CurrentPillRect!.Value.Height > 16.5f, "expected pill to stretch across separator");

            ui.RunAnimations();
            Assert.IsFalse(pane.IsPillAnimating);
            Assert.AreEqual("settings", state.CurrentPage);
            Rect settingsPill = pane.CurrentPillRect!.Value;
            Assert.AreEqual(16f, settingsPill.Height, 0.05f);
            Assert.IsTrue(settingsPill.Y > homePill.Y);

            ui.Click(ui.FindByTestId("nav:home"));
            ui.RunAnimations();
            Assert.IsFalse(pane.IsPillAnimating);
            Assert.AreEqual(homePill.Y, pane.CurrentPillRect!.Value.Y, 0.05f);
            CollectionAssert.AreEqual(Array.Empty<string>(), GalleryHarness.LayoutProblems(ui, ui.FindByTestId("navigation")));
        }
    }

    [TestMethod]
    public void NavigationPillSnapsWithReducedMotionAndNeverBlocksClicks()
    {
        (UITest ui, AppState state) = GalleryHarness.Mount();
        using (ui)
        {
            AppTheme.ReducesMotion = true;
            NavigationPane pane = ui.Find<NavigationPane>();
            Rect initial = pane.CurrentPillRect!.Value;

            ui.Click(ui.FindByTestId("nav:slider"));
            Assert.IsFalse(pane.IsPillAnimating, "reduced motion must snap pill immediately");
            Rect snapped = pane.CurrentPillRect!.Value;
            Assert.AreEqual(16f, snapped.Height, 0.05f);
            Assert.IsTrue(snapped.Y > initial.Y);

            Node buttons = ui.FindByTestId("nav:buttons");
            Point center = UITest.CenterOf(buttons);
            Point pillEdge = new(center.X - buttons.Bounds.Width * 0.5f + 1.5f, center.Y);
            Node? hit = ui.Host.HitTest(pillEdge);
            Assert.IsNotNull(hit);
            Assert.IsTrue(Inside(hit, buttons), "zero-size pill overlay must not intercept pointer hits");

            ui.Click(buttons);
            Assert.AreEqual("buttons", state.CurrentPage);
        }
    }

    [TestMethod]
    public void NavigationPillFollowsConcurrentScrollDuringAnimationAndAtRest()
    {
        (UITest ui, AppState state) = GalleryHarness.Mount();
        using (ui)
        {
            NavigationPane pane = ui.Find<NavigationPane>();
            Node nav = ui.FindByTestId("navigation");
            ScrollViewNode scroll = (ScrollViewNode)ui.FindAll(n => Inside(n, nav) && n is ScrollViewNode)[0];
            Assert.IsGreaterThan(100f, scroll.MaxScrollOffset.Y, "navigation pane should overflow vertically");

            // Start an animation downward, then scroll the pane up mid-flight.
            Node sliderItem = ui.FindByTestId("nav:slider");
            ui.Click(sliderItem);
            ui.AdvanceTime(TimeSpan.FromMilliseconds(48));
            Assert.IsTrue(pane.IsPillAnimating);
            Rect beforeScroll = pane.CurrentPillRect!.Value;

            scroll.ScrollBy(0, 120);
            ui.AdvanceTime(TimeSpan.FromMilliseconds(16));
            Assert.IsTrue(pane.IsPillAnimating, "scrolling must keep the pill animation running");
            Rect duringScroll = pane.CurrentPillRect!.Value;
            Assert.IsLessThan(beforeScroll.Y - 40f, duringScroll.Y, "pill must move immediately with concurrent scroll instead of staying at pre-scroll Y");

            ui.RunAnimations();
            Assert.IsFalse(pane.IsPillAnimating);
            Assert.AreEqual("slider", state.CurrentPage);
            Rect settled = pane.CurrentPillRect!.Value;
            float expectedSettledY = UITest.BoundsOf(sliderItem).Y - UITest.BoundsOf(nav).Y + (sliderItem.Bounds.Height - 16f) * 0.5f;
            Assert.AreEqual(expectedSettledY, settled.Y, 0.05f, "pill must settle exactly on the scrolled item");

            // Scrolling at rest continues to move the pill frame by frame without layout invalidation.
            scroll.ScrollBy(0, -40);
            ui.AdvanceTime(TimeSpan.FromMilliseconds(16));
            Rect shifted = pane.CurrentPillRect!.Value;
            Assert.AreEqual(settled.Y + 40f, shifted.Y, 0.05f, "at-rest scroll shifts pill identically");
        }
    }

    [TestMethod]
    public void NavigationPillTracksScrollWhenCrossingSeparatorToAndFromSettings()
    {
        (UITest ui, AppState state) = GalleryHarness.Mount();
        using (ui)
        {
            NavigationPane pane = ui.Find<NavigationPane>();
            Node nav = ui.FindByTestId("navigation");
            ScrollViewNode scroll = (ScrollViewNode)ui.FindAll(n => Inside(n, nav) && n is ScrollViewNode)[0];

            scroll.ScrollBy(0, 60);
            ui.RunUntilIdle();

            Node settings = ui.FindByTestId("nav:settings");
            ui.Click(settings);
            ui.AdvanceTime(TimeSpan.FromMilliseconds(48));
            Assert.IsTrue(pane.IsPillAnimating);
            scroll.ScrollBy(0, 40);
            ui.AdvanceTime(TimeSpan.FromMilliseconds(16));
            Assert.IsTrue(pane.IsPillAnimating);

            ui.RunAnimations();
            Assert.AreEqual("settings", state.CurrentPage);
            float expectedSettingsY = UITest.BoundsOf(settings).Y - UITest.BoundsOf(nav).Y + (settings.Bounds.Height - 16f) * 0.5f;
            Assert.AreEqual(expectedSettingsY, pane.CurrentPillRect!.Value.Y, 0.05f);

            // Switch back into the scrolled pane and scroll concurrently while returning.
            Node buttons = ui.FindByTestId("nav:buttons");
            ui.Click(buttons);
            ui.AdvanceTime(TimeSpan.FromMilliseconds(48));
            Assert.IsTrue(pane.IsPillAnimating);
            scroll.ScrollBy(0, -50);
            ui.AdvanceTime(TimeSpan.FromMilliseconds(16));
            ui.RunAnimations();
            float expectedButtonsY = UITest.BoundsOf(buttons).Y - UITest.BoundsOf(nav).Y + (buttons.Bounds.Height - 16f) * 0.5f;
            Assert.AreEqual(expectedButtonsY, pane.CurrentPillRect!.Value.Y, 0.05f);
        }
    }

    private static bool Inside(Node node, Node ancestor)
    {
        for (Node? n = node; n is not null; n = n.Parent)
        {
            if (n == ancestor)
                return true;
        }

        return false;
    }
}
