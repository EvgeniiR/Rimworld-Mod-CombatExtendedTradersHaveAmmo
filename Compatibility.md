# Trade integration and verification

## Where stock is generated

The mod reads the results of `ThingSetMaker_TraderStock.Generate(ThingSetMakerParams, List<Thing>)` in a low-priority Harmony postfix. This is the point where the actual weapon selection, existing ammo and additions from normal-priority postfixes are known together. A separate entry in every `TraderKindDef.stockGenerators` would receive a tile and faction, with no list of the other generators’ results. Re-running those generators would reroll the inventory.

`StockPlan` reads the original stock without replacing it. It checks active CE ammo sets, filters out duplicate links, prefers existing ammo and selects one type per five eligible types, rounded up. Each type has one target across all sets. It skips disabled and drop-destroyed ammo and prefers rounds that traders can normally sell. The optional fallback for `CE_AutoEnableTrade_Sellable` preserves supply for calibres such as 6×22 mm charged. It does not change the def.

`StockDelivery` uses `StockGeneratorUtility.TryMakeForStockSingle` for ordinary additions. It uses `ThingMaker` to preserve a specific material or make the CE exception. Both paths call `PostGeneratedForTrader` once per new stack. No quality grouping or replacement of the original weapon takes place. Unique and biocoded weapons are excluded from extra copies. A safety limit stops a single generation after 1,024 extra stack attempts.

| Trade path | How additions reach the trader |
| --- | --- |
| Settlement, including a player caravan visiting a base | The generated list goes into settlement stock. An existing settlement keeps its saved inventory until restock. |
| Orbital ship | The generated list goes into the ship. The faction can be null. |
| Small trader in a visitor group | The matching visitor gets first claim on their inventory for ordinary goods, equipment and food. The mod uses that pawn’s remaining weight allowance. |
| Arriving trade caravan | Ordinary goods determine the initial pack animals. The mod splits additions across actual carriers after generation. Guards and the trader do not become spare pack animals. |

`PawnCargo` scopes deferred delivery to visitor conversion and caravan generation. A Harmony finalizer restores the previous scope even if generation fails. Weight limits always apply to these deliveries. When present, a generator's own mass cap also applies.

### Cargo example

CE's `Defs/Ammo/HighCaliber/50BMG.xml` gives FMJ a mass of 0.118 kg and bulk of 0.14 per round. A default 1,000-round batch weighs 118 kg. At the maximum ammo multiplier two independent batches of 5,000 FMJ rounds would weigh 1,180 kg. Repeated guns now share a target. With 12 kg free, a carrier can take 101 of those rounds. The mod uses the smaller of RimWorld’s and CE’s remaining weight allowances when both are available. CE still tracks bulk, which can exceed capacity without preventing extra stock.

`AmmoAllocation` divides the available kilograms in proportion to the missing weight of each requested ammo type. It allows for one round per type where possible, scales the rest by a common fraction and rounds up the largest fractional remainders that fit. If even one of each will not fit, a missing ammo set gets priority over extra variants and top-ups. A shared round counts once across all weapons. It estimates weight from each def and rechecks the generated item's weight on each carrier. When the remaining space is split across animals, only types that can still fit on an individual animal compete for it. Extra weapons and ordinary goods follow ammo.

The mod leaves existing cargo and the number of pack animals unchanged. A carrier already at its weight limit can arrive without extra rounds. Other mods can add weight later.

### Compatibility boundaries

The mod uses the Workshop Harmony ID `evgeniir.ce.tradersammo`. A trader without an ammo stock generator can trade a stocked ammo row. The old blanket `TraderKindDef.WillTrade` override is gone. This changes the ability to sell unrelated ammo to traders who have none. RimWorld's trade row is shared in both directions, so matching colony ammo may also be sold on an unlocked row.

| Mod | Integration reviewed | Remaining check in game |
| --- | --- | --- |
| [Better Traders](https://steamcommunity.com/sharedfiles/filedetails/?id=2012774042) | Its trader definitions can change the starting quantities. This mod leaves trader XML intact. | Check a tribal trader selling ammo for a weapon outside its normal categories. |
| [Trading Options](https://github.com/joseasoler/trading-options/blob/8f716b3116c4295624c9e4b54322e2d9de601570/Source/Patches/StockScaling/StockGenerator_RandomCountOf_Patch.cs) | It scales generator counts. General and weapon multipliers here compound with those counts. | Start at 100% for both multipliers and check silver and caravan capacity. |
| [Vanilla Trading Expanded](https://github.com/Vanilla-Expanded/VanillaTradingExpanded/blob/85524a235b4ff6dc7b25858420518aa79ef35442/1.6/Source/VanillaTradingExpanded/HarmonyPatches.cs) | It changes market value. The purchase postfix multiplies the returned buy price, leaving market value and player sale prices alone. | Compare a fluctuating item at 100% and 300% in a fresh trade dialog. |
| [TraderGen](https://github.com/joseasoler/TraderGen/tree/61c3b2868623bb3e998c96a3a56434c841f1330d/Source/Harmony/StockGeneration) | Upstream adds goods in a postfix and replaces the trade-row permission check. The ammo fallback can turn a rejected stocked row back on. | Verify specializations and ideology restrictions with the exact installed fork. |
| [The Generic Ammo Experience](https://steamcommunity.com/sharedfiles/filedetails/?id=3284460811) | Its XML removes `CE_AutoEnableTrade` from some active ammo, including arrows. A fallback covers visible rounds owned by CE or this addon with `CE_AmmoInjector` and no explicit CE trade tag, only when both generic ammo and this addon are active. | The local test below verified matching ammo and buying arrows. Disable the fallback if another mod intentionally bars these rounds via `Tradeability.None`. |

Custom shops that bypass the trader stock maker, weapons appended later, and custom inventories loaded outside the two pawn generation methods need separate integration. Mods replacing the price calculation or final row permissions can override the result.

## Verification scope

Compiled against RimWorld 1.6.4871 reference assemblies, Combat Extended 16.7.4.0 and Harmony 2.4.3. The tests use real Harmony on small game doubles. They exercise the patches, old settings, trade rows, capacity arithmetic, failure cleanup, and ordering with a simulated stock postfix. The optional XML test resolved 37 weapons including seven secondary barrels from CE Guns and CE Attachments. It checks raw references with simulated tradeability and stack sizes. It does not load the game's XML patch pipeline.

### Local in-game checks

RimWorld 1.7.5041 recognised this mod as compatible with the updated version list. The same DLL loaded all six Harmony patches, generated rifle and underbarrel ammunition, and supplied five combat caravans. The installed versions of CE 16.7.4.0, CE Guns and CE Attachments still declared only up to RimWorld 1.6 and showed their own warnings.

Earlier checks used an isolated copy of RimWorld 1.7.5028 in headless mode, with Harmony 3.0.0.0-rc.11, CE 16.7.4.0, CE Guns, CE Attachments and a temporary test component. The component exercised the game methods directly. CE logged GPU texture read errors in headless mode. These runs did not verify rendering, the live 1.6 runtime or the four economy mods above.

- Scanned all 16 loaded trader kinds using the standard stock maker before pawn cargo limits. In the final run with standard CE ammo all 30 ammo-using weapons had matching stock. Tested the actual ship, settlement, visitor and caravan paths separately with a controlled selection of weapons.
- Confirmed that a player caravan received 20 rounds from a settlement and that both inventories and the silver balance changed. Verified the orbital trader's buy multiplier, sell price and tooltips. Tested primary and underbarrel ammo on the M16A4.
- Measured the same 60 visitors immediately before and after adding goods. Each group had 15 Outlander and 15 tribal visitors with their usual stock. With general goods at 2×, weapons at 1× and ammo at 2×, 11 of 30 were already overweight. With the sliders at 10×, 20× and 10× respectively, 8 of 30 were already overweight. The mod left all 19 inventories unchanged. No other visitor went over the weight limit. The groups used different pawns, so their starting loads cannot measure the effect of changing the sliders.
- The weight-only limit allowed extra goods for 18 visitors with no spare CE bulk. The number over the bulk limit rose from 36 to 56 out of 60. An obsolete `limitCargo=false` setting did not disable the weight limit.
- Separately tested 15 visitors at maximum stock settings with one M16A4 with a launcher or one Hécate II, plus 100 silver. All 15 received ammo, including five who already exceeded their CE bulk allowance. All 15 visitors and both test caravans stayed within their weight limits.
- Generated fresh saves with the previous Workshop DLL. Loading the saves with the updated mod preserved the settlement stock by ID, def and count, plus the saved slider values. A forced restock generated new merchandise.
- With The Generic Ammo Experience enabled, the first scan missed ammo for 14 of 27 weapons. After fixing the fallback, a new scan matched 29 of 29. Targeted checks covered three bows, a crossbow, a musket, a charge rifle and an RPG. The caravan successfully bought 20 arrows. With the CE ammo system off, a rifle and its launcher generated no extra ammo.

### Proportional ammo checks

- Replayed the recorded ammo requests and per-animal weight allowances of 100 combat suppliers with the new allocation code using test doubles and CE item masses. The number of caravans with exactly one matching round for at least one primary weapon fell from 50 to 1. The remaining case was an RPG round. The same 13 caravans had no free weight. A caravan with 37.83 kg free went from 2,000 rounds of 5.56×45, 15 of 7.62×39 and 2 of 7.62×54R to 418, 418 and 416 respectively.
- Generated 500 fresh caravans in headless RimWorld 1.7.5041 with CE, CE Guns and CE Attachments. The first 400 used default settings. The other 100 used 2× for general goods, weapons and ammo. No pack animals were added. None of the 2,250 carriers became overweight or had an existing overload increased. In six groups spawned on the map, the trader's goods matched the ammunition carried by the animals.
- At default settings, 82 of 100 combat suppliers had capacity and all 82 received extra ammo. Four had just one RPG round. One had 0.628 kg free and could take lighter rounds but no 2.8 kg RPG round. In the 2× group, 23 of 25 combat suppliers had capacity and received extra ammo. These independent samples cannot measure the effect of changing multipliers.

### Release checks in RimWorld 1.6

1. Load a copy of an existing save. Verify the five slider values and ammo toggle. Reopen an existing settlement twice, then trigger a restock and compare the inventory.
2. Generate a visitor and a caravan at maximum multipliers. Compare each pawn's remaining weight before and after delivery, including a pawn already over the CE bulk limit. Test a nearly full carrier and a weapon with an underbarrel launcher.
3. Spawn an orbital trader. Buy and sell ammo, compare both tooltips, then save and reload. Confirm the same items remain and no second batch appears.
4. Repeat with CE ammo disabled, generic ammo enabled, and each economy mod in the table. Check the log for Harmony errors and messages tagged `[CE Traders]`.
