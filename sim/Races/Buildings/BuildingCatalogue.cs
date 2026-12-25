using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

// One kind of building, from buildings.json.
public class BuildingDefinition
{
    [JsonProperty("id")] public string Id;
    [JsonProperty("name")] public string Name;
    [JsonProperty("category")] public string Category;
    [JsonProperty("description")] public string Description = "";
    // Technologies that must all be known, and one of requiresAny if any are listed.
    [JsonProperty("requires")] public List<string> Requires = new List<string>();
    [JsonProperty("requiresAny")] public List<string> RequiresAny = new List<string>();
    // People it houses (0 for buildings that aren't homes).
    [JsonProperty("capacity")] public int Capacity;
    // Workplace: the trade (trades.json) that works in it, and how many workers it holds.
    [JsonProperty("trade")] public string Trade;
    [JsonProperty("workers")] public int Workers;
    // Civic: the settlement tier it goes with, a hint for the display. It gates nothing (see Needs).
    [JsonProperty("minTier")] public int MinTier = 1;
    // Land: the built use of a tile it adds to (Sites.Kinds) and the worker slots it adds.
    [JsonProperty("site")] public string SiteKind;
    [JsonProperty("slots")] public int Slots;
    // Land: how many times the labour it takes on woodland, which has to be cleared first.
    [JsonProperty("woodland")] public float Woodland = 1f;
    // Built only in a settlement beside water (see Settlements.IsCoastal).
    [JsonProperty("coastal")] public bool Coastal;
    // Effect key (see TechEffect) -> amount when the whole race lives in settlements that have one.
    [JsonProperty("effects")] public Dictionary<string, float> Effects = new Dictionary<string, float>();
    // A building whose effects this one takes over in a settlement that has both.
    [JsonProperty("replaces")] public string Replaces;
    // Material -> amount, paid bit by bit as the work progresses.
    [JsonProperty("cost")] public Dictionary<string, int> Cost = new Dictionary<string, int>();
    // Builder stamina-days of work.
    [JsonProperty("labour")] public int Labour;
    // Workers on the site, before a race has building companies.
    [JsonProperty("builders")] public int Builders = 3;

    [JsonIgnore] public bool IsHouse => Category == "Housing";
    [JsonIgnore] public bool IsWorkplace => Category == "Workplace";
    [JsonIgnore] public bool IsCivic => Category == "Civic";
    [JsonIgnore] public bool IsLand => Category == "Land";

    public IEnumerable<string> AllRequirements => Requires.Concat(RequiresAny);
}

// The materials a building can cost, mapped onto the race's resource store.
public static class BuildingMaterial
{
    public const string Wood = "wood";
    public const string Ore = "ore";

    public static readonly string[] All = { Wood, Ore };

    // Wood and ore from bonus tiles (rich forests, rich veins) count as the same material.
    public static int Stock(ResourceStruct store, string material) => material switch
    {
        Wood => store.Wood + store.BonusWood,
        Ore => store.Ore + store.BonusOre,
        _ => 0,
    };

    // Takes from the main store first, then the bonus store.
    public static void Take(ref ResourceStruct store, string material, int amount)
    {
        if (material == Wood)
        {
            int main = System.Math.Min(amount, store.Wood);
            store.Wood -= main;
            store.BonusWood -= amount - main;
        }
        else if (material == Ore)
        {
            int main = System.Math.Min(amount, store.Ore);
            store.Ore -= main;
            store.BonusOre -= amount - main;
        }
    }

    public static GameResource Resource(string material) => material == Ore ? GameResource.MainOre : GameResource.MainWood;

    // Whether any of the settlement's jobs gathers this material, i.e. it can come in over time.
    public static bool Gathered(JobManager jobs, string material, Town town) => material switch
    {
        Wood => jobs.Jobs.Any(j => (j.ResourceType == GameResource.MainWood || j.ResourceType == GameResource.BonusWood) && JobManager.Fits(j, town)),
        Ore => jobs.Jobs.Any(j => (j.ResourceType == GameResource.MainOre || j.ResourceType == GameResource.BonusOre) && JobManager.Fits(j, town)
                                  && !JobManager.WorkedOut(j)),
        _ => false,
    };
}

// Whether a settlement can get the materials for a building: a material counts if its store covers
// it on top of what its open sites still owe, or if its people gather it and no site of its own is
// already stalled waiting for it (so slow materials such as ore don't pile up half-built sites).
// Worked out once for many buildings; Reserve adds a newly started site's cost to what is owed.
public class MaterialCheck
{
    private readonly ResourceStruct store;
    private readonly Dictionary<string, int> owed = new Dictionary<string, int>();
    private readonly HashSet<string> comingIn = new HashSet<string>();

    public MaterialCheck(RaceManager race, Town town)
    {
        store = town.Store;
        var sites = town.constructionsInProgress;
        foreach (string material in BuildingMaterial.All)
        {
            owed[material] = sites.Sum(s => s.CostOf(material) - s.paid.GetValueOrDefault(material));
            bool stalled = sites.Any(s => s.waitingForMaterials && s.building.Definition.Cost.ContainsKey(material));
            if (!stalled && BuildingMaterial.Gathered(race.jobManager, material, town)) comingIn.Add(material);
        }
    }

    public bool CanGet(BuildingDefinition building, float share = 1f) =>
        building.Cost.All(c => BuildingMaterial.Stock(store, c.Key) - owed.GetValueOrDefault(c.Key) >= c.Value * share || comingIn.Contains(c.Key));

    public void Reserve(BuildingDefinition building)
    {
        foreach (var (material, amount) in building.Cost) owed[material] = owed.GetValueOrDefault(material) + amount;
    }
}

// Every building definition, loaded once from the buildings.json embedded in this assembly.
public class BuildingCatalogue
{
    public List<BuildingDefinition> Buildings { get; private set; } = new List<BuildingDefinition>();
    private Dictionary<string, BuildingDefinition> byId = new Dictionary<string, BuildingDefinition>();

    public BuildingDefinition Get(string id) => byId.TryGetValue(id, out var b) ? b : null;
    public IEnumerable<BuildingDefinition> Houses => Buildings.Where(b => b.IsHouse);
    public IEnumerable<BuildingDefinition> Civic => Buildings.Where(b => b.IsCivic);
    public IEnumerable<BuildingDefinition> LandOf(string siteKind) => Buildings.Where(b => b.IsLand && b.SiteKind == siteKind);
    public IEnumerable<BuildingDefinition> WorkplacesOf(string tradeId) => Buildings.Where(b => b.IsWorkplace && b.Trade == tradeId);
    public IEnumerable<BuildingDefinition> WithEffects => Buildings.Where(b => b.Effects.Count > 0);

    private static BuildingCatalogue standard;
    public static BuildingCatalogue Standard => standard ??= LoadEmbedded();

    private class FileModel
    {
        [JsonProperty("materials")] public List<string> Materials = new List<string>();
        [JsonProperty("buildings")] public List<BuildingDefinition> Buildings = new List<BuildingDefinition>();
    }

    public static BuildingCatalogue LoadEmbedded()
    {
        var assembly = typeof(BuildingCatalogue).Assembly;
        string resource = assembly.GetManifestResourceNames().First(n => n.EndsWith("buildings.json"));
        using Stream stream = assembly.GetManifestResourceStream(resource);
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd(), TechnologyTree.Standard, TradeCatalogue.Standard);
    }

    private static readonly string[] Categories = { "Housing", "Workplace", "Civic", "Land" };

    // Parses and checks the catalogue. Throws on duplicate ids, unknown categories, technologies,
    // trades, effects or materials, on houses without room, workplaces without workers, land without
    // a known site or slots, and on buildings without work. With trades given, every trade must have a workplace.
    public static BuildingCatalogue Parse(string json, TechnologyTree tree, TradeCatalogue trades = null)
    {
        FileModel model = JsonConvert.DeserializeObject<FileModel>(json);
        var catalogue = new BuildingCatalogue { Buildings = model.Buildings };
        foreach (BuildingDefinition b in catalogue.Buildings)
        {
            if (!catalogue.byId.TryAdd(b.Id, b)) throw new InvalidDataException($"Duplicate building id '{b.Id}'");
            if (!Categories.Contains(b.Category)) throw new InvalidDataException($"{b.Id}: unknown category '{b.Category}'");
            foreach (string tech in b.AllRequirements)
            {
                if (tree.Get(tech) == null) throw new InvalidDataException($"{b.Id}: unknown technology '{tech}'");
            }
            foreach (string effect in b.Effects.Keys)
            {
                if (!TechEffect.All.Contains(effect)) throw new InvalidDataException($"{b.Id}: unknown effect '{effect}'");
            }
            if (b.IsWorkplace)
            {
                if (b.Workers <= 0) throw new InvalidDataException($"{b.Id}: a workplace needs workers");
                if (trades != null && trades.Trade(b.Trade) == null) throw new InvalidDataException($"{b.Id}: unknown trade '{b.Trade}'");
            }
            if (b.IsLand)
            {
                if (!Sites.Kinds.Contains(b.SiteKind)) throw new InvalidDataException($"{b.Id}: unknown site '{b.SiteKind}'");
                if (b.Slots <= 0) throw new InvalidDataException($"{b.Id}: land needs slots");
                if (b.Woodland < 1f) throw new InvalidDataException($"{b.Id}: woodland can't take less labour than open ground");
            }
            if (b.IsCivic && (b.MinTier < 1 || b.MinTier > Settlements.Tiers.Count))
                throw new InvalidDataException($"{b.Id}: minTier must be 1-{Settlements.Tiers.Count}");
            foreach (string material in b.Cost.Keys)
            {
                if (!BuildingMaterial.All.Contains(material) || !model.Materials.Contains(material))
                    throw new InvalidDataException($"{b.Id}: unknown material '{material}'");
            }
            if (b.Labour <= 0) throw new InvalidDataException($"{b.Id}: labour must be positive");
            if (b.Builders <= 0) throw new InvalidDataException($"{b.Id}: builders must be positive");
            if (b.IsHouse && b.Capacity <= 0) throw new InvalidDataException($"{b.Id}: a house needs a capacity");
        }
        if (!catalogue.Houses.Any(h => h.Requires.Count == 0 && h.Cost.Count == 0))
            throw new InvalidDataException("There must be a house any race can build with no technology or materials");
        foreach (BuildingDefinition b in catalogue.Buildings.Where(b => b.Replaces != null))
        {
            if (catalogue.Get(b.Replaces) == null) throw new InvalidDataException($"{b.Id}: replaces unknown building '{b.Replaces}'");
        }
        foreach (TradeDefinition trade in trades?.Trades ?? Enumerable.Empty<TradeDefinition>())
        {
            if (!catalogue.WorkplacesOf(trade.Id).Any()) throw new InvalidDataException($"Trade '{trade.Id}' has no workplace");
        }
        return catalogue;
    }

    public bool Unlocked(BuildingDefinition b, TechnologyManager tech) =>
        b.Requires.All(id => tech != null && tech.Knows(id)) && (b.RequiresAny.Count == 0 || b.RequiresAny.Any(id => tech != null && tech.Knows(id)));

    // The roomiest house the race knows how to build and the settlement can get the materials for
    // (see MaterialCheck). The mud hut always qualifies.
    public BuildingDefinition BestHouse(RaceManager race, Town town)
    {
        var materials = new MaterialCheck(race, town);
        return Houses.Where(h => Unlocked(h, race.technology))
                     .Where(h => materials.CanGet(h))
                     .OrderByDescending(h => h.Capacity)
                     .First();
    }
}
