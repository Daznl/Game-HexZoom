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
    // Technologies that must all be known.
    [JsonProperty("requires")] public List<string> Requires = new List<string>();
    // People it houses (0 for buildings that aren't homes).
    [JsonProperty("capacity")] public int Capacity;
    // Material -> amount, paid bit by bit as the work progresses.
    [JsonProperty("cost")] public Dictionary<string, int> Cost = new Dictionary<string, int>();
    // Builder stamina-days of work.
    [JsonProperty("labour")] public int Labour;
    // Workers on the site, before a race has building companies.
    [JsonProperty("builders")] public int Builders = 3;

    [JsonIgnore] public bool IsHouse => Category == "Housing";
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

    // Whether any of the race's jobs gathers this material, i.e. it can come in over time.
    public static bool Gathered(JobManager jobs, string material) => material switch
    {
        Wood => jobs.Jobs.Any(j => j.ResourceType == GameResource.MainWood || j.ResourceType == GameResource.BonusWood),
        Ore => jobs.Jobs.Any(j => j.ResourceType == GameResource.MainOre || j.ResourceType == GameResource.BonusOre),
        _ => false,
    };
}

// Every building definition, loaded once from the buildings.json embedded in this assembly.
public class BuildingCatalogue
{
    public List<BuildingDefinition> Buildings { get; private set; } = new List<BuildingDefinition>();
    private Dictionary<string, BuildingDefinition> byId = new Dictionary<string, BuildingDefinition>();

    public BuildingDefinition Get(string id) => byId.TryGetValue(id, out var b) ? b : null;
    public IEnumerable<BuildingDefinition> Houses => Buildings.Where(b => b.IsHouse);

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
        return Parse(reader.ReadToEnd(), TechnologyTree.Standard);
    }

    // Parses and checks the catalogue. Throws on duplicate ids, unknown technologies or materials,
    // and on houses without room or work.
    public static BuildingCatalogue Parse(string json, TechnologyTree tree)
    {
        FileModel model = JsonConvert.DeserializeObject<FileModel>(json);
        var catalogue = new BuildingCatalogue { Buildings = model.Buildings };
        foreach (BuildingDefinition b in catalogue.Buildings)
        {
            if (!catalogue.byId.TryAdd(b.Id, b)) throw new InvalidDataException($"Duplicate building id '{b.Id}'");
            foreach (string tech in b.Requires)
            {
                if (tree.Get(tech) == null) throw new InvalidDataException($"{b.Id}: unknown technology '{tech}'");
            }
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
        return catalogue;
    }

    public bool Unlocked(BuildingDefinition b, TechnologyManager tech) =>
        b.Requires.All(id => tech != null && tech.Knows(id));

    // The roomiest house the race knows how to build and can get the materials for. A material
    // counts if the store covers this house on top of what open sites still owe, or if the race
    // gathers it and no site is already stalled waiting for it (so slow materials such as ore
    // don't pile up half-built houses). The mud hut always qualifies.
    public BuildingDefinition BestHouse(RaceManager race)
    {
        var sites = HousingPlanner.Sites(race);
        bool Obtainable(string material, int amount)
        {
            int owed = sites.Sum(s => s.building.Definition.Cost.GetValueOrDefault(material) - s.paid.GetValueOrDefault(material));
            if (BuildingMaterial.Stock(race.resourceManager.resourceStruct, material) - owed >= amount) return true;
            bool stalled = sites.Any(s => s.waitingForMaterials && s.building.Definition.Cost.ContainsKey(material));
            return !stalled && BuildingMaterial.Gathered(race.jobManager, material);
        }
        return Houses.Where(h => Unlocked(h, race.technology))
                     .Where(h => h.Cost.All(c => Obtainable(c.Key, c.Value)))
                     .OrderByDescending(h => h.Capacity)
                     .First();
    }
}
