using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;
using Fuju.HarfRust;
using Fuju.HarfRust.Interop;
using Fuju.Tests.TestFonts;
using HarfRustApi = Fuju.HarfRust.Interop.HarfRust;

namespace Fuju.Linux.Tests.Typography;

/// <summary>
/// <see cref="MetricVariations"/> normalization through <c>fvar</c>/<c>avar</c>, <c>MVAR</c> item variation store
/// delta interpolation, and truncated/malformed table fallbacks.
/// </summary>
[TestClass]
public sealed unsafe class MetricVariationsTests
{
    private static readonly uint TagWght = HarfRustApi.Tag('w', 'g', 'h', 't');

    [TestMethod]
    public void NormalisesFvarAppliesAvarSegmentMapAndInterpolatesMvarDeltas()
    {
        // Axis wght: min=100, default=400, max=900.
        // Asymmetric segments: [100..400] -> [-1..0], [400..900] -> [0..1].
        byte[] fvar = BuildFvar(TagWght, 100f, 400f, 900f);

        // avar maps normalized 0.5 -> 0.25 (so wght=650 => linear 0.5 => avar 0.25).
        byte[] avar = BuildAvar([(-1f, -1f), (0f, 0f), (0.5f, 0.25f), (1f, 1f)]);

        // Region 0: [-1, -1, 0]; Region 1: [0, 1, 1].
        // hasc: R0=-40, R1=+80
        // hdsc: R0=+20, R1=-100 (MetricVariations negates hdsc for typo descent!)
        // hcla/hcld/hlgp/undo/unds/stro/strs
        byte[] mvar = BuildMvar(
            regions: [(-1f, -1f, 0f), (0f, 1f, 1f)],
            records:
            [
                ("hasc", (-40, 80)),
                ("hdsc", (20, -100)),
                ("hlgp", (-8, 12)),
                ("hcla", (10, 60)),
                ("hcld", (4, 30)),
                ("undo", (-10, 20)),
                ("unds", (2, 16)),
                ("stro", (30, -20)),
                ("strs", (0, 8)),
            ]);

        byte[] fontBytes = WithTables(TestFontBuilder.Face("MetricVar"), ("fvar", fvar), ("avar", avar), ("MVAR", mvar));
        using PinnedFace pinned = PinAndOpen(fontBytes, "MetricVar");
        Assert.IsNotNull(pinned.Face);
        MetricVariations? mv = MetricVariations.Read(pinned.Face.Face);
        Assert.IsNotNull(mv);

        // Default instance => zero deltas.
        MetricDeltas atDefault = mv.At([(TagWght, 400f)], windowsMetrics: false);
        Assert.AreEqual(0f, atDefault.Ascent, 1e-4f);
        Assert.AreEqual(0f, atDefault.Descent, 1e-4f);

        // wght=250 => (250-400)/(400-100) = -0.5 => Region 0 scalar 0.5, Region 1 scalar 0.
        MetricDeltas light = mv.At([(TagWght, 250f)], windowsMetrics: false);
        Assert.AreEqual(-20f, light.Ascent, 1e-4f);
        Assert.AreEqual(-10f, light.Descent, 1e-4f); // -(+20 * 0.5)
        Assert.AreEqual(-4f, light.LineGap, 1e-4f);
        Assert.AreEqual(5.5f, light.UnderlineOffset, 1e-4f);  // -(-5) + 1/2
        Assert.AreEqual(1f, light.UnderlineThickness, 1e-4f);

        // wght=650 => linear 0.5 => avar remapped to 0.25 => Region 1 scalar 0.25.
        MetricDeltas medium = mv.At([(TagWght, 650f)], windowsMetrics: false);
        Assert.AreEqual(20f, medium.Ascent, 1e-4f);   // 80 * 0.25
        Assert.AreEqual(25f, medium.Descent, 1e-4f);  // -(-100 * 0.25)
        Assert.AreEqual(3f, medium.LineGap, 1e-4f);
        Assert.AreEqual(-6f, medium.StrikethroughOffset, 1e-4f); // -5 - 2/2
        Assert.AreEqual(2f, medium.StrikethroughThickness, 1e-4f);

        // Clamped above max (wght=1200 => 1.0) + windowsMetrics: true uses hcla/hcld and zero LineGap.
        MetricDeltas heavyWin = mv.At([(TagWght, 1200f)], windowsMetrics: true);
        Assert.AreEqual(60f, heavyWin.Ascent, 1e-4f);
        Assert.AreEqual(30f, heavyWin.Descent, 1e-4f);
        Assert.AreEqual(0f, heavyWin.LineGap, 1e-4f);
    }

    [TestMethod]
    public void TruncatedAndMalformedVariationTablesDoNotCrash()
    {
        // Font without MVAR returns null.
        byte[] plainBytes = TestFontBuilder.Face("NoVar");
        using PinnedFace plain = PinAndOpen(plainBytes, "NoVar");
        Assert.IsNotNull(plain.Face);
        Assert.IsNull(MetricVariations.Read(plain.Face.Face));

        // Short MVAR returns null cleanly.
        byte[] shortMvar = WithTables(TestFontBuilder.Face("ShortMvar"), ("fvar", BuildFvar(TagWght, 100f, 400f, 900f)), ("MVAR", [0, 1, 2, 3]));
        using PinnedFace shortFace = PinAndOpen(shortMvar, "ShortMvar");
        Assert.IsNotNull(shortFace.Face);
        Assert.IsNull(MetricVariations.Read(shortFace.Face.Face));

        // Degenerate fvar min==max normalises to 0 without dividing by zero.
        byte[] degenFvar = BuildFvar(TagWght, 400f, 400f, 400f);
        byte[] validMvar = BuildMvar([(0f, 1f, 1f)], [("hasc", [100])]);
        byte[] degenBytes = WithTables(TestFontBuilder.Face("DegenVar"), ("fvar", degenFvar), ("MVAR", validMvar));
        using PinnedFace degenFace = PinAndOpen(degenBytes, "DegenVar");
        Assert.IsNotNull(degenFace.Face);
        MetricVariations? degenMv = MetricVariations.Read(degenFace.Face.Face);
        Assert.IsNotNull(degenMv);
        MetricDeltas d = degenMv.At([(TagWght, 700f)], windowsMetrics: false);
        Assert.AreEqual(0f, d.Ascent, 1e-4f);

        // Repeated avar fromCoord (0.25 -> 0.5 then 0.75) stays monotonic without dividing by zero.
        byte[] flatAvar = BuildAvar([(-1f, -1f), (0.25f, 0.5f), (0.25f, 0.75f), (1f, 1f)]);
        byte[] flatBytes = WithTables(TestFontBuilder.Face("FlatAvar"), ("fvar", BuildFvar(TagWght, 100f, 400f, 900f)), ("avar", flatAvar), ("MVAR", validMvar));
        using PinnedFace flatFace = PinAndOpen(flatBytes, "FlatAvar");
        Assert.IsNotNull(flatFace.Face);
        MetricVariations? flatMv = MetricVariations.Read(flatFace.Face.Face);
        Assert.IsNotNull(flatMv);
        MetricDeltas fd = flatMv.At([(TagWght, 525f)], windowsMetrics: false); // linear (525-400)/500 = 0.25 (exact in F2Dot14)
        Assert.IsTrue(float.IsFinite(fd.Ascent));
        Assert.AreEqual(50f, fd.Ascent, 1e-4f);

        // Truncated ItemVariationStore in MVAR falls back to zero deltas without throwing.
        byte[] truncMvar = new byte[16];
        BinaryPrimitives.WriteUInt16BigEndian(truncMvar.AsSpan(0), 1);
        BinaryPrimitives.WriteUInt16BigEndian(truncMvar.AsSpan(6), 8); // recordSize
        BinaryPrimitives.WriteUInt16BigEndian(truncMvar.AsSpan(8), 1); // count=1
        BinaryPrimitives.WriteUInt16BigEndian(truncMvar.AsSpan(10), 999); // out-of-bounds store offset
        byte[] truncBytes = WithTables(TestFontBuilder.Face("TruncMvar"), ("fvar", BuildFvar(TagWght, 100f, 400f, 900f)), ("MVAR", truncMvar));
        using PinnedFace truncFace = PinAndOpen(truncBytes, "TruncMvar");
        Assert.IsNotNull(truncFace.Face);
        MetricVariations? truncMv = MetricVariations.Read(truncFace.Face.Face);
        Assert.IsNotNull(truncMv);
        MetricDeltas td = truncMv.At([(TagWght, 700f)], windowsMetrics: false);
        Assert.AreEqual(0f, td.Ascent, 1e-4f);
    }

    private readonly struct PinnedFace(GCHandle handle, FontFace? face) : IDisposable
    {
        public FontFace? Face { get; } = face;

        public void Dispose()
        {
            Face?.Dispose();
            if (handle.IsAllocated)
                handle.Free();
        }
    }

    private static PinnedFace PinAndOpen(byte[] bytes, string key)
    {
        GCHandle handle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        try
        {
            FontFace? face = FontFace.FromMemory((byte*)handle.AddrOfPinnedObject(), (uint)bytes.Length, 0, key);
            return new PinnedFace(handle, face);
        }
        catch
        {
            handle.Free();
            throw;
        }
    }

    private static byte[] BuildFvar(uint axisTag, float min, float def, float max)
    {
        // Header (16 bytes) + 1 AxisRecord (20 bytes).
        byte[] buf = new byte[36];
        BinaryPrimitives.WriteUInt32BigEndian(buf.AsSpan(0), 0x00010000u);
        BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(4), 16); // axesArrayOffset
        BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(6), 2);
        BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(8), 1);  // axisCount
        BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(10), 20); // axisSize
        BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(12), 0); // instanceCount
        BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(14), 0);

        Span<byte> axis = buf.AsSpan(16);
        BinaryPrimitives.WriteUInt32BigEndian(axis.Slice(0), axisTag);
        BinaryPrimitives.WriteInt32BigEndian(axis.Slice(4), (int)MathF.Round(min * 65536f));
        BinaryPrimitives.WriteInt32BigEndian(axis.Slice(8), (int)MathF.Round(def * 65536f));
        BinaryPrimitives.WriteInt32BigEndian(axis.Slice(12), (int)MathF.Round(max * 65536f));
        return buf;
    }

    private static byte[] BuildAvar((float From, float To)[] maps)
    {
        byte[] buf = new byte[8 + 2 + maps.Length * 4];
        BinaryPrimitives.WriteUInt32BigEndian(buf.AsSpan(0), 0x00010000u);
        BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(6), 1); // axisCount
        BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(8), (ushort)maps.Length);
        for (int i = 0; i < maps.Length; i++)
        {
            BinaryPrimitives.WriteInt16BigEndian(buf.AsSpan(10 + i * 4), ToF2Dot14(maps[i].From));
            BinaryPrimitives.WriteInt16BigEndian(buf.AsSpan(12 + i * 4), ToF2Dot14(maps[i].To));
        }
        return buf;
    }

    private static byte[] BuildMvar((float Start, float Peak, float End)[] regions, (string Tag, int[] Deltas)[] records)
    {
        // Value records sorted ascending by 4-byte ASCII tag per OpenType MVAR spec.
        Array.Sort(records, (a, b) => string.CompareOrdinal(a.Tag, b.Tag));

        int headerSize = 12;
        int recordsSize = records.Length * 8;
        int storeOffset = headerSize + recordsSize;

        // ItemVariationStore: format(2)=1, regionListOffset(4)=12, itemVariationDataCount(2)=1, itemVariationDataOffsets[0](4)
        // RegionList (1-axis): axisCount(2)=1, regionCount(2)=regions.Length, regions[r]=(start, peak, end) F2Dot14 (6 bytes each)
        int regionListOffset = 12;
        int regionListSize = 4 + regions.Length * 6;
        int varDataOffset = regionListOffset + regionListSize;

        // ItemVariationData: itemCount(2), wordDeltaCount(2), regionIndexCount(2), regionIndexes[count], deltaSets[itemCount * count * 2]
        int varDataSize = 6 + regions.Length * 2 + records.Length * regions.Length * 2;
        byte[] buf = new byte[storeOffset + varDataOffset + varDataSize];

        BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(0), 1); // MVAR majorVersion
        BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(6), 8); // valueRecordSize
        BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(8), (ushort)records.Length);
        BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(10), (ushort)storeOffset);

        for (int i = 0; i < records.Length; i++)
        {
            int rAt = headerSize + i * 8;
            Encoding.ASCII.GetBytes(records[i].Tag, buf.AsSpan(rAt, 4));
            BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(rAt + 4), 0); // outerIndex
            BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(rAt + 6), (ushort)i); // innerIndex
        }

        BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(storeOffset + 0), 1); // store format
        BinaryPrimitives.WriteUInt32BigEndian(buf.AsSpan(storeOffset + 2), (uint)regionListOffset);
        BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(storeOffset + 6), 1); // itemVariationDataCount
        BinaryPrimitives.WriteUInt32BigEndian(buf.AsSpan(storeOffset + 8), (uint)varDataOffset);

        int rlAt = storeOffset + regionListOffset;
        BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(rlAt + 0), 1); // axisCount
        BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(rlAt + 2), (ushort)regions.Length);
        for (int r = 0; r < regions.Length; r++)
        {
            int regAt = rlAt + 4 + r * 6;
            BinaryPrimitives.WriteInt16BigEndian(buf.AsSpan(regAt + 0), ToF2Dot14(regions[r].Start));
            BinaryPrimitives.WriteInt16BigEndian(buf.AsSpan(regAt + 2), ToF2Dot14(regions[r].Peak));
            BinaryPrimitives.WriteInt16BigEndian(buf.AsSpan(regAt + 4), ToF2Dot14(regions[r].End));
        }

        int vdAt = storeOffset + varDataOffset;
        BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(vdAt + 0), (ushort)records.Length);
        BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(vdAt + 2), (ushort)regions.Length); // all 16-bit signed words
        BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(vdAt + 4), (ushort)regions.Length);
        for (int r = 0; r < regions.Length; r++)
            BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(vdAt + 6 + r * 2), (ushort)r);

        int deltaStart = vdAt + 6 + regions.Length * 2;
        for (int i = 0; i < records.Length; i++)
        {
            for (int r = 0; r < regions.Length; r++)
            {
                BinaryPrimitives.WriteInt16BigEndian(
                    buf.AsSpan(deltaStart + (i * regions.Length + r) * 2),
                    (short)records[i].Deltas[r]);
            }
        }
        return buf;
    }

    private static byte[] BuildMvar((float, float, float)[] regions, (string Tag, (int, int) Deltas)[] records)
    {
        var expanded = new (string Tag, int[] Deltas)[records.Length];
        for (int i = 0; i < records.Length; i++)
            expanded[i] = (records[i].Tag, [records[i].Deltas.Item1, records[i].Deltas.Item2]);
        return BuildMvar(regions, expanded);
    }

    private static short ToF2Dot14(float v) => (short)MathF.Round(v * 16384f);

    private static byte[] WithTables(byte[] baseFont, params (string Tag, byte[] Data)[] extra)
    {
        int existingCount = BinaryPrimitives.ReadUInt16BigEndian(baseFont.AsSpan(4));
        var tables = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        for (int i = 0; i < existingCount; i++)
        {
            int rec = 12 + i * 16;
            string tag = Encoding.ASCII.GetString(baseFont, rec, 4);
            int off = (int)BinaryPrimitives.ReadUInt32BigEndian(baseFont.AsSpan(rec + 8));
            int len = (int)BinaryPrimitives.ReadUInt32BigEndian(baseFont.AsSpan(rec + 12));
            tables[tag] = baseFont.AsSpan(off, len).ToArray();
        }
        foreach ((string tag, byte[] data) in extra)
            tables[tag] = data;

        int num = tables.Count;
        int entrySelector = (int)Math.Floor(Math.Log2(num));
        int searchRange = 16 * (1 << entrySelector);
        int headerSize = 12 + num * 16;

        using var ms = new MemoryStream();
        Span<byte> hdr = stackalloc byte[12];
        BinaryPrimitives.WriteUInt32BigEndian(hdr.Slice(0), BinaryPrimitives.ReadUInt32BigEndian(baseFont.AsSpan(0)));
        BinaryPrimitives.WriteUInt16BigEndian(hdr.Slice(4), (ushort)num);
        BinaryPrimitives.WriteUInt16BigEndian(hdr.Slice(6), (ushort)searchRange);
        BinaryPrimitives.WriteUInt16BigEndian(hdr.Slice(8), (ushort)entrySelector);
        BinaryPrimitives.WriteUInt16BigEndian(hdr.Slice(10), (ushort)(num * 16 - searchRange));
        ms.Write(hdr);

        int offset = headerSize;
        Span<byte> tableRecord = stackalloc byte[16];
        foreach ((string tag, byte[] data) in tables)
        {
            tableRecord.Clear();
            Encoding.ASCII.GetBytes(tag, tableRecord.Slice(0, 4));
            BinaryPrimitives.WriteUInt32BigEndian(tableRecord.Slice(4), 0);
            BinaryPrimitives.WriteUInt32BigEndian(tableRecord.Slice(8), (uint)offset);
            BinaryPrimitives.WriteUInt32BigEndian(tableRecord.Slice(12), (uint)data.Length);
            ms.Write(tableRecord);
            offset += (data.Length + 3) & ~3;
        }
        foreach ((_, byte[] data) in tables)
        {
            ms.Write(data);
            while (ms.Length % 4 != 0)
                ms.WriteByte(0);
        }
        return ms.ToArray();
    }
}
