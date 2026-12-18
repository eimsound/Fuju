using Fuju.Accessibility;
using Fuju.Fluent;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.Fluent.FluentUI;
using static Fuju.Tests.Accessibility.SemanticTreeTests;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Localization;

[TestClass]
public sealed class UiLocaleTests
{
    [TestMethod]
    public void OrderedPreferencesKeepTheScriptAndUseTheRegionIndependently()
    {
        var preferred = UiLocale.FromPreferences(["?", "fr_FR.UTF-8", "ZH_tw", "en-US"], "en_GB@calendar=gregorian", false);
        Assert.AreEqual("fr-FR", preferred.Language);
        Assert.AreEqual("en-GB", preferred.Region);
        Assert.AreEqual("zh-Hant", preferred.MatchLanguage(["en", "zh", "zh-Hans", "zh-Hant"], "en"));
        Assert.AreEqual("Coller", ControlStrings.For(preferred).Paste);
        Assert.AreEqual("貼上", ControlStrings.For(preferred.WithLanguage("zh-HK")).Paste);
        Assert.AreEqual("粘贴", ControlStrings.For(preferred.WithLanguage("zh-SG")).Paste);
        Assert.AreEqual("en-US", UiLocale.FromPreferences(["bad tag", "en-US-u-hc-h23"]).Language);

        var date = new DateOnly(2026, 4, 3);
        UiLocale chinese = preferred.WithLanguage("zh-Hans");
        UiDateFormats dates = chinese.Dates;
        Assert.IsTrue(dates.Format.IsReadOnly);
        Assert.IsFalse(chinese.Use24HourClock);
        Assert.AreEqual("03/04/2026", date.ToString(dates.Format.ShortDatePattern, dates.Format));
        Assert.AreEqual("2026年4月3日星期五", dates.LongDate(date, weekday: true));
        Assert.AreEqual("下午2:05", new TimeOnly(14, 5).ToString(dates.Format.ShortTimePattern, dates.Format));
        Assert.AreEqual(DayOfWeek.Monday, dates.Format.FirstDayOfWeek);
        Assert.AreEqual("Friday, 3 April 2026", preferred.WithLanguage("en").Dates.LongDate(date, weekday: true));
        Assert.IsTrue(new UiLocale("fr-CA").Use24HourClock);
        Assert.IsFalse(new UiLocale("en-CA").Use24HourClock);
        Assert.IsTrue(new UiLocale("az-Arab").IsRightToLeft);
        Assert.IsTrue(new UiLocale("az-IR").IsRightToLeft);
        Assert.IsFalse(new UiLocale("az-AZ").IsRightToLeft);
        Assert.IsFalse(new UiLocale("ar-Latn").IsRightToLeft);
        Assert.AreEqual("few", UiLocale.PluralCategory("ru", 22));
        Assert.AreEqual("many", UiLocale.PluralCategory("pl", 11));
        Assert.AreEqual("two", UiLocale.PluralCategory("ar", -2));
        Assert.AreEqual("other", UiLocale.PluralCategory("zh-Hans", int.MinValue));
    }

    [TestMethod]
    public void RegionalDigitsApplyToTheSameGregorianDateAcrossNumberingSystems()
    {
        var date = new DateOnly(2026, 4, 3);
        var choice = new Signal<UiLocale>(new UiLocale("ar", "ar-EG", true));
        using var ui = Harness.Open(() => Column(
            CalendarView(date),
            TimePicker(new TimeOnly(14, 5)),
            CalendarDatePicker(date)).Provide(UiLocale.Key, choice), 500, 700);
        Assert.IsNotNull(Find<TextNode>(ui.Root, static t => t.Content == "١٤"));
        Assert.IsNotNull(Find<TextNode>(ui.Root, static t => t.Content == "٠٥"));
        Assert.Contains("٢٠٢٦", UiLocale.At(ui.Root).Dates.ShortDate(date));
        choice.Value = choice.Value.WithRegion("ar-MA");
        ui.Pump();
        Assert.IsNotNull(Find<TextNode>(ui.Root, static t => t.Content == "05"));
        Assert.Contains("2026", UiLocale.At(ui.Root).Dates.ShortDate(date));
        Assert.AreEqual("𞥑𞥒:𞥐𞥐", new UiLocale("ff-Adlm").Dates.LocalizeDigits("12:00"));
        Assert.AreEqual("3/4/2026", new UiLocale("zh-HK").Dates.ShortDate(date));
    }

    [TestMethod]
    public void ChangingASubtreeUpdatesItsExistingLabelsAndSemanticsAndLeavesTheOtherWindowAlone()
    {
        var choice = new Signal<UiLocale>(UiLocale.System);
        TextNode outside = null!, inside = null!, fixedText = null!, second = null!;
        StackLayout button = null!;
        int builds = 0;
        using var ui = Harness.Open(() =>
        {
            builds++;
            return Column(
                outside = Text(() => ControlStrings.Current.Close),
                Column(
                    inside = Text(() => ControlStrings.Current.Close),
                    fixedText = Text(() => UiLocale.Current.Language).Language("ja").Direction(LayoutDirection.LeftToRight),
                    button = Button(() => ControlStrings.Current.Paste, static () => { }))
                    .Provide(UiLocale.Key, choice),
                ShowWindow(() => true, new Window("Other", new Size(200, 100),
                    () => second = Text(() => ControlStrings.Current.Close))));
        }, configure: platform => platform.Locale = UiLocale.FromPreferences(["en-US"], "en-GB", true));
        SemanticTree tree = Activate(ui);
        Assert.AreEqual("Close", second.Content);
        Assert.AreEqual("Paste", Find<TextNode>(button).Content);
        SemanticRecord action = FindElement(tree, SemanticRole.Button, "Paste");
        choice.Value = choice.Value.WithLanguage("zh-Hans");
        ui.Pump();
        Assert.AreEqual(1, builds);
        Assert.AreEqual("关闭", inside.Content);
        Assert.AreEqual("zh-Hans", inside.LanguageAt());
        Assert.AreEqual("en-GB", UiLocale.At(button).Region);
        Assert.AreEqual("粘贴", Find<TextNode>(button).Content);
        Assert.AreEqual(action.Id, FindElement(tree, SemanticRole.Button, "粘贴").Id);
        Assert.AreEqual("Close", outside.Content);
        Assert.AreEqual("Close", second.Content);

        choice.Value = choice.Value.WithLanguage("ar");
        ui.Pump();
        Assert.AreEqual(LayoutDirection.RightToLeft, inside.ResolvedDirection);
        Assert.AreEqual(LayoutDirection.LeftToRight, fixedText.ResolvedDirection);
        Assert.AreEqual("ja", fixedText.LanguageAt());
        Assert.AreEqual("ar", fixedText.Content);
        Assert.AreEqual(LayoutDirection.LeftToRight, outside.ResolvedDirection);
        UiLocale captured = UiLocale.At(inside);
        ui.Platform.Locale = UiLocale.FromPreferences(["fr-FR"], "fr-FR", false);
        ui.Pump();
        Assert.AreEqual("ar", UiLocale.At(inside).Language);
        Assert.AreEqual("fr-FR", UiLocale.At(inside).Region);
        Assert.AreEqual("en-GB", captured.Region);
        Assert.IsTrue(captured.Use24HourClock);
        Assert.AreEqual("Fermer", second.Content);
        choice.Value = UiLocale.System;
        ui.Pump();
        Assert.AreEqual("Fermer", inside.Content);
        Assert.AreEqual("fr-FR", outside.LanguageAt());
        Assert.AreEqual(LayoutDirection.LeftToRight, inside.ResolvedDirection);
    }

    [TestMethod]
    public void APlatformChangeUpdatesTheClockAndDateButKeepsExplicitOverrides()
    {
        var date = new DateOnly(2024, 2, 29);
        var time = new TimeOnly(12, 0);
        CalendarDatePickerNode picker = null!, custom = null!;
        TimePickerNode follows = null!, twelve = null!, full = null!;
        int writes = 0;
        using var ui = Harness.Open(() => Column(
            picker = CalendarDatePicker(() => date, _ => writes++),
            custom = CalendarDatePicker(date, dateFormat: "yyyy-MM-dd"),
            follows = TimePicker(() => time, _ => writes++, minuteIncrement: 5),
            twelve = TimePicker(time, use24HourClock: false),
            full = TimePicker(time, true)), 450, 500,
            configure: p => p.Locale = UiLocale.FromPreferences(["en-US"], "en-US", false));
        Activate(ui);
        Assert.AreEqual("2/29/2024", Find<TextNode>(picker).Content);
        Assert.AreEqual("12:00 PM", follows.SemanticRecord!.Properties.Value);
        Assert.AreEqual("12:00", full.SemanticRecord!.Properties.Value);

        ui.Platform.Locale = UiLocale.FromPreferences(["zh-CN"], "en-GB", true, "dd.MM.yyyy");
        ui.Pump();
        Assert.AreEqual("29.02.2024", Find<TextNode>(picker).Content);
        Assert.AreEqual("2024-02-29", Find<TextNode>(custom).Content);
        Assert.AreEqual("12:00", follows.SemanticRecord!.Properties.Value);
        Assert.AreEqual("下午12:00", twelve.SemanticRecord!.Properties.Value);
        Assert.AreEqual("下午", Find<TextNode>(twelve).Content);
        Assert.AreEqual(0, writes);
    }

    [TestMethod]
    public void CalendarKeepsSundayAndTheFocusedLeapDayWhenItsLanguageChangesInAnOpenPopup()
    {
        var choice = new Signal<UiLocale>(new UiLocale("en-GB", "en-GB"));
        CalendarDatePickerNode picker = null!;
        int writes = 0;
        using var ui = Harness.Open(() => Column(
            picker = CalendarDatePicker(() => new DateOnly(2024, 2, 29), _ => writes++))
            .Provide(UiLocale.Key, choice), 500, 600);
        ui.Window.Click(picker);
        ui.Pump();
        WindowHost host = ui.Host.OpenPopupHosts.Single();
        SemanticTree tree = host.Semantics!;
        tree.Activate();
        ui.Pump();
        Node? focus = host.FocusedNode;
        Assert.IsNotNull(focus);
        Assert.AreEqual("29", Find<TextNode>(focus).Content);
        Assert.AreEqual(0, FindElement(tree, SemanticRole.ColumnHeader, "Sunday").Properties.ColumnIndex);
        Assert.AreEqual(4, FindElement(tree, SemanticRole.GridCell, "29 February 2024").Properties.ColumnIndex);
        choice.Value = choice.Value.WithLanguage("zh-Hans");
        ui.Pump();
        Assert.AreSame(host, ui.Host.OpenPopupHosts.Single());
        Assert.AreSame(focus, host.FocusedNode);
        Assert.AreEqual("2024年2月", Find<TextNode>(host.Root!, static n => n.Content.EndsWith('月')).Content);
        Assert.AreEqual(0, FindElement(tree, SemanticRole.ColumnHeader, "星期日").Properties.ColumnIndex);
        Assert.AreEqual(4, FindElement(tree, SemanticRole.GridCell, "2024年2月29日").Properties.ColumnIndex);
        Assert.AreEqual("29/02/2024", Find<TextNode>(picker).Content);
        Assert.AreEqual(0, writes);
    }

    [TestMethod]
    public void DateColumnsMoveInPlaceWithTheirDraftAndKeyboardOrder()
    {
        var choice = new Signal<UiLocale>(new UiLocale("en", "en-US"));
        DatePickerNode picker = null!;
        var changes = new List<DateOnly>();
        using var ui = Harness.Open(() => Column(
            picker = DatePicker(() => new DateOnly(2024, 2, 29), changes.Add, 2023, 2025))
            .Provide(UiLocale.Key, choice), 500, 600);
        Assert.AreEqual("February", Find<TextNode>(picker).Content);
        ui.Window.Click(picker);
        ui.Pump();
        WindowHost popup = ui.Host.OpenPopupHosts.Single();
        Assert.AreEqual("February", Find<TextNode>(popup.FocusedNode!).Content);
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowRight));
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowUp));
        ui.Pump();
        Node day = popup.FocusedNode!;
        Assert.AreEqual("28", Find<TextNode>(day).Content);
        choice.Value = choice.Value.WithRegion("en-GB").WithLanguage("zh-Hans");
        ui.Pump();
        Assert.AreSame(day, popup.FocusedNode);
        Assert.AreEqual("29", Find<TextNode>(picker).Content);
        Assert.AreEqual("28", Find<TextNode>(day).Content);
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowRight));
        ui.Pump();
        Assert.AreEqual("二月", Find<TextNode>(popup.FocusedNode!).Content);
        Assert.IsEmpty(changes);
        Accept(ui, popup);
        Assert.AreEqual(new DateOnly(2024, 2, 28), changes.Single());
    }

    [TestMethod]
    [DataRow(0, "上午", "00")]
    [DataRow(12, "下午", "12")]
    [DataRow(23, "下午", "23")]
    public void ClockChangesPreserveTheDraftAndMovePeriodFocusToTheSameHour(int hour, string period, string digits)
    {
        var choice = new Signal<UiLocale>(new UiLocale("zh-Hans", "en-GB", false));
        var changes = new List<TimeOnly>();
        TimePickerNode picker = null!;
        using var ui = Harness.Open(() => Column(
            picker = TimePicker(() => new TimeOnly(hour, 5), changes.Add, minuteIncrement: 5))
            .Provide(UiLocale.Key, choice), 500, 600);
        Assert.AreEqual(period, Find<TextNode>(picker).Content);
        ui.Window.Click(picker);
        ui.Pump();
        WindowHost popup = ui.Host.OpenPopupHosts.Single();
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowRight));
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowLeft));
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowLeft));
        ui.Pump();
        Assert.AreEqual(period, Find<TextNode>(popup.FocusedNode!).Content);
        choice.Value = choice.Value.With24HourClock(true);
        ui.Pump();
        Assert.AreSame(popup, ui.Host.OpenPopupHosts.Single());
        Assert.AreEqual(digits, Find<TextNode>(popup.FocusedNode!).Content);
        Assert.IsEmpty(changes);
        Accept(ui, popup);
        Assert.AreEqual(new TimeOnly(hour, 10), changes.Single());
    }

    private static void Accept(Harness ui, WindowHost popup)
    {
        SemanticTree tree = popup.Semantics!;
        tree.Activate();
        ui.Pump();
        var accept = FindElement(tree, SemanticRole.Button, "确定");
        Assert.IsTrue(tree.Perform(accept.Id, new SemanticActionRequest(SemanticAction.Click)));
        ui.Pump();
    }

    [TestMethod]
    public void AnOpenMenuFollowsItsOwnerWithoutRecreatingTheItem()
    {
        var choice = new Signal<UiLocale>(new UiLocale("en"));
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(button = Button("Edit")
            .MenuFlyout(MenuFlyoutItem(() => ControlStrings.Current.Paste, static () => { })))
            .Provide(UiLocale.Key, choice));
        ui.Window.Click(button);
        ui.Pump();
        WindowHost popup = ui.Host.OpenPopupHosts.Single();
        Node item = popup.FocusedNode!;
        TextNode label = Find<TextNode>(item);
        Assert.AreEqual("Paste", label.Content);
        choice.Value = choice.Value.WithLanguage("zh-Hant");
        ui.Pump();
        Assert.AreSame(item, popup.FocusedNode);
        Assert.AreEqual("貼上", label.Content);
        Assert.AreEqual("zh-Hant", label.LanguageAt());
    }

    [TestMethod]
    public void ExplicitAndInferredClockOverloadsAcceptExistingCallSites()
    {
        var time = new TimeOnly(19, 5);
        Func<TimeOnly, bool, int, TimePickerNode> uncontrolled = TimePicker;
        Func<Func<TimeOnly>, Action<TimeOnly>, bool, int, TimePickerNode> controlled = TimePicker;
        using var ui = Harness.Open(() => Column(
            TimePicker(time, default),
            TimePicker(() => time, static _ => { }, use24HourClock: default),
            uncontrolled(time, true, 10),
            controlled(() => time, static _ => { }, false, 1),
            TimePicker(time, minuteIncrement: 5),
            TimePicker(time, use24HourClock: null)), 400, 500,
            configure: p => p.Locale = UiLocale.FromPreferences(["en-GB"], use24HourClock: true));
        var pickers = ui.Root.Children.ToArray().Cast<TimePickerNode>().Select(p => p.Use24HourClock).ToArray();
        CollectionAssert.AreEqual(new[] { false, false, true, false, true, true }, pickers);
    }

    [TestMethod]
    public void ADeclaredWindowAndAnOpenPopupMirrorWithTheirDeclaringSubtree()
    {
        var choice = new Signal<UiLocale>(new UiLocale("en"));
        TextNode second = null!;
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(
            button = Button("Menu").MenuFlyout(MenuFlyoutItem(() => ControlStrings.Current.Copy, static () => { })),
            ShowWindow(() => true, new Window("Second", () => second = Text(() => ControlStrings.Current.Close))))
            .Provide(UiLocale.Key, choice));
        ui.Window.Click(button);
        ui.Pump();
        WindowHost popup = ui.Host.OpenPopupHosts.Single();
        Assert.AreEqual(LayoutDirection.LeftToRight, popup.Root!.ResolvedDirection);
        choice.Value = new UiLocale("ar");
        ui.Pump();
        Assert.AreEqual("ar", second.LanguageAt());
        Assert.AreEqual(LayoutDirection.RightToLeft, second.ResolvedDirection);
        Assert.AreEqual(LayoutDirection.RightToLeft, popup.Root!.ResolvedDirection);
        Assert.AreEqual("ar", Find<TextNode>(popup.Root!).LanguageAt());
        Assert.AreEqual(LayoutDirection.LeftToRight, ui.Host.Direction);
    }

    [TestMethod]
    public void AnInterfaceWithoutTranslationsIsMirroredForALanguageItChoosesAndNotForTheUsers()
    {
        var choice = new Signal<UiLocale>(UiLocale.System);
        TextNode inside = null!;
        using var ui = Harness.Open(
            () => Column(inside = Text(() => ControlStrings.Current.Close).Provide(UiLocale.Key, choice)),
            configure: p => p.Locale = UiLocale.FromPreferences(["ar-EG"]));
        Assert.AreEqual(LayoutDirection.LeftToRight, ui.Host.Direction);
        Assert.AreEqual(ControlStrings.For(new UiLocale("ar")).Close, inside.Content, "the controls' own words follow the user");
        choice.Value = UiLocale.System.With24HourClock(true);
        ui.Pump();
        Assert.AreEqual(LayoutDirection.LeftToRight, inside.ResolvedDirection, "a choice that names no language mirrors nothing");
        choice.Value = new UiLocale("ar-EG");
        ui.Pump();
        Assert.AreEqual(LayoutDirection.RightToLeft, inside.ResolvedDirection);
    }
}
