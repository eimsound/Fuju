using Fuju;
using Fuju.Testing;

namespace LocalisationGuide.Tests;

[TestClass]
public sealed class LocalisationTests
{
    [TestMethod]
    public void TheSamePageFollowsTheApplicationTableAndIndependentSettings()
    {
        var count = new Signal<int>(1);
        int saves = 0;
        using var ui = UITest.Mount(() => new Editor(new Files("Ada", count, () => saves++)));
        var editor = ui.Find<Editor>();
        ui.Platform.Locale = UiLocale.FromPreferences(["fr-FR"], "en-US", true);
        ui.RunUntilIdle();
        TextNode greeting = ui.FindByText("Hello, Ada");
        TextNode files = ui.FindByText("1 file");
        TextNode date = ui.FindByText("4/3/2026");
        var english = AppText.For(UiLocale.At(greeting));

        editor.UseChinese();
        editor.UseBritishDates();
        editor.UseTwelveHours();
        count.Value = 2;
        ui.RunUntilIdle();
        Assert.AreEqual("你好，Ada", greeting.Content);
        Assert.AreEqual("2 个文件", files.Content);
        Assert.AreEqual("03/04/2026", date.Content);
        Assert.AreEqual("粘贴到这里", ControlStrings.At(greeting).Paste);
        Assert.AreEqual("Save", english.Save);
        Assert.IsNotNull(ui.FindByText("下午"));
        ui.Click(ui.FindByText("保存"));
        Assert.AreEqual(1, saves);

        editor.FollowSystem();
        ui.RunUntilIdle();
        Assert.AreEqual("2 files", files.Content);
        Assert.AreEqual("4/3/2026", date.Content);
        ui.Platform.Locale = UiLocale.FromPreferences(["fr-FR", "zh-SG"], "fr-FR", true);
        ui.RunUntilIdle();
        Assert.AreEqual("你好，Ada", greeting.Content);
        Assert.AreEqual("关闭", ControlStrings.At(greeting).Close);
        Assert.AreEqual("03/04/2026", date.Content);
    }
}
