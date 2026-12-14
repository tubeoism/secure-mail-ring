using System;
using System.Collections.Generic;
using System.Linq;
using SecureMailRing.Core;
using Xunit;

namespace SecureMailRing.Core.Tests
{
    public class EvaluateTests
    {
        private static readonly DateTimeOffset Now = new DateTimeOffset(2026, 12, 14, 0, 0, 0, TimeSpan.Zero);

        internal static Ring Ring(string id, string[] members, string[]? tokens = null, Policy? policy = null,
            InternalDomainPolicy internalDomain = InternalDomainPolicy.Allow, string? expires = null) => new Ring
        {
            Id = id,
            Name = "Ring " + id,
            SubjectTag = "[" + id + "]",
            Members = members.Select(m => m.Contains("@") ? new Member(MemberKind.Address, m)
                : m.StartsWith("*.") ? new Member(MemberKind.Subdomains, m) : new Member(MemberKind.Domain, m)).ToList(),
            Attachments = new AttachmentRules { Tokens = tokens ?? Array.Empty<string>() },
            Policy = policy ?? new Policy(),
            InternalDomain = internalDomain,
            ExpiresAt = expires,
        };

        internal static ComposeSnapshot Mail(string[] to, string[]? cc = null, string[]? files = null, string from = "toi@kiemtoan.vn") =>
            new ComposeSnapshot
            {
                From = from,
                To = to.Select(a => new RecipientEntry(a.Contains("@") ? a : "", a.Contains("@") ? "" : a, a.Contains("@"))).ToList(),
                Cc = (cc ?? Array.Empty<string>()).Select(a => new RecipientEntry(a, "", true)).ToList(),
                Attachments = (files ?? Array.Empty<string>()).Select(f => new AttachmentInfo(f, false, AttachmentKind.File)).ToList(),
            };

        [Fact]
        public void CleanMailInRingIsAllowed()
        {
            var ring = Ring("A", new[] { "abccorp.vn" }, new[] { "ABC" });
            var result = Evaluator.Evaluate(ring, new[] { ring }, new Settings(), Mail(new[] { "x@abccorp.vn", "dong.nghiep@kiemtoan.vn" }, files: new[] { "ABC bao cao.pdf" }), Now);
            Assert.Equal(Verdict.Allow, result.Verdict);
            Assert.Empty(result.Findings);
            Assert.Same(ring, result.Ring);
            Assert.Null(result.SuggestedRingId);
        }

        [Fact]
        public void OutsiderUsesRingPolicy()
        {
            var policy = new Policy { [PolicyKey.Outsider] = PolicyMode.Block };
            var ring = Ring("A", new[] { "abccorp.vn" }, policy: policy);
            var result = Evaluator.Evaluate(ring, new[] { ring }, new Settings(), Mail(new[] { "x@abccorp.vn" }, cc: new[] { "y@gmail.com" }), Now);
            var f = Assert.Single(result.Findings);
            Assert.Equal(PolicyKey.Outsider, f.Kind);
            Assert.Equal(PolicyMode.Block, f.Mode);
            Assert.Equal(FieldName.Cc, f.Field);
            Assert.Equal("finding.outsider", f.MessageKey);
            Assert.Equal("CC", f.Params["field"]);
            Assert.Equal(Verdict.Block, result.Verdict);
        }

        [Fact]
        public void UnresolvedRecipientShowsDisplayName()
        {
            var ring = Ring("A", new[] { "abccorp.vn" });
            var result = Evaluator.Evaluate(ring, new[] { ring }, new Settings(), Mail(new[] { "Nguyen Van A" }), Now);
            var f = Assert.Single(result.Findings);
            Assert.Equal("finding.outsider.unresolved", f.MessageKey);
            Assert.Equal("Nguyen Van A", f.Subject);
        }

        [Fact]
        public void InternalWarnIsRaisedOnlyByFloor()
        {
            var policy = new Policy { [PolicyKey.Outsider] = PolicyMode.Block };
            var ring = Ring("A", new[] { "abccorp.vn" }, policy: policy, internalDomain: InternalDomainPolicy.Warn);
            var mail = Mail(new[] { "dong.nghiep@kiemtoan.vn" });
            var f = Assert.Single(Evaluator.Evaluate(ring, new[] { ring }, new Settings(), mail, Now).Findings);
            Assert.Equal(PolicyMode.Warn, f.Mode);

            var settings = new Settings();
            settings.PolicyFloor[PolicyKey.Outsider] = PolicyMode.Acknowledge;
            f = Assert.Single(Evaluator.Evaluate(ring, new[] { ring }, settings, mail, Now).Findings);
            Assert.Equal(PolicyMode.Acknowledge, f.Mode);
        }

        [Fact]
        public void FloorRaisesRingPolicy()
        {
            var ring = Ring("A", new[] { "abccorp.vn" }, new[] { "ABC" });
            var settings = new Settings();
            settings.PolicyFloor[PolicyKey.MissingToken] = PolicyMode.Block;
            var result = Evaluator.Evaluate(ring, new[] { ring }, settings, Mail(new[] { "x@abccorp.vn" }, files: new[] { "hop dong.pdf" }), Now);
            var f = Assert.Single(result.Findings);
            Assert.Equal(PolicyKey.MissingToken, f.Kind);
            Assert.Equal(PolicyMode.Block, f.Mode);
            Assert.Equal("hop dong.pdf", f.Params["file"]);
        }

        [Fact]
        public void ForeignTokenNamesOtherRing()
        {
            var a = Ring("A", new[] { "abccorp.vn" }, new[] { "ABC" });
            var b = Ring("B", new[] { "xyz.vn" }, new[] { "XYZ" });
            var result = Evaluator.Evaluate(a, new[] { a, b }, new Settings(), Mail(new[] { "x@abccorp.vn" }, files: new[] { "XYZ bao cao.pdf" }), Now);
            var f = Assert.Single(result.Findings);
            Assert.Equal(PolicyKey.ForeignRingToken, f.Kind);
            Assert.Equal("Ring B", f.Params["ring"]);
        }

        [Fact]
        public void LookalikeIsReportedWithReference()
        {
            var ring = Ring("A", new[] { "abccorp.vn" });
            var result = Evaluator.Evaluate(ring, new[] { ring }, new Settings(), Mail(new[] { "x@abccrop.vn" }), Now);
            Assert.Contains(result.Findings, f => f.Kind == PolicyKey.Lookalike && f.Params["similarTo"] == "abccorp.vn" && f.Params["ring"] == "Ring A");
            Assert.Contains(result.Findings, f => f.Kind == PolicyKey.Outsider);
        }

        [Fact]
        public void NoRingChecksExternalAndSuggests()
        {
            var a = Ring("A", new[] { "abccorp.vn" });
            var result = Evaluator.Evaluate(null, new[] { a }, new Settings(), Mail(new[] { "x@abccorp.vn", "dn@kiemtoan.vn" }), Now);
            var f = Assert.Single(result.Findings);
            Assert.Equal("finding.outsider.noRing", f.MessageKey);
            Assert.Equal("A", result.SuggestedRingId);
            Assert.Null(result.Ring);
        }

        [Fact]
        public void NoRingWithoutExternalCheckIsQuiet()
        {
            var settings = new Settings { CheckExternalWithoutRing = false };
            var result = Evaluator.Evaluate(null, Array.Empty<Ring>(), settings, Mail(new[] { "x@gmail.com" }), Now);
            Assert.Empty(result.Findings);
            Assert.Equal(Verdict.Allow, result.Verdict);
        }

        [Fact]
        public void ExpiredRingCountsAsNone()
        {
            var ring = Ring("A", new[] { "abccorp.vn" }, new[] { "ABC" }, expires: "2025-01-01");
            var result = Evaluator.Evaluate(ring, new[] { ring }, new Settings(), Mail(new[] { "x@abccorp.vn" }, files: new[] { "a.pdf" }), Now);
            Assert.Null(result.Ring);
            Assert.All(result.Findings, f => Assert.Equal("finding.outsider.noRing", f.MessageKey));
        }

        [Fact]
        public void VerdictIsStrictestMode()
        {
            var policy = new Policy { [PolicyKey.Outsider] = PolicyMode.Acknowledge };
            var ring = Ring("A", new[] { "abccorp.vn" }, new[] { "ABC" }, policy);
            var result = Evaluator.Evaluate(ring, new[] { ring }, new Settings(), Mail(new[] { "y@gmail.com" }, files: new[] { "x.pdf" }), Now);
            Assert.Equal(Verdict.Acknowledge, result.Verdict);
            Assert.Equal(2, result.Findings.Count);
        }

        [Fact]
        public void ReadmeQuickTestScenario()
        {
            var policy = new Policy { [PolicyKey.Outsider] = PolicyMode.Acknowledge, [PolicyKey.Lookalike] = PolicyMode.Block };
            var ring = Ring("KH-TEST", new[] { "gmail.com" }, new[] { "TEST" }, policy);
            var rings = new[] { ring };
            var ok = Evaluator.Evaluate(ring, rings, new Settings(), Mail(new[] { "toi@gmail.com" }, files: new[] { "TEST bao cao.txt" }, from: "toi@tunt.example"), Now);
            Assert.Equal(Verdict.Allow, ok.Verdict);
            var cc = Evaluator.Evaluate(ring, rings, new Settings(), Mail(new[] { "toi@gmail.com" }, cc: new[] { "ai@outlook.com" }, files: new[] { "TEST bao cao.txt" }, from: "toi@tunt.example"), Now);
            Assert.Equal(Verdict.Acknowledge, cc.Verdict);
            var look = Evaluator.Evaluate(ring, rings, new Settings(), Mail(new[] { "ban@gmai1.com" }, from: "toi@tunt.example"), Now);
            Assert.Equal(Verdict.Block, look.Verdict);
            Assert.Contains(look.Findings, f => f.Kind == PolicyKey.Lookalike && f.Params["similarTo"] == "gmail.com");
        }

        [Fact]
        public void PolicyHelpers()
        {
            var strict = PolicyRules.StrictPreset();
            Assert.Equal(PolicyMode.Block, strict[PolicyKey.Lookalike]);
            Assert.Equal(PolicyMode.Acknowledge, strict[PolicyKey.Outsider]);
            Assert.Equal(PolicyMode.Block, PolicyRules.Stricter(PolicyMode.Block, PolicyMode.Warn));
            Assert.Equal(Verdict.Warn, PolicyRules.ToVerdict(PolicyMode.Warn));
            var floored = PolicyRules.ApplyFloor(strict, new Dictionary<PolicyKey, PolicyMode> { [PolicyKey.Outsider] = PolicyMode.Warn });
            Assert.Equal(PolicyMode.Acknowledge, floored[PolicyKey.Outsider]);
        }
    }
}
