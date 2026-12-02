using System.Runtime.CompilerServices;

namespace Fuju.Typography.Unicode;

/// <summary>The Unicode Bidirectional Algorithm (UAX #9): embedding levels for a paragraph, and visual order for a line.</summary>
/// <remarks>
/// <para>
/// Implements UAX #9 of Unicode <see cref="UnicodeProperties.Version"/> through rule L2, verified against
/// <c>BidiTest.txt</c> and <c>BidiCharacterTest.txt</c>: paragraph level (P2, P3), explicit embeddings, overrides
/// and isolates up to depth <see cref="MaxDepth"/> (X1 to X10), weak types (W1 to W7), paired brackets (N0, with
/// the canonical equivalents of U+2329 and U+232A), neutrals (N1, N2), implicit levels (I1, I2), and per line the
/// reset of trailing white space (L1) and reordering (L2). Mirroring (L4) is a lookup the shaper applies to
/// characters at odd levels: <see cref="UnicodeProperties.GetBidiMirroringGlyph"/>. L3 (combining marks in
/// right-to-left runs) is left to the shaper, as the annex allows.
/// </para>
/// <para>Usage by a layout engine:</para>
/// <list type="number">
/// <item><see cref="ResolveParagraph"/> resolves the levels of one paragraph into a buffer the caller owns. Call it
/// again on the rest of the text for the next paragraph.</item>
/// <item>After line breaking, <see cref="ResolveLineLevels"/> applies L1 to the levels of each line, and
/// <see cref="GetVisualRuns"/> orders the line's level runs for display.</item>
/// </list>
/// <para>
/// Positions are UTF-16 code units; both halves of a surrogate pair always get the same level. Characters that
/// rule X9 removes (embedding and override controls, Bidi_Class BN) take the level of the character before them,
/// or the paragraph level at its start.
/// </para>
/// <para>
/// An instance owns scratch buffers that grow to the longest paragraph seen; once they have grown, resolving does
/// not allocate. Not thread-safe; the static members are.
/// </para>
/// </remarks>
public sealed class BidiResolver
{
    /// <summary>The deepest explicit embedding level (max_depth in UAX #9).</summary>
    public const int MaxDepth = 125;

    private const byte L = (byte)BidiClass.LeftToRight, R = (byte)BidiClass.RightToLeft, AL = (byte)BidiClass.ArabicLetter;
    private const byte EN = (byte)BidiClass.EuropeanNumber, ES = (byte)BidiClass.EuropeanSeparator, ET = (byte)BidiClass.EuropeanTerminator;
    private const byte AN = (byte)BidiClass.ArabicNumber, CS = (byte)BidiClass.CommonSeparator, NSM = (byte)BidiClass.NonspacingMark;
    private const byte BN = (byte)BidiClass.BoundaryNeutral, B = (byte)BidiClass.ParagraphSeparator, S = (byte)BidiClass.SegmentSeparator;
    private const byte WS = (byte)BidiClass.WhiteSpace, ON = (byte)BidiClass.OtherNeutral;
    private const byte LRE = (byte)BidiClass.LeftToRightEmbedding, LRO = (byte)BidiClass.LeftToRightOverride;
    private const byte RLE = (byte)BidiClass.RightToLeftEmbedding, RLO = (byte)BidiClass.RightToLeftOverride;
    private const byte PDF = (byte)BidiClass.PopDirectionalFormat, LRI = (byte)BidiClass.LeftToRightIsolate;
    private const byte RLI = (byte)BidiClass.RightToLeftIsolate, FSI = (byte)BidiClass.FirstStrongIsolate, PDI = (byte)BidiClass.PopDirectionalIsolate;

    /// <summary>The working type of the second code unit of a surrogate pair: ignored like BN, then given its first unit's level.</summary>
    private const byte Continuation = 0xFE;

    private const byte NoOverride = 0xFF;
    private const int BracketStackSize = 63;   // BD16
    private const int OpeningFlag = 1 << 30;

    // Per code unit of the paragraph.
    private byte[] _classes = [];       // original Bidi_Class
    private byte[] _types = [];         // current type
    private int[] _brackets = [];       // 0, a closing bracket (its normalised code point), or an opening one (OpeningFlag | its normalised pair)
    private int[] _matching = [];       // BD9: for an isolate initiator its matching PDI, for a PDI its initiator, otherwise -1
    private int[] _runOfIndex = [];     // for the first character of a level run, the run's number
    private byte[] _explicit = [];      // the levels after X1 to X8, which sos and eos are computed from

    // Per level run.
    private int[] _runFirst = [];
    private int[] _runLast = [];
    private bool[] _runUsed = [];

    // Per position in the isolating run sequence being resolved.
    private int[] _sequence = [];
    private byte[] _sequenceTypes = [];
    private byte[] _sequenceInitial = [];
    private int[] _closerOf = [];

    // BD9 and BD16 stacks.
    private int[] _stack = [];
    private readonly int[] _bracketStackClosing = new int[BracketStackSize];
    private readonly int[] _bracketStackPosition = new int[BracketStackSize];

    // X1 to X8 directional status stack.
    private readonly byte[] _statusLevel = new byte[MaxDepth + 2];
    private readonly byte[] _statusOverride = new byte[MaxDepth + 2];
    private readonly bool[] _statusIsolate = new bool[MaxDepth + 2];

    /// <summary>
    /// Resolves the embedding levels of the first paragraph of <paramref name="text"/>: the text up to and including
    /// the first paragraph separator (Bidi_Class B; CR LF counts as one), or all of it.
    /// </summary>
    /// <param name="text">The text; only its first paragraph is resolved.</param>
    /// <param name="direction">How the paragraph's base direction is chosen.</param>
    /// <param name="levels">Receives the level of each code unit of the paragraph; at least as long as the paragraph.</param>
    /// <returns>The paragraph's length and embedding level. Levels past its length are not written.</returns>
    public BidiParagraph ResolveParagraph(ReadOnlySpan<char> text, BidiParagraphDirection direction, Span<byte> levels)
    {
        int length = 0;
        while (length < text.Length)
        {
            int codePoint = CodePoints.DecodeAt(text, length, out int size);
            length += size;
            if (UnicodeProperties.GetBidiClass(codePoint) == BidiClass.ParagraphSeparator)
            {
                if (codePoint == '\r' && length < text.Length && text[length] == '\n')
                {
                    length++;
                }

                break;
            }
        }

        CheckLevels(levels, length);
        EnsureCapacity(length);
        for (int i = 0; i < length;)
        {
            int codePoint = CodePoints.DecodeAt(text, i, out int size);
            byte cls = (byte)UnicodeProperties.GetBidiClass(codePoint);
            _classes[i] = cls;
            _types[i] = cls;
            _brackets[i] = 0;
            if (cls == ON)
            {
                int bracket = UnicodeProperties.FindBracket(codePoint);
                if (bracket >= 0)
                {
                    uint pair = PackedData.Read32(BidiPairTables.BracketPairs, bracket);
                    _brackets[i] = (pair & 0x10000) != 0
                        ? OpeningFlag | ScriptRunEnumerator.NormalizeBracket((int)(pair & 0xFFFF))
                        : ScriptRunEnumerator.NormalizeBracket(codePoint);
                }
            }

            if (size == 2)
            {
                _classes[i + 1] = Continuation;
                _types[i + 1] = Continuation;
                _brackets[i + 1] = 0;
            }

            i += size;
        }

        byte level = Resolve(length, direction, levels);
        return new BidiParagraph(length, level);
    }

    /// <summary>Resolves a paragraph given as Bidi_Class values with no paired brackets, as <c>BidiTest.txt</c> describes its cases.</summary>
    internal BidiParagraph ResolveParagraphOfClasses(ReadOnlySpan<BidiClass> classes, BidiParagraphDirection direction, Span<byte> levels)
    {
        int length = classes.IndexOf(BidiClass.ParagraphSeparator) + 1;
        if (length == 0)
        {
            length = classes.Length;
        }

        CheckLevels(levels, length);
        EnsureCapacity(length);
        for (int i = 0; i < length; i++)
        {
            _classes[i] = (byte)classes[i];
            _types[i] = (byte)classes[i];
            _brackets[i] = 0;
        }

        byte level = Resolve(length, direction, levels);
        return new BidiParagraph(length, level);
    }

    /// <summary>
    /// Applies rule L1 to one line: segment and paragraph separators, the white space and isolate controls before
    /// them, and those at the end of the line get the paragraph level. Other levels are copied.
    /// </summary>
    /// <param name="line">The text of the line.</param>
    /// <param name="levels">The levels <see cref="ResolveParagraph"/> gave the line's code units.</param>
    /// <param name="paragraphLevel">The paragraph embedding level.</param>
    /// <param name="lineLevels">Receives the line's levels; may be the same memory as <paramref name="levels"/>.</param>
    public static void ResolveLineLevels(ReadOnlySpan<char> line, ReadOnlySpan<byte> levels, byte paragraphLevel, Span<byte> lineLevels)
    {
        CheckLineBuffers(line.Length, levels, lineLevels);
        levels[..line.Length].CopyTo(lineLevels);
        int trailing = -1;
        for (int i = 0; i < line.Length;)
        {
            var cls = (byte)UnicodeProperties.GetBidiClass(CodePoints.DecodeAt(line, i, out int size));
            trailing = ApplyLineRule(cls, i, size, trailing, paragraphLevel, lineLevels);
            i += size;
        }

        if (trailing >= 0)
        {
            lineLevels[trailing..line.Length].Fill(paragraphLevel);
        }
    }

    /// <summary>Rule L1 for a line given as Bidi_Class values.</summary>
    internal static void ResolveLineLevelsOfClasses(ReadOnlySpan<BidiClass> line, ReadOnlySpan<byte> levels, byte paragraphLevel, Span<byte> lineLevels)
    {
        CheckLineBuffers(line.Length, levels, lineLevels);
        levels[..line.Length].CopyTo(lineLevels);
        int trailing = -1;
        for (int i = 0; i < line.Length; i++)
        {
            trailing = ApplyLineRule((byte)line[i], i, 1, trailing, paragraphLevel, lineLevels);
        }

        if (trailing >= 0)
        {
            lineLevels[trailing..line.Length].Fill(paragraphLevel);
        }
    }

    /// <summary>
    /// Rule L2: orders the level runs of a line for display. Each run is a maximal stretch of one level; the runs are
    /// written left to right, and a right-to-left run's characters are displayed from its end to its start.
    /// </summary>
    /// <param name="lineLevels">The line's levels after L1 (<see cref="ResolveLineLevels"/>).</param>
    /// <param name="runs">Receives the runs; <c>lineLevels.Length</c> entries are always enough.</param>
    /// <returns>The number of runs written.</returns>
    public static int GetVisualRuns(ReadOnlySpan<byte> lineLevels, Span<BidiRun> runs)
    {
        int count = 0;
        byte highest = 0, lowestOdd = byte.MaxValue;
        for (int i = 0; i < lineLevels.Length;)
        {
            byte level = lineLevels[i];
            int end = i + 1;
            while (end < lineLevels.Length && lineLevels[end] == level)
            {
                end++;
            }

            if (count == runs.Length)
            {
                throw new ArgumentException("The run buffer is too short; lineLevels.Length entries are always enough.", nameof(runs));
            }

            runs[count++] = new BidiRun(i, end - i, level);
            highest = Math.Max(highest, level);
            if ((level & 1) != 0)
            {
                lowestOdd = Math.Min(lowestOdd, level);
            }

            i = end;
        }

        for (int level = highest; level >= lowestOdd; level--)
        {
            for (int i = 0; i < count;)
            {
                if (runs[i].Level < level)
                {
                    i++;
                    continue;
                }

                int end = i + 1;
                while (end < count && runs[end].Level >= level)
                {
                    end++;
                }

                runs[i..end].Reverse();
                i = end;
            }
        }

        return count;
    }

    /// <summary>Rule L2 per position: writes, left to right, the logical index of each position of a line.</summary>
    internal static void GetVisualOrder(ReadOnlySpan<byte> lineLevels, Span<int> order)
    {
        byte highest = 0, lowestOdd = byte.MaxValue;
        for (int i = 0; i < lineLevels.Length; i++)
        {
            order[i] = i;
            highest = Math.Max(highest, lineLevels[i]);
            if ((lineLevels[i] & 1) != 0)
            {
                lowestOdd = Math.Min(lowestOdd, lineLevels[i]);
            }
        }

        for (int level = highest; level >= lowestOdd; level--)
        {
            for (int i = 0; i < lineLevels.Length;)
            {
                if (lineLevels[order[i]] < level)
                {
                    i++;
                    continue;
                }

                int end = i + 1;
                while (end < lineLevels.Length && lineLevels[order[end]] >= level)
                {
                    end++;
                }

                order[i..end].Reverse();
                i = end;
            }
        }
    }

    private static int ApplyLineRule(byte cls, int index, int size, int trailing, byte paragraphLevel, Span<byte> lineLevels)
    {
        switch (cls)
        {
            case S or B:
                int start = trailing >= 0 ? trailing : index;
                lineLevels[start..(index + size)].Fill(paragraphLevel);
                return -1;
            case WS or FSI or LRI or RLI or PDI or BN or LRE or RLE or LRO or RLO or PDF:
                return trailing >= 0 ? trailing : index;
            default:
                return -1;
        }
    }

    private static void CheckLevels(Span<byte> levels, int length)
    {
        if (levels.Length < length)
        {
            throw new ArgumentException("The level buffer is shorter than the paragraph.", nameof(levels));
        }
    }

    private static void CheckLineBuffers(int length, ReadOnlySpan<byte> levels, Span<byte> lineLevels)
    {
        if (levels.Length < length || lineLevels.Length < length)
        {
            throw new ArgumentException("The level buffers must be at least as long as the line.");
        }
    }

    private void EnsureCapacity(int length)
    {
        if (_classes.Length >= length)
        {
            return;
        }

        int size = Math.Max(length, Math.Max(64, _classes.Length * 2));
        _classes = new byte[size];
        _types = new byte[size];
        _brackets = new int[size];
        _matching = new int[size];
        _runOfIndex = new int[size];
        _explicit = new byte[size];
        _runFirst = new int[size];
        _runLast = new int[size];
        _runUsed = new bool[size];
        _sequence = new int[size];
        _sequenceTypes = new byte[size];
        _sequenceInitial = new byte[size];
        _closerOf = new int[size];
        _stack = new int[size];
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsRemoved(byte type) => type is BN or Continuation;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsIsolateInitiator(byte type) => type is LRI or RLI or FSI;

    /// <summary>Runs the algorithm on <c>_classes[0..length)</c>, writing <paramref name="levels"/>.</summary>
    private byte Resolve(int length, BidiParagraphDirection direction, Span<byte> levels)
    {
        MatchIsolates(length);
        byte paragraphLevel = direction switch
        {
            BidiParagraphDirection.LeftToRight => 0,
            BidiParagraphDirection.RightToLeft => 1,
            _ => FirstStrong(0, length) == 1 ? (byte)1 : (byte)0,
        };

        if (length == 0)
        {
            return paragraphLevel;
        }

        ResolveExplicit(length, paragraphLevel, levels);
        levels[..length].CopyTo(_explicit);
        int runCount = FindLevelRuns(length, levels);
        for (int r = 0; r < runCount; r++)
        {
            _runUsed[r] = false;
        }

        for (int r = 0; r < runCount; r++)
        {
            if (_runUsed[r])
            {
                continue;
            }

            int count = 0;
            int run = r;
            while (true)
            {
                _runUsed[run] = true;
                for (int i = _runFirst[run]; i <= _runLast[run]; i++)
                {
                    if (!IsRemoved(_types[i]))
                    {
                        _sequence[count++] = i;
                    }
                }

                int last = _runLast[run];
                int pdi = IsIsolateInitiator(_classes[last]) ? _matching[last] : -1;
                if (pdi < 0)
                {
                    break;
                }

                int next = _runOfIndex[pdi];
                if (next < 0 || next >= runCount || _runFirst[next] != pdi || _runUsed[next])
                {
                    break;
                }

                run = next;
            }

            ResolveSequence(count, length, paragraphLevel, levels);
        }

        // Characters removed by X9 take the level of the character before them.
        for (int i = 0; i < length; i++)
        {
            if (IsRemoved(_types[i]))
            {
                levels[i] = i == 0 ? paragraphLevel : levels[i - 1];
            }
        }

        return paragraphLevel;
    }

    /// <summary>BD9: pairs isolate initiators with their matching PDIs.</summary>
    private void MatchIsolates(int length)
    {
        int depth = 0;
        for (int i = 0; i < length; i++)
        {
            _matching[i] = -1;
            byte cls = _classes[i];
            if (IsIsolateInitiator(cls))
            {
                _stack[depth++] = i;
            }
            else if (cls == PDI && depth > 0)
            {
                int initiator = _stack[--depth];
                _matching[initiator] = i;
                _matching[i] = initiator;
            }
        }
    }

    /// <summary>P2, P3: 0 if the first strong character in <c>[start, end)</c> outside isolates is L, 1 if R or AL, -1 if there is none.</summary>
    private int FirstStrong(int start, int end)
    {
        for (int i = start; i < end; i++)
        {
            byte cls = _classes[i];
            if (cls == L)
            {
                return 0;
            }

            if (cls is R or AL)
            {
                return 1;
            }

            if (IsIsolateInitiator(cls))
            {
                if (_matching[i] < 0)
                {
                    return -1;
                }

                i = _matching[i];
            }
        }

        return -1;
    }

    /// <summary>X1 to X9: explicit levels and directions; removed characters get type BN.</summary>
    private void ResolveExplicit(int length, byte paragraphLevel, Span<byte> levels)
    {
        int depth = 0;
        _statusLevel[0] = paragraphLevel;
        _statusOverride[0] = NoOverride;
        _statusIsolate[0] = false;
        depth = 1;
        int overflowIsolates = 0, overflowEmbeddings = 0, validIsolates = 0;

        for (int i = 0; i < length; i++)
        {
            byte cls = _classes[i];
            byte current = _statusLevel[depth - 1];
            switch (cls)
            {
                case RLE or LRE or RLO or LRO:
                {
                    int level = cls is RLE or RLO ? (current + 1) | 1 : (current + 2) & ~1;
                    if (level <= MaxDepth && overflowIsolates == 0 && overflowEmbeddings == 0)
                    {
                        _statusLevel[depth] = (byte)level;
                        _statusOverride[depth] = cls == RLO ? R : cls == LRO ? L : NoOverride;
                        _statusIsolate[depth] = false;
                        depth++;
                    }
                    else if (overflowIsolates == 0)
                    {
                        overflowEmbeddings++;
                    }

                    levels[i] = current;
                    _types[i] = BN;
                    break;
                }

                case RLI or LRI or FSI:
                {
                    levels[i] = current;
                    if (_statusOverride[depth - 1] != NoOverride)
                    {
                        _types[i] = _statusOverride[depth - 1];
                    }

                    bool rightToLeft = cls == RLI
                        || (cls == FSI && FirstStrong(i + 1, _matching[i] >= 0 ? _matching[i] : length) == 1);
                    int level = rightToLeft ? (current + 1) | 1 : (current + 2) & ~1;
                    if (level <= MaxDepth && overflowIsolates == 0 && overflowEmbeddings == 0)
                    {
                        validIsolates++;
                        _statusLevel[depth] = (byte)level;
                        _statusOverride[depth] = NoOverride;
                        _statusIsolate[depth] = true;
                        depth++;
                    }
                    else
                    {
                        overflowIsolates++;
                    }

                    break;
                }

                case PDI:
                {
                    if (overflowIsolates > 0)
                    {
                        overflowIsolates--;
                    }
                    else if (validIsolates > 0)
                    {
                        overflowEmbeddings = 0;
                        while (!_statusIsolate[depth - 1])
                        {
                            depth--;
                        }

                        depth--;
                        validIsolates--;
                    }

                    levels[i] = _statusLevel[depth - 1];
                    if (_statusOverride[depth - 1] != NoOverride)
                    {
                        _types[i] = _statusOverride[depth - 1];
                    }

                    break;
                }

                case PDF:
                {
                    if (overflowIsolates > 0)
                    {
                    }
                    else if (overflowEmbeddings > 0)
                    {
                        overflowEmbeddings--;
                    }
                    else if (!_statusIsolate[depth - 1] && depth >= 2)
                    {
                        depth--;
                    }

                    levels[i] = current;
                    _types[i] = BN;
                    break;
                }

                case B:
                    levels[i] = paragraphLevel;   // X8
                    break;

                case BN or Continuation:
                    levels[i] = current;
                    break;

                default:
                    levels[i] = current;
                    if (_statusOverride[depth - 1] != NoOverride)
                    {
                        _types[i] = _statusOverride[depth - 1];
                    }

                    break;
            }
        }
    }

    /// <summary>X10 (BD7): the level runs, ignoring removed characters.</summary>
    private int FindLevelRuns(int length, Span<byte> levels)
    {
        int count = 0;
        int previous = -1;
        for (int i = 0; i < length; i++)
        {
            if (IsRemoved(_types[i]))
            {
                continue;
            }

            if (levels[i] != previous)
            {
                _runFirst[count] = i;
                _runOfIndex[i] = count;
                count++;
                previous = levels[i];
            }
            else
            {
                _runOfIndex[i] = -1;
            }

            _runLast[count - 1] = i;
        }

        return count;
    }

    /// <summary>W1 to I2 on the isolating run sequence <c>_sequence[0..count)</c>.</summary>
    private void ResolveSequence(int count, int length, byte paragraphLevel, Span<byte> levels)
    {
        Span<int> sequence = _sequence.AsSpan(0, count);
        Span<byte> types = _sequenceTypes.AsSpan(0, count);
        Span<byte> initial = _sequenceInitial.AsSpan(0, count);
        for (int k = 0; k < count; k++)
        {
            types[k] = _types[sequence[k]];
        }

        types.CopyTo(initial);
        byte level = levels[sequence[0]];

        int before = sequence[0] - 1;
        while (before >= 0 && IsRemoved(_types[before]))
        {
            before--;
        }

        byte sos = (Math.Max(before >= 0 ? _explicit[before] : paragraphLevel, level) & 1) != 0 ? R : L;

        int lastIndex = sequence[count - 1];
        int afterLevel = paragraphLevel;
        if (!IsIsolateInitiator(types[count - 1]))
        {
            int after = lastIndex + 1;
            while (after < length && IsRemoved(_types[after]))
            {
                after++;
            }

            if (after < length)
            {
                afterLevel = _explicit[after];
            }
        }

        byte eos = (Math.Max(afterLevel, level) & 1) != 0 ? R : L;

        ResolveWeak(types, sos);
        ResolvePairedBrackets(sequence, types, initial, sos, level);
        ResolveNeutral(types, sos, eos, level);

        // I1, I2.
        for (int k = 0; k < count; k++)
        {
            byte t = types[k];
            int resolved = level;
            if ((level & 1) == 0)
            {
                resolved += t == R ? 1 : t is AN or EN ? 2 : 0;
            }
            else if (t is L or EN or AN)
            {
                resolved += 1;
            }

            levels[sequence[k]] = (byte)resolved;
        }
    }

    /// <summary>W1 to W7.</summary>
    private static void ResolveWeak(Span<byte> types, byte sos)
    {
        int count = types.Length;

        // W1: NSM takes the type of the previous character (ON after an isolate initiator or PDI).
        for (int k = 0; k < count; k++)
        {
            if (types[k] == NSM)
            {
                byte previous = k == 0 ? sos : types[k - 1];
                types[k] = previous is LRI or RLI or FSI or PDI ? ON : previous;
            }
        }

        // W2: EN after AL becomes AN. W3: AL becomes R.
        byte lastStrong = sos;
        for (int k = 0; k < count; k++)
        {
            byte t = types[k];
            if (t is L or R or AL)
            {
                lastStrong = t;
            }
            else if (t == EN && lastStrong == AL)
            {
                types[k] = AN;
            }
        }

        for (int k = 0; k < count; k++)
        {
            if (types[k] == AL)
            {
                types[k] = R;
            }
        }

        // W4: a single ES between ENs, or a single CS between numbers of the same type, takes their type.
        for (int k = 1; k < count - 1; k++)
        {
            byte t = types[k];
            if (t == ES && types[k - 1] == EN && types[k + 1] == EN)
            {
                types[k] = EN;
            }
            else if (t == CS)
            {
                byte previous = types[k - 1];
                if (previous is EN or AN && types[k + 1] == previous)
                {
                    types[k] = previous;
                }
            }
        }

        // W5: a sequence of ETs next to an EN becomes EN.
        for (int k = 0; k < count; k++)
        {
            if (types[k] != ET)
            {
                continue;
            }

            int end = k;
            while (end < count && types[end] == ET)
            {
                end++;
            }

            bool adjacent = (k > 0 && types[k - 1] == EN) || (end < count && types[end] == EN);
            if (adjacent)
            {
                types[k..end].Fill(EN);
            }

            k = end - 1;
        }

        // W6: remaining separators and terminators become ON.
        for (int k = 0; k < count; k++)
        {
            if (types[k] is ES or ET or CS)
            {
                types[k] = ON;
            }
        }

        // W7: EN after L (or sos L) becomes L.
        lastStrong = sos;
        for (int k = 0; k < count; k++)
        {
            byte t = types[k];
            if (t is L or R)
            {
                lastStrong = t;
            }
            else if (t == EN && lastStrong == L)
            {
                types[k] = L;
            }
        }
    }

    /// <summary>N0: paired brackets take the embedding direction, or the context's, as the strong types inside them say.</summary>
    private void ResolvePairedBrackets(ReadOnlySpan<int> sequence, Span<byte> types, ReadOnlySpan<byte> initial, byte sos, byte level)
    {
        int count = types.Length;

        // BD16: identify the pairs, recording each opener's closer.
        bool any = false;
        int depth = 0;
        for (int k = 0; k < count; k++)
        {
            _closerOf[k] = -1;
        }

        for (int k = 0; k < count; k++)
        {
            int bracket = _brackets[sequence[k]];
            if (bracket == 0 || types[k] != ON)
            {
                continue;
            }

            if ((bracket & OpeningFlag) != 0)
            {
                if (depth == BracketStackSize)
                {
                    break;   // BD16: stop processing the sequence
                }

                _bracketStackClosing[depth] = bracket & ~OpeningFlag;
                _bracketStackPosition[depth] = k;
                depth++;
            }
            else
            {
                for (int d = depth - 1; d >= 0; d--)
                {
                    if (_bracketStackClosing[d] == bracket)
                    {
                        _closerOf[_bracketStackPosition[d]] = k;
                        depth = d;
                        any = true;
                        break;
                    }
                }
            }
        }

        if (!any)
        {
            return;
        }

        byte embedding = (level & 1) != 0 ? R : L;
        for (int open = 0; open < count; open++)
        {
            int close = _closerOf[open];
            if (close < 0)
            {
                continue;
            }

            bool foundEmbedding = false, foundOpposite = false;
            for (int k = open + 1; k < close; k++)
            {
                byte strong = StrongForBrackets(types[k]);
                if (strong == embedding)
                {
                    foundEmbedding = true;
                    break;
                }

                if (strong != ON)
                {
                    foundOpposite = true;
                }
            }

            byte resolved;
            if (foundEmbedding)
            {
                resolved = embedding;
            }
            else if (foundOpposite)
            {
                byte context = sos;
                for (int k = open - 1; k >= 0; k--)
                {
                    byte strong = StrongForBrackets(types[k]);
                    if (strong != ON)
                    {
                        context = strong;
                        break;
                    }
                }

                resolved = context != embedding ? context : embedding;
            }
            else
            {
                continue;
            }

            SetBracket(types, initial, open, resolved);
            SetBracket(types, initial, close, resolved);
        }
    }

    /// <summary>Sets a bracket's type, and that of the nonspacing marks that originally followed it.</summary>
    private static void SetBracket(Span<byte> types, ReadOnlySpan<byte> initial, int position, byte type)
    {
        types[position] = type;
        for (int k = position + 1; k < types.Length && initial[k] == NSM; k++)
        {
            types[k] = type;
        }
    }

    /// <summary>The strong direction a type counts as inside and around brackets (EN and AN count as R), or ON.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static byte StrongForBrackets(byte type) => type switch
    {
        L => L,
        R or EN or AN => R,
        _ => ON,
    };

    /// <summary>N1, N2.</summary>
    private static void ResolveNeutral(Span<byte> types, byte sos, byte eos, byte level)
    {
        int count = types.Length;
        byte embedding = (level & 1) != 0 ? R : L;
        for (int k = 0; k < count; k++)
        {
            if (!IsNeutralOrIsolate(types[k]))
            {
                continue;
            }

            int end = k;
            while (end < count && IsNeutralOrIsolate(types[end]))
            {
                end++;
            }

            byte leading = k == 0 ? sos : StrongForBrackets(types[k - 1]);
            byte trailing = end == count ? eos : StrongForBrackets(types[end]);
            byte resolved = leading == trailing && leading != ON ? leading : embedding;
            types[k..end].Fill(resolved);
            k = end - 1;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsNeutralOrIsolate(byte type) => type is B or S or WS or ON or LRI or RLI or FSI or PDI;
}
