using System;
using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace CombatExtendedTradersHaveAmmo
{
    internal static class StockDelivery
    {
        // Bound work even if another mod supplies an enormous virtual stack.
        private const int MaxExtraStacks = 1024;

        internal static void Generate(ThingSetMakerParams parms, IEnumerable<StockRequest> plan,
            Func<Thing, bool> deliver)
        {
            int remaining = MaxExtraStacks;
            double massLeft = parms.maxTotalMass ?? float.PositiveInfinity;
            foreach (var request in plan)
            {
                ThingDef def = request.Def;
                int limit = def.tradeNeverStack || def.tradeNeverGenerateStacked ||
                    def.MadeFromStuff || def.HasComp(typeof(CompQuality)) ? 1 : def.stackLimit;
                for (int left = request.Count; left > 0; )
                {
                    if (massLeft <= 0)
                        return;
                    if (remaining-- <= 0)
                    {
                        Log.WarningOnce($"[CE Traders] Extra stock capped at {MaxExtraStacks} stacks.", 173806422);
                        return;
                    }

                    int count = Math.Min(left, limit);
                    try
                    {
                        if (!DeliverStack(request, count, parms, ref massLeft, deliver))
                            break;
                    }
                    catch (Exception error)
                    {
                        Log.ErrorOnce($"[CE Traders] Could not generate {def}: {error}", 173806423);
                        break;
                    }
                    left -= count;
                }
            }
        }

        private static bool DeliverStack(StockRequest request, int count, ThingSetMakerParams parms,
            ref double massLeft, Func<Thing, bool> deliver)
        {
            Thing item = MakeStack(request, count, parms.makingFaction);
            if (item == null)
                return false;

            bool accepted = false;
            try
            {
                // CompQuality and other components roll here, exactly once per item.
                item.PostGeneratedForTrader(parms.traderDef, parms.tile ?? PlanetTile.Invalid,
                    parms.makingFaction);
                if (item.Destroyed || item.stackCount <= 0 || item.stackCount > count ||
                    (parms.maxThingMarketValue.HasValue && item.MarketValue > parms.maxThingMarketValue))
                    return false;

                if (parms.maxTotalMass.HasValue)
                {
                    float mass = item.GetStatValue(StatDefOf.Mass);
                    int allowed = Fits(item.stackCount, massLeft, mass);
                    if (allowed == 0)
                        return false;
                    item.stackCount = allowed;
                    massLeft -= allowed * mass;
                }

                accepted = deliver(item);
                return accepted;
            }
            finally
            {
                // TryAdd may have split off part of this stack for one or more carriers.
                if (!accepted && !item.Destroyed && item.ParentHolder == null && !item.Spawned)
                    item.Destroy();
            }
        }

        private static Thing MakeStack(StockRequest request, int count, Faction faction)
        {
            // Preserve the original material. The CE sell-only exception cannot
            // go through TryMakeForStockSingle, which rejects that tradeability.
            if (request.Stuff == null && request.Def.tradeability.TraderCanSell())
                return StockGeneratorUtility.TryMakeForStockSingle(request.Def, count, faction);

            Thing item = ThingMaker.MakeThing(request.Def, request.Stuff);
            item.stackCount = count;
            return item;
        }

        internal static int Fits(int count, double free, float perUnit)
        {
            if (!(free > 0) || !(perUnit >= 0) || float.IsInfinity(perUnit))
                return 0;
            if (perUnit == 0)
                return count;

            int fits = (int)Math.Min(count, free / perUnit);
            if (fits * perUnit > free)
                return fits - 1;
            // CE multiplies in single precision. For example 50 * 0.14f is
            // exactly 7f, while promoting 0.14f before division yields 49.99...
            return fits < count && (fits + 1) * perUnit <= free ? fits + 1 : fits;
        }
    }
}
