using Fuju.Animation;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Testing.Tests;

/// <summary>A counter, as an application would write it, with test identifiers.</summary>
internal sealed partial class Counter : Component
{
    [State] public partial int Count { get; set; }

    protected override Node Build() =>
        Column(
            Text(() => "Clicked " + Count.ToString(System.Globalization.CultureInfo.InvariantCulture) + " times").TestId("count"),
            Row(
                Button("-", () => Count--).TestId("minus"),
                Button("+", () => Count++).TestId("plus")
            ).Gap(8)
        ).Padding(16).Gap(12);
}

internal sealed class CounterApp : App
{
    protected override Window MainWindow() => Window("Counter", new Size(320, 200), () => new Counter());
}

[TestClass]
public sealed class UITestTests
{
    private static readonly Color Red = Color.Rgb(255, 0, 0);
    private static readonly Color Blue = Color.Rgb(0, 0, 255);

    [TestMethod]
    public void ClicksByTextAndFindsByTestId()
    {
        using var ui = UITest.Mount(() => new Counter());
        ui.Click(ui.FindByText("+"));
        ui.Click(ui.FindByTestId("plus"));
        Assert.AreEqual("Clicked 2 times", ui.FindByTestId<TextNode>("count").Content);
        Assert.AreEqual(2, ui.Find<Counter>().Count);

        ui.Click(ui.FindByTestId("minus"));
        Assert.AreEqual("Clicked 1 times", ui.FindByTestId<TextNode>("count").Content);
    }

    [TestMethod]
    public void FindingReportsMissingAndAmbiguousNodes()
    {
        using var ui = UITest.Mount(() => Column(Text("a"), Text("a"), Text("b")));
        Assert.AreEqual(2, ui.FindAll<TextNode>().Count - 1);
        Assert.ThrowsExactly<UITestException>(() => ui.FindByText("a"));
        Assert.ThrowsExactly<UITestException>(() => ui.FindByText("c"));
        Assert.IsNull(ui.TryFind(n => n is TextNode { Content: "c" }));
        Assert.AreEqual("b", ui.Find<TextNode>(t => t.Content == "b").Content);
        Assert.HasCount(2, ui.FindAllContainingText("a"));
    }

    [TestMethod]
    public void ClickingAHiddenOrCoveredNodeFails()
    {
        int clicks = 0;
        StackLayout under = Stack().Width(40).Height(40).Clickable(() => clicks++);
        StackLayout hidden = Stack().Width(40).Height(40).Clickable(() => clicks++).Visible(false);
        StackLayout over = Stack().Width(40).Height(40).Background(Red);
        using var ui = UITest.Mount(() => Column(Stack(under, over), hidden));

        UITestException covered = Assert.ThrowsExactly<UITestException>(() => ui.Click(under));
        StringAssert.Contains(covered.Message, "covered");
        Assert.ThrowsExactly<UITestException>(() => ui.Click(hidden));
        Assert.AreEqual(0, clicks);
    }

    [TestMethod]
    public void ReadsInteractionStateAndFocus()
    {
        StackLayout first = Button("one", () => { });
        StackLayout second = Button("two", () => { });
        using var ui = UITest.Mount(() => Row(first, second));

        ui.Hover(first);
        Assert.IsTrue(first.IsHovered);
        Assert.IsFalse(second.IsHovered);
        ui.Unhover();
        Assert.IsFalse(first.IsHovered);

        ui.Tab();
        Assert.AreSame(first, ui.FocusedNode);
        Assert.IsTrue(first.IsFocusVisible, "focus that arrives by keyboard is visible");
        ui.Tab();
        Assert.IsTrue(second.IsFocused);
        ui.Tab(backward: true);
        Assert.IsTrue(first.IsFocused);

        ui.Window.KeyDown(Key.Space);
        Assert.IsTrue(first.IsPressed, "Space held on a focused button presses it");
        ui.Window.KeyUp(Key.Space);
        Assert.IsFalse(first.IsPressed);
    }

    [TestMethod]
    public void PressesKeysAndShortcuts()
    {
        var keys = new List<string>();
        int saves = 0;
        StackLayout box = Stack().Width(40).Height(40).Focusable()
            .OnKeyDown(e => keys.Add(e.Key.IsCharacter ? ((char)e.Key.CodePoint).ToString() : "named"))
            .Shortcut(new KeyChord(Key.FromCodePoint('s'), KeyModifiers.Control), () => saves++);
        using var ui = UITest.Mount(() => Stack(box));
        Assert.IsTrue(ui.Focus(box));

        ui.Press('x');
        ui.Press(NamedKey.ArrowLeft);
        ui.PressShortcut('s');
        CollectionAssert.AreEqual(new[] { "x", "named" }, keys.GetRange(0, 2));
        Assert.AreEqual(1, saves);
    }

    [TestMethod]
    public void ScrollsAScrollView()
    {
        ScrollViewNode scroll = ScrollView(Column(Stack().Height(1000).Width(100))).Height(100);
        using var ui = UITest.Mount(() => Column(scroll));
        ui.Scroll(scroll, 0, 40);
        Assert.AreEqual(40, scroll.ScrollOffset.Y, 0.01f);
    }

    [TestMethod]
    public void WaitsForBackgroundWorkAndAwaitedTasks()
    {
        var gate = new TaskCompletionSource();
        var saver = new Saver(gate.Task);
        using var ui = UITest.Mount(() => saver);

        ui.Click(ui.FindByText("Compute"));
        Assert.AreEqual(42, saver.Result, "RunUntilIdle waited for Background.Run and ran the continuation");

        ui.Click(ui.FindByText("Save"));
        Assert.AreEqual("saving", saver.Status);
        gate.SetResult();
        ui.RunUntilIdle();
        Assert.AreEqual("saved", saver.Status);

        Task<int> work = Background.Run(() => 7);
        Assert.AreEqual(7, ui.Await(work));
    }

    private sealed class Saver(Task gate) : Component
    {
        public int Result { get => Get(ref field); set => Set(ref field, value); }

        public string Status { get => Get(ref field); set => Set(ref field, value); } = "";

        protected override Node Build() => Column(
            Button("Compute", async () => Result = await Background.Run(() => { Thread.Yield(); return 42; })),
            Button("Save", async () =>
            {
                Status = "saving";
                await gate;
                Status = "saved";
            }));
    }

    [TestMethod]
    public void TimeMovesOnlyWhenTheTestMovesIt()
    {
        StackLayout box = Stack().Width(50).Height(50).Background(Color.Rgb(0, 0, 0))
            .Hover(s => s.Background(Color.Rgb(255, 255, 255)))
            .Transition(StyleProperties.Background, Motion.Milliseconds(64));
        using var ui = UITest.Mount(() => Stack(box), new TestOptions { FrameInterval = TimeSpan.FromMilliseconds(16) });

        ui.Hover(box);
        Assert.IsTrue(ui.Host.Clock.IsRunning);
        Pixel start = ui.Capture()[25, 25];
        ui.RunUntilIdle();
        Assert.AreEqual(start, ui.Capture()[25, 25], "nothing moves without AdvanceTime");

        ui.AdvanceTime(TimeSpan.FromMilliseconds(32));
        Assert.AreEqual(128, ui.Capture()[25, 25].R, 1, "half way after 32 of 64 ms");

        TimeSpan rest = ui.RunAnimations();
        Assert.AreEqual(TimeSpan.FromMilliseconds(32), rest);
        Assert.AreEqual(new Pixel(255, 255, 255, 255), ui.Capture()[25, 25]);
    }

    [TestMethod]
    public void TheManualClockDrivesDebouncedResources()
    {
        var loads = new List<string>();
        var query = new Signal<string>("a");
        using var ui = UITest.Mount(() => new ResourceHost(query, loads));
        var host = ui.Find<ResourceHost>();
        host.Start(ui.Time);
        ui.RunUntilIdle();
        Assert.HasCount(1, loads, "the first load starts at once");

        query.Value = "ab";
        ui.RunUntilIdle();
        ui.AdvanceTime(TimeSpan.FromMilliseconds(100));
        Assert.HasCount(1, loads, "still debouncing");
        ui.AdvanceTime(TimeSpan.FromMilliseconds(200));
        Assert.HasCount(2, loads);
        Assert.AreEqual("ab", loads[1]);
    }

    private sealed class ResourceHost(Signal<string> query, List<string> loads) : Component
    {
        public Resource<string>? Resource { get; private set; }

        protected override Node Build() => Column();

        public void Start(TimeProvider time) => Resource = Fuju.Resource.Create(
            () => query.Value,
            (q, _) =>
            {
                loads.Add(q);
                return Task.FromResult(q);
            },
            TimeSpan.FromMilliseconds(250),
            time);
    }

    [TestMethod]
    public void SwitchesAppearanceDirectionSizeAndScale()
    {
        StackLayout first = Stack().Width(40).Height(20);
        using var ui = UITest.Mount(() => Row(first, Stack().Width(40).Height(20)), new Size(200, 100));

        Assert.IsFalse(ui.Theme.IsDark);
        ui.Appearance = new SystemAppearance(IsDark: true);
        Assert.IsTrue(ui.Theme.IsDark);
        ui.SetThemeMode(ThemeMode.Light);
        Assert.IsFalse(ui.Theme.IsDark);

        Assert.AreEqual(0, UITest.BoundsOf(first).X);
        ui.Direction = LayoutDirection.RightToLeft;
        Assert.AreEqual(160, UITest.BoundsOf(first).X, "mirrored: the first child is at the right");

        ui.Size = new Size(300, 120);
        Assert.AreEqual(260, UITest.BoundsOf(first).X);
        ui.Scale = 2;
        Image image = ui.Capture();
        Assert.AreEqual(600, image.Width);
        Assert.AreEqual(240, image.Height);
    }

    [TestMethod]
    public void CapturesPixelsAtEveryScale()
    {
        using var ui = UITest.Mount(() => Stack(Stack().Width(10).Height(10).Background(Red)).Background(Blue), new Size(20, 20), new TestOptions { Scale = 2 });
        Image image = ui.Capture();
        Assert.AreEqual(40, image.Width);
        Assert.AreEqual(new Pixel(255, 0, 0, 255), image[5, 5]);
        Assert.AreEqual(new Pixel(255, 0, 0, 255), image[19, 19]);
        Assert.AreEqual(new Pixel(0, 0, 255, 255), image[21, 5]);
    }

    [TestMethod]
    public void MatchesAStoredReferenceImage()
    {
        using var ui = UITest.Mount(() => new Counter(), new Size(240, 120));
        ui.Click(ui.FindByText("+"));
        ui.Hover(ui.FindByText("-"));
        ui.AssertMatchesReference("counter-one-click");
    }

    [TestMethod]
    public void RunsAWholeApplication()
    {
        int seen = 0;
        UITest.Run(new CounterApp(), ui =>
        {
            Assert.AreEqual(new Size(320, 200), ui.Size);
            ui.Click(ui.FindByText("+"));
            seen = ui.Find<Counter>().Count;
        });
        Assert.AreEqual(1, seen);
    }

    [TestMethod]
    public void DragsThePointer()
    {
        StackLayout handle = Stack().Width(20).Height(20).Background(Red).Clickable(() => { });
        using var ui = UITest.Mount(() => Stack(handle), new Size(200, 100));
        ui.Drag(handle, new Point(110, 10), steps: 4);
        Assert.IsFalse(handle.IsPressed, "released at the end");
        Assert.IsFalse(handle.IsHovered, "the pointer ended outside it");
    }

    [TestMethod]
    public void TestsRunOneAfterAnother()
    {
        using (UITest.Mount(() => Text("first")))
        {
        }

        using var ui = UITest.Mount(() => Text("second"));
        Assert.AreEqual("second", ui.Find<TextNode>().Content);
    }
}
