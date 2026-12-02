using Fuju;
using Fuju.Platform;
using Fuju.Testing;
using static Fuju.UI;

namespace ControlsBasic.Tests;

[TestClass]
public sealed class PointerTests
{
    [TestMethod]
    public void ADoubleClickOpensAndEachPressSelects()
    {
        var row = new FileRow("Report.txt");
        using var ui = UITest.Mount(() => Column(row));
        ui.DoubleClick(ui.FindByText("Report.txt"));
        Assert.IsTrue(row.IsSelected);
        Assert.AreEqual(1, row.Opened);

        ui.Press(Key.Enter);
        Assert.AreEqual(2, row.Opened, "Enter opens it too");
    }

    [TestMethod]
    public void PointerEventsReportTheButtonAndThePositionInTheNode()
    {
        var sketch = new Sketch();
        using var ui = UITest.Mount(() => Column(sketch));
        ui.RightClick(sketch);
        Assert.AreEqual("Secondary up", sketch.Last);
        ui.Hover(sketch);
        Assert.AreEqual("moved to 100, 60", sketch.Last);
    }
}
