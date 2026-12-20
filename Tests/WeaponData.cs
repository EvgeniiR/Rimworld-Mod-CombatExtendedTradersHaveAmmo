using System.Xml.Linq;
using CombatExtended;
using CombatExtendedTradersHaveAmmo;
using RimWorld;
using Verse;

// Check actual weapon -> ammo set -> round links. This reads raw XML, before
// RimWorld applies inheritance, DLC requirements, mod patches or CE settings.
static class WeaponData
{
    static IEnumerable<XElement> Read(string directory) =>
        Directory.EnumerateFiles(directory, "*.xml", SearchOption.AllDirectories)
            .SelectMany(path => XDocument.Load(path).Root.Elements());

    public static void Check(string workshop)
    {
        var core = Read(Path.Combine(workshop, "2890901044", "Defs", "Ammo"));
        var packs = new[] { "3565025938", "3565026147" }
            .SelectMany(id => Read(Path.Combine(workshop, id, "1.6", "Defs"))).ToArray();
        var defs = core.Concat(packs).ToArray();
        var ammo = defs.Where(x => x.Name == "ThingDef" && x.Element("defName") != null)
            .ToDictionary(x => x.Element("defName").Value, x => new AmmoDef
            {
                defName = x.Element("defName").Value,
                stackLimit = 5000
            });
        var sets = defs.Where(x => x.Name == "CombatExtended.AmmoSetDef")
            .ToDictionary(x => x.Element("defName").Value);
        int weapons = 0, secondaries = 0;

        AmmoSetDef Resolve(XElement name) => new()
        {
            ammoTypes = sets[name.Value].Element("ammoTypes").Elements()
                .Select(e => new AmmoLink { ammo = ammo[e.Name.LocalName] }).ToList()
        };

        foreach (var weapon in packs.Where(x => x.Name == "ThingDef"))
        {
            var primary = weapon.Element("comps")?.Elements().Elements("ammoSet").SingleOrDefault();
            if (primary == null) continue;

            var main = Resolve(primary);
            var gun = new Thing(new ThingDef { equipmentType = EquipmentType.Primary })
            {
                Component = new CompAmmoUser { CurAmmoSet = main }
            };
            var barrels = new List<AmmoSetDef> { main };
            var secondary = weapon.Descendants("propsUnderBarrel").Elements("ammoSet").SingleOrDefault();
            if (secondary != null)
            {
                var other = Resolve(secondary);
                gun.Secondary = new CompUnderBarrel { ammoSet = other };
                barrels.Add(other);
                secondaries++;
            }

            var plan = StockPlan.Create(new() { gun }, default, new());
            if (plan.Select(r => r.Def).Distinct().Count() != plan.Count ||
                barrels.Any(b => !b.ammoTypes.Any(link => plan.Any(r => r.Def == link.ammo))))
                throw new Exception($"Check ammo for {weapon.Element("defName")}");
            weapons++;
        }
        if (weapons == 0 || secondaries == 0) throw new Exception("No weapon data");
        Console.WriteLine($"PASS CE Guns + CE Attachments XML ({weapons} weapons, {secondaries} secondary barrels)");
    }
}
