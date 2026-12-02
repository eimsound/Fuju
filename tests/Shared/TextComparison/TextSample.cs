using static Fuju.UI;

namespace Fuju.Tests.TextComparison;

/// <summary>
/// One panel of text drawn the same way on every platform, so that the platforms' text can be compared by eye and by
/// pixels: Latin at two sizes, weights and italics, Hebrew in Latin, Arabic, Chinese, Japanese, Thai and two rows of
/// colour emoji (single emoji, a skin tone, a heart with and without the emoji variation selector, joined sequences,
/// flags and keycaps), black on white. The last <see cref="EmojiRows"/> rows are the emoji rows. Each platform test
/// renders it at scales 1 and 2 with its own text system and renderer.
/// </summary>
internal static class TextSample
{
    public static readonly Size Size = new(420, 370);

    /// <summary>The number of rows at the end of the panel that hold colour emoji.</summary>
    public const int EmojiRows = 2;

    public static Node Build() =>
        Column(
            Text("The quick brown fox jumps over the lazy dog 0123456789").FontSize(13).Color(Color.Black),
            Text("Typography: ffi fl Ta Wa AV").FontSize(24).Color(Color.Black),
            Text(Span("Regular "), Span("Bold ").Bold(), Span("Italic ").Italic(), Span("Bold italic").Bold().Italic()).FontSize(16).Color(Color.Black),
            Text("one שלום two").FontSize(16).Color(Color.Black),
            Text("مرحبا بالعالم").FontSize(18).Color(Color.Black),
            Text("文本布局引擎 日本語のテキスト").FontSize(18).Color(Color.Black),
            Text("สวัสดีชาวโลก").FontSize(18).Color(Color.Black),
            Text("Emoji \U0001F600 \U0001F44D\U0001F3FD \u2764\uFE0F \u2764\uFE0E \U0001F469\u200D\U0001F469\u200D\U0001F467\u200D\U0001F466").FontSize(18).Color(Color.Black),
            Text("\U0001F9D1\U0001F3FF\u200D\U0001F680 \U0001F3F3\uFE0F\u200D\U0001F308 \U0001F1EF\U0001F1F5\U0001F1FA\U0001F1E6 1\uFE0F\u20E3 #\uFE0F\u20E3 \U0001F600").FontSize(24).Color(Color.Black)
        ).Padding(12).Gap(6).Background(Color.White);

    /// <summary>
    /// The number of clearly coloured pixels (one channel at least 0x60 above another) in a horizontal band, for a check
    /// that emoji are drawn in colour: black text on white has none.
    /// </summary>
    public static int ColoredPixels(int width, int y0, int y1, ReadOnlySpan<byte> rgba)
    {
        int count = 0;
        for (int y = y0; y < y1; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int i = ((y * width) + x) * 4;
                int max = Math.Max(rgba[i], Math.Max(rgba[i + 1], rgba[i + 2]));
                int min = Math.Min(rgba[i], Math.Min(rgba[i + 1], rgba[i + 2]));
                if (max - min >= 0x60)
                    count++;
            }
        }

        return count;
    }

    /// <summary>The number of dark pixels in each horizontal band of a line height, for a check that every line has ink.</summary>
    public static int DarkPixels(int width, int y0, int y1, ReadOnlySpan<byte> rgba)
    {
        int count = 0;
        for (int y = y0; y < y1; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int i = ((y * width) + x) * 4;
                if (rgba[i] < 0x80 && rgba[i + 1] < 0x80 && rgba[i + 2] < 0x80)
                    count++;
            }
        }

        return count;
    }
}
