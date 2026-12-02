using System.Globalization;

namespace Fuju;

/// <summary>A parser of SVG path data (SVG 2, section 9.3.9, "The grammar for path data") into a <see cref="PathBuilder"/>.</summary>
internal static class PathData
{
    /// <summary>Parses <paramref name="data"/> into <paramref name="builder"/>.</summary>
    /// <exception cref="FormatException">The data is not valid path data.</exception>
    public static void Parse(ReadOnlySpan<char> data, PathBuilder builder)
    {
        var reader = new Reader(data);
        char command = '\0';
        float x = 0, y = 0;            // the current point
        float startX = 0, startY = 0;  // the current subpath's start
        float cx = 0, cy = 0;          // the last control point, for S and T
        char previous = '\0';          // the previous command, upper case

        reader.SkipSpace();
        if (reader.AtEnd)
            return;

        while (true)
        {
            reader.SkipSpace();
            if (reader.AtEnd)
                return;

            char c = reader.Peek;
            if (IsCommand(c))
            {
                reader.Advance();
                command = c;
            }
            else if (command == '\0' || command is 'z' or 'Z' || !reader.StartsNumber)
            {
                throw reader.Error(command == '\0' ? "Path data must start with a move command." : "Expected a command or a number.");
            }
            else if (command is 'M')
            {
                command = 'L'; // Coordinates repeated after a move are lines.
            }
            else if (command is 'm')
            {
                command = 'l';
            }

            if (command == '\0')
                throw reader.Error("Path data must start with a move command.");
            if (previous == '\0' && command is not ('M' or 'm'))
                throw reader.Error("Path data must start with a move command.");

            bool relative = char.IsLower(command);
            float ox = relative ? x : 0, oy = relative ? y : 0;
            char upper = char.ToUpperInvariant(command);
            switch (upper)
            {
                case 'M':
                    x = ox + reader.Number();
                    y = oy + reader.Number();
                    builder.MoveTo(x, y);
                    startX = x;
                    startY = y;
                    break;
                case 'L':
                    x = ox + reader.Number();
                    y = oy + reader.Number();
                    builder.LineTo(x, y);
                    break;
                case 'H':
                    x = ox + reader.Number();
                    builder.LineTo(x, y);
                    break;
                case 'V':
                    y = oy + reader.Number();
                    builder.LineTo(x, y);
                    break;
                case 'C':
                {
                    float x1 = ox + reader.Number(), y1 = oy + reader.Number();
                    cx = ox + reader.Number();
                    cy = oy + reader.Number();
                    x = ox + reader.Number();
                    y = oy + reader.Number();
                    builder.CubicTo(x1, y1, cx, cy, x, y);
                    break;
                }

                case 'S':
                {
                    // The first control point reflects the previous cubic's second one, else is the current point.
                    float x1 = previous is 'C' or 'S' ? 2 * x - cx : x;
                    float y1 = previous is 'C' or 'S' ? 2 * y - cy : y;
                    cx = ox + reader.Number();
                    cy = oy + reader.Number();
                    x = ox + reader.Number();
                    y = oy + reader.Number();
                    builder.CubicTo(x1, y1, cx, cy, x, y);
                    break;
                }

                case 'Q':
                    cx = ox + reader.Number();
                    cy = oy + reader.Number();
                    x = ox + reader.Number();
                    y = oy + reader.Number();
                    builder.QuadTo(cx, cy, x, y);
                    break;
                case 'T':
                    cx = previous is 'Q' or 'T' ? 2 * x - cx : x;
                    cy = previous is 'Q' or 'T' ? 2 * y - cy : y;
                    x = ox + reader.Number();
                    y = oy + reader.Number();
                    builder.QuadTo(cx, cy, x, y);
                    break;
                case 'A':
                {
                    float rx = reader.Number(), ry = reader.Number(), rotation = reader.Number();
                    bool large = reader.Flag(), sweep = reader.Flag();
                    x = ox + reader.Number();
                    y = oy + reader.Number();
                    builder.ArcTo(rx, ry, rotation, large, sweep, x, y);
                    break;
                }

                case 'Z':
                    builder.Close();
                    x = startX;
                    y = startY;
                    break;
                default:
                    throw reader.Error("Unknown command.");
            }

            previous = upper;
            reader.SkipCommaSpace();
        }
    }

    private static bool IsCommand(char c) => c is 'M' or 'm' or 'L' or 'l' or 'H' or 'h' or 'V' or 'v' or 'C' or 'c' or
        'S' or 's' or 'Q' or 'q' or 'T' or 't' or 'A' or 'a' or 'Z' or 'z';

    private ref struct Reader(ReadOnlySpan<char> text)
    {
        private readonly ReadOnlySpan<char> _text = text;
        private int _at;

        public readonly bool AtEnd => _at >= _text.Length;

        public readonly char Peek => _text[_at];

        public readonly bool StartsNumber
        {
            get
            {
                if (AtEnd)
                    return false;
                char c = _text[_at];
                return c is >= '0' and <= '9' or '+' or '-' or '.';
            }
        }

        public void Advance() => _at++;

        public void SkipSpace()
        {
            while (_at < _text.Length && IsSpace(_text[_at]))
                _at++;
        }

        /// <summary>Skips white space with at most one comma in it.</summary>
        public void SkipCommaSpace()
        {
            SkipSpace();
            if (_at < _text.Length && _text[_at] == ',')
            {
                _at++;
                SkipSpace();
            }
        }

        /// <summary>Reads a number and the separator after it.</summary>
        public float Number()
        {
            SkipSpace();
            int start = _at;
            if (_at < _text.Length && _text[_at] is '+' or '-')
                _at++;
            int digits = 0;
            while (_at < _text.Length && char.IsAsciiDigit(_text[_at]))
            {
                _at++;
                digits++;
            }

            if (_at < _text.Length && _text[_at] == '.')
            {
                _at++;
                while (_at < _text.Length && char.IsAsciiDigit(_text[_at]))
                {
                    _at++;
                    digits++;
                }
            }

            if (digits == 0)
            {
                _at = start;
                throw Error("Expected a number.");
            }

            if (_at < _text.Length && _text[_at] is 'e' or 'E')
            {
                int mark = _at;
                _at++;
                if (_at < _text.Length && _text[_at] is '+' or '-')
                    _at++;
                int exponent = 0;
                while (_at < _text.Length && char.IsAsciiDigit(_text[_at]))
                {
                    _at++;
                    exponent++;
                }

                if (exponent == 0)
                    _at = mark; // An "e" without digits is not part of the number.
            }

            float value = ToFloat(_text.Slice(start, _at - start));
            if (!float.IsFinite(value))
            {
                _at = start;
                throw Error("The number is out of range.");
            }

            SkipCommaSpace();
            return value;
        }

        /// <summary>
        /// The value of a number the grammar has matched: the first 19 significant digits as an integer, scaled by a
        /// power of ten in double precision and rounded to float. Hand-written rather than <c>double.Parse</c>, which
        /// brings about 29 KB of the base library's number parsing into a Native AOT binary; for the float precision of
        /// path coordinates the result is the correctly rounded value (the double steps err by a few units in the last
        /// place of a double, far below a float's).
        /// </summary>
        private static float ToFloat(ReadOnlySpan<char> number)
        {
            int i = 0;
            bool negative = false;
            if (number[0] is '+' or '-')
            {
                negative = number[0] == '-';
                i++;
            }

            ulong mantissa = 0;
            int digits = 0, scale = 0;
            bool fraction = false;
            for (; i < number.Length; i++)
            {
                char c = number[i];
                if (c == '.')
                {
                    fraction = true;
                    continue;
                }

                if (c is 'e' or 'E')
                    break;
                if (mantissa == 0 && c == '0')
                {
                    if (fraction)
                        scale--;
                    continue; // Leading zeros are not significant.
                }

                if (digits < 19)
                {
                    mantissa = mantissa * 10 + (uint)(c - '0');
                    digits++;
                    if (fraction)
                        scale--;
                }
                else if (!fraction)
                {
                    scale++; // A digit beyond the nineteenth, before the point: one more power of ten.
                }
            }

            if (i < number.Length)
            {
                i++;
                bool negativeExponent = false;
                if (number[i] is '+' or '-')
                {
                    negativeExponent = number[i] == '-';
                    i++;
                }

                int exponent = 0;
                for (; i < number.Length; i++)
                    exponent = Math.Min(exponent * 10 + (number[i] - '0'), 100_000);
                scale += negativeExponent ? -exponent : exponent;
            }

            double value = mantissa;
            if (mantissa != 0)
            {
                if (scale > 0)
                    value *= Pow10(scale);
                else if (scale < 0)
                    value /= Pow10(-scale);
            }

            return (float)(negative ? -value : value);
        }

        private static double Pow10(int exponent)
        {
            // Exact up to 1e22; beyond float's range the result only needs to be large enough to overflow (or small
            // enough to vanish) after division.
            double result = 1;
            double factor = 10;
            for (int e = Math.Min(exponent, 400); e > 0; e >>= 1)
            {
                if ((e & 1) != 0)
                    result *= factor;
                factor *= factor;
            }

            return result;
        }

        /// <summary>Reads an arc flag, a single 0 or 1 that needs no separator after it.</summary>
        public bool Flag()
        {
            SkipSpace();
            if (_at < _text.Length && _text[_at] is '0' or '1')
            {
                bool value = _text[_at] == '1';
                _at++;
                SkipCommaSpace();
                return value;
            }

            throw Error("Expected an arc flag, 0 or 1.");
        }

        public readonly FormatException Error(string message) =>
            new(message + " (at character " + _at.ToString(CultureInfo.InvariantCulture) + " of the path data)");

        private static bool IsSpace(char c) => c is ' ' or '\t' or '\n' or '\r' or '\f';
    }
}
