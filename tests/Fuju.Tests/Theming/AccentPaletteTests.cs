using System.Globalization;
using System.Text;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Tests.Styling;
using Fuju.Theming;
using static Fuju.Tests.Styling.StyleTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Theming;

/// <summary>The accent palette: the system's used as it is, derived where the system gives one colour, followed live.</summary>
[TestClass]
public sealed class AccentPaletteTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    /// <summary>
    /// Palettes Windows itself computed (<c>AccentPalette</c>, Light3 to Dark3), for comparison with the derivation.
    /// The first was read on the Windows 11 build machine (where it equals <c>UISettings</c>' shades); the others were
    /// published as registry exports, labelled Windows 11 by their sources (see FluentTokens.md for the list).
    /// </summary>
    internal static readonly (string Source, uint[] Shades)[] Windows11 =
    [
        ("measured, build machine", [0xB2E8EF, 0x90C8D9, 0x4C95BC, 0x3E7DA5, 0x30638A, 0x1F4368, 0x0B1E41]),
        ("published", [0x99EBFF, 0x4CC2FF, 0x0091F8, 0x0078D4, 0x0067C0, 0x003E92, 0x001A68]),
        ("published", [0x9CEBFF, 0x40BDFF, 0x007FDC, 0x0063B1, 0x0055A1, 0x00337C, 0x00145A]),
        ("published", [0x7CFBFC, 0x21F6FA, 0x04ADB2, 0x038387, 0x037276, 0x024B4E, 0x01282A]),
        ("published", [0x95EF81, 0x45E532, 0x19A115, 0x107C10, 0x0E6D0E, 0x084B08, 0x032B03]),
        ("published", [0x5FFFAF, 0x26FF8E, 0x00E775, 0x00CC6A, 0x00B25A, 0x007635, 0x003F13]),
        ("published", [0xFB9D8B, 0xF46762, 0xEF2733, 0xE81123, 0xD20E1E, 0x9E0912, 0x6F0306]),
        ("published", [0xFFAB9B, 0xFF8279, 0xFF5653, 0xFF4343, 0xFF1F1F, 0xC90000, 0x7C0000]),
        ("published", [0xFBB4B7, 0xF38A91, 0xEB5C68, 0xE74856, 0xE32938, 0xA6161E, 0x650D0F]),
        ("published", [0xE6CEF0, 0xBA9CD4, 0x8963B8, 0x744DA9, 0x654199, 0x402775, 0x1F0E54]),
        ("published", [0xF5C07C, 0xF09346, 0xE46012, 0xCA5010, 0xB6440E, 0x872808, 0x5C0E03]),
    ];

    /// <summary>Windows 10's preset palettes, from the same kind of exports.</summary>
    internal static readonly (string Source, uint[] Shades)[] Windows10 =
    [
        ("published", [0xA6D8FF, 0x76B9ED, 0x429CE3, 0x0078D7, 0x005A9E, 0x004275, 0x002642]),
        ("published", [0xFFE8A8, 0xFFE08C, 0xFFD35C, 0xFFB900, 0xBA8900, 0x805E00, 0x4D3800]),
        ("published", [0xFD865F, 0xFC7551, 0xF86342, 0xF7630C, 0xD04122, 0x9C311A, 0x792714]),
        ("published", [0xFFBDC2, 0xFF99A1, 0xF05965, 0xE81123, 0x99000D, 0x6E0009, 0x470006]),
        ("published", [0xF6C0FF, 0xE59DF0, 0xCC7BD9, 0xB146C2, 0x7D3189, 0x512059, 0x38163D]),
        ("published", [0x86CAFF, 0x5FB2F2, 0x1E91EA, 0x0063B1, 0x004275, 0x002D4F, 0x002038]),
        ("published", [0xB3F4F5, 0x80D6D9, 0x37A9AD, 0x038387, 0x005659, 0x00393B, 0x002626]),
        ("published", [0x90D690, 0x61BA61, 0x3D9C3D, 0x107C10, 0x0C5C0C, 0x094209, 0x022602]),
        ("published", [0xC5BFB9, 0xA39E9A, 0x878380, 0x5D5A58, 0x3E3C3B, 0x2B2A29, 0x1F1E1D]),
    ];

    private static AccentPalette Palette(uint[] s) => new(
        Color.Hex(s[3]), Color.Hex(s[2]), Color.Hex(s[1]), Color.Hex(s[0]), Color.Hex(s[4]), Color.Hex(s[5]), Color.Hex(s[6]));

    private static readonly AccentPalette Measured = Palette(Windows11[0].Shades);

    [TestMethod]
    public void TheSystemsPaletteIsUsedAsItIs()
    {
        StackLayout box = null!;
        using var ui = Harness.Open(() => box = Stack().Width(10).Height(10).Background(FluentColors.AccentFillColorDefault));
        ui.Platform.Appearance = new SystemAppearance(IsDark: false, AccentColor: Measured.Accent) { AccentPalette = Measured };
        ui.Settle();
        Theme light = ui.Host.Theme;
        Assert.AreEqual(Measured, light.AccentPalette);
        Assert.AreEqual(Measured.Dark1, QuadAt(ui, box).Background, "light accent fills are Dark1");
        Assert.AreEqual(Measured.Dark2, light.Get(FluentColors.AccentTextFillColorPrimary));
        Assert.AreEqual(Measured.Dark3, light.Get(FluentColors.AccentTextFillColorSecondary));
        Assert.AreEqual(Measured.Accent, light.Get(FluentColors.SystemFillColorAttention));

        ui.Platform.Appearance = new SystemAppearance(IsDark: true, AccentColor: Measured.Accent) { AccentPalette = Measured };
        ui.Settle();
        Theme dark = ui.Host.Theme;
        Assert.AreEqual(Measured.Light2, QuadAt(ui, box).Background, "dark accent fills are Light2");
        Assert.AreEqual(Measured.Light3, dark.Get(FluentColors.AccentTextFillColorPrimary));
        Assert.AreEqual(Measured.Light2, dark.Get(FluentColors.SystemFillColorAttention));
        Assert.AreEqual(Measured.Light2.WithAlpha(0.9f), dark.Get(FluentColors.AccentFillColorSecondary));
    }

    [TestMethod]
    public void OneColourIsDerivedAndTheApplicationsAccentWins()
    {
        using var ui = Harness.Open(() => Stack().Width(10).Height(10));
        Color red = Color.Hex(0xE81123);
        ui.Platform.Appearance = new SystemAppearance(IsDark: false, AccentColor: red);
        ui.Settle();
        Assert.AreEqual(AccentPalette.Derive(red), ui.Host.Theme.AccentPalette);

        ui.Platform.Appearance = new SystemAppearance(IsDark: false, AccentColor: Measured.Accent) { AccentPalette = Measured };
        AppTheme.Accent = red;
        ui.Settle();
        Assert.AreEqual(AccentPalette.Derive(red), ui.Host.Theme.AccentPalette, "an accent the application sets wins over the system's palette");

        AppTheme.Accent = null;
        ui.Settle();
        Assert.AreEqual(Measured, ui.Host.Theme.AccentPalette);
        Assert.AreSame(ui.Host.Theme, Theme.Light.WithAccent(Measured), "the palette's theme is kept");
    }

    [TestMethod]
    public void AChangeOfPaletteRepaintsWithoutRebuildingOrLayingOut()
    {
        StackLayout box = null!;
        using var ui = Harness.Open(() => new Probe(box = Stack().Width(10).Height(10).Background(FluentColors.AccentFillColorDefault), Text("abc")));
        ui.Platform.Appearance = new SystemAppearance(IsDark: false, AccentColor: Measured.Accent) { AccentPalette = Measured };
        ui.Settle();
        Work work = Work.Start();
        long layouts = Probe.Layouts;
        int shapes = ui.Text.ShapeCalls;
        int renders = ui.Renderer.RenderCount;

        // Only one shade differs: still a change the platform reports and the window follows.
        AccentPalette changed = Measured with { Dark1 = Color.Hex(0x204060) };
        ui.Platform.Appearance = new SystemAppearance(IsDark: false, AccentColor: Measured.Accent) { AccentPalette = changed };
        int frames = ui.Settle();
        Assert.IsGreaterThan(1, frames, "default theme transition animates palette changes");
        Assert.AreEqual(0, work.Runs, "no computation runs");
        Assert.AreEqual(0, work.NodesCreated, "no node is created");
        Assert.AreEqual(layouts, Probe.Layouts, "nothing is laid out");
        Assert.AreEqual(shapes, ui.Text.ShapeCalls, "no text is shaped");
        Assert.AreEqual(renders + frames, ui.Renderer.RenderCount, "only repaints across transition frames");
        Assert.AreEqual(changed.Dark1, QuadAt(ui, box).Background);
    }

    [TestMethod]
    public void TheDefaultAccentUsesWindows11Shades()
    {
        Assert.AreEqual(AccentPalette.Default, AccentPalette.Derive(Color.Hex(0x0078D4)));
        Assert.AreEqual(Color.Hex(0x0067C0), AccentPalette.Default.Dark1);
        Assert.AreEqual(AccentPalette.Default, Theme.Light.AccentPalette);
        Assert.AreSame(Theme.Light, Theme.Light.WithAccent(Color.Hex(0x0078D4)));
    }

    /// <summary>
    /// Compares the derivation with Windows' own palettes and prints the differences: the largest difference of an
    /// 8-bit channel per shade, and OKLab distance (×100, so 1 is about a just-noticeable difference). The figures are
    /// in FluentTokens.md; the bound only guards against the derivation getting worse.
    /// </summary>
    [TestMethod]
    public void TheDerivationAgainstWindowsOwnPalettes()
    {
        var report = new StringBuilder();
        double worst11 = Compare("Windows 11", Windows11, report);
        double worst10 = Compare("Windows 10", Windows10, report);
        Console.WriteLine(report.ToString());
        Assert.IsLessThan(40.0, worst11, report.ToString());
        Assert.IsLessThan(40.0, worst10, report.ToString());
    }

    private static readonly string[] s_names = ["Light3", "Light2", "Light1", "Dark1", "Dark2", "Dark3"];

    private static double Compare(string title, (string Source, uint[] Shades)[] table, StringBuilder report)
    {
        report.Append(title).AppendLine(": accent, then per shade (Light3 Light2 Light1 Dark1 Dark2 Dark3) max channel difference / OKLab ΔE×100");
        double worst = 0, sum = 0;
        int count = 0;
        foreach ((string source, uint[] s) in table)
        {
            AccentPalette windows = Palette(s);
            AccentPalette derived = AccentPalette.Derive(windows.Accent);
            report.Append("  #").Append(s[3].ToString("X6", CultureInfo.InvariantCulture)).Append(" (").Append(source).Append("):");
            Color[] w = [windows.Light3, windows.Light2, windows.Light1, windows.Dark1, windows.Dark2, windows.Dark3];
            Color[] d = [derived.Light3, derived.Light2, derived.Light1, derived.Dark1, derived.Dark2, derived.Dark3];
            for (int i = 0; i < 6; i++)
            {
                int channel = MaxChannel(w[i], d[i]);
                double e = DeltaE(w[i], d[i]);
                worst = Math.Max(worst, e);
                sum += e;
                count++;
                report.Append(' ').Append(s_names[i]).Append(' ').Append(channel.ToString(CultureInfo.InvariantCulture)).Append('/')
                    .Append(e.ToString("F1", CultureInfo.InvariantCulture));
            }

            report.AppendLine();
        }

        report.Append("  mean ΔE×100 ").Append((sum / count).ToString("F1", CultureInfo.InvariantCulture))
            .Append(", worst ").Append(worst.ToString("F1", CultureInfo.InvariantCulture)).AppendLine();
        return worst;
    }

    private static int MaxChannel(Color a, Color b) => Math.Max(
        Math.Abs((int)MathF.Round(a.R * 255) - (int)MathF.Round(b.R * 255)),
        Math.Max(Math.Abs((int)MathF.Round(a.G * 255) - (int)MathF.Round(b.G * 255)), Math.Abs((int)MathF.Round(a.B * 255) - (int)MathF.Round(b.B * 255))));

    private static double DeltaE(Color a, Color b)
    {
        (double l1, double a1, double b1) = OkLab(a);
        (double l2, double a2, double b2) = OkLab(b);
        return 100 * Math.Sqrt(((l1 - l2) * (l1 - l2)) + ((a1 - a2) * (a1 - a2)) + ((b1 - b2) * (b1 - b2)));
    }

    private static (double L, double A, double B) OkLab(Color c)
    {
        static double Lin(float v) => v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        double r = Lin(c.R), g = Lin(c.G), b = Lin(c.B);
        double l = Math.Cbrt(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b);
        double m = Math.Cbrt(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b);
        double s = Math.Cbrt(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b);
        return (0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s,
            1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s,
            0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s);
    }
}
