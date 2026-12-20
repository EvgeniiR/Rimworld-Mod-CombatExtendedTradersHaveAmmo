using System;
using UnityEngine;
using Verse;

namespace CombatExtendedTradersHaveAmmo
{
    public class CombatExtendedTradersHaveAmmoMod : Mod
    {
        public static CombatExtendedTradersHaveAmmoSettings Settings;

        public CombatExtendedTradersHaveAmmoMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<CombatExtendedTradersHaveAmmoSettings>();
        }

        public override string SettingsCategory() => "[CE] TradersHaveAmmo";

        public override void DoSettingsWindowContents(Rect inRect)
        {
            var listing = new Listing_Standard();
            listing.Begin(inRect);
            Slider(listing, "General stock", ref Settings.stockMultiplier, 10f);
            Slider(listing, "Matching ammo stock", ref Settings.stockAmmoMultiplier, 10f);
            Slider(listing, "Weapon stock", ref Settings.stockWeaponsMultiplier, 20f, 1f);
            Slider(listing, "Weapon purchase price", ref Settings.priceWeaponMarkup, 5f);
            Slider(listing, "Ammo purchase price", ref Settings.priceAmmoMarkup, 5f);
            listing.CheckboxLabeled("Add ammo for weapons", ref Settings.addAmmoForWeapons);
            listing.CheckboxLabeled("Allow fallback ammo for CE and The Generic Ammo Experience",
                ref Settings.allowSellOnlyAmmo);
            listing.End();
        }

        private static void Slider(Listing_Standard listing, string label, ref float value,
            float max, float step = 0.5f)
        {
            listing.Label($"{label}: {value:P0}");
            float raw = listing.Slider(value, 1f, max);
            value = (float)Math.Round(raw / step, MidpointRounding.AwayFromZero) * step;
        }
    }

    public class CombatExtendedTradersHaveAmmoSettings : ModSettings
    {
        public float stockMultiplier = 1f;
        public float stockAmmoMultiplier = 2f;
        public float stockWeaponsMultiplier = 1f;
        public float priceWeaponMarkup = 1f;
        public float priceAmmoMarkup = 3f;
        public bool addAmmoForWeapons = true;
        public bool allowSellOnlyAmmo = true;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref stockMultiplier, "stockMultiplier", 1f);
            Scribe_Values.Look(ref stockAmmoMultiplier, "stockAmmoMultiplier", 2f);
            Scribe_Values.Look(ref stockWeaponsMultiplier, "stockWeaponsMultiplier", 1f);
            Scribe_Values.Look(ref priceWeaponMarkup, "priceWeaponMarkup", 1f);
            Scribe_Values.Look(ref priceAmmoMarkup, "priceAmmoMarkup", 3f);
            Scribe_Values.Look(ref addAmmoForWeapons, "addAmmoForWeapons", true);
            Scribe_Values.Look(ref allowSellOnlyAmmo, "allowSellOnlyAmmo", true);
        }
    }
}
