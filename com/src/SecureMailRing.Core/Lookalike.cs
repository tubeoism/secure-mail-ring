// Look-alike domain detection (F6, FR-6.1 to 6.5), ported from packages/core/src/lookalike.ts.
// A recipient domain that is not itself trusted is flagged when it resembles a trusted one: same
// skeleton after mapping confusable characters, same name apart from hyphens, same name under
// another suffix, or one or two typos away. The confusable table is a curated subset of UTS #39.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace SecureMailRing.Core
{
    public enum LookalikeRule { Skeleton, Hyphen, Suffix, EditDistance }

    public enum ReferenceSource { Ring, Internal, OtherRing }

    public sealed class Registrable
    {
        internal Registrable(string primary, string suffix)
        {
            Primary = primary;
            Suffix = suffix;
            Domain = primary + "." + suffix;
        }

        internal Registrable(string single)
        {
            Primary = single;
            Suffix = string.Empty;
            Domain = single;
        }

        /// <summary>The registrable name without its suffix: abccorp in mail.abccorp.com.vn.</summary>
        public string Primary { get; }
        public string Suffix { get; }
        public string Domain { get; }
    }

    public sealed class LookalikeReference
    {
        internal LookalikeReference(string domain, ReferenceSource source, string? ringId)
        {
            Domain = domain;
            Source = source;
            RingId = ringId;
        }

        public string Domain { get; }
        public ReferenceSource Source { get; }
        /// <summary>Ring the domain comes from; null for the sender's own domain.</summary>
        public string? RingId { get; }
    }

    public sealed class LookalikeMatch
    {
        internal LookalikeMatch(FieldName field, RecipientEntry entry, string domain, LookalikeReference reference, LookalikeRule rule)
        {
            Field = field;
            Entry = entry;
            Domain = domain;
            Reference = reference;
            Rule = rule;
        }

        public FieldName Field { get; }
        public RecipientEntry Entry { get; }
        /// <summary>Registrable domain of the recipient.</summary>
        public string Domain { get; }
        public LookalikeReference Reference { get; }
        public LookalikeRule Rule { get; }
    }

    public static class Lookalike
    {
        private static readonly HashSet<string> GenericSecondLevel = new HashSet<string>(StringComparer.Ordinal)
        {
            "com", "net", "org", "gov", "edu", "ac", "co", "or", "ne", "go",
        };

        private static readonly Dictionary<string, HashSet<string>> CountrySecondLevel =
            new Dictionary<string, HashSet<string>>(StringComparer.Ordinal)
            {
                ["vn"] = new HashSet<string>(StringComparer.Ordinal) { "biz", "info", "name", "pro", "health", "int", "id", "io" },
                ["uk"] = new HashSet<string>(StringComparer.Ordinal) { "ltd", "plc", "me", "sch" },
                ["au"] = new HashSet<string>(StringComparer.Ordinal) { "id", "asn" },
                ["jp"] = new HashSet<string>(StringComparer.Ordinal) { "ad", "ed", "gr", "lg" },
                ["kr"] = new HashSet<string>(StringComparer.Ordinal) { "re", "pe" },
            };

        private const int MinLabelForDistance = 4;
        private const int ShortLabel = 8;

        private static readonly Dictionary<string, string> Confusables = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["0"] = "o", ["1"] = "l",
            // Cyrillic
            ["\u0430"] = "a", ["\u0435"] = "e", ["\u043E"] = "o", ["\u0440"] = "p", ["\u0441"] = "c",
            ["\u0443"] = "y", ["\u0445"] = "x", ["\u0456"] = "i", ["\u0458"] = "j", ["\u0455"] = "s",
            ["\u0501"] = "d", ["\u04BB"] = "h", ["\u051B"] = "q", ["\u051D"] = "w", ["\u04CF"] = "l",
            // Greek
            ["\u03BF"] = "o", ["\u03BD"] = "v", ["\u03C1"] = "p",
            // Latin extensions
            ["\u0131"] = "i", ["\u0251"] = "a", ["\u0261"] = "g", ["\u0111"] = "d", ["\u0142"] = "l", ["\u00F8"] = "o",
        };

        /// <summary>Splits a normalised domain into primary label and suffix (heuristic, no public suffix list).</summary>
        public static Registrable SplitRegistrable(string domain)
        {
            var labels = domain.Split('.');
            int count = labels.Length;
            var last = labels[count - 1];
            if (count == 1) return new Registrable(last);
            var second = labels[count - 2];
            bool twoPartSuffix = count >= 3 && last.Length == 2 &&
                                 (GenericSecondLevel.Contains(second) ||
                                  (CountrySecondLevel.TryGetValue(last, out var set) && set.Contains(second)));
            int suffixLength = twoPartSuffix ? 2 : 1;
            int primaryIndex = count - suffixLength - 1;
            var primary = primaryIndex >= 0 ? labels[primaryIndex] : string.Empty;
            var suffix = string.Join(".", labels, count - suffixLength, suffixLength);
            return new Registrable(primary, suffix);
        }

        /// <summary>The Unicode form of a label: xn-- labels are decoded, anything undecodable stays.</summary>
        public static string LabelView(string label)
        {
            if (!label.StartsWith(Normalize.AcePrefix, StringComparison.Ordinal)) return label;
            return Normalize.PunycodeDecode(label.Substring(Normalize.AcePrefix.Length)) ?? label;
        }

        /// <summary>UTS #39 style skeleton of a label: equal skeletons mean confusable names.</summary>
        public static string Skeleton(string label)
        {
            var folded = Text.StripCombiningMarks(Text.Lower(Text.Normalize(LabelView(label), NormalizationForm.FormKD)));
            var mapped = new StringBuilder(folded.Length);
            foreach (var ch in Text.Elements(folded)) mapped.Append(Confusables.TryGetValue(ch, out var to) ? to : ch);
            return mapped.ToString().Replace("rn", "m").Replace("vv", "w");
        }

        /// <summary>True when the Damerau-Levenshtein (optimal string alignment) distance is at most max.</summary>
        public static bool WithinDistance(string a, string b, int max) =>
            WithinDistanceOf(Text.Elements(a), Text.Elements(b), max);

        private static bool WithinDistanceOf(IReadOnlyList<string> x, IReadOnlyList<string> y, int max)
        {
            if (Math.Abs(x.Count - y.Count) > max) return false;
            var previous = new int[0];
            var current = new int[y.Count + 1];
            for (int j = 0; j <= y.Count; j++) current[j] = j;
            for (int i = 1; i <= x.Count; i++)
            {
                var older = previous;
                previous = current;
                current = new int[y.Count + 1];
                current[0] = i;
                int rowMin = i;
                for (int j = 1; j <= y.Count; j++)
                {
                    int cost = x[i - 1] == y[j - 1] ? 0 : 1;
                    int d = Math.Min(Math.Min(previous[j] + 1, current[j - 1] + 1), previous[j - 1] + cost);
                    if (i > 1 && j > 1 && x[i - 1] == y[j - 2] && x[i - 2] == y[j - 1])
                        d = Math.Min(d, older[j - 2] + 1);
                    current[j] = d;
                    rowMin = Math.Min(rowMin, d);
                }
                if (rowMin > max) return false;
            }
            return current[y.Count] <= max;
        }

        private static string StripHyphens(string label) => label.Replace("-", string.Empty);

        /// <summary>Edit-distance limit for two labels (FR-6.2 a); very short names are exempt.</summary>
        private static int TypoLimit(int a, int b)
        {
            if (Math.Min(a, b) < MinLabelForDistance) return 0;
            return Math.Max(a, b) <= ShortLabel ? 1 : 2;
        }

        private static string? MemberDomain(Member member)
        {
            var compiled = Match.CompileMember(member);
            // An address carries its domain after "@"; other kinds have no "@" and keep the value.
            return compiled == null ? null : compiled.Value.Substring(compiled.Value.IndexOf('@') + 1);
        }

        private static string PairKey(string a, string b) =>
            string.CompareOrdinal(a, b) < 0 ? a + "|" + b : b + "|" + a;

        private static HashSet<string> ExceptionKeys(IReadOnlyList<DomainPair> exceptions)
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            string? Registrable(string raw)
            {
                var domain = Normalize.NormalizeDomain(raw.Substring(raw.LastIndexOf('@') + 1));
                return domain.IsOk ? SplitRegistrable(domain.Value).Domain : null;
            }
            foreach (var pair in exceptions)
            {
                var left = Registrable(pair.A);
                var right = Registrable(pair.B);
                if (left != null && right != null) keys.Add(PairKey(left, right));
            }
            return keys;
        }

        private sealed class Indexed
        {
            internal Indexed(LookalikeReference reference)
            {
                Ref = reference;
                Parts = SplitRegistrable(reference.Domain);
                View = LabelView(Parts.Primary);
                Chars = Text.Elements(View);
            }

            internal LookalikeReference Ref { get; }
            internal Registrable Parts { get; }
            internal string View { get; }
            internal List<string> Chars { get; }
        }

        private static void Add<TKey>(Dictionary<TKey, List<Indexed>> map, TKey key, Indexed item) where TKey : notnull
        {
            if (map.TryGetValue(key, out var list)) list.Add(item);
            else map[key] = new List<Indexed> { item };
        }

        private static List<Indexed> Get<TKey>(Dictionary<TKey, List<Indexed>> map, TKey key) where TKey : notnull =>
            map.TryGetValue(key, out var list) ? list : new List<Indexed>();

        /// <summary>Recipients whose domain resembles a trusted domain without being one.</summary>
        /// <param name="ring">The ring bound to the mail, or null (FR-6.5).</param>
        /// <param name="rings">Every ring, including the bound one.</param>
        public static List<LookalikeMatch> FindLookalikes(
            Ring? ring, IReadOnlyList<Ring> rings, ComposeSnapshot snapshot,
            IReadOnlyList<DomainPair> exceptions, DateTimeOffset now)
        {
            // Trusted references, first source wins, kept in insertion order.
            var refs = new Dictionary<string, LookalikeReference>(StringComparer.Ordinal);
            var order = new List<LookalikeReference>();
            void AddRef(string? domain, ReferenceSource source, string? ringId)
            {
                if (domain == null) return;
                var key = SplitRegistrable(domain).Domain;
                if (refs.ContainsKey(key)) return;
                var reference = new LookalikeReference(key, source, ringId);
                refs[key] = reference;
                order.Add(reference);
            }
            void AddRing(Ring r, ReferenceSource source)
            {
                foreach (var member in r.Members) AddRef(MemberDomain(member), source, r.Id);
            }
            if (ring != null) AddRing(ring, ReferenceSource.Ring);
            var sender = Normalize.SplitAddress(snapshot.From);
            if (sender.IsOk) AddRef(sender.Value.Domain, ReferenceSource.Internal, null);
            foreach (var r in rings)
                if (r.Id != ring?.Id && !Expiry.IsRingExpired(r, now)) AddRing(r, ReferenceSource.OtherRing);

            var allowed = ExceptionKeys(exceptions);
            var indexed = order.Select(r => new Indexed(r)).ToList();
            var bySkeleton = new Dictionary<string, List<Indexed>>(StringComparer.Ordinal);
            var byHyphenless = new Dictionary<string, List<Indexed>>(StringComparer.Ordinal);
            var byPrimary = new Dictionary<string, List<Indexed>>(StringComparer.Ordinal);
            var byLength = new Dictionary<int, List<Indexed>>();
            foreach (var item in indexed)
            {
                Add(bySkeleton, Skeleton(item.Parts.Primary), item);
                Add(byHyphenless, StripHyphens(item.View), item);
                Add(byPrimary, item.Parts.Primary, item);
            }
            foreach (var item in indexed) Add(byLength, item.Chars.Count, item);

            List<Indexed> Typos(List<string> chars)
            {
                var found = new List<Indexed>();
                var joined = string.Concat(chars);
                for (int length = chars.Count - 2; length <= chars.Count + 2; length++)
                {
                    int limit = TypoLimit(chars.Count, length);
                    if (limit == 0) continue;
                    foreach (var item in Get(byLength!, length))
                        if (WithinDistanceOf(chars, item.Chars, limit) && item.View != joined) found.Add(item);
                }
                return found;
            }

            Tuple<LookalikeReference, LookalikeRule>? Classify(string domain)
            {
                var parts = SplitRegistrable(domain);
                if (refs.ContainsKey(parts.Domain)) return null;
                var view = LabelView(parts.Primary);
                var rules = new List<Tuple<LookalikeRule, Func<List<Indexed>>>>
                {
                    Tuple.Create<LookalikeRule, Func<List<Indexed>>>(LookalikeRule.Skeleton,
                        () => Get(bySkeleton, Skeleton(parts.Primary)).Where(i => i.Parts.Primary != parts.Primary).ToList()),
                    Tuple.Create<LookalikeRule, Func<List<Indexed>>>(LookalikeRule.Hyphen,
                        () => Get(byHyphenless, StripHyphens(view)).Where(i => i.View != view).ToList()),
                    Tuple.Create<LookalikeRule, Func<List<Indexed>>>(LookalikeRule.Suffix,
                        () => Get(byPrimary, parts.Primary)),
                    Tuple.Create<LookalikeRule, Func<List<Indexed>>>(LookalikeRule.EditDistance,
                        () => Typos(Text.Elements(view))),
                };
                foreach (var rule in rules)
                {
                    var hit = rule.Item2().FirstOrDefault(i => !allowed.Contains(PairKey(parts.Domain, i.Ref.Domain)));
                    if (hit != null) return Tuple.Create(hit.Ref, rule.Item1);
                }
                return null;
            }

            var cache = new Dictionary<string, Tuple<LookalikeReference, LookalikeRule>?>(StringComparer.Ordinal);
            var output = new List<LookalikeMatch>();
            foreach (var field in Match.Fields)
            {
                foreach (var entry in snapshot.Field(field))
                {
                    var parsed = Normalize.SplitAddress(entry.Address);
                    if (!parsed.IsOk) continue;
                    var domain = SplitRegistrable(parsed.Value.Domain).Domain;
                    if (!cache.TryGetValue(domain, out var found))
                    {
                        found = Classify(parsed.Value.Domain);
                        cache[domain] = found;
                    }
                    if (found != null) output.Add(new LookalikeMatch(field, entry, domain, found.Item1, found.Item2));
                }
            }
            return output;
        }
    }
}
