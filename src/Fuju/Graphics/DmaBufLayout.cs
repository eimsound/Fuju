using System.Runtime.CompilerServices;

namespace Fuju.Graphics;

/// <summary>One plane of a Linux DMA-BUF surface: the buffer it lies in, and where its rows are.</summary>
public readonly struct DmaBufPlane : IEquatable<DmaBufPlane>
{
    /// <summary>Creates a plane.</summary>
    /// <param name="fileDescriptor">The DMA-BUF's file descriptor, which stays the caller's. The planes of a surface may share one.</param>
    /// <param name="offset">Bytes from the start of the buffer to the plane.</param>
    /// <param name="stride">Bytes from one row to the next (for a tiled layout, what the producer states as the plane's pitch).</param>
    public DmaBufPlane(int fileDescriptor, int offset, int stride)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(fileDescriptor);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(stride);
        FileDescriptor = fileDescriptor;
        Offset = offset;
        Stride = stride;
    }

    /// <summary>The DMA-BUF's file descriptor.</summary>
    public int FileDescriptor { get; }

    /// <summary>Bytes from the start of the buffer to the plane.</summary>
    public int Offset { get; }

    /// <summary>Bytes from one row to the next.</summary>
    public int Stride { get; }

    /// <inheritdoc/>
    public bool Equals(DmaBufPlane other) => FileDescriptor == other.FileDescriptor && Offset == other.Offset && Stride == other.Stride;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is DmaBufPlane other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(FileDescriptor, Offset, Stride);

    /// <summary>Checks whether two planes are equal.</summary>
    public static bool operator ==(DmaBufPlane left, DmaBufPlane right) => left.Equals(right);

    /// <summary>Checks whether two planes differ.</summary>
    public static bool operator !=(DmaBufPlane left, DmaBufPlane right) => !left.Equals(right);
}

/// <summary>
/// How a surface lies in Linux DMA-BUFs (<see cref="ExternalTextureKind.DmaBuf"/>): its DRM format modifier and its planes,
/// as PipeWire, V4L2, VA-API or GBM state them.
/// </summary>
public readonly struct DmaBufLayout : IEquatable<DmaBufLayout>
{
    /// <summary>The most planes a surface has.</summary>
    public const int MaxPlanes = 4;

    /// <summary>The modifier of rows one after another (<c>DRM_FORMAT_MOD_LINEAR</c>), as a camera or the CPU writes them.</summary>
    public const ulong LinearModifier = 0;

    private readonly PlaneArray _planes;

    /// <summary>Creates a layout.</summary>
    /// <param name="modifier">
    /// The DRM format modifier, one of those <see cref="AppWindow.GetDmaBufModifiers"/> lists for the surface's format.
    /// <c>DRM_FORMAT_MOD_INVALID</c>, a layout only the producer's driver knows, is none of them.
    /// </param>
    /// <param name="planes">
    /// The planes, one to four, in the order the producer states them: one for a packed format (followed by those a
    /// compressed modifier adds), and the luma plane then the chroma plane for <see cref="ExternalTexturePixelFormat.Nv12"/>.
    /// </param>
    public DmaBufLayout(ulong modifier, params ReadOnlySpan<DmaBufPlane> planes)
    {
        if (planes.Length is < 1 or > MaxPlanes)
            throw new ArgumentException("A DMA-BUF surface has one to four planes.", nameof(planes));
        Modifier = modifier;
        PlaneCount = planes.Length;
        planes.CopyTo(_planes);
    }

    /// <summary>The DRM format modifier.</summary>
    public ulong Modifier { get; }

    /// <summary>The number of planes; 0 for a default value, which describes no surface.</summary>
    public int PlaneCount { get; }

    /// <summary>A plane.</summary>
    /// <param name="index">From 0 to <see cref="PlaneCount"/> - 1.</param>
    public DmaBufPlane this[int index]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, PlaneCount);
            return _planes[index];
        }
    }

    /// <inheritdoc/>
    public bool Equals(DmaBufLayout other) =>
        Modifier == other.Modifier && PlaneCount == other.PlaneCount && ((ReadOnlySpan<DmaBufPlane>)_planes).SequenceEqual(other._planes);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is DmaBufLayout other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Modifier, PlaneCount, _planes[0], _planes[1], _planes[2], _planes[3]);

    /// <summary>Checks whether two layouts are equal.</summary>
    public static bool operator ==(DmaBufLayout left, DmaBufLayout right) => left.Equals(right);

    /// <summary>Checks whether two layouts differ.</summary>
    public static bool operator !=(DmaBufLayout left, DmaBufLayout right) => !left.Equals(right);

    [InlineArray(MaxPlanes)]
    private struct PlaneArray
    {
        private DmaBufPlane _first;
    }
}
