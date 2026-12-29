using System.Runtime.CompilerServices;
using Fuju.Accessibility;
using Fuju.Platform;
using Fuju.Testing;
using Fuju.Theming;
using Gallery;

namespace Gallery.Tests;

/// <summary>The four environments every page is checked in.</summary>
public enum Environment
{
    Light,
    Dark,
    HighContrast,
    RightToLeft,
}

/// <summary>Mounting the gallery's shell on Fuju.Testing's platform, and the checks every page gets.</summary>
internal static class GalleryHarness
{
    private static readonly TimeSpan DefaultFrameInterval = new TestOptions().FrameInterval;

    [ModuleInitializer]
    internal static void Initialize() => Examples.InstantDelays = true;

    /// <summary>The window size the checks use: the gallery's own default.</summary>
    public static readonly Size WindowSize = new(1280, 840);

    /// <summary>
    /// The image decoder the tests use: Fuju's native library decoders on Linux and macOS's "images" variant,
    /// and WIC on Windows.
    /// </summary>
    public static Fuju.Imaging.IImageDecoder ImageDecoder =>
#if FUJU_NATIVE_IMAGE_DECODERS
        new Fuju.Imaging.NativeImageDecoder();
#elif FUJU_WINDOWS_IMAGE_DECODER
        new Fuju.Windows.Imaging.WicDecoder();
#else
        throw new PlatformNotSupportedException("No image decoder for this platform.");
#endif

    /// <summary>
    /// Mounts the shell in an environment, with the settings of the test platform (in memory, empty unless
    /// <paramref name="settings"/> gives some).
    /// </summary>
    public static (UITest Ui, AppState State) Mount(
        Environment environment = Environment.Light, Size? size = null,
        Dictionary<string, string>? settings = null, TimeSpan? frameInterval = null)
    {
        AppState state = null!;
        var options = new TestOptions
        {
            // The decoders of Fuju's native library: the test platform has none of its own.
            ImageDecoder = ImageDecoder,
            Appearance = environment switch
            {
                Environment.Dark => new SystemAppearance(IsDark: true),
                Environment.HighContrast => new SystemAppearance(IsDark: false, IsHighContrast: true),
                _ => new SystemAppearance(IsDark: false),
            },
            Settings = settings,
            FrameInterval = frameInterval ?? DefaultFrameInterval,
        };

        // The state is created in the window's code, where the settings are those of this test's platform.
        UITest ui = UITest.Mount(() =>
        {
            state = NewState();
            if (environment == Environment.RightToLeft)
                state.Settings.Direction = LayoutDirection.RightToLeft;
            return new GalleryShell(state);
        }, size ?? WindowSize, options);

        // The environment is really in effect: the theme's variant, and the pane on the right in right-to-left layout.
        Fuju.Theming.ThemeVariant expected = environment switch
        {
            Environment.Dark => Fuju.Theming.ThemeVariant.Dark,
            Environment.HighContrast => Fuju.Theming.ThemeVariant.HighContrast,
            _ => Fuju.Theming.ThemeVariant.Light,
        };
        if (ui.Theme.Variant != expected)
            throw new InvalidOperationException("The mounted gallery's theme is not the environment's.");
        bool paneOnTheRight = UITest.BoundsOf(ui.FindByTestId("navigation")).X > UITest.BoundsOf(ui.FindByTestId("page-host")).X;
        if (paneOnTheRight != (environment == Environment.RightToLeft))
            throw new InvalidOperationException("The navigation pane is on the wrong side for the environment's direction.");
        return (ui, state);
    }

    /// <summary>A new gallery state; call it in a window's code, so that it reads that window's settings.</summary>
    public static AppState NewState() => new();

    /// <summary>Shows a page and lets it settle (loads that finish quickly, animations).</summary>
    public static void Show(UITest ui, AppState state, string id)
    {
        state.Navigate(id);
        ui.RunUntilIdle();
        ui.AdvanceTime(TimeSpan.FromMilliseconds(100));
    }

    /// <summary>Clicks a page's row in the pane, scrolled to first, since the pane makes only the rows near view.</summary>
    public static void Choose(UITest ui, string id)
    {
        ui.Find<NavigationViewNode>().BringItemIntoView(id);
        ui.RunUntilIdle();
        ui.Click("nav:" + id);
    }

    /// <summary>The page's own content node.</summary>
    public static Node PageContent(UITest ui, string id) => ui.FindByTestId("page:" + id);

    /// <summary>
    /// What is wrong with the layout of a page: text cut short or reaching outside the area that clips it, and siblings
    /// in a row, column or wrap that overlap. Each problem is one line naming the nodes.
    /// </summary>
    /// <remarks>
    /// Measured with <see cref="TestTextSystem"/>'s metrics, not a real font's: a check of the arrangement, not of how
    /// a real typeface fits.
    /// </remarks>
    public static List<string> LayoutProblems(UITest ui, Node page)
    {
        var problems = new List<string>();
        Visit(page, problems);
        return problems;
    }

    private static void Visit(Node node, List<string> problems)
    {
        if (!node.IsVisible || node.IsExiting)
            return;
        if (node is TextNode text)
        {
            if (text.IsTrimmed && text.LineLimit == 0)
                problems.Add("Text is cut short: \"" + Short(text.Content) + "\"");
            Rect bounds = UITest.BoundsOf(text);
            // Text inside a scroller, or in a table's cells (which scroll across inside their rows), may be cut by design.
            if (bounds.Width > 0 && ClippingAncestor(text) is { } clip && !(clip is Scroller) && !IsInTable(text))
            {
                Rect area = UITest.BoundsOf(clip);
                if (bounds.X < area.X - 0.5f || bounds.Y < area.Y - 0.5f || bounds.X + bounds.Width > area.X + area.Width + 0.5f || bounds.Y + bounds.Height > area.Y + area.Height + 0.5f)
                    problems.Add("Text reaches outside the area that clips it: \"" + Short(text.Content) + "\" " + Describe(bounds) + " in " + Describe(area));
            }
        }

        if (node is RowLayout or ColumnLayout or WrapLayout)
        {
            var placed = new List<(Node Node, Rect Bounds)>();
            Collect(node, placed);
            for (int i = 0; i < placed.Count; i++)
            {
                for (int j = i + 1; j < placed.Count; j++)
                {
                    if (Overlap(placed[i].Bounds, placed[j].Bounds))
                        problems.Add("Siblings overlap in a " + node.GetType().Name + ": " + Name(placed[i].Node) + " " + Describe(placed[i].Bounds) + " and " + Name(placed[j].Node) + " " + Describe(placed[j].Bounds));
                }
            }
        }

        foreach (Node child in node.Children)
            Visit(child, problems);
    }

    /// <summary>The children a container places, looking through Show, For and Dynamic, which are transparent to layout.</summary>
    private static void Collect(Node container, List<(Node, Rect)> placed)
    {
        foreach (Node child in container.Children)
        {
            if (!child.IsVisible || child.IsExiting)
                continue;
            if (child is ShowNode || child.GetType().Name.StartsWith("ForNode", StringComparison.Ordinal) || child is DynamicNode)
            {
                Collect(child, placed);
                continue;
            }

            Rect bounds = UITest.BoundsOf(child);
            if (bounds.Width > 0 && bounds.Height > 0)
                placed.Add((child, bounds));
        }
    }

    private static bool IsInTable(Node node)
    {
        for (Node? n = node.Parent; n is not null; n = n.Parent)
        {
            if (n is TableViewNode)
                return true;
        }

        return false;
    }

    /// <summary>Scrolls a node into view, for checks that need it on screen without pointing at it (UITest's clicks scroll by themselves).</summary>
    public static void Reveal(UITest ui, Node node)
    {
        Scroller.BringIntoView(node);
        ui.RunUntilIdle();
    }

    private static Node? ClippingAncestor(Node node)
    {
        for (Node? n = node.Parent; n is not null; n = n.Parent)
        {
            if (n.ClipsContent || n is Scroller)
                return n;
        }

        return null;
    }

    private static bool Overlap(Rect a, Rect b) =>
        a.X + a.Width > b.X + 0.5f && b.X + b.Width > a.X + 0.5f && a.Y + a.Height > b.Y + 0.5f && b.Y + b.Height > a.Y + 0.5f;

    private static string Name(Node node) => node.TestIdentifier ?? (node is TextNode t ? "\"" + Short(t.Content) + "\"" : node.GetType().Name);

    private static string Short(string s) => s.Length > 40 ? s[..40] + "…" : s;

    private static string Describe(Rect r) => FormattableString.Invariant($"({r.X:0.#},{r.Y:0.#} {r.Width:0.#}x{r.Height:0.#})");

    /// <summary>
    /// The elements on a page an assistive technology could click, from the window's semantic tree: what "every control
    /// responds" exercises.
    /// </summary>
    public static List<AccessibleElement> Clickables(UITest ui, Node page)
    {
        var result = new List<AccessibleElement>();
        foreach (AccessibleElement element in ui.Accessibility.DescendantsAndSelf())
        {
            if ((element.Actions & SemanticActions.Click) != 0 && !element.IsDisabled && !element.IsHidden && element.Node is { } node && IsInside(node, page))
                result.Add(element);
        }

        return result;
    }

    private static bool IsInside(Node node, Node ancestor)
    {
        for (Node? n = node; n is not null; n = n.Parent)
        {
            if (n == ancestor)
                return true;
        }

        return false;
    }
}
