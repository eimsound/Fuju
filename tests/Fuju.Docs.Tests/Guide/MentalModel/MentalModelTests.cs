using Fuju;
using Fuju.Testing;
using static Fuju.UI;

namespace MentalModel.Tests;

[TestClass]
public sealed class MentalModelTests
{
    [TestMethod]
    public void BuildRunsOnceAndOnlyTheLambdaRunsAgain()
    {
        Clicks.Builds = 0;
        using var ui = UITest.Mount(() => new Clicks());
        TextNode label = ui.FindByText("Clicked 0 times");

        ui.Click(ui.FindByText("+"));
        ui.Click(ui.FindByText("+"));

        Assert.AreEqual(1, Clicks.Builds);
        Assert.AreSame(label, ui.FindByText("Clicked 2 times"), "the same node, with new content");
    }

    [TestMethod]
    public void ALocalVariableIsNotState()
    {
        using var ui = UITest.Mount(() => new LocalCounter());
        ui.Click(ui.FindByText("+"));
        ui.Click(ui.FindByText("+"));
        Assert.AreEqual("Clicked 0 times", ui.FindAllContainingText("Clicked")[0].Content);
    }

    [TestMethod]
    public void ADynamicAroundEverythingRecreatesTheTextFieldAndLosesFocus()
    {
        using var ui = UITest.Mount(() => new Composer());
        Node field = ui.FindByTestId("draft");
        ui.Click(field);
        ui.Type("Hel");
        Assert.AreSame(field, ui.FocusedNode);

        ui.Find<Composer>().Count++;                     // a message arrives while the user types
        ui.RunUntilIdle();

        Node after = ui.FindByTestId("draft");
        Assert.AreNotSame(field, after, "the field was destroyed and created again");
        Assert.AreNotSame(after, ui.FocusedNode, "the new field does not have the focus");
        Assert.AreEqual("Hel", ((TextEditorNode)after).Text, "the text is state and survives");
    }

    [TestMethod]
    public void BindingsKeepTheTextFieldAndItsFocus()
    {
        using var ui = UITest.Mount(() => new BetterComposer());
        Node field = ui.FindByTestId("draft");
        ui.Click(field);
        ui.Type("Hel");

        ui.Find<BetterComposer>().Count++;
        ui.RunUntilIdle();

        Assert.AreSame(field, ui.FindByTestId("draft"));
        Assert.AreSame(field, ui.FocusedNode);
        Assert.AreEqual("1 unread", ui.FindAllContainingText("unread")[0].Content);
    }

    [TestMethod]
    public void AModelObjectIsObservedThroughTheLambdasThatReadIt()
    {
        var item = new TodoItem { Title = "Write the guide" };
        using var ui = UITest.Mount(() => new TodoRow(item));

        item.Title = "Ship the guide";
        ui.RunUntilIdle();

        Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Content == "Ship the guide"));
    }

    [TestMethod]
    public void AForeachInBuildDoesNotFollowTheList()
    {
        var items = new StateList<TodoItem>([new TodoItem { Title = "One" }]);
        using var ui = UITest.Mount(() => new WrongTodoList(items));
        items.Add(new TodoItem { Title = "Two" });
        ui.RunUntilIdle();
        Assert.IsNull(ui.TryFind(n => n is TextNode t && t.Content == "Two"));
    }

    [TestMethod]
    public void ForFollowsTheList()
    {
        var items = new StateList<TodoItem>([new TodoItem { Title = "One" }]);
        using var ui = UITest.Mount(() => new TodoList(items));
        items.Add(new TodoItem { Title = "Two" });
        ui.RunUntilIdle();
        Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Content == "Two"));
    }

    [TestMethod]
    public void TheSnapshotFromTheTroubleshootingPageDoesNotUpdate()
    {
        using var ui = UITest.Mount(() => Column(new Troubleshooting.SnapshotCounter(), new Troubleshooting.TrackedCounter()));
        foreach (Node plus in ui.FindAll(n => n is TextNode t && t.Content == "+"))
            ui.Click(plus);
        Assert.AreEqual(2, ui.FindAllContainingText("Clicked 0 times").Count + ui.FindAllContainingText("Clicked 1 times").Count);
        Assert.AreEqual(1, ui.FindAllContainingText("Clicked 1 times").Count);
    }
}
