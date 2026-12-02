using Fuju;
using Fuju.Imaging;
using Fuju.Theming;
using static Fuju.UI;

namespace ImagesAndIcons;

public static class Vectors
{
    // snippet: svg
    public static Node Logo() => Image(SvgSource.File("logo.svg")).Width(120);

    // A monochrome SVG drawn in the inherited foreground colour, like text.
    public static Node Glyph() => Image(SvgSource.File("glyph.svg")).Monochrome().Width(16).Height(16);
    // endsnippet: svg

    // snippet: svg-wrong
    // Wrong: a file name does not make an SVG source. This is a raster source, and the decoder refuses the file.
    public static Node NotAnSvg() => Image("logo.svg");
    // endsnippet: svg-wrong

    // snippet: vector-path
    // Path data as in SVG, designed in the default 16 by 16 box.
    public static readonly VectorPath Check = VectorPath.Parse("M3 8.5l3 3 7-7");

    // Built in code, in a 24 by 24 box, mirrored in right-to-left layouts because it points along the text.
    public static readonly VectorPath Next = new PathBuilder()
        .MoveTo(9, 5).LineTo(16, 12).LineTo(9, 19).LineTo(7.5f, 17.5f).LineTo(13, 12).LineTo(7.5f, 6.5f).Close()
        .ToPath()
        .WithViewBox(new Rect(0, 0, 24, 24))
        .WithMirroredWhenRightToLeft();

    public static Node Row2() => Row(Icon(Check), Icon(Next).Width(24).Height(24)).Gap(8);
    // endsnippet: vector-path

    // snippet: fluent
    public static Node Toolbar() =>
        Row(
            Icon(FluentIcons.Add20Regular).Width(20).Height(20),
            Icon(FluentIcons.Delete20Regular).Width(20).Height(20).Color(FluentColors.TextFillColorSecondary)
        ).Gap(8);
    // endsnippet: fluent

    // snippet: catalogue
    // An icon named in data, as a setting stores it; a question mark if the name is not in the set.
    public static Node SavedIcon(string name) =>
        Icon(FluentIconCatalog.TryGet(name, out VectorPath? icon) ? icon : FluentIcons.Question20Regular)
            .Width(20).Height(20);

    // The names of every icon of a size and style, for a picker.
    public static List<string> Regular20()
    {
        var names = new List<string>();
        for (int i = 0; i < FluentIconCatalog.Count; i++)
        {
            string name = FluentIconCatalog.NameAt(i);
            if (name.EndsWith("20Regular", StringComparison.Ordinal))
                names.Add(name);
        }

        return names;
    }
    // endsnippet: catalogue

    // snippet: foreground
    // The icon takes the colour of the text around it, and changes with it.
    public static Node Warning() =>
        Row(Icon(FluentIcons.Warning16Filled), Text("Disk almost full"))
            .Gap(4)
            .Foreground(FluentColors.SystemFillColorCaution);
    // endsnippet: foreground
}
