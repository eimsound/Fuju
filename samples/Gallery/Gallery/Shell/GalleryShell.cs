using Fuju.Input;
using Fuju.Theming;
using static Fuju.UI;

namespace Gallery;

/// <summary>
/// The gallery's window content: a custom title bar with back, pane and search; the navigation pane; the page. In a
/// narrow window the pane is hidden and opens over the page, closing again when a page is chosen.
/// </summary>
public sealed partial class GalleryShell(AppState state) : Component
{
    private TextEditorNode _search = null!;
    private NavigationViewNode _navigation = null!;
    private AppWindow _window = null!;

    private bool Narrow() => _window.Size.Width < GalleryTokens.NarrowWindowWidth;

    /// <summary>Whether the pane lies open over the page, as it does in a narrow window.</summary>
    private bool OverlayShown() => _navigation.DisplayMode != NavigationViewDisplayMode.Expanded && _navigation.IsPaneOpen;

    /// <inheritdoc/>
    protected override Node Build()
    {
        // The setting is the whole window's direction, so that the system's title-bar insets (AppWindow.TitleBarInsets) mirror with it.
        AppWindow window = _window = AppWindow.Current;
        Effect.Start(() => window.Direction = state.Settings.Direction);
        _search = TextField(() => state.Search, v => state.Search = v)
            .Placeholder("Search controls and features")
            .AccessibleName("Search")
            .TestId("search")
            .OnKeyDown(OnSearchKey);
        BuildNavigation();

        // Showing a page closes the pane over it, also when it was chosen elsewhere.
        Effect.Start(() =>
        {
            _ = state.CurrentPage;
            CloseOverlay();
        });

        // The results of a search are in the pane: in a narrow window, typing one opens it.
        Effect.Start(() =>
        {
            if (state.Search.Length > 0 && Narrow())
                _navigation.IsPaneOpen = true;
        });

        return Column(BuildTitleBar(), _navigation.Grow())
            .AlignItems(Align.Stretch)
            .Provide(AppState.Key, state)
            .Direction(() => state.Settings.Direction)
            .Shortcut(new KeyChord(Key.FromCodePoint('f'), KeyModifiers.Primary), () => _search.Focus())
            .Shortcut(new KeyChord(NamedKey.BrowserBack), state.GoBack)
            .Shortcut(new KeyChord(NamedKey.ArrowLeft, KeyModifiers.Alt), state.GoBack)
            .Shortcut(new KeyChord(NamedKey.Escape), CloseOverlay);
    }

    /// <summary>What a row of the pane is for: a page, or without one a heading.</summary>
    private sealed record PaneItem(string Key, string Title, PageInfo? Page = null);

    /// <summary>The pages by group, or the search results while the search box holds text, with the settings at the bottom, and the page beside them.</summary>
    private void BuildNavigation()
    {
        List<PaneItem> pages = Grouped(), settings = [];
        foreach (PageInfo page in PageRegistry.All)
        {
            if (page.Group == PageGroup.Settings)
                settings.Add(Item(page));
        }

        _navigation = NavigationView(
                () => state.CurrentPage,
                Open,
                () => state.Search.Length == 0 ? pages : Results(),
                item => item.Key,
                Entry,
                () => PageRegistry.Find(state.CurrentPage) is { } page ? new PageView(page, state.Anchor) : Stack(),
                footerItems: () => state.Search.Length == 0 ? settings : settings.Where(item => !item.Page!.Matches(state.Search)), // Those found are among the results.
                compactThreshold: GalleryTokens.NarrowWindowWidth,
                expandedThreshold: GalleryTokens.NarrowWindowWidth)
            .PaneToggleButtonVisible(false) // The title bar has it.
            .PaneOpen(() => state.Settings.PaneOpen, open => state.Settings.PaneOpen = open)
            .OpenPaneLength(() => Narrow() ? Math.Clamp(_window.Size.Width - GalleryTokens.CompactPaneWidth, 160, GalleryTokens.PaneWidth) : GalleryTokens.PaneWidth)
            .PaneAccessibleName("Pages")
            .DimContentInOverlay();
        _navigation.PaneHost.TestId("navigation");

        // Under the pane in a narrow window the page is out of reach: neither Tab nor a screen reader goes there.
        _navigation.ContentHost.TestId("page-host").Enabled(() => !OverlayShown());
    }

    private void Open(string page)
    {
        state.Navigate(page);
        state.Search = "";
    }

    private static NavigationEntry Entry(PaneItem item) => item.Page is { } page
        ? NavigationViewItem(page.Title, page.Icon?.Invoke() ?? FluentIcons.Document20Regular).ItemContainer(c => c.TestId("nav:" + page.Id))
        : NavigationViewItemHeader(item.Title).ItemContainer(c => c.TestId(item.Key));

    private static PaneItem Item(PageInfo page) => new(page.Id, page.Title, page);

    private static List<PaneItem> Grouped()
    {
        var groups = new List<PageGroup>();
        foreach (PageInfo page in PageRegistry.All)
        {
            if (page.Group != PageGroup.Settings && !groups.Contains(page.Group))
                groups.Add(page.Group);
        }

        var items = new List<PaneItem>();
        foreach (PageGroup group in groups)
        {
            items.Add(new PaneItem("group:" + Groups.Title(group), Groups.Title(group)));
            foreach (PageInfo page in PageRegistry.All)
            {
                if (page.Group == group)
                    items.Add(Item(page));
            }
        }

        return items;
    }

    private List<PaneItem> Results()
    {
        string search = state.Search;
        var items = new List<PaneItem> { new("search-results", "Results") };
        foreach (PageInfo page in PageRegistry.All)
        {
            if (page.Matches(search))
                items.Add(Item(page));
        }

        if (items.Count == 1)
            items[0] = new PaneItem("search-results", "No results");
        return items;
    }

    /// <summary>
    /// The custom title bar: back, the pane's button, the title and the search box, 360 wide where the bar has room; in a
    /// narrow window the box has the bar to itself.
    /// </summary>
    private TitleBarNode BuildTitleBar()
    {
        TitleBarNode bar = TitleBar(
                "Fuju Gallery",
                icon: Icon(FluentIcons.Grid20Filled).Color(FluentColors.AccentTextFillColorPrimary),
                content: _search.MaxWidth(() => Narrow() ? float.PositiveInfinity : 360).MinWidth(120),
                onBack: state.GoBack,
                isBackEnabled: () => state.CanGoBack,
                onPaneToggle: _navigation.TogglePane)
            .ContentAlignment(Align.Stretch)
            .IconVisible(() => !Narrow())
            .TitleVisible(() => !Narrow())
            .TestId("title-bar");
        bar.BackButton!.TestId("back");
        bar.PaneToggleButton!.TestId("pane-toggle");
        bar.CaptionButtons.CloseButton.TestId("caption-close");
        return bar;
    }

    private void CloseOverlay()
    {
        if (Reactive.Untracked(OverlayShown))
            _navigation.IsPaneOpen = false;
    }

    private void OnSearchKey(KeyEventArgs e)
    {
        if (e.Key == Key.Enter && state.Search.Length > 0)
        {
            foreach (PageInfo page in PageRegistry.All)
            {
                if (page.Matches(state.Search))
                {
                    state.Navigate(page.Id);
                    state.Search = "";
                    break;
                }
            }

            e.Handled = true;
        }
        else if (e.Key == Key.Escape && state.Search.Length > 0)
        {
            state.Search = "";
            e.Handled = true;
        }
    }
}
