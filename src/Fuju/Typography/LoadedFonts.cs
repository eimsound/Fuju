using System.Runtime.CompilerServices;
using Fuju.Theming;

namespace Fuju.Typography;

/// <summary>
/// The fonts the application loaded (<see cref="FontFamily.FromBytes"/>), passed on to each text system before it next
/// resolves a font (<see cref="ITextSystem.AddFont"/>).
/// </summary>
/// <remarks>
/// Only the font factories and SVG rasterisation read this class, so an application that loads neither carries none of
/// it: text sees fonts through <see cref="FontFallback.Prepare"/>, a delegate that stays null until the first font is
/// loaded. Fonts are kept for the life of the process, because a text system created later (a second platform in tests,
/// a window on another platform) needs them too. UI thread writes; SVG rasterisation reads snapshots off-thread.
/// </remarks>
internal static class LoadedFonts
{
    private static readonly Lock s_lock = new();
    private static byte[][] s_fonts = new byte[2][];
    private static int s_count;
    private static readonly ConditionalWeakTable<ITextSystem, StrongBox<int>> s_given = [];

    /// <summary>The number of fonts loaded.</summary>
    public static int Count
    {
        get
        {
            lock (s_lock)
                return s_count;
        }
    }

    /// <summary>Keeps a font the caller has checked; returns false when the same data was already loaded.</summary>
    public static bool Add(ReadOnlySpan<byte> data)
    {
        lock (s_lock)
        {
            for (int i = 0; i < s_count; i++)
            {
                if (data.SequenceEqual(s_fonts[i]))
                    return false;
            }

            if (s_count == s_fonts.Length)
                Array.Resize(ref s_fonts, s_count * 2);
            s_fonts[s_count++] = data.ToArray();
        }

        FontFallback.Prepare ??= Prepare;
        FontFallback.Clear();
        return true;
    }

    /// <summary>Returns a copy of currently loaded fonts and their count without referencing text fallback setup.</summary>
    internal static (byte[][] Fonts, int Count) Snapshot()
    {
        lock (s_lock)
            return (s_count == 0 ? [] : s_fonts.AsSpan(0, s_count).ToArray(), s_count);
    }

    /// <summary>Gives a text system the fonts it has not been given yet.</summary>
    private static void Prepare(ITextSystem textSystem)
    {
        StrongBox<int> given = s_given.GetValue(textSystem, static _ => new StrongBox<int>());
        (byte[][] fonts, int count) = Snapshot();
        while (given.Value < count)
        {
            byte[] font = fonts[given.Value++];
            textSystem.AddFont(font);
        }
    }
}
