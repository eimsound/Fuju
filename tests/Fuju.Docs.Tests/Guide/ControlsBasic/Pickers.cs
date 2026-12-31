using System.Globalization;
using Fuju;
using static Fuju.UI;

namespace ControlsBasic;

public sealed partial class Player : Component
{
    [State] public partial double Position { get; set; }
    [State] public partial double Length { get; set; } = 180;

    protected override Node Build() =>
        Column(
            // snippet: slider-range
            Slider(() => Position, v => Position = v)
                .Limits(static () => 0, () => Length) // Each track has its own length.
                .ValueText(seconds => TimeSpan.FromSeconds(seconds).ToString(@"m\:ss", CultureInfo.InvariantCulture))
                .Width(240)
            // endsnippet: slider-range
        );
}

public sealed partial class Order : Component
{
    [State] public partial double Count { get; set; } = 1;
    [State] public partial double Stock { get; set; } = 12;
    [State] public partial double Price { get; set; } = double.NaN;

    protected override Node Build()
    {
        // snippet: number-box
        NumberBoxNode count = NumberBox(() => Count, v => Count = v, minimum: 0)
            .Limits(static () => 0, () => Stock);       // follows the stock
        count.Field.Header("Quantity");

        // No value is NaN: an emptied box writes it. A format and a parse of your own write and read the text.
        NumberBoxNode price = NumberBox(() => Price, v => Price = v, placeholder: "Any price")
            .Formatter(
                v => $"{v.ToString("N2", UiLocale.Current.Numbers)} €",
                text => double.TryParse(text.TrimEnd('€', ' '), NumberStyles.Number, UiLocale.Current.Numbers, out double v) ? v : null);
        // endsnippet: number-box
        return Column(count, price).Width(240);
    }
}

public sealed partial class Booking : Component
{
    [State] public partial DateOnly? Arrival { get; set; }
    [State] public partial DateOnly? Departure { get; set; }
    [State] public partial TimeOnly? Alarm { get; set; }
    public StateList<DateOnly> Full { get; } = [new DateOnly(2030, 4, 20)];
    public StateList<DateOnly> Holidays { get; } = [];

    protected override Node Build() =>
        Column(
            // snippet: calendar
            CalendarDatePicker(() => Arrival, v => Arrival = v, placeholder: "Arrival")
                .SelectableDates(d => !Full.Contains(d))                    // the others are disabled
                .DayContent(d => Holidays.Contains(d) ? "★" : null)         // below the day's number
                .StartsWeekAsRegion(),                                      // Sunday unless asked
            CalendarDatePicker(() => Departure, v => Departure = v, placeholder: "Departure")
                .DateRange(() => Arrival, static () => null),               // never before the arrival
            // Several dates: a test that says which are selected, and what a click does.
            CalendarView(Holidays.Contains, d => { if (!Holidays.Remove(d)) Holidays.Add(d); }),
            // endsnippet: calendar
            // snippet: date-time-pickers
            DatePicker(() => Arrival, v => Arrival = v),                    // unset shows "month day year"
            DatePicker(() => Arrival, v => Arrival = v).VisibleColumns(day: false).ColumnFormats(month: "MM", year: "yy"),
            TimePicker(() => Alarm, v => Alarm = v, minuteIncrement: 5)
            // endsnippet: date-time-pickers
        );
}

public sealed partial class Reminder : Component
{
    [State] public partial DateOnly? Until { get; set; }
    public StateList<TimeOnly> Alarms { get; } = [];

    protected override Node Build() =>
        Row(
            // snippet: picker-flyouts
            Button("Snooze until", static () => { }).DatePickerFlyout(() => Until, d => Until = d, new DatePickerFlyoutOptions { IsYearVisible = false }),
            Button("Add an alarm", static () => { }).TimePickerFlyout(static () => null, Alarms.Add),
            Button("Due", static () => { }).CalendarFlyout(() => CalendarView(() => Until, d => Until = d).StartsWeekAsRegion())
            // endsnippet: picker-flyouts
        );
}

public sealed partial class Reservation : Component
{
    [State] public partial double Guests { get; set; } = 2;
    [State] public partial DateOnly? Day { get; set; }

    protected override Node Build() =>
        Column(
            // snippet: picker-validation
            NumberBox(() => Guests, v => Guests = v, minimum: 1)
                .Validation(() => Guests > 8 ? Validation.Error("A table seats eight at most.") : Validation.None),
            CalendarDatePicker(() => Day, v => Day = v)
                .Validation(() => Day is null ? Validation.Error("Choose a day.") : Validation.None)
            // endsnippet: picker-validation
        ).Width(240);
}

public sealed partial class Terms : Component
{
    [State] public partial bool Accepts { get; set; }
    [State] public partial double Volume { get; set; } = 40;

    protected override Node Build() =>
        Column(
            // snippet: field
            Field(CheckBox("I accept the terms", () => Accepts, v => Accepts = v))
                .Validation(() => Accepts ? Validation.None : Validation.Error("Accept the terms to go on.")),
            Field(Slider(() => Volume, v => Volume = v))
                .Header("Volume")
                .HelpText("Of the alarm, not of the music.")
                .Validation(() => Volume > 80 ? Validation.Warning("Loud for a night stand.") : Validation.None)
            // endsnippet: field
        ).Width(240);
}

public sealed partial class Duration : Component
{
    [State] public partial int Minutes { get; set; }
    [State] public partial int Seconds { get; set; } = 30;

    protected override Node Build() =>
        // snippet: picker-column
        PickerColumns(
            PickerColumn(static () => 60, static i => $"{i} min", () => Minutes, i => Minutes = i),
            PickerColumn(static () => 60, static i => $"{i} s", () => Seconds, i => Seconds = i));
        // endsnippet: picker-column
}

public sealed partial class Colors : Component
{
    [State] public partial Color Fill { get; set; } = Color.Rgb(0, 120, 212);
    [State] public partial HsvColor Tint { get; set; } = new(210, 0.8, 0.8);
    public int Edits { get; private set; }

    protected override Node Build()
    {
        // snippet: color-picker
        ColorPickerNode picker = ColorPicker(() => Fill, v => Fill = v)
            .PreviousColor(static () => Color.Black)
            .ValueRange(0.2, 1)                                       // no darker colours
            .OnDrag(e => { if (e.Phase == DragPhase.Ended) Edits++; }); // one drag, one step of undo
        picker.SpectrumComponents = ColorSpectrumComponents.HueSaturation;
        picker.Orientation = Orientation.Horizontal;
        picker.IsMoreButtonVisible = true;
        // endsnippet: color-picker

        return Column(
            picker,
            // snippet: color-parts
            ColorSpectrum(() => Tint, c => Tint = c, shape: ColorSpectrumShape.Ring).Width(200),
            ColorSlider(ColorChannel.Value, () => Tint, c => Tint = c),
            ColorHexBox(() => Tint.ToColor(), c => Tint = HsvColor.FromColor(c, Tint), isAlphaEnabled: false)
            // endsnippet: color-parts
        );
    }
}
