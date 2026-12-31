# Localisation

A date picker, an edit menu and the labels a screen reader announces follow the user's preferences as soon as
the control is on screen. There is no application setup for these defaults. Add a string table when the application
has messages of its own, or when it needs to change a control's wording.

## Translate an application

In the application project, name the class to generate and the language used when none of the user's languages
match. A qualified name such as `Mail.AppText` puts the class in a namespace. The defaults are `AppText` and `en`.

```xml
<ItemGroup>
  <FujuStrings Include="Strings/*.json" ClassName="AppText" DefaultLanguage="en" />
</ItemGroup>
```

The file names are language tags. The default file, here `Strings/en.json`, defines the messages and their arguments.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Localisation/Strings/en.json -->
```json
{
  "Save": "Save",
  "Welcome": { "text": "Hello, {name}", "parameters": { "name": "string" } },
  "FileCount": {
    "plural": "count",
    "parameters": { "count": "int" },
    "one": "{count} file",
    "other": "{count} files"
  }
}
```
<!-- endsnippet -->

In `Strings/zh-Hans.json` translate whole messages. Arguments can move within a sentence. The entry for
`Controls.Paste` changes just the edit menu's Paste command in Simplified Chinese.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Localisation/Strings/zh-Hans.json -->
```json
{
  "Save": "保存",
  "Welcome": "你好，{name}",
  "FileCount": { "other": "{count} 个文件" },
  "Controls.Paste": "粘贴到这里"
}
```
<!-- endsnippet -->

Use the generated members in tracked functions. The label on a button can be a function just like the text in a
label. A string read once in `Build` keeps its value. The JSON files are compiler inputs. The application needs no
runtime file lookup or reflection.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Localisation/Files.cs#files -->
```csharp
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
```
<!-- endsnippet -->

Use valid C# names as keys and parameter names. Parameters may be `string`, `int`, `long`, `double` or `decimal`.
Numbers inserted into a message use invariant formatting. For formatted amounts, pass the formatted string.
In a message, `{{` and `}}` give literal braces. For plurals, name an `int` parameter and give the forms used by
the translation's language (`zero`, `one`, `two`, `few`, `many`, `other`). Supply `other` in every language.
A form such as “One file” can omit the count. The compiler [reports missing messages and mistakes](../diagnostics.md#translation-tables).

## Choose or change the language

Fuju tries the user's preferred languages in order, checking the full tag, its script and its parents. For
example, `zh-TW` matches `zh-Hant` before `zh`. With the two files above, a user who prefers French, then
Simplified Chinese, sees the application and its controls in Simplified Chinese. With only French in the list,
both use English. In both cases a French region still gives French numeric dates.

When the application has no table, each component can match the whole preference list. Missing messages fall
back individually to a parent translation and then the component's default. A control's explicit label wins.
An application can override one built-in key with `Controls.` followed by its `ControlStrings` member name.
A component package names its own prefix. Applications that set a whole table with `ControlStrings.Current`
keep that table across windows until they call `ControlStrings.UseLocale()`.

Give a window's root, a page or just one subtree its own signal to change its settings while it is open.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Localisation/Files.cs#settings -->
```csharp
public sealed class Editor(Node page) : Component
{
    private readonly Signal<UiLocale> _locale = new(UiLocale.System);

    protected override Node Build() => Column(page).Provide(UiLocale.Key, _locale);

    public void UseChinese() => _locale.Value = _locale.Value.WithLanguage("zh-Hans");
    public void UseBritishDates() => _locale.Value = _locale.Value.WithRegion("en-GB");
    public void UseTwelveHours() => _locale.Value = _locale.Value.With24HourClock(false);
    public void FollowSystem() => _locale.Value = UiLocale.System;
}
```
<!-- endsnippet -->

Each setting left open follows the platform. Pass `null` to a `With…` method to restore just that setting.
A popup or a secondary window follows the subtree that opened it. The language also supplies the default glyph
language, and the layout direction once the interface is in it: an application with a string table is mirrored when
the translation it shows reads from right to left, and one without is not mirrored for the user's language, only for
one it chooses itself (`new UiLocale("ar")`). Use [`.Language(...)`](text.md) to choose glyph forms and
[`.Direction(...)`](layout.md) to choose layout direction independently.

Read `UiLocale.Current` in a binding and `UiLocale.At(node)` in a synchronous handler for a mounted node.
Capture `AppText.For(UiLocale.At(node))` on the UI thread before formatting messages in background work.
A captured value stays in the chosen language. No process or thread culture changes.

## Dates and clocks

The controls keep Gregorian `DateOnly` and `TimeOnly` values. The interface language provides month and weekday
names, written dates, spoken labels and day periods. The region determines the digits, order and separators of numeric
dates. The user's clock preference is independent. For 3 April 2026 at 14:05 with British formats and a
12-hour clock, switching from English to Simplified Chinese changes “April 2026” to “2026年4月” and “2:05 PM”
to “下午2:05”. The numeric date remains `03/04/2026`.

| Fluent control | Default and overrides |
| --- | --- |
| `CalendarView` | Weeks start on Sunday as in WinUI; `StartsWeekAsRegion()` starts them as the region does. The headings and accessible names follow the language. |
| `NumberBox` | Writes and reads numbers with the region's separators, groups of digits, signs and digits. |
| `CalendarDatePicker` | Uses the regional short date. Pass `dateFormat: "yyyy-MM-dd"` to keep an ISO-style display. |
| `DatePicker` | The fields and the columns in the flyout follow the region's field order. |
| `TimePicker` | Omit `use24HourClock` to follow the user's clock. Pass `true` for 24 hours or `false` for 12. Existing compiled calls keep the value passed by the old overload. |

Changing settings while a picker is open keeps its draft. Only accepting an edit writes the selected value.
For a label, `UiLocale.Current.Dates.LongDate(date, weekday: true)` writes the whole date.
Use `UiLocale.Current.Dates.ShortDate(date)` for a numeric date in the regional digits.
`UiLocale.Current.Dates.Format` is a read-only `DateTimeFormatInfo` for every standard format of .NET: a month and day
(`"M"`, “3 April”), a month and year (`"Y"`), a time without and with seconds (`"t"` and `"T"`, on the clock in use) and
a date with a time (`"g"`, `"G"`, `"f"`, `"F"`). `AbbreviatedDatePattern`, `AbbreviatedMonthDayPattern` and
`AbbreviatedYearMonthPattern` are the short written forms, for a chart's axis or a narrow column. The built-in Gregorian
data works with [.NET invariant globalisation](text.md#numbers-dates-and-currency), including in a browser.

## Numbers

Read `UiLocale.Current` in a binding and write a number to show with `FormatNumber` and a .NET format string. The region
gives the separators, the groups of digits, the minus and percent signs with their place and spacing, and the digits.

| Region | `FormatNumber(1234567.5, "N1")` | `FormatNumber(0.46, "P0")` | `FormatCompact(12_900_000)`, in the region's language |
| --- | --- | --- | --- |
| `en-US` | 1,234,567.5 | 46% | 12.9M |
| `de-DE` | 1.234.567,5 | 46 % | 12,9 Mio. |
| `tr-TR` | 1.234.567,5 | %46 | 12,9 Mn |
| `en-IN` | 12,34,567.5 | 46% | 1.3Cr |
| `zh-CN` | 1,234,567.5 | 46% | 1290万 |

`FormatCompact` abbreviates a large number with the interface language's units. A language without a unit for a number
writes it whole: 12,900 is “12.9K” in English and “12.900” in German. Pass `decimals` for more or fewer than one.
`FormatCompactAs(value, reference)` uses the unit of another number, for numbers read side by side: with the largest
value of an axis as the reference, its labels are 0.5M, 1M and 1.5M rather than 500K, 1M and 1.5M.

`UiLocale.Current.Numbers` is the read-only `NumberFormatInfo` behind them, for `ToString` and `TryParse`. It writes ASCII
digits, and always separates groups: `FormatNumber` also writes 2500 without a separator where the region does (Spain,
Poland, Portugal). A `NumberBox` reads the region's digits, separators and groups, and with the format `P` a percentage as
it writes it. Amounts of money need the currency's own rules: see
[Numbers, dates and currency](text.md#numbers-dates-and-currency).

## Packaging

A trimmed publication keeps every translation of the controls it uses by default. To keep English and Simplified
Chinese in a smaller application, set this property in its project.

```xml
<PropertyGroup>
  <FujuControlLanguages>en;zh-Hans</FujuControlLanguages>
</PropertyGroup>
```

The list retains parent languages and the component's default. `zh-CN` also keeps `zh-Hans`. This setting leaves
application messages and regional date formats available independently. An untrimmed build can still contain
the unused data.

A control library can use the same `FujuStrings` item with `Component="Example.Charts"` and a class name of its
own. Read the generated members inside bindings or semantic descriptions. Consumers can supply
`Example.Charts.MessageName` in their application table. In the package's `buildTransitive` props, include the
non-default translation tags as `FujuControlLanguage` items so the application's language list can trim them.
