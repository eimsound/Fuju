using Fuju.Typography;
using Fuju.Windows.Typography.Interop;

namespace Fuju.Windows.Typography;

/// <summary>
/// Collects the glyph runs of one line's text layout into a <see cref="ShapedLine"/>: visual order, positions
/// relative to the line's left end and its baseline, clusters, and the line's extent.
/// </summary>
/// <remarks>
/// <para>
/// DirectWrite reports each run with its glyphs in logical order and its origin at the run's start: the left end
/// of a left-to-right run, the right end of a right-to-left run, whose pen moves left. A glyph of a right-to-left
/// run is drawn with its origin at the pen minus its advance, and its advance offset moves it left. Runs are put in
/// visual order by their left ends (DirectWrite does not promise to draw them left to right), and a right-to-left
/// run's glyphs are reversed. The line's left end is the leftmost run's, because with a right-to-left reading
/// direction the layout places the line to the left of its origin.
/// </para>
/// <para>Scratch arrays grow as needed and are reused, so a warm call allocates only its results.</para>
/// </remarks>
internal sealed unsafe class LineShaper : GlyphRunSink
{
    private readonly FontTable _fonts;

    private ShapedGlyph[] _glyphs = new ShapedGlyph[64];
    private ShapedGlyph[] _scratch = new ShapedGlyph[64];
    private int[] _clusters = new int[64];
    private Run[] _runs = new Run[8];
    private int _glyphCount;
    private int _runCount;
    private float _size;
    private float _baseline;
    private float _ascent;
    private float _descent;

    public LineShaper(FontTable fonts) => _fonts = fonts;

    /// <summary>Starts a line shaped at <paramref name="size"/> with a requested font's ascent and descent in pixels.</summary>
    public void Begin(float size, float ascent, float descent)
    {
        _glyphCount = 0;
        _runCount = 0;
        _size = size;
        _ascent = ascent;
        _descent = descent;
    }

    /// <inheritdoc/>
    public override void OnGlyphRun(float baselineOriginX, float baselineOriginY, DWRITE_GLYPH_RUN* run, DWRITE_GLYPH_RUN_DESCRIPTION* description)
    {
        int count = (int)run->GlyphCount;
        if (count == 0)
        {
            return;
        }

        if (_runCount == 0)
        {
            _baseline = baselineOriginY;
        }

        FontId font = _fonts.MapRunFace(run->FontFace, run->FontEmSize / _size);
        ref FontTable.Face face = ref _fonts.FaceAt(font);
        _ascent = Math.Max(_ascent, face.Ascent * run->FontEmSize);
        _descent = Math.Max(_descent, face.Descent * run->FontEmSize);

        EnsureGlyphCapacity(_glyphCount + count);
        FillClusters(description, count);

        double total = 0;
        for (int i = 0; i < count; i++)
        {
            total += run->GlyphAdvances[i];
        }

        bool rightToLeft = (run->BidiLevel & 1) != 0;
        double left = rightToLeft ? baselineOriginX - total : baselineOriginX;
        float runY = baselineOriginY - _baseline;
        int start = _glyphCount;

        // Positions are relative to the run's left end; the line's left end is subtracted when the line is finished.
        double pen = rightToLeft ? total : 0;
        for (int i = 0; i < count; i++)
        {
            float advance = run->GlyphAdvances[i];
            DWRITE_GLYPH_OFFSET offset = run->GlyphOffsets == null ? default : run->GlyphOffsets[i];
            double x;
            int slot;
            if (rightToLeft)
            {
                pen -= advance;
                x = pen - offset.AdvanceOffset;
                slot = start + count - 1 - i;
            }
            else
            {
                x = pen + offset.AdvanceOffset;
                pen += advance;
                slot = start + i;
            }

            ref ShapedGlyph g = ref _glyphs[slot];
            g.Font = font;
            g.Glyph = run->GlyphIndices[i];
            g.X = (float)x;
            g.Y = runY - offset.AscenderOffset;
            g.Cluster = _clusters[i];
        }

        _glyphCount += count;
        if (_runCount == _runs.Length)
        {
            Array.Resize(ref _runs, _runs.Length * 2);
        }

        _runs[_runCount++] = new Run(start, count, left, total);
    }

    /// <summary>Builds the line from the runs received since <see cref="Begin"/>.</summary>
    public ShapedLine Finish()
    {
        SortRuns();
        var glyphs = new ShapedGlyph[_glyphCount];
        Collect(glyphs, 0, 0, out double width);
        return new ShapedLine(glyphs, (float)width, _ascent, _descent);
    }

    /// <summary>
    /// Appends the runs received since <see cref="Begin"/> to a buffer as one shaped run, with clusters moved by
    /// <paramref name="clusterOffset"/>, leaving out glyphs whose cluster lies before <paramref name="skipBelow"/> (a directional
    /// override put in front of the text).
    /// </summary>
    public void FinishInto(GlyphBuffer output, int clusterOffset, int skipBelow = 0)
    {
        SortRuns();
        if (_scratch.Length < _glyphCount)
        {
            _scratch = new ShapedGlyph[Math.Max(_glyphCount, _scratch.Length * 2)];
        }

        int count = Collect(_scratch, clusterOffset, skipBelow, out double width);
        output.Reserve(count);
        for (int i = 0; i < count; i++)
        {
            output.Add(_scratch[i]);
        }

        output.EndRun((float)width);
    }

    /// <summary>Copies the glyphs in visual order, relative to the leftmost run; returns how many, and the total advance.</summary>
    private int Collect(ShapedGlyph[] glyphs, int clusterOffset, int skipBelow, out double width)
    {
        double lineLeft = _runCount == 0 ? 0 : _runs[0].Left;
        width = 0;
        int next = 0;
        for (int r = 0; r < _runCount; r++)
        {
            Run run = _runs[r];
            double offset = run.Left - lineLeft;
            for (int i = 0; i < run.Count; i++)
            {
                ShapedGlyph g = _glyphs[run.Start + i];
                if (g.Cluster < skipBelow)
                {
                    continue;
                }

                g.X = (float)(offset + g.X);
                g.Cluster += clusterOffset;
                glyphs[next++] = g;
            }

            width += run.Advance;
        }

        return next;
    }

    private void SortRuns()
    {
        // Insertion sort by left end, stable: there are few runs, and they usually arrive in order already.
        for (int i = 1; i < _runCount; i++)
        {
            Run r = _runs[i];
            int j = i - 1;
            while (j >= 0 && _runs[j].Left > r.Left)
            {
                _runs[j + 1] = _runs[j];
                j--;
            }

            _runs[j + 1] = r;
        }
    }

    /// <summary>Writes the cluster (UTF-16 index of its first character) of each of a run's glyphs into <c>_clusters</c>.</summary>
    private void FillClusters(DWRITE_GLYPH_RUN_DESCRIPTION* description, int glyphCount)
    {
        if (description == null || description->ClusterMap == null || description->StringLength == 0)
        {
            int position = description == null ? 0 : (int)description->TextPosition;
            _clusters.AsSpan(0, glyphCount).Fill(position);
            return;
        }

        // clusterMap[c] is the first glyph of the cluster containing character c. A cluster starts where the
        // map changes; its glyphs run up to the next cluster's first glyph.
        ushort* map = description->ClusterMap;
        int length = (int)description->StringLength;
        int textPosition = (int)description->TextPosition;
        int clusterStart = 0;
        int glyphStart = 0;
        for (int c = 1; c <= length; c++)
        {
            if (c < length && map[c] == map[c - 1])
            {
                continue;
            }

            int glyphEnd = c < length ? Math.Min((int)map[c], glyphCount) : glyphCount;
            for (int g = glyphStart; g < glyphEnd; g++)
            {
                _clusters[g] = textPosition + clusterStart;
            }

            clusterStart = c;
            glyphStart = Math.Max(glyphStart, glyphEnd);
        }
    }

    private void EnsureGlyphCapacity(int needed)
    {
        if (_glyphs.Length < needed)
        {
            Array.Resize(ref _glyphs, Math.Max(needed, _glyphs.Length * 2));
        }

        if (_clusters.Length < needed)
        {
            _clusters = new int[Math.Max(needed, _clusters.Length * 2)];
        }
    }

    private readonly struct Run(int start, int count, double left, double advance)
    {
        public readonly int Start = start;
        public readonly int Count = count;
        public readonly double Left = left;
        public readonly double Advance = advance;
    }
}
