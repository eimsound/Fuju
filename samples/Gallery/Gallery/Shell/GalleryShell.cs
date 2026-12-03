using Fuju.Animation;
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
    private static readonly Motion PaneOpenMotion = Motion.Milliseconds(250, Easing.FastOutSlowIn);
    private static readonly Motion PaneCloseMotion = Motion.Milliseconds(200, Easing.FastOutSlowIn);

    private TextEditorNode _search = null!;

    /// <summary>The width the navigation pane is drawn at, animated between open and compact.</summary>
    /// <remarks>It takes the window's clock when the pane's width binding first reads it.</remarks>
    private readonly Animated<float> _pane = Animated.Create(PaneWidth(state));

    /// <summary>The width of the pane over the page in a narrow window: zero when closed.</summary>
    private readonly Animated<float> _overlay = Animated.Create(0f);

    private AppWindow _window = null!;

    private bool Narrow() => _window.Size.Width < GalleryTokens.NarrowWindowWidth;

    /// <summary>The width the pane is drawn at: beside the page, or over it in a narrow window.</summary>
    private float PaneDrawnWidth() => Narrow() ? _overlay.Value : _pane.Value;

    private bool OverlayShown() => Narrow() && _overlay.Value > 0.5f;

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

        // Choosing a page closes the pane over it, and so does a window grown wide enough to show it beside the page.
        Effect.Start(() =>
        {
            _ = state.CurrentPage;
            if (!Narrow())
                _overlay.SnapTo(0);
            else
                CloseOverlay();
        });

        // The results of a search are in the pane: in a narrow window, typing one opens it.
        Effect.Start(() =>
        {
            if (state.Search.Length > 0 && Narrow())
                OpenOverlay();
        });

        return Column(
                new TitleBar(state, _search, TogglePane, Narrow),
                Stack(
                    Row(
                        Stack().Width(() => Narrow() ? 0 : _pane.Value),
                        // Under the pane in a narrow window the page is out of reach: neither Tab nor a screen reader goes there.
                        new PageHost(state).Grow().Enabled(() => !OverlayShown()))
                    .AlignItems(Align.Stretch),
                    Stack()
                        .Background(FluentColors.SmokeFillColorDefault)
                        .Opacity(() => Math.Clamp(_overlay.Value / GalleryTokens.PaneWidth, 0f, 1f))
                        .Clickable(CloseOverlay)
                        .AccessibleName("Close navigation")
                        .Visible(OverlayShown)
                        .TestId("pane-scrim"),
                    Stack()
                        .Width(PaneDrawnWidth)
                        .AlignSelf(Align.Start, Align.Stretch)
                        .Background(FluentColors.SolidBackgroundFillColorBase)
                        .Border(new Insets(0, 0, 1, 0), FluentColors.SurfaceStrokeColorFlyout)
                        .Visible(OverlayShown),
                    new NavigationPane(state, PaneDrawnWidth)
                        .Width(PaneDrawnWidth)
                        .AlignSelf(Align.Start, Align.Stretch)
                        .Visible(() => !Narrow() || OverlayShown()))
                .Grow()
                .AlignItems(Align.Stretch))
            .AlignItems(Align.Stretch)
            .Provide(AppState.Key, state)
            .Direction(() => state.Settings.Direction)
            .Shortcut(new KeyChord(Key.FromCodePoint('f'), KeyModifiers.Primary), () => _search.Focus())
            .Shortcut(new KeyChord(NamedKey.BrowserBack), state.GoBack)
            .Shortcut(new KeyChord(NamedKey.ArrowLeft, KeyModifiers.Alt), state.GoBack)
            .Shortcut(new KeyChord(NamedKey.Escape), CloseOverlay);
    }

    /// <summary>The pane's width for the setting as it is now; the animated value starts there and moves on each toggle.</summary>
    private static float PaneWidth(AppState state) => state.Settings.PaneOpen ? GalleryTokens.PaneWidth : GalleryTokens.CompactPaneWidth;

    private void TogglePane()
    {
        if (Narrow())
        {
            if (_overlay.Target > 0)
                CloseOverlay();
            else
                OpenOverlay();
            return;
        }

        state.Settings.PaneOpen = !state.Settings.PaneOpen;
        _ = _pane.AnimateTo(PaneWidth(state), state.Settings.PaneOpen ? PaneOpenMotion : PaneCloseMotion);
    }

    private void OpenOverlay()
    {
        float width = Math.Min(GalleryTokens.PaneWidth, _window.Size.Width - GalleryTokens.CompactPaneWidth);
        if (_overlay.Target != width)
            _ = _overlay.AnimateTo(width, PaneOpenMotion);
    }

    private void CloseOverlay()
    {
        if (_overlay.Target > 0)
            _ = _overlay.AnimateTo(0, PaneCloseMotion);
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

/// <summary>
/// The custom title bar: the drag area, the back and pane buttons, the title, the search box and, on systems where the
/// application draws them, the window buttons.
/// </summary>
public sealed class TitleBar(AppState state, Node search, Action togglePane, Func<bool> narrow) : Component
{
    /// <inheritdoc/>
    protected override Node Build()
    {
        // What the system occupies and who draws the window buttons are the window's to say: the traffic lights on
        // macOS, nothing on Windows and Linux, where a custom title bar draws its own buttons.
        AppWindow window = AppWindow.Current;
        RowLayout bar = Row(
                TitleButton(FluentIcons.ArrowLeft16Regular, "Back", state.GoBack).Enabled(() => state.CanGoBack).TestId("back"),
                TitleButton(FluentIcons.Navigation16Regular, "Navigation", togglePane).TestId("pane-toggle"),
                Icon(FluentIcons.Grid20Filled).Color(FluentColors.AccentTextFillColorPrimary).Width(16).Height(16).Padding(8, 0)
                    .Visible(() => !narrow()),
                Text("Fuju Gallery").TextStyle(FluentTextStyles.Caption).Visible(() => !narrow()),
                Spacer().MinWidth(16).Visible(() => !narrow()),
                // 360 wide where the bar has room, less where it has not; in a narrow window, the rest of the bar.
                search.Grow(3).MaxWidth(() => narrow() ? float.PositiveInfinity : 360).MinWidth(120),
                Spacer().MinWidth(16).Visible(() => !narrow()))
            .AlignItems(Align.Center)
            .Height(GalleryTokens.TitleBarHeight)
            .Padding(() => new Insets(4 + window.TitleBarInsets.Start, 0, 4 + window.TitleBarInsets.End, 0))
            .WindowDrag()
            .TestId("title-bar");

        return Row(
                bar.Grow(),
                Show(() => !window.SystemDrawsWindowButtons, () => Row(
                    CaptionButton(() => FluentIcons.Subtract16Regular, "Minimize", FrameHit.MinimizeButton),
                    CaptionButton(() => window.State == WindowState.Maximized ? FluentIcons.SquareMultiple16Regular : FluentIcons.Maximize16Regular, "Maximize", FrameHit.MaximizeButton),
                    CaptionButton(() => FluentIcons.Dismiss16Regular, "Close", FrameHit.CloseButton)
                        .Hover(s => s.Background(Color.Hex(0xC42B1C)).Foreground(Color.White))
                        .Pressed(s => s.Background(Color.Hex(0xB32719)).Foreground(Color.White)))))
            .AlignItems(Align.Stretch);
    }

    private static StackLayout TitleButton(VectorPath icon, string name, Action onClick) =>
        Stack(Icon(icon).Width(16).Height(16))
            .AlignItems(Align.Center)
            .Width(40).Height(36)
            .CornerRadius(FluentMetrics.ControlCornerRadius)
            .Hover(s => s.Background(FluentColors.SubtleFillColorSecondary))
            .Pressed(s => s.Background(FluentColors.SubtleFillColorTertiary).Foreground(FluentColors.TextFillColorSecondary))
            .Disabled(s => s.Foreground(FluentColors.TextFillColorDisabled))
            .FocusVisible(s => s.FocusVisual())
            .Clickable(onClick)
            .AccessibleName(name)
            .ToolTip(name);

    /// <summary>
    /// A window button the gallery draws and the system acts on (snap layouts on the maximise button on Windows 11; the
    /// release on Linux): it has no click action of its own, which would act a second time.
    /// </summary>
    private static StackLayout CaptionButton(Func<VectorPath> icon, string name, FrameHit role) =>
        Stack(Icon(icon).Width(16).Height(16))
            .AlignItems(Align.Center)
            .Width(GalleryTokens.CaptionButtonWidth).Height(GalleryTokens.TitleBarHeight)
            .Hover(s => s.Background(FluentColors.SubtleFillColorSecondary))
            .Pressed(s => s.Background(FluentColors.SubtleFillColorTertiary))
            .WindowButton(role)
            .AccessibleName(name)
            .TestId("caption-" + name.ToLowerInvariant());
}
