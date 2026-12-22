using System;
using System.Collections.Generic;
using UnityEngine;

namespace LHAN.Combat
{
    /// <summary>Boon 1-of-3 draw rules (§2.16): distinct, weight-based, stack limits, at least one Common, starter excludes Legendary.</summary>
    public static class BoonPool
    {
        public const int ChoiceCount = 3;

        public static BoonDef[] DrawChoices(BoonDef[] all, BoonDef[] owned, int count, System.Random random, bool excludeLegendary)
        {
            if (all == null || all.Length == 0 || random == null) return new BoonDef[0];

            var ownedCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            if (owned != null)
            {
                foreach (var boon in owned)
                {
                    if (boon == null) continue;
                    ownedCounts[boon.id] = ownedCounts.TryGetValue(boon.id, out int have) ? have + 1 : 1;
                }
            }

            var eligible = new List<BoonDef>();
            var commons = new List<BoonDef>();
            foreach (var boon in all)
            {
                if (boon == null) continue;
                if (excludeLegendary && boon.rarity == Rarity.Legendary) continue;
                int stacks = Mathf.Max(1, boon.maxStacks);
                if (ownedCounts.TryGetValue(boon.id, out int have) && have >= stacks) continue;
                eligible.Add(boon);
                if (boon.rarity == Rarity.Common) commons.Add(boon);
            }

            var picks = new List<BoonDef>(count);
            while (picks.Count < count && eligible.Count > 0)
            {
                BoonDef pick = WeightedPick(eligible, random);
                if (pick == null) break;
                picks.Add(pick);
                eligible.Remove(pick);
            }

            if (picks.Count > 0 && !Contains(picks, Rarity.Common))
            {
                var remainingCommons = new List<BoonDef>();
                foreach (var common in commons)
                    if (!picks.Contains(common)) remainingCommons.Add(common);
                BoonDef replacement = WeightedPick(remainingCommons, random);
                if (replacement != null) picks[picks.Count - 1] = replacement;
            }

            return picks.ToArray();
        }

        private static BoonDef WeightedPick(List<BoonDef> pool, System.Random random)
        {
            if (pool == null || pool.Count == 0) return null;
            int total = 0;
            foreach (var boon in pool) total += Mathf.Max(0, boon.weight);
            if (total <= 0) return pool[random.Next(pool.Count)];
            int roll = random.Next(total);
            foreach (var boon in pool)
            {
                roll -= Mathf.Max(0, boon.weight);
                if (roll < 0) return boon;
            }
            return pool[pool.Count - 1];
        }

        private static bool Contains(List<BoonDef> list, Rarity rarity)
        {
            foreach (var boon in list)
                if (boon.rarity == rarity) return true;
            return false;
        }
    }
}
