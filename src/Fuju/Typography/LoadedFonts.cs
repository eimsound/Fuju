using System.Runtime.CompilerServices;
using Fuju.Theming;

namespace Fuju.Typography;

/// <summary>
/// The fonts the application loaded (<see cref="FontFamily.FromBytes"/>), passed on to each text system before it next
/// resolves a font (<see cref="ITextSystem.AddFont"/>).
/// </summary>
/// <remarks>
/// Only the font factories refer to this class, so an application that loads no font carries none of it: the text code
/// sees it through <see cref="FontFallback.Prepare"/>, a delegate that stays null until the first font is loaded. Fonts
/// are kept for the life of the process, because a text system created later (a second platform in tests, a window on
/// another platform) needs them too. UI thread only, like the rest of the text code.
/// </remarks>
internal static class LoadedFonts
{
    private static byte[][] s_fonts = new byte[2][];
    private static int s_count;
    private static readonly ConditionalWeakTable<ITextSystem, StrongBox<int>> s_given = [];

    /// <summary>The number of fonts loaded.</summary>
    public static int Count => s_count;

    /// <summary>Keeps a font the caller has checked; returns false when the same data was already loaded.</summary>
    public static bool Add(ReadOnlySpan<byte> data)
    {
        for (int i = 0; i < s_count; i++)
        {
            if (data.SequenceEqual(s_fonts[i]))
                return false;
        }

        if (s_count == s_fonts.Length)
            Array.Resize(ref s_fonts, s_count * 2);
        s_fonts[s_count++] = data.ToArray();
        FontFallback.Prepare ??= Prepare;
        FontFallback.Clear();
        return true;
    }

    /// <summary>Gives a text system the fonts it has not been given yet.</summary>
    private static void Prepare(ITextSystem textSystem)
    {
        StrongBox<int> given = s_given.GetValue(textSystem, static _ => new StrongBox<int>());
        while (given.Value < s_count)
        {
            byte[] font = s_fonts[given.Value++];
            textSystem.AddFont(font);
        }
    }
}
