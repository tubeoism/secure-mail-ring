// Address and domain normalisation (FR-1.2), ported from packages/core/src/normalize.ts.
// Internationalised labels are compared in their punycode form so that a Cyrillic look-alike
// never equals its Latin twin.
using System.Collections.Generic;
using System.Text;

namespace SecureMailRing.Core
{
    public enum AddressError { Empty, NoAt, MultipleAt, EmptyPart, TooLong, BadLabel }

    public sealed class ParsedAddress
    {
        internal ParsedAddress(string local, string domain)
        {
            Local = local;
            Domain = domain;
        }

        /// <summary>Canonical (NFC, lower-case) local part.</summary>
        public string Local { get; }
        /// <summary>Domain in comparison form: lower-case ASCII labels, trailing dot removed.</summary>
        public string Domain { get; }
        public string Address => Local + "@" + Domain;
    }

    public static class Normalize
    {
        private const int Base = 36, TMin = 1, TMax = 26, Skew = 38, Damp = 700, InitialBias = 72, InitialN = 128;
        private const int MaxAddress = 254, MaxLabel = 63;
        private const long MaxDecoded = 0x7fffffff;
        internal const string AcePrefix = "xn--";

        private static char Digit(long d) => (char)(d < 26 ? d + 97 : d + 22);

        private static long Adapt(long delta, long points, bool first)
        {
            long d = first ? delta / Damp : delta / 2;
            d += d / points;
            long k = 0;
            while (d > ((Base - TMin) * TMax) / 2)
            {
                d /= Base - TMin;
                k += Base;
            }
            return k + ((Base - TMin + 1) * d) / (d + Skew);
        }

        /// <summary>RFC 3492 encoder for one label, without the xn-- prefix.</summary>
        public static string PunycodeEncode(string input)
        {
            var points = Text.CodePoints(input);
            var output = new StringBuilder();
            int basicCount = 0;
            foreach (var c in points)
            {
                if (c < 128)
                {
                    output.Append((char)c);
                    basicCount++;
                }
            }
            long handled = basicCount;
            if (basicCount > 0) output.Append('-');
            long n = InitialN, delta = 0, bias = InitialBias;
            while (handled < points.Length)
            {
                long next = long.MaxValue;
                foreach (var c in points) if (c >= n && c < next) next = c;
                delta += (next - n) * (handled + 1);
                n = next;
                foreach (var c in points)
                {
                    if (c < n) delta += 1;
                    if (c != n) continue;
                    long q = delta;
                    for (long k = Base; ; k += Base)
                    {
                        long t = k <= bias ? TMin : k >= bias + TMax ? TMax : k - bias;
                        if (q < t) break;
                        output.Append(Digit(t + (q - t) % (Base - t)));
                        q = (q - t) / (Base - t);
                    }
                    output.Append(Digit(q));
                    bias = Adapt(delta, handled + 1, handled == basicCount);
                    delta = 0;
                    handled += 1;
                }
                delta += 1;
                n += 1;
            }
            return output.ToString();
        }

        private static int DigitValue(int code) =>
            code >= 48 && code <= 57 ? code - 22
            : code >= 97 && code <= 122 ? code - 97
            : code >= 65 && code <= 90 ? code - 65
            : -1;

        /// <summary>RFC 3492 decoder for one label without the xn-- prefix; null when not valid.</summary>
        public static string? PunycodeDecode(string input)
        {
            int delimiter = input.LastIndexOf('-');
            var output = new List<int>();
            foreach (var cp in Text.CodePoints(input.Substring(0, delimiter < 0 ? 0 : delimiter)))
            {
                if (cp >= 128) return null;
                output.Add(cp);
            }
            long n = InitialN, i = 0, bias = InitialBias;
            int index = delimiter + 1;
            while (index < input.Length)
            {
                long oldI = i, weight = 1;
                for (long k = Base; ; k += Base)
                {
                    if (index >= input.Length) return null;
                    int d = DigitValue(input[index]);
                    index += 1;
                    if (d < 0) return null;
                    i += d * weight;
                    if (i > MaxDecoded) return null;
                    long t = k <= bias ? TMin : k >= bias + TMax ? TMax : k - bias;
                    if (d < t) break;
                    // d >= t >= 1 here, so i >= weight and weight stays below MaxDecoded: no overflow.
                    weight *= Base - t;
                }
                long length = output.Count + 1;
                bias = Adapt(i - oldI, length, oldI == 0);
                n += i / length;
                i %= length;
                if (n > 0x10ffff || (n >= 0xd800 && n <= 0xdfff)) return null;
                output.Insert((int)i, (int)n);
                i += 1;
            }
            return Text.FromCodePoints(output);
        }

        private static bool IsAscii(string s)
        {
            foreach (var c in s) if (c > 127) return false;
            return true;
        }

        /// <summary>NFC, lower case, then NFC again because lower-casing can denormalise.</summary>
        public static string CanonicalText(string s) =>
            Text.Normalize(Text.Lower(Text.Normalize(s, NormalizationForm.FormC)), NormalizationForm.FormC);

        /// <summary>One DNS label to its comparison form: canonical text, punycode when not ASCII.</summary>
        public static string ToAsciiLabel(string label)
        {
            var canonical = CanonicalText(label);
            return IsAscii(canonical) ? canonical : AcePrefix + PunycodeEncode(canonical);
        }

        /// <summary>Labels of a normalised domain, right to left.</summary>
        public static string[] DomainLabels(string domain)
        {
            var labels = domain.Split('.');
            System.Array.Reverse(labels);
            return labels;
        }

        /// <summary>Normalises a domain; fails on empty labels or labels over 63 octets.</summary>
        public static Result<string, AddressError> NormalizeDomain(string raw)
        {
            var trimmed = Text.JsTrim(raw);
            var bare = trimmed.EndsWith(".", System.StringComparison.Ordinal) ? trimmed.Substring(0, trimmed.Length - 1) : trimmed;
            if (bare.Length == 0) return Result<string, AddressError>.Fail(AddressError.EmptyPart);
            var labels = new List<string>();
            foreach (var label in bare.Split('.'))
            {
                if (label.Length == 0 || label.IndexOf('@') >= 0 || Text.ContainsJsSpace(label))
                    return Result<string, AddressError>.Fail(AddressError.BadLabel);
                var ascii = ToAsciiLabel(label);
                if (ascii.Length > MaxLabel) return Result<string, AddressError>.Fail(AddressError.BadLabel);
                labels.Add(ascii);
            }
            return Result<string, AddressError>.Ok(string.Join(".", labels));
        }

        /// <summary>Splits local@domain and normalises both halves. Never throws.</summary>
        public static Result<ParsedAddress, AddressError> SplitAddress(string? raw)
        {
            var trimmed = Text.JsTrim(raw ?? string.Empty);
            if (trimmed.Length == 0) return Result<ParsedAddress, AddressError>.Fail(AddressError.Empty);
            if (trimmed.Length > MaxAddress) return Result<ParsedAddress, AddressError>.Fail(AddressError.TooLong);
            int at = trimmed.IndexOf('@');
            if (at < 0) return Result<ParsedAddress, AddressError>.Fail(AddressError.NoAt);
            if (trimmed.IndexOf('@', at + 1) >= 0) return Result<ParsedAddress, AddressError>.Fail(AddressError.MultipleAt);
            var local = CanonicalText(trimmed.Substring(0, at));
            var domain = NormalizeDomain(trimmed.Substring(at + 1));
            if (local.Length == 0) return Result<ParsedAddress, AddressError>.Fail(AddressError.EmptyPart);
            if (!domain.IsOk) return Result<ParsedAddress, AddressError>.Fail(domain.Error);
            if (local.Length + 1 + domain.Value.Length > MaxAddress)
                return Result<ParsedAddress, AddressError>.Fail(AddressError.TooLong);
            return Result<ParsedAddress, AddressError>.Ok(new ParsedAddress(local, domain.Value));
        }

        /// <summary>Canonical local@domain. Idempotent.</summary>
        public static Result<string, AddressError> NormalizeAddress(string? raw)
        {
            var parsed = SplitAddress(raw);
            return parsed.IsOk
                ? Result<string, AddressError>.Ok(parsed.Value.Address)
                : Result<string, AddressError>.Fail(parsed.Error);
        }
    }
}
