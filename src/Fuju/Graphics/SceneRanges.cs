using System.Numerics;

namespace Fuju.Graphics;

/// <summary>
/// The parts of one of a <see cref="Scene"/>'s arrays that a renderer copies to the GPU: ranges of elements in ascending
/// order, none empty and none touching another. <see cref="Scene.GetChanges"/> says when it is all of the array.
/// </summary>
/// <remarks>
/// An array is divided into at most 64 parts of equal size (one element each up to 64 elements), and a range covers whole
/// parts, so it may hold elements that did not change.
/// </remarks>
public readonly struct SceneRanges
{
    private readonly ulong _parts;
    private readonly int _count;

    internal SceneRanges(int count, ulong parts)
    {
        _count = count;
        _parts = parts;
    }

    /// <summary>Whether there is nothing to copy.</summary>
    public bool IsEmpty => _parts == 0 || _count == 0;

    /// <summary>All of an array.</summary>
    /// <param name="count">The number of elements of the array.</param>
    public static SceneRanges All(int count) => new(count, ulong.MaxValue);

    /// <summary>Enumerates the ranges, each the index of its first element and the number of its elements.</summary>
    public Enumerator GetEnumerator() => new(_count, _parts);

    /// <summary>The bit of the part that holds an element of an array of <paramref name="count"/>.</summary>
    internal static ulong PartOf(int index, int count) => 1UL << (index >> Shift(count));

    /// <summary>The base two logarithm of the size of a part: the smallest of which 64 cover the array.</summary>
    private static int Shift(int count) => count <= 64 ? 0 : BitOperations.Log2((uint)(count - 1) >> 6) + 1;

    /// <summary>Enumerates <see cref="SceneRanges"/>.</summary>
    public struct Enumerator
    {
        private readonly int _count;
        private readonly int _shift;
        private ulong _left;

        internal Enumerator(int count, ulong parts)
        {
            _count = count;
            _shift = Shift(count);
            int used = (int)(((long)count + (1 << _shift) - 1) >> _shift);
            _left = used >= 64 ? parts : parts & ((1UL << used) - 1);
            Current = default;
        }

        /// <summary>The current range.</summary>
        public (int Start, int Count) Current { get; private set; }

        /// <summary>Moves to the next range; false after the last.</summary>
        public bool MoveNext()
        {
            if (_left == 0)
                return false;
            int first = BitOperations.TrailingZeroCount(_left);
            int length = BitOperations.TrailingZeroCount(~(_left >> first));
            int end = first + length;
            _left = end >= 64 ? 0 : _left & (ulong.MaxValue << end);
            int start = first << _shift;
            Current = (start, Math.Min(_count, end << _shift) - start);
            return true;
        }
    }
}
