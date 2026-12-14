using System;
using SecureMailRing.Core;
using Xunit;

namespace SecureMailRing.Core.Tests
{
    public class RingBindingTests
    {
        private static readonly DateTimeOffset Now = new DateTimeOffset(2026, 12, 14, 0, 0, 0, TimeSpan.Zero);
        private static readonly Ring A = EvaluateTests.Ring("A", new[] { "a.vn" });
        private static readonly Ring B = EvaluateTests.Ring("B", new[] { "b.vn" });
        private static readonly Ring Old = EvaluateTests.Ring("OLD", new[] { "o.vn" }, expires: "2020-01-01");

        [Fact]
        public void StoredIdWins()
        {
            Assert.Same(B, RingBinding.Resolve("B", "[A] hop", new[] { A, B }, Now));
        }

        [Fact]
        public void ExpiredStoredIdFallsBackToTag()
        {
            Assert.Same(A, RingBinding.Resolve("OLD", "RE: [A] hop", new[] { A, Old }, Now));
        }

        [Fact]
        public void EarliestTagWins()
        {
            Assert.Same(B, RingBinding.Resolve(null, "[B] va [A]", new[] { A, B }, Now));
            Assert.Null(RingBinding.Resolve(null, "khong co tag", new[] { A, B }, Now));
            Assert.Null(RingBinding.Resolve("", null, new[] { Old }, Now));
        }

        [Fact]
        public void TagIsBoundaryAware()
        {
            var ring = EvaluateTests.Ring("KT", new[] { "a.vn" });
            ring.SubjectTag = "KT";
            Assert.Null(RingBinding.FindByTag("KTX bao cao", new[] { ring }, Now));
            Assert.Same(ring, RingBinding.FindByTag("Bao cao KT 2026", new[] { ring }, Now));
        }

        [Theory]
        [InlineData("Hop dong", "[A] Hop dong")]
        [InlineData("RE: Hop dong", "RE: [A] Hop dong")]
        [InlineData("RE: FW: Hop dong", "RE: FW: [A] Hop dong")]
        [InlineData("TR : Hop dong", "TR : [A] Hop dong")]
        [InlineData("", "[A]")]
        [InlineData("RE: [A] Hop dong", "RE: [A] Hop dong")]
        public void ApplyTag(string subject, string expected)
        {
            Assert.Equal(expected, RingBinding.ApplyTag(subject, "[A]"));
        }

        [Fact]
        public void ApplyEmptyTagKeepsSubject()
        {
            Assert.Equal("x", RingBinding.ApplyTag("x", " "));
            Assert.Equal("", RingBinding.ApplyTag(null, ""));
        }

        [Theory]
        [InlineData("[A] Hop dong", "Hop dong")]
        [InlineData("RE: [a] Hop dong", "RE: Hop dong")]
        [InlineData("Hop dong [A]", "Hop dong")]
        [InlineData("Hop dong", "Hop dong")]
        public void RemoveTag(string subject, string expected)
        {
            Assert.Equal(expected, RingBinding.RemoveTag(subject, "[A]"));
            Assert.Equal(subject, RingBinding.RemoveTag(subject, ""));
        }
    }
}
