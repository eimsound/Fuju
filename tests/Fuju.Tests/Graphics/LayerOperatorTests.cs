using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;

namespace Fuju.Tests.Graphics;

/// <summary>
/// Layers composited with what is behind them by an operator (<see cref="LayerOperator"/>): what a paint sink receives,
/// and a steady frame that allocates nothing. How each operator looks is checked by eye on each system.
/// </summary>
[TestClass]
public sealed class LayerOperatorTests
{
    private const int Cell = 16;
    private const int Columns = 2, Rows = 3;

    private static readonly double[] s_backdrop = [0.2, 0.6, 0.9];
    private static readonly double[] s_source = [0.7, 0.35, 0.15];
    private static readonly double[] s_sourceAlphas = [1, 0.5];
    private static readonly double[] s_backdropAlphas = [1, 0.5, 0];

    [TestMethod]
    public void ASinkReceivesTheOperatorWithTheOpacityAndNoEffectPasses()
    {
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => new GridNode(LayerOperator.Xor, 0.5f));
        string dump = ui.Window.RecordingSink!.Describe();
        StringAssert.Contains(dump, $"PushLayer opacity=0.5 bounds=[0,0,16,16] operator={(int)LayerOperator.Xor}");
        Assert.IsFalse(dump.Contains("passes=", StringComparison.Ordinal));
    }

    [TestMethod]
    public void ASteadyFrameOfOperatorLayersAllocatesNothing()
    {
        GridNode node = null!;
        using var ui = Harness.Open(() => node = new GridNode(LayerOperator.LumaIn, 0.8f), Cell * Columns, Cell * Rows);
        Allocations.AssertNone(20, i =>
        {
            node.Phase = i;
            ui.Window.Frame();
        });
    }

    // A backdrop of three alphas (the rows) under a source of two (the columns), composited by one operator.
    private sealed class GridNode(LayerOperator op, float opacity) : Node
    {
        private int _phase;

        public int Phase
        {
            get => _phase;
            set
            {
                _phase = value;
                InvalidateOwnPaint();
            }
        }

        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) =>
            constraints.Constrain(new Size(Cell * Columns, Cell * Rows));

        protected override void PaintContent(PaintContext context)
        {
            for (int row = 0; row < Rows; row++)
            {
                for (int col = 0; col < Columns; col++)
                {
                    var cell = new Rect(col * Cell, row * Cell, Cell, Cell);
                    float ab = (float)s_backdropAlphas[row];
                    if (ab > 0)
                        context.FillRect(cell, new Color((float)s_backdrop[0], (float)s_backdrop[1], (float)s_backdrop[2], ab));
                    context.PushLayer(cell, op, opacity);
                    context.FillRect(cell, new Color((float)s_source[0], (float)s_source[1], (float)s_source[2], (float)s_sourceAlphas[col]));
                    context.PopLayer();
                }
            }
        }
    }
}
