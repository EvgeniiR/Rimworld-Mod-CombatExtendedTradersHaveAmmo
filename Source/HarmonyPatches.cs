using System;
using System.Collections.Generic;
using CombatExtended;
using HarmonyLib;
using RimWorld;
using Verse;

namespace CombatExtendedTradersHaveAmmo
{
    [StaticConstructorOnStartup]
    public static class HarmonyPatcher
    {
        static HarmonyPatcher()
        {
            new Harmony("evgeniir.ce.tradersammo").PatchAll(typeof(HarmonyPatcher).Assembly);
        }
    }

    [HarmonyPatch(typeof(ThingSetMaker_TraderStock), "Generate",
        new[] { typeof(ThingSetMakerParams), typeof(List<Thing>) })]
    internal static class TraderStockPatch
    {
        // See weapons supplied by other generators and their postfixes, including TraderGen.
        [HarmonyPriority(Priority.Last)]
        internal static void Postfix(ThingSetMakerParams parms, List<Thing> outThings)
        {
            var settings = CombatExtendedTradersHaveAmmoMod.Settings;
            if (settings == null || parms.traderDef == null || outThings == null ||
                (!settings.addAmmoForWeapons && settings.stockMultiplier == 1f &&
                 settings.stockWeaponsMultiplier == 1f))
                return;

            try
            {
                var plan = StockPlan.Create(outThings, parms, settings);
                if (plan.Count == 0)
                    return;

                if (parms.maxTotalMass.HasValue)
                {
                    foreach (Thing item in outThings)
                        if (item != null && !item.Destroyed && !(item is Pawn))
                            parms.maxTotalMass -= item.GetStatValue(StatDefOf.Mass) * item.stackCount;
                    if (parms.maxTotalMass <= 0)
                        return;
                }

                if (PawnCargo.Defer(parms, plan))
                    return;

                StockDelivery.Generate(parms, plan, item =>
                {
                    outThings.Add(item);
                    return true;
                });
            }
            catch (Exception error)
            {
                // An exception escaping into ThingSetMaker would discard the entire stock.
                Log.ErrorOnce($"[CE Traders] Could not supplement {parms.traderDef}: {error}", 173806421);
            }
        }
    }

    // Some trader kinds have no generator that handles ammo. Only unlock a row
    // with actual trader stock. Never grant all factions a blanket WillTrade override.
    [HarmonyPatch(typeof(Tradeable), nameof(Tradeable.TraderWillTrade), MethodType.Getter)]
    internal static class StockedAmmoPatch
    {
        [HarmonyPriority(Priority.First)]
        internal static void Postfix(Tradeable __instance, ref bool __result)
        {
            if (__result || TradeSession.giftMode ||
                __instance.FirstThingTrader is not { def: AmmoDef ammo, stackCount: > 0 })
                return;

            var settings = CombatExtendedTradersHaveAmmoMod.Settings;
            if (settings?.addAmmoForWeapons == true && StockPlan.CanOffer(ammo, settings))
                __result = true;
        }
    }

    [HarmonyPatch(typeof(TradeUtility), nameof(TradeUtility.GetPricePlayerBuy))]
    internal static class PurchasePricePatch
    {
        internal static void Postfix(Thing thing, ref float __result)
        {
            __result *= Utils.Markup(thing?.def);
        }
    }

    [HarmonyPatch(typeof(Tradeable), nameof(Tradeable.GetPriceTooltip))]
    internal static class PurchaseTooltipPatch
    {
        internal static void Postfix(TradeAction action, Tradeable __instance, ref string __result)
        {
            if (action != TradeAction.PlayerBuys)
                return;

            var def = __instance.ThingDef;
            float factor = Utils.Markup(def);
            if (factor != 1f)
                __result += $"\n[CE Traders] {(def is AmmoDef ? "Ammo" : "Weapon")} markup: x{factor:0.##}";
        }
    }

    public static class Utils
    {
        public static bool IsWoodLog(ThingDef def) => def?.defName == "WoodLog";

        public static bool IsRealWeapon(ThingDef def) =>
            def != null && !(def is AmmoDef) && !IsWoodLog(def) && def.equipmentType != EquipmentType.None;

        internal static float Markup(ThingDef def)
        {
            var settings = CombatExtendedTradersHaveAmmoMod.Settings;
            if (settings == null)
                return 1f;
            if (def is AmmoDef)
                return settings.priceAmmoMarkup;
            return IsRealWeapon(def) ? settings.priceWeaponMarkup : 1f;
        }

        public static bool IsWeaponMarkupAppliesFor(ThingDef def) => IsRealWeapon(def) && Markup(def) != 1f;
        public static bool IsAmmoMarkupAppliesFor(ThingDef def) => def is AmmoDef && Markup(def) != 1f;
    }
}
