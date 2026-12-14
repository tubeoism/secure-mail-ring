// Attachment name checks (FR-4), ported from packages/core/src/attachments.ts. Only names are read,
// never contents (FR-4.8). Matching is boundary-aware: ABC matches x_ABC.pdf but not ABCD_x.pdf.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace SecureMailRing.Core
{
    public enum AttachmentStatus { Ok, MissingToken, ForeignRingToken }

    public sealed class AttachmentCheck
    {
        internal AttachmentCheck(AttachmentInfo attachment, AttachmentStatus status, IReadOnlyList<string> foreignRingIds)
        {
            Attachment = attachment;
            Status = status;
            ForeignRingIds = foreignRingIds;
        }

        public AttachmentInfo Attachment { get; }
        public AttachmentStatus Status { get; }
        /// <summary>Ids of other rings whose tokens the name carries; only for ForeignRingToken.</summary>
        public IReadOnlyList<string> ForeignRingIds { get; }
    }

    public static class Attachments
    {
        /// <summary>NFC, lower case, then strip diacritics; đ has no decomposition so it is mapped.</summary>
        public static string FoldForMatch(string text)
        {
            var lowered = Text.Lower(Text.Normalize(text, NormalizationForm.FormC));
            return Text.StripCombiningMarks(Text.Normalize(lowered, NormalizationForm.FormD)).Replace('\u0111', 'd');
        }

        private static bool IsWordChar(List<string> hay, int index) =>
            index >= 0 && index < hay.Count && Text.IsLetterOrNumber(hay[index]);

        /// <summary>
        /// Index (in folded code points) of the first boundary-aware occurrence of token, or -1.
        /// A token edge that is itself punctuation (-IA) needs no further boundary.
        /// </summary>
        public static int TokenIndex(string token, string text)
        {
            var needle = Text.Elements(FoldForMatch(Text.JsTrim(token)));
            if (needle.Count == 0) return -1;
            var hay = Text.Elements(FoldForMatch(text));
            bool firstIsWord = Text.IsLetterOrNumber(needle[0]);
            bool lastIsWord = Text.IsLetterOrNumber(needle[needle.Count - 1]);
            for (int i = 0; i + needle.Count <= hay.Count; i++)
            {
                bool same = true;
                for (int k = 0; k < needle.Count && same; k++) same = hay[i + k] == needle[k];
                if (!same) continue;
                bool gluedBefore = firstIsWord && IsWordChar(hay, i - 1);
                bool gluedAfter = lastIsWord && IsWordChar(hay, i + needle.Count);
                if (!gluedBefore && !gluedAfter) return i;
            }
            return -1;
        }

        public static bool TokenMatches(string token, string fileName) => TokenIndex(token, fileName) >= 0;

        private static bool HasExtension(string name, IReadOnlyList<string> extensions)
        {
            var lower = Text.Lower(name);
            foreach (var ext in extensions)
            {
                var e = Text.Lower(Text.JsTrim(ext));
                if (e.Length == 0) continue;
                if (lower.EndsWith(e.StartsWith(".", StringComparison.Ordinal) ? e : "." + e, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        private static bool HasAny(IEnumerable<string> tokens, string name) => tokens.Any(t => TokenMatches(t, name));

        /// <summary>
        /// Per attachment: ForeignRingToken when the name carries another ring's token and none of
        /// the current ring's (FR-4.3); MissingToken when the ring has tokens and none matches; else Ok.
        /// Tokens shared with another ring are not foreign; expired rings are ignored.
        /// </summary>
        public static List<AttachmentCheck> CheckAttachments(
            Ring ring, IReadOnlyList<Ring> otherRings, IReadOnlyList<AttachmentInfo> attachments, DateTimeOffset now)
        {
            var own = ring.Attachments.Tokens;
            var ownFolded = new HashSet<string>(own.Select(t => FoldForMatch(Text.JsTrim(t))), StringComparer.Ordinal);
            var foreign = otherRings
                .Where(r => r.Id != ring.Id && !Expiry.IsRingExpired(r, now))
                .Select(r => new
                {
                    r.Id,
                    Tokens = r.Attachments.Tokens.Where(t => !ownFolded.Contains(FoldForMatch(Text.JsTrim(t)))).ToList(),
                })
                .ToList();
            var output = new List<AttachmentCheck>(attachments.Count);
            foreach (var attachment in attachments)
            {
                var name = attachment.Name;
                if ((attachment.IsInline && ring.Attachments.IgnoreInline) ||
                    HasExtension(name, ring.Attachments.ExemptExtensions) ||
                    HasAny(own, name))
                {
                    output.Add(new AttachmentCheck(attachment, AttachmentStatus.Ok, Array.Empty<string>()));
                    continue;
                }
                var foreignIds = foreign.Where(r => HasAny(r.Tokens, name)).Select(r => r.Id).ToList();
                if (foreignIds.Count > 0)
                    output.Add(new AttachmentCheck(attachment, AttachmentStatus.ForeignRingToken, foreignIds));
                else
                    output.Add(new AttachmentCheck(attachment,
                        own.Count > 0 ? AttachmentStatus.MissingToken : AttachmentStatus.Ok, Array.Empty<string>()));
            }
            return output;
        }
    }
}
