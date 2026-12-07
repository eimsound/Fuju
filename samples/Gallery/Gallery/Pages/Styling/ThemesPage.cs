using System.Globalization;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("themes", "Themes and accent colours", PageGroup.Styling, Icon = nameof(FluentIcons.DarkTheme20Regular), Order = 2,
    Description = "Light, dark and high contrast for a whole window (Settings) or for one subtree, themes derived with changed tokens, the accent palette, and the application's own tokens.",
    Keywords = "theme dark light high contrast variant accent palette derive subtree token define application brand")]
public sealed partial class ThemesPage : Component
{
    protected override Node Build() => Column(
            Example<Subtree>("themes-subtree", "A theme per subtree", "The same controls under .Theme(ThemeVariant.Light), .Dark and .HighContrast, whatever the window's theme is."),
            Example<Derived>("themes-derived", "A derived theme", ".Theme(t => t.With(...)) overrides tokens for a subtree; it is derived again when the inherited theme changes."),
            Example<Accents>("themes-accent", "Accent colours", "Theme.WithAccent derives Fluent's seven accent shades from one colour (AccentPalette.Derive); \"Use for the app\" sets AppTheme.Accent, as Settings does."),
            Example<ApplicationTokens>("themes-app-tokens", "The application's own tokens", "ColorToken.Define gives a colour per variant that any colour modifier takes; ThemeToken<T> holds a value of any type per variant."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Subtree : Component
    {
        [State] public partial bool On { get; set; }
        [State] public partial bool Checked { get; set; }

        protected override Node Build() => Row(
            Panel("Light", ThemeVariant.Light),
            Panel("Dark", ThemeVariant.Dark),
            Panel("High contrast", ThemeVariant.HighContrast))
            .Gap(12)
            .AlignItems(Align.Stretch);

        private Node Panel(string title, ThemeVariant variant) =>
            Column(
                Text(title).TextStyle(FluentTextStyles.BodyStrong),
                Row(Button("Button", () => { }), AccentButton("Accent", () => { })).Gap(8),
                CheckBox("Check box", () => Checked, v => Checked = v),
                ToggleSwitch(() => On, v => On = v).AccessibleName("Toggle switch"))
            .Gap(12)
            .Padding(16)
            .Grow()
            .Background(FluentColors.SolidBackgroundFillColorBase)
            .Border(1, FluentColors.CardStrokeColorDefault)
            .CornerRadius(FluentMetrics.OverlayCornerRadius)
            .Theme(variant)
            .TestId("themes-panel-" + title);
    }

    [Example]
    public sealed partial class Derived : Component
    {
        [State] public partial bool On { get; set; }

        protected override Node Build() => Column(
                Text("Inside this panel the accent fill is a brand green and controls are square."),
                Row(AccentButton("Accent", () => { }), ToggleSwitch(() => On, v => On = v).AccessibleName("Toggle switch")).Gap(12).AlignItems(Align.Center))
            .Gap(12)
            .Padding(16)
            .Background(FluentColors.CardBackgroundFillColorDefault)
            .CornerRadius(FluentMetrics.OverlayCornerRadius)
            .Theme(t => t.With(b => b
                .Set(FluentColors.AccentFillColorDefault, Color.Hex(0x107C10))
                .Set(FluentColors.AccentFillColorSecondary, Color.Hex(0x1E8C1E))
                .Set(FluentColors.AccentFillColorTertiary, Color.Hex(0x2A9A2A))
                .Set(FluentMetrics.ControlCornerRadius, 0)));
    }

    [Example]
    public sealed partial class Accents : Component
    {
        private static readonly (string Name, Color Color)[] Choices =
        [
            ("Blue", Color.Hex(0x0078D4)), ("Purple", Color.Hex(0x8764B8)), ("Green", Color.Hex(0x107C10)), ("Orange", Color.Hex(0xCA5010)),
        ];

        [State] public partial double Value { get; set; } = 60;

        protected override Node Build()
        {
            Settings settings = AppState.Get().Settings;
            ColumnLayout column = Column().Gap(16);
            foreach ((string name, Color color) in Choices)
            {
                AccentPalette palette = AccentPalette.Derive(color);
                column.Add(Row(
                        Text(name).Width(64),
                        Row(Shade(palette.Dark3), Shade(palette.Dark2), Shade(palette.Dark1), Shade(palette.Accent),
                            Shade(palette.Light1), Shade(palette.Light2), Shade(palette.Light3)).Gap(2),
                        AccentButton("Accent", () => { }),
                        Slider(() => Value, v => Value = v).Width(120).AccessibleName(name + " slider"),
                        Button("Use for the app", () => { settings.Accent = color; settings.Apply(); }))
                    .Gap(12)
                    .AlignItems(Align.Center)
                    .Theme(t => t.WithAccent(color)));
            }

            column.Add(Button("Back to the system's accent", () => { settings.Accent = null; settings.Apply(); }));
            return column;
        }

        private static Node Shade(Color color) => Stack().Width(20).Height(20).Background(color).CornerRadius(2);
    }

    [Example]
    public sealed partial class ApplicationTokens : Component
    {
        /// <summary>A brand colour per variant; in high contrast, the user's highlight colour.</summary>
        public static readonly ColorToken Brand = ColorToken.Define(Color.Hex(0x6B2FBA), Color.Hex(0xB794F6), HighContrastRole.Highlight);

        /// <summary>A value of any type per variant.</summary>
        public static readonly ThemeToken<float> BannerHeight = new(48, 56, 64);

        protected override Node Build() => Column(
            Stack(Text("Brand").Color(FluentColors.TextOnAccentFillColorPrimary))
                .AlignItems(Align.Center)
                .Height(48)
                .Background(Brand)
                .CornerRadius(FluentMetrics.ControlCornerRadius),
            Text("BannerHeight: light " + Theme.Light.Get(BannerHeight).ToString(CultureInfo.InvariantCulture)
                + ", dark " + Theme.Dark.Get(BannerHeight).ToString(CultureInfo.InvariantCulture)
                + ", high contrast " + Theme.HighContrast.Get(BannerHeight).ToString(CultureInfo.InvariantCulture))
                .Color(FluentColors.TextFillColorSecondary))
            .Gap(12);
    }
}
