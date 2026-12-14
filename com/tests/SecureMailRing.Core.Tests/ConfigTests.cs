using System.Linq;
using SecureMailRing.Core;
using Xunit;

namespace SecureMailRing.Core.Tests
{
    public class JsonTests
    {
        [Fact]
        public void ParsesAllKinds()
        {
            var v = Json.Parse("\uFEFF{ \"a\": [1, -2.5e2, true, false, null], \"s\": \"x\\\"\\\\\\/\\b\\f\\n\\r\\t\\u0111\" }");
            Assert.Equal(JsonKind.Object, v.Kind);
            var a = v["a"]!.Items;
            Assert.Equal(1, a[0].Number);
            Assert.Equal(-250, a[1].Number);
            Assert.True(a[2].Bool);
            Assert.False(a[3].Bool);
            Assert.Equal(JsonKind.Null, a[4].Kind);
            Assert.Equal("x\"\\/\b\f\n\r\t\u0111", v["s"]!.String);
            Assert.Null(v["missing"]);
            Assert.Empty(Json.Parse("[]").Items);
            Assert.Empty(Json.Parse("{}").Members);
            Assert.Equal(0, Json.Parse("0").Number);
        }

        [Theory]
        [InlineData("")]
        [InlineData("{")]
        [InlineData("{\"a\" 1}")]
        [InlineData("{\"a\":1,}")]
        [InlineData("{a:1}")]
        [InlineData("[1 2]")]
        [InlineData("[1,")]
        [InlineData("\"abc")]
        [InlineData("\"\\x\"")]
        [InlineData("\"\\u12\"")]
        [InlineData("\"\\uZZZZ\"")]
        [InlineData("tru")]
        [InlineData("-")]
        [InlineData("1.")]
        [InlineData("1e")]
        [InlineData("1 2")]
        [InlineData("@")]
        [InlineData("{\"a\":1,\"a\":2}")]
        [InlineData("\"a\nb\"")]
        public void RejectsBadJson(string text)
        {
            Assert.Throws<JsonException>(() => Json.Parse(text));
        }

        [Fact]
        public void ReportsLineAndColumn()
        {
            var e = Assert.Throws<JsonException>(() => Json.Parse("{\n  \"a\": tx\n}"));
            Assert.Equal(2, e.Line);
            Assert.Contains("dòng 2", e.Message);
        }

        [Fact]
        public void LimitsDepthAndSize()
        {
            Assert.Throws<JsonException>(() => Json.Parse(new string('[', 40) + new string(']', 40)));
            Assert.Throws<JsonException>(() => Json.Parse("\"" + new string('a', Json.MaxLength) + "\""));
        }
    }

    public class ConfigLoaderTests
    {
        private const string Sample = @"{
  ""schema"": ""smr-com/1"",
  ""settings"": {
    ""language"": ""en"",
    ""checkExternalWithoutRing"": false,
    ""policyFloor"": { ""lookalike"": ""acknowledge"" },
    ""lookalikeExceptions"": [ [""abccorp.vn"", ""abccorp.com""], { ""a"": ""x.vn"", ""b"": ""y.vn"" } ]
  },
  ""rings"": [
    {
      ""id"": ""KH-ABC"",
      ""name"": ""Khách hàng ABC"",
      ""subjectTag"": ""[KH-ABC]"",
      ""members"": [""abccorp.vn"", ""*.abcgroup.com"", ""ke.toan@xyz.com"", { ""kind"": ""subdomains"", ""value"": ""abc.vn"" }],
      ""tokens"": [""ABC""],
      ""exemptExtensions"": [""ics"", "".VCF""],
      ""ignoreInline"": false,
      ""internalDomain"": ""warn"",
      ""expiresAt"": ""2027-06-30"",
      ""policy"": { ""outsider"": ""block"", ""missingToken"": ""acknowledge"" }
    },
    { ""id"": ""KH-XYZ"", ""members"": [""xyz.vn""], ""expiresAt"": null }
  ]
}";

        [Fact]
        public void LoadsSample()
        {
            var c = ConfigLoader.Load(Sample);
            Assert.Empty(c.Errors);
            Assert.Equal("en", c.Settings.Language);
            Assert.False(c.Settings.CheckExternalWithoutRing);
            Assert.Equal(PolicyMode.Acknowledge, c.Settings.PolicyFloor[PolicyKey.Lookalike]);
            Assert.Equal(2, c.Settings.LookalikeExceptions.Count);
            Assert.Equal(2, c.Rings.Count);
            var r = c.Rings[0];
            Assert.Equal("Khách hàng ABC", r.Name);
            Assert.Equal(new[] { MemberKind.Domain, MemberKind.Subdomains, MemberKind.Address, MemberKind.Subdomains }, r.Members.Select(m => m.Kind));
            Assert.Equal(new[] { ".ics", ".vcf" }, r.Attachments.ExemptExtensions);
            Assert.False(r.Attachments.IgnoreInline);
            Assert.Equal(InternalDomainPolicy.Warn, r.InternalDomain);
            Assert.Equal("2027-06-30", r.ExpiresAt);
            Assert.Equal(PolicyMode.Block, r.Policy[PolicyKey.Outsider]);
            Assert.Equal(PolicyMode.Acknowledge, r.Policy[PolicyKey.MissingToken]);
            Assert.Equal(PolicyMode.Warn, r.Policy[PolicyKey.Lookalike]);
            Assert.Equal("KH-XYZ", c.Rings[1].Name);
            Assert.Equal("", c.Rings[1].SubjectTag);
        }

        [Fact]
        public void ShippedSampleLoads()
        {
            var path = System.IO.Path.Combine(System.AppContext.BaseDirectory, "config.sample.json");
            var c = ConfigLoader.Load(System.IO.File.ReadAllText(path));
            Assert.Empty(c.Errors);
            Assert.Single(c.Rings);
        }

        [Theory]
        [InlineData("not json")]
        [InlineData("[]")]
        [InlineData("{}")]
        [InlineData("{\"schema\":\"smr/1\"}")]
        public void RejectsWholeFile(string text)
        {
            var c = ConfigLoader.Load(text);
            Assert.Empty(c.Rings);
            Assert.Single(c.Errors);
        }

        [Fact]
        public void DropsOnlyBrokenRings()
        {
            var c = ConfigLoader.Load(@"{""schema"":""smr-com/1"",""extra"":1,""rings"":[
              {""id"":""OK"",""members"":[""a.vn""]},
              {""id"":""OK"",""members"":[""b.vn""]},
              {""members"":[""c.vn""]},
              {""id"":""BADM"",""members"":[""a b.vn"", 5, {""kind"":""x"",""value"":""y""}]},
              {""id"":""BADP"",""members"":[],""policy"":{""outsider"":""deny"",""firstTime"":""warn""}},
              {""id"":""BADF"",""members"":[],""internalDomain"":""x"",""ignoreInline"":1,""tokens"":[""""],""foo"":1},
              {""id"":""NOM""},
              {""id"":""BADT"",""members"":""a.vn"",""tokens"":""x""},
              5
            ]}");
            Assert.Single(c.Rings);
            Assert.Equal("OK", c.Rings[0].Id);
            Assert.Contains(c.Errors, e => e.Contains("extra"));
            Assert.Contains(c.Errors, e => e.Contains("bị trùng"));
            Assert.Contains(c.Errors, e => e.Contains("thiếu \"id\""));
            Assert.Contains(c.Errors, e => e.Contains("BADM") && e.Contains("thành viên"));
            Assert.Contains(c.Errors, e => e.Contains("BADP") && e.Contains("firstTime"));
            Assert.Contains(c.Errors, e => e.Contains("BADF") && e.Contains("foo"));
            Assert.Contains(c.Errors, e => e.Contains("NOM") && e.Contains("members"));
            Assert.Contains(c.Errors, e => e.Contains("Ring thứ 9"));
        }

        [Fact]
        public void ReportsBadSettings()
        {
            var c = ConfigLoader.Load(@"{""schema"":""smr-com/1"",""settings"":{""language"":""fr"",""checkExternalWithoutRing"":""yes"",
              ""policyFloor"":[],""lookalikeExceptions"":[[""a""],{""a"":1}],""x"":1}, ""rings"": {}}");
            Assert.Equal("vi", c.Settings.Language);
            Assert.True(c.Settings.CheckExternalWithoutRing);
            Assert.Equal(7, c.Errors.Count);
            Assert.Contains(c.Errors, e => e.Contains("\"rings\" phải là một mảng"));

            c = ConfigLoader.Load(@"{""schema"":""smr-com/1"",""settings"":[],""rings"":[{""id"":""" + new string('x', 65) + @""",""members"":[]}]}");
            Assert.Equal(2, c.Errors.Count);
            Assert.Contains(c.Errors, e => e.Contains("dài quá"));
        }

        [Fact]
        public void EnforcesListLimits()
        {
            var members = string.Join(",", Enumerable.Range(0, ConfigLoader.Limits.Members + 1).Select(i => $"\"m{i}.vn\""));
            var c = ConfigLoader.Load(@"{""schema"":""smr-com/1"",""rings"":[{""id"":""A"",""members"":[" + members + "]}]}");
            Assert.Empty(c.Rings);
            Assert.Contains(c.Errors, e => e.Contains("quá"));
        }
    }

    public class MessagesTests
    {
        [Fact]
        public void RendersBothLanguages()
        {
            var f = new Finding(PolicyKey.Lookalike, PolicyMode.Block, "x@abccrop.vn", FieldName.To, "finding.lookalike",
                new System.Collections.Generic.Dictionary<string, string> { ["address"] = "x@abccrop.vn", ["similarTo"] = "abccorp.vn", ["ring"] = "ABC" });
            Assert.Equal("x@abccrop.vn có domain rất giống abccorp.vn (ring ABC)", Messages.Describe("vi", f));
            Assert.Equal("x@abccrop.vn has a domain very similar to abccorp.vn (ring ABC)", Messages.Describe("en", f));
            var g = new Finding(PolicyKey.Lookalike, PolicyMode.Warn, "a", null, "finding.lookalike",
                new System.Collections.Generic.Dictionary<string, string> { ["address"] = "a", ["similarTo"] = "b", ["ring"] = "" });
            Assert.Equal("a có domain rất giống b", Messages.Describe("vi", g));
            Assert.Equal("Chặn", Messages.Mode("vi", PolicyMode.Block));
            Assert.Equal("Confirm", Messages.Mode("en", PolicyMode.Acknowledge));
            Assert.Equal("Warning", Messages.Mode("en", PolicyMode.Warn));
            Assert.Equal("no.such.key", Messages.Get("en", "no.such.key"));
            Assert.Equal("Gửi", Messages.Get("vi", "no.such", null).Replace("no.such", "Gửi"));
        }
    }
}
