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
            var harmony = new Harmony("yourname.CombatExtendedTradersHaveAmmo");
            harmony.PatchAll();
        }
    }

    [HarmonyPatch(typeof(ThingSetMaker_TraderStock))]
    [HarmonyPatch("Generate")]
    [HarmonyPatch(new Type[] { typeof(ThingSetMakerParams), typeof(List<Thing>) })]
    public static class ThingSetMaker_TraderStock_Generate_Patch
    {
        public static void Postfix(
            ThingSetMakerParams parms,
            List<Thing> outThings,
            ThingSetMaker_TraderStock __instance
        )
        {
            if (
                outThings == null
                || __instance == null
                || CombatExtendedTradersHaveAmmoMod.Settings == null
            )
                return;

            var additionalThings = new List<Thing>();
            var itemsToRemove = new List<Thing>();

            foreach (var thing in outThings)
            {
                if (thing == null)
                    continue;

                // Increase amount of items trader has, except single items and ammo
                if (
                    CombatExtendedTradersHaveAmmoMod.Settings.stockMultiplier != 1f
                    && thing.stackCount > 1
                    && !(thing.def is AmmoDef)
                )
                {
                    thing.stackCount = (int)(
                        thing.stackCount * CombatExtendedTradersHaveAmmoMod.Settings.stockMultiplier
                    );
                }

                // Increase amount of weapons trader has
                if (
                    CombatExtendedTradersHaveAmmoMod.Settings.stockWeaponsMultiplier != 1f
                    && thing.def.IsWeapon
                    && !Utils.IsWoodLog(thing.def)
                )
                {
                    var qualityComp = thing.TryGetComp<CompQuality>();
                    int count = (int)
                        CombatExtendedTradersHaveAmmoMod.Settings.stockWeaponsMultiplier;

                    if (qualityComp != null && count > 1)
                    {
                        var weaponList = new List<Thing>();
                        for (int i = 0; i < count; i++)
                        {
                            var newWeapon = ThingMaker.MakeThing(thing.def, thing.Stuff);

                            var newQualityComp = newWeapon.TryGetComp<CompQuality>();
                            if (newQualityComp != null)
                            {
                                var quality = QualityUtility.GenerateQualityTraderItem();
                                newQualityComp.SetQuality(quality, ArtGenerationContext.Outsider);
                            }

                            // Without this, excellent items don't stack correctly (only normal/good quality stacks for some reason)
                            var existing = weaponList.FirstOrDefault(w =>
                                w.def == newWeapon.def
                                && w.Stuff == newWeapon.Stuff
                                && w.TryGetComp<CompQuality>()?.Quality
                                    == newWeapon.TryGetComp<CompQuality>()?.Quality
                            );

                            if (existing != null)
                            {
                                existing.stackCount += 1;
                            }
                            else
                            {
                                weaponList.Add(newWeapon);
                            }
                        }

                        itemsToRemove.Add(thing);
                        additionalThings.AddRange(weaponList);
                    }
                    else
                    {
                        thing.stackCount = (int)(
                            thing.stackCount
                            * CombatExtendedTradersHaveAmmoMod.Settings.stockWeaponsMultiplier
                        );
                    }
                }

                // Add 1 random ammo type for every 5 available
                if (CombatExtendedTradersHaveAmmoMod.Settings.addAmmoForWeapons)
                {
                    var ammoUser = thing.TryGetComp<CompAmmoUser>();
                    if (
                        ammoUser?.Props?.ammoSet == null
                        || ammoUser.Props.ammoSet.ammoTypes.Count == 0
                    )
                        continue;

                    var ammoTypes = ammoUser.Props.ammoSet.ammoTypes;
                    int totalCount = 1 + (ammoTypes.Count - 1) / 5;

                    var selectedAmmoTypes = new List<AmmoLink>();
                    var availableIndices = new List<int>();
                    for (int i = 0; i < ammoTypes.Count; i++)
                        availableIndices.Add(i);

                    for (int i = 0; i < Math.Min(totalCount, ammoTypes.Count); i++)
                    {
                        int idx = Rand.Range(0, availableIndices.Count);
                        selectedAmmoTypes.Add(ammoTypes[availableIndices[idx]]);
                        availableIndices.RemoveAt(idx);
                    }

                    foreach (var ammoType in selectedAmmoTypes)
                    {
                        var ammo = ThingMaker.MakeThing(ammoType.ammo);
                        ammo.stackCount = (int)(
                            Math.Max(1, ammo.def.stackLimit * 0.1f)
                            * CombatExtendedTradersHaveAmmoMod.Settings.stockAmmoMultiplier
                        );

                        // Log.Message(
                        //     $"[CombatExtendedTradersHaveAmmo] Ammo Item {ammoType.ammo.defName} count"
                        //         + $" {ammo.stackCount} limit {ammo.def.stackLimit} multiplier {CombatExtendedTradersHaveAmmoMod.Settings.stockAmmoMultiplier}"
                        // );
                        additionalThings.Add(ammo);
                    }
                }
            }

            foreach (var w in itemsToRemove)
                outThings.Remove(w);

            outThings.AddRange(additionalThings);
        }
    }

    [HarmonyPatch(typeof(Tradeable))]
    [HarmonyPatch("GetPriceTooltip")]
    public static class Tradeable_GetPriceTooltip_Patch
    {
        public static void Postfix(TradeAction action, Tradeable __instance, ref string __result)
        {
            if (CombatExtendedTradersHaveAmmoMod.Settings == null)
                return;

            var def = __instance.ThingDef;
            if (def == null || Utils.IsWoodLog(def))
                return;

            if (Utils.IsWeaponMarkupAppliesFor(def))
                __result +=
                    $"\n[CombatExtendedTradersHaveAmmo] Weapon markup applied: x{CombatExtendedTradersHaveAmmoMod.Settings.priceWeaponMarkup:0.##}";
            else if (Utils.IsAmmoMarkupAppliesFor(def))
                __result +=
                    $"\n[CombatExtendedTradersHaveAmmo] Ammo markup applied: x{CombatExtendedTradersHaveAmmoMod.Settings.priceAmmoMarkup:0.##}";
        }
    }

    [HarmonyPatch(typeof(TradeUtility))]
    [HarmonyPatch("GetPricePlayerBuy")]
    public static class TradeUtility_GetPricePlayerBuy_Patch
    {
        public static void Postfix(Thing thing, ref float __result)
        {
            if (CombatExtendedTradersHaveAmmoMod.Settings == null)
                return;

            if (Utils.IsWeaponMarkupAppliesFor(thing.def))
                __result *= CombatExtendedTradersHaveAmmoMod.Settings.priceWeaponMarkup;
            else if (Utils.IsAmmoMarkupAppliesFor(thing.def))
                __result *= CombatExtendedTradersHaveAmmoMod.Settings.priceAmmoMarkup;
        }
    }

    public static class Utils
    {
        public static bool IsWoodLog(ThingDef def)
        {
            return def.defName == "WoodLog";
        }

        public static bool IsWeaponMarkupAppliesFor(ThingDef def)
        {
            return def.IsWeapon
                && !IsWoodLog(def)
                && !CombatExtendedTradersHaveAmmoMod.Settings.priceWeaponMarkup.Equals(1f);
        }

        public static bool IsAmmoMarkupAppliesFor(ThingDef def)
        {
            return def is AmmoDef
                && !CombatExtendedTradersHaveAmmoMod.Settings.priceAmmoMarkup.Equals(1f);
        }
    }
}
