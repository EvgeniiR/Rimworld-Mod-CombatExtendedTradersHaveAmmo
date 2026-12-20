using System;
using System.Collections.Generic;
using CombatExtended;
using RimWorld;
using Verse;

namespace CombatExtendedTradersHaveAmmo
{
    internal readonly struct StockRequest
    {
        internal readonly ThingDef Def;
        internal readonly ThingDef Stuff;
        internal readonly int Count;
        internal readonly bool CoversMissingSet;

        internal StockRequest(ThingDef def, int count, ThingDef stuff = null, bool coversMissingSet = false)
        {
            Def = def;
            Count = count;
            Stuff = stuff;
            CoversMissingSet = coversMissingSet;
        }
    }

    internal static class StockPlan
    {
        internal static List<StockRequest> Create(List<Thing> stock, ThingSetMakerParams parms,
            CombatExtendedTradersHaveAmmoSettings settings)
        {
            var plan = new List<StockRequest>();
            var rounds = new Dictionary<AmmoDef, long>();
            var sets = new List<AmmoSetDef>();
            var seen = new HashSet<AmmoSetDef>();
            foreach (Thing item in stock)
            {
                if (item?.def == null || item.Destroyed || item.stackCount <= 0 ||
                    item.def.category != ThingCategory.Item)
                    continue;

                if (item.def is AmmoDef ammo)
                {
                    rounds.TryGetValue(ammo, out long count);
                    rounds[ammo] = count + item.stackCount;
                    continue;
                }

                if (!settings.addAmmoForWeapons)
                    continue;
                var user = item.TryGetComp<CompAmmoUser>();
                if (user?.UseAmmo == true && user.CurAmmoSet is AmmoSetDef set && seen.Add(set))
                    sets.Add(set);
                var secondary = item.TryGetComp<CompUnderBarrel>()?.Props?.propsUnderBarrel?.ammoSet;
                if (secondary != null && AmmoUtility.IsAmmoSystemActive(secondary) && seen.Add(secondary))
                    sets.Add(secondary);
            }

            // One draw per active set, independent of stock multipliers. Preserve
            // the game's RNG stream without restarting it for each weapon.
            if (sets.Count > 0)
            {
                Rand.PushState();
                try
                {
                    foreach (var set in sets)
                        AddAmmo(set, rounds, parms, settings, plan);
                }
                finally
                {
                    Rand.PopState();
                }
            }

            if (settings.stockWeaponsMultiplier > 1f)
                AddCopies(stock, parms, true, settings.stockWeaponsMultiplier, plan);
            if (settings.stockMultiplier > 1f)
                AddCopies(stock, parms, false, settings.stockMultiplier, plan);
            return plan;
        }

        internal static bool CanOffer(AmmoDef ammo, CombatExtendedTradersHaveAmmoSettings settings)
        {
            if (ammo == null || ammo.category != ThingCategory.Item ||
                ammo.stackLimit <= 0 || ammo.destroyOnDrop)
                return false;
            if (ammo.tradeability.TraderCanSell())
                return true;
            if (!settings.allowSellOnlyAmmo || ammo.tradeTags == null)
                return false;

            // CE marks some entire calibres (e.g. 6x22mm charged) as player-sale only.
            if (ammo.tradeability == Tradeability.Sellable)
                return ammo.tradeTags.Contains("CE_AutoEnableTrade_Sellable");

            // The Generic Ammo Experience strips CE_AutoEnableTrade globally, then
            // restores it for only some active rounds. Keep the exception local to
            // these two mods and leave explicit trading tags and hidden rounds alone.
            const string genericAmmoMod = "rosalina.mating.press";
            string owner = ammo.modContentPack?.PackageIdPlayerFacing;
            return ammo.tradeability == Tradeability.None && !ammo.menuHidden &&
                Controller.settings.GenericAmmo && Controller.settings.EnableAmmoSystem &&
                (string.Equals(owner, "ceteam.combatextended", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(owner, genericAmmoMod, StringComparison.OrdinalIgnoreCase)) &&
                ammo.tradeTags.Contains("CE_AmmoInjector") &&
                !ammo.tradeTags.Exists(tag => tag?.StartsWith("CE_AutoEnableTrade", StringComparison.Ordinal) == true) &&
                ModLister.GetActiveModWithIdentifier(genericAmmoMod, true) != null;
        }

        private static bool Allowed(ThingDef def, ThingSetMakerParams parms) =>
            (parms.filter == null || parms.filter.Allows(def)) &&
            (parms.validator == null || parms.validator(def));

        private static void AddAmmo(AmmoSetDef set, Dictionary<AmmoDef, long> rounds,
            ThingSetMakerParams parms, CombatExtendedTradersHaveAmmoSettings settings,
            List<StockRequest> plan)
        {
            if (set.ammoTypes == null)
                return;

            var available = new List<AmmoDef>();
            var restricted = new List<AmmoDef>();
            foreach (var link in set.ammoTypes)
            {
                AmmoDef ammo = link?.ammo;
                if (!CanOffer(ammo, settings) || !Allowed(ammo, parms))
                    continue;
                var choices = ammo.tradeability.TraderCanSell() ? available : restricted;
                if (!choices.Contains(ammo))
                    choices.Add(ammo);
            }

            if (available.Count == 0)
                available = restricted;

            int types = (available.Count + 4) / 5;
            for (int i = 0; i < types; i++)
            {
                // Prefer topping up an existing line over adding a competing one.
                int index = available.FindIndex(rounds.ContainsKey);
                if (index < 0)
                    index = Rand.Range(0, available.Count);
                AmmoDef ammo = available[index];
                available.RemoveAt(index);
                int target = (int)Math.Min(int.MaxValue,
                    Math.Max(1.0, ammo.stackLimit / 10.0) * settings.stockAmmoMultiplier);
                rounds.TryGetValue(ammo, out long current);
                if (current >= target)
                    continue;

                plan.Add(new StockRequest(ammo, target - (int)current,
                    coversMissingSet: i == 0 && current == 0));
                rounds[ammo] = target;
            }
        }

        private static void AddCopies(List<Thing> stock, ThingSetMakerParams parms, bool weapons,
            float multiplier, List<StockRequest> plan)
        {
            foreach (Thing item in stock)
            {
                ThingDef def = item?.def;
                if (def == null || item.Destroyed || item.stackCount <= 0 || def is AmmoDef ||
                    def.category != ThingCategory.Item || def.stackLimit < 1 ||
                    Utils.IsRealWeapon(def) != weapons || !def.tradeability.TraderCanSell() ||
                    !Allowed(def, parms))
                    continue;

                if (weapons)
                {
                    if (item.TryGetComp<CompUniqueWeapon>() != null || CompBiocodable.IsBiocoded(item) ||
                        (parms.allowNonStackableDuplicates == false && def.stackLimit == 1))
                        continue;
                }
                else if (item.stackCount == 1 || def.stackLimit == 1)
                    continue;

                int extra = (int)Math.Min(int.MaxValue, item.stackCount * (double)(multiplier - 1f));
                if (extra > 0)
                    plan.Add(new StockRequest(def, extra, item.Stuff));
            }
        }
    }
}
