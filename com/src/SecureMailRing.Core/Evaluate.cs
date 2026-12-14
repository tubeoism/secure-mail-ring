// The send-time decision (plan section 5.2), MVP subset of packages/core/src/evaluate.ts: F1
// outsiders, F4 file tokens and F6 look-alikes feed one list of findings, each with its effective
// mode, and one verdict. Findings carry message keys and parameters, never text.
using System;
using System.Collections.Generic;
using System.Linq;

namespace SecureMailRing.Core
{
    public static class Evaluator
    {
        private static string Label(FieldName field) => field.ToString().ToUpperInvariant();

        private static string RingName(IReadOnlyList<Ring> rings, string? id) =>
            rings.FirstOrDefault(r => r.Id == id)?.Name ?? string.Empty;

        private static Dictionary<string, string> P(params string[] pairs)
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < pairs.Length; i += 2) d[pairs[i]] = pairs[i + 1];
            return d;
        }

        /// <param name="ring">Ring bound to the mail, or null when none.</param>
        /// <param name="allRings">Every configured ring, including the bound one.</param>
        public static EvaluationResult Evaluate(
            Ring? ring, IReadOnlyList<Ring> allRings, Settings settings, ComposeSnapshot snapshot, DateTimeOffset now)
        {
            // An archived ring (E-8) is treated as no ring: its members left the engagement.
            var active = ring != null && !Expiry.IsRingExpired(ring, now) ? ring : null;
            var floor = settings.PolicyFloor;
            var policy = PolicyRules.ApplyFloor(active?.Policy ?? new Policy(), floor);
            var findings = new List<Finding>();

            if (active != null || settings.CheckExternalWithoutRing)
            {
                var outsiders = Match.FindOutsiders(
                    active?.Members ?? Array.Empty<Member>(),
                    active?.InternalDomain ?? InternalDomainPolicy.Allow,
                    snapshot);
                foreach (var o in outsiders)
                {
                    var who = o.Reason == OutsiderReason.Unresolved
                        ? (o.Entry.DisplayName.Length > 0 ? o.Entry.DisplayName : o.Entry.Address)
                        : o.Entry.Address;
                    // A colleague outside the ring under internalDomain "warn" is Warn, raised by the floor only.
                    var mode = o.Reason == OutsiderReason.Internal
                        ? PolicyRules.Stricter(PolicyMode.Warn, floor.TryGetValue(PolicyKey.Outsider, out var f) ? f : PolicyMode.Warn)
                        : policy[PolicyKey.Outsider];
                    var key = o.Reason == OutsiderReason.Unresolved ? "finding.outsider.unresolved"
                        : active == null ? "finding.outsider.noRing" : "finding.outsider";
                    findings.Add(new Finding(PolicyKey.Outsider, mode, who, o.Field, key,
                        P("address", who, "field", Label(o.Field))));
                }
            }

            if (active != null)
            {
                var checks = Attachments.CheckAttachments(active, allRings, snapshot.Attachments, now);
                foreach (var c in checks.Where(c => c.Status == AttachmentStatus.MissingToken))
                    findings.Add(new Finding(PolicyKey.MissingToken, policy[PolicyKey.MissingToken], c.Attachment.Name, null,
                        "finding.missingToken", P("file", c.Attachment.Name)));
                foreach (var c in checks.Where(c => c.Status == AttachmentStatus.ForeignRingToken))
                    findings.Add(new Finding(PolicyKey.ForeignRingToken, policy[PolicyKey.ForeignRingToken], c.Attachment.Name, null,
                        "finding.foreignRingToken",
                        P("file", c.Attachment.Name, "ring", string.Join(", ", c.ForeignRingIds.Select(id => RingName(allRings, id))))));
            }

            foreach (var m in Lookalike.FindLookalikes(active, allRings, snapshot, settings.LookalikeExceptions, now))
                findings.Add(new Finding(PolicyKey.Lookalike, policy[PolicyKey.Lookalike], m.Entry.Address, m.Field,
                    "finding.lookalike",
                    P("address", m.Entry.Address, "similarTo", m.Reference.Domain, "ring", RingName(allRings, m.Reference.RingId))));

            var verdict = Verdict.Allow;
            foreach (var finding in findings)
            {
                var v = PolicyRules.ToVerdict(finding.Mode);
                if (v > verdict) verdict = v;
            }
            var suggested = active == null ? Suggest.SuggestRing(allRings, snapshot, now) : null;
            return new EvaluationResult(findings, verdict, active, suggested);
        }
    }
}
