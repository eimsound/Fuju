using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;

namespace Fuju.Tests.Graphics;

/// <summary>
/// Layers blended with what is behind them (<see cref="BlendMode"/>): what a paint sink receives, a plain layer for
/// <see cref="BlendMode.Normal"/>, and a steady frame that allocates nothing. How each mode looks is checked by eye on
/// each system.
/// </summary>
[TestClass]
public sealed class BlendModeTests
{
    private const int Cell = 16;
    private const int Columns = 4, Rows = 3;

    // Two backdrop/source colour pairs, each with source alpha 1 and 0.5 (the columns), over backdrop alpha 1, 0.5 and 0 (the rows).
    private static readonly double[][] s_backdrops = [[0.2, 0.6, 0.9], [0.9, 0.5, 0.1]];
    private static readonly double[][] s_sources = [[0.7, 0.35, 0.15], [0.3, 0.8, 0.6]];
    private static readonly double[] s_sourceAlphas = [1, 0.5];
    private static readonly double[] s_backdropAlphas = [1, 0.5, 0];

    [TestMethod]
    public void ASinkReceivesPlusLighterAsABlendMode()
    {
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => new BlendNode(BlendMode.PlusLighter, 1));
        StringAssert.Contains(ui.Window.RecordingSink!.Describe(), $"blend={(int)BlendMode.PlusLighter}");
    }

    [TestMethod]
    public void ASinkReceivesTheModeWithTheOpacityAndNoEffectPasses()
    {
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => new BlendNode(BlendMode.Overlay, 0.5f));
        string dump = ui.Window.RecordingSink!.Describe();
        StringAssert.Contains(dump, $"PushLayer opacity=0.5 bounds=[0,0,16,16] blend={(int)BlendMode.Overlay}");
        Assert.IsFalse(dump.Contains("passes=", StringComparison.Ordinal));

        using var plain = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => new BlendNode(BlendMode.Normal, 1));
        string plainDump = plain.Window.RecordingSink!.Describe();
        StringAssert.Contains(plainDump, "PushLayer");
        Assert.IsFalse(plainDump.Contains("blend=", StringComparison.Ordinal));
    }

    [TestMethod]
    public void ASteadyFrameOfBlendedLayersAllocatesNothing()
    {
        BlendNode node = null!;
        using var ui = Harness.Open(() => node = new BlendNode(BlendMode.SoftLight, 0.8f), Cell * Columns, Cell * Rows);
        Allocations.AssertNone(20, i =>
        {
            node.Phase = i;
            ui.Window.Frame();
        });
    }

    /// <summary>Paints a grid of backdrop cells, each with a blended layer of one source colour over it.</summary>
    private sealed class BlendNode(BlendMode? mode, float opacity) : Node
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
                    double[] cb = s_backdrops[col / 2], cs = s_sources[col / 2];
                    float ab = (float)s_backdropAlphas[row];
                    if (ab > 0)
                        context.FillRect(cell, new Color((float)cb[0], (float)cb[1], (float)cb[2], ab));
                    if (mode is { } m)
                        context.PushLayer(cell, m, opacity);
                    else
                        context.PushLayer(cell, default(CornerRadii), opacity);
                    context.FillRect(cell, new Color((float)cs[0], (float)cs[1], (float)cs[2], (float)s_sourceAlphas[col % 2]));
                    context.PopLayer();
                }
            }
        }
    }
}
