// Ring suggestion for a mail that has none (E-3, D-05), ported from packages/core/src/suggest.ts.
// Only recipients outside the sender's domain count. A tie suggests nothing.
using System;
using System.Collections.Generic;
using System.Linq;

namespace SecureMailRing.Core
{
    public static class Suggest
    {
        /// <summary>Distinct normalised addresses of recipients outside the sender's domain.</summary>
        public static List<string> ExternalAddresses(ComposeSnapshot snapshot)
        {
            var sender = Normalize.SplitAddress(snapshot.From);
            var found = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var field in Match.Fields)
            {
                foreach (var entry in snapshot.Field(field))
                {
                    var parsed = Normalize.SplitAddress(entry.Address);
                    if (!parsed.IsOk) continue;
                    if (sender.IsOk && sender.Value.Domain == parsed.Value.Domain) continue;
                    if (seen.Add(parsed.Value.Address)) found.Add(parsed.Value.Address);
                }
            }
            return found;
        }

        public static string? SuggestRing(IReadOnlyList<Ring> rings, ComposeSnapshot snapshot, DateTimeOffset now)
        {
            var addresses = ExternalAddresses(snapshot);
            string? bestId = null;
            int bestScore = 0;
            bool tied = false;
            foreach (var ring in rings)
            {
                if (Expiry.IsRingExpired(ring, now)) continue;
                var index = Match.CreateMemberIndex(ring.Members);
                int score = addresses.Count(a => index.Find(a) != null);
                if (score == 0) continue;
                if (bestId == null || score > bestScore)
                {
                    bestId = ring.Id;
                    bestScore = score;
                    tied = false;
                }
                else if (score == bestScore)
                {
                    tied = true;
                }
            }
            return bestId == null || tied ? null : bestId;
        }
    }
}
