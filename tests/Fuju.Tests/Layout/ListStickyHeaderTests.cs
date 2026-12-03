using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Layout;

/// <summary>
/// Sticky group headers for the lazy <see cref="ListNode"/>: pinning, push-up transition, per-child
/// clipping, hit testing, fixed and variable extents, <see cref="StateList{T}"/> splices, right-to-left
/// layout, <see cref="ScrollBarMode.AlwaysBeside"/> clearance, retained-paint parity and steady-frame allocation.
/// </summary>
[TestClass]
public sealed class ListStickyHeaderTests
{
    private static readonly Color RowRed = Color.Rgb(220, 30, 30);
    private static readonly Color HeaderBlue = Color.Rgb(30, 80, 220);

    [TestInitialize]
    public void Reset() => Scroller.ResetLatch();

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private sealed record Entry(int Id, bool IsHeader, string Label, int Section = 0);

    private static StateList<Entry> BuildSections(int sections, int itemsPerSection)
    {
        var entries = new StateList<Entry>();
        int id = 0;
        for (int s = 0; s < sections; s++)
        {
            entries.Add(new Entry(id++, true, "Header " + s, s));
            for (int i = 0; i < itemsPerSection; i++)
                entries.Add(new Entry(id++, false, "Item " + s + "." + i, s));
        }

        return entries;
    }

    private static Node NodeAt(ListNode list, int index) => list.Materialized.Single(m => m.Index == index).Node;

    [TestMethod]
    public void ActiveSectionHeaderPinsAtStartWhileScrollingThroughItems()
    {
        // Header 0 (height 30) + 15 items (height 20 each = 300) -> section 0 spans 0..330.
        // Header 16 starts at 330. Viewport height 200, overscan 120.
        var entries = BuildSections(sections: 5, itemsPerSection: 15);
        ListNode<Entry, int> list = null!;
        using var ui = Harness.Open(
            () => Column((list = List(() => entries, e => e.Id, e => Stack().Height(e.IsHeader ? 30 : 20))
                .StickyHeaders(e => e.IsHeader)).Grow()).AlignItems(Align.Stretch),
            width: 200, height: 200);

        Assert.AreEqual(0, list.PinnedHeaderIndex);
        Assert.AreEqual(0f, NodeAt(list, 0).Position.Y);

        // Scroll 50px: item 0 flow would be -50, still within overscan. Pinned at 0.
        ui.Window.Scroll(50, 50, 0, 50);
        ui.Settle();
        Assert.AreEqual(0, list.PinnedHeaderIndex);
        Assert.AreEqual(0f, NodeAt(list, 0).Position.Y);
        Assert.AreEqual(0f, list.ViewportStartOf(0));

        // Scroll far past overscan (200px): item 1 is destroyed, but header 0 stays materialized and pinned at Y=0.
        ui.Window.Scroll(50, 50, 0, 150);
        ui.Settle();
        Assert.AreEqual(0, list.PinnedHeaderIndex);
        Assert.IsNotNull(list.FindMaterializedNode(0));
        Assert.AreEqual(0f, NodeAt(list, 0).Position.Y);

        // Scroll into section 1 (offset 350: header 16 at 330 is past top).
        ui.Window.Scroll(50, 50, 0, 150);
        ui.Settle();
        Assert.AreEqual(16, list.PinnedHeaderIndex);
        Assert.AreEqual(0f, NodeAt(list, 16).Position.Y);
        Assert.IsNull(list.FindMaterializedNode(0), "The previous header is outside overscan and unpinned, so it is destroyed.");

        // Scroll back up to section 0.
        ui.Window.Scroll(50, 50, 0, -250);
        ui.Settle();
        Assert.AreEqual(0, list.PinnedHeaderIndex);
        Assert.AreEqual(0f, NodeAt(list, 0).Position.Y);
    }

    [TestMethod]
    public void NextHeaderPushesPinnedHeaderOutSmoothlyWithAndWithoutGap()
    {
        // With gap = 0: Header 0 (0..30), 5 items (20 each -> 30..130), Header 6 (130..160).
        var entries = BuildSections(sections: 4, itemsPerSection: 5);
        ListNode<Entry, int> list = null!;
        using (var ui = Harness.Open(
            () => Column((list = List(() => entries, e => e.Id, e => Stack().Height(e.IsHeader ? 30 : 20))
                .StickyHeaders(e => e.IsHeader)).Grow()).AlignItems(Align.Stretch),
            width: 200, height: 200))
        {
            // Scroll to 112: Header 6 natural Y = 130 - 112 = 18. Header 0 should push up to 18 - 30 = -12.
            ui.Window.Scroll(50, 50, 0, 112);
            ui.Settle();
            Assert.AreEqual(0, list.PinnedHeaderIndex);
            Assert.AreEqual(18f, NodeAt(list, 6).Position.Y, 0.001f);
            Assert.AreEqual(-12f, NodeAt(list, 0).Position.Y, 0.001f);

            // Scroll 13px further (125): Header 6 at Y = 5, Header 0 at Y = -25.
            ui.Window.Scroll(50, 50, 0, 13);
            ui.Settle();
            Assert.AreEqual(0, list.PinnedHeaderIndex);
            Assert.AreEqual(5f, NodeAt(list, 6).Position.Y, 0.001f);
            Assert.AreEqual(-25f, NodeAt(list, 0).Position.Y, 0.001f);

            // Scroll 5px further (130): Header 6 reaches Y = 0 and takes over as pinned header.
            ui.Window.Scroll(50, 50, 0, 5);
            ui.Settle();
            Assert.AreEqual(6, list.PinnedHeaderIndex);
            Assert.AreEqual(0f, NodeAt(list, 6).Position.Y, 0.001f);
        }

        // With gap = 10: Header 0 (0..30), item 1 (40..60), Header 2 (70..100).
        var gapped = BuildSections(sections: 6, itemsPerSection: 1);
        using (var ui = Harness.Open(
            () => Column((list = List(() => gapped, e => e.Id, e => Stack().Height(e.IsHeader ? 30 : 20))
                .Gap(10).StickyHeaders(e => e.IsHeader)).Grow()).AlignItems(Align.Stretch),
            width: 200, height: 150))
        {
            // Scroll to 64: item 1 is -24..-4 (completely past top), gap is -4..6, Header 2 is at Y = 6..36.
            // Header 0 must STILL be active (not replaced early by Header 2!) and pushed to 6 - 30 = -24.
            ui.Window.Scroll(50, 50, 0, 64);
            ui.Settle();
            Assert.AreEqual(0, list.PinnedHeaderIndex);
            Assert.AreEqual(6f, NodeAt(list, 2).Position.Y, 0.001f);
            Assert.AreEqual(-24f, NodeAt(list, 0).Position.Y, 0.001f);

            // Scroll 6px further (70): Header 2 reaches Y = 0 and takes over cleanly.
            ui.Window.Scroll(50, 50, 0, 6);
            ui.Settle();
            Assert.AreEqual(2, list.PinnedHeaderIndex);
            Assert.AreEqual(0f, NodeAt(list, 2).Position.Y, 0.001f);
        }
    }

    [TestMethod]
    public void HitTestingAndInputRoutingHitPinnedHeaderNotOccludedRow()
    {
        var entries = BuildSections(sections: 3, itemsPerSection: 6);
        int headerClicks = 0;
        int rowClicks = 0;
        int nextHeaderClicks = 0;
        ListNode<Entry, int> list = null!;
        using var ui = Harness.Open(
            () => Column((list = List(() => entries, e => e.Id, e =>
            {
                if (e.IsHeader)
                    return Stack().Height(30).Clickable(() => { if (e.Section == 0) headerClicks++; else nextHeaderClicks++; });
                return Stack().Height(20).Clickable(() => rowClicks++);
            }).StickyHeaders(e => e.IsHeader)).Grow()).AlignItems(Align.Stretch),
            width: 200, height: 150);

        // Scroll by 40: item 2 is positioned at flow Y = 10..30 directly behind pinned Header 0 (0..30).
        ui.Window.Scroll(50, 50, 0, 40);
        ui.Settle();

        Node header0 = NodeAt(list, 0);
        Node item2 = NodeAt(list, 2);
        Node item3 = NodeAt(list, 3);

        Assert.AreSame(header0, ui.Host.HitTest(new Point(100, 15)), "Point in pinned header region hits pinned header.");
        Assert.AreSame(item3, ui.Host.HitTest(new Point(100, 35)), "Point below pinned header hits visible row.");

        ui.Window.Move(100, 15);
        ui.Settle();
        Assert.IsTrue(header0.IsHovered);
        Assert.IsFalse(item2.IsHovered);

        ui.Window.Click(100, 15);
        ui.Settle();
        Assert.AreEqual(1, headerClicks);
        Assert.AreEqual(0, rowClicks);

        ui.Window.Click(100, 35);
        ui.Settle();
        Assert.AreEqual(1, rowClicks);

        // Scroll into push-up: Header 7 (flow 30 + 6*20 = 150) at Y = 18..48 (scroll = 132), Header 0 at -12..18.
        ui.Window.Scroll(50, 50, 0, 92);
        ui.Settle();
        Assert.AreSame(header0, ui.Host.HitTest(new Point(100, 10)), "Visible bottom part of pushed Header 0 still receives hits.");
        Assert.AreSame(NodeAt(list, 7), ui.Host.HitTest(new Point(100, 25)), "Pushing Header 7 receives hits immediately below Header 0.");
        ui.Window.Click(100, 25);
        ui.Settle();
        Assert.AreEqual(1, nextHeaderClicks);
    }

    [TestMethod]
    public void NarrowStickyHeaderBandDoesNotLeakClicksToClippedUnderlyingRow()
    {
        var entries = BuildSections(sections: 2, itemsPerSection: 8);
        int rowClicks = 0;
        ListNode<Entry, int> list = null!;
        using var ui = Harness.Open(
            () => Column((list = List(() => entries, e => e.Id, e =>
                e.IsHeader
                    ? Stack().Width(80).Height(30)
                    : Stack().Width(200).Height(20).Clickable(() => rowClicks++))
                .AlignItems(Align.Start).StickyHeaders(e => e.IsHeader)).Grow()).AlignItems(Align.Stretch),
            width: 200, height: 150);

        ui.Window.Scroll(50, 50, 0, 40);
        ui.Settle();

        // x=150 is beside the 80px narrow pinned header, inside the 0..30 band where item 2 is clipped out.
        Assert.AreSame(list, ui.Host.HitTest(new Point(150, 15)), "Beside narrow sticky header hits list container, not clipped row.");
        ui.Window.Click(150, 15);
        ui.Settle();
        Assert.AreEqual(0, rowClicks);
    }

    [TestMethod]
    public void FixedExtentStickyHeadersSupportExactJumpsAndPushUp()
    {
        // 10,000 entries: 1 header every 10 items, uniform fixed extent 24.
        var entries = BuildSections(sections: 1000, itemsPerSection: 9);
        ListNode<Entry, int> list = null!;
        using var ui = Harness.Open(
            () => Column((list = List(() => entries, e => e.Id, e => Stack().Height(e.IsHeader ? 40 : 12))
                .ItemExtent(24).StickyHeaders(e => e.IsHeader)).Grow()).AlignItems(Align.Stretch),
            width: 200, height: 240);

        Assert.AreEqual(24f, NodeAt(list, 0).Size.Height);
        Assert.AreEqual(240_000f, list.ContentSize.Height);

        // Jump to offset 120_100: index 5004 (section 500 starts at index 5000, offset 120_000).
        list.ScrollTo(0, 120_100);
        ui.Settle();
        Assert.AreEqual(5000, list.PinnedHeaderIndex);
        Assert.AreEqual(0f, NodeAt(list, 5000).Position.Y, 0.001f);
        Assert.AreEqual(24f, NodeAt(list, 5000).Size.Height);

        // Scroll to 120_230: Header 5010 (at 120_240) is at Y = 10, pushing Header 5000 to Y = -14.
        ui.Window.Scroll(50, 50, 0, 130);
        ui.Settle();
        Assert.AreEqual(5000, list.PinnedHeaderIndex);
        Assert.AreEqual(10f, NodeAt(list, 5010).Position.Y, 0.001f);
        Assert.AreEqual(-14f, NodeAt(list, 5000).Position.Y, 0.001f);
    }

    [TestMethod]
    public void VariableExtentStickyHeadersKeepVisibleContentStableWhenHeadersMeasure()
    {
        // Header height 38, item heights alternate 18 and 42.
        var entries = BuildSections(sections: 100, itemsPerSection: 20);
        ListNode<Entry, int> list = null!;
        using var ui = Harness.Open(
            () => Column((list = List(() => entries, e => e.Id, e =>
                Stack().Height(e.IsHeader ? 38 : (e.Id % 2 == 0 ? 18 : 42)))
                .StickyHeaders(e => e.IsHeader)).Grow()).AlignItems(Align.Stretch),
            width: 200, height: 200);

        list.ScrollToIndex(50 * 21 + 10);
        ui.Settle();
        Assert.AreEqual(50 * 21, list.PinnedHeaderIndex);
        Assert.AreEqual(38f, NodeAt(list, 50 * 21).Size.Height);

        // Scroll backwards and forwards across unmeasured sections; visible rows must move by exact delta.
        for (int step = 0; step < 30; step++)
        {
            float delta = step < 15 ? -19 : 17;
            Dictionary<int, float> visible = list.Materialized
                .Where(m => m.Index != list.PinnedHeaderIndex && m.Node.Position.Y + m.Node.Size.Height > 38 && m.Node.Position.Y < 200)
                .ToDictionary(m => m.Index, m => m.Node.Position.Y);
            ui.Window.Scroll(50, 50, 0, delta);
            ui.Settle();
            foreach ((int index, float y) in visible)
            {
                if (index == list.PinnedHeaderIndex)
                {
                    Assert.AreEqual(0f, NodeAt(list, index).Position.Y, 0.001f);
                    continue;
                }

                Assert.AreEqual(y - delta, NodeAt(list, index).Position.Y, 0.001f);
            }
        }
    }

    [TestMethod]
    public void ItemsBeforeFirstHeaderHaveNoPinnedHeaderUntilHeaderReachesTop()
    {
        var entries = new StateList<Entry>
        {
            new(0, false, "Intro 0"),
            new(1, false, "Intro 1"),
            new(2, true, "Section A"),
        };
        for (int i = 3; i < 30; i++)
            entries.Add(new Entry(i, false, "Item " + i));

        ListNode<Entry, int> list = null!;
        using var ui = Harness.Open(
            () => Column((list = List(() => entries, e => e.Id, e => Stack().Height(e.IsHeader ? 30 : 20))
                .StickyHeaders(e => e.IsHeader)).Grow()).AlignItems(Align.Stretch),
            width: 200, height: 200);

        Assert.AreEqual(-1, list.PinnedHeaderIndex);
        Assert.AreEqual(40f, NodeAt(list, 2).Position.Y);

        ui.Window.Scroll(50, 50, 0, 25);
        ui.Settle();
        Assert.AreEqual(-1, list.PinnedHeaderIndex);
        Assert.AreEqual(15f, NodeAt(list, 2).Position.Y);

        ui.Window.Scroll(50, 50, 0, 20);
        ui.Settle();
        Assert.AreEqual(2, list.PinnedHeaderIndex);
        Assert.AreEqual(0f, NodeAt(list, 2).Position.Y);
    }

    [TestMethod]
    public void StateListSpliceUpdatesMaintainHeadersWithoutReevaluatingSurvivingItems()
    {
        var entries = BuildSections(sections: 4, itemsPerSection: 10);
        int predicateCalls = 0;
        ListNode<Entry, int> list = null!;
        using var ui = Harness.Open(
            () => Column((list = List(() => entries, e => e.Id, e => Stack().Height(e.IsHeader ? 30 : 20))
                .StickyHeaders(e =>
                {
                    predicateCalls++;
                    return e.IsHeader;
                })).Grow()).AlignItems(Align.Stretch),
            width: 200, height: 200);

        // Scroll to section 1 (index 11..21), pinned header = 11.
        list.ScrollToIndex(14);
        ui.Settle();
        Assert.AreEqual(11, list.PinnedHeaderIndex);

        // Insert a new section header above the viewport inside section 1 (at index 12): predicate called once.
        predicateCalls = 0;
        entries.Insert(12, new Entry(999, true, "Inserted Header", 99));
        ui.Settle();
        Assert.AreEqual(1, predicateCalls, "Single insert evaluates isHeader only for the inserted item.");
        Assert.AreEqual(12, list.PinnedHeaderIndex, "Inserted header above viewport becomes the active pinned header.");
        Assert.AreEqual(0f, NodeAt(list, 12).Position.Y, 0.001f);

        // Remove the pinned header (at index 12): predicate called 0 times, reverts to header 11.
        predicateCalls = 0;
        entries.RemoveAt(12);
        ui.Settle();
        Assert.AreEqual(0, predicateCalls, "Remove evaluates isHeader zero times.");
        Assert.AreEqual(11, list.PinnedHeaderIndex);
        Assert.AreEqual(0f, NodeAt(list, 11).Position.Y, 0.001f);

        // Replace item 14 in-place with same key flipping IsHeader from false -> true: predicate called once.
        Entry old14 = entries[14];
        predicateCalls = 0;
        entries[14] = old14 with { IsHeader = true };
        ui.Settle();
        Assert.AreEqual(1, predicateCalls);

        // Scroll down past index 14 and confirm index 14 now acts as a sticky header.
        ui.Window.Scroll(50, 50, 0, 80);
        ui.Settle();
        Assert.AreEqual(14, list.PinnedHeaderIndex);
        Assert.AreEqual(0f, NodeAt(list, 14).Position.Y, 0.001f);

        // Move header 14 back out of the active range: predicate called 0 times.
        predicateCalls = 0;
        entries.Move(14, entries.Count - 1);
        ui.Settle();
        Assert.AreEqual(0, predicateCalls, "Move evaluates isHeader zero times.");
        Assert.AreEqual(11, list.PinnedHeaderIndex);
    }

    [TestMethod]
    public void BatchSpliceAndExitingPinnedHeaderStayConsistent()
    {
        var entries = BuildSections(sections: 3, itemsPerSection: 6);
        ListNode<Entry, int> list = null!;
        using var ui = Harness.Open(
            () => Column((list = List(() => entries, e => e.Id, e =>
                Stack().Height(e.IsHeader ? 30 : 20)
                    .Background(e.IsHeader ? HeaderBlue : RowRed)
                    .Exit(s => s.Opacity(0)))
                .StickyHeaders(e => e.IsHeader)).Grow()).AlignItems(Align.Stretch),
            width: 200, height: 150);

        ui.Window.Scroll(50, 50, 0, 40);
        ui.Settle();
        Assert.AreEqual(0, list.PinnedHeaderIndex);

        // Remove the currently pinned header (with an exit animation) and insert a new header at index 0.
        entries.RemoveAt(0);
        entries.Insert(0, new Entry(500, true, "New Header 0"));
        ui.Window.Frame();
        Assert.AreEqual(0, list.PinnedHeaderIndex);
        Assert.AreEqual(1, list.ExitingCount);
        SettleComparing(ui, "exiting old pinned header");
        Assert.AreEqual(0, list.ExitingCount);
    }

    [TestMethod]
    public void ScrollToIndexAndScrollIntoViewRevealItemsBelowPinnedHeader()
    {
        var entries = BuildSections(sections: 4, itemsPerSection: 10);
        ListNode<Entry, int> list = null!;
        using var ui = Harness.Open(
            () => Column((list = List(() => entries, e => e.Id, e => Stack().Height(e.IsHeader ? 30 : 20).Clickable(() => { }))
                .StickyHeaders(e => e.IsHeader)).Grow()).AlignItems(Align.Stretch),
            width: 200, height: 200);

        // ScrollToIndex on a regular item puts it immediately below its section's 30px pinned header.
        list.ScrollToIndex(15);
        ui.Settle();
        Assert.AreEqual(11, list.PinnedHeaderIndex);
        Assert.AreEqual(30f, NodeAt(list, 15).Position.Y, 0.001f);

        // ScrollToIndex on a header puts the header itself at Y = 0.
        list.ScrollToIndex(22);
        ui.Settle();
        Assert.AreEqual(22, list.PinnedHeaderIndex);
        Assert.AreEqual(0f, NodeAt(list, 22).Position.Y, 0.001f);

        // Scroll slightly past item 23 so item 23 is occluded behind pinned header 22, then ScrollIntoView(Nearest).
        ui.Window.Scroll(50, 50, 0, 40);
        ui.Settle();
        Node occluded = NodeAt(list, 23);
        Assert.IsLessThan(30f, occluded.Position.Y, "Item 23 is behind the 30px pinned header.");
        list.ScrollIntoView(occluded, ScrollAlignment.Nearest);
        ui.Settle();
        Assert.AreEqual(30f, occluded.Position.Y, 0.001f, "ScrollIntoView reveals occluded item below the pinned header.");
    }

    [TestMethod]
    public void PinnedHeaderIndexIsTrackedAndReconcilesAcrossSourceChanges()
    {
        var source = new Signal<Entry[]>(BuildSections(sections: 3, itemsPerSection: 6).ToArray());
        var observed = new List<int>();
        ListNode<Entry, int> list = null!;
        using var ui = Harness.Open(
            () => Column((list = List(() => source.Value, e => e.Id, e => Stack().Height(e.IsHeader ? 30 : 20))
                .StickyHeaders(e => e.IsHeader)).Grow()).AlignItems(Align.Stretch),
            width: 200, height: 150);

        using var scope = new Scope();
        scope.Run(() => Effect.Start(() => observed.Add(list.PinnedHeaderIndex)));
        Assert.AreEqual(0, observed[^1]);

        ui.Window.Scroll(50, 50, 0, 160);
        ui.Settle();
        Assert.AreEqual(7, list.PinnedHeaderIndex);
        Assert.AreEqual(7, observed[^1]);

        // Replace an item in-place via full array reconcile so its key survives with IsHeader toggled.
        Entry[] updated = (Entry[])source.Value.Clone();
        updated[8] = updated[8] with { IsHeader = true };
        source.Value = updated;
        ui.Settle();
        Assert.AreEqual(7, list.PinnedHeaderIndex);
        Assert.AreEqual(-10f, NodeAt(list, 7).Position.Y, 0.001f, "Newly promoted header 8 pushes header 7 up.");

        ui.Window.Scroll(50, 50, 0, 40);
        ui.Settle();
        Assert.AreEqual(8, list.PinnedHeaderIndex);
        Assert.AreEqual(8, observed[observed.Count - 1]);
    }
}
