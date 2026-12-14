// Binding a mail to a ring (FR-1.3, FR-1.5): the subject tag is the carrier that survives reply and
// forward; the add-in also stores the ring id in a user property of the item.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace SecureMailRing.Core
{
    public static class RingBinding
    {
        // Reply and forward prefixes, repeated: "RE: FW: ...". Several languages Outlook uses.
        private static readonly Regex Prefixes = new Regex(
            @"^(\s*(re|fw|fwd|tr|aw|wg|sv|vs|rv|res|enc)\s*(\[\d+\])?\s*:\s*)+",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>
        /// The ring a mail belongs to: the stored ring id when it names a live ring, else the ring whose
        /// subject tag appears first in the subject (boundary-aware, like file tokens). Null when none.
        /// </summary>
        public static Ring? Resolve(string? storedRingId, string? subject, IReadOnlyList<Ring> rings, DateTimeOffset now)
        {
            if (!string.IsNullOrEmpty(storedRingId))
            {
                foreach (var ring in rings)
                    if (ring.Id == storedRingId && !Expiry.IsRingExpired(ring, now)) return ring;
            }
            return FindByTag(subject ?? string.Empty, rings, now);
        }

        public static Ring? FindByTag(string subject, IReadOnlyList<Ring> rings, DateTimeOffset now)
        {
            Ring? best = null;
            int bestIndex = int.MaxValue;
            foreach (var ring in rings)
            {
                if (Expiry.IsRingExpired(ring, now) || Text.JsTrim(ring.SubjectTag).Length == 0) continue;
                int index = Attachments.TokenIndex(ring.SubjectTag, subject);
                if (index >= 0 && index < bestIndex)
                {
                    best = ring;
                    bestIndex = index;
                }
            }
            return best;
        }

        /// <summary>Subject with the tag after any RE:/FW: prefixes; unchanged when the tag is already there.</summary>
        public static string ApplyTag(string? subject, string tag)
        {
            var s = subject ?? string.Empty;
            var t = Text.JsTrim(tag);
            if (t.Length == 0 || Attachments.TokenMatches(t, s)) return s;
            var prefix = Prefixes.Match(s);
            int at = prefix.Success ? prefix.Length : 0;
            var rest = s.Substring(at).TrimStart();
            return s.Substring(0, at) + t + (rest.Length > 0 ? " " + rest : string.Empty);
        }

        /// <summary>Removes the first literal occurrence of the tag (case-insensitive) and one adjacent space.</summary>
        public static string RemoveTag(string? subject, string tag)
        {
            var s = subject ?? string.Empty;
            var t = Text.JsTrim(tag);
            if (t.Length == 0) return s;
            int at = s.IndexOf(t, StringComparison.OrdinalIgnoreCase);
            if (at < 0) return s;
            int end = at + t.Length;
            if (end < s.Length && s[end] == ' ') end++;
            else if (at > 0 && s[at - 1] == ' ') at--;
            return s.Substring(0, at) + s.Substring(end);
        }
    }
}
