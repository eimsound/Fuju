using System.Numerics;
using System.Runtime.CompilerServices;

namespace Fuju.Typography.Unicode;

/// <summary>A run of text in one script.</summary>
public readonly struct ScriptRun : IEquatable<ScriptRun>
{
    /// <summary>Creates a run.</summary>
    /// <param name="Start">The UTF-16 index of the first code unit of the run.</param>
    /// <param name="Length">The number of UTF-16 code units in the run.</param>
    /// <param name="Script">The script of the run.</param>
    public ScriptRun(int Start, int Length, UnicodeScript Script)
    {
        this.Start = Start;
        this.Length = Length;
        this.Script = Script;
    }

    /// <summary>The UTF-16 index of the first code unit of the run.</summary>
    public int Start { get; init; }

    /// <summary>The number of UTF-16 code units in the run.</summary>
    public int Length { get; init; }

    /// <summary>
    /// The script of the run. <see cref="UnicodeScript.Common"/> only for a run with no character of a specific
    /// script (digits, punctuation and symbols alone); never <see cref="UnicodeScript.Inherited"/>.
    /// </summary>
    public UnicodeScript Script { get; init; }

    /// <inheritdoc/>
    public bool Equals(ScriptRun other) => Start == other.Start && Length == other.Length && Script == other.Script;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is ScriptRun other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Start, Length, (int)Script);

    /// <summary>Whether two runs are equal.</summary>
    public static bool operator ==(ScriptRun left, ScriptRun right) => left.Equals(right);

    /// <summary>Whether two runs differ.</summary>
    public static bool operator !=(ScriptRun left, ScriptRun right) => !left.Equals(right);
}

/// <summary>Splits text into runs of a single script (UAX #24), for shaping and font selection.</summary>
/// <remarks>
/// <para>Resolution, following sections 5.1 to 5.3 of UAX #24:</para>
/// <list type="bullet">
/// <item>Characters of script Common, Inherited or Unknown with no Script_Extensions join the run around them;
/// a run that starts with them takes the script of the first specific character that follows.</item>
/// <item>A character with Script_Extensions (such as U+0640 ARABIC TATWEEL or U+30FC KATAKANA-HIRAGANA PROLONGED
/// SOUND MARK) continues a run whose candidate scripts it shares, narrowing them, and starts a new run otherwise.</item>
/// <item>Paired brackets (Bidi_Paired_Bracket_Type) belong to the enclosing text: a closing bracket takes the
/// script resolved for its opening bracket, so in "gamma (γ) is" both parentheses are Latin. Up to
/// <see cref="BracketDepth"/> open brackets are tracked; deeper ones are treated like other punctuation.</item>
/// <item>Combining marks (General_Category Mn, Mc, Me) never start a run: a mark whose script differs from its
/// base stays with the base. A mark with a specific script gives it to a Common base before it.</item>
/// </list>
/// <para>
/// When several candidate scripts remain at the end of a run (Japanese punctuation alone, for example), the run
/// takes the first script listed for the character that first constrained it. Quotation marks are not paired:
/// whether a quotation mark opens or closes depends on the language.
/// </para>
/// </remarks>
public static class ScriptItemizer
{
    /// <summary>How many nested open brackets are tracked.</summary>
    public const int BracketDepth = 32;

    /// <summary>Enumerates the script runs of a text, in order; allocation-free.</summary>
    /// <example><code>foreach (ScriptRun run in ScriptItemizer.EnumerateRuns(text)) { ... }</code></example>
    public static ScriptRunEnumerator EnumerateRuns(ReadOnlySpan<char> text) => new(text);
}

/// <summary>Enumerates the script runs of a text; see <see cref="ScriptItemizer"/>.</summary>
public ref struct ScriptRunEnumerator
{
    private readonly ReadOnlySpan<char> _text;
    private int _position;
    private int _runStart;
    private bool _runIsOpen;           // no character of the run has constrained its script yet
    private ScriptSet _candidates;
    private UnicodeScript _preferred;
    private BracketStack _brackets;
    private int _depth;
    private ScriptRun _current;

    internal ScriptRunEnumerator(ReadOnlySpan<char> text)
    {
        _text = text;
        _runIsOpen = true;
    }

    /// <summary>The current run.</summary>
    public readonly ScriptRun Current => _current;

    /// <summary>Returns this enumerator, so that it can be used in <see langword="foreach"/>.</summary>
    public readonly ScriptRunEnumerator GetEnumerator() => this;

    /// <summary>Advances to the next run.</summary>
    /// <returns>Whether there is another run.</returns>
    public bool MoveNext()
    {
        if (_runStart >= _text.Length)
        {
            return false;
        }

        while (_position < _text.Length)
        {
            int codePoint = CodePoints.DecodeAt(_text, _position, out int length);
            byte extra = ScriptExtensionTable.Get((uint)codePoint);
            bool isMark = (extra & 0x80) != 0;
            ReadOnlySpan<byte> extensions = UnicodeProperties.GetExtensionSetFromValue(extra);
            UnicodeScript script = UnicodeProperties.GetScript(codePoint);

            bool constrains;
            ScriptSet set = default;
            UnicodeScript primary = script;
            if (!extensions.IsEmpty)
            {
                constrains = true;
                for (int i = 0; i < extensions.Length; i++)
                {
                    set.Add(extensions[i]);
                }

                primary = (UnicodeScript)extensions[0];
            }
            else if (script is UnicodeScript.Common or UnicodeScript.Inherited or UnicodeScript.Unknown)
            {
                constrains = false;
            }
            else
            {
                constrains = true;
                set.Add((byte)script);
            }

            // Brackets: a closing bracket takes the script of its opening bracket.
            int bracket = UnicodeProperties.FindBracket(codePoint);
            bool opens = false;
            int closing = 0;
            if (bracket >= 0)
            {
                uint pair = PackedData.Read32(BidiPairTables.BracketPairs, bracket);
                opens = (pair & 0x10000) != 0;
                if (opens)
                {
                    closing = NormalizeBracket((int)(pair & 0xFFFF));
                }
                else if (FindOpening(NormalizeBracket(codePoint), out BracketEntry entry))
                {
                    if (entry.RunStart == _runStart)
                    {
                        constrains = false;   // the pair is inside this run
                    }
                    else if (entry.Script is not UnicodeScript.Common)
                    {
                        constrains = true;
                        set = default;
                        set.Add((byte)entry.Script);
                        primary = entry.Script;
                    }
                    else
                    {
                        constrains = false;
                    }
                }
            }

            if (constrains)
            {
                if (_runIsOpen)
                {
                    _candidates = set;
                    _preferred = primary;
                    _runIsOpen = false;
                }
                else
                {
                    ScriptSet common = _candidates.Intersect(in set);
                    if (common.IsEmpty)
                    {
                        if (!isMark)
                        {
                            FinishRun(_position);
                            _runStart = _position;
                            _candidates = set;
                            _preferred = primary;
                            _runIsOpen = false;
                            if (opens)
                            {
                                Push(closing);
                            }

                            _position += length;
                            return true;
                        }
                    }
                    else
                    {
                        _candidates = common;
                        if (!common.Contains((byte)_preferred))
                        {
                            _preferred = common.Contains((byte)primary) ? primary : (UnicodeScript)common.First();
                        }
                    }
                }
            }

            if (opens)
            {
                Push(closing);
            }

            _position += length;
        }

        FinishRun(_text.Length);
        _runStart = _text.Length;
        return true;
    }

    private void FinishRun(int end)
    {
        UnicodeScript script = _runIsOpen ? UnicodeScript.Common : _preferred;
        _current = new ScriptRun(_runStart, end - _runStart, script);
        for (int i = 0; i < _depth; i++)
        {
            if (_brackets[i].RunStart == _runStart)
            {
                _brackets[i].Script = script;
            }
        }
    }

    private void Push(int closing)
    {
        if (_depth < ScriptItemizer.BracketDepth)
        {
            _brackets[_depth++] = new BracketEntry { Closing = closing, RunStart = _runStart, Script = UnicodeScript.Common };
        }
    }

    private bool FindOpening(int closing, out BracketEntry entry)
    {
        for (int i = _depth - 1; i >= 0; i--)
        {
            if (_brackets[i].Closing == closing)
            {
                entry = _brackets[i];
                _depth = i;
                return true;
            }
        }

        entry = default;
        return false;
    }

    /// <summary>Maps U+2329 and U+232A to their canonical equivalents U+3008 and U+3009, as bracket pairing requires.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int NormalizeBracket(int codePoint) => codePoint switch
    {
        0x2329 => 0x3008,
        0x232A => 0x3009,
        _ => codePoint,
    };

    private struct BracketEntry
    {
        public int Closing;
        public int RunStart;
        public UnicodeScript Script;
    }

    [InlineArray(ScriptItemizer.BracketDepth)]
    private struct BracketStack
    {
        private BracketEntry _element;
    }

    /// <summary>A set of scripts as a 256-bit mask.</summary>
    private struct ScriptSet
    {
        private ulong _a, _b, _c, _d;

        public readonly bool IsEmpty => (_a | _b | _c | _d) == 0;

        public void Add(byte script)
        {
            ulong bit = 1UL << (script & 63);
            switch (script >> 6)
            {
                case 0: _a |= bit; break;
                case 1: _b |= bit; break;
                case 2: _c |= bit; break;
                default: _d |= bit; break;
            }
        }

        public readonly bool Contains(byte script)
        {
            ulong word = (script >> 6) switch { 0 => _a, 1 => _b, 2 => _c, _ => _d };
            return (word & (1UL << (script & 63))) != 0;
        }

        public readonly ScriptSet Intersect(in ScriptSet other) =>
            new() { _a = _a & other._a, _b = _b & other._b, _c = _c & other._c, _d = _d & other._d };

        public readonly int First() =>
            _a != 0 ? BitOperations.TrailingZeroCount(_a)
            : _b != 0 ? 64 + BitOperations.TrailingZeroCount(_b)
            : _c != 0 ? 128 + BitOperations.TrailingZeroCount(_c)
            : 192 + BitOperations.TrailingZeroCount(_d);
    }
}
