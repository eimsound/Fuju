namespace Fuju.Graphics;

/// <summary>Multi-colour and gradient paint data attached to a <see cref="VectorPath"/>.</summary>
internal sealed class ColorPath : VectorPath.IColorPath
{
    public static readonly ColorPath Empty = new([]);

    internal readonly ColorShape[] Shapes;
    internal readonly float MaxShadowReach;

    public ColorPath(ColorShape[] shapes)
    {
        Shapes = shapes;
        PaintHash = ComputePaintHash(shapes);
        float reach = 0;
        foreach (ColorShape s in shapes)
        {
            if (s.HasShadow)
                reach = MathF.Max(reach, MathF.Max(MathF.Abs(s.ShadowDx), MathF.Abs(s.ShadowDy)) + (3f * s.ShadowSigma) + 1f);
        }

        MaxShadowReach = reach;
    }

    public ulong PaintHash { get; }

    public bool PaintEquals(VectorPath.IColorPath other)
    {
        if (ReferenceEquals(this, other))
            return true;
        if (other is not ColorPath o || PaintHash != o.PaintHash || Shapes.Length != o.Shapes.Length)
            return false;
        for (int i = 0; i < Shapes.Length; i++)
        {
            if (!Shapes[i].Equals(o.Shapes[i]))
                return false;
        }

        return true;
    }

    public void Draw(PaintContext context, VectorPath path, Point origin, float scale, Color color, float mirrorAxis, bool snap)
    {
        if (color.A <= 0 || path.IsEmpty || Shapes.Length == 0 || !(scale > 0) || !float.IsFinite(scale))
            return;

        context.ComputePathPlacement(origin, scale, mirrorAxis, snap, out float s, out float pixelX, out float pixelY, out int subX, out int subY);
        bool mirrored = !float.IsNaN(mirrorAxis);
        ColorPathAtlas cache = context.GetColorPaths();
        float originX = pixelX + subX / (float)ColorPathAtlas.SubpixelSteps;
        float originY = pixelY + subY / (float)ColorPathAtlas.SubpixelSteps;
        float reach = MaxShadowReach * s;
        if (!context.TryGetOversizedBounds(path.Bounds, s, default, originX, originY, mirrored,
            int.MaxValue, out bool skipDraw, out int visLeft, out int visTop, out int visRight, out int visBottom, out int maxTile, reach))
        {
            if (skipDraw)
                return;
            context.EmitPolySprite(cache.Get(path, this, s, subX, subY, mirrored), pixelX, pixelY, color.A);
            return;
        }

        for (int ty = visTop; ty < visBottom; ty += maxTile)
        {
            int th = Math.Min(maxTile, visBottom - ty);
            for (int tx = visLeft; tx < visRight; tx += maxTile)
            {
                int tw = Math.Min(maxTile, visRight - tx);
                var window = new Rect(tx - pixelX, ty - pixelY, tw, th);
                context.EmitPolySprite(cache.Get(path, this, s, subX, subY, mirrored, window), pixelX, pixelY, color.A);
            }
        }
    }

    internal void GetShape(VectorPath path, int index, out ReadOnlySpan<byte> verbs, out ReadOnlySpan<float> coordinates)
    {
        ColorShape shape = Shapes[index];
        int verbStart = index == 0 ? 0 : Shapes[index - 1].VerbEnd;
        int pointStart = index == 0 ? 0 : Shapes[index - 1].PointEnd;
        verbs = path.Commands.Slice(verbStart, shape.VerbEnd - verbStart);
        coordinates = path.Coordinates.Slice(pointStart, shape.PointEnd - pointStart);
    }

    private static ulong ComputePaintHash(ColorShape[] shapes)
    {
        const ulong K = 0x9E37_79B9_7F4A_7C15UL;
        ulong h = (ulong)shapes.Length + 1;
        foreach (ColorShape s in shapes)
        {
            h = Mix(h, (ulong)(uint)s.VerbEnd | ((ulong)(byte)s.FillRule << 32) | ((ulong)(uint)s.PointEnd << 40));
            if (s.HasShadow)
            {
                h = Mix(h, ((ulong)(uint)BitConverter.SingleToInt32Bits(s.ShadowDx) << 32) | (uint)BitConverter.SingleToInt32Bits(s.ShadowDy));
                h = Mix(h, ((ulong)(uint)BitConverter.SingleToInt32Bits(s.ShadowSigma) << 32) ^ (uint)s.ShadowColor.GetHashCode());
            }

            foreach (VectorPaint p in s.Paints)
                h = Mix(h, p.Hash);
        }

        return h;

        static ulong Mix(ulong state, ulong value)
        {
            state ^= value * K;
            state = (state ^ (state >> 29)) * 0xBF58_476D_1CE4_E5B9UL;
            return state ^ (state >> 32);
        }
    }

    internal readonly struct ColorShape(
        int verbEnd, int pointEnd, FillRule fillRule, VectorPaint[] paints,
        bool hasShadow, float shadowDx, float shadowDy, float shadowSigma, Color shadowColor) : IEquatable<ColorShape>
    {
        public int VerbEnd { get; } = verbEnd;
        public int PointEnd { get; } = pointEnd;
        public FillRule FillRule { get; } = fillRule;
        public VectorPaint[] Paints { get; } = paints;
        public bool HasShadow { get; } = hasShadow;
        public float ShadowDx { get; } = shadowDx;
        public float ShadowDy { get; } = shadowDy;
        public float ShadowSigma { get; } = shadowSigma;
        public Color ShadowColor { get; } = shadowColor;

        public bool Equals(ColorShape other)
        {
            if (VerbEnd != other.VerbEnd || PointEnd != other.PointEnd || FillRule != other.FillRule ||
                HasShadow != other.HasShadow || Paints.Length != other.Paints.Length)
                return false;
            if (HasShadow && (!ShadowDx.Equals(other.ShadowDx) || !ShadowDy.Equals(other.ShadowDy) ||
                              !ShadowSigma.Equals(other.ShadowSigma) || ShadowColor != other.ShadowColor))
                return false;
            for (int i = 0; i < Paints.Length; i++)
            {
                if (!Paints[i].Equals(other.Paints[i]))
                    return false;
            }

            return true;
        }
    }
}
