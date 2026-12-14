// Checks the C# port against fixtures generated from packages/core (com/tools/parity/gen.mjs).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SecureMailRing.Core;
using Xunit;

namespace SecureMailRing.Core.Tests
{
    public class ParityTests
    {
        private static readonly Lazy<JsonValue> Fixtures = new Lazy<JsonValue>(() =>
            Json.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "parity.json"))));

        private static IReadOnlyList<JsonValue> Cases(string name) => Fixtures.Value[name]!.Items;

        private static string Code(AddressError e) =>
            char.ToLowerInvariant(e.ToString()[0]) + e.ToString().Substring(1);

        private static string? Str(JsonValue? v) => v == null || v.Kind == JsonKind.Null ? null : v.String;

        private static void Fail(string kind, string input, string expected, string actual) =>
            Assert.Fail($"{kind}: input [{input}] expected [{expected}] got [{actual}]");

        [Fact]
        public void NormalizeAddress()
        {
            foreach (var c in Cases("normalizeAddress"))
            {
                var r = Normalize.NormalizeAddress(c["input"]!.String);
                var expected = c["ok"]!.Bool ? "ok:" + c["value"]!.String : "err:" + c["error"]!.String;
                var actual = r.IsOk ? "ok:" + r.Value : "err:" + Code(r.Error);
                if (expected != actual) Fail("normalizeAddress", c["input"]!.String, expected, actual);
            }
        }

        [Fact]
        public void NormalizeDomain()
        {
            foreach (var c in Cases("normalizeDomain"))
            {
                var r = Normalize.NormalizeDomain(c["input"]!.String);
                var expected = c["ok"]!.Bool ? "ok:" + c["value"]!.String : "err:" + c["error"]!.String;
                var actual = r.IsOk ? "ok:" + r.Value : "err:" + Code(r.Error);
                if (expected != actual) Fail("normalizeDomain", c["input"]!.String, expected, actual);
            }
        }

        [Fact]
        public void Punycode()
        {
            foreach (var c in Cases("punycodeEncode"))
            {
                var actual = Normalize.PunycodeEncode(c["input"]!.String);
                if (actual != c["output"]!.String) Fail("punycodeEncode", c["input"]!.String, c["output"]!.String, actual);
            }
            foreach (var c in Cases("punycodeDecode"))
            {
                var actual = Normalize.PunycodeDecode(c["input"]!.String);
                var expected = Str(c["output"]);
                if (actual != expected) Fail("punycodeDecode", c["input"]!.String, expected ?? "null", actual ?? "null");
            }
        }

        [Fact]
        public void FoldAndTokens()
        {
            foreach (var c in Cases("foldForMatch"))
            {
                var actual = Attachments.FoldForMatch(c["input"]!.String);
                if (actual != c["output"]!.String) Fail("foldForMatch", c["input"]!.String, c["output"]!.String, actual);
            }
            foreach (var c in Cases("tokenMatches"))
            {
                var actual = Attachments.TokenMatches(c["token"]!.String, c["file"]!.String);
                if (actual != c["output"]!.Bool)
                    Fail("tokenMatches", c["token"]!.String + " | " + c["file"]!.String, c["output"]!.Bool.ToString(), actual.ToString());
            }
        }

        [Fact]
        public void LookalikePrimitives()
        {
            foreach (var c in Cases("skeleton"))
            {
                var actual = Lookalike.Skeleton(c["input"]!.String);
                if (actual != c["output"]!.String) Fail("skeleton", c["input"]!.String, c["output"]!.String, actual);
            }
            foreach (var c in Cases("labelView"))
            {
                var actual = Lookalike.LabelView(c["input"]!.String);
                if (actual != c["output"]!.String) Fail("labelView", c["input"]!.String, c["output"]!.String, actual);
            }
            foreach (var c in Cases("splitRegistrable"))
            {
                var r = Lookalike.SplitRegistrable(c["input"]!.String);
                var expected = $"{c["primary"]!.String}|{c["suffix"]!.String}|{c["domain"]!.String}";
                var actual = $"{r.Primary}|{r.Suffix}|{r.Domain}";
                if (actual != expected) Fail("splitRegistrable", c["input"]!.String, expected, actual);
            }
            foreach (var c in Cases("withinDistance"))
            {
                var actual = Lookalike.WithinDistance(c["a"]!.String, c["b"]!.String, (int)c["max"]!.Number);
                if (actual != c["output"]!.Bool)
                    Fail("withinDistance", $"{c["a"]!.String}|{c["b"]!.String}|{c["max"]!.Number}", c["output"]!.Bool.ToString(), actual.ToString());
            }
        }

        internal static Ring ToRing(JsonValue v)
        {
            var att = v["attachments"]!;
            return new Ring
            {
                Id = v["id"]!.String,
                Name = v["name"]!.String,
                SubjectTag = v["subjectTag"]!.String,
                ExpiresAt = Str(v["expiresAt"]),
                InternalDomain = v["internalDomain"]!.String switch
                {
                    "warn" => InternalDomainPolicy.Warn,
                    "outsider" => InternalDomainPolicy.Outsider,
                    _ => InternalDomainPolicy.Allow,
                },
                Members = v["members"]!.Items.Select(m => new Member(
                    m["kind"]!.String switch { "address" => MemberKind.Address, "domain" => MemberKind.Domain, _ => MemberKind.Subdomains },
                    m["value"]!.String)).ToList(),
                Attachments = new AttachmentRules
                {
                    Tokens = att["tokens"]!.Items.Select(t => t.String).ToList(),
                    IgnoreInline = att["ignoreInline"]!.Bool,
                    ExemptExtensions = att["exemptExtensions"]!.Items.Select(t => t.String).ToList(),
                },
            };
        }

        internal static ComposeSnapshot ToSnapshot(JsonValue v)
        {
            List<RecipientEntry> List(string f) => v[f]!.Items
                .Select(r => new RecipientEntry(r["address"]!.String, r["displayName"]!.String, r["resolved"]!.Bool)).ToList();
            return new ComposeSnapshot
            {
                From = v["from"]!.String,
                Subject = v["subject"]!.String,
                To = List("to"),
                Cc = List("cc"),
                Bcc = List("bcc"),
                Attachments = v["attachments"]!.Items.Select(a => new AttachmentInfo(a["name"]!.String, a["isInline"]!.Bool,
                    a["kind"]!.String == "item" ? AttachmentKind.Item : a["kind"]!.String == "cloud" ? AttachmentKind.Cloud : AttachmentKind.File)).ToList(),
            };
        }

        private static string Lower(object o)
        {
            var s = o.ToString()!;
            return char.ToLowerInvariant(s[0]) + s.Substring(1);
        }

        [Fact]
        public void Scenarios()
        {
            int n = 0;
            foreach (var c in Cases("scenarios"))
            {
                n++;
                var now = DateTimeOffset.Parse(c["now"]!.String, System.Globalization.CultureInfo.InvariantCulture);
                var rings = c["rings"]!.Items.Select(ToRing).ToList();
                var ringId = Str(c["ringId"]);
                var ring = ringId == null ? null : rings.First(r => r.Id == ringId);
                var snapshot = ToSnapshot(c["snapshot"]!);
                var exceptions = c["exceptions"]!.Items.Select(e => new DomainPair(e["a"]!.String, e["b"]!.String)).ToList();

                if (ring != null)
                {
                    var expected = string.Join(";", c["outsiders"]!.Items.Select(o => $"{o["field"]!.String},{o["address"]!.String},{o["reason"]!.String}"));
                    var actual = string.Join(";", Match.FindOutsiders(ring.Members, ring.InternalDomain, snapshot)
                        .Select(o => $"{Lower(o.Field)},{o.Entry.Address},{Lower(o.Reason)}"));
                    Assert.True(expected == actual, $"scenario {n} outsiders\n expected {expected}\n actual   {actual}");

                    var expectedAtt = string.Join(";", c["attachments"]!.Items.Select(a =>
                        $"{a["name"]!.String},{a["status"]!.String},{string.Join("+", a["foreignRingIds"]!.Items.Select(i => i.String))}"));
                    var actualAtt = string.Join(";", Attachments.CheckAttachments(ring, rings, snapshot.Attachments, now)
                        .Select(a => $"{a.Attachment.Name},{Lower(a.Status)},{string.Join("+", a.ForeignRingIds)}"));
                    Assert.True(expectedAtt == actualAtt, $"scenario {n} attachments\n expected {expectedAtt}\n actual   {actualAtt}");
                }

                var expectedLook = string.Join(";", c["lookalikes"]!.Items.Select(x =>
                    $"{x["field"]!.String},{x["address"]!.String},{x["domain"]!.String},{x["reference"]!.String},{x["source"]!.String},{Str(x["ringId"]) ?? "-"},{x["rule"]!.String}"));
                var actualLook = string.Join(";", Lookalike.FindLookalikes(ring, rings, snapshot, exceptions, now)
                    .Select(x => $"{Lower(x.Field)},{x.Entry.Address},{x.Domain},{x.Reference.Domain},{Lower(x.Reference.Source)},{x.Reference.RingId ?? "-"},{Lower(x.Rule)}"));
                Assert.True(expectedLook == actualLook, $"scenario {n} lookalikes\n expected {expectedLook}\n actual   {actualLook}");

                Assert.Equal(Str(c["suggested"]), Suggest.SuggestRing(rings, snapshot, now));
            }
        }
    }
}
