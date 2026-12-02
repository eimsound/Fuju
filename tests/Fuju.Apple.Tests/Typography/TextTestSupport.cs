using System.Runtime.InteropServices;
using System.Text;
using Fuju.Apple.Interop;
using Fuju.Apple.Typography;
using Fuju.Apple.Typography.Interop;
using Fuju.Typography;

namespace Fuju.Apple.Tests.Typography;

/// <summary>An 8-bit coverage image, row 0 at the top.</summary>
internal sealed class CoverageImage(int width, int height)
{
    public int Width { get; } = width;

    public int Height { get; } = height;

    public byte[] Pixels { get; } = new byte[width * height];

    /// <summary>For composited images: how many glyph masks have non-zero coverage at each pixel.</summary>
    public byte[] Layers { get; } = new byte[width * height];

    /// <summary>
    /// For composited images: pixels within one pixel of a mask whose vertical position had to be rounded,
    /// because the glyph's device-pixel <see cref="ShapedGlyph.Y"/> is fractional and the contract has no
    /// vertical subpixel offset.
    /// </summary>
    public bool[] Rounded { get; } = new bool[width * height];

    public long Ink
    {
        get
        {
            long sum = 0;
            foreach (byte b in Pixels)
            {
                sum += b;
            }

            return sum;
        }
    }

    /// <summary>Composites a glyph mask with source-over at a top-left position.</summary>
    public void Composite(in GlyphBitmap bitmap, int left, int top, bool rounded = false)
    {
        if (rounded)
        {
            for (int y = top - 1; y <= top + bitmap.Height; y++)
            {
                for (int x = left - 1; x <= left + bitmap.Width; x++)
                {
                    if ((uint)y < (uint)Height && (uint)x < (uint)Width)
                    {
                        Rounded[(y * Width) + x] = true;
                    }
                }
            }
        }

        for (int y = 0; y < bitmap.Height; y++)
        {
            int dy = top + y;
            if ((uint)dy >= (uint)Height)
            {
                continue;
            }

            for (int x = 0; x < bitmap.Width; x++)
            {
                int dx = left + x;
                if ((uint)dx >= (uint)Width)
                {
                    continue;
                }

                int src = bitmap.Coverage[(y * bitmap.Width) + x];
                if (src == 0)
                {
                    continue;
                }

                ref byte dst = ref Pixels[(dy * Width) + dx];
                dst = (byte)(src + ((dst * (255 - src)) + 127) / 255);
                Layers[(dy * Width) + dx]++;
            }
        }
    }

    /// <summary>Writes a binary PGM, inverted so that ink is dark on a white background.</summary>
    public void WritePgm(string path)
    {
        using var stream = File.Create(path);
        stream.Write(Encoding.ASCII.GetBytes($"P5\n{Width} {Height}\n255\n"));
        var inverted = new byte[Pixels.Length];
        for (int i = 0; i < Pixels.Length; i++)
        {
            inverted[i] = (byte)(255 - Pixels[i]);
        }

        stream.Write(inverted);
    }
}

internal static unsafe class TextTestSupport
{
    /// <summary>The directory for rendered samples: <c>artifacts/text-samples</c> in the repository.</summary>
    public static string SamplesDirectory { get; } = FindSamplesDirectory();

    /// <summary>
    /// Rasterises every glyph of a shaped line and composites them following the documented placement
    /// convention: mask left at <c>floor(X) + Left</c> with <c>subpixelX = X - floor(X)</c>, mask top at the
    /// rounded baseline plus <c>Top</c>.
    /// </summary>
    public static CoverageImage ComposeLine(CoreTextSystem text, ShapedLine line, float size, float scale, double originX, int baselineY, int width, int height)
    {
        var image = new CoverageImage(width, height);
        foreach (ShapedGlyph glyph in line.Glyphs)
        {
            double x = originX + (glyph.X * (double)scale);
            double ix = Math.Floor(x);
            GlyphBitmap bitmap = text.RasterizeGlyph(glyph.Font, glyph.Glyph, size, scale, (float)(x - ix));
            double y = glyph.Y * (double)scale;
            double iy = Math.Round(y);
            int baseline = baselineY + (int)iy;
            image.Composite(bitmap, (int)ix + bitmap.Left, baseline + bitmap.Top, Math.Abs(y - iy) > 1e-3);
        }

        return image;
    }

    /// <summary>Draws a line with <c>CTLineDraw</c> into a context configured exactly like the rasteriser's.</summary>
    public static CoverageImage DrawReference(CoreTextSystem text, string str, FontId font, float size, float scale, double originX, int baselineY, int width, int height)
    {
        var image = new CoverageImage(width, height);
        void* ctFont = text.GetCoreTextFont(font, size);
        void* key = DataSymbols.kCTFontAttributeName;
        void* attributes = CF.CFDictionaryCreate(null, &key, &ctFont, 1, DataSymbols.kCFTypeDictionaryKeyCallBacks, DataSymbols.kCFTypeDictionaryValueCallBacks);
        void* cfString = CF.CreateString(str);
        void* attributed = CF.CFAttributedStringCreate(null, cfString, attributes);
        void* line = CoreText.CTLineCreateWithAttributedString(attributed);
        fixed (byte* pixels = image.Pixels)
        {
            void* context = CoreGraphics.CGBitmapContextCreate(pixels, (nuint)width, (nuint)height, 8, (nuint)width, null, CoreGraphics.kCGImageAlphaOnly);
            GlyphRendering.Configure(context);
            CoreGraphics.CGContextScaleCTM(context, scale, scale);
            CoreGraphics.CGContextSetTextPosition(context, originX / scale, (height - baselineY) / (double)scale);
            CoreText.CTLineDraw(line, context);
            CoreGraphics.CGContextRelease(context);
        }

        CF.Release(line);
        CF.Release(attributed);
        CF.Release(cfString);
        CF.Release(attributes);
        return image;
    }

    public static void AppendMeasurement(string line)
    {
        Console.WriteLine(line);
    }

    private static string FindSamplesDirectory()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir != null && !File.Exists(Path.Combine(dir, "Fuju.slnx")))
        {
            dir = Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar));
        }

        string root = dir == null ? Path.Combine(Path.GetTempPath(), "fuju") : Path.Combine(dir, "artifacts");
        string samples = Path.Combine(root, "text-samples");
        Directory.CreateDirectory(samples);
        return samples;
    }
}

/// <summary>Process-wide memory figures, for leak checks.</summary>
internal static unsafe partial class ProcessMemory
{
    public const int RUSAGE_INFO_V0 = 0;

    /// <summary>The physical footprint (what Activity Monitor reports as Memory), in bytes.</summary>
    public static ulong PhysicalFootprint()
    {
        RusageInfoV0 info;
        if (proc_pid_rusage(Environment.ProcessId, RUSAGE_INFO_V0, &info) != 0)
        {
            throw new InvalidOperationException("proc_pid_rusage failed.");
        }

        return info.PhysFootprint;
    }

    /// <summary>Bytes and blocks currently allocated from all malloc zones (Core Foundation objects live there).</summary>
    public static (ulong Bytes, uint Blocks) MallocInUse()
    {
        MallocStatistics stats;
        malloc_zone_statistics(null, &stats);
        return (stats.SizeInUse, stats.BlocksInUse);
    }

    [LibraryImport(Libraries.System)]
    private static partial int proc_pid_rusage(int pid, int flavor, RusageInfoV0* buffer);

    [LibraryImport(Libraries.System)]
    private static partial void malloc_zone_statistics(void* zone, MallocStatistics* stats);

    /// <summary><c>struct rusage_info_v0</c> from <c>sys/resource.h</c>.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct RusageInfoV0
    {
        public fixed byte Uuid[16];
        public ulong UserTime;
        public ulong SystemTime;
        public ulong PkgIdleWakeups;
        public ulong InterruptWakeups;
        public ulong Pageins;
        public ulong WiredSize;
        public ulong ResidentSize;
        public ulong PhysFootprint;
        public ulong ProcStartAbsTime;
        public ulong ProcExitAbsTime;
    }

    /// <summary><c>malloc_statistics_t</c> from <c>malloc/malloc.h</c>.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct MallocStatistics
    {
        public uint BlocksInUse;
        public nuint SizeInUseRaw;
        public nuint MaxSizeInUse;
        public nuint SizeAllocated;

        public readonly ulong SizeInUse => SizeInUseRaw;
    }
}
