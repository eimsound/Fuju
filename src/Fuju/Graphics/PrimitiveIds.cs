using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Fuju.Graphics;

/// <summary>
/// A primitive's content id: a 64-bit hash of everything a shader reads of it but its position, its clip and the draw
/// order and layer number the scene assigns. The scene computes it when a primitive is painted and copies it with the
/// primitive when a range is replayed, moved by whole pixels or not, so that working out a frame's damage
/// (<see cref="DamageTracker"/>) hashes only what was painted afresh; the tracker adds the position and the clip.
/// </summary>
/// <remarks>
/// Every primitive starts with the draw order and the clip index (the first word), then four bytes that a shader reads
/// or not and the layer number (the second), then the top-left corner of its bounds (the third): the id hashes the
/// second word masked to what shaders read, and the words after the third. A shadow's blurred shape is taken relative
/// to its box, so that it moves with it. Pairs of words are folded through a 128-bit product (wyhash's construction).
/// </remarks>
internal static class PrimitiveIds
{
    private const ulong Secret0 = 0xA0761D6478BD642FUL;
    private const ulong Secret1 = 0xE7037ED1A0B428DBUL;
    private const ulong Secret2 = 0x8EBC6AF09C88C6E3UL;
    private const ulong Secret3 = 0x589965CC75374CC3UL;

    internal static ulong Of(in Quad quad) => OfWords(1, MemoryMarshal.Cast<Quad, ulong>(new ReadOnlySpan<Quad>(in quad)), 0);

    internal static ulong Of(in MonoSprite sprite) => OfWords(2, MemoryMarshal.Cast<MonoSprite, ulong>(new ReadOnlySpan<MonoSprite>(in sprite)), 0xFFFF_FFFFUL);

    internal static ulong Of(in ShadowPrimitive shadow)
    {
        ShadowPrimitive relative = shadow;
        relative.ShapeBounds = shadow.ShapeBounds with { X = shadow.ShapeBounds.X - shadow.Bounds.X, Y = shadow.ShapeBounds.Y - shadow.Bounds.Y };
        return OfWords(3, MemoryMarshal.Cast<ShadowPrimitive, ulong>(new ReadOnlySpan<ShadowPrimitive>(in relative)), 0xFFFF_FFFF_0000_0000UL);
    }

    internal static ulong Of(in Underline underline) => OfWords(4, MemoryMarshal.Cast<Underline, ulong>(new ReadOnlySpan<Underline>(in underline)), 0xFFFF_FFFFUL);

    internal static ulong Of(in PolySprite sprite) => OfWords(5, MemoryMarshal.Cast<PolySprite, ulong>(new ReadOnlySpan<PolySprite>(in sprite)), 0xFFFF_FFFFUL);

    /// <summary>
    /// A path's id: its size, colour, pieces, points (relative to its bounds, so that they move with it), paints and their
    /// stops, but not where in the scene's arrays they are.
    /// </summary>
    internal static ulong Of(in PathFill path, ReadOnlySpan<PathPiece> pieces, ReadOnlySpan<Point> triangles,
        ReadOnlySpan<PathPaint> paints, ReadOnlySpan<GradientStop> stops)
    {
        PathFill content = path;
        content.PieceStart = 0;
        content.VertexStart = 0;
        content.PaintStart = 0;
        ulong h = OfWords(7, MemoryMarshal.Cast<PathFill, ulong>(new ReadOnlySpan<PathFill>(in content)), 0xFFFF_FFFFUL);
        h = OfAll(h, MemoryMarshal.Cast<PathPiece, ulong>(pieces));
        foreach (PathPaint paint in paints)
        {
            h ^= Fold((ulong)paint.Kind ^ ((ulong)BitConverter.SingleToUInt32Bits(paint.A) << 32) ^ Secret1,
                ((ulong)BitConverter.SingleToUInt32Bits(paint.B) | ((ulong)BitConverter.SingleToUInt32Bits(paint.C) << 32)) ^ Secret2);
            h ^= Fold(((ulong)BitConverter.SingleToUInt32Bits(paint.D) | ((ulong)BitConverter.SingleToUInt32Bits(paint.E) << 32)) ^ Secret3,
                ((ulong)BitConverter.SingleToUInt32Bits(paint.F) | ((ulong)paint.StopCount << 32)) ^ (ulong)paint.Color.GetHashCode());
            h ^= Fold(((ulong)BitConverter.SingleToUInt32Bits(paint.G) | ((ulong)BitConverter.SingleToUInt32Bits(paint.H) << 32)) ^ Secret0,
                (ulong)BitConverter.SingleToUInt32Bits(paint.I) ^ Secret3);
            if (paint.Kind == PathPaintKind.Image)
            {
                h ^= Fold((ulong)paint.Texture.Value ^ Secret1, (ulong)paint.Source.GetHashCode() ^ Secret2);
            }
            else if (PathPaint.IsGradient(paint.Kind))
            {
                foreach (GradientStop stop in stops.Slice((int)paint.StopStart, (int)paint.StopCount))
                    h ^= Fold(BitConverter.SingleToUInt32Bits(stop.Offset) ^ Secret0, (ulong)stop.Color.GetHashCode() ^ Secret3);
            }

            h = Fold(h, Secret1);
        }

        ReadOnlySpan<ulong> points = MemoryMarshal.Cast<Point, ulong>(triangles);
        int i = 0;
        for (; i + 1 < points.Length; i += 2)
            h ^= Fold(points[i] ^ Secret(i), points[i + 1] ^ (Secret(i) + (ulong)i));
        if (i < points.Length)
            h ^= Fold(points[i] ^ Secret0, Secret3 + (ulong)i);
        return Fold(h ^ Secret1, (ulong)points.Length ^ Secret2);
    }

    /// <summary>A layer composite's id, including its mask geometry, effect chain and parameters (composites are few: the tracker computes it each frame).</summary>
    internal static ulong Of(in LayerComposite composite, Scene scene)
    {
        LayerComposite normalized = composite;
        normalized.Effect = 0;
        ulong h = OfWords(6, MemoryMarshal.Cast<LayerComposite, ulong>(new ReadOnlySpan<LayerComposite>(in normalized)), 0xFFFF_FFFF_0000_0000UL);

        if ((composite.Flags & LayerComposite.PathMaskFlag) != 0 && composite.Source < (uint)scene.Layers.Length)
        {
            uint maskIndex = scene.Layers[(int)composite.Source].Mask;
            if (maskIndex != 0 && maskIndex <= (uint)scene.LayerMasks.Length)
            {
                ref readonly LayerMask mask = ref scene.LayerMasks[(int)maskIndex - 1];
                h = Fold(h ^ mask.PieceCount ^ Secret0,
                    ((ulong)BitConverter.SingleToUInt32Bits(mask.Transform.M11) |
                     ((ulong)BitConverter.SingleToUInt32Bits(mask.Transform.OffsetX) << 32)) ^ Secret1);
                h = Fold(h ^ ((ulong)BitConverter.SingleToUInt32Bits(mask.Transform.M12) |
                     ((ulong)BitConverter.SingleToUInt32Bits(mask.Transform.M21) << 32)) ^ Secret3,
                    BitConverter.SingleToUInt32Bits(mask.Transform.M22) ^ Secret0);
                h = Fold(h ^ ((ulong)BitConverter.SingleToUInt32Bits(mask.Transform.OffsetY) |
                     ((ulong)BitConverter.SingleToUInt32Bits(mask.Bounds.X - composite.Bounds.X) << 32)) ^ Secret2,
                    BitConverter.SingleToUInt32Bits(mask.Bounds.Y - composite.Bounds.Y) ^ Secret3);
                h = OfAll(h, MemoryMarshal.Cast<PathPiece, ulong>(scene.PiecesOf(mask)));
                h = OfAll(h, MemoryMarshal.Cast<Point, ulong>(scene.VerticesOf(mask)));
            }
        }

        if (composite.Effect == 0)
            return h;

        ReadOnlySpan<LayerEffectData> effects = scene.LayerEffects;
        if (composite.Effect > (uint)effects.Length)
            return h;
        ref readonly LayerEffectData data = ref effects[(int)composite.Effect - 1];
        h = Fold(h ^ ((ulong)(uint)data.PassCount | ((ulong)data.Flags << 32)) ^ Secret0,
            ((ulong)BitConverter.SingleToUInt32Bits(data.BackdropReach) | ((ulong)BitConverter.SingleToUInt32Bits(data.LogicalScale) << 32)) ^ Secret1);
        ReadOnlySpan<SceneEffectPass> passes = scene.EffectPasses.Slice(data.PassStart, data.PassCount);
        ReadOnlySpan<Vector4> allParams = scene.EffectParameters;
        for (int i = 0; i < passes.Length; i++)
        {
            ref readonly SceneEffectPass p = ref passes[i];
            ulong packedMeta = (ulong)p.Kind | ((ulong)p.ScaleDivisor << 8) | ((ulong)p.Input0.Code << 16) | ((ulong)p.Input1.Code << 24) |
                ((ulong)(uint)p.ParamCount << 32);
            ulong packedFloats = (ulong)BitConverter.SingleToUInt32Bits(p.Value) | ((ulong)BitConverter.SingleToUInt32Bits(p.OutputMargin) << 32);
            h = Fold(h ^ packedMeta ^ ((ulong)(uint)i << 48) ^ Secret2, packedFloats ^ Secret3);
            h = Fold(h ^ (p.Shader?.Id ?? 0UL), (ulong)(uint)i ^ Secret0);
            if (p.ParamCount > 0)
                h = OfAll(h, MemoryMarshal.Cast<Vector4, ulong>(allParams.Slice(p.ParamStart, p.ParamCount)));
        }

        return Fold(h ^ Secret1, (ulong)passes.Length ^ Secret2);
    }

    /// <summary>The id of a primitive whose alpha a dissolved layer multiplied by <paramref name="factor"/>.</summary>
    internal static ulong Faded(ulong id, float factor) => Fold(id ^ Secret2, BitConverter.SingleToUInt32Bits(factor) ^ Secret3);

    /// <summary>Hashes a whole value of whole words, such as a clip, for <see cref="DamageTracker"/>.</summary>
    internal static ulong OfAll(ulong seed, ReadOnlySpan<ulong> words)
    {
        ulong h = seed;
        int i = 0;
        for (; i + 1 < words.Length; i += 2)
            h = Fold(h ^ words[i] ^ Secret(i), words[i + 1] ^ (Secret(i) + (ulong)i));
        if (i < words.Length)
            h = Fold(h ^ words[i] ^ Secret0, Secret3 + (ulong)i);
        return Fold(h ^ Secret1, (ulong)words.Length ^ Secret2);
    }

    /// <summary>
    /// A primitive's position, clip and kind mixed into its id: what <see cref="DamageTracker"/> hashes into the tiles the
    /// primitive touches.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static ulong Placed(ulong id, in Rect bounds, ulong clipHash) =>
        Fold(id ^ (BitConverter.SingleToUInt32Bits(bounds.X) | ((ulong)BitConverter.SingleToUInt32Bits(bounds.Y) << 32)), clipHash ^ Secret3);

    private static ulong OfWords(ulong kind, ReadOnlySpan<ulong> words, ulong keep)
    {
        // The second word (masked) with the fourth (the size), then the pairs from the fifth on: every primitive has an
        // even number of words.
        ulong h = Fold((words[1] & keep) ^ Secret0 ^ kind, words[3] ^ Secret1);
        for (int i = 4; i + 1 < words.Length; i += 2)
            h ^= Fold(words[i] ^ Secret(i), words[i + 1] ^ (Secret(i) + (ulong)i));
        return Fold(h ^ Secret1, ((ulong)words.Length << 8 | kind) ^ Secret2);
    }

    private static ulong Secret(int i) => (i & 6) switch { 0 => Secret0, 2 => Secret1, 4 => Secret2, _ => Secret3 };

    /// <summary>The high and low halves of the 128-bit product, combined.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong Fold(ulong a, ulong b)
    {
        ulong high = Math.BigMul(a, b, out ulong low);
        return high ^ low;
    }
}
