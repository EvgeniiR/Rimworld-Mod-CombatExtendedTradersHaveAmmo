# Combat Extended Traders Have Ammo

[Steam Workshop · RimWorld 1.6 and 1.7](https://steamcommunity.com/sharedfiles/filedetails/?id=3578450345) · [Compatibility and test notes](Compatibility.md)

Load [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077), [Combat Extended](https://steamcommunity.com/sharedfiles/filedetails/?id=2890901044), then this mod. Enable only one copy of the mod.

### What changes in trade

- Newly generated stock includes matching CE ammunition when available. Guns sharing a calibre share the supply. Secondary barrels can request a different calibre.
- The mod tops up existing ammo. The default target is 200% of a base batch, usually 10% of the ammo stack limit before the multiplier. A 5,000-round stack limit gives a target of 1,000 rounds. A trader who already has 700 gets up to 300 more.
- Extra goods for visitors and pack animals are limited by remaining weight in kilograms. CE bulk can exceed capacity. Existing cargo stays intact. Settlements and orbital traders have no pawn carrying limit.
- When weight is tight, each ammo type gets roughly the same fraction of its missing stock. For example, a trader missing 1,000 rifle rounds and 500 pistol rounds can bring about 500 and 250 if half their total weight fits. Caravans keep their original pack animals.
- Weapon and general stock default to 100%. Higher weapon settings keep the original item and roll quality separately for each extra weapon. General stock applies to stacks of ordinary goods, including silver.
- The default price factors are 100% for weapons and 300% for ammo. They apply to purchases by the player. Set both to 100% to leave prices to the game and other mods.

### Updating

The package ID, assembly name, mod class and all six existing settings keys are unchanged. Weight limits always apply to extra goods for visitors and pack animals.

The new fallback option is enabled by default. It covers CE sell-only calibres and active rounds that lose their trade tags under The Generic Ammo Experience. It applies when a weapon has no normally tradable alternative. Turn it off for stricter trade rules.

Stock settings apply on the next generation or restock. Reopening the trade window does not refill the trader. Existing saves require no inventory migration. The mod adds no persistent game objects of its own.

### Build and test

Use the .NET 8 SDK. The build targets .NET Framework 4.7.2 and restores RimWorld 1.6 reference assemblies from NuGet. Point it at the Steam Workshop directory containing the Harmony and CE mod folders.

```sh
dotnet build Source -c Release -p:WorkshopDir="/path/to/steamapps/workshop/content/294100"
dotnet run --project Tests -c Release
```

The default Steam path is `~/.steam/debian-installation/steamapps`. Alternatively set `-p:CombatExtendedDir=...` and `-p:HarmonyDir=...` to the respective folders that contain `Assemblies/`. For Harmony, use its `1.6` folder.

With CE Guns and CE Attachments installed, pass the Workshop directory to the tests to check their XML links as well.

```sh
dotnet run --project Tests -c Release -- "/path/to/steamapps/workshop/content/294100"
```

For a local install, place `About/` and `Assemblies/CombatExtendedTradersHaveAmmo.dll` together in a folder under RimWorld's `Mods/`. RimWorld uses the folder name in the settings filename. Keep the previous folder name (`3578450345` for Workshop installs) to reuse existing settings. Harmony, CE and the game assemblies stay in their own locations.
