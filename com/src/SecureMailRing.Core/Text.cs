// String helpers that reproduce the ECMAScript behaviour the TypeScript core relies on:
// String.prototype.trim, the \s class, Array.from (code points), and normalize() that never throws.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SecureMailRing.Core
{
    internal static class Text
    {
        /// <summary>ECMAScript WhiteSpace and LineTerminator (the \s class and trim()).</summary>
        internal static bool IsJsSpace(char c)
        {
            switch (c)
            {
                case '\t': case '\n': case '\v': case '\f': case '\r': case ' ':
                case '\u00A0': case '\u1680': case '\u2028': case '\u2029':
                case '\u202F': case '\u205F': case '\u3000': case '\uFEFF':
                    return true;
                default:
                    return c >= '\u2000' && c <= '\u200A';
            }
        }

        internal static string JsTrim(string s)
        {
            int start = 0, end = s.Length;
            while (start < end && IsJsSpace(s[start])) start++;
            while (end > start && IsJsSpace(s[end - 1])) end--;
            return s.Substring(start, end - start);
        }

        internal static bool ContainsJsSpace(string s)
        {
            foreach (var c in s) if (IsJsSpace(c)) return true;
            return false;
        }

        /// <summary>Unicode normalisation that, like ECMAScript, leaves malformed text as it is.</summary>
        internal static string Normalize(string s, NormalizationForm form)
        {
            try
            {
                return s.Normalize(form);
            }
            catch (ArgumentException)
            {
                return s;
            }
        }

        internal static string Lower(string s) => s.ToLowerInvariant();

        /// <summary>Code points of a string as Array.from does: a lone surrogate is its own element.</summary>
        internal static List<string> Elements(string s)
        {
            var list = new List<string>(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
                {
                    list.Add(s.Substring(i, 2));
                    i++;
                }
                else
                {
                    list.Add(s[i].ToString());
                }
            }
            return list;
        }

        internal static int[] CodePoints(string s)
        {
            var elements = Elements(s);
            var points = new int[elements.Count];
            for (int i = 0; i < points.Length; i++)
            {
                var e = elements[i];
                points[i] = e.Length == 2 ? char.ConvertToUtf32(e[0], e[1]) : e[0];
            }
            return points;
        }

        internal static string FromCodePoints(IEnumerable<int> points)
        {
            var sb = new StringBuilder();
            foreach (var cp in points)
            {
                if (cp >= 0x10000) sb.Append(char.ConvertFromUtf32(cp));
                else sb.Append((char)cp);
            }
            return sb.ToString();
        }

        /// <summary>True when the element is a letter or a number (\p{L} or \p{N}).</summary>
        internal static bool IsLetterOrNumber(string element)
        {
            if (element.Length == 0) return false;
            switch (CharUnicodeInfo.GetUnicodeCategory(element, 0))
            {
                case UnicodeCategory.UppercaseLetter:
                case UnicodeCategory.LowercaseLetter:
                case UnicodeCategory.TitlecaseLetter:
                case UnicodeCategory.ModifierLetter:
                case UnicodeCategory.OtherLetter:
                case UnicodeCategory.DecimalDigitNumber:
                case UnicodeCategory.LetterNumber:
                case UnicodeCategory.OtherNumber:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Removes U+0300 to U+036F, the combining diacritical marks block.</summary>
        internal static string StripCombiningMarks(string s)
        {
            var sb = new StringBuilder(s.Length);
            foreach (var c in s) if (c < '\u0300' || c > '\u036F') sb.Append(c);
            return sb.ToString();
        }
    }
}
