using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.Tests.Styling.StyleTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class CheckboxTests
{
    private sealed class Model : Observable
    {
        public bool Done { get => Get(ref field); set => Set(ref field, value); }

        public bool? Tri { get => Get(ref field); set => Set(ref field, value); }

        public bool Enabled { get => Get(ref field); set => Set(ref field, value); } = true;
    }

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static (Harness Ui, RowLayout Box, Model Model) Open(bool threeState = false, float scale = 1, LayoutDirection direction = LayoutDirection.LeftToRight)
    {
        var model = new Model();
        RowLayout box = null!;
        Harness ui = Harness.Open(() => Column(
                box = (threeState ? Checkbox("Tri", () => model.Tri, v => model.Tri = v) : Checkbox("Done", () => model.Done, v => model.Done = v))
                    .Enabled(() => model.Enabled))
            .Padding(10).Direction(direction), scale: scale);
        return (ui, box, model);
    }

    private static StackLayout BoxOf(RowLayout row) => (StackLayout)row.Children[0];

    [TestMethod]
    public void TheFocusVisualStartsSevenOutsideAtTheSidesAndThreeAboveAndBelow()
    {
        (Harness ui, RowLayout box, _) = Open();
        using (ui)
        {
            ui.Window.Tab();
            ui.Settle();
            Point center = Fuju.Testing.UITest.CenterOf(box);
            float left = center.X - (box.Size.Width / 2), top = center.Y - (box.Size.Height / 2);
            Color outer = ui.Host.Theme.Get(FluentColors.FocusStrokeColorOuter);
            Quad ring = Array.Find(ui.Scene.Quads.ToArray(), q => q.BorderColor == outer && q.BorderWidths.Top == 2);
            Assert.AreEqual(left - 7, ring.Bounds.X, 0.01f, "CheckBoxFocusVisualMargin -7 at the sides");
            Assert.AreEqual(top - 3, ring.Bounds.Y, 0.01f, "and -3 above");
            Assert.AreEqual(box.Size.Width + 14, ring.Bounds.Width, 0.01f);
            Assert.AreEqual(box.Size.Height + 6, ring.Bounds.Height, 0.01f);
        }
    }

    [TestMethod]
    public void AClickAnywhereOnTheRowTogglesTheBoundValueAndTheValueDrivesTheLook()
    {
        var (ui, row, model) = Open();
        using (ui)
        {
            Assert.AreEqual(new Size(20, 20), BoxOf(row).Size);
            Assert.IsGreaterThanOrEqualTo(32, row.Size.Height);
            Assert.IsGreaterThanOrEqualTo(120, row.Size.Width);
            Assert.AreEqual(20, row.Children[1].Position.X);
            Assert.AreEqual(8, row.Children[1].ContentPadding.Start, "the label starts 8 px after the box");

            Click(ui, row.Children[1]);
            Assert.IsTrue(model.Done);
            AssertColor(Light(FluentColors.AccentFillColorSecondary), QuadAt(ui, BoxOf(row)).Background, "checked, pointer over");

            model.Done = false;
            Finish(ui);
            AssertColor(Light(FluentColors.ControlAltFillColorTertiary), QuadAt(ui, BoxOf(row)).Background, "the program unchecked it");
            ui.Window.Move(1000, 1000);
            Finish(ui);
            AssertColor(Light(FluentColors.ControlAltFillColorSecondary), QuadAt(ui, BoxOf(row)).Background, "unchecked at rest");
        }
    }

    [TestMethod]
    public void SpaceTogglesOnReleaseEnterDoesNothingAndTheKeypadSetsTheValue()
    {
        var (ui, row, model) = Open();
        using (ui)
        {
            ui.Window.Tab();
            Assert.AreEqual(row, ui.Host.FocusedNode);
            ui.Window.KeyDown(Key.Space);
            Finish(ui);
            Assert.IsFalse(model.Done, "not on the press");
            AssertColor(Light(FluentColors.ControlAltFillColorQuarternary), QuadAt(ui, BoxOf(row)).Background, "pressed while held");
            ui.Window.KeyUp(Key.Space);
            Assert.IsTrue(model.Done);

            ui.Window.Press(Key.Enter);
            Assert.IsTrue(model.Done, "Enter is ignored, as by WinUI's checkbox");

            ui.Window.Events.OnKey(new KeyEvent(KeyEventKind.Down, KeyCode.NumpadSubtract, '-', KeyModifiers.None));
            Assert.IsFalse(model.Done);
            ui.Window.Events.OnKey(new KeyEvent(KeyEventKind.Down, KeyCode.NumpadAdd, '+', KeyModifiers.None));
            Assert.IsTrue(model.Done);
        }
    }

    [TestMethod]
    public void AThreeStateCheckboxCyclesUncheckedCheckedIndeterminate()
    {
        var (ui, row, model) = Open(threeState: true);
        using (ui)
        {
            model.Tri = false;
            Finish(ui);
            var seen = new List<bool?>();
            for (int i = 0; i < 4; i++)
            {
                Click(ui, row);
                seen.Add(model.Tri);
            }

            CollectionAssert.AreEqual(new bool?[] { true, null, false, true }, seen);
            model.Tri = null;
            ui.Window.Move(1000, 1000);
            Finish(ui);
            StackLayout box = BoxOf(row);
            AssertColor(Light(FluentColors.AccentFillColorDefault), QuadAt(ui, box).Background);
            var glyph = (Fuju.Fluent.CheckGlyphNode)box.Children[0];
            Assert.IsNull(glyph.State, "the dash shows");
            Assert.IsFalse(glyph.IsAnimating, "to indeterminate there is no animation");
        }
    }

    [TestMethod]
    public void ADisabledCheckboxIgnoresInputAndShowsItsDisabledLook()
    {
        var (ui, row, model) = Open();
        using (ui)
        {
            model.Enabled = false;
            model.Done = true;
            Finish(ui);
            Click(ui, row);
            Assert.IsTrue(model.Done);
            ui.Window.Tab();
            Assert.IsNull(ui.Host.FocusedNode);
            AssertColor(Light(FluentColors.AccentFillColorDisabled), QuadAt(ui, BoxOf(row)).Background);
            AssertColor(Light(FluentColors.TextFillColorDisabled), ui.Scene.MonoSprites[^1].Color, "the label");
        }
    }

    [TestMethod]
    public void KeyboardFocusShowsTheFocusVisualAroundTheRow()
    {
        var (ui, row, _) = Open();
        using (ui)
        {
            ui.Window.Tab();
            Finish(ui);
            Assert.IsTrue(row.PeekStyle().HasRing);
            ui.Window.Click(row);
            Finish(ui);
            Assert.IsFalse(row.PeekStyle().HasRing, "not for pointer focus");
        }
    }

    [TestMethod]
    public void TheColoursFollowDarkAndHighContrastThemes()
    {
        AppTheme.Mode = ThemeMode.Dark;
        var (ui, row, model) = Open();
        using (ui)
        {
            model.Done = true;
            Finish(ui);
            AssertColor(Dark(FluentColors.AccentFillColorDefault), QuadAt(ui, BoxOf(row)).Background);
            AssertColor(Dark(FluentColors.TextOnAccentFillColorPrimary), ui.Scene.MonoSprites[0].Color, "the check");

            AppTheme.Mode = ThemeMode.HighContrast;
            Finish(ui);
            HighContrastColors hc = ui.Host.Theme.HighContrastColors;
            AssertColor(hc.Highlight, QuadAt(ui, BoxOf(row)).Background);
            AssertColor(hc.HighlightText, ui.Scene.MonoSprites[0].Color);
            Hover(ui, row);
            AssertColor(hc.ButtonText, QuadAt(ui, BoxOf(row)).Background, "CheckBoxCheckBackgroundFillCheckedPointerOver");
        }
    }

    [TestMethod]
    public void InRightToLeftLayoutTheBoxIsOnTheRight()
    {
        var (ui, row, _) = Open(direction: LayoutDirection.RightToLeft);
        using (ui)
        {
            StackLayout box = BoxOf(row);
            Assert.AreEqual(row.Size.Width - 20, box.Position.X, 0.01f);
            Assert.IsTrue(row.Children[1].Position.X < box.Position.X);
        }
    }

    /// <summary>The coverage of a mono sprite, row by row, from the fake renderer's copy of its texture.</summary>
    private static byte[] MaskOf(Harness ui, in MonoSprite sprite)
    {
        TextureContents texture = ui.Renderer.GetTexture(sprite.Texture);
        int w = (int)sprite.Source.Width, h = (int)sprite.Source.Height;
        var mask = new byte[w * h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
                mask[y * w + x] = texture.Pixels[((int)sprite.Source.Y + y) * texture.Size.Width + (int)sprite.Source.X + x];
        }

        return mask;
    }

    [TestMethod]
    [DataRow(1f)]
    [DataRow(1.5f)]
    [DataRow(2f)]
    public void AtRestTheCheckAndTheDashAreTheGlyphsAsIconsDrawThem(float scale)
    {
        var (ui, row, model) = Open(threeState: true, scale: scale);
        // The 12 px glyphs drawn 15 px wide (WinUI's check mark's span and stroke), centred in the 20 px box.
        using var reference = Harness.Open(() => Column(Stack(Icon(Glyphs.Checkmark).Width(15).Height(15)).Padding(2.5f),
            Stack(Icon(Glyphs.Dash).Width(15).Height(15)).Padding(2.5f)), scale: scale);
        using (ui)
        {
            Point box = Origin(BoxOf(row));
            foreach ((bool? state, int index) in new[] { ((bool?)true, 0), ((bool?)null, 1) })
            {
                model.Tri = state;
                Finish(ui);
                MonoSprite glyph = ui.Scene.MonoSprites[0];
                MonoSprite icon = reference.Scene.MonoSprites[index];
                CollectionAssert.AreEqual(MaskOf(reference, icon), MaskOf(ui, glyph), state + ": the glyph's own coverage");

                // The 15 px glyph centred in the 20 px box, 2.5 px in, on a whole device pixel as an icon's origin is.
                Point iconBox = Origin(reference.Root.Children[index]);
                Assert.AreEqual(icon.Bounds.X - MathF.Floor(iconBox.X * scale + 0.5f), glyph.Bounds.X - MathF.Floor(box.X * scale + 0.5f), 1.01f);
                Assert.AreEqual(icon.Bounds.Y - MathF.Floor(iconBox.Y * scale + 0.5f), glyph.Bounds.Y - MathF.Floor(box.Y * scale + 0.5f), 1.01f);
            }
        }
    }

    [TestMethod]
    public void TheCheckDrawsItselfOnAndOffAsWinUIs()
    {
        var (ui, row, model) = Open();
        using (ui)
        {
            var glyph = (Fuju.Fluent.CheckGlyphNode)BoxOf(row).Children[0];
            int label = ui.Scene.MonoSprites.Length;
            model.Done = true;
            Assert.AreEqual(1, Step(ui, 1));
            Assert.IsTrue(glyph.IsAnimating);
            Assert.AreEqual((0f, 0f), glyph.Trim, "the first frame starts from nothing");
            Step(ui, 5);
            (float from, float to) = glyph.Trim;
            Assert.AreEqual(0, from);
            Assert.IsTrue(to is > 0.05f and < 0.3f, "64 to 80 ms into 317, along cubic-bezier(0.55, 0, 0, 1), which starts slowly: " + to);
            int frames = 6 + Finish(ui);
            Assert.IsTrue(frames is >= 21 and <= 23, "317 ms, from the frame that runs the binding: " + frames);
            Assert.AreEqual((0f, 1f), glyph.Trim);
            Assert.IsFalse(glyph.IsAnimating);

            model.Done = false;
            Step(ui, 3);
            Assert.IsTrue(glyph.Trim.From is > 0 and < 1, "the start trims away");
            frames = 3 + Finish(ui);
            Assert.IsTrue(frames is >= 5 and <= 7, "67 ms: " + frames);
            Assert.AreEqual(label, ui.Scene.MonoSprites.Length, "only the label's");

            // Reduced motion: at once.
            AppTheme.ReducesMotion = true;
            model.Done = true;
            Assert.IsLessThanOrEqualTo(2, Finish(ui));
            Assert.AreEqual((0f, 1f), glyph.Trim);
        }
    }

    [TestMethod]
    public void EveryFrameOfTheCheckDrawingOnAndOffEqualsAFullRepaint()
    {
        var (ui, _, model) = Open(scale: 1.5f);
        using (ui)
        {
            model.Done = true;
            SettleComparing(ui, "drawing on");
            model.Done = false;
            SettleComparing(ui, "drawing off");
        }
    }

    [TestMethod]
    public void EveryFrameOfHoverPressAndToggleEqualsAFullRepaint()
    {
        var (ui, row, _) = Open();
        using (ui)
        {
            Point label = UITest.CenterOf(row.Children[1]);
            ui.Window.Move(label.X, label.Y);
            SettleComparing(ui, "hover");
            ui.Window.Down(label.X, label.Y);
            SettleComparing(ui, "press");
            ui.Window.Up(label.X, label.Y);
            SettleComparing(ui, "toggle");
            ui.Window.Move(1000, 1000);
            SettleComparing(ui, "leave");
            ui.Window.Tab();
            SettleComparing(ui, "focus");
        }
    }

    [TestMethod]
    public void HoverPressAndToggleFramesAllocateNothing()
    {
        var (ui, row, _) = Open();
        using (ui)
        {
            Point label = UITest.CenterOf(row.Children[1]);
            void Round()
            {
                ui.Window.Move(label.X, label.Y);
                Finish(ui);
                ui.Window.Down(label.X, label.Y);
                Finish(ui);
                ui.Window.Up(label.X, label.Y);
                Finish(ui);
                ui.Window.Move(1000, 1000);
                Finish(ui);
            }

            Assert.AreEqual(0, Allocations(Round));
        }
    }
}
