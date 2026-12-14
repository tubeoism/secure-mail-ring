// Data model, a subset of `smr/1` (plan section 5.3) that the personal MVP uses. Everything here is
// built from untrusted input (the config file, mail items) and validated by ConfigLoader.
using System;
using System.Collections.Generic;

namespace SecureMailRing.Core
{
    public enum MemberKind { Address, Domain, Subdomains }

    public enum FieldName { To, Cc, Bcc }

    /// <summary>Violation modes in increasing strictness (decision D-04).</summary>
    public enum PolicyMode { Warn = 0, Acknowledge = 1, Block = 2 }

    public enum PolicyKey { Outsider, MissingToken, ForeignRingToken, Lookalike }

    public enum InternalDomainPolicy { Allow, Warn, Outsider }

    /// <summary>Send-time verdict: the strictest mode among the findings, or Allow.</summary>
    public enum Verdict { Allow = 0, Warn = 1, Acknowledge = 2, Block = 3 }

    public enum AttachmentKind { File, Item, Cloud }

    public sealed class Member
    {
        public Member(MemberKind kind, string value)
        {
            Kind = kind;
            Value = value ?? throw new ArgumentNullException(nameof(value));
        }

        public MemberKind Kind { get; }
        public string Value { get; }
    }

    public sealed class AttachmentRules
    {
        public IReadOnlyList<string> Tokens { get; set; } = Array.Empty<string>();
        public bool IgnoreInline { get; set; } = true;
        public IReadOnlyList<string> ExemptExtensions { get; set; } = new[] { ".ics", ".vcf" };
    }

    /// <summary>Mode per violation kind; every kind defaults to Warn.</summary>
    public sealed class Policy
    {
        private readonly Dictionary<PolicyKey, PolicyMode> _modes = new Dictionary<PolicyKey, PolicyMode>();

        public PolicyMode this[PolicyKey key]
        {
            get => _modes.TryGetValue(key, out var mode) ? mode : PolicyMode.Warn;
            set => _modes[key] = value;
        }

        public Policy Clone()
        {
            var copy = new Policy();
            foreach (var pair in _modes) copy._modes[pair.Key] = pair.Value;
            return copy;
        }
    }

    public sealed class Ring
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string SubjectTag { get; set; } = string.Empty;
        public IReadOnlyList<Member> Members { get; set; } = Array.Empty<Member>();
        public InternalDomainPolicy InternalDomain { get; set; } = InternalDomainPolicy.Allow;
        public AttachmentRules Attachments { get; set; } = new AttachmentRules();
        public Policy Policy { get; set; } = new Policy();
        /// <summary>ISO 8601 date; the ring is archived after it (E-8). Null means no end.</summary>
        public string? ExpiresAt { get; set; }
    }

    public sealed class DomainPair
    {
        public DomainPair(string a, string b)
        {
            A = a;
            B = b;
        }

        public string A { get; }
        public string B { get; }
    }

    public sealed class Settings
    {
        /// <summary>Global floor: no ring may set a kind below this mode.</summary>
        public Dictionary<PolicyKey, PolicyMode> PolicyFloor { get; set; } = new Dictionary<PolicyKey, PolicyMode>();
        public IReadOnlyList<DomainPair> LookalikeExceptions { get; set; } = Array.Empty<DomainPair>();
        /// <summary>Without a ring, warn about every recipient outside the sender's domain (FR-1.8).</summary>
        public bool CheckExternalWithoutRing { get; set; } = true;
        /// <summary>"vi" or "en".</summary>
        public string Language { get; set; } = "vi";
    }

    public sealed class RecipientEntry
    {
        public RecipientEntry(string address, string displayName, bool resolved)
        {
            Address = address ?? string.Empty;
            DisplayName = displayName ?? string.Empty;
            Resolved = resolved;
        }

        public string Address { get; }
        public string DisplayName { get; }
        public bool Resolved { get; }
    }

    public sealed class AttachmentInfo
    {
        public AttachmentInfo(string name, bool isInline, AttachmentKind kind)
        {
            Name = name ?? string.Empty;
            IsInline = isInline;
            Kind = kind;
        }

        public string Name { get; }
        public bool IsInline { get; }
        public AttachmentKind Kind { get; }
    }

    public sealed class ComposeSnapshot
    {
        public string From { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public IReadOnlyList<RecipientEntry> To { get; set; } = Array.Empty<RecipientEntry>();
        public IReadOnlyList<RecipientEntry> Cc { get; set; } = Array.Empty<RecipientEntry>();
        public IReadOnlyList<RecipientEntry> Bcc { get; set; } = Array.Empty<RecipientEntry>();
        public IReadOnlyList<AttachmentInfo> Attachments { get; set; } = Array.Empty<AttachmentInfo>();

        public IReadOnlyList<RecipientEntry> Field(FieldName field) =>
            field == FieldName.To ? To : field == FieldName.Cc ? Cc : Bcc;
    }

    public sealed class Finding
    {
        public Finding(PolicyKey kind, PolicyMode mode, string subject, FieldName? field,
            string messageKey, IReadOnlyDictionary<string, string> parameters)
        {
            Kind = kind;
            Mode = mode;
            Subject = subject;
            Field = field;
            MessageKey = messageKey;
            Params = parameters;
        }

        public PolicyKey Kind { get; }
        public PolicyMode Mode { get; }
        /// <summary>What the finding is about: an address or a file name.</summary>
        public string Subject { get; }
        public FieldName? Field { get; }
        public string MessageKey { get; }
        public IReadOnlyDictionary<string, string> Params { get; }
    }

    public sealed class EvaluationResult
    {
        public EvaluationResult(IReadOnlyList<Finding> findings, Verdict verdict, Ring? ring, string? suggestedRingId)
        {
            Findings = findings;
            Verdict = verdict;
            Ring = ring;
            SuggestedRingId = suggestedRingId;
        }

        public IReadOnlyList<Finding> Findings { get; }
        public Verdict Verdict { get; }
        /// <summary>The ring the mail was checked against; null when none (or it has expired).</summary>
        public Ring? Ring { get; }
        /// <summary>Best ring for the recipients when the mail has none (D-05).</summary>
        public string? SuggestedRingId { get; }
    }
}
