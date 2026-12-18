namespace SpatialLife.Abstractions.Events
{
    /// <summary>
    /// Minimal strict JSON syntax checker (RFC 8259), so Abstractions can validate payload text without
    /// a JSON library. Rejects comments, single quotes, trailing commas, NaN and trailing content.
    /// </summary>
    internal static class StrictJson
    {
        private const int MaxDepth = 256;

        public static bool IsSingleObject(string text)
        {
            int i = 0;
            SkipWhitespace(text, ref i);
            if (i >= text.Length || text[i] != '{') return false;
            if (!Value(text, ref i, 0)) return false;
            SkipWhitespace(text, ref i);
            return i == text.Length;
        }

        private static bool Value(string s, ref int i, int depth)
        {
            if (depth > MaxDepth) return false;
            SkipWhitespace(s, ref i);
            if (i >= s.Length) return false;
            switch (s[i])
            {
                case '{': return Object(s, ref i, depth + 1);
                case '[': return Array(s, ref i, depth + 1);
                case '"': return String(s, ref i);
                case 't': return Literal(s, ref i, "true");
                case 'f': return Literal(s, ref i, "false");
                case 'n': return Literal(s, ref i, "null");
                default: return Number(s, ref i);
            }
        }

        private static bool Object(string s, ref int i, int depth)
        {
            i++; // '{'
            SkipWhitespace(s, ref i);
            if (i < s.Length && s[i] == '}') { i++; return true; }
            while (true)
            {
                SkipWhitespace(s, ref i);
                if (i >= s.Length || s[i] != '"' || !String(s, ref i)) return false;
                SkipWhitespace(s, ref i);
                if (i >= s.Length || s[i] != ':') return false;
                i++;
                if (!Value(s, ref i, depth)) return false;
                SkipWhitespace(s, ref i);
                if (i >= s.Length) return false;
                if (s[i] == ',') { i++; continue; }
                if (s[i] == '}') { i++; return true; }
                return false;
            }
        }

        private static bool Array(string s, ref int i, int depth)
        {
            i++; // '['
            SkipWhitespace(s, ref i);
            if (i < s.Length && s[i] == ']') { i++; return true; }
            while (true)
            {
                if (!Value(s, ref i, depth)) return false;
                SkipWhitespace(s, ref i);
                if (i >= s.Length) return false;
                if (s[i] == ',') { i++; continue; }
                if (s[i] == ']') { i++; return true; }
                return false;
            }
        }

        private static bool String(string s, ref int i)
        {
            i++; // opening quote
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') return true;
                if (c < 0x20) return false;
                if (c != '\\') continue;
                if (i >= s.Length) return false;
                char e = s[i++];
                if (e == 'u')
                {
                    for (int k = 0; k < 4; k++)
                    {
                        if (i >= s.Length || !IsHex(s[i++])) return false;
                    }
                }
                else if (e != '"' && e != '\\' && e != '/' && e != 'b' && e != 'f' && e != 'n' && e != 'r' && e != 't')
                {
                    return false;
                }
            }
            return false;
        }

        private static bool Number(string s, ref int i)
        {
            int start = i;
            if (i < s.Length && s[i] == '-') i++;
            if (i >= s.Length) return false;
            if (s[i] == '0') i++;
            else if (s[i] >= '1' && s[i] <= '9') { while (i < s.Length && IsDigit(s[i])) i++; }
            else return false;
            if (i < s.Length && s[i] == '.')
            {
                i++;
                if (i >= s.Length || !IsDigit(s[i])) return false;
                while (i < s.Length && IsDigit(s[i])) i++;
            }
            if (i < s.Length && (s[i] == 'e' || s[i] == 'E'))
            {
                i++;
                if (i < s.Length && (s[i] == '+' || s[i] == '-')) i++;
                if (i >= s.Length || !IsDigit(s[i])) return false;
                while (i < s.Length && IsDigit(s[i])) i++;
            }
            return i > start;
        }

        private static bool Literal(string s, ref int i, string word)
        {
            if (string.CompareOrdinal(s, i, word, 0, word.Length) != 0) return false;
            i += word.Length;
            return true;
        }

        private static void SkipWhitespace(string s, ref int i)
        {
            while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\n' || s[i] == '\r')) i++;
        }

        private static bool IsDigit(char c) => c >= '0' && c <= '9';

        private static bool IsHex(char c) => IsDigit(c) || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
    }
}
