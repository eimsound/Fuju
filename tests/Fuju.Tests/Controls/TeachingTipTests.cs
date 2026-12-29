using Fuju.Platform;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>Teaching tips: their content, their buttons and how they leave.</summary>
[TestClass]
public sealed class TeachingTipTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    [TestMethod]
    public void ATipShowsItsContentDisablesItsActionAndFadesAsItCloses()
    {
        var accepted = new Signal<bool>(false);
        int actions = 0;
        StackLayout target = null!, content = null!;
        using var ui = UITest.Mount(() => Column(Spacer().Height(150), target = Button("Target")), new Size(500, 400));
        target.TeachingTip("Title", actionButtonContent: "Go", onActionClick: () => actions++);
        TeachingTipNode tip = TeachingTipNode.Of(target)!;
        tip.Content = Slot(() => content = Stack().Width(100).Height(20));
        tip.IsActionButtonEnabled = () => accepted.Value;
        ui.RunUntilIdle();

        tip.Open();
        ui.AdvanceTime(TimeSpan.FromMilliseconds(500));
        TestPopup popup = ui.Window.Popups.Single();
        Node root = ui.Host.OpenPopupHosts.Single().Root!;
        Assert.IsTrue(content.IsMounted);
        Assert.IsGreaterThan(0f, content.Size.Height);
        Node action = content.Parent!.Children[^1].Children[0];
        Assert.IsFalse(action.IsEffectivelyEnabled);
        accepted.Value = true;
        ui.RunUntilIdle();
        Assert.IsTrue(action.IsEffectivelyEnabled);

        tip.Close();
        ui.AdvanceTime(TimeSpan.FromMilliseconds(20));
        Assert.IsFalse(popup.IsClosed, "it fades out");
        Assert.IsTrue(root.StyleDataOrNull!.IsExiting);
        ui.AdvanceTime(TimeSpan.FromMilliseconds(200));
        Assert.IsTrue(popup.IsClosed);
        Assert.AreEqual(0, actions);
    }
}
