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
            ui.Expect("nav:buttons").Exists();
            ui.Type("search", "toggle");
            ui.Expect("search-results").Exists();
            ui.Expect("nav:toggle-switch").Exists();
            ui.Expect("nav:canvas").IsAbsent();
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
            Node page = ui.FindByTestId("page-host");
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
            GalleryHarness.Choose(ui, "buttons");
            GalleryHarness.Choose(ui, "slider");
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
}
