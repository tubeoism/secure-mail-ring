// Violation modes (plan section 3, decision D-04): each kind is Warn, Acknowledge or Block per ring,
// and the global floor can only raise a mode. The floor is applied at evaluation time and is never
// written into a ring.
using System.Collections.Generic;

namespace SecureMailRing.Core
{
    public static class PolicyRules
    {
        public static readonly PolicyKey[] Keys =
            { PolicyKey.Outsider, PolicyKey.MissingToken, PolicyKey.ForeignRingToken, PolicyKey.Lookalike };

        public static PolicyMode Stricter(PolicyMode a, PolicyMode b) => b > a ? b : a;

        /// <summary>One-tap preset for sensitive engagements.</summary>
        public static Policy StrictPreset()
        {
            var p = new Policy();
            p[PolicyKey.Outsider] = PolicyMode.Acknowledge;
            p[PolicyKey.MissingToken] = PolicyMode.Acknowledge;
            p[PolicyKey.ForeignRingToken] = PolicyMode.Block;
            p[PolicyKey.Lookalike] = PolicyMode.Block;
            return p;
        }

        /// <summary>Raises every kind of policy to at least the floor.</summary>
        public static Policy ApplyFloor(Policy policy, IReadOnlyDictionary<PolicyKey, PolicyMode> floor)
        {
            var merged = policy.Clone();
            foreach (var key in Keys)
                if (floor.TryGetValue(key, out var minimum)) merged[key] = Stricter(merged[key], minimum);
            return merged;
        }

        public static Verdict ToVerdict(PolicyMode mode) =>
            mode == PolicyMode.Block ? Verdict.Block : mode == PolicyMode.Acknowledge ? Verdict.Acknowledge : Verdict.Warn;
    }
}
