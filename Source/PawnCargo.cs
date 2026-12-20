using System;
using System.Collections.Generic;
using CombatExtended;
using HarmonyLib;
using RimWorld;
using Verse;

namespace CombatExtendedTradersHaveAmmo
{
    // A trader kind can be reused by settlements and visitors. Scope cargo limits
    // to the actual pawn generation call rather than guessing from a def name.
    internal sealed class PawnCargo
    {
        [ThreadStatic] private static PawnCargo current;

        private readonly PawnCargo previous;
        private readonly List<Pawn> party;
        private readonly int start;
        private readonly bool caravan;
        private Pawn trader;
        private ThingSetMakerParams parms;
        private List<StockRequest> plan;

        internal PawnCargo(List<Pawn> party, bool caravan)
        {
            this.party = party;
            this.caravan = caravan;
            start = caravan ? party.Count : 0;
            previous = current;
            current = this;
        }

        internal void Close() => current = previous;

        internal static bool Defer(ThingSetMakerParams parms, List<StockRequest> plan)
        {
            var scope = current;
            if (scope == null || scope.plan != null || parms.traderDef.orbital)
                return false;

            for (int i = scope.start; i < scope.party.Count; i++)
            {
                Pawn pawn = scope.party[i];
                if (pawn.trader?.traderKind != parms.traderDef || pawn.Faction != parms.makingFaction)
                    continue;

                scope.trader = pawn;
                scope.parms = parms;
                scope.plan = plan;
                return true;
            }
            return false;
        }

        internal void Load()
        {
            if (plan == null)
                return;

            try
            {
                var carriers = new List<Carrier>();
                for (int i = start; i < party.Count; i++)
                {
                    Pawn pawn = party[i];
                    if (pawn.inventory == null || pawn.Dead || pawn.Destroyed)
                        continue;
                    if (caravan ? pawn.GetTraderCaravanRole() == TraderCaravanRole.Carrier : pawn == trader)
                        carriers.Add(new Carrier(pawn));
                }

                if (carriers.Count == 0)
                    return;

                StockDelivery.Generate(parms, PrioritizeAmmo(), item =>
                {
                    float mass = item.GetStatValue(StatDefOf.Mass);
                    foreach (var carrier in carriers)
                        if (carrier.TryLoad(item, mass))
                            return true;
                    return false;
                });
            }
            catch (Exception error)
            {
                Log.ErrorOnce($"[CE Traders] Could not load extra cargo: {error}", 173806424);
            }
        }

        private List<StockRequest> PrioritizeAmmo()
        {
            // Give each ammo type a chance before filling the first heavy stack.
            // StockPlan puts ammunition before extra weapons and general goods.
            if (plan.Count < 2 || !(plan[1].Def is AmmoDef))
                return plan;

            var cargo = new List<StockRequest>();
            foreach (var request in plan)
                if (request.Def is AmmoDef)
                    cargo.Add(new StockRequest(request.Def, 1));

            foreach (var request in plan)
            {
                if (!(request.Def is AmmoDef))
                    cargo.Add(request);
                else if (request.Count > 1)
                    cargo.Add(new StockRequest(request.Def, request.Count - 1));
            }
            return cargo;
        }

        private sealed class Carrier
        {
            private readonly Pawn pawn;
            private double massLeft;

            internal Carrier(Pawn pawn)
            {
                this.pawn = pawn;
                // CE bulk can already be exhausted by a visitor's ordinary gear.
                // Only remaining weight limits the extra merchandise.
                var inventory = pawn.TryGetComp<CompInventory>();
                massLeft = MassUtility.FreeSpace(pawn);
                if (inventory != null)
                    massLeft = Math.Min(massLeft, inventory.GetAvailableWeight());
            }

            internal bool TryLoad(Thing item, float mass)
            {
                int before = item.stackCount;
                int count = StockDelivery.Fits(before, massLeft, mass);
                if (count == 0)
                    return false;

                int added = pawn.inventory.innerContainer.TryAdd(item, count);
                massLeft -= added * mass;
                return added == before;
            }
        }
    }

    [HarmonyPatch(typeof(IncidentWorker_VisitorGroup), "TryConvertOnePawnToSmallTrader")]
    internal static class VisitorPatch
    {
        internal static void Prefix(List<Pawn> pawns, out PawnCargo __state) =>
            __state = new PawnCargo(pawns, false);

        internal static void Postfix(bool __result, PawnCargo __state)
        {
            if (__result)
                __state?.Load();
        }

        internal static void Finalizer(PawnCargo __state) => __state?.Close();
    }

    [HarmonyPatch(typeof(PawnGroupKindWorker_Trader), "GeneratePawns")]
    internal static class CaravanPatch
    {
        internal static void Prefix(List<Pawn> outPawns, out PawnCargo __state) =>
            __state = new PawnCargo(outPawns, true);

        internal static void Postfix(PawnCargo __state) => __state?.Load();

        internal static void Finalizer(PawnCargo __state) => __state?.Close();
    }
}
