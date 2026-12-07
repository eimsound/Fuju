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
            ui.Type("search", "toggle");
            ui.Expect("search-results").Exists();
            ui.Expect("nav:toggle-switch").Exists();
            ui.Expect("nav:table").IsAbsent(); // A page that does not match is not listed.
            ui.Press(Key.Enter);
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
            ui.Type("search", "menus");
            ui.AdvanceTime(TimeSpan.FromSeconds(1)); // The pane slides in.
            ui.Click("nav:menus"); // Throws unless the pane with the results has opened over the page.
            Assert.AreEqual("menus", state.CurrentPage);

            Rect title = ui.FindByTestId("page-title").BoundsInWindow;
            Assert.IsLessThanOrEqualTo(400f, title.Right, "the title stays inside the window: " + title);
            Assert.IsGreaterThan(60f, title.Height, "on two lines: " + title);
        }
    }

    [TestMethod]
    public void OnAPhoneTabStaysOutOfThePageUnderTheOpenPane()
    {
        (UITest ui, AppState _) = GalleryHarness.Mount(size: new Size(400, 860));
        using (ui)
        {
            ui.Click("pane-toggle");
            ui.AdvanceTime(TimeSpan.FromSeconds(1)); // The pane slides in.
            Node page = ui.Find<PageHost>();
            for (int i = 0; i < 40; i++)
            {
                ui.Tab();
                ui.Expect(page).IsNotFocused(); // Not the page under the pane, where its tooltip would show beside nothing.
            }
        }
    }

    [TestMethod]
    public void EscapeClearsTheSearchAndTheShortcutFocusesIt()
    {
        (UITest ui, AppState state) = GalleryHarness.Mount();
        using (ui)
        {
            Assert.IsTrue(ui.PressShortcut(Key.FromCodePoint('f')));
            ui.Expect("search").IsFocused();
            ui.Type("grid");
            Assert.AreEqual("grid", state.Search);
            ui.Press(Key.Escape);
            Assert.AreEqual("", state.Search);
            ui.Expect("search-results").IsAbsent();
        }
    }

    [TestMethod]
    public void BackReturnsToThePreviousPages()
    {
        (UITest ui, AppState state) = GalleryHarness.Mount();
        using (ui)
        {
            ui.Expect("back").IsDisabled();
            Assert.IsFalse(state.CanGoBack);
            ui.Click("nav:buttons");
            ui.Click("nav:slider");
            Assert.AreEqual("slider", state.CurrentPage);
            ui.Click("back");
            Assert.AreEqual("buttons", state.CurrentPage);
            ui.Click("back");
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
            ui.Click("pane-toggle");
            ui.AdvanceTime(TimeSpan.FromMilliseconds(48));
            float midway = UITest.BoundsOf(pane).Width;
            Assert.IsTrue(midway < GalleryTokens.PaneWidth - 1 && midway > GalleryTokens.CompactPaneWidth + 1, "the width moves through the frames: " + midway);
            ui.RunAnimations();
            Assert.AreEqual(GalleryTokens.CompactPaneWidth, UITest.BoundsOf(pane).Width, 0.5f);
            Assert.IsFalse(state.Settings.PaneOpen);
            ui.Expect(ui.Within("nav:buttons").FindByText("Buttons")).IsHidden(); // Titles hide in the compact pane.
            foreach (string problem in GalleryHarness.LayoutProblems(ui, pane))
                Assert.Fail(problem);
            ui.Click("pane-toggle");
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
            ui.Select("settings-theme", "Dark");
            Assert.AreEqual(ThemeVariant.Dark, ui.Theme.Variant);
            ui.Select("settings-direction", "Right to left");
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
    public void NavigationPillStretchesDownwardThenSettlesAndMovesUpward()
    {
        (UITest ui, AppState state) = GalleryHarness.Mount();
        using (ui)
        {
            NavigationPane pane = ui.Find<NavigationPane>();
            Rect initial = pane.CurrentPillRect ?? throw new AssertFailedException("Expected initial pill rect.");
            Assert.IsFalse(pane.IsPillAnimating);
            Assert.AreEqual(16f, initial.Height, 0.05f);

            ui.Click("nav:slider");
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

            ui.Click("nav:buttons");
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
    public void NavigationPillSnapsWithReducedMotionAndNeverBlocksClicks()
    {
        (UITest ui, AppState state) = GalleryHarness.Mount();
        using (ui)
        {
            AppTheme.ReducesMotion = true;
            NavigationPane pane = ui.Find<NavigationPane>();
            Rect initial = pane.CurrentPillRect!.Value;

            ui.Click("nav:slider");
            Assert.IsFalse(pane.IsPillAnimating, "reduced motion must snap pill immediately");
            Rect snapped = pane.CurrentPillRect!.Value;
            Assert.AreEqual(16f, snapped.Height, 0.05f);
            Assert.IsTrue(snapped.Y > initial.Y);

            Node buttons = ui.FindByTestId("nav:buttons");
            Point center = UITest.CenterOf(buttons);
            Point pillEdge = new(center.X - buttons.Bounds.Width * 0.5f + 1.5f, center.Y);
            Node? hit = ui.Host.HitTest(pillEdge);
            Assert.IsNotNull(hit);
            Assert.IsTrue(buttons.IsAncestorOrSelf(hit), "zero-size pill overlay must not intercept pointer hits");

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
            ScrollViewNode scroll = ui.Within(nav).FindAll<ScrollViewNode>()[0];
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
}
