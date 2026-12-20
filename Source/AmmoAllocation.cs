using System;
using System.Collections.Generic;
using CombatExtended;
using RimWorld;
using Verse;

namespace CombatExtendedTradersHaveAmmo
{
    internal static class AmmoAllocation
    {
        private sealed class Share
        {
            internal StockRequest Request;
            internal int Remaining;
            internal float Mass;
            internal int Count;
            internal double Fraction;
        }

        // StockPlan already deducted existing ammo and merged shared requests.
        // Equal fractions of missing rounds give each calibre a share of the
        // weight budget proportional to the mass of its missing stock.
        internal static IEnumerable<StockRequest> Plan(List<StockRequest> plan, float? massLimit,
            Func<(double total, double largest)> space)
        {
            // Ammo precedes all other goods in StockPlan.
            if (plan.Count < 2 || !(plan[1].Def is AmmoDef))
            {
                foreach (var request in plan)
                    yield return request;
                yield break;
            }

            var ammo = new List<Share>();
            int index = 0;
            for (; index < plan.Count && plan[index].Def is AmmoDef; index++)
            {
                var request = plan[index];
                ammo.Add(new Share
                {
                    Request = request,
                    Remaining = request.Count,
                    Mass = request.Def.GetStatValueAbstract(StatDefOf.Mass)
                });
            }

            var free = space();
            double reserved = Math.Max(0, free.total - (massLimit ?? float.PositiveInfinity));
            while (free.total > reserved)
            {
                double budget = free.total - reserved;
                // A projectile cannot be split across two animals.
                double largest = Math.Min(budget, free.largest);
                ammo.RemoveAll(s => s.Remaining == 0 || !(s.Mass >= 0 && s.Mass <= largest));
                if (ammo.Count == 0)
                    break;

                Divide(ammo, budget);
                foreach (var share in ammo)
                {
                    yield return new StockRequest(share.Request.Def, share.Count);
                    share.Remaining -= share.Count;
                }

                // Re-share gaps left by rounding or split loads. Stop if the
                // previous pass could not load any more weight.
                var next = space();
                if (next.total >= free.total)
                    break;
                free = next;
            }
            for (; index < plan.Count; index++)
                yield return plan[index];
        }

        private static void Divide(List<Share> ammo, double budget)
        {
            double minimum = 0, extra = 0;
            foreach (var share in ammo)
            {
                minimum += share.Mass;
                extra += (share.Remaining - 1) * (double)share.Mass;
            }

            // Reserve one round per type, then scale the rest together.
            double scale = extra == 0 ? 1 : Math.Min(1, Math.Max(0, budget - minimum) / extra);
            double left = budget;
            foreach (var share in ammo)
            {
                double quota = (share.Remaining - 1) * scale;
                share.Count = share.Mass == 0 ? share.Remaining : 1 + (int)quota;
                share.Fraction = quota - Math.Floor(quota);
                left -= share.Count * (double)share.Mass;
            }

            // Round up the largest fractional remainders that fit. Use a stable
            // tie-break so reversing the original weapon list changes no shares.
            ammo.Sort((a, b) =>
            {
                int byFraction = b.Fraction.CompareTo(a.Fraction);
                return byFraction != 0 ? byFraction : ByName(a, b);
            });
            foreach (var share in ammo)
            {
                if (share.Count < share.Remaining && share.Mass <= left)
                {
                    share.Count++;
                    left -= share.Mass;
                }
            }

            // Normally place heavy rounds first to avoid fragmenting free space.
            // If even one of each won't fit, cover missing sets before variants.
            ammo.Sort((a, b) =>
            {
                if (minimum > budget && a.Request.CoversMissingSet != b.Request.CoversMissingSet)
                    return a.Request.CoversMissingSet ? -1 : 1;
                int byMass = minimum > budget ? a.Mass.CompareTo(b.Mass) : b.Mass.CompareTo(a.Mass);
                return byMass != 0 ? byMass : ByName(a, b);
            });
        }

        private static int ByName(Share a, Share b) =>
            string.CompareOrdinal(a.Request.Def.defName, b.Request.Def.defName);
    }
}
