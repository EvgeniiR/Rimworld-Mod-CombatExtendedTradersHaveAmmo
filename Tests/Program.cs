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
            Caravan, ProportionalAmmo, CaravanAmmoMix, AmmoCapacity, HeavyAmmo, Constraints, Recovery, OtherMod })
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
            loaded.Where(x => x.def == second).Sum(x => x.stackCount) == 40,
            "equal shares despite exhausted CE bulk");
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

    static Dictionary<ThingDef, int> LoadAmmo(List<StockRequest> plan, params float[] free)
    {
        var party = new List<Pawn>();
        var cargo = new PawnCargo(party, true);
        try
        {
            party.Add(Trader(100));
            foreach (float kg in free)
                party.Add(new Pawn { Role = TraderCaravanRole.Carrier, Free = kg });
            Check(PawnCargo.Defer(Parms, plan), "defer cargo");
            cargo.Load();
            Check(party.Count == free.Length + 1 && !party[0].inventory.Added.Any(), "changed carriers");
            foreach (var p in party.Skip(1))
                Check(p.inventory.Added.Sum(t => t.stackCount * t.def.Mass) <= Math.Max(0, p.Free) + 0.0001,
                    "overloaded carrier");
            return party.SelectMany(p => p.inventory.Added).GroupBy(t => t.def)
                .ToDictionary(g => g.Key, g => g.Sum(t => t.stackCount));
        }
        finally { cargo.Close(); }
    }

    static void ProportionalAmmo()
    {
        var light = new AmmoDef { defName = "light", Mass = 0.0625f, stackLimit = 5000 };
        var heavy = new AmmoDef { defName = "heavy", Mass = 0.25f, stackLimit = 5000 };
        var stock = new List<Thing> { Gun(light), Gun(heavy), Gun(light), new(heavy, 500) };
        var plan = StockPlan.Create(stock, Parms, Settings);
        // 1,000 light and 500 missing heavy rounds weigh 187.5 kg. Half fits.
        var loaded = LoadAmmo(plan, -10, 30, 63.75f);
        Check(loaded[light] == 500 && loaded[heavy] == 250, "proportional top-up");
        plan.Reverse();
        loaded = LoadAmmo(plan, 93.75f);
        Check(loaded[light] == 500 && loaded[heavy] == 250, "stock order bias");
        loaded = LoadAmmo(plan, 200);
        Check(loaded[light] == 1000 && loaded[heavy] == 500, "uncapped top-up");

        var parms = Parms;
        parms.maxTotalMass = 93.75f + 15 + 125; // includes original guns and rounds
        var visitor = Trader(300);
        new IncidentWorker_VisitorGroup(() => Generator.Generate(parms, stock))
            .TryConvertOnePawnToSmallTrader(new() { visitor });
        Check(visitor.inventory.Added.Single(t => t.def == light).stackCount == 500 &&
            visitor.inventory.Added.Single(t => t.def == heavy).stackCount == 250, "generator mass budget");
    }

    static void CaravanAmmoMix()
    {
        // A recorded combat supplier had 37.83 kg left on one of five muffalo.
        var weights = new[] { .013f, .013f, .239f, 2.2f, .017f, .013f, .25f, .022f, .026f };
        var counts = new[] { 1000, 1000, 44, 20, 1000, 1000, 53, 1000, 1000 };
        var plan = weights.Select((mass, i) => new StockRequest(
            new AmmoDef { Mass = mass, defName = "ammo" + i, stackLimit = 5000 }, counts[i])).ToList();
        var loaded = LoadAmmo(plan, -421.908f, 37.83f, -483.379f, -204.982f, -62.626f);
        foreach (var req in plan)
            Check(Math.Abs(loaded[req.Def] / (double)req.Count - 0.21) < 0.06, "starved calibre");
        plan.Reverse();
        var reverse = LoadAmmo(plan, 37.83f);
        Check(loaded.All(kv => reverse[kv.Key] == kv.Value), "reversed caravan");
    }

    static void AmmoCapacity()
    {
        var heavy = new AmmoDef { Mass = 1, stackLimit = 100 };
        var other = new AmmoDef { Mass = .125f, stackLimit = 100 };
        var goods = new ThingDef { Mass = .125f, stackLimit = 100 };
        var plan = new List<StockRequest> { new(heavy, 100), new(Round, 100), new(other, 100), new(goods, 5) };
        var loaded = LoadAmmo(plan, .5f, .5f);
        Check(loaded.Count == 2 && loaded[Round] == 4 && loaded[other] == 4, "unsplittable heavy round");
        loaded = LoadAmmo(plan, 1, .5f, .5f, .5f);
        Check(loaded[heavy] == 1 && loaded[Round] == 6 && loaded[other] == 6 && !loaded.ContainsKey(goods),
            "use leftover space for ammunition");
        loaded = LoadAmmo(plan, 1.25f);
        Check(loaded[heavy] == 1 && loaded[Round] == 1 && loaded[other] == 1, "one round per type");
        loaded = LoadAmmo(plan, 1);
        Check(loaded.Count == 2 && loaded[Round] + loaded[other] == 8, "tight budget");
        Check(LoadAmmo(plan, -2, 0).Count == 0, "already overloaded");

        // At 120 g, two 5.45 variants would crowd out the 12-gauge round.
        var variants = Enumerable.Range(0, 6).Select(i => new AmmoDef
            { defName = "variant" + i, Mass = .011f, stackLimit = 5000 }).ToArray();
        var shell = new AmmoDef { Mass = .059f, stackLimit = 5000 };
        var slug = new AmmoDef { Mass = .042f, stackLimit = 5000 };
        var rimfire = new AmmoDef { Mass = .003f, stackLimit = 5000 };
        var stock = new List<Thing> { Gun(variants), Gun(shell), Gun(slug), Gun(rimfire) };
        loaded = LoadAmmo(StockPlan.Create(stock, Parms, Settings), .1199951f);
        Check(loaded[shell] == 1 && loaded[slug] == 1 && loaded[rimfire] >= 1 &&
            variants.Count(a => loaded.ContainsKey(a)) == 1, "missing calibre before second variant");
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
