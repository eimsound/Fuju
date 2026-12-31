namespace Fuju.Graphics;

/// <summary>
/// What a node's last paint left with the paint target of its window, kept in the node and read by that target alone. In
/// a scene window: the range of operations in the scene's record, where it was painted, and the versions that tell
/// whether that range is still the one its parent's range contains. In a window that paints into a sink only the versions
/// are used, as the remarks on them say.
/// </summary>
internal struct PaintRecord
{
    // First, beside what replaying reads: what every frame that enters the node reads and writes (ScenePaintTarget.NoteEntry).

    /// <summary>A fingerprint of <see cref="Entry"/> and the theme then, which a frame compares instead of them.</summary>
    public ulong EntryKey;

    /// <summary>The frame the node was last entered in; zero if never.</summary>
    public uint EntryFrame;

    /// <summary>The frame in which what the node was entered with last differed from the time before.</summary>
    public uint ChangedAt;

    /// <summary>The first operation, relative to the first of the parent's range (for the root, of the record).</summary>
    public int Start;

    /// <summary>The number of operations.</summary>
    public int Count;

    /// <summary>The version of this recording; zero if the node was never painted.</summary>
    /// <remarks>In a window that paints into a sink, the number of the node's last painting into it (see <c>SinkPaintTarget.Images.cs</c>).</remarks>
    public ulong Version;

    /// <summary>The parent's version when this range was recorded or replayed into the parent's range.</summary>
    /// <remarks>In a window that paints into a sink, the number of the painting that last painted or retained the node.</remarks>
    public ulong ParentVersion;

    /// <summary>The node's position in its parent then.</summary>
    public Point Position;

    /// <summary>The whole device pixels of the node's origin then, relative to those of its parent's.</summary>
    public float RelIx;

    /// <inheritdoc cref="RelIx"/>
    public float RelIy;

    /// <summary>The fraction of a device pixel of the node's origin then.</summary>
    public float Fx;

    /// <inheritdoc cref="Fx"/>
    public float Fy;

    /// <summary>The clip around the node then, in device pixels.</summary>
    public Rect Clip;

    /// <summary>Whether a clip that left nothing visible made part of the subtree skip painting.</summary>
    public bool Incomplete;

    /// <summary>Whether the range pushes clips, which may leave nothing visible once it moves.</summary>
    public bool HasClips;

    /// <summary>The painted scale the range was recorded at.</summary>
    public float K;

    /// <summary>
    /// Whether the range was left out of the scene because nothing of it could be seen (<see cref="Count"/> is zero); the
    /// node then paints or replays only once <see cref="DroppedBox"/> meets the clip.
    /// </summary>
    public bool Dropped;

    /// <summary>For a dropped range, the bounding box of what it places, on whole pixels, relative to the node's whole-pixel origin.</summary>
    public Rect DroppedBox;

    // What the node was last entered with by its parent's paint (ScenePaintTarget.NoteEntry): a patched frame paints the node
    // again from it alone (ScenePaintTarget.Patch.cs). Written only when it changes.

    /// <summary>What the node was entered with, but the theme, which the node keeps (it is a reference, and this is plain data).</summary>
    public PaintEntry Entry;
}

/// <summary>
/// What a node is entered with by its parent's paint, but its position and the theme: the transform before its position,
/// the clip around it, the origin of its parent's range, the open layers, and what it inherits. Plain data, as small as it
/// can be, since every node keeps one.
/// </summary>
[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
internal struct PaintEntry
{
    /// <summary>The odd number the position's bits are multiplied by in a node's fingerprint (see <see cref="ContextKey"/>).</summary>
    public const ulong PositionFactor = 0xD6E8FEB86659FD93UL;

    public float X;
    public float Y;
    public float K;
    public float Ix;
    public float Fx;
    public float Iy;
    public float Fy;
    public Rect Clip;

    /// <summary>The whole device pixels of the origin of the parent's range, which <see cref="PaintRecord.RelIx"/> is relative to.</summary>
    public float ParentIx;

    /// <inheritdoc cref="ParentIx"/>
    public float ParentIy;

    public Color Foreground;

    // Bit 0: subpixel; bit 1: a foreground is inherited; bit 2: reduced transparency; bits 3 to 15: the layers open; from bit 16: the disabled ancestors.
    private int _flags;

    public readonly bool Subpixel => (_flags & 1) != 0;

    public readonly bool HasForeground => (_flags & 2) != 0;

    public readonly bool ReducesTransparency => (_flags & 4) != 0;

    public readonly int LayerDepth => (_flags >> 3) & 0x1FFF;

    public readonly int DisabledDepth => _flags >>> 16;

    /// <summary>Sets the flags; depths beyond what they hold are kept at their largest (still not zero).</summary>
    public void SetFlags(bool subpixel, bool hasForeground, bool reducesTransparency, int layerDepth, int disabledDepth) =>
        _flags = (subpixel ? 1 : 0) | (hasForeground ? 2 : 0) | (reducesTransparency ? 4 : 0) | (Math.Min(layerDepth, 0x1FFF) << 3) | (Math.Min(disabledDepth, 0x7FFF) << 16);

    /// <summary>
    /// A fingerprint of the entry and of the theme's number: each pair of fields as 64 bits times an odd number of its own,
    /// summed. A change of any one field changes it (multiplying by an odd number is a bijection), and the products are
    /// independent, so it takes a few cycles. A node's own fingerprint adds its position's bits times
    /// <see cref="PositionFactor"/>. That two entries apart have the same is as unlikely as for any 64-bit hash.
    /// </summary>
    public readonly ulong ContextKey(int theme) => unchecked(
        (Pair(X, Y) * 0x9E3779B97F4A7C15UL) +
        (Pair(K, Ix) * 0xC2B2AE3D27D4EB4FUL) +
        (Pair(Fx, Iy) * 0x165667B19E3779F9UL) +
        (Pair(Fy, Clip.X) * 0xFF51AFD7ED558CCDUL) +
        (Pair(Clip.Y, Clip.Width) * 0xC4CEB9FE1A85EC53UL) +
        (Pair(Clip.Height, ParentIx) * 0x94D049BB133111EBUL) +
        (Pair(ParentIy, Foreground.R) * 0xBF58476D1CE4E5B9UL) +
        (Pair(Foreground.G, Foreground.B) * 0x2545F4914F6CDD1DUL) +
        (Pair(Foreground.A, 0) * 0x9FB21C651E98DF25UL) +
        (((uint)_flags | ((ulong)(uint)theme << 32)) * 0xD1B54A32D192ED03UL));

    /// <summary>Two floats' bits as one 64-bit number.</summary>
    public static ulong Pair(float a, float b) => BitConverter.SingleToUInt32Bits(a) | ((ulong)BitConverter.SingleToUInt32Bits(b) << 32);
}
