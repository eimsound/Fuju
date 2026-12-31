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

[TestClass]
public sealed class UITestTests
{
    private static readonly Color Red = Color.Rgb(255, 0, 0);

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
    public void DraggingAndScrollingReachNodesByTestIdentifier()
    {
        var travelled = new List<Point>();
        using var ui = UITest.Mount(() => Column(
            Stack().Width(40).Height(40).Draggable(e => travelled.Add(e.Position)).TestId("grip"),
            Stack().Width(40).Height(40).TestId("goal"),
            ScrollView(Stack().Height(400)).Width(40).Height(40).TestId("log")));

        ui.Drag("grip", "goal");
        int moves = travelled.Count;
        Assert.IsGreaterThan(0, moves);
        ui.Drag("grip", new Point(100, 20), steps: 2);
        Assert.IsGreaterThan(moves, travelled.Count);

        ui.Scroll("log", 0, 30);
        ui.RunAnimations();
        Assert.AreEqual(30, ui.FindByTestId<ScrollViewNode>("log").ScrollOffset.Y);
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

    [TestMethod]
    public void RunUntilIdleIncludesWorkFinishingAfterUnmount()
    {
        using var ui = UITest.Mount(() => Stack());
        var gate = new TaskCompletionSource<int>();
        int saved = 0;
        var scope = new Scope(ui.Host.RootScope);
        Task save = scope.Run(async () => saved = await Background.Run(() => gate.Task));
        scope.Dispose();
        Assert.AreEqual(1, Background.PendingCount);

        gate.SetResult(42);
        ui.RunUntilIdle();
        Assert.IsTrue(save.IsCompletedSuccessfully);
        Assert.AreEqual(42, saved);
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

    [TestMethod]
    public void SinkAndNativeTextFieldOptionsReachTheWindow()
    {
        using (var ui = UITest.Mount(() => Column(TextField("alpha")), new TestOptions { PaintsIntoSink = true, NativeTextFields = true }))
        {
            Assert.IsGreaterThan(0, ui.Sink.FrameCount);
            Assert.AreEqual("alpha", ui.Window.NativeTextFields.Single().Text);
        }

        using var drawn = UITest.Mount(() => Column(TextField("alpha")));
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = drawn.Sink);
        Assert.IsEmpty(drawn.Window.NativeTextFields);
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
}
