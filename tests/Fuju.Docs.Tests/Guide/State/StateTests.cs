using Fuju;
using Fuju.Testing;
using static Fuju.UI;

namespace State.Tests;

[TestClass]
public sealed class StateTests
{
    [TestMethod]
    public void EveryExampleRuns()
    {
        var profile = new Profile { Name = "Ada" };
        var draft = new Draft();
        using (var ui = UITest.Mount(() => Column(Text(() => profile.Name).TestId("name"), Text(() => draft.Text).TestId("draft"))))
        {
            profile.Name = "Grace";
            draft.Text = "Hello";
            ui.RunUntilIdle();
        }

        using (var ui = UITest.Mount(() => new Basket()))
            ui.Click(ui.FindByText("Add an apple"));

        using (var ui = UITest.Mount(() => new Player()))
            ui.Click(ui.FindByText("Mute"));

        using (var ui = UITest.Mount(() => new TodoList()))
        {
            ui.Find<TodoList>().Items.Add(new TodoItem(1, "Milk"));
            ui.RunUntilIdle();
        }

        var preferences = new Preferences();
        using (var ui = UITest.Mount(() => new SearchBox(preferences)))
            ui.Type(ui.FindByTestId("query"), "fuju");

        using (var ui = UITest.Mount(() => new Details()))
        {
            ui.Click(ui.FindByText("Details"));
            ui.Type(ui.FindByTestId("notes"), "draft");
            ui.Click(ui.FindByText("Details"));
        }

        using (var ui = UITest.Mount(() => new DetailsKept()))
            ui.Click(ui.FindByText("Details"));

        using (var ui = UITest.Mount(() => new Shell()))
        {
            ui.Click(ui.FindByText("Settings"));
            ui.Click(ui.FindByText("About"));
        }

        using (var ui = UITest.Mount(() => new Mailbox()))
        {
            ui.Find<Mailbox>().Unread = 6;
            ui.RunUntilIdle();
        }

        using (var ui = UITest.Mount(() => new Workbench()))
        {
            ui.Click(ui.FindByText("Preview"));
            ui.Click(ui.FindByText("Edit"));
        }

        using (var ui = UITest.Mount(() => new WorkbenchCachedInside()))
        {
            var bench = ui.Find<WorkbenchCachedInside>();
            bench.Tab = 1;
            ui.RunUntilIdle();
            bench.Tab = 0;
            Assert.ThrowsExactly<InvalidOperationException>(() => ui.RunUntilIdle());
        }

        using (var ui = UITest.Mount(() => new Greeting("Ada")))
            ui.Click(ui.FindByText("Wave"));

        using (var ui = UITest.Mount(() => new SignUp()))
            ui.Type(ui.Find<TextEditorNode>(), "ada@example.org");

        using (var ui = UITest.Mount(() => new Report()))
            ui.Click(ui.FindByText("Summarise"));

        using (var ui = UITest.Mount(() => new MailShell()))
        {
            ui.Find<MailShell>().SignedIn = new Account { Name = "Ada" };
            ui.RunUntilIdle();
            Assert.AreEqual("Ada", ui.FindByTestId<TextNode>("who").Content);
        }
    }
}
