using System.Globalization;
using Fuju.Testing;
using Fuju.Theming;
using Gallery;

namespace Gallery.Tests;

/// <summary>The styling and motion pages: themes per subtree, derived themes and accents, the custom control family, transitions, enter and exit, animated values.</summary>
[TestClass]
public sealed class StylingMotionTests
{
    private static (UITest Ui, AppState State) Open(string page, Environment environment = Environment.Light)
    {
        (UITest ui, AppState state) = GalleryHarness.Mount(environment);
        GalleryHarness.Show(ui, state, page);
        return (ui, state);
    }

    /// <summary>The one text node with this content inside the example with this test identifier.</summary>
    private static Node In(UITest ui, string example, string text) => ui.Within(example).FindByText(text);

    private static bool Inside(Node node, Node ancestor)
    {
        for (Node? n = node; n is not null; n = n.Parent)
        {
            if (n == ancestor)
                return true;
        }

        return false;
    }

    private static float Luminance(Pixel p) => 0.2126f * p.R + 0.7152f * p.G + 0.0722f * p.B;

    private static Pixel Inside(Image image, Node node, float dx = 6, float dy = 6)
    {
        Rect bounds = UITest.BoundsOf(node);
        return image[(int)(bounds.X + dx), (int)(bounds.Y + dy)];
    }

    // ---- Themes ----

    [TestMethod]
    [DataRow(Environment.Light)]
    [DataRow(Environment.Dark)]
    public void EachSubtreeKeepsItsVariantWhateverTheWindowsTheme(Environment environment)
    {
        (UITest ui, _) = Open("themes", environment);
        using (ui)
        {
            Image image = ui.Capture();
            Pixel light = Inside(image, ui.FindByTestId("themes-panel-Light"));
            Pixel dark = Inside(image, ui.FindByTestId("themes-panel-Dark"));
            Assert.IsGreaterThan(200f, Luminance(light), "The light panel's background is light.");
            Assert.IsLessThan(60f, Luminance(dark), "The dark panel's background is dark.");
        }
    }

    [TestMethod]
    public void ADerivedThemeRepaintsItsSubtreesAccentButton()
    {
        (UITest ui, _) = Open("themes");
        using (ui)
        {
            Node label = In(ui, "themes-derived", "Accent");
            GalleryHarness.Reveal(ui, label); // On screen, to read its pixels.
            ui.RunAnimations();
            Node button = label.Parent!;
            Pixel p = Inside(ui.Capture(), button, 4, UITest.BoundsOf(button).Height / 2);
            Assert.IsLessThan(40, (int)p.R, "Red of the brand green: " + p.R);
            Assert.IsGreaterThan(100, (int)p.G, "Green of the brand green: " + p.G);
        }
    }

    [TestMethod]
    public void UseForTheAppSetsTheApplicationAccent()
    {
        (UITest ui, AppState state) = Open("themes");
        using (ui)
        {
            Node example = ui.FindByTestId("themes-accent");
            List<Node> buttons = ui.FindAll(n => n is TextNode t && t.Content == "Use for the app" && Inside(n, example));
            ui.Click(buttons[2]); // Green.
            ui.RunUntilIdle();
            Assert.AreEqual(Color.Hex(0x107C10), AppTheme.Accent);
            Assert.AreEqual(Color.Hex(0x107C10), state.Settings.Accent);
            ui.Click(In(ui, "themes-accent", "Back to the system's accent"));
            Assert.IsNull(AppTheme.Accent);
        }
    }

    // ---- The control family ----

    [TestMethod]
    public void ChipsToggleByClickAndBySpace()
    {
        (UITest ui, _) = Open("control-family");
        using (ui)
        {
            ui.Click(In(ui, "control-family-chips", "Flagged"));
            ui.RunUntilIdle();
            Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Content == "Filtering by Flagged"));
            ui.Focus(In(ui, "control-family-chips", "Unread").Parent!);
            ui.Press(Key.Space);
            ui.RunUntilIdle();
            Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Content == "Filtering by Unread, Flagged"));
        }
    }

    [TestMethod]
    public void TheSegmentedControlMovesWithTheArrowKeys()
    {
        (UITest ui, _) = Open("control-family");
        using (ui)
        {
            ui.Click(In(ui, "control-family-segmented", "Grid"));
            ui.Press(NamedKey.ArrowRight);
            ui.RunUntilIdle();
            Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Content == "Showing the calendar view"));
        }
    }

    [TestMethod]
    public void TheNumberBoxStepsClampsAndRejectsText()
    {
        (UITest ui, _) = Open("control-family");
        using (ui)
        {
            TextEditorNode field = ui.FindAll<TextEditorNode>().Single(f => Inside(f, ui.FindByTestId("control-family-number")));
            ui.Click(In(ui, "control-family-number", "+"));
            ui.RunUntilIdle();
            Assert.AreEqual("4", field.Text);
            Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Content == "Total: 18.00"));

            ui.Focus(field);
            ui.Press(NamedKey.ArrowUp);
            Assert.AreEqual("5", field.Text);

            field.SelectAll();
            ui.Type("lots");
            ui.RunUntilIdle();
            Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Content.StartsWith("Enter a number from 0 to 99", StringComparison.Ordinal)));

            ui.Tab(); // Focus leaves: the text reverts to the value.
            ui.RunUntilIdle();
            Assert.AreEqual("5", field.Text);

            field.SelectAll();
            ui.Focus(field);
            field.SelectAll();
            ui.Type("120");
            ui.RunUntilIdle();
            Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Content.StartsWith("Enter a number", StringComparison.Ordinal)), "Out of range is invalid.");
        }
    }

    // ---- Motion ----

    private static float ReadX(UITest ui)
    {
        TextNode text = ui.Find<TextNode>(t => t.Content.StartsWith("x = ", StringComparison.Ordinal));
        return float.Parse(text.Content.AsSpan(4), CultureInfo.InvariantCulture);
    }

    [TestMethod]
    public void ATweenStartsFromTheCurrentValueAndEndsOnItsTarget()
    {
        (UITest ui, _) = Open("animated");
        using (ui)
        {
            Assert.AreEqual(-140f, ReadX(ui));
            ui.Click(In(ui, "animated-tween", "Ease to the end"));
            ui.AdvanceTime(TimeSpan.FromMilliseconds(200));
            float mid = ReadX(ui);
            Assert.IsTrue(mid > -140 && mid < 140, "Mid-flight: " + mid);

            // Retarget mid-flight: no jump back to an end.
            ui.Click(In(ui, "animated-tween", "Ease to the start"));
            ui.AdvanceTime(TimeSpan.FromMilliseconds(16));
            float after = ReadX(ui);
            Assert.IsTrue(after < mid && after > -140 + (mid + 140) / 2, "Retargeting continues from where the value is: " + mid + " then " + after);
            ui.RunAnimations();
            Assert.AreEqual(-140f, ReadX(ui));
        }
    }

    [TestMethod]
    public void ARetargetedSpringKeepsItsVelocity()
    {
        (UITest ui, _) = Open("animated");
        using (ui)
        {
            ui.Click(In(ui, "animated-tween", "Spring to the end"));
            ui.AdvanceTime(TimeSpan.FromMilliseconds(120));
            float before = ReadX(ui);
            ui.Click(In(ui, "animated-tween", "Spring to the start"));
            ui.AdvanceTime(TimeSpan.FromMilliseconds(16));
            Assert.IsGreaterThan(before, ReadX(ui), "Still moving towards the end for a moment after the new target.");
            ui.RunAnimations();
            Assert.AreEqual(-140f, ReadX(ui), 0.5f);
        }
    }

    [TestMethod]
    public void SnapAndStopEndTheAnimation()
    {
        (UITest ui, _) = Open("animated");
        using (ui)
        {
            ui.Click(In(ui, "animated-tween", "Ease to the end"));
            ui.AdvanceTime(TimeSpan.FromMilliseconds(100));
            ui.Click(In(ui, "animated-tween", "Stop"));
            float stopped = ReadX(ui);
            ui.AdvanceTime(TimeSpan.FromMilliseconds(300));
            Assert.AreEqual(stopped, ReadX(ui));
            ui.Click(In(ui, "animated-tween", "Snap to the middle"));
            ui.RunUntilIdle();
            Assert.AreEqual(0f, ReadX(ui));
        }
    }

    [TestMethod]
    public void UnderReducedMotionAnAnimationEndsAtTheNextFrame()
    {
        (UITest ui, AppState state) = Open("animated");
        using (ui)
        {
            state.Settings.ReducesMotion = true;
            state.Settings.Apply();
            ui.RunUntilIdle();
            ui.Click(In(ui, "animated-tween", "Ease to the end"));
            ui.AdvanceTime(TimeSpan.FromMilliseconds(32));
            Assert.AreEqual(140f, ReadX(ui));
        }
    }

    [TestMethod]
    public void TheAwaitedSequenceRunsItsStepsInOrder()
    {
        (UITest ui, _) = Open("animated");
        using (ui)
        {
            ui.Click(In(ui, "animated-sequence", "Play the sequence"));
            ui.AdvanceTime(TimeSpan.FromMilliseconds(100));
            Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Content == "Moving"));
            ui.RunAnimations();
            ui.RunUntilIdle();
            Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Content == "Done"));
        }
    }

    [TestMethod]
    public void AnExitingBranchStaysUntilItsExitEnds()
    {
        (UITest ui, _) = Open("enter-exit");
        using (ui)
        {
            ui.Click(In(ui, "enter-exit-show", "Off"));
            ui.RunAnimations();
            Assert.AreEqual(1, ui.FindAll<InfoBarNode>().Count);

            ui.Click(In(ui, "enter-exit-show", "On"));
            ui.AdvanceTime(TimeSpan.FromMilliseconds(50));
            Assert.IsNotNull(ui.TryFind(n => n is InfoBarNode), "Still there while it exits.");
            ui.RunAnimations();
            Assert.IsNull(ui.TryFind(n => n is InfoBarNode), "Gone after the exit.");
        }
    }

    [TestMethod]
    public void ListItemsEnterAndRemovedOnesExit()
    {
        (UITest ui, _) = Open("enter-exit");
        using (ui)
        {
            ui.Click(In(ui, "enter-exit-list", "Add three"));
            ui.RunAnimations();
            Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Content == "Item 6"));
            ui.Click(In(ui, "enter-exit-list", "Remove the first"));
            ui.AdvanceTime(TimeSpan.FromMilliseconds(16));
            Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Content == "Item 1"), "Exiting.");
            ui.RunAnimations();
            Assert.IsNull(ui.TryFind(n => n is TextNode t && t.Content == "Item 1"));
        }
    }

    [TestMethod]
    public void DynamicCrossfadesItsSteps()
    {
        (UITest ui, _) = Open("enter-exit");
        using (ui)
        {
            ui.Click(In(ui, "enter-exit-dynamic", "Next"));
            ui.AdvanceTime(TimeSpan.FromMilliseconds(50));
            Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Content == "Step 1: Choose a plan"), "The old step exits beside the new one.");
            Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Content == "Step 2: Enter your details"));
            ui.RunAnimations();
            Assert.IsNull(ui.TryFind(n => n is TextNode t && t.Content == "Step 1: Choose a plan"));
        }
    }

    [TestMethod]
    public void TransitionsSettleAndAllocateNothingWhileTheyRun()
    {
        (UITest ui, _) = Open("transitions");
        using (ui)
        {
            Node move = In(ui, "transitions-tokens", "Move");
            void Round()
            {
                ui.Click(move);
                for (int i = 0; i < 6; i++)
                    ui.Window.Frame();
            }

            for (int i = 0; i < 10; i++)
                Round();
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 20; i++)
                Round();
            long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.AreEqual(0, bytes, "Bytes allocated by 20 rounds of a click and transition frames.");
            ui.RunAnimations();
        }
    }
}
