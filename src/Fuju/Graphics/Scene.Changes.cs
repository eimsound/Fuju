namespace Fuju.Graphics;

/// <summary>What patched frames wrote in the arrays a renderer reads, so that it copies only that to the GPU.</summary>
public sealed partial class Scene
{
    // As many patches back as a renderer's buffer may lag: more than the frames any renderer has in flight.
    private const int KeptPatches = 8;
    private const int ArrayCount = 8; // The seven primitive kinds, by PrimitiveKind, and the clips.
    private const int ClipArray = 7;

    private static long s_lastVersion;

    // Of each of the last patches, the version it changed, and a mask of the parts it wrote of each array (SceneRanges).
    private readonly long[] _patchedVersions = new long[KeptPatches];
    private readonly ulong[] _patchedParts = new ulong[KeptPatches * ArrayCount];
    private int _patchCount;
    private long _version;

    /// <summary>
    /// The number of what the scene holds: given by <see cref="Finish"/>, another after each frame that changes the finished
    /// scene in place, and never the same for two scenes or two contents. Zero until the scene is finished.
    /// </summary>
    /// <remarks>
    /// A renderer remembers it for each buffer it copies the scene into, and asks <see cref="GetChanges"/> and
    /// <see cref="GetClipChanges"/> what to copy there the next time.
    /// </remarks>
    public long Version => _finished ? _version : 0;

    /// <summary>
    /// The ranges of the array of a kind (<see cref="Quads"/> and so on) to copy into a buffer that holds the array as it was
    /// at <paramref name="version"/>, for it to hold the array as it is: none if nothing changed, and all of the array if that
    /// version is another scene's or too old.
    /// </summary>
    /// <param name="version">The <see cref="Version"/> the buffer holds; zero if it holds none.</param>
    /// <param name="kind">The kind.</param>
    public SceneRanges GetChanges(long version, PrimitiveKind kind) => ChangesOf(version, (int)kind, CountOf((int)kind));

    /// <summary>The ranges of <see cref="Clips"/> to copy into a buffer, as <see cref="GetChanges"/> gives those of a kind.</summary>
    /// <param name="version">The <see cref="Version"/> the buffer holds; zero if it holds none.</param>
    public SceneRanges GetClipChanges(long version) => ChangesOf(version, ClipArray, _clipCount);

    private SceneRanges ChangesOf(long version, int array, int count)
    {
        if (!_finished || version == 0)
            return SceneRanges.All(count);
        if (version == _version)
            return default;

        ulong parts = 0;
        for (int i = _patchCount - 1; i >= 0 && i >= _patchCount - KeptPatches; i--)
        {
            int patch = i % KeptPatches;
            parts |= _patchedParts[patch * ArrayCount + array];
            if (_patchedVersions[patch] == version)
                return new SceneRanges(count, parts);
        }

        return SceneRanges.All(count);
    }

    private int CountOf(int array) => array switch
    {
        (int)PrimitiveKind.Quad => _quadCount,
        (int)PrimitiveKind.MonoSprite => _spriteCount,
        (int)PrimitiveKind.Shadow => _shadowCount,
        (int)PrimitiveKind.Underline => _underlineCount,
        (int)PrimitiveKind.PolySprite => _polySpriteCount,
        (int)PrimitiveKind.Layer => _compositeCount,
        (int)PrimitiveKind.Path => _pathCount,
        ClipArray => _clipCount,
        _ => throw new ArgumentOutOfRangeException(nameof(array)),
    };

    /// <summary>Gives the scene just finished its version, with no patches.</summary>
    private void BeginVersions()
    {
        _version = Interlocked.Increment(ref s_lastVersion);
        _patchCount = 0;
    }

    /// <summary>Called before the writes of a patched frame, all of which make one version.</summary>
    internal void BeginPatch()
    {
        int patch = _patchCount % KeptPatches;
        _patchedVersions[patch] = _version;
        _patchedParts.AsSpan(patch * ArrayCount, ArrayCount).Clear();
        // The ring's place is the count's remainder; kept small, a scene may be patched without end.
        _patchCount = _patchCount == 2 * KeptPatches - 1 ? KeptPatches : _patchCount + 1;
        _version = Interlocked.Increment(ref s_lastVersion);
    }

    /// <summary>Records that the patch being written changes an element of an array as the renderer reads it.</summary>
    private void MarkPatched(int array, int index) =>
        _patchedParts[(_patchCount - 1) % KeptPatches * ArrayCount + array] |= SceneRanges.PartOf(index, CountOf(array));
}
