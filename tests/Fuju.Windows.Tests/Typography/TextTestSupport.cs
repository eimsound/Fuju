using System.Runtime.InteropServices;
using System.Text;
using Fuju.Typography;
using Fuju.Windows.Interop;
using Fuju.Windows.Typography;
using Fuju.Windows.Typography.Interop;

namespace Fuju.Windows.Tests.Typography;

/// <summary>An 8-bit coverage image, row 0 at the top.</summary>
internal sealed class CoverageImage(int width, int height)
{
    public int Width { get; } = width;

    public int Height { get; } = height;

    public byte[] Pixels { get; } = new byte[width * height];

    /// <summary>For composited images: how many masks have non-zero coverage at each pixel.</summary>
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

    /// <summary>Composites a mask with source-over at a top-left position.</summary>
    public void Composite(ReadOnlySpan<byte> coverage, int maskWidth, int maskHeight, int left, int top, bool rounded = false)
    {
        if (rounded)
        {
            for (int y = top - 1; y <= top + maskHeight; y++)
            {
                for (int x = left - 1; x <= left + maskWidth; x++)
                {
                    if ((uint)y < (uint)Height && (uint)x < (uint)Width)
                    {
                        Rounded[(y * Width) + x] = true;
                    }
                }
            }
        }

        for (int y = 0; y < maskHeight; y++)
        {
            int dy = top + y;
            if ((uint)dy >= (uint)Height)
            {
                continue;
            }

            for (int x = 0; x < maskWidth; x++)
            {
                int dx = left + x;
                if ((uint)dx >= (uint)Width)
                {
                    continue;
                }

                int src = coverage[(y * maskWidth) + x];
                if (src == 0)
                {
                    continue;
                }

                ref byte dst = ref Pixels[(dy * Width) + dx];
                dst = (byte)(src + (((dst * (255 - src)) + 127) / 255));
                Layers[(dy * Width) + dx]++;
            }
        }
    }

    public void Composite(in GlyphBitmap bitmap, int left, int top, bool rounded = false) =>
        Composite(bitmap.Coverage, bitmap.Width, bitmap.Height, left, top, rounded);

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
    /// <summary>The repository root on the machine running the tests (the directory holding <c>Fuju.Windows.slnx</c>).</summary>
    public static string? RepositoryRoot { get; } = FindRepositoryRoot();

    /// <summary>The directory for rendered samples: <c>artifacts/text-samples</c> in the repository.</summary>
    public static string SamplesDirectory { get; } = CreateSamplesDirectory();

    /// <summary>
    /// Rasterises every glyph of a shaped line and composites them following the documented placement
    /// convention: mask left at <c>floor(X) + Left</c> with <c>subpixelX = X - floor(X)</c>, mask top at the
    /// rounded baseline plus <c>Top</c>.
    /// </summary>
    public static CoverageImage ComposeLine(DirectWriteTextSystem text, ShapedLine line, float size, float scale, double originX, int baselineY, int width, int height)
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

    /// <summary>
    /// DirectWrite's own rendering of a whole line: the same text layout, each glyph run rasterised in one piece by
    /// <c>IDWriteGlyphRunAnalysis</c> at its exact position (glyphs at DirectWrite's own pen positions, right-to-left
    /// runs and offsets resolved by DirectWrite), with the same rendering decisions and correction as the text
    /// system, and the runs composited with source-over.
    /// </summary>
    public static CoverageImage DrawReference(DirectWriteTextSystem text, string str, FontId font, float size, float scale, double originX, int baselineY, int width, int height)
    {
        var recorder = new RunRecorder();
        GCHandle handle = GCHandle.Alloc(recorder);
        try
        {
            text.DrawLayout(str, font, size, recorder, GCHandle.ToIntPtr(handle));
        }
        finally
        {
            handle.Free();
        }

        double lineLeft = double.MaxValue;
        foreach (RecordedRun run in recorder.Runs)
        {
            lineLeft = Math.Min(lineLeft, run.Left);
        }

        var image = new CoverageImage(width, height);
        float baseline0 = recorder.Runs.Count == 0 ? 0 : recorder.Runs[0].OriginY;
        ReadOnlySpan<byte> correct = text.Rendering.Correct;
        foreach (RecordedRun r in recorder.Runs)
        {
            int n = r.Glyphs.Length;
            float[] advances = new float[n];
            DWRITE_GLYPH_OFFSET[] offsets = new DWRITE_GLYPH_OFFSET[n];
            for (int i = 0; i < n; i++)
            {
                advances[i] = r.Advances[i] * scale;
                offsets[i] = new DWRITE_GLYPH_OFFSET { AdvanceOffset = r.Offsets[i].AdvanceOffset * scale, AscenderOffset = r.Offsets[i].AscenderOffset * scale };
            }

            var face5 = (IDWriteFontFace5*)Com.Query(r.Face, Iids.IDWriteFontFace5);
            try
            {
                fixed (ushort* glyphs = r.Glyphs)
                fixed (float* adv = advances)
                fixed (DWRITE_GLYPH_OFFSET* off = offsets)
                {
                    var run = new DWRITE_GLYPH_RUN
                    {
                        FontFace = (IDWriteFontFace*)r.Face,
                        FontEmSize = r.EmSize * scale,
                        GlyphCount = (uint)n,
                        GlyphIndices = glyphs,
                        GlyphAdvances = adv,
                        GlyphOffsets = off,
                        BidiLevel = r.BidiLevel,
                    };
                    float x = (float)(originX + ((r.OriginX - lineLeft) * scale));
                    float y = (float)(baselineY + ((r.OriginY - baseline0) * scale));
                    if (text.Rasterizer.RasterizeRun(&run, face5, x, y, out RECT bounds))
                    {
                        int w = bounds.Right - bounds.Left;
                        int h = bounds.Bottom - bounds.Top;
                        byte[] coverage = new byte[w * h];
                        var raw = new ReadOnlySpan<byte>(text.Rasterizer.Buffer, w * h);
                        for (int i = 0; i < coverage.Length; i++)
                        {
                            coverage[i] = correct[raw[i]];
                        }

                        image.Composite(coverage, w, h, bounds.Left, bounds.Top);
                    }
                }
            }
            finally
            {
                Com.Release(face5);
                Com.Release(r.Face);
            }
        }

        return image;
    }

    /// <summary>The design advance of a glyph at a size, in logical pixels.</summary>
    public static double Advance(DirectWriteTextSystem text, ShapedGlyph glyph, float size)
    {
        IDWriteFontFace5* face = text.GetFontFace(glyph.Font);
        DWRITE_FONT_METRICS font;
        face->GetMetrics(&font);
        DWRITE_GLYPH_METRICS metrics;
        ushort id = glyph.Glyph;
        Com.Check(face->GetDesignGlyphMetrics(&id, 1, &metrics, 0), "GetDesignGlyphMetrics");
        return metrics.AdvanceWidth * (double)size * text.GetEmScale(glyph.Font) / font.DesignUnitsPerEm;
    }

    /// <summary>A face's design metrics.</summary>
    public static DWRITE_FONT_METRICS Metrics(DirectWriteTextSystem text, FontId font)
    {
        DWRITE_FONT_METRICS metrics;
        text.GetFontFace(font)->GetMetrics(&metrics);
        return metrics;
    }

    /// <summary>A glyph's design metrics.</summary>
    public static DWRITE_GLYPH_METRICS GlyphMetrics(DirectWriteTextSystem text, FontId font, ushort glyph)
    {
        DWRITE_GLYPH_METRICS metrics;
        Com.Check(text.GetFontFace(font)->GetDesignGlyphMetrics(&glyph, 1, &metrics, 0), "GetDesignGlyphMetrics");
        return metrics;
    }

    public static void AppendMeasurement(string line)
    {
        Console.WriteLine(line);
    }

    public static int[] Clusters(ShapedLine line)
    {
        var clusters = new int[line.Glyphs.Length];
        for (int i = 0; i < clusters.Length; i++)
        {
            clusters[i] = line.Glyphs[i].Cluster;
        }

        return clusters;
    }

    private static string? FindRepositoryRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir != null && !File.Exists(Path.Combine(dir, "Fuju.Windows.slnx")))
        {
            dir = Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar));
        }

        return dir;
    }

    private static string CreateSamplesDirectory()
    {
        string root = RepositoryRoot == null ? Path.Combine(Path.GetTempPath(), "fuju") : Path.Combine(RepositoryRoot, "artifacts");
        string samples = Path.Combine(root, "text-samples");
        Directory.CreateDirectory(samples);
        return samples;
    }

    /// <summary>A glyph run as DirectWrite reported it, copied out of the callback, with a reference on its face.</summary>
    internal sealed class RecordedRun
    {
        public required void* Face;
        public required float EmSize;
        public required float OriginX;
        public required float OriginY;
        public required uint BidiLevel;
        public required ushort[] Glyphs;
        public required float[] Advances;
        public required DWRITE_GLYPH_OFFSET[] Offsets;
        public required double Left;
    }

    private sealed class RunRecorder : GlyphRunSink
    {
        public List<RecordedRun> Runs { get; } = [];

        public override void OnGlyphRun(float baselineOriginX, float baselineOriginY, DWRITE_GLYPH_RUN* run, DWRITE_GLYPH_RUN_DESCRIPTION* description)
        {
            int n = (int)run->GlyphCount;
            var glyphs = new ushort[n];
            var advances = new float[n];
            var offsets = new DWRITE_GLYPH_OFFSET[n];
            double total = 0;
            for (int i = 0; i < n; i++)
            {
                glyphs[i] = run->GlyphIndices[i];
                advances[i] = run->GlyphAdvances[i];
                offsets[i] = run->GlyphOffsets == null ? default : run->GlyphOffsets[i];
                total += advances[i];
            }

            Com.AddRef(run->FontFace);
            Runs.Add(new RecordedRun
            {
                Face = run->FontFace,
                EmSize = run->FontEmSize,
                OriginX = baselineOriginX,
                OriginY = baselineOriginY,
                BidiLevel = run->BidiLevel,
                Glyphs = glyphs,
                Advances = advances,
                Offsets = offsets,
                Left = (run->BidiLevel & 1) != 0 ? baselineOriginX - total : baselineOriginX,
            });
        }
    }
}

/// <summary>Process-wide memory figures, for leak checks.</summary>
internal static unsafe partial class ProcessMemory
{
    /// <summary>The process's private committed bytes (Task Manager's "Commit size").</summary>
    public static ulong PrivateBytes()
    {
        ProcessMemoryCountersEx counters = default;
        counters.Size = (uint)sizeof(ProcessMemoryCountersEx);
        if (K32GetProcessMemoryInfo(GetCurrentProcess(), &counters, counters.Size) == 0)
        {
            throw new InvalidOperationException("K32GetProcessMemoryInfo failed.");
        }

        return counters.PrivateUsage;
    }

    /// <summary>The number of kernel handles the process holds.</summary>
    public static uint HandleCount()
    {
        uint count;
        if (GetProcessHandleCount(GetCurrentProcess(), &count) == 0)
        {
            throw new InvalidOperationException("GetProcessHandleCount failed.");
        }

        return count;
    }

    [LibraryImport(Libraries.Kernel32)]
    private static partial nint GetCurrentProcess();

    [LibraryImport(Libraries.Kernel32)]
    private static partial int K32GetProcessMemoryInfo(nint process, ProcessMemoryCountersEx* counters, uint size);

    [LibraryImport(Libraries.Kernel32)]
    private static partial int GetProcessHandleCount(nint process, uint* count);

    /// <summary><c>PROCESS_MEMORY_COUNTERS_EX</c> from <c>psapi.h</c>.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct ProcessMemoryCountersEx
    {
        public uint Size;
        public uint PageFaultCount;
        public nuint PeakWorkingSetSize;
        public nuint WorkingSetSize;
        public nuint QuotaPeakPagedPoolUsage;
        public nuint QuotaPagedPoolUsage;
        public nuint QuotaPeakNonPagedPoolUsage;
        public nuint QuotaNonPagedPoolUsage;
        public nuint PagefileUsage;
        public nuint PeakPagefileUsage;
        public nuint PrivateUsage;
    }
}
