using Fuju.Accessibility;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.Tests.Styling.StyleTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class VisualAlignmentTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    [TestMethod]
    public void CornerRadiiClampCapsOversizedAndCircularRadii()
    {
        CornerRadii knob = new CornerRadii(7).Clamp(12, 12);
        Assert.AreEqual(6f, knob.TopLeft, 1e-4f);
        Assert.AreEqual(6f, knob.TopRight, 1e-4f);
        Assert.AreEqual(6f, knob.BottomRight, 1e-4f);
        Assert.AreEqual(6f, knob.BottomLeft, 1e-4f);

        CornerRadii narrow = new CornerRadii(1.5f).Clamp(2, 3);
        Assert.AreEqual(1f, narrow.TopLeft, 1e-4f);
        Assert.AreEqual(1f, narrow.BottomRight, 1e-4f);

        bool on = false;
        ColumnLayout toggle = null!;
        using var ui = Harness.Open(() => toggle = ToggleSwitch(() => on, v => on = v));
        Node track = toggle.Children[0].Children[0];
        Node knobNode = track.Children[0];
        Quad knobQuad = FillOf(ui, knobNode);
        Assert.AreEqual(6f, knobQuad.CornerRadii.TopLeft, 1e-4f, "paint-time clamping turns 7px knob radius on 12x12 into 6px circle");
    }

    [TestMethod]
    public void CheckedControlsRenderSeamlesslyWithoutBorderDoubleBlendingAndCardsUseInsideBorder()
    {
        bool check = true;
        int radio = 0;
        bool toggle = true;
        RowLayout cb = null!, rb = null!;
        ColumnLayout ts = null!;
        InfoBarNode bar = null!;

        using var ui = Harness.Open(() => Column(
            cb = CheckBox("Check", () => check, v => check = v),
            rb = RadioButton("Radio", () => radio == 0, () => radio = 0),
            ts = ToggleSwitch(() => toggle, v => toggle = v),
            bar = (InfoBarNode)InfoBar(InfoBarSeverity.Informational, "Info", "Body")), width: 500, height: 300);

        StackLayout cbBox = (StackLayout)cb.Children[0];
        Quad cbQuad = QuadAt(ui, cbBox);
        AssertColor(Light(FluentColors.AccentFillColorDefault), cbQuad.Background);
        Assert.AreEqual(default(Edges), cbQuad.BorderWidths, "matching fill and border collapse to one seamless quad");
        Assert.AreEqual(1, QuadsWithin(ui, cbBox), "checked checkbox emits a single quad");

        Hover(ui, cb);
        Quad cbHover = QuadAt(ui, cbBox);
        AssertColor(Light(FluentColors.AccentFillColorSecondary), cbHover.Background);
        Assert.AreEqual(1, QuadsWithin(ui, cbBox), "hover checked checkbox emits a single quad");

        StackLayout rbCircle = (StackLayout)rb.Children[0].Children[0];
        Quad rbQuad = QuadAt(ui, rbCircle);
        AssertColor(Light(FluentColors.AccentFillColorDefault), rbQuad.Background);
        Assert.AreEqual(default(Edges), rbQuad.BorderWidths, "selected radio circle collapses to a single seamless quad");

        Node tsTrack = ts.Children[0].Children[0];
        Quad tsQuad = QuadAt(ui, tsTrack);
        AssertColor(Light(FluentColors.AccentFillColorDefault), tsQuad.Background);
        Assert.AreEqual(default(Edges), tsQuad.BorderWidths, "ON toggle track collapses to a single seamless quad");

        Quad barFill = FillOf(ui, bar);
        Assert.AreEqual(bar.Size.Width - 2f, barFill.Bounds.Width, 0.5f, "InfoBar background is deflated inside its 1px border");
        Assert.AreEqual(bar.Size.Height - 2f, barFill.Bounds.Height, 0.5f);

        AppTheme.Mode = ThemeMode.Dark;
        ui.Window.Move(1000, 1000);
        ui.Pump();
        AssertColor(Dark(FluentColors.AccentFillColorDefault), QuadAt(ui, cbBox).Background);
        Assert.AreEqual(1, QuadsWithin(ui, cbBox), "dark checked checkbox emits a single quad");
    }

    [TestMethod]
    public void DisabledComboBoxAndHoveredMenuSecondaryPartsFollowControlState()
    {
        string? picked = null;
        string? selected = "VeryLongSelectedValue";
        ComboBoxNode<string, string> disabledCombo = null!, selectedCombo = null!;
        StackLayout menuBtn = null!;
        bool subEnabled = true;

        using var ui = Harness.Open(() => Column(
            disabledCombo = ComboBox(() => picked, v => picked = v, ["One", "Two"], placeholder: "Pick").Enabled(false),
            selectedCombo = ComboBox(() => selected, v => selected = v, ["VeryLongSelectedValue"]),
            menuBtn = Button("Menu").MenuFlyout([
                MenuFlyoutItem("Disabled", static () => { }, accelerator: "Ctrl+D", isEnabled: () => false),
                MenuFlyoutSubItem("More", MenuFlyoutItem("Inner", static () => { }, isEnabled: () => subEnabled)),
            ])), width: 400, height: 300);

        var disabledLabel = (TextNode)disabledCombo.Children[0].Children[0].Children[0];
        var disabledChevron = (IconNode)disabledCombo.Children[0].Children[1].Children[0];
        AssertColor(Light(FluentColors.TextFillColorDisabled), disabledLabel.PeekStyle().Foreground, "disabled placeholder uses disabled foreground");
        AssertColor(Light(FluentColors.TextFillColorDisabled), disabledChevron.PeekStyle().Foreground, "disabled chevron uses disabled foreground");

        var selectedLabel = (TextNode)selectedCombo.Children[0].Children[0].Children[0];
        Assert.AreEqual(1, selectedLabel.LineLimit, "ComboBox label truncates cleanly to one line");

        AppTheme.Mode = ThemeMode.HighContrast;
        ui.Window.Click(menuBtn);
        ui.Pump();
        WindowHost popup = ui.Host.OpenPopupHosts[0];
        var level = (MenuLevel)popup.Root!.InteractionState!.Semantics!;
        Node disabledRow = level.Items[0];
        Node subRow = level.Items[1];
        TextNode accel = FindChild<TextNode>(disabledRow, n => n.Content == "Ctrl+D");
        IconNode chevron = FindChild<IconNode>(subRow, static _ => true);

        HighContrastColors hc = popup.Theme.HighContrastColors;
        AssertColor(hc.GrayText, accel.PeekStyle().Foreground, "disabled menu accelerator resolves GrayText in High Contrast");

        Point subCenter = UITest.CenterOf(subRow);
        ui.Window.Popups[0].Move(subCenter.X, subCenter.Y);
        ui.Pump();
        AssertColor(hc.HighlightText, chevron.PeekStyle().Foreground, "hovered submenu chevron resolves HighlightText in High Contrast");
    }

    [TestMethod]
    public void ContentDialogSeparatorLivesOnScrollNodeAndDisappearsWithoutCommands()
    {
        using (UITest ui = UITest.Mount(new Window("Test", new Size(800, 600),
            () => Button("Ask", () => Dialog.Show(new ContentDialog
            {
                Title = "Title",
                Content = () => Text("Body"),
                CloseButtonText = "Close",
            })))))
        {
            ui.Click(ui.FindByText("Ask"));
            ui.RunAnimations();
            var scroll = (ScrollViewNode)ui.Find(static n => n is ScrollViewNode && n.Parent is not StackLayout);
            Assert.AreEqual(new Insets(0, 0, 0, 1), scroll.BorderWidths);
            Assert.AreEqual(new CornerRadii(7, 7, 0, 0), scroll.CornerRadii);
            Assert.AreEqual(default(Insets), ((ColumnLayout)scroll.Content).BorderWidths);
        }

        using (UITest ui = UITest.Mount(new Window("Test", new Size(800, 600),
            () => Button("Ask", () => Dialog.Show(new ContentDialog
            {
                Title = "Info",
                Content = () => Text("No buttons"),
            })))))
        {
            ui.Click(ui.FindByText("Ask"));
            ui.RunAnimations();
            var scroll = (ScrollViewNode)ui.Find(static n => n is ScrollViewNode && n.Parent is not StackLayout);
            Assert.AreEqual(default(Insets), scroll.BorderWidths);
            Assert.AreEqual(new CornerRadii(7, 7, 7, 7), scroll.CornerRadii);
        }
    }

    [TestMethod]
    public void ToastCloseButtonAndHyperlinkButtonHaveFluentHoverAndInsideBorder()
    {
        StackLayout trigger = null!;
        StackLayout link = null!;
        using var ui = Harness.Open(() => Column(
            trigger = Button("Show", () => Toast.Show("Saved", closable: true)),
            link = HyperlinkButton("Docs", static () => { })), width: 600, height: 400);

        AssertColor(Light(FluentColors.SubtleFillColorTransparent), link.PeekStyle().Background, "HyperlinkButton rests with transparent white background");

        ui.Window.Click(trigger);
        ui.Window.Wait(TimeSpan.FromMilliseconds(700));
        var stack = ToastStack.Find(ui.Host)!;
        var toast = (ToastNode)stack.Children[0];
        Quad lightFill = FillOf(ui, toast);
        Assert.AreEqual(toast.Size.Width, lightFill.Bounds.Width, 0.5f, "Transparent border in light theme does not inset Toast background");

        var close = (StackLayout)toast.Children[0].Children[^1].Children[0];
        Hover(ui, close);
        AssertColor(Light(FluentColors.SubtleFillColorSecondary), close.PeekStyle().Background);

        AppTheme.Mode = ThemeMode.HighContrast;
        ui.Pump();
        Quad hcFill = FillOf(ui, toast);
        Assert.AreEqual(toast.Size.Width - 2f, hcFill.Bounds.Width, 0.5f, "Visible border in High Contrast insets Toast background by 1px each side");

        using (var a11y = UITest.Mount(() => Column(trigger = Button("Show", () => { })), new Size(600, 400)))
        {
            Toast.Show(trigger, "Saved", closable: true);
            AccessibleElement closeBtn = a11y.FindAccessible(SemanticRole.Button, ControlStrings.Current.Close);
            Assert.IsNotNull(closeBtn);
        }
    }

    private static int QuadsWithin(Harness ui, Node node)
    {
        Point origin = Origin(node);
        float s = ui.Host.Scale;
        var outer = new Rect(origin.X * s, origin.Y * s, node.Size.Width * s, node.Size.Height * s);
        int count = 0;
        foreach (Quad q in ui.Scene.Quads)
        {
            if (q.Bounds.X >= outer.X && q.Bounds.Y >= outer.Y && q.Bounds.Right <= outer.Right && q.Bounds.Bottom <= outer.Bottom)
                count++;
        }

        return count;
    }

    private static T FindChild<T>(Node root, Func<T, bool> predicate)
        where T : Node
    {
        foreach (Node child in root.Children)
        {
            if (child is T match && predicate(match))
                return match;
            if (TryFindChild(child, predicate) is { } nested)
                return nested;
        }

        throw new AssertFailedException($"Could not find child {typeof(T).Name}.");

        static T? TryFindChild(Node node, Func<T, bool> predicate)
        {
            foreach (Node child in node.Children)
            {
                if (child is T match && predicate(match))
                    return match;
                if (TryFindChild(child, predicate) is { } nested)
                    return nested;
            }

            return null;
        }
    }
}
