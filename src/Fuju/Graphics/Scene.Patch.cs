using System.Runtime.CompilerServices;

namespace Fuju.Graphics;

/// <summary>Writing a node's range again in a finished scene, in place, for a patched frame (see ScenePaintTarget.Patch.cs).</summary>
/// <remarks>
/// A range painted again can replace its old self without anything else in the scene being built again when it has the
/// old one's shape: the same operations; primitives of the same kinds, dropped by their clip or not alike, at the same draw
/// orders (once the orders of the two scenes are brought to the range's base) in the same layer and sampling the same
/// textures; the same clips pushed in the same places; and the same summary, which is all its parent's draw-order space saw
/// of it. Then a full frame would have placed, sorted and batched it as the old one was, and every other range as it is: only
/// the primitives' contents (colours, bounds, sources), the clips' rectangles and the summaries inside the range differ, and
/// those are written over the old ones, in the record and in the sorted copies the renderer reads.
/// </remarks>
public sealed partial class Scene
{
    // Where each primitive of a kind is in its sorted copy, by its index in the record, when Finish sorted that kind by keys;
    // when it only copied the kind (already in order), it is at the same index; when it did neither, there is no copy.
    private int[] _quadSortedAt = [];
    private int[] _spriteSortedAt = [];
    private int[] _shadowSortedAt = [];
    private int[] _underlineSortedAt = [];
    private int[] _polySpriteSortedAt = [];
    private int[] _pathSortedAt = [];
    private bool _quadsByKeys;
    private bool _spritesByKeys;
    private bool _shadowsByKeys;
    private bool _underlinesByKeys;
    private bool _polySpritesByKeys;
    private bool _pathsByKeys;

    // The number of path points when the scene was finished: a patch appends the points of the paths it writes, and
    // refuses once that would more than double them, so that a scene patched frame after frame does not grow without end.
    private int _finishedPathVertexCount;

    /// <summary>
    /// The clip around the primitives being patched: its index in each scene, its visible bounds there, and whether the patch
    /// changes it. At depth zero it is the clip the range was entered under, whose index in this scene the first primitive
    /// there tells (<see cref="uint.MaxValue"/> until then).
    /// </summary>
    private struct PatchClip
    {
        public uint Old;
        public uint New;
        public Rect OldBounds;
        public Rect NewBounds;
        public bool Changed;
    }

    private PatchClip[] _patchClips = new PatchClip[8];

    /// <summary>What <see cref="PatchRefusal"/> is when only the range's own summary differs: its parent's may not.</summary>
    internal const string AnotherSummary = "another summary";

    /// <summary>Why the last <see cref="Patch"/> found the ranges of different shapes, for diagnostics.</summary>
    internal string? PatchRefusal { get; private set; }

    private bool Refuse(string reason)
    {
        PatchRefusal = reason;
        return false;
    }

    /// <summary>Adds the node spaces' offsets up into orders, as <see cref="Finish"/> does, for a scratch scene a patch reads.</summary>
    internal void ResolveForPatch()
    {
        if (_spaceCount > 1)
            ResolveOrders();
    }

    /// <summary>
    /// Writes the range [<paramref name="from"/>, + <paramref name="count"/>) of <paramref name="source"/> over the range at
    /// <paramref name="start"/> of this finished scene, if it has its shape (see the remarks above); without
    /// <paramref name="damage"/>, only checks that it has. What the write changes on the surface goes to
    /// <paramref name="damage"/>.
    /// </summary>
    /// <param name="start">The first operation of the old range.</param>
    /// <param name="source">The scene the new range was painted into, its orders resolved (<see cref="ResolveForPatch"/>).</param>
    /// <param name="from">The first operation of the new range.</param>
    /// <param name="count">The number of operations in each.</param>
    /// <param name="entryClip">The clip of <paramref name="source"/> the new range was painted under.</param>
    /// <param name="damage">Where to report what changed; <see langword="null"/> to check only.</param>
    /// <returns>Whether the ranges have the same shape.</returns>
    internal bool Patch(int start, Scene source, int from, int count, uint entryClip, PatchDamage? damage)
    {
        if (count == 0)
            return true;
        if (!_finished || start < 0 || start + count > _opCount || from < 0 || from + count > source._opCount ||
            entryClip >= (uint)source._clipCount)
        {
            return Refuse("out of range");
        }

        // Both scenes hold one clip per clip operation (a paint context's), so that a push's record tells its clip's index.
        if (_clipCount != _clipRecordCount + 1 || source._clipCount != source._clipRecordCount + 1)
            return Refuse("clips added outside a paint context");

        // The range's own summary, its last operation, is what the space around it placed: it must be the same.
        uint last = _ops[start + count - 1], lastNew = source._ops[from + count - 1];
        if (KindOf(last) != OpSpaceEnd || KindOf(lastNew) != OpSpaceEnd)
            return Refuse("no summary");
        ref readonly SummaryRecord own = ref _summaries[last & IndexMask];
        ref readonly SummaryRecord ownNew = ref source._summaries[lastNew & IndexMask];
        if (!SameSummary(own, source, ownNew))
            return Refuse(AnotherSummary);
        uint delta = unchecked(own.Base - ownNew.Base); // From an order of the source to the order it has here.

        PatchClip[] clips = _patchClips;
        clips[0] = new PatchClip { Old = uint.MaxValue, New = entryClip, NewBounds = source._clips[entryClip].Bounds };
        int depth = 0;
        for (int i = 0; i < count; i++)
        {
            uint o = _ops[start + i], n = source._ops[from + i];
            if (((o ^ n) & ~IndexMask) != 0)
                return Refuse("another operation"); // Another kind, or dropped by its clip in one and not the other.
            int oi = (int)(o & IndexMask), ni = (int)(n & IndexMask);
            bool drawn = (o & CulledBit) == 0;
            switch (KindOf(o))
            {
                case 0:
                    if (!PatchItem(ref drawn ? ref _quads[oi] : ref _culledQuads[oi], ref drawn ? ref _quadIds[oi] : ref _culledQuadIds[oi],
                        source.RecordedQuad(n), source.RecordedQuadId(n), drawn,
                        PrimitiveKind.Quad, oi, SortedSlot(drawn, _quadsPermuted, _quadsByKeys, _quadSortedAt, oi), _quadsSorted, _quadIdsSorted,
                        delta, ref clips[depth], this, damage))
                    {
                        return false;
                    }

                    break;

                case 1:
                    if (!PatchItem(ref drawn ? ref _sprites[oi] : ref _culledSprites[oi], ref drawn ? ref _spriteIds[oi] : ref _culledSpriteIds[oi],
                        source.RecordedMonoSprite(n), source.RecordedMonoSpriteId(n), drawn,
                        PrimitiveKind.MonoSprite, oi, SortedSlot(drawn, _spritesPermuted, _spritesByKeys, _spriteSortedAt, oi), _spritesSorted, _spriteIdsSorted,
                        delta, ref clips[depth], this, damage))
                    {
                        return false;
                    }

                    break;

                case 2:
                    if (!PatchItem(ref drawn ? ref _shadows[oi] : ref _culledShadows[oi], ref drawn ? ref _shadowIds[oi] : ref _culledShadowIds[oi],
                        source.RecordedShadow(n), source.RecordedShadowId(n), drawn,
                        PrimitiveKind.Shadow, oi, SortedSlot(drawn, _shadowsPermuted, _shadowsByKeys, _shadowSortedAt, oi), _shadowsSorted, _shadowIdsSorted,
                        delta, ref clips[depth], this, damage))
                    {
                        return false;
                    }

                    break;

                case 3:
                    if (!PatchItem(ref drawn ? ref _underlines[oi] : ref _culledUnderlines[oi], ref drawn ? ref _underlineIds[oi] : ref _culledUnderlineIds[oi],
                        source.RecordedUnderline(n), source.RecordedUnderlineId(n), drawn,
                        PrimitiveKind.Underline, oi, SortedSlot(drawn, _underlinesPermuted, _underlinesByKeys, _underlineSortedAt, oi), _underlinesSorted, _underlineIdsSorted,
                        delta, ref clips[depth], this, damage))
                    {
                        return false;
                    }

                    break;

                case 4:
                    if (!PatchItem(ref drawn ? ref _polySprites[oi] : ref _culledPolySprites[oi], ref drawn ? ref _polySpriteIds[oi] : ref _culledPolySpriteIds[oi],
                        source.RecordedPolySprite(n), source.RecordedPolySpriteId(n), drawn,
                        PrimitiveKind.PolySprite, oi, SortedSlot(drawn, _polySpritesPermuted, _polySpritesByKeys, _polySpriteSortedAt, oi), _polySpritesSorted, _polySpriteIdsSorted,
                        delta, ref clips[depth], this, damage))
                    {
                        return false;
                    }

                    break;

                case 6:
                {
                    ref PathFill old = ref drawn ? ref _paths[oi] : ref _culledPaths[oi];
                    PathFill next = source.RecordedPath(n);
                    ulong nextId = source.RecordedPathId(n);
                    if (nextId == (drawn ? _pathIds[oi] : _culledPathIds[oi]) && next.PieceCount == old.PieceCount)
                    {
                        // The same pieces, triangles and paints: the old ones serve.
                        next.PieceStart = old.PieceStart;
                        next.VertexStart = old.VertexStart;
                        next.PaintStart = old.PaintStart;
                    }
                    else if (damage is null)
                    {
                        if (_pathVertexCount + (long)source.VerticesOf(next).Length > Math.Max(2L * _finishedPathVertexCount, 1L << 14))
                            return Refuse("too many path points patched");
                    }
                    else
                    {
                        CopyPathData(ref next, source);
                    }

                    if (!PatchItem(ref old, ref drawn ? ref _pathIds[oi] : ref _culledPathIds[oi],
                        next, nextId, drawn,
                        PrimitiveKind.Path, oi, SortedSlot(drawn, _pathsPermuted, _pathsByKeys, _pathSortedAt, oi), _pathsSorted, _pathIdsSorted,
                        delta, ref clips[depth], this, damage))
                    {
                        return false;
                    }

                    break;
                }

                case OpClipPush:
                {
                    uint oldIndex = (uint)oi + 1, newIndex = (uint)ni + 1;
                    if (oldIndex >= (uint)_clipCount || newIndex >= (uint)source._clipCount)
                        return Refuse("clip out of range");
                    if (++depth == clips.Length)
                    {
                        Array.Resize(ref _patchClips, clips.Length * 2);
                        clips = _patchClips;
                    }

                    ref readonly ClipRect was = ref _clips[oldIndex];
                    ref readonly ClipRect now = ref source._clips[newIndex];
                    clips[depth] = new PatchClip
                    {
                        Old = oldIndex,
                        New = newIndex,
                        OldBounds = was.Bounds,
                        NewBounds = now.Bounds,
                        Changed = was.Bounds != now.Bounds || was.Shape != now.Shape || was.CornerRadii != now.CornerRadii,
                    };

                    // The entry it chains to is one of those open around it, by its index here; the one the range was entered
                    // under is a plain box in the source, whatever it chains to here, which only a full frame can follow.
                    uint outer = 0;
                    for (int d = depth - 1; d >= 0 && now.Outer != 0 && outer == 0; d--)
                        outer = clips[d].New == now.Outer && clips[d].Old != uint.MaxValue ? clips[d].Old : 0;
                    if ((outer == 0) != (was.Outer == 0) || (outer == 0 && now.Outer != 0))
                        return Refuse("another chain of clips");

                    if (damage is not null)
                    {
                        _clips[oldIndex] = now;
                        _clips[oldIndex].Outer = outer;
                        MarkPatched(ClipArray, (int)oldIndex);
                        _clipRecords[oi] = source._clipRecords[ni];
                    }

                    break;
                }

                case OpClipPop:
                    if (depth == 0)
                        return Refuse("unbalanced clips");
                    depth--;
                    break;

                case OpSpaceEnd:
                {
                    if (i == count - 1)
                        break; // The range's own, compared above.

                    // A range inside it: what it holds may have moved inside the range, as long as every order is the same.
                    ref SummaryRecord inner = ref _summaries[oi];
                    ref readonly SummaryRecord innerNew = ref source._summaries[ni];
                    if (inner.Count != innerNew.Count || unchecked(innerNew.Base + delta) != inner.Base)
                        return Refuse("an inner summary of another size or base");
                    if (damage is not null)
                    {
                        source._summaryEntries.AsSpan(innerNew.Start, innerNew.Count).CopyTo(_summaryEntries.AsSpan(inner.Start, inner.Count));
                        inner.SelfOverlap = innerNew.SelfOverlap;
                        inner.Bounds = innerNew.Bounds;
                        inner.HasLayers = innerNew.HasLayers;
                        inner.Vanished = innerNew.Vanished;
                    }

                    break;
                }

                default:
                    return Refuse("a layer"); // A layer or a dissolved layer: composited with what is around it.
            }
        }

        return depth == 0;
    }

    /// <summary>Where a primitive of the record is in its kind's sorted copy; -1 if it is in none (dropped, or no copy was made).</summary>
    private static int SortedSlot(bool drawn, bool permuted, bool byKeys, int[] sortedAt, int index) =>
        !drawn || !permuted ? -1 : byKeys ? sortedAt[index] : index;

    /// <summary>Checks a primitive of the new range against the old one and, with <paramref name="damage"/>, writes it over it.</summary>
    private static bool PatchItem<T>(ref T old, ref ulong oldId, in T next, ulong nextId, bool drawn, PrimitiveKind kind, int index, int sortedSlot, T[] sorted, ulong[] sortedIds,
        uint delta, ref PatchClip clip, Scene scene, PatchDamage? damage)
        where T : struct, IScenePrimitive
    {
        // Not readonly references: members of a generic struct called through one copy the whole struct each time.
        ref T now = ref Unsafe.AsRef(in next);
        if (clip.Old == uint.MaxValue)
        {
            // The clip the range was entered under: the same rectangle in both, and never written (it is not the range's).
            uint entry = old.ClipIndex;
            if (entry >= (uint)scene._clipCount)
                return scene.Refuse("entry clip out of range");
            clip.Old = entry;
            clip.OldBounds = scene._clips[entry].Bounds;
            if (clip.OldBounds != clip.NewBounds)
                return scene.Refuse("another entry clip");
        }

        if (unchecked(now.SortOrder + delta) != old.SortOrder)
            return scene.Refuse("another order");
        if (now.SortLayer != old.SortLayer || old.ClipIndex != clip.Old || now.ClipIndex != clip.New)
            return scene.Refuse("another layer or clip");
        if (now.SampledTexture != old.SampledTexture)
            return scene.Refuse("another texture");

        if (damage is null)
            return true;
        if (drawn)
        {
            if (oldId != nextId || old.Anchor != now.Anchor || clip.Changed)
            {
                damage.Add(old.DrawnBounds.Intersect(clip.OldBounds));
                damage.Add(now.DrawnBounds.Intersect(clip.NewBounds));
            }

            if (now.SampledTexture == PathFill.SeveralTextures)
            {
                foreach (ref readonly PathPaint paint in scene.PaintsOf(Unsafe.As<T, PathFill>(ref now)))
                {
                    if (paint.Kind == PathPaintKind.Image)
                        damage.AddSample(paint.Texture, PathFill.WholeTexture, now.DrawnBounds.Intersect(clip.NewBounds));
                }
            }
            else if (now.SampledTexture.Value != 0)
            {
                damage.AddSample(now.SampledTexture, now.SampledSource, now.DrawnBounds.Intersect(clip.NewBounds));
            }
        }

        T item = now;
        item.Place(old.SortOrder, old.SortLayer, old.ClipIndex);
        old = item;
        oldId = nextId;
        if (sortedSlot >= 0)
        {
            sorted[sortedSlot] = item;
            sortedIds[sortedSlot] = nextId;
        }

        if (drawn)
            scene.MarkPatched((int)kind, sortedSlot >= 0 ? sortedSlot : index);

        return true;
    }

    /// <summary>Whether two summaries place the same in the space around them: the same entries, bounds and flags.</summary>
    private bool SameSummary(in SummaryRecord a, Scene bScene, in SummaryRecord b)
    {
        if (a.Count != b.Count || a.SelfOverlap != b.SelfOverlap || a.Bounds != b.Bounds || a.HasLayers != b.HasLayers || a.Vanished != b.Vanished)
            return false;
        ReadOnlySpan<SummaryEntry> x = _summaryEntries.AsSpan(a.Start, a.Count);
        ReadOnlySpan<SummaryEntry> y = bScene._summaryEntries.AsSpan(b.Start, b.Count);
        for (int i = 0; i < x.Length; i++)
        {
            if (x[i].Box != y[i].Box || x[i].MinOrder != y[i].MinOrder || x[i].MinRank != y[i].MinRank || x[i].MaxKey != y[i].MaxKey)
                return false;
        }

        return true;
    }
}
