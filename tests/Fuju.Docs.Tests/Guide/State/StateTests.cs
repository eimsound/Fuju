using Fuju;
using Fuju.Testing;
using static Fuju.UI;

namespace State.Tests;

[TestClass]
public sealed class StateTests
{
    [TestMethod]
    public void BothDeclarationsAreStateProperties()
    {
        var profile = new Profile { Name = "Ada" };
        var draft = new Draft();
        using var ui = UITest.Mount(() => Column(
            Text(() => profile.Name).TestId("name"),
            Text(() => draft.Text).TestId("draft")));

        profile.Name = "Grace";
        draft.Text = "Hello";
        ui.RunUntilIdle();

        Assert.AreEqual("Grace", ui.FindByTestId<TextNode>("name").Content);
        Assert.AreEqual("Hello", ui.FindByTestId<TextNode>("draft").Content);
    }

    [TestMethod]
    public void ADerivedValueFollowsWhatItReads()
    {
        using var ui = UITest.Mount(() => new Basket());

        ui.Click(ui.FindByText("Add an apple"));
        ui.Click(ui.FindByText("Add a pear"));

        Assert.AreEqual("2 pieces of fruit", ui.FindByTestId<TextNode>("total").Content);
    }

    [TestMethod]
    public void ASignalIsSharedByTheComponentsItIsPassedTo()
    {
        using var ui = UITest.Mount(() => new Player());
        Assert.IsFalse(ui.FindByTestId("muted").IsVisible);

        ui.Click(ui.FindByText("Mute"));

        Assert.IsTrue(ui.FindByTestId("muted").IsVisible);
    }

    [TestMethod]
    public void ForKeepsTheNodesOfKeysThatSurvive()
    {
        using var ui = UITest.Mount(() => new TodoList());
        var list = ui.Find<TodoList>();
        list.Items.Add(new TodoItem(1, "Milk"));
        list.Items.Add(new TodoItem(2, "Bread"));
        ui.RunUntilIdle();
        TextNode milk = ui.FindByText("Milk");

        list.Items.Insert(0, new TodoItem(3, "Eggs"));
        list.Items.Move(1, 2); // Milk now comes after Bread
        ui.RunUntilIdle();

        Assert.AreSame(milk, ui.FindByText("Milk"), "a surviving key keeps its node");
        CollectionAssert.AreEqual(
            new[] { "Hide done", "Eggs", "Bread", "Milk" },
            ui.FindAll<TextNode>().Select(t => t.Content).ToArray());
    }

    [TestMethod]
    public void ANewObjectWithAKnownKeyIsBuiltAgainFromTheNewObject()
    {
        using var ui = UITest.Mount(() => new TodoList());
        var list = ui.Find<TodoList>();
        var milk = new TodoItem(1, "Milk");
        list.Items.Add(milk);
        ui.RunUntilIdle();
        TextNode before = ui.FindByText("Milk");

        list.Items[0] = milk; // The same instance: the node is kept.
        ui.RunUntilIdle();
        Assert.AreSame(before, ui.FindByText("Milk"));

        list.Items[0] = new TodoItem(1, "Oat milk");
        ui.RunUntilIdle();
        Assert.IsNotNull(ui.FindByText("Oat milk"), "the item of key 1 is built again from the new object");
    }

    [TestMethod]
    public void WhatTheLinqFilterReadsIsTracked()
    {
        using var ui = UITest.Mount(() => new TodoList());
        var list = ui.Find<TodoList>();
        var milk = new TodoItem(1, "Milk");
        list.Items.Add(milk);
        list.Items.Add(new TodoItem(2, "Bread"));
        ui.RunUntilIdle();
        TextNode before = ui.FindByText("Milk");

        ui.Click(ui.FindByText("Hide done"));
        milk.Done = true;
        ui.RunUntilIdle();
        Assert.IsNull(ui.TryFind(n => n is TextNode { Content: "Milk" }), "a done item is filtered out");

        milk.Done = false;
        ui.RunUntilIdle();
        Assert.AreNotSame(before, ui.FindByText("Milk"), "a key that comes back gets a new node");
    }

    [TestMethod]
    public void AnEffectRunsWhenWhatItReadChangesAndStopsWithItsComponent()
    {
        var preferences = new Preferences();
        var shown = new Signal<bool>(true);
        using var ui = UITest.Mount(() => Show(() => shown.Value, () => new SearchBox(preferences)));
        var box = ui.Find<SearchBox>();

        ui.Type(ui.FindByTestId("query"), "fuju");
        Assert.AreEqual("fuju", preferences.LastSearch);

        shown.Value = false;
        ui.RunUntilIdle();
        box.Query = "after";
        ui.RunUntilIdle();
        Assert.AreEqual("fuju", preferences.LastSearch, "the effect stopped when the component unmounted");
    }

    [TestMethod]
    public void ShowDestroysTheBranchAndItsState()
    {
        using var ui = UITest.Mount(() => new Details());
        Assert.AreEqual("Collapsed", ui.FindByText("Collapsed").Content);

        ui.Click(ui.FindByText("Details"));
        ui.Type(ui.FindByTestId("notes"), "draft");
        ui.Click(ui.FindByText("Details"));
        Assert.IsNull(ui.TryFind(n => n is Notes), "the branch is gone");

        ui.Click(ui.FindByText("Details"));
        Assert.AreEqual("", ui.Find<Notes>().Text, "a new branch, with new state");
    }

    [TestMethod]
    public void VisibleHidesTheNodeAndKeepsIt()
    {
        using var ui = UITest.Mount(() => new DetailsKept());
        Notes notes = ui.Find<Notes>();
        Assert.IsFalse(notes.IsVisible);

        ui.Click(ui.FindByText("Details"));
        ui.Type(ui.FindByTestId("notes"), "draft");
        ui.Click(ui.FindByText("Details"));
        ui.Click(ui.FindByText("Details"));

        Assert.AreSame(notes, ui.Find<Notes>());
        Assert.AreEqual("draft", ui.FindByTestId<TextEditorNode>("notes").Text);
    }

    [TestMethod]
    public void DynamicShowsTheSubtreeTheBlockReturns()
    {
        using var ui = UITest.Mount(() => new Shell());
        Assert.IsNotNull(ui.Find<HomePage>());

        ui.Click(ui.FindByText("Settings"));
        Assert.IsNotNull(ui.Find<SettingsPage>());
        Assert.IsNull(ui.TryFind(n => n is HomePage));

        ui.Click(ui.FindByText("About"));
        Assert.IsNotNull(ui.FindByText("Fuju, version 1"));
    }

    [TestMethod]
    public void DynamicRebuildsEvenWhenItTakesTheSameBranch()
    {
        using var ui = UITest.Mount(() => new Mailbox());
        MessageList first = ui.Find<MessageList>();

        ui.Find<Mailbox>().Unread = 6;
        ui.RunUntilIdle();

        Assert.AreNotSame(first, ui.Find<MessageList>());
        Assert.AreEqual("6 new messages", ui.FindAll<TextNode>().Single().Content);
    }

    [TestMethod]
    public void ANodeCreatedOutsideTheBlockKeepsItsInstanceAndStateButBuildsAgain()
    {
        using var ui = UITest.Mount(() => new Workbench());
        Editor editor = ui.Find<Editor>();
        ui.Type(ui.FindByTestId("editor"), "notes");
        TextEditorNode field = ui.FindByTestId<TextEditorNode>("editor");

        ui.Click(ui.FindByText("Preview"));
        Assert.AreEqual("notes", ui.FindByTestId<TextNode>("preview").Content);
        ui.Click(ui.FindByText("Edit"));

        Assert.AreSame(editor, ui.Find<Editor>(), "the same component instance");
        Assert.AreEqual("notes", ui.FindByTestId<TextEditorNode>("editor").Text, "with its state");
        Assert.AreNotSame(field, ui.FindByTestId<TextEditorNode>("editor"), "and a subtree built again");
    }

    [TestMethod]
    public void ANodeCachedInsideTheBlockIsRefusedWhenReturnedAgain()
    {
        using var ui = UITest.Mount(() => new WorkbenchCachedInside());
        var bench = ui.Find<WorkbenchCachedInside>();

        bench.Tab = 1;
        ui.RunUntilIdle();
        bench.Tab = 0;
        var e = Assert.ThrowsExactly<InvalidOperationException>(() => ui.RunUntilIdle());
        StringAssert.Contains(e.Message, "outside the block");
    }

    [TestMethod]
    public void ComponentInputsAreConstructorParametersAndBuildRunsOnce()
    {
        using var ui = UITest.Mount(() => new Greeting("Ada"));
        Node row = ui.Root.Children[0];

        ui.Click(ui.FindByText("Wave"));
        ui.Click(ui.FindByText("Wave"));

        Assert.AreEqual("Hello, Ada", ui.FindAll<TextNode>()[0].Content);
        Assert.AreEqual("2 waves", ui.FindByTestId<TextNode>("waves").Content);
        Assert.AreSame(row, ui.Root.Children[0], "state changes update nodes; Build does not run again");
    }

    [TestMethod]
    public void AFragmentIsAFunction()
    {
        using var ui = UITest.Mount(() => new SignUp());
        ui.Type(ui.Find<TextEditorNode>(), "ada@example.org");
        Assert.AreEqual("ada@example.org", ui.Find<SignUp>().Email);
    }

    [TestMethod]
    public void StateIsWrittenOnTheUIThreadAfterTheAwait()
    {
        using var ui = UITest.Mount(() => new Report());
        ui.Click(ui.FindByText("Summarise"));
        Assert.AreEqual("42 rows", ui.Find<Report>().Summary);
    }

    [TestMethod]
    public void WritingStateOnAnotherThreadThrowsInDevelopmentBuilds()
    {
        UITest.Run(new ReportApp(), ui =>
        {
            Report report = ui.Find<Report>();
            Task write = Task.Run(() => report.Summary = "from the thread pool");
            ui.RunUntil(() => write.IsCompleted);
#if DEBUG
            Assert.IsInstanceOfType<InvalidOperationException>(write.Exception?.InnerException);
#else
            Assert.IsTrue(write.IsCompletedSuccessfully, "published builds contain no check");
#endif
        });
    }
}
