// Ring membership matching (FR-1.2, FR-1.6, FR-1.7), ported from packages/core/src/match.ts.
// Domains are compared by whole labels from the right, never by substring.
using System;
using System.Collections.Generic;

namespace SecureMailRing.Core
{
    public sealed class CompiledMember
    {
        internal CompiledMember(MemberKind kind, string value)
        {
            Kind = kind;
            Value = value;
        }

        public MemberKind Kind { get; }
        /// <summary>A normalised address or a normalised domain.</summary>
        public string Value { get; }
    }

    public enum OutsiderReason { Unresolved, Outside, Internal }

    public sealed class Outsider
    {
        internal Outsider(FieldName field, RecipientEntry entry, OutsiderReason reason)
        {
            Field = field;
            Entry = entry;
            Reason = reason;
        }

        public FieldName Field { get; }
        public RecipientEntry Entry { get; }
        public OutsiderReason Reason { get; }
    }

    public static class Match
    {
        internal static readonly FieldName[] Fields = { FieldName.To, FieldName.Cc, FieldName.Bcc };
        private const string SubdomainPrefix = "*.";

        /// <summary>A subdomains value may be written abccorp.vn or *.abccorp.vn. Unparseable gives null.</summary>
        public static CompiledMember? CompileMember(Member member)
        {
            if (member.Kind == MemberKind.Address)
            {
                var address = Normalize.NormalizeAddress(member.Value);
                return address.IsOk ? new CompiledMember(MemberKind.Address, address.Value) : null;
            }
            var raw = Text.JsTrim(member.Value);
            var baseValue = member.Kind == MemberKind.Subdomains && raw.StartsWith(SubdomainPrefix, StringComparison.Ordinal)
                ? raw.Substring(2)
                : raw;
            var domain = Normalize.NormalizeDomain(baseValue);
            return domain.IsOk ? new CompiledMember(member.Kind, domain.Value) : null;
        }

        /// <summary>True when domain ends with the whole labels of base and has at least one more.</summary>
        public static bool IsStrictSubdomain(string domain, string baseDomain)
        {
            var d = Normalize.DomainLabels(domain);
            var b = Normalize.DomainLabels(baseDomain);
            if (d.Length <= b.Length) return false;
            for (int i = 0; i < b.Length; i++) if (d[i] != b[i]) return false;
            return true;
        }

        public static bool MatchCompiled(CompiledMember member, ParsedAddress address)
        {
            switch (member.Kind)
            {
                case MemberKind.Address: return member.Value == address.Address;
                case MemberKind.Domain: return member.Value == address.Domain;
                default: return IsStrictSubdomain(address.Domain, member.Value);
            }
        }

        public static bool MatchMember(Member member, string address)
        {
            var compiled = CompileMember(member);
            var parsed = Normalize.SplitAddress(address);
            return compiled != null && parsed.IsOk && MatchCompiled(compiled, parsed.Value);
        }

        /// <summary>Hash-indexed lookup: first member in list order that matches the address.</summary>
        public sealed class MemberIndex
        {
            private readonly IReadOnlyList<Member> _members;
            private readonly Dictionary<string, int> _exact = new Dictionary<string, int>(StringComparer.Ordinal);
            private readonly Dictionary<string, int> _domains = new Dictionary<string, int>(StringComparer.Ordinal);
            private readonly Dictionary<string, int> _subdomains = new Dictionary<string, int>(StringComparer.Ordinal);

            internal MemberIndex(IReadOnlyList<Member> members)
            {
                _members = members;
                for (int i = 0; i < members.Count; i++)
                {
                    var compiled = CompileMember(members[i]);
                    if (compiled == null) continue;
                    var table = compiled.Kind == MemberKind.Address ? _exact
                        : compiled.Kind == MemberKind.Domain ? _domains : _subdomains;
                    if (!table.ContainsKey(compiled.Value)) table[compiled.Value] = i;
                }
            }

            public Member? Find(string address)
            {
                var parsed = Normalize.SplitAddress(address);
                if (!parsed.IsOk) return null;
                var domain = parsed.Value.Domain;
                int best = int.MaxValue;
                if (_exact.TryGetValue(parsed.Value.Address, out var hit)) best = Math.Min(best, hit);
                if (_domains.TryGetValue(domain, out hit)) best = Math.Min(best, hit);
                var labels = Normalize.DomainLabels(domain);
                for (int n = 1; n < labels.Length; n++)
                {
                    var parts = new string[n];
                    for (int k = 0; k < n; k++) parts[k] = labels[n - 1 - k];
                    if (_subdomains.TryGetValue(string.Join(".", parts), out hit)) best = Math.Min(best, hit);
                }
                return best == int.MaxValue ? null : _members[best];
            }
        }

        public static MemberIndex CreateMemberIndex(IReadOnlyList<Member> members) => new MemberIndex(members);

        /// <summary>Recipients of To, CC and BCC that the ring does not cover, in field then list order.</summary>
        public static List<Outsider> FindOutsiders(
            IReadOnlyList<Member> members, InternalDomainPolicy internalDomain, ComposeSnapshot snapshot)
        {
            var index = CreateMemberIndex(members);
            var sender = Normalize.SplitAddress(snapshot.From);
            var output = new List<Outsider>();
            foreach (var field in Fields)
            {
                foreach (var entry in snapshot.Field(field))
                {
                    var parsed = Normalize.SplitAddress(entry.Address);
                    if (!parsed.IsOk)
                    {
                        output.Add(new Outsider(field, entry, OutsiderReason.Unresolved));
                        continue;
                    }
                    if (index.Find(entry.Address) != null) continue;
                    bool isInternal = sender.IsOk && internalDomain != InternalDomainPolicy.Outsider &&
                                      sender.Value.Domain == parsed.Value.Domain;
                    if (isInternal && internalDomain == InternalDomainPolicy.Allow) continue;
                    output.Add(new Outsider(field, entry, isInternal ? OutsiderReason.Internal : OutsiderReason.Outside));
                }
            }
            return output;
        }
    }
}
