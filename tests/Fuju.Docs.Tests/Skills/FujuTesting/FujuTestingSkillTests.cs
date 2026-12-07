using Fuju;
using Fuju.Accessibility;
using Fuju.Testing;

namespace Skills.FujuTesting.Tests;

/// <summary>The examples of the fuju-testing skill (docs/skills/fuju-testing), run as an application's tests run.</summary>
[TestClass]
public sealed class FujuTestingSkillTests
{
    // snippet: shape
    [TestMethod]
    public void AddingATaskListsItAndCountsIt()
    {
        using var ui = UITest.Mount(() => new Tasks());     // mount

        ui.Fill("new-task", "Buy milk");                    // act, by test identifier and intent
        ui.Click("add");

        ui.Expect("task:1").ContainsText("Buy milk");        // expect
        ui.Expect("remaining").HasText("1 left");
        ui.Expect("new-task").HasText("");
        ui.Expect("add").IsDisabled();
    }
    // endsnippet: shape

    // snippet: item
    [TestMethod]
    public void CompletingAndDeletingATask()
    {
        using var ui = UITest.Mount(() => new Tasks());
        ui.Fill("new-task", "Buy milk");
        ui.Click("add");
        ui.Fill("new-task", "Call Ada");
        ui.Click("add");

        NodeQuery milk = ui.Within("task:1");                    // a part of an item: found inside the item
        ui.Check(milk.FindByRole(SemanticRole.CheckBox));
        ui.Expect(milk.FindByRole(SemanticRole.CheckBox)).IsChecked();
        ui.Expect("remaining").HasText("1 left");

        ui.Click(milk.FindByRole(SemanticRole.Button, "Delete"));
        ui.Expect("task:1").IsAbsent();
        ui.ExpectText("Buy milk").IsAbsent();
        ui.Expect("task:2").IsVisible();
    }
    // endsnippet: item

    // snippet: audit
    [TestMethod]
    public void TheListPassesItsAudit()
    {
        using var ui = UITest.Mount(() => new Tasks());
        ui.Audit();                                         // empty
        ui.Fill("new-task", "Buy milk");
        ui.Click("add");
        ui.Fill("new-task", "Call Ada");
        ui.Click("add");
        ui.Audit();                                         // with items: still one identifier per node, every control named
    }
    // endsnippet: audit

    // snippet: state
    [TestMethod]
    public void TheModelHoldsWhatTheUserDid()
    {
        using var ui = UITest.Mount(() => new Tasks());
        ui.Fill("new-task", "Buy milk");
        ui.Click("add");
        ui.Check(ui.FindByLabel("Buy milk"));

        // The window shows the task; whether the model is right is the model's question.
        TaskItem item = ui.Find<Tasks>().Items.Single();
        Assert.IsTrue(item.Done);
    }
    // endsnippet: state
}
