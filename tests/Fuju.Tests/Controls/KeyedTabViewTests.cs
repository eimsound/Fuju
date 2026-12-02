using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.Tests.Styling.StyleTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>Tabs from the application's list: closing removes through its state, dragging reorders it, the add button adds.</summary>
[TestClass]
public sealed class KeyedTabViewTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private sealed class Doc(int id, string name)
    {
        public int Id { get; } = id;

        public string Name { get; } = name;
    }

    private sealed class Model
    {
        public readonly StateList<Doc> Docs = new() { new Doc(1, "One"), new Doc(2, "Two"), new Doc(3, "Three") };
        public readonly Signal<int> Selected = new(1);
        public int Next = 4;
        public int Created;
    }

    private static Harness Open(Model m, out KeyedTabViewNode<Doc, int> tabs, LayoutDirection direction = LayoutDirection.LeftToRight)
    {
        KeyedTabViewNode<Doc, int> made = null!;
        Harness ui = Harness.Open(() => made = TabView(() => m.Docs, d => d.Id,
            d =>
            {
                m.Created++;
                return TabViewItem(d.Name, () => Text("Content " + d.Name), () => m.Docs.Remove(d));
            },
            () => m.Selected.Value, id => m.Selected.Value = id,
            move: (d, index) =>
            {
                m.Docs.Remove(d);
                m.Docs.Insert(index, d);
            },
            add: () => m.Docs.Add(new Doc(m.Next, "New " + m.Next++))).Direction(direction), 800, 300);
        tabs = made;
        return ui;
    }

    private static string[] Names(KeyedTabViewNode<Doc, int> tabs)
    {
        var names = new string[tabs.Headers.Length];
        for (int i = 0; i < names.Length; i++)
            names[i] = ((TextNode)tabs.Headers[i].Children[0]).Content;
        return names;
    }

    [TestMethod]
    public void ClosingRemovesTheTabThroughTheApplicationsStateAndSelectsTheNextOne()
    {
        var m = new Model();
        using Harness ui = Open(m, out KeyedTabViewNode<Doc, int> tabs);
        Assert.AreEqual(3, m.Created);
        Node two = tabs.Headers[1];
        ui.Window.Click(two);
        ui.Pump();
        Assert.AreEqual(2, m.Selected.Value);
        Node close = two.Children[^1].Children[0];
        ui.Window.Click(close);
        ui.Pump();
        CollectionAssert.AreEqual(new[] { "One", "Three" }, Names(tabs));
        Assert.AreEqual(3, m.Selected.Value, "the tab at the closed one's index is selected");
        Assert.AreEqual(3, m.Created, "the kept tabs keep their nodes");
        Assert.IsTrue(ui.All<TextNode>().Exists(t => t.Content == "Content Three"));
    }

    [TestMethod]
    public void TheAddButtonAddsAndControlF4Closes()
    {
        var m = new Model();
        using Harness ui = Open(m, out KeyedTabViewNode<Doc, int> tabs);
        ui.Window.Click(tabs.AddButton!);
        ui.Pump();
        CollectionAssert.AreEqual(new[] { "One", "Two", "Three", "New 4" }, Names(tabs));
        tabs.Headers[0].Focus();
        ui.Window.Press(Key.FromNamed(NamedKey.F4), KeyModifiers.Control);
        ui.Pump();
        CollectionAssert.AreEqual(new[] { "Two", "Three", "New 4" }, Names(tabs));
        ui.Window.Press(Key.Tab, KeyModifiers.Control);
        ui.Pump();
        Assert.AreEqual(3, m.Selected.Value, "Control+Tab selects the next");
    }

    [TestMethod]
    public void DraggingATabMovesItInTheApplicationsList()
    {
        var m = new Model();
        using Harness ui = Open(m, out KeyedTabViewNode<Doc, int> tabs);
        Point from = UITest.CenterOf(tabs.Headers[0]);
        Point to = UITest.CenterOf(tabs.Headers[2]);
        ui.Window.Move(from.X, from.Y);
        ui.Window.Down(from.X, from.Y);
        ui.Window.DragThreshold = 6;
        ui.Window.Move(from.X + 11, from.Y);
        Reactive.Flush();
        Assert.AreEqual(1f, tabs.Headers[0].GroupOpacity, 0.01f, "not yet twice the system's drag threshold");
        ui.Window.Move(from.X + 13, from.Y);
        Reactive.Flush();
        Assert.AreEqual(0.8f, tabs.Headers[0].GroupOpacity, 0.01f, "the dragged tab is at 80 %");
        ui.Window.Move(to.X, to.Y);
        ui.Window.Up(to.X, to.Y);
        ui.Pump();
        CollectionAssert.AreEqual(new[] { "Two", "Three", "One" }, Names(tabs));
        Assert.AreEqual(1, m.Selected.Value, "a drag does not change the selection");
    }

    [TestMethod]
    public void MirroredTheStripStartsAtTheRight()
    {
        var m = new Model();
        using Harness ui = Open(m, out KeyedTabViewNode<Doc, int> tabs, LayoutDirection.RightToLeft);
        Assert.IsGreaterThan(UITest.CenterOf(tabs.Headers[1]).X, UITest.CenterOf(tabs.Headers[0]).X);
        Assert.IsLessThan(UITest.CenterOf(tabs.Headers[2]).X, UITest.CenterOf(tabs.AddButton!).X, "the add button after the last tab, to its left: " + UITest.CenterOf(tabs.Headers[0]).X + " " + UITest.CenterOf(tabs.Headers[2]).X + " " + UITest.CenterOf(tabs.AddButton!).X);
    }

    private static void CloseSelected(UITest ui)
    {
        ui.Click(ui.FindByText(ui.Find<StringTabs>().Selected));
        ui.Press(Key.FromNamed(NamedKey.F4), KeyModifiers.Control);
    }

    [TestMethod]
    public void ClosingTheSelectedTabAfterOneBeforeItWasRemovedSelectsTheOneAtItsIndex()
    {
        using UITest ui = UITest.Mount(() => new StringTabs());
        StringTabs plain = ui.Find<StringTabs>();
        plain.Open.Remove("A");
        ui.RunUntilIdle();
        Assert.AreEqual(1, ui.Find<KeyedTabViewNode<string, string>>().SelectedIndex, "C moved to index 1");

        CloseSelected(ui);
        CollectionAssert.AreEqual(new[] { "B" }, plain.Open.ToArray());
        Assert.AreEqual("B", plain.Selected);
        Assert.IsNotNull(ui.TryFind(n => n is TextNode { Content: "Content B" }));
    }

    [TestMethod]
    public void ClosingTheSelectedTabAfterOneWasInsertedBeforeItSelectsTheOneAtItsIndex()
    {
        using UITest ui = UITest.Mount(() => new StringTabs());
        StringTabs plain = ui.Find<StringTabs>();
        plain.Open.Insert(0, "Z");
        ui.RunUntilIdle();
        CloseSelected(ui);
        CollectionAssert.AreEqual(new[] { "Z", "A", "B" }, plain.Open.ToArray());
        Assert.AreEqual("B", plain.Selected, "the new last one");
    }

    [TestMethod]
    public void ClosingTheSelectedTabAfterItWasDraggedSelectsTheOneAtItsNewIndex()
    {
        using UITest ui = UITest.Mount(() => new StringTabs());
        StringTabs plain = ui.Find<StringTabs>();
        ui.Drag(ui.FindByText("C"), ui.FindByText("A"));
        CollectionAssert.AreEqual(new[] { "C", "A", "B" }, plain.Open.ToArray());
        Assert.AreEqual(0, ui.Find<KeyedTabViewNode<string, string>>().SelectedIndex);

        CloseSelected(ui);
        Assert.AreEqual("A", plain.Selected);
        Assert.IsNotNull(ui.TryFind(n => n is TextNode { Content: "Content A" }));
    }

    private sealed class Named(int id, string name)
    {
        public int Id { get; } = id;

        public Signal<string> Name { get; } = new(name);
    }

    [TestMethod]
    public void AHeaderFollowsWhatItsTabReadsAndANewItemOfTheSameKey()
    {
        var docs = new StateList<Named> { new(1, "Notes"), new(2, "Plans") };
        var selected = new Signal<int>(1);
        int closedWith = 0;
        using UITest ui = UITest.Mount(() => TabView(() => docs, d => d.Id, d => TabViewItem(d.Name.Value, () => Text("Body"), () => closedWith = d.GetHashCode()),
            () => selected.Value, id => selected.Value = id));
        KeyedTabViewNode<Named, int> tabs = ui.Find<KeyedTabViewNode<Named, int>>();
        Node notes = tabs.Headers[0];

        docs[0].Name.Value = "Notes (edited)";
        ui.RunUntilIdle();
        Assert.IsNotNull(ui.TryFind(n => n is TextNode { Content: "Notes (edited)" }), "a tracked name");

        var replacement = new Named(1, "Notes v2");
        docs[0] = replacement;
        ui.RunUntilIdle();
        Assert.AreSame(notes, tabs.Headers[0], "the same key keeps its header");
        Assert.IsNotNull(ui.TryFind(n => n is TextNode { Content: "Notes v2" }), "a new item of the same key");
        ui.Click(notes.Children[^1].Children[0]);
        Assert.AreEqual(replacement.GetHashCode(), closedWith, "the close request is the new item's");
    }

    private static Pixel ExpectedOver(Color top, Color bottom)
    {
        static byte Channel(float c, float a, byte under) => (byte)Math.Clamp((int)MathF.Floor((c * a + under / 255f * (1 - a)) * 255 + 0.5f), 0, 255);
        Pixel b = Pixel.Of(bottom);
        return new Pixel(Channel(top.R, top.A, b.R), Channel(top.G, top.A, b.G), Channel(top.B, top.A, b.B), 255);
    }

    private static (Harness Ui, KeyedTabViewNode<Doc, int> Tabs, Model Model) OpenStrip(
        int count = 3, float width = 800, float scale = 1, LayoutDirection direction = LayoutDirection.LeftToRight, bool withAdd = false)
    {
        var model = new Model();
        model.Docs.Clear();
        for (int i = 1; i <= count; i++)
            model.Docs.Add(new Doc(i, "Tab " + i));
        KeyedTabViewNode<Doc, int> tabs = null!;
        Harness ui = Harness.Open(() => tabs = TabView(
            () => model.Docs,
            d => d.Id,
            d => TabViewItem(d.Name, () => Text("Content " + d.Name)),
            () => model.Selected.Value,
            id => model.Selected.Value = id,
            add: withAdd ? () => model.Docs.Add(new Doc(model.Next, "New " + model.Next++)) : null).Direction(direction),
            width: width, height: 300, scale: scale);
        return (ui, tabs, model);
    }

    [TestMethod]
    public void TheSelectedTabsEarsAndFlaredBackgroundMatchWinUIsGeometryAndPixels()
    {
        var (ui, tabs, model) = OpenStrip(count: 3, width: 800, scale: 2);
        using (ui)
        {
            const float Scale = 2;
            Theme theme = ui.Host.PaintEnvironment.Theme;
            Color line = theme.Get(TabViewStyles.Line);
            Color flare = theme.Get(TabViewStyles.SelectedBackground);
            Color windowBg = theme.Get(FluentColors.SolidBackgroundFillColorBase);

            for (int selected = 1; selected <= 3; selected++)
            {
                model.Selected.Value = selected;
                ui.Settle();
                Node header = tabs.Headers[selected - 1];
                float left = Origin(header).X;
                float right = left + header.Size.Width;
                float stripBottom = Origin(header).Y + header.Size.Height;

                PathFill[] sprites = ui.Scene.PathFills.ToArray();
                PathFill[] ears = sprites.Where(s => s.Color == line && s.Bounds.Width <= 5 * Scale && s.Bounds.Height <= 5 * Scale).ToArray();
                PathFill[] flares = sprites.Where(s => s.Color == flare && s.Bounds.Width <= 5 * Scale && s.Bounds.Height <= 5 * Scale).ToArray();
                Assert.HasCount(2, ears, "two ears");
                Assert.HasCount(2, flares, "two background flares");

                PathFill leftEar = ears.OrderBy(e => e.Bounds.X).First();
                PathFill rightEar = ears.OrderBy(e => e.Bounds.X).Last();
                PathFill leftFlare = flares.OrderBy(f => f.Bounds.X).First();
                PathFill rightFlare = flares.OrderBy(f => f.Bounds.X).Last();

                Assert.AreEqual((left - 4) * Scale, leftEar.Bounds.X, 1, "left ear starts 4 px outside tab");
                Assert.AreEqual(left * Scale, leftEar.Bounds.Right, 1);
                Assert.AreEqual((stripBottom - 1) * Scale, leftEar.Bounds.Bottom, 1, "left ear meets the bottom line");
                Assert.AreEqual(right * Scale, rightEar.Bounds.X, 1, "right ear starts at tab's right edge");
                Assert.AreEqual((right + 4) * Scale, rightEar.Bounds.Right, 1);
                Assert.AreEqual((stripBottom - 1) * Scale, rightEar.Bounds.Bottom, 1);

                Assert.AreEqual((left - 4) * Scale, leftFlare.Bounds.X, 1, "left flare starts 4 px outside tab");
                Assert.AreEqual(left * Scale, leftFlare.Bounds.Right, 1);
                Assert.AreEqual(stripBottom * Scale, leftFlare.Bounds.Bottom, 1, "left flare reaches strip bottom");
                Assert.AreEqual(right * Scale, rightFlare.Bounds.X, 1, "right flare starts at tab's right edge");
                Assert.AreEqual((right + 4) * Scale, rightFlare.Bounds.Right, 1);
                Assert.AreEqual(stripBottom * Scale, rightFlare.Bounds.Bottom, 1);

                Assert.IsLessThan(Array.IndexOf(sprites, leftEar), Array.IndexOf(sprites, leftFlare), "left flare paints before left ear");
                Assert.IsLessThan(Array.IndexOf(sprites, rightEar), Array.IndexOf(sprites, rightFlare), "right flare paints before right ear");

                Quad[] lines = ui.Scene.Quads.ToArray()
                    .Where(q => q.Background == line && q.Bounds.Y == (stripBottom - 1) * Scale && q.Bounds.Height == Scale && q.Bounds.Width > 0)
                    .OrderBy(q => q.Bounds.X)
                    .ToArray();
                Assert.HasCount(2, lines, "bottom line opens under selected tab");
                Assert.AreEqual(0f, lines[0].Bounds.X, 0.5f);
                Assert.AreEqual(left * Scale, lines[0].Bounds.Right, 0.5f);
                Assert.AreEqual(right * Scale, lines[1].Bounds.X, 0.5f);
                Assert.AreEqual(tabs.Size.Width * Scale, lines[1].Bounds.Right, 0.5f);
            }

            // Verify rendered pixels for middle tab from measured header bounds.
            model.Selected.Value = 2;
            ui.Settle();
            Node middle = tabs.Headers[1];
            int mLeft = (int)(Origin(middle).X * Scale);
            int mRight = (int)((Origin(middle).X + middle.Size.Width) * Scale);
            int mBottom = (int)((Origin(middle).Y + middle.Size.Height) * Scale);
            Image image = ui.Renderer.Capture();
            Pixel expectedFlare = Pixel.Of(flare);
            Pixel expectedEar = ExpectedOver(line, windowBg);
            Pixel expectedBg = Pixel.Of(windowBg);
            Assert.IsLessThanOrEqualTo(1, Pixel.Distance(expectedFlare, image[mLeft - 1, mBottom - 3]), $"left flare interior: {image[mLeft - 1, mBottom - 3]}");
            Assert.IsLessThanOrEqualTo(1, Pixel.Distance(expectedBg, image[mLeft - 7, mBottom - 7]), $"left concave exterior: {image[mLeft - 7, mBottom - 7]}");
            Assert.IsLessThanOrEqualTo(1, Pixel.Distance(expectedEar, image[mLeft - 2, mBottom - 7]), $"left ear curve: {image[mLeft - 2, mBottom - 7]}");
            Assert.IsLessThanOrEqualTo(1, Pixel.Distance(expectedFlare, image[mRight, mBottom - 3]), $"right flare interior: {image[mRight, mBottom - 3]}");
            Assert.IsLessThanOrEqualTo(1, Pixel.Distance(expectedBg, image[mRight + 6, mBottom - 7]), $"right concave exterior: {image[mRight + 6, mBottom - 7]}");
            Assert.IsLessThanOrEqualTo(1, Pixel.Distance(expectedEar, image[mRight + 1, mBottom - 7]), $"right ear curve: {image[mRight + 1, mBottom - 7]}");
            Assert.IsLessThanOrEqualTo(1, Pixel.Distance(expectedFlare, image[(mLeft + mRight) / 2, mBottom - 1]), $"open bottom under selected tab: {image[(mLeft + mRight) / 2, mBottom - 1]}");
            int firstMid = (int)((Origin(tabs.Headers[0]).X + (tabs.Headers[0].Size.Width / 2f)) * Scale);
            Assert.IsLessThanOrEqualTo(1, Pixel.Distance(expectedEar, image[firstMid, mBottom - 2]), $"bottom strip border: {image[firstMid, mBottom - 2]}");

            // Select tab 1: separator between tab 2 and tab 3 appears.
            model.Selected.Value = 1;
            ui.Settle();
            image = ui.Renderer.Capture();
            Node third = tabs.Headers[2];
            int sepX = (int)((Origin(third).X - 1) * Scale);
            int sepY = (int)((Origin(third).Y + (third.Size.Height / 2f)) * Scale);
            Pixel expectedSep = ExpectedOver(theme.Get(TabViewStyles.Separator), windowBg);
            Assert.IsLessThanOrEqualTo(1, Pixel.Distance(expectedSep, image[sepX, sepY]), $"unselected separator: {image[sepX, sepY]}");
        }
    }

    [TestMethod]
    public void EarsFlaresAndSeparatorsFollowThemeAndHighContrast()
    {
        AppTheme.Mode = ThemeMode.Dark;
        var (ui, tabs, model) = OpenStrip(count: 3, width: 800, scale: 2);
        const float Scale = 2;
        using (ui)
        {
            model.Selected.Value = 2;
            ui.Settle();
            Node middle = tabs.Headers[1];
            int mLeft = (int)(Origin(middle).X * Scale);
            int mBottom = (int)((Origin(middle).Y + middle.Size.Height) * Scale);
            Theme dark = ui.Host.Theme;
            Color darkWindow = dark.Get(FluentColors.SolidBackgroundFillColorBase);
            Image image = ui.Renderer.Capture();
            Assert.IsLessThanOrEqualTo(1, Pixel.Distance(Pixel.Of(dark.Get(TabViewStyles.SelectedBackground)), image[mLeft - 1, mBottom - 3]), "dark flare");
            Assert.IsLessThanOrEqualTo(1, Pixel.Distance(ExpectedOver(dark.Get(TabViewStyles.Line), darkWindow), image[mLeft - 2, mBottom - 7]), "dark ear");

            AppTheme.Mode = ThemeMode.HighContrast;
            ui.Settle();
            Theme hc = ui.Host.Theme;
            Assert.AreEqual(hc.HighContrastColors.Highlight, hc.Get(TabViewStyles.Line));
            Assert.AreEqual(hc.HighContrastColors.Window, hc.Get(TabViewStyles.SelectedBackground));
            Assert.AreEqual(hc.HighContrastColors.WindowText, hc.Get(TabViewStyles.Separator));
            PathFill[] sprites = ui.Scene.PathFills.ToArray();
            Assert.AreEqual(2, sprites.Count(s => s.Color == hc.HighContrastColors.Highlight && s.Bounds.Width <= 10 && s.Bounds.Height <= 10), "high-contrast ears");
            Assert.AreEqual(2, sprites.Count(s => s.Color == hc.HighContrastColors.Window && s.Bounds.Width <= 10 && s.Bounds.Height <= 10), "high-contrast flares");
            image = ui.Renderer.Capture();
            Assert.IsLessThanOrEqualTo(1, Pixel.Distance(Pixel.Of(hc.HighContrastColors.Highlight), image[mLeft - 2, mBottom - 7]), "high-contrast ear pixel");

            model.Selected.Value = 1;
            ui.Settle();
            image = ui.Renderer.Capture();
            Node third = tabs.Headers[2];
            int sepX = (int)((Origin(third).X - 1) * Scale);
            int sepY = (int)((Origin(third).Y + (third.Size.Height / 2f)) * Scale);
            Assert.IsLessThanOrEqualTo(1, Pixel.Distance(Pixel.Of(hc.HighContrastColors.WindowText), image[sepX, sepY]), "high-contrast separator pixel");
        }

        // Custom SelectedBackground override proves high-contrast flares paint in the SelectedBackground token.
        var customSelected = Color.Rgb(0x30, 0x40, 0x50);
        AppTheme.Mode = ThemeMode.HighContrast;
        var customModel = new Model();
        customModel.Selected.Value = 2;
        KeyedTabViewNode<Doc, int> customTabs = null!;
        using Harness custom = Harness.Open(() => customTabs = TabView(
            () => customModel.Docs,
            d => d.Id,
            d => TabViewItem(d.Name, () => Text("Body")),
            () => customModel.Selected.Value,
            id => customModel.Selected.Value = id).Theme(t => t.With(b => b.Set(TabViewStyles.SelectedBackground, customSelected))),
            width: 800, height: 300, scale: 2);
        Node customHeader = customTabs.Headers[1];
        int cLeft = (int)(Origin(customHeader).X * Scale);
        int cBottom = (int)((Origin(customHeader).Y + customHeader.Size.Height) * Scale);
        Assert.IsLessThanOrEqualTo(1, Pixel.Distance(Pixel.Of(customSelected), custom.Renderer.Capture()[cLeft - 1, cBottom - 3]), "overridden flare pixel");
    }

    [TestMethod]
    public void MirroredKeyedTabsPlaceEarsFlaresAndSeparatorsOnPhysicalSides()
    {
        var (ui, tabs, model) = OpenStrip(count: 3, width: 800, scale: 2, direction: LayoutDirection.RightToLeft, withAdd: true);
        using (ui)
        {
            const float Scale = 2;
            Theme theme = ui.Host.Theme;
            Color line = theme.Get(TabViewStyles.Line);
            Color flare = theme.Get(TabViewStyles.SelectedBackground);
            Color windowBg = theme.Get(FluentColors.SolidBackgroundFillColorBase);

            // Select Tab 3 (leftmost beside the Add button).
            model.Selected.Value = 3;
            ui.Settle();
            Node tab3 = tabs.Headers[2];
            int t3Left = (int)(Origin(tab3).X * Scale);
            int t3Right = (int)((Origin(tab3).X + tab3.Size.Width) * Scale);
            int t3Bottom = (int)((Origin(tab3).Y + tab3.Size.Height) * Scale);
            Image image = ui.Renderer.Capture();
            Pixel expectedFlare = Pixel.Of(flare);
            Pixel expectedEar = ExpectedOver(line, windowBg);
            Assert.IsLessThanOrEqualTo(1, Pixel.Distance(expectedFlare, image[t3Left - 1, t3Bottom - 3]), "RTL left flare beside Add button");
            Assert.IsLessThanOrEqualTo(1, Pixel.Distance(expectedEar, image[t3Left - 2, t3Bottom - 7]), "RTL left ear beside Add button");
            Assert.IsLessThanOrEqualTo(1, Pixel.Distance(expectedFlare, image[t3Right, t3Bottom - 3]), "RTL right flare");
            Assert.IsLessThanOrEqualTo(1, Pixel.Distance(expectedEar, image[t3Right + 1, t3Bottom - 7]), "RTL right ear");

            // Select Tab 1 (rightmost): separator of Tab 2 sits at its end (physical left) edge.
            model.Selected.Value = 1;
            ui.Settle();
            Node tab2 = tabs.Headers[1];
            float tab2Left = Origin(tab2).X;
            float tab2Right = tab2Left + tab2.Size.Width;
            Color sep = theme.Get(TabViewStyles.Separator);
            Quad[] seps = ui.Scene.Quads.ToArray()
                .Where(q => q.Background == sep && q.Bounds.Height == 16 * Scale && q.Bounds.Width == Scale)
                .ToArray();
            Assert.IsTrue(seps.Any(s => Math.Abs(s.Bounds.X - (tab2Left * Scale)) <= 0.5f), "separator at end (left) edge in RTL");
            Assert.IsFalse(seps.Any(s => Math.Abs(s.Bounds.X - ((tab2Right - 1) * Scale)) <= 0.5f), "no separator at Tab 2's right edge");
        }
    }

    [TestMethod]
    public void OverflowingScrolledKeyedTabsClipEarsAndHideOffscreenEars()
    {
        var (ui, tabs, _) = OpenStrip(count: 10, width: 500);
        using (ui)
        {
            ScrollViewNode strip = Find<ScrollViewNode>(tabs);
            Theme theme = ui.Host.Theme;
            Color line = theme.Get(TabViewStyles.Line);
            Color flare = theme.Get(TabViewStyles.SelectedBackground);

            Assert.AreEqual(2, ui.Scene.PathFills.ToArray().Count(s => s.Color == line && s.Bounds.Width <= 5 && s.Bounds.Height <= 5));
            Assert.AreEqual(2, ui.Scene.PathFills.ToArray().Count(s => s.Color == flare && s.Bounds.Width <= 5 && s.Bounds.Height <= 5));

            // Scroll half a tab width: only the right ear/flare remains visible in the strip.
            float tabWidth = tabs.Headers[0].Size.Width;
            float halfTab = tabWidth / 2f;
            float expectedRightX = Origin(tabs.Headers[0]).X + tabWidth - halfTab;
            strip.ScrollTo(halfTab, 0);
            ui.Settle();
            PathFill[] ears = ui.Scene.PathFills.ToArray().Where(s => s.Color == line && s.Bounds.Width <= 5 && s.Bounds.Height <= 5).ToArray();
            PathFill[] flares = ui.Scene.PathFills.ToArray().Where(s => s.Color == flare && s.Bounds.Width <= 5 && s.Bounds.Height <= 5).ToArray();
            Assert.HasCount(1, ears, "only right ear visible when left side scrolled off");
            Assert.HasCount(1, flares, "only right flare visible when left side scrolled off");
            Assert.AreEqual(expectedRightX, ears[0].Bounds.X, 1);
            Assert.AreEqual(expectedRightX, flares[0].Bounds.X, 1);

            // Scroll completely past Tab 1 -> no ears or flares.
            strip.ScrollTo(tabWidth + 20f, 0);
            ui.Settle();
            Assert.AreEqual(0, ui.Scene.PathFills.ToArray().Count(s => s.Color == line && s.Bounds.Width <= 5 && s.Bounds.Height <= 5));
            Assert.AreEqual(0, ui.Scene.PathFills.ToArray().Count(s => s.Color == flare && s.Bounds.Width <= 5 && s.Bounds.Height <= 5));
            float bottomLineY = Origin(tabs.Headers[0]).Y + tabs.Headers[0].Size.Height - 1;
            Quad[] lines = ui.Scene.Quads.ToArray()
                .Where(q => q.Background == line && q.Bounds.Y == bottomLineY && q.Bounds.Height == 1 && q.Bounds.Width > 0)
                .ToArray();
            Assert.AreEqual(tabs.Size.Width, lines.Sum(q => q.Bounds.Width), 0.5f, "bottom line spans the strip while selected tab is off-screen");
        }
    }

    [TestMethod]
    public void SelectionHoverScrollAndListChangesReplayCleanlyAndAllocateNothingOnHover()
    {
        var m = new Model();
        using Harness ui = Open(m, out KeyedTabViewNode<Doc, int> tabs);
        AssertSameAsFullRepaint(ui, "initial");

        Hover(ui, tabs.Headers[2]);
        AssertSameAsFullRepaint(ui, "hover unselected tab");

        Click(ui, tabs.Headers[1]);
        AssertSameAsFullRepaint(ui, "select tab");

        ui.Window.Move(1000, 1000);
        Finish(ui);
        AssertSameAsFullRepaint(ui, "pointer leave");

        m.Docs.Add(new Doc(4, "Four"));
        ui.Pump();
        AssertSameAsFullRepaint(ui, "add tab");

        m.Docs.Move(0, 2);
        ui.Pump();
        AssertSameAsFullRepaint(ui, "reorder tabs");

        m.Docs.RemoveAt(0);
        ui.Pump();
        AssertSameAsFullRepaint(ui, "remove tab");

        Point a = UITest.CenterOf(tabs.Headers[1]);
        Point b = UITest.CenterOf(tabs.Headers[2]);
        Assert.AreEqual(0, Allocations(() =>
        {
            ui.Window.Move(a.X, a.Y);
            Finish(ui);
            ui.Window.Move(b.X, b.Y);
            Finish(ui);
            ui.Window.Move(1000, 1000);
            Finish(ui);
        }), "hovering keyed tabs allocates nothing");
    }
}

/// <summary>Keyed tabs over a list of strings, the selection in the component's state.</summary>
internal sealed partial class StringTabs : Component
{
    public StateList<string> Open { get; } = ["A", "B", "C"];

    [State] public partial string Selected { get; set; }

    public StringTabs() => Selected = "C";

    protected override Node Build() =>
        TabView(() => Open, s => s, s => TabViewItem(s, () => Text("Content " + s), onClose: () => Open.Remove(s)),
            () => Selected, s => Selected = s, move: (s, i) => Open.Move(Open.IndexOf(s), i));
}
