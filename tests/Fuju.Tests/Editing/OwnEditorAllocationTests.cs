using Fuju.Editing;
using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Theming;
using Fuju.Typography;
using static Fuju.UI;

namespace Fuju.Tests.Editing;

/// <summary>An editor written on the public text model draws steady frames without allocating, measured as in <c>AllocationTests</c>.</summary>
[TestClass]
public sealed class OwnEditorAllocationTests
{
    private sealed class Lines(int count) : TextSource
    {
        private const string Line = "The quick brown fox jumps over the lazy dog";

        public override int ParagraphCount => count;

        public override int ParagraphStart(int paragraph) => paragraph * (Line.Length + 1);

        public override ReadOnlySpan<char> ParagraphText(int paragraph) => Line;

        public override int SeparatorLength(int paragraph) => paragraph < count - 1 ? 1 : 0;
    }

    /// <summary>Text with a blinking caret, a selection and edge scrolling, through public members only.</summary>
    private sealed class Pad : Node
    {
        private readonly TextLayout _layout = new(new Lines(40));

        public Pad()
        {
            Blinker = new CaretBlinker(this);
            Edge = new EdgeScroller(this, _ => Follows++);
        }

        public CaretBlinker Blinker { get; }

        public EdgeScroller Edge { get; }

        public TextPosition Caret { get; private set; }

        public int Follows { get; private set; }

        public void Step(bool right)
        {
            Caret = _layout.MoveVisually(Caret, right);
            Blinker.Restart();
            InvalidatePaint();
        }

        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
        {
            FontId font = pass.TextSystem.ResolveFont(new FontDescriptor());
            _layout.Layout(pass.TextSystem, new TextLayoutOptions(font, 14) { MaxWidth = 200, Wrapping = TextWrapping.Wrap });
            return new Size(200, (float)_layout.Height);
        }

        protected override void PaintContent(PaintContext context)
        {
            Theme theme = context.Theme;
            Color text = theme.Get(ThemeColors.Foreground);
            _layout.PaintSelectionBackground(context, default, 4, 60, theme.Get(ThemeColors.SelectionBackground));
            _layout.Paint(context, default, text);
            _layout.PaintSelectedText(context, default, 4, 60, theme.Get(ThemeColors.SelectionForeground));
            if (Blinker.IsOn)
            {
                Rect caret = _layout.CaretRect(Caret);
                context.FillRect(new Rect(caret.X, caret.Y, 1, caret.Height), text);
            }
        }
    }

    [TestMethod]
    public void AnEditorOnThePublicModelBlinksMovesPaintsAndScrollsAtTheEdgeAllocatingNothing()
    {
        var pad = new Pad();
        ScrollViewNode scroll = null!;
        using var ui = UITest.Mount(() => Column(scroll = ScrollView(pad).Height(100)), new Size(300, 200));
        ui.Focus(scroll);
        pad.Blinker.Start();

        void Round()
        {
            for (int i = 0; i < 3; i++)
                pad.Step(right: true);
            ui.RunUntilIdle();
            for (int i = 0; i < 3; i++)
                pad.Step(right: false);
            ui.RunUntilIdle();
            ui.AdvanceTime(TimeSpan.FromMilliseconds(1100)); // two blinks
            pad.Edge.Track(new Point(50, 150)); // 50 px below the scroll view: it scrolls each frame
            ui.AdvanceTime(TimeSpan.FromMilliseconds(100));
            pad.Edge.Stop();
            scroll.ScrollTo(0, 0);
            ui.RunUntilIdle();
        }

        for (int i = 0; i < 3; i++)
            Round();
        int follows = pad.Follows;

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 20; i++)
            Round();
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;

        Console.WriteLine("allocation: 20 rounds of caret moves, blinks and edge scrolling: " + bytes.ToString(System.Globalization.CultureInfo.InvariantCulture) + " bytes");
        Assert.IsGreaterThan(follows, pad.Follows, "The edge scrolled and the editor followed it.");
        Assert.AreEqual(0, bytes);
    }
}
