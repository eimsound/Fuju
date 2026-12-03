using Fuju;
using Fuju.Testing;
using static Fuju.UI;

namespace MentalModel.Tests;

[TestClass]
public sealed class MentalModelTests
{
    [TestMethod]
    public void EveryExampleRuns()
    {
        Clicks.Builds = 0;
        using (var ui = UITest.Mount(() => new Clicks()))
            ui.Click(ui.FindByText("+"));

        using (var ui = UITest.Mount(() => new LocalCounter()))
            ui.Click(ui.FindByText("+"));

        using (var ui = UITest.Mount(() => new Composer()))
        {
            ui.Click(ui.FindByTestId("draft"));
            ui.Type("Hel");
            ui.Find<Composer>().Count++;
            ui.RunUntilIdle();
        }

        using (var ui = UITest.Mount(() => new BetterComposer()))
        {
            ui.Click(ui.FindByTestId("draft"));
            ui.Type("Hel");
            ui.Find<BetterComposer>().Count++;
            ui.RunUntilIdle();
        }

        var item = new TodoItem { Title = "Write the guide" };
        using (var ui = UITest.Mount(() => new TodoRow(item)))
        {
            item.Title = "Ship the guide";
            ui.RunUntilIdle();
        }

        using (var ui = UITest.Mount(() => new WrongTodoList(new StateList<TodoItem>([new TodoItem { Title = "One" }]))))
            ui.RunUntilIdle();

        var items = new StateList<TodoItem>([new TodoItem { Title = "One" }]);
        using (var ui = UITest.Mount(() => new TodoList(items)))
        {
            items.Add(new TodoItem { Title = "Two" });
            ui.RunUntilIdle();
        }
    }
}
