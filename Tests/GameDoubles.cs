// Only the API touched by the mod. Tests exercise real Harmony dispatch, not Unity.
using System.Runtime.CompilerServices;
using CombatExtended;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace UnityEngine { public struct Rect { } }

namespace Verse
{
    public class StaticConstructorOnStartupAttribute : Attribute { }
    public class ModContentPack { public string PackageIdPlayerFacing; }
    public static class ModLister
    {
        public static ModContentPack Active;
        public static ModContentPack GetActiveModWithIdentifier(string id, bool ignorePostfix) =>
            Active?.PackageIdPlayerFacing == id ? Active : null;
    }
    public class Mod(ModContentPack content)
    {
        public ModContentPack Content = content;
        public T GetSettings<T>() where T : new() => new();
        public virtual string SettingsCategory() => "";
        public virtual void DoSettingsWindowContents(Rect rect) { }
    }
    public class ModSettings { public virtual void ExposeData() { } }
    public static class Scribe_Values
    {
        public static Dictionary<string, object> Saved = new();
        public static void Look<T>(ref T value, string key, T fallback) =>
            value = Saved.TryGetValue(key, out var old) ? (T)old : fallback;
    }
    public class Listing_Standard
    {
        public void Begin(Rect rect) { }
        public void End() { }
        public void Label(string label) { }
        public float Slider(float n, float min, float max) => n;
        public void CheckboxLabeled(string text, ref bool value) { }
    }
    public static class Log
    {
        public static List<string> Errors = new();
        public static void ErrorOnce(string text, int key) => Errors.Add(text);
        public static void WarningOnce(string text, int key) => Errors.Add(text);
    }
    public static class Rand
    {
        public static int Depth;
        public static void PushState() => Depth++;
        public static void PopState() => Depth--;
        public static int Range(int min, int max) => max - 1;
    }
    public enum EquipmentType { None, Primary }
    public enum ThingCategory { Item, Pawn }
    public class ThingDef
    {
        public ModContentPack modContentPack;
        public string defName;
        public int stackLimit = 1;
        public bool destroyOnDrop, tradeNeverStack, tradeNeverGenerateStacked, MadeFromStuff;
        public float Mass, Bulk;
        public List<string> tradeTags;
        public ThingCategory category;
        public EquipmentType equipmentType;
        public Tradeability tradeability = Tradeability.All;
        public float GetStatValueAbstract(string stat) => stat == StatDefOf.Mass ? Mass : Bulk;
        public bool HasComp(Type t) => equipmentType == EquipmentType.Primary;
    }
    public class Thing(ThingDef def = null, int count = 1)
    {
        public ThingDef def = def, Stuff;
        public int stackCount = count, PostCalls;
        public bool Destroyed, Spawned;
        public object ParentHolder, Component, Secondary;
        public float MarketValue = 1;
        public T TryGetComp<T>() where T : class => Component as T ?? Secondary as T;
        public float GetStatValue(string stat) => stat == StatDefOf.Mass ? def.Mass : def.Bulk;
        public void Destroy() => Destroyed = true;
        public void PostGeneratedForTrader(TraderKindDef trader, PlanetTile tile, Faction faction)
        {
            if (def.defName == "broken") throw new InvalidOperationException("broken def");
            PostCalls++;
        }
    }
    public static class ThingMaker
    {
        public static Thing MakeThing(ThingDef def, ThingDef stuff) => new(def) { Stuff = stuff };
    }
    public class Pawn : Thing
    {
        public Pawn_TraderTracker trader;
        public Faction Faction;
        public bool Dead;
        public Inventory inventory = new();
        public float Free;
        public TraderCaravanRole Role;
        public TraderCaravanRole GetTraderCaravanRole() => Role;
    }
    public class Inventory
    {
        public Inventory innerContainer => this;
        public List<Thing> Added = new();
        public int TryAdd(Thing item, int count)
        {
            if (item.stackCount == count)
            {
                item.ParentHolder = this;
                Added.Add(item);
            }
            else
            {
                Added.Add(new Thing(item.def, count));
                item.stackCount -= count;
            }
            return count;
        }
    }
}

namespace CombatExtended
{
    public class AmmoDef : ThingDef { public bool menuHidden; }
    public class Settings { public bool EnableAmmoSystem = true, GenericAmmo; }
    public static class Controller { public static Settings settings = new(); }
    public class AmmoLink { public AmmoDef ammo; }
    public class AmmoSetDef { public List<AmmoLink> ammoTypes; }
    public class CompAmmoUser { public AmmoSetDef CurAmmoSet; public bool UseAmmo = true; }
    public class CompUnderBarrel
    {
        public CompUnderBarrel Props => this;
        public CompUnderBarrel propsUnderBarrel => this;
        public AmmoSetDef ammoSet;
    }
    public static class AmmoUtility { public static bool IsAmmoSystemActive(AmmoSetDef set) => true; }
    public static class CE_StatDefOf { public const string Bulk = "Bulk"; }
    public class CompInventory(float weight, float bulk)
    {
        public float GetAvailableWeight() => weight;
        public float GetAvailableBulk(bool update) => bulk;
    }
}

namespace RimWorld.Planet { public enum PlanetTile { Invalid } }

namespace RimWorld
{
    public enum TradeAction { PlayerBuys, PlayerSells }
    public enum TraderCaravanRole { Trader, Guard, Carrier }
    public enum Tradeability { All, Sellable, None }
    public static class TradeabilityUtility
    {
        public static bool TraderCanSell(this Tradeability t) => t == Tradeability.All;
    }
    public class CompUniqueWeapon { }
    public class CompQuality { }
    public static class CompBiocodable { public static bool IsBiocoded(Thing t) => false; }
    public class TraderKindDef { public bool orbital; }
    public class Pawn_TraderTracker { public TraderKindDef traderKind; }
    public class Faction { }
    public class ThingFilter { public bool Allows(ThingDef def) => true; }
    public struct ThingSetMakerParams
    {
        public TraderKindDef traderDef;
        public Faction makingFaction;
        public PlanetTile? tile;
        public Predicate<ThingDef> validator;
        public ThingFilter filter;
        public float? maxTotalMass, maxThingMarketValue;
        public bool? allowNonStackableDuplicates;
    }
    public static class StockGeneratorUtility
    {
        public static Thing TryMakeForStockSingle(ThingDef def, int count, Faction faction) =>
            def.tradeability.TraderCanSell() ? new Thing(def, count) : throw new InvalidOperationException();
    }
    public static class MassUtility { public static float FreeSpace(Pawn pawn) => pawn.Free; }
    public static class StatDefOf { public const string Mass = "Mass"; }
    public static class TradeSession { public static bool giftMode; }
    public class Tradeable
    {
        public Thing FirstThingTrader;
        public ThingDef ThingDef;
        public bool TraderWillTrade { [MethodImpl(MethodImplOptions.NoInlining)] get => false; }
        [MethodImpl(MethodImplOptions.NoInlining)]
        public string GetPriceTooltip(TradeAction action) => "base";
    }
    public static class TradeUtility
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float GetPricePlayerBuy(Thing thing) => 2.5f;
    }
    public class ThingSetMaker_TraderStock
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public void Generate(ThingSetMakerParams parms, List<Thing> outThings) { }
    }
    public class IncidentWorker_VisitorGroup(Action generate)
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public bool TryConvertOnePawnToSmallTrader(List<Pawn> pawns) { generate(); return true; }
    }
    public class PawnGroupKindWorker_Trader(Action<List<Pawn>> generate)
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public void GeneratePawns(List<Pawn> outPawns) => generate(outPawns);
    }
}
