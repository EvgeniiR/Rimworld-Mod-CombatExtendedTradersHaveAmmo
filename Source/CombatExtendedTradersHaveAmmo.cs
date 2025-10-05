using System;
using UnityEngine;
using Verse;

namespace CombatExtendedTradersHaveAmmo
{
    public class CombatExtendedTradersHaveAmmoMod : Mod
    {
        public static CombatExtendedTradersHaveAmmoSettings Settings;

        public CombatExtendedTradersHaveAmmoMod(ModContentPack content)
            : base(content)
        {
            Settings = GetSettings<CombatExtendedTradersHaveAmmoSettings>();
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            var listing = new Listing_Standard();
            listing.Begin(inRect);

            // Stock multiplier
            listing.Label($"Stock multiplier: {Settings.stockMultiplier:P0}");
            var stock = listing.Slider(Settings.stockMultiplier, 1f, 10f);
            Settings.stockMultiplier = (float)(
                Math.Round(stock * 2, MidpointRounding.AwayFromZero) / 2f
            );

            // Stock ammo multiplier
            listing.Label($"Stock ammo multiplier: {Settings.stockAmmoMultiplier:P0}");
            var stockAmmo = listing.Slider(Settings.stockAmmoMultiplier, 1f, 10f);
            Settings.stockAmmoMultiplier = (float)(
                Math.Round(stockAmmo * 2, MidpointRounding.AwayFromZero) / 2f
            );

            // Stock weapons multiplier
            listing.Label($"Stock weapons multiplier: {Settings.stockWeaponsMultiplier:P0}");
            var stockWeapons = listing.Slider(Settings.stockWeaponsMultiplier, 1f, 20f);
            Settings.stockWeaponsMultiplier = (float)
                Math.Round(stockWeapons, MidpointRounding.AwayFromZero);

            // Weapon price
            listing.Label($"Weapon price markup: {Settings.priceWeaponMarkup:P0}");
            var weaponPrice = listing.Slider(Settings.priceWeaponMarkup, 1f, 5f);
            Settings.priceWeaponMarkup = (float)(
                Math.Round(weaponPrice * 2, MidpointRounding.AwayFromZero) / 2f
            );

            // Ammo price
            listing.Label($"Ammo price markup: {Settings.priceAmmoMarkup:P0}");
            var ammoPrice = listing.Slider(Settings.priceAmmoMarkup, 1f, 5f);
            Settings.priceAmmoMarkup = (float)(
                Math.Round(ammoPrice * 2, MidpointRounding.AwayFromZero) / 2f
            );

            listing.CheckboxLabeled("Add ammo for weapons", ref Settings.addAmmoForWeapons);

            listing.End();
        }

        public override string SettingsCategory() => "[CE] TradersHaveAmmo";
    }

    public class CombatExtendedTradersHaveAmmoSettings : ModSettings
    {
        public float stockMultiplier = 1f;
        public float stockAmmoMultiplier = 2f;
        public float stockWeaponsMultiplier = 1f;
        public float priceWeaponMarkup = 1f;
        public float priceAmmoMarkup = 3f;
        public bool addAmmoForWeapons = true;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref stockMultiplier, "stockMultiplier", 1f);
            Scribe_Values.Look(ref stockAmmoMultiplier, "stockAmmoMultiplier", 2f);
            Scribe_Values.Look(ref stockWeaponsMultiplier, "stockWeaponsMultiplier", 1f);
            Scribe_Values.Look(ref priceWeaponMarkup, "priceWeaponMarkup", 1f);
            Scribe_Values.Look(ref priceAmmoMarkup, "priceAmmoMarkup", 3f);
            Scribe_Values.Look(ref addAmmoForWeapons, "addAmmoForWeapons", true);
        }
    }
}
