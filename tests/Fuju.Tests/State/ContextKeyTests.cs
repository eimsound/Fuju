using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.State;

/// <summary>
/// <see cref="ContextKey{T}"/> and <c>.Provide</c>: a value handed down a subtree, read in <c>Build</c>, in bindings, in
/// lazily created list items and in popups, and followed as it changes.
/// </summary>
[TestClass]
public sealed class ContextKeyTests
{
    private static readonly ContextKey<string> Accent = new("none");

    private sealed class Reader : Component
    {
        public string AtBuild = "";
        public TextNode? Label;

        protected override Node Build()
        {
            AtBuild = Accent.Get();
            return Label = Text(() => Accent.Get());
        }
    }

    private sealed class Model : Observable
    {
        public string Name { get => Get(ref field); set => Set(ref field, value); } = "blue";
    }

    [TestMethod]
    public void ADescendantReadsTheNearestProvidedValueInBuildAndInBindings()
    {
        Reader inner = new(), outer = new(), outside = new();
        using var h = Harness.Open(() => Column(
            Column(outer, Column(inner).Provide(Accent, "inner")).Provide(Accent, "outer"),
            outside));

        Assert.AreEqual("outer", outer.AtBuild);
        Assert.AreEqual("inner", inner.AtBuild);
        Assert.AreEqual("none", outside.AtBuild);
        Assert.AreEqual("inner", inner.Label!.Content);
        Assert.AreEqual("none", outside.Label!.Content);
    }

    [TestMethod]
    public void ABindingFollowsATrackedProvidedValue()
    {
        var model = new Model();
        var reader = new Reader();
        using var h = Harness.Open(() => Column(reader).Provide(Accent, () => model.Name));
        Assert.AreEqual("blue", reader.Label!.Content);

        model.Name = "red";
        h.Settle();
        Assert.AreEqual("red", reader.Label.Content);
        Assert.AreEqual("blue", reader.AtBuild, "A read in Build takes the value once.");
    }

    [TestMethod]
    public void ASignalCanBeProvided()
    {
        var signal = new Signal<string>("one");
        var reader = new Reader();
        using var h = Harness.Open(() => Column(reader).Provide(Accent, signal));
        signal.Value = "two";
        h.Settle();
        Assert.AreEqual("two", reader.Label!.Content);
    }

    [TestMethod]
    public void ShowBranchesAndListItemsCreatedLaterSeeTheirAncestors()
    {
        var shown = new Signal<bool>(false);
        Reader? inBranch = null;
        var items = new List<int> { 1, 2, 3 };
        var inItems = new List<Reader>();
        using var h = Harness.Open(() => Column(
            Show(() => shown.Value, () => inBranch = new Reader()),
            List(() => items, i => i, i => { var r = new Reader(); inItems.Add(r); return r; }).Height(100))
            .Provide(Accent, "app"));

        shown.Value = true;
        h.Settle();
        Assert.AreEqual("app", inBranch!.AtBuild);
        Assert.IsTrue(inItems.Count > 0);
        foreach (Reader r in inItems)
            Assert.AreEqual("app", r.AtBuild);
    }

    private sealed class Tiles : Component
    {
        public readonly List<string> Read = [];

        // For runs its first items while Build runs, before the For is in the tree: they read through the component.
        protected override Node Build() => Column(For(() => new[] { 1, 2 }, i => i, i => { Read.Add(Accent.Get()); return Text("tile"); }));
    }

    [TestMethod]
    public void ItemsAFragmentBuildsBeforeItIsMountedReadThroughTheComponent()
    {
        var tiles = new Tiles();
        using var h = Harness.Open(() => Column(tiles).Provide(Accent, "app"));
        CollectionAssert.AreEqual(new[] { "app", "app" }, tiles.Read);
    }

    [TestMethod]
    public void APopupsContentSeesWhatItsDeclaringSubtreeProvides()
    {
        var open = new Signal<bool>(false);
        Reader? inPopup = null;
        using var h = Harness.Open(() => Column(
            Text("anchor"),
            ShowPopup(() => open.Value, () => inPopup = new Reader()))
            .Provide(Accent, "declared"));

        open.Value = true;
        h.Settle();
        Assert.IsNotNull(inPopup);
        Assert.AreEqual("declared", inPopup.AtBuild);
        Assert.AreEqual("declared", inPopup.Label!.Content);
    }

    [TestMethod]
    public void ReadingFromANodeNotInATreeThrowsInsteadOfReturningTheDefault()
    {
        TextNode detached = Text("x");
        var e = Assert.ThrowsExactly<InvalidOperationException>(() => Accent.Get(detached));
        StringAssert.Contains(e.Message, "key.Get()");
    }

    [TestMethod]
    public void ReadingWithoutAScopeThrows()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => Accent.Get());
    }

    [TestMethod]
    public void AnExplicitNodeReadWorksOnceMounted()
    {
        TextNode? leaf = null;
        using var h = Harness.Open(() => Column(leaf = Text("x")).Provide(Accent, "here"));
        Assert.AreEqual("here", Accent.Get(leaf!));
    }

    [TestMethod]
    public void ProvidingANewKeyOnAMountedNodeThrows()
    {
        ColumnLayout? column = null;
        using var h = Harness.Open(() => column = Column(Text("x")));
        Assert.ThrowsExactly<InvalidOperationException>(() => column!.Provide(Accent, "late"));
    }

    [TestMethod]
    public void ANodeThatProvidesNothingHasNoOutOfLineData()
    {
        TextNode text = Text("plain");
        Assert.IsNull(text.Provisions);
    }

    [TestMethod]
    public void SecondaryWindowOpenedByShowWindowReadsStaticAndReactiveProvidedContextValues()
    {
        var secondaryKey = new ContextKey<string>("default");
        var dynamicValue = new Signal<string>("v1");
        string? seenStatic = null;
        TextNode? reactiveLabel = null;
        using var h = Harness.Open(() => Column(
            ShowWindow(() => true, new Window("Secondary", new Size(200, 100), () =>
            {
                seenStatic = Accent.Get();
                return reactiveLabel = Text(() => secondaryKey.Get());
            })))
            .Provide(Accent, "app-static")
            .Provide(secondaryKey, () => dynamicValue.Value));

        Assert.AreEqual("app-static", seenStatic);
        Assert.IsNotNull(reactiveLabel);
        Assert.AreEqual("v1", reactiveLabel.Content);

        dynamicValue.Value = "v2";
        h.Settle();
        Assert.AreEqual("v2", reactiveLabel.Content);
    }
}
