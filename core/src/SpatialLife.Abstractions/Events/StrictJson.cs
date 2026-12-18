using System.Globalization;
using System.Text;

namespace SpatialLife.Abstractions.Events
{
    /// <summary>
    /// Strict JSON (RFC 8259) parser that also writes the canonical form used by <see cref="CanonicalJson"/>.
    /// Rejects comments, single quotes, trailing commas, NaN and trailing content. No JSON library needed.
    /// </summary>
    internal sealed class StrictJson
    {
        private const int MaxDepth = 256;
        private readonly string _s;
        private readonly StringBuilder? _out;
        private int _i;

        private StrictJson(string text, StringBuilder? output)
        {
            _s = text;
            _out = output;
        }

        public static bool IsSingleObject(string text) => Parse(text, null, objectOnly: true);

        /// <summary>Canonical text of any single JSON value, or null if <paramref name="text"/> is not strict JSON.</summary>
        public static string? TryCanonicalize(string text)
        {
            var sb = new StringBuilder(text.Length);
            return Parse(text, sb, objectOnly: false) ? sb.ToString() : null;
        }

        private static bool Parse(string text, StringBuilder? output, bool objectOnly)
        {
            var p = new StrictJson(text, output);
            p.SkipWhitespace();
            if (objectOnly && (p._i >= text.Length || text[p._i] != '{')) return false;
            if (!p.Value(0)) return false;
            p.SkipWhitespace();
            return p._i == text.Length;
        }

        private bool Value(int depth)
        {
            if (depth > MaxDepth) return false;
            SkipWhitespace();
            if (_i >= _s.Length) return false;
            switch (_s[_i])
            {
                case '{': return Object(depth + 1);
                case '[': return Array(depth + 1);
                case '"': return String();
                case 't': return Literal("true");
                case 'f': return Literal("false");
                case 'n': return Literal("null");
                default: return Number();
            }
        }

        private bool Object(int depth)
        {
            _i++;
            _out?.Append('{');
            SkipWhitespace();
            if (_i < _s.Length && _s[_i] == '}') { _i++; _out?.Append('}'); return true; }
            while (true)
            {
                SkipWhitespace();
                if (_i >= _s.Length || _s[_i] != '"' || !String()) return false;
                SkipWhitespace();
                if (_i >= _s.Length || _s[_i] != ':') return false;
                _i++;
                _out?.Append(':');
                if (!Value(depth)) return false;
                SkipWhitespace();
                if (_i >= _s.Length) return false;
                if (_s[_i] == ',') { _i++; _out?.Append(','); continue; }
                if (_s[_i] == '}') { _i++; _out?.Append('}'); return true; }
                return false;
            }
        }

        private bool Array(int depth)
        {
            _i++;
            _out?.Append('[');
            SkipWhitespace();
            if (_i < _s.Length && _s[_i] == ']') { _i++; _out?.Append(']'); return true; }
            while (true)
            {
                if (!Value(depth)) return false;
                SkipWhitespace();
                if (_i >= _s.Length) return false;
                if (_s[_i] == ',') { _i++; _out?.Append(','); continue; }
                if (_s[_i] == ']') { _i++; _out?.Append(']'); return true; }
                return false;
            }
        }

        /// <summary>Decodes the string, then re-encodes it with the canonical escapes.</summary>
        private bool String()
        {
            _i++;
            var decoded = _out != null ? new StringBuilder() : null;
            while (_i < _s.Length)
            {
                char c = _s[_i++];
                if (c == '"')
                {
                    if (decoded != null) WriteCanonicalString(decoded);
                    return true;
                }
                if (c < 0x20) return false;
                if (c != '\\')
                {
                    decoded?.Append(c);
                    continue;
                }
                if (_i >= _s.Length) return false;
                char e = _s[_i++];
                switch (e)
                {
                    case '"': decoded?.Append('"'); break;
                    case '\\': decoded?.Append('\\'); break;
                    case '/': decoded?.Append('/'); break;
                    case 'b': decoded?.Append('\b'); break;
                    case 'f': decoded?.Append('\f'); break;
                    case 'n': decoded?.Append('\n'); break;
                    case 'r': decoded?.Append('\r'); break;
                    case 't': decoded?.Append('\t'); break;
                    case 'u':
                        if (_i + 4 > _s.Length) return false;
                        int code = 0;
                        for (int k = 0; k < 4; k++)
                        {
                            int h = Hex(_s[_i++]);
                            if (h < 0) return false;
                            code = (code << 4) | h;
                        }
                        decoded?.Append((char)code);
                        break;
                    default:
                        return false;
                }
            }
            return false;
        }

        // Canonical escapes: \" \\ \b \f \n \r \t, other controls and unpaired surrogates as \u00xx / \udxxx
        // (lowercase hex), everything else literal ('/' and non-ASCII included).
        private void WriteCanonicalString(StringBuilder decoded)
        {
            var o = _out!;
            o.Append('"');
            for (int k = 0; k < decoded.Length; k++)
            {
                char c = decoded[k];
                switch (c)
                {
                    case '"': o.Append("\\\""); continue;
                    case '\\': o.Append("\\\\"); continue;
                    case '\b': o.Append("\\b"); continue;
                    case '\f': o.Append("\\f"); continue;
                    case '\n': o.Append("\\n"); continue;
                    case '\r': o.Append("\\r"); continue;
                    case '\t': o.Append("\\t"); continue;
                }
                if (c < 0x20)
                {
                    AppendEscaped(o, c);
                }
                else if (char.IsHighSurrogate(c) && k + 1 < decoded.Length && char.IsLowSurrogate(decoded[k + 1]))
                {
                    o.Append(c).Append(decoded[++k]);
                }
                else if (char.IsSurrogate(c))
                {
                    AppendEscaped(o, c);
                }
                else
                {
                    o.Append(c);
                }
            }
            o.Append('"');
        }

        private static void AppendEscaped(StringBuilder o, char c) =>
            o.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));

        /// <summary>Numbers are validated and copied verbatim (no reformatting, no precision loss).</summary>
        private bool Number()
        {
            int start = _i;
            if (_i < _s.Length && _s[_i] == '-') _i++;
            if (_i >= _s.Length) return false;
            if (_s[_i] == '0') _i++;
            else if (_s[_i] >= '1' && _s[_i] <= '9') { while (_i < _s.Length && IsDigit(_s[_i])) _i++; }
            else return false;
            if (_i < _s.Length && _s[_i] == '.')
            {
                _i++;
                if (_i >= _s.Length || !IsDigit(_s[_i])) return false;
                while (_i < _s.Length && IsDigit(_s[_i])) _i++;
            }
            if (_i < _s.Length && (_s[_i] == 'e' || _s[_i] == 'E'))
            {
                _i++;
                if (_i < _s.Length && (_s[_i] == '+' || _s[_i] == '-')) _i++;
                if (_i >= _s.Length || !IsDigit(_s[_i])) return false;
                while (_i < _s.Length && IsDigit(_s[_i])) _i++;
            }
            _out?.Append(_s, start, _i - start);
            return true;
        }

        private bool Literal(string word)
        {
            if (string.CompareOrdinal(_s, _i, word, 0, word.Length) != 0) return false;
            _i += word.Length;
            _out?.Append(word);
            return true;
        }

        private void SkipWhitespace()
        {
            while (_i < _s.Length && (_s[_i] == ' ' || _s[_i] == '\t' || _s[_i] == '\n' || _s[_i] == '\r')) _i++;
        }

        private static bool IsDigit(char c) => c >= '0' && c <= '9';

        private static int Hex(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }
    }
}
