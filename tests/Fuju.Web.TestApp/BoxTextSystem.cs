using Fuju.Typography;
using static Fuju.UI;

namespace Fuju.Web.TestApp;

/// <summary>
/// A text system with fixed metrics, standing in until the web's text system exists: every character is one
/// glyph advancing by half the font size, ascent 0.8 and descent 0.2 of the size, and every glyph but a space
/// rasterises to a fully covered box (the same rules as the core's FakeTextSystem).
/// </summary>
internal sealed class BoxTextSystem : ITextSystem
{
    public FontId ResolveFont(in FontDescriptor descriptor) => new(descriptor.Weight >= 600 ? 2 : 1);

    public FontMetrics GetFontMetrics(FontId font, float size) =>
        new(size * 0.8f, size * 0.2f, 0, size * 0.1f, size / 14, size * 0.3f, size / 14);

    public void ShapeRun(ReadOnlySpan<char> text, in ShapingRun run, GlyphBuffer output)
    {
        output.Reserve(run.Length);
        float advance = run.Size * 0.5f;
        for (int k = 0; k < run.Length; k++)
        {
            int i = run.IsRightToLeft ? run.Start + run.Length - 1 - k : run.Start + k;
            output.Add(new ShapedGlyph { Font = run.Font, Glyph = text[i], X = k * advance, Y = 0, Cluster = i });
        }

        output.EndRun(run.Length * advance);
    }

    public GlyphBitmap RasterizeGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX)
    {
        if (glyph == ' ')
            return new GlyphBitmap(0, 0, 0, 0, []);
        int width = Math.Max(1, (int)MathF.Ceiling(size * 0.5f * scale) - 1);
        int height = (int)MathF.Ceiling(size * 0.8f * scale);
        var coverage = new byte[width * height];
        coverage.AsSpan().Fill(255);
        return new GlyphBitmap(width, height, 0, -height, coverage);
    }
}

/// <summary>The shared test counter's component (tests/Shared/Counter/Counter.cs).</summary>
internal sealed partial class Counter : Component
{
    [State] public partial int Count { get; set; }

    protected override Node Build() =>
        Column(
            Text(() => "Clicked " + Count.ToString() + " times").FontSize(24),
            Row(
                Button("-", () => Count--),
                Button("+", () => Count++)
            ).Gap(8),
            Show(() => Count >= 10, () => Text("That is plenty").Color(Color.Hex(0xD08030)))
        ).Padding(16).Gap(12);
}
