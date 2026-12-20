using System.Runtime.CompilerServices;
using CombatExtended;
using CombatExtendedTradersHaveAmmo;
using HarmonyLib;
using RimWorld;
using Verse;

static class Program
{
    static readonly TraderKindDef Kind = new();
    static readonly ThingSetMakerParams Parms = new() { traderDef = Kind, makingFaction = new() };
    static readonly ThingDef Rifle = new() { equipmentType = EquipmentType.Primary, Mass = 5 };
    static readonly AmmoDef Round = new() { stackLimit = 5000, Mass = 0.125f, Bulk = 0.25f };
    static readonly ThingSetMaker_TraderStock Generator = new();
    static CombatExtendedTradersHaveAmmoSettings Settings => CombatExtendedTradersHaveAmmoMod.Settings;

    static Thing Gun(params AmmoDef[] defs) => new(Rifle)
    {
        Component = new CompAmmoUser
        {
            CurAmmoSet = new() { ammoTypes = defs.Select(a => new AmmoLink { ammo = a }).ToList() }
        }
    };

    static Pawn Trader(float free) => new()
    {
        Faction = Parms.makingFaction, trader = new() { traderKind = Kind }, Free = free
    };

    static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    static void Main(string[] args)
    {
        RuntimeHelpers.RunClassConstructor(typeof(HarmonyPatcher).TypeHandle);
        if (args.Length > 0) WeaponData.Check(args[0]);
        foreach (Action test in new Action[] { Legacy, Stock, Ammo, GenericAmmo, Secondary, Pricing, Visitor,
            Caravan, HeavyAmmo, Constraints, Recovery, OtherMod })
        {
            CombatExtendedTradersHaveAmmoMod.Settings = new();
            test();
            Check(Log.Errors.Count == 0 && Rand.Depth == 0, string.Join("\n", Log.Errors));
            Console.WriteLine($"PASS {test.Method.Name}");
        }
    }

    static void Legacy()
    {
        Scribe_Values.Saved = new()
        {
            ["stockMultiplier"] = 1.5f, ["stockAmmoMultiplier"] = 3f, ["stockWeaponsMultiplier"] = 2f,
            ["priceWeaponMarkup"] = 2.5f, ["priceAmmoMarkup"] = 4f, ["addAmmoForWeapons"] = false
        };
        Settings.ExposeData();
        Check(Settings.stockMultiplier == 1.5f && Settings.stockAmmoMultiplier == 3 &&
            Settings.stockWeaponsMultiplier == 2 && Settings.priceWeaponMarkup == 2.5f &&
            Settings.priceAmmoMarkup == 4 && !Settings.addAmmoForWeapons &&
            Settings.allowSellOnlyAmmo, "old settings");
    }

    static void Stock()
    {
        Settings.stockMultiplier = 2.5f;
        Settings.stockWeaponsMultiplier = 3;
        var wood = new ThingDef { defName = "WoodLog", stackLimit = 75 };
        var gun = Gun(Round);
        gun.Stuff = wood;
        var logs = new Thing(wood, 75);
        var original = new Thing(Round, 100);
        var stock = new List<Thing> { gun, logs, original, new(Rifle) { Component = new CompUniqueWeapon() } };
        Generator.Generate(Parms, stock);
        Check(stock[0] == gun && stock[1] == logs && logs.stackCount == 75 && original.stackCount == 100,
            "original stock changed");
        Check(stock.Where(x => x.def == wood).Sum(x => x.stackCount) == 187, "round down");
        Check(stock.Where(x => x.def == Round).Sum(x => x.stackCount) == 1000, "top up");
        Check(stock.Skip(4).All(x => x.PostCalls == 1 && x.stackCount <= x.def.stackLimit), "invalid stack");
        Check(stock.Skip(4).Count(x => x.def == Rifle && x.Stuff == wood) == 2, "quality copies");
    }

    static void Ammo()
    {
        var special = new AmmoDef { tradeability = Tradeability.Sellable, stackLimit = 5,
            tradeTags = new() { "CE_AutoEnableTrade_Sellable" } };
        var disabled = Gun(Round);
        ((CompAmmoUser)disabled.Component).UseAmmo = false;
        var gun = Gun(Round, Round, null, special, new AmmoDef { tradeability = Tradeability.None });
        var stock = new List<Thing> { gun, new(Rifle) { Component = gun.Component }, Gun(Round), disabled };
        Generator.Generate(Parms, stock);
        Check(stock.Count == 5 && stock.Last().def == Round, "duplicates or restricted alternative");
        stock = new() { Gun(special) };
        Generator.Generate(Parms, stock);
        Check(stock.Last().def == special && stock.Last().stackCount == 2, "CE fallback");
        Settings.allowSellOnlyAmmo = false;
        stock = new() { disabled, Gun(special), Gun(null, new AmmoDef { destroyOnDrop = true }) };
        Generator.Generate(Parms, stock);
        Check(stock.Count == 3, "disabled or invalid ammo");
        var six = Enumerable.Range(0, 6).Select(_ => new AmmoDef { stackLimit = 100 }).ToArray();
        stock = new() { Gun(six) };
        Generator.Generate(Parms, stock);
        Check(stock.Skip(1).Select(t => t.def).Distinct().Count() == 2, "1 per 5");
    }

    static void GenericAmmo()
    {
        var arrow = new AmmoDef { tradeability = Tradeability.None, stackLimit = 5000,
            tradeTags = new() { "CE_AmmoInjector" },
            modContentPack = new() { PackageIdPlayerFacing = "CETeam.CombatExtended" } };
        bool HasAmmo() => StockPlan.Create(new() { Gun(arrow) }, default, Settings).Count == 1;
        Controller.settings.GenericAmmo = true;
        Check(!HasAmmo(), "CE alone must respect None");
        ModLister.Active = new() { PackageIdPlayerFacing = "rosalina.mating.press" };
        Check(HasAmmo(), "missing active generic arrow");
        arrow.menuHidden = true;
        Check(!HasAmmo(), "hidden ammo");
        arrow.menuHidden = false;
        arrow.tradeTags.Add("CE_AutoEnableTrade_None");
        Check(!HasAmmo(), "explicit ban");
        arrow.tradeTags.RemoveAt(1);
        arrow.modContentPack.PackageIdPlayerFacing = "another.mod";
        Check(!HasAmmo(), "unrelated mod");
        arrow.modContentPack = ModLister.Active;
        Check(HasAmmo(), "active generic round");
        Settings.allowSellOnlyAmmo = false;
        Check(!HasAmmo(), "strict mode");
        ModLister.Active = null;
        Controller.settings.GenericAmmo = false;
    }

    static void Secondary()
    {
        var grenade = new AmmoDef { stackLimit = 25 };
        var rifle = Gun(Round);
        rifle.Secondary = new CompUnderBarrel { ammoSet = Gun(grenade).TryGetComp<CompAmmoUser>().CurAmmoSet };
        var stock = new List<Thing> { rifle };
        Generator.Generate(Parms, stock);
        Check(stock.Count == 3 && stock[1].def == Round && stock[2].def == grenade &&
            stock[2].stackCount == 5, "underbarrel ammo");
        rifle.Secondary = new CompUnderBarrel { ammoSet = Gun(Round).TryGetComp<CompAmmoUser>().CurAmmoSet };
        stock = new() { rifle };
        Generator.Generate(Parms, stock);
        Check(stock.Count == 2 && stock[1].stackCount == 1000, "two barrels sharing one ammo type");
    }

    static void Pricing()
    {
        Settings.priceWeaponMarkup = 2;
        var row = new Tradeable { ThingDef = Round };
        Check(!row.TraderWillTrade, "unstocked ammo unlocked");
        row.FirstThingTrader = new(Round);
        Check(row.TraderWillTrade, "cannot buy stocked ammo");
        Check(TradeUtility.GetPricePlayerBuy(row.FirstThingTrader) == 7.5f &&
            TradeUtility.GetPricePlayerBuy(new(Rifle)) == 5 &&
            TradeUtility.GetPricePlayerBuy(new(new ThingDef { defName = "WoodLog" })) == 2.5f, "price");
        Check(row.GetPriceTooltip(TradeAction.PlayerSells) == "base" &&
            row.GetPriceTooltip(TradeAction.PlayerBuys).Contains("x3"), "tooltip");
        Settings.addAmmoForWeapons = false;
        Check(!row.TraderWillTrade, "disabled override");
    }

    static void Visitor()
    {
        Settings.stockWeaponsMultiplier = 20;
        Settings.stockMultiplier = 10;
        var visitor = Trader(20);
        var second = new AmmoDef { Mass = 0.125f, Bulk = 0.25f, stackLimit = 5000 };
        var stock = new List<Thing> { Gun(Round), Gun(second), new(new ThingDef { stackLimit = 500 }, 500) };
        var incident = new IncidentWorker_VisitorGroup(() =>
        {
            Generator.Generate(Parms, stock);
            Check(stock.Count == 3, "added before loading the original cargo");
            visitor.Component = new CompInventory(10, -4);
        });
        incident.TryConvertOnePawnToSmallTrader(new() { visitor });
        var loaded = visitor.inventory.Added;
        Check(loaded.All(x => x.def is AmmoDef) && loaded.Sum(x => x.stackCount) == 80 &&
            loaded.Any(x => x.def == second), "CE weight must apply even when bulk is exhausted");
        var overloaded = Trader(0);
        new IncidentWorker_VisitorGroup(() => Generator.Generate(Parms, stock))
            .TryConvertOnePawnToSmallTrader(new() { overloaded });
        Check(!overloaded.inventory.Added.Any() && stock.Count == 3, "overloaded visitor");
    }

    static void Caravan()
    {
        var first = new Pawn { Role = TraderCaravanRole.Carrier, Free = 1 };
        var second = new Pawn { Role = TraderCaravanRole.Carrier, Free = 2 };
        var guard = new Pawn { Role = TraderCaravanRole.Guard, Free = 30 };
        var trader = Trader(100);
        var stock = new List<Thing> { Gun(Round) };
        new PawnGroupKindWorker_Trader(pawns =>
        {
            pawns.Add(trader);
            Generator.Generate(Parms, stock);
            pawns.AddRange(new[] { guard, first, second });
        }).GeneratePawns(new());
        Check(stock.Count == 1 && !trader.inventory.Added.Any() && !guard.inventory.Added.Any() &&
            first.inventory.Added.Sum(x => x.stackCount) == 8 &&
            second.inventory.Added.Sum(x => x.stackCount) == 16, "split by remaining mass");
    }

    static void HeavyAmmo()
    {
        var bmg = new AmmoDef { stackLimit = 5000, Mass = 0.118f, Bulk = 0.14f };
        Settings.stockAmmoMultiplier = 10;
        var visitor = Trader(12);
        visitor.Component = new CompInventory(12, 7);
        var stock = new List<Thing> { Gun(bmg), Gun(bmg) };
        new IncidentWorker_VisitorGroup(() => Generator.Generate(Parms, stock))
            .TryConvertOnePawnToSmallTrader(new() { visitor });
        Check(visitor.inventory.Added.Sum(x => x.stackCount) == 101, ".50 BMG visitor");
        // The same trader kind at a settlement must have no leftover pawn limit.
        Generator.Generate(Parms, stock);
        Check(stock.Count == 3 && stock.Last().stackCount == 5000, "settlement target");
        Generator.Generate(Parms, stock);
        Check(stock.Count == 3, "existing ammo exceeded target");
    }

    static void Constraints()
    {
        var stock = new List<Thing> { Gun(Round) };
        var parms = Parms;
        parms.validator = def => def != Round;
        Generator.Generate(parms, stock);
        Check(stock.Count == 1, "validator");
        parms.validator = null;
        parms.maxThingMarketValue = 0.5f;
        Generator.Generate(parms, stock);
        Check(stock.Count == 1, "value cap");
        parms.maxThingMarketValue = null;
        parms.maxTotalMass = 7;
        Generator.Generate(parms, stock);
        Check(stock.Last().def == Round && stock.Last().stackCount == 16, "mass cap");
        Scribe_Values.Saved = new() { ["limitCargo"] = false };
        Settings.ExposeData();
        var full = Trader(0);
        new IncidentWorker_VisitorGroup(() => Generator.Generate(Parms, stock))
            .TryConvertOnePawnToSmallTrader(new() { full });
        Check(stock.Count == 2 && stock.Last().stackCount == 16 && !full.inventory.Added.Any(),
            "obsolete cargo setting bypassed capacity");

        var random = new Random(1);
        for (int i = 0; i < 10000; i++)
        {
            int requested = random.Next(1, 100000);
            double free = random.NextDouble() * 500;
            float unit = random.NextSingle() * 5;
            int n = StockDelivery.Fits(requested, free, unit);
            Check(n >= 0 && n <= requested && n * unit <= free &&
                (n == requested || (n + 1) * unit > free), "rounding or overflow");
        }
    }

    static void Recovery()
    {
        var visitor = Trader(0);
        try
        {
            new IncidentWorker_VisitorGroup(() => throw new InvalidOperationException())
                .TryConvertOnePawnToSmallTrader(new() { visitor });
        }
        catch (InvalidOperationException) { }
        var stock = new List<Thing> { Gun(new AmmoDef { defName = "broken" }), Gun(Round) };
        Generator.Generate(Parms, stock);
        Check(stock.Count == 3 && stock.Last().def == Round && Log.Errors.Count == 1, "scope or error isolation");
        Log.Errors.Clear();
    }

    static void OtherMod()
    {
        var other = new Harmony("test.other.trader");
        other.Patch(
            AccessTools.Method(typeof(ThingSetMaker_TraderStock), "Generate"),
            postfix: new HarmonyMethod(typeof(Program), nameof(ExtraGun)));
        var stock = new List<Thing>();
        Generator.Generate(new() { traderDef = new() { orbital = true } }, stock);
        Check(stock.Count == 2 && stock.Last().def == Round, "missed weapon from another postfix");
        other.Patch(AccessTools.PropertyGetter(typeof(Tradeable), nameof(Tradeable.TraderWillTrade)),
            postfix: new HarmonyMethod(typeof(Program), nameof(Disallow)));
        Check(!new Tradeable { FirstThingTrader = stock.Last() }.TraderWillTrade, "late trade veto");
        other.Patch(AccessTools.Method(typeof(TradeUtility), nameof(TradeUtility.GetPricePlayerBuy)),
            postfix: new HarmonyMethod(typeof(Program), nameof(Discount)));
        Check(TradeUtility.GetPricePlayerBuy(stock.Last()) == 3.75f, "price multipliers");
    }

    static void Discount(ref float __result) => __result *= 0.5f;
    static void Disallow(ref bool __result) => __result = false;
    static void ExtraGun(List<Thing> outThings) => outThings.Add(Gun(Round));
}
