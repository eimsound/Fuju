using System.Globalization;
using Fuju.Accessibility;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Accessibility.SemanticTreeTests;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>What a grid view lets an application change, attach and ask: sizes, modes, groups, containers, scrolling and order.</summary>
[TestClass]
public sealed class GridViewOptionTests
{
    private sealed record Photo(int Id, string Name, string Month);

    private static List<Photo> Photos(int count, int perMonth = 7) => Enumerable.Range(0, count)
        .Select(i => new Photo(i, "P" + i.ToString(CultureInfo.InvariantCulture), "M" + (i / perMonth).ToString(CultureInfo.InvariantCulture))).ToList();

    /// <summary>Three columns of 100 by 60 tiles, 10 apart, in a window 320 by 200.</summary>
    private static (Harness Ui, GridViewNode<Photo, int> Grid) Open(Func<IEnumerable<Photo>> photos, Func<GridViewNode<Photo, int>, Node>? with = null, Func<Photo, Node>? template = null)
    {
        GridViewNode<Photo, int> grid = null!;
        Harness ui = Harness.Open(() =>
        {
            grid = GridView(photos, p => p.Id, template ?? (p => Text(p.Name)), 100, 60, 10);
            with?.Invoke(grid);
            return Column(grid.Grow()).AlignItems(Align.Stretch);
        }, 320, 200);
        return (ui, grid);
    }

    private static Node Tile(Harness ui, string name)
    {
        Node? node = TryFind<TextNode>(ui.Root, t => t.Content == name);
        while (node is not null && node.Size != new Size(100, 60))
            node = node.Parent;
        return node ?? throw new AssertFailedException("No tile shows " + name + ".");
    }

    private static Point At(Harness ui, string name) => Tile(ui, name).PointToWindow(default);

    private static bool Shows(Harness ui, string name) => TryFind<TextNode>(ui.Root, t => t.Content == name) is not null;

    private static void ClickTile(Harness ui, string name, KeyModifiers modifiers = KeyModifiers.None)
    {
        Point at = Tile(ui, name).PointToWindow(new Point(50, 30));
        foreach (PointerEventKind kind in new[] { PointerEventKind.Down, PointerEventKind.Up })
            ui.Window.Events.OnPointer(new PointerEvent(kind, at, PointerButton.Primary) { ClickCount = 1, Modifiers = modifiers });
        Finish(ui);
    }

    [TestMethod]
    public void SizesSpacingAndTheSelectionModeFollowState()
    {
        var size = new Signal<float>(100);
        var gap = new Signal<float>(10);
        var choosing = new Signal<bool>(false);
        List<Photo> photos = Photos(100);
        var (ui, grid) = Open(() => photos, g => g.ItemSize(() => new Size(size.Value, 60)).ItemSpacing(() => gap.Value)
            .Selects(() => choosing.Value, SelectionMode.Multiple, SelectionMode.None));
        using (ui)
        {
            SemanticTree tree = Activate(ui);
            Assert.IsNotNull(FindElement(tree, SemanticRole.ListItem, "P0"));
            ClickTile(ui, "P1");
            Assert.IsEmpty(grid.SelectedKeys);

            choosing.Value = true;
            size.Value = 70;
            gap.Value = 0;
            ui.Settle();
            Assert.AreEqual(4, grid.ColumnCount);
            Assert.AreEqual(SelectionMode.Multiple, grid.SelectionMode);
            Assert.AreEqual(70, grid.ItemWidth);
            Assert.IsNotNull(FindElement(tree, SemanticRole.ListBoxOption, "P0"));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => grid.ItemWidth = 0);
        }
    }

    [TestMethod]
    public void OnlyThePlatformsPrimaryModifierTogglesATile()
    {
        List<Photo> photos = Photos(6);
        var (ui, grid) = Open(() => photos, g => g.Selects(SelectionMode.Multiple));
        using (ui)
        {
            KeyModifiers primary = ui.Host.Input.PrimaryModifier;
            KeyModifiers other = primary == KeyModifiers.Control ? KeyModifiers.Meta : KeyModifiers.Control;
            ClickTile(ui, "P0");
            ClickTile(ui, "P1", primary);
            CollectionAssert.AreEquivalent(new[] { 0, 1 }, grid.SelectedKeys.ToArray());
            ClickTile(ui, "P2", other);
            CollectionAssert.AreEquivalent(new[] { 2 }, grid.SelectedKeys.ToArray());

            PressKey(ui, NamedKey.ArrowRight, primary);
            CollectionAssert.AreEquivalent(new[] { 2 }, grid.SelectedKeys.ToArray(), "The primary modifier moves without selecting.");
            PressKey(ui, NamedKey.ArrowRight, other);
            CollectionAssert.AreEquivalent(new[] { 4 }, grid.SelectedKeys.ToArray());
        }
    }

    [TestMethod]
    public void InToggleModeAClickAndSpaceAddOrRemoveATileAndTheArrowsOnlyMove()
    {
        List<Photo> photos = Photos(9);
        var (ui, grid) = Open(() => photos, g => g.Selects(SelectionMode.Toggle));
        using (ui)
        {
            ClickTile(ui, "P0");
            ClickTile(ui, "P4");
            CollectionAssert.AreEquivalent(new[] { 0, 4 }, grid.SelectedKeys.ToArray());
            ClickTile(ui, "P0");
            PressKey(ui, NamedKey.ArrowRight);
            Assert.AreSame(Tile(ui, "P1"), ui.Host.FocusedNode);
            CollectionAssert.AreEquivalent(new[] { 4 }, grid.SelectedKeys.ToArray());
            ui.Window.Press(Key.Space);
            Finish(ui);
            CollectionAssert.AreEquivalent(new[] { 1, 4 }, grid.SelectedKeys.ToArray());
            Activate(ui);
            Assert.AreNotEqual(SemanticFlags.None, grid.SemanticRecord!.Properties.Flags & SemanticFlags.Multiselectable);
        }
    }

    [TestMethod]
    public void AnItemIsScrolledToAlsoBeforeTheFirstLayout()
    {
        var photos = new Signal<List<Photo>>(Photos(90));
        var (ui, grid) = Open(() => photos.Value, g =>
        {
            g.ScrollToItem(60, ScrollAlignment.Start);
            return g;
        });
        using (ui)
        {
            Assert.AreEqual(20 * 70, grid.Scroll.ScrollOffset.Y, "Row 20 of 60 px and 10 between.");
            grid.ScrollToItem(0);
            ui.Settle();
            Assert.AreEqual(0, grid.Scroll.ScrollOffset.Y);

            photos.Value = Photos(300);
            ui.Settle();
            grid.MoveCurrent(299);
            ui.Settle();
            Assert.AreEqual((true, 299), grid.CurrentItem);
            Assert.AreEqual(140, At(ui, "P299").Y, "Its end is at the viewport's.");
            Assert.ThrowsExactly<ArgumentException>(() => grid.ScrollToItem(1000));
        }
    }

    // ---- Groups ----

    [TestMethod]
    public void GroupsLieUnderHeadersAcrossTheGridAndAreVirtualized()
    {
        List<Photo> photos = Photos(700);
        var (ui, grid) = Open(() => photos, g => g.GroupBy(p => p.Month));
        using (ui)
        {
            // Seven in each: three rows of 60 and two gaps of 10 under a header of 48, and a gap before the next group.
            Assert.AreEqual(new Point(0, 48), At(ui, "P0"));
            Assert.AreEqual(new Point(0, 188), At(ui, "P6"));
            Assert.IsFalse(Shows(ui, "M1"));
            Assert.AreEqual(100 * 248 + 99 * 10, grid.Scroll.ContentSize.Height);

            grid.Scroll.ScrollTo(0, 258 * 50, animate: false);
            Finish(ui);
            Assert.IsTrue(Shows(ui, "M50"));
            Assert.IsFalse(Shows(ui, "M0"), "A header out of view is gone.");
            Assert.AreEqual(new Point(0, 48), At(ui, "P350"));

            var tree = Activate(ui);
            Assert.IsNotNull(FindElement(tree, SemanticRole.Heading, "M50"));
        }
    }

    [TestMethod]
    public void AGroupsHeaderStaysAtTheTopUntilItsGroupLeaves()
    {
        List<Photo> photos = Photos(70);
        var (ui, grid) = Open(() => photos, g => g.GroupBy(p => p.Month, m => Text("Month " + m)));
        using (ui)
        {
            Node Header(string text)
            {
                Node node = Find<TextNode>(ui.Root, t => t.Content == text);
                while (node.Size.Width < 320)
                    node = node.Parent!;
                return node;
            }

            grid.Scroll.ScrollTo(0, 100, animate: false);
            Finish(ui);
            Assert.AreEqual(0, Header("Month M0").PointToWindow(default).Y);
            Point under = new(50, 20); // Where a tile is scrolled under the header.
            foreach (PointerEventKind kind in new[] { PointerEventKind.Down, PointerEventKind.Up })
                ui.Window.Events.OnPointer(new PointerEvent(kind, under, PointerButton.Primary) { ClickCount = 1 });
            Finish(ui);
            Assert.IsEmpty(grid.SelectedKeys, "What is under the header is not clicked.");

            grid.Scroll.ScrollTo(0, 230, animate: false);
            Finish(ui);
            Assert.AreEqual(248 - 48 - 230, Header("Month M0").PointToWindow(default).Y, "Pushed out by its group's end.");
            Assert.AreEqual(258 - 230, Header("Month M1").PointToWindow(default).Y);
        }
    }

    [TestMethod]
    public void TheArrowsAndRangesGoThroughGroupsAsThroughOneGrid()
    {
        List<Photo> photos = Photos(21);
        var (ui, grid) = Open(() => photos, g => g.GroupBy(p => p.Month).Selects(SelectionMode.Multiple));
        using (ui)
        {
            void Go(NamedKey key, int expected, KeyModifiers modifiers = KeyModifiers.None)
            {
                PressKey(ui, key, modifiers);
                Assert.AreEqual(expected, grid.CurrentItem.Key, key.ToString());
            }

            ClickTile(ui, "P5"); // The third column of the second row; the third row has one tile.
            Go(NamedKey.ArrowDown, 6);
            Go(NamedKey.ArrowDown, 7);
            Go(NamedKey.ArrowUp, 6);
            Go(NamedKey.ArrowRight, 7);
            Assert.IsGreaterThanOrEqualTo(48f, At(ui, "P7").Y, "Not under its header.");
            ClickTile(ui, "P6");
            Go(NamedKey.ArrowRight, 7, KeyModifiers.Shift);
            Go(NamedKey.ArrowRight, 8, KeyModifiers.Shift);
            CollectionAssert.AreEquivalent(new[] { 6, 7, 8 }, grid.SelectedKeys.ToArray());
        }
    }

    [TestMethod]
    public void ItemsOfAGroupComeTogetherAndMoveWhenTheirGroupChanges()
    {
        var photos = new Signal<List<Photo>>([new(0, "a", "X"), new(1, "b", "Y"), new(2, "c", "X")]);
        var (ui, _) = Open(() => photos.Value, g => g.GroupBy(p => p.Month));
        using (ui)
        {
            Assert.AreEqual(At(ui, "a").Y, At(ui, "c").Y);
            Assert.IsGreaterThan(At(ui, "a").Y, At(ui, "b").Y);
            photos.Value = [new(0, "a", "X"), new(1, "b", "Y"), new(2, "c", "Y")];
            ui.Settle();
            Assert.AreEqual(At(ui, "b").Y, At(ui, "c").Y);
            photos.Value = [];
            ui.Settle();
            Assert.IsFalse(Shows(ui, "X"));
        }
    }

    // ---- Around and on the tiles ----

    [TestMethod]
    public void AHeaderAndAFooterScrollWithTheTiles()
    {
        List<Photo> photos = Photos(30);
        var (ui, grid) = Open(() => photos, g => g.Header(Slot(() => Text("Album").Height(40))).Footer("The end"));
        using (ui)
        {
            Assert.AreEqual(40, At(ui, "P0").Y);
            Assert.IsGreaterThan(40 + 690f, grid.Scroll.ContentSize.Height);
            ClickTile(ui, "P3");
            PressKey(ui, NamedKey.End);
            PressKey(ui, NamedKey.Home);
            Assert.AreEqual(0, grid.Scroll.ScrollOffset.Y, "The first row brings the header.");
        }
    }

    [TestMethod]
    public void TheMenuKeyOpensTheMenuOfTheTileOrOfWhatTheTemplateMade()
    {
        var asked = new List<string>();
        List<Photo> photos = Photos(6);
        Node Ask(Node node, string who) => node.OnContextRequested(e =>
        {
            asked.Add(who);
            e.Handled = who != "content 1";
        });
        var (ui, _) = Open(() => photos, g => g.ItemContainer((p, tile) => Ask(tile, "tile " + p.Id)), p => Ask(Text(p.Name), "content " + p.Id));
        using (ui)
        {
            ClickTile(ui, "P0");
            PressKey(ui, NamedKey.ContextMenu);
            PressKey(ui, NamedKey.ArrowRight);
            PressKey(ui, NamedKey.F10, KeyModifiers.Shift);
            Assert.AreEqual("content 0, content 1, tile 1", string.Join(", ", asked));
        }
    }

    [TestMethod]
    public void AToolTipOfATileOrOfItsContentShowsWhenTheKeyboardReachesIt()
    {
        List<Photo> photos = Photos(6);
        foreach (bool onTile in new[] { true, false })
        {
            var (ui, _) = Open(() => photos, g => onTile ? g.ItemContainer((p, tile) => tile.ToolTip("Tip")) : g,
                p => onTile ? Text(p.Name) : Text(p.Name).ToolTip("Tip"));
            using (ui)
            {
                PressKey(ui, NamedKey.Tab);
                ui.Window.Wait(TimeSpan.FromSeconds(2));
                ui.Pump();
                Assert.HasCount(1, ui.Window.Popups, onTile ? "On the tile." : "On its content.");
            }
        }
    }

    [TestMethod]
    public void ADisabledTileIsPassedOverAndNotClicked()
    {
        List<Photo> photos = Photos(6);
        var (ui, grid) = Open(() => photos, g => g.ItemContainer((p, tile) => tile.Enabled(p.Id != 1)));
        using (ui)
        {
            ClickTile(ui, "P1");
            Assert.IsEmpty(grid.SelectedKeys);
            ClickTile(ui, "P0");
            PressKey(ui, NamedKey.ArrowRight);
            CollectionAssert.AreEqual(new[] { 2 }, grid.SelectedKeys.ToArray());
            PressKey(ui, NamedKey.ArrowLeft);
            CollectionAssert.AreEqual(new[] { 0 }, grid.SelectedKeys.ToArray());
        }
    }

    [TestMethod]
    public void ATileMadeForAnItemIsMadeAgainWhenTheItemChangesAndKeepsTheFocus()
    {
        var photos = new Signal<List<Photo>>(Photos(3));
        var tips = new List<string>();
        var (ui, _) = Open(() => photos.Value, g => g.ItemContainer((p, _) => tips.Add(p.Name)));
        using (ui)
        {
            ClickTile(ui, "P1");
            photos.Value = [new(0, "P0", "M0"), new(1, "New", "M0"), new(2, "P2", "M0")];
            ui.Settle();
            Assert.AreEqual("New", tips[^1]);
            Assert.HasCount(4, tips);
            Assert.AreSame(Tile(ui, "New"), ui.Host.FocusedNode);
        }
    }

    private sealed class NoMark : GridViewPresenter
    {
        public override float ContentInset => 0;

        public override Node? SelectionMark() => null;
    }

    [TestMethod]
    public void TheMarkTheStyleAndThePresenterCanBeReplaced()
    {
        List<Photo> photos = Photos(3);
        Style chosen = new Style().Background(ThemeColors.Accent);
        bool Marked(Harness ui) => TryFind<IconNode>(ui.Root, i => i.IsEffectivelyVisible) is not null;

        var (ui, _) = Open(() => photos);
        using (ui)
        {
            ClickTile(ui, "P0");
            Assert.IsTrue(Marked(ui));
        }

        (ui, _) = Open(() => photos, g => g.ShowsCheckmark(false).ItemStyle((_, selected) => selected ? chosen : null));
        using (ui)
        {
            ClickTile(ui, "P0");
            Assert.IsFalse(Marked(ui));
            Assert.AreEqual(ui.Host.Theme.Get(ThemeColors.Accent), Tile(ui, "P0").StyleDataOrNull!.Current.Background);
        }

        (ui, _) = Open(() => photos, g => g.Presenter(new NoMark()));
        using (ui)
        {
            ClickTile(ui, "P0");
            Assert.IsNull(TryFind<IconNode>(ui.Root));
            Assert.AreEqual(100, Find<TextNode>(ui.Root, t => t.Content == "P0").Parent!.Size.Width);
        }
    }

    [TestMethod]
    public void TypingMovesToTheItemThatStartsWithIt()
    {
        List<Photo> photos = [new(0, "Apple", ""), new(1, "Birch", ""), new(2, "Beech", ""), new(3, "Cedar", "")];
        var (ui, grid) = Open(() => photos, g => g.TypeAheadText(p => p.Name));
        using (ui)
        {
            ClickTile(ui, "Apple");
            ui.Window.Press(Key.FromCodePoint('b'));
            Finish(ui);
            Assert.AreEqual(1, grid.CurrentItem.Key);
            ui.Window.Press(Key.FromCodePoint('e'));
            Finish(ui);
            Assert.AreEqual(2, grid.CurrentItem.Key);
        }
    }

    // ---- Order ----

    [TestMethod]
    public void ADraggedTileGoesBetweenTheOthers()
    {
        var photos = new StateList<Photo>(Photos(6));
        var (ui, _) = Open(() => photos, g => g.OnReorder(e =>
        {
            photos.RemoveAt(e.SourceIndex);
            photos.Insert(e.TargetIndex, e.Item);
        }, canDrag: p => p.Id != 5, canDrop: e => e.Target.Id != 3));
        using (ui)
        {
            string Order() => string.Join(' ', photos.Select(p => p.Id));
            Point Within(string name, float x) => Tile(ui, name).PointToWindow(new Point(x, 30));
            void Lift(string name)
            {
                Point at = Within(name, 50);
                ui.Window.Move(at);
                ui.Window.Down(at);
                ui.Window.Move(new Point(at.X + ui.Window.DragThreshold + 4, at.Y));
                Finish(ui);
            }

            Color line = ui.Host.Theme.Get(ListViewStyles.DropIndicator);
            bool Marked() => ui.Scene.Quads.ToArray().Any(q => q.Background == line && q.Bounds.Width == 2);

            Lift("P0");
            IPlatformDragSource drag = ui.Window.ActiveDrag!;
            var data = new TestDragData(drag);
            ui.Window.DragEnter(data, Within("P0", 50), drag.AllowedEffects);
            Assert.AreEqual(DragEffects.None, ui.Window.DragOver(Within("P1", 10), drag.AllowedEffects), "Where it is.");
            Assert.AreEqual(DragEffects.None, ui.Window.DragOver(Within("P3", 90), drag.AllowedEffects), "Refused.");
            Assert.AreEqual(DragEffects.Move, ui.Window.DragOver(Within("P4", 90), drag.AllowedEffects));
            Finish(ui);
            Assert.IsTrue(Marked());
            ui.Window.EndDrag(ui.Window.DropAt(Within("P4", 90), drag.AllowedEffects));
            Finish(ui);
            Assert.AreEqual("1 2 3 4 0 5", Order());
            Assert.IsFalse(Marked());

            int drags = ui.Window.BeginDragCalls;
            Lift("P5");
            ui.Window.Up(Within("P5", 60));
            Assert.AreEqual(drags, ui.Window.BeginDragCalls);
        }
    }

    [TestMethod]
    public void TheGridGoesOnScrollingWhileADragRestsNearItsEdge()
    {
        List<Photo> photos = Photos(60);
        var (ui, grid) = Open(() => photos, g => g.OnReorder(_ => { }));
        using (ui)
        {
            Point at = Tile(ui, "P0").PointToWindow(new Point(50, 30));
            ui.Window.Move(at);
            ui.Window.Down(at);
            ui.Window.Move(new Point(at.X + ui.Window.DragThreshold + 4, at.Y));
            Finish(ui);
            IPlatformDragSource drag = ui.Window.ActiveDrag!;
            ui.Window.DragEnter(new TestDragData(drag), at, drag.AllowedEffects);
            ui.Window.DragOver(new Point(50, 195), drag.AllowedEffects);
            Tick(ui, 10);
            float after = grid.Scroll.CurrentOffsetUntracked.Y;
            Tick(ui, 10);
            Assert.IsGreaterThan(after + 20, grid.Scroll.CurrentOffsetUntracked.Y, "the pointer has not moved since");

            ui.Window.DragLeave();
            Tick(ui, 2);
            after = grid.Scroll.CurrentOffsetUntracked.Y;
            Tick(ui, 10);
            Assert.AreEqual(after, grid.Scroll.CurrentOffsetUntracked.Y, "the drag is elsewhere");
            ui.Window.EndDrag(DragEffects.None);
        }
    }

    [TestMethod]
    public void TilesSlideToTheirNewPlacesAndThoseAddedAndRemovedFade()
    {
        var photos = new StateList<Photo>(Photos(12));
        var (ui, grid) = Open(() => photos);
        using (ui)
        {
            Point first = At(ui, "P0"), second = At(ui, "P1"), third = At(ui, "P2"), below = At(ui, "P3");
            Node removed = Tile(ui, "P1");
            photos.RemoveAt(1);
            Assert.IsTrue(ui.Window.Frame());
            Assert.AreEqual(1, grid.ExitingCount);
            Assert.IsTrue(removed.IsExiting);
            Assert.AreEqual(second, removed.PointToWindow(default), "it fades out where it was");
            Step(ui, 3);
            Assert.AreEqual(first, At(ui, "P0"));
            Assert.IsTrue(At(ui, "P2").X is var x && x > second.X && x < third.X, "on its way");
            Finish(ui);
            Assert.AreEqual(0, grid.ExitingCount);
            Assert.IsNull(removed.Parent);
            Assert.AreEqual(second, At(ui, "P2"));
            Assert.AreEqual(third, At(ui, "P3"), "from the next row");

            photos.Insert(0, new Photo(100, "New", ""));
            ui.Window.Frame();
            Assert.IsLessThan(1, Tile(ui, "New").StyleDataOrNull!.Current.Opacity);
            Assert.AreEqual(first, At(ui, "New"), "it is in its place, and appears");
            Finish(ui);
            Assert.AreEqual(1, Tile(ui, "New").StyleDataOrNull!.Current.Opacity);
            Assert.AreEqual(below, At(ui, "P3"));

            grid.ItemMotion(null);
            photos.RemoveAt(0);
            ui.Window.Frame();
            Assert.AreEqual(0, grid.ExitingCount);
            Assert.AreEqual(first, At(ui, "P0"));
        }
    }

    [TestMethod]
    public void ATilesFillChangesAtOnceUnderThePointer()
    {
        List<Photo> photos = Photos(6);
        var (ui, _) = Open(() => photos);
        using (ui)
        {
            Node tile = Tile(ui, "P1");
            Point center = UITest.CenterOf(tile);
            ui.Window.Move(center.X, center.Y);
            Tick(ui);
            Color fill = ui.Host.Theme.Get(GridViewStyles.TileBackground.Hover);
            Assert.IsTrue(ui.Scene.Quads.ToArray().Any(q => q.Background == fill && q.Bounds.Width == 100), "as a list's row does");
        }
    }

    [TestMethod]
    public void TilesThatCanBeDraggedAreClickedAndTakeTheSelectionAlong()
    {
        List<Photo> photos = Photos(6);
        ListViewReorderEventArgs<Photo>? moved = null;
        var (ui, grid) = Open(() => photos, g => g.Selects(SelectionMode.Multiple)
            .DragItems(dragged => new DragContent { Text = () => string.Join(' ', dragged.Select(p => p.Name)) })
            .OnReorder(e => moved = e));
        using (ui)
        {
            ClickTile(ui, "P3");
            ClickTile(ui, "P1", ui.Host.Input.PrimaryModifier);
            CollectionAssert.AreEquivalent(new[] { 1, 3 }, grid.SelectedKeys.ToArray());

            Point at = UITest.CenterOf(Tile(ui, "P3"));
            ui.Window.Move(at);
            ui.Window.Down(at);
            ui.Window.Move(new Point(at.X + ui.Window.DragThreshold + 4, at.Y));
            Finish(ui);
            IPlatformDragSource drag = ui.Window.ActiveDrag!;
            Assert.AreEqual("P1 P3", drag.Provide(DataFormat.Text));
            ui.Window.DragEnter(new TestDragData(drag), at, drag.AllowedEffects);
            ui.Window.EndDrag(ui.Window.DropAt(Tile(ui, "P4").PointToWindow(new Point(90, 30)), drag.AllowedEffects));
            Finish(ui);
            CollectionAssert.AreEqual(new[] { 1, 3 }, moved!.Items.Select(p => p.Id).ToArray());
            Assert.AreEqual(3, moved.ItemsTargetIndex, "after the fourth, once both are out");
            CollectionAssert.AreEquivalent(new[] { 1, 3 }, grid.SelectedKeys.ToArray(), "a drag selects nothing");
        }
    }

    [TestMethod]
    public void OneSelectedTileIsBoundAsItsKeyOrNull()
    {
        var chosen = new Signal<int?>(2);
        List<Photo> photos = Photos(6);
        var (ui, grid) = Open(() => photos, g => g.Selects(() => chosen.Value, k => chosen.Value = k));
        using (ui)
        {
            CollectionAssert.AreEqual(new[] { 2 }, grid.SelectedKeys.ToArray());
            ClickTile(ui, "P0");
            Assert.AreEqual(0, chosen.Value);
            ClickTile(ui, "P0", ui.Host.Input.PrimaryModifier);
            Assert.IsNull(chosen.Value);
            Assert.IsEmpty(grid.SelectedKeys);
        }
    }

    [TestMethod]
    public void AltShiftAndAnArrowMovesATileAndItsFocus()
    {
        const KeyModifiers AltShift = KeyModifiers.Alt | KeyModifiers.Shift;
        var direction = new Signal<LayoutDirection>(LayoutDirection.LeftToRight);
        var photos = new StateList<Photo>(Photos(5));
        var (ui, grid) = Open(() => photos, g => g.Direction(() => direction.Value).OnReorder(e =>
        {
            photos.RemoveAt(e.SourceIndex);
            photos.Insert(e.TargetIndex, e.Item);
        }, canDrop: e => e.Target.Id != 4));
        using (ui)
        {
            string Order() => string.Join(' ', photos.Select(p => p.Id));
            ui.Window.Press(NamedKey.Tab);
            ui.Window.Press(NamedKey.ArrowRight, AltShift);
            ui.Window.Press(NamedKey.ArrowDown, AltShift);
            ui.Window.Press(NamedKey.ArrowRight, AltShift);
            Finish(ui);
            Assert.AreEqual("1 2 3 0 4", Order());
            ui.Window.Press(NamedKey.ArrowRight, AltShift);
            Finish(ui);
            Assert.AreEqual("1 2 3 0 4", Order(), "refused");
            Assert.AreEqual("2 3 4", string.Join(' ', ui.Window.Accessibility!.Announcements.Select(a => a.Message.Split("P0, Moved to position ")[1][..1])));
            Assert.AreEqual(0, grid.CurrentItem.Key);
            Assert.IsTrue(Tile(ui, "P0").IsFocused);

            direction.Value = LayoutDirection.RightToLeft;
            Finish(ui);
            ui.Window.Press(NamedKey.ArrowRight, AltShift);
            Finish(ui);
            Assert.AreEqual("1 2 0 3 4", Order(), "right is back in right-to-left layout");
        }
    }

    [TestMethod]
    public void TabEntersAtTheSelectedTileAndLeavesFromAnyOther()
    {
        List<Photo> photos = Photos(4);
        using Harness ui = Harness.Open(() => Column(
            Button("Before", () => { }),
            GridView(() => photos, p => p.Id, p => Text(p.Name), 100, 60, 10).Selects(() => 2, _ => { }).Grow(),
            Button("After", () => { })).AlignItems(Align.Stretch), 320, 260);
        string Focused() => Find<TextNode>(ui.Host.FocusedNode!).Content;
        ui.Window.Press(NamedKey.Tab);
        ui.Window.Press(NamedKey.Tab);
        Assert.AreEqual("P2", Focused());
        Tile(ui, "P0").Focus();
        ui.Window.Press(NamedKey.Tab);
        Assert.AreEqual("After", Focused(), "the grid is one stop");
    }
}
