using Fuju;
using Fuju.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static Fuju.UI;

namespace Accessibility;

// snippet: component
public sealed partial class Drawing : Component
{
    [State] public partial bool PointerOver { get; set; }

    protected override Node Build() =>
        Column(
            Column().Grow(), // The drawing.
            Show(() => PointerOver || AppWindow.Current.HasAssistiveTechnology,
                () => Row(Button("Undo", () => { }), Button("Export", () => { })).Gap(8).TestId("tools"))
        ).OnHoverChanged(over => PointerOver = over);
}
// endsnippet: component

// snippet: test
[TestClass]
public sealed class DrawingTests
{
    [TestMethod]
    public void TheToolsStayForAScreenReader()
    {
        using var ui = UITest.Mount(() => new Drawing());
        ui.Expect("tools").IsAbsent();

        ui.HasAssistiveTechnology = true;
        ui.Expect("tools").IsVisible();
    }
}
// endsnippet: test
