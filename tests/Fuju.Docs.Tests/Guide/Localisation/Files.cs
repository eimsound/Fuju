using Fuju;
using static Fuju.Fluent.FluentUI;
using static Fuju.UI;

namespace LocalisationGuide;

// snippet: files
public sealed class Files(string name, Signal<int> count, Action save) : Component
{
    protected override Node Build() =>
        Column(
            Text(() => AppText.Welcome(name)),
            Text(() => AppText.FileCount(count.Value)),
            Button(() => AppText.Save, save),
            CalendarDatePicker(new DateOnly(2026, 4, 3)),
            TimePicker(new TimeOnly(14, 5)));
}
// endsnippet: files

// snippet: settings
public sealed class Editor(Node page) : Component
{
    private readonly Signal<UiLocale> _locale = new(UiLocale.System);

    protected override Node Build() => Column(page).Provide(UiLocale.Key, _locale);

    public void UseChinese() => _locale.Value = _locale.Value.WithLanguage("zh-Hans");
    public void UseBritishDates() => _locale.Value = _locale.Value.WithRegion("en-GB");
    public void UseTwelveHours() => _locale.Value = _locale.Value.With24HourClock(false);
    public void FollowSystem() => _locale.Value = UiLocale.System;
}
// endsnippet: settings
