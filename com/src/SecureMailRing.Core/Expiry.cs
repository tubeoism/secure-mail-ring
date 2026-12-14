using System;
using System.Globalization;

namespace SecureMailRing.Core
{
    public static class Expiry
    {
        /// <summary>
        /// True when ExpiresAt parses and lies before now. No date, or one that does not parse,
        /// counts as not expired: a broken field must never switch a ring off.
        /// </summary>
        public static bool IsRingExpired(Ring ring, DateTimeOffset now)
        {
            if (string.IsNullOrWhiteSpace(ring.ExpiresAt)) return false;
            return DateTimeOffset.TryParse(ring.ExpiresAt, CultureInfo.InvariantCulture,
                       DateTimeStyles.AssumeUniversal | DateTimeStyles.AllowWhiteSpaces, out var at)
                   && at < now;
        }
    }
}
