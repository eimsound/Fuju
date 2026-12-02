using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.State;

/// <summary>
/// <c>For</c> and <c>List</c> when an item arrives with a known key but a different value: the item is built again from
/// the new value instead of showing the old one its template captured.
/// </summary>
[TestClass]
public sealed class KeyedValueTests
{
    private sealed record Todo(int Id, string Title, bool Done);

    private sealed class Model : Observable
    {
        public Todo[] Items { get => Get(ref field); set => Set(ref field, value); } = [new(1, "Milk", false), new(2, "Bread", false)];
    }

    [TestMethod]
    public void ForBuildsAnItemAgainWhenItsKeyArrivesWithADifferentValue()
    {
        var model = new Model();
        using var h = Harness.Open(() => Column(For(() => model.Items, t => t.Id, t => Text(t.Done ? t.Title + " (done)" : t.Title))));
        TextNode bread = h.All<TextNode>()[1];

        model.Items = [model.Items[0], model.Items[1] with { Done = true }];
        h.Settle();

        List<TextNode> texts = h.All<TextNode>();
        Assert.AreEqual(2, texts.Count);
        Assert.AreEqual("Bread (done)", texts[1].Content);
        Assert.AreNotSame(bread, texts[1]);
        Assert.AreEqual(1, h.One<ForNode<Todo, int>>().LastCreated);
    }

    [TestMethod]
    public void ForKeepsTheNodeOfAnEqualValue()
    {
        var model = new Model();
        using var h = Harness.Open(() => Column(For(() => model.Items, t => t.Id, t => Text(t.Title))));
        TextNode milk = h.All<TextNode>()[0];

        model.Items = [new(1, "Milk", false), new(3, "Eggs", false)]; // An equal record, not the same instance.
        h.Settle();
        Assert.AreSame(milk, h.All<TextNode>()[0]);
    }

    [TestMethod]
    public void ListBuildsAMaterialisedItemAgainWhenItsValueChanged()
    {
        var model = new Model();
        using var h = Harness.Open(() => List(() => model.Items, t => t.Id, t => Text(t.Done ? t.Title + " (done)" : t.Title)).Height(200));

        model.Items = [model.Items[0] with { Title = "Oat milk" }, model.Items[1]];
        h.Settle();

        List<TextNode> texts = h.All<TextNode>();
        Assert.AreEqual("Oat milk", texts[0].Content);
        Assert.AreEqual("Bread", texts[1].Content);
    }
}
