using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

// Things a race does that teach it technologies. Each is counted per day (see TechnologyManager.RecordDay).
public enum TechActivity
{
    Food,       // a worker-day gathering or farming food
    Hunt,       // a worker-day hunting game (bonus food tiles)
    Wood,       // a worker-day cutting wood
    Ore,        // a worker-day mining ore
    RareOre,    // a worker-day mining rare ore (bonus ore tiles)
    Luxury,     // a worker-day gathering luxury resources (rare stones)
    Build,      // a worker-day building
    Explore,    // a worker-day exploring
    Community,  // living together: grows with population
    Faith,      // deaths, hunger and the passing of time turn people to the spirits
    Contact,    // time spent in contact with other races
    Fish,       // a worker-day fishing (out on the water in boats)
}

// One technology, as written in technologies.json.
public class TechnologyDefinition
{
    [JsonProperty("id")] public string Id;
    [JsonProperty("name")] public string Name;
    [JsonProperty("era")] public int Era;
    [JsonProperty("category")] public string Category;
    [JsonProperty("description")] public string Description = "";

    // All of these must be known first.
    [JsonProperty("requires")] public List<string> Requires = new List<string>();
    // And at least one of these, if any are listed.
    [JsonProperty("requiresAny")] public List<string> RequiresAny = new List<string>();

    [JsonProperty("minPopulation")] public int MinPopulation;
    [JsonProperty("minTowns")] public int MinTowns;
    [JsonProperty("minContacts")] public int MinContacts;

    // Only one technology per group can ever be known (e.g. the forms of government).
    [JsonProperty("exclusiveGroup")] public string ExclusiveGroup;

    // Activity name -> how many progress points one unit of that activity gives.
    [JsonProperty("learnedBy")] public Dictionary<string, float> LearnedByNames = new Dictionary<string, float>();
    // Effect key (see TechEffect) -> amount added to the race's modifier.
    [JsonProperty("effects")] public Dictionary<string, float> Effects = new Dictionary<string, float>();
    [JsonProperty("unlocks")] public List<string> Unlocks = new List<string>();
    // Scales the era's base cost for this technology.
    [JsonProperty("costFactor")] public float CostFactor = 1f;
    // False for technologies that only come from their own activities (or from other races), such
    // as Crystal Lore, which needs rare stones. Others also get the everyday "insight" trickle.
    [JsonProperty("insight")] public bool Insight = true;

    [JsonIgnore] public Dictionary<TechActivity, float> LearnedBy { get; internal set; } = new Dictionary<TechActivity, float>();
    [JsonIgnore] public float Cost { get; internal set; }
}

// The effect keys a technology can use. Each is summed over a race's known technologies.
public static class TechEffect
{
    public const string FoodYield = "foodYield";     // food gathered/farmed
    public const string HuntYield = "huntYield";     // food from hunting
    public const string FishYield = "fishYield";     // food from fishing (boats, landings, harbours)
    public const string WoodYield = "woodYield";
    public const string OreYield = "oreYield";       // ore and rare ore
    public const string AllYield = "allYield";       // every gathering job
    public const string Spoilage = "spoilage";       // monthly food spoilage
    public const string WinterFood = "winterFood";   // added to winter's food multiplier
    public const string PoorHarvest = "poorHarvest"; // chance of a poor harvest
    public const string Disease = "disease";         // disease chance
    public const string BuildSpeed = "buildSpeed";
    public const string BirthRate = "birthRate";
    public const string Accidents = "accidents";     // accidental deaths
    public const string Research = "research";       // all technology progress
    public const string Diffusion = "diffusion";     // learning from races in contact
    public const string Storage = "storage";         // years of food the race can keep (added to the base)
    public const string Sanitation = "sanitation";   // how big a town grows before crowding makes it unhealthy
    public const string Contagion = "contagion";     // chance of an epidemic starting or spreading
    public const string WalkOut = "walkOut";         // stamina a worker spends walking out to a tile
    public const string WalkHome = "walkHome";       // stamina spent carrying the load home
    public const string Wealth = "wealth";           // each settlement's income from its people

    public static readonly string[] All =
    {
        FoodYield, HuntYield, FishYield, WoodYield, OreYield, AllYield, Spoilage, WinterFood, PoorHarvest,
        Disease, BuildSpeed, BirthRate, Accidents, Research, Diffusion, Storage, Sanitation, Contagion,
        WalkOut, WalkHome, Wealth,
    };

    public static string Describe(string key, float value)
    {
        string pct = $"{(value >= 0 ? "+" : "")}{value * 100:0}%";
        return key switch
        {
            FoodYield => $"{pct} food gathering",
            HuntYield => $"{pct} hunting",
            FishYield => $"{pct} fishing",
            WoodYield => $"{pct} wood",
            OreYield => $"{pct} ore",
            AllYield => $"{pct} all gathering",
            Spoilage => $"{pct} food spoilage",
            WinterFood => $"{pct} winter food",
            PoorHarvest => $"{pct} poor harvest chance",
            Disease => $"{pct} disease",
            BuildSpeed => $"{pct} building speed",
            BirthRate => $"{pct} births",
            Accidents => $"{pct} accidental deaths",
            Research => $"{pct} research",
            Diffusion => $"{pct} learning from other races",
            Sanitation => $"{pct} healthy town size",
            Contagion => $"{pct} epidemics starting and spreading",
            WalkOut => $"{pct} effort walking out to work",
            WalkHome => $"{pct} effort carrying loads home",
            Wealth => $"{pct} wealth",
            Storage => $"{(value >= 0 ? "+" : "")}{value:0.##} years of food storage",
            _ => $"{key} {value}",
        };
    }

    public static string DescribeActivity(TechActivity activity) => activity switch
    {
        TechActivity.Food => "gathering food",
        TechActivity.Hunt => "hunting",
        TechActivity.Wood => "cutting wood",
        TechActivity.Ore => "mining",
        TechActivity.RareOre => "mining rare ore",
        TechActivity.Luxury => "gathering rare stones",
        TechActivity.Build => "building",
        TechActivity.Explore => "exploring",
        TechActivity.Community => "living together",
        TechActivity.Faith => "faith and hardship",
        TechActivity.Contact => "contact with other races",
        TechActivity.Fish => "fishing",
        _ => activity.ToString(),
    };
}

// The whole technology tree, loaded once from the technologies.json embedded in this assembly.
public class TechnologyTree
{
    // Base progress cost of a technology in each era (Primal, Tribal, Ancient, Classical, Feudal).
    public static readonly float[] EraCost = { 2500f, 30000f, 200000f, 700000f, 1600000f };

    public List<string> Eras { get; private set; } = new List<string>();
    public List<string> Categories { get; private set; } = new List<string>();
    public List<TechnologyDefinition> Technologies { get; private set; } = new List<TechnologyDefinition>();

    private Dictionary<string, TechnologyDefinition> byId = new Dictionary<string, TechnologyDefinition>();

    public TechnologyDefinition Get(string id) => byId.TryGetValue(id, out var tech) ? tech : null;

    private static TechnologyTree standard;
    public static TechnologyTree Standard => standard ??= LoadEmbedded();

    private class FileModel
    {
        [JsonProperty("eras")] public List<string> Eras = new List<string>();
        [JsonProperty("categories")] public List<string> Categories = new List<string>();
        [JsonProperty("technologies")] public List<TechnologyDefinition> Technologies = new List<TechnologyDefinition>();
    }

    public static TechnologyTree LoadEmbedded()
    {
        var assembly = typeof(TechnologyTree).Assembly;
        string resource = assembly.GetManifestResourceNames().First(n => n.EndsWith("technologies.json"));
        using Stream stream = assembly.GetManifestResourceStream(resource);
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd());
    }

    // Parses and checks a tree. Throws on unknown ids, activities or effects, and on cycles.
    public static TechnologyTree Parse(string json)
    {
        FileModel model = JsonConvert.DeserializeObject<FileModel>(json);
        var tree = new TechnologyTree
        {
            Eras = model.Eras,
            Categories = model.Categories,
            Technologies = model.Technologies,
        };

        foreach (TechnologyDefinition tech in tree.Technologies)
        {
            if (!tree.byId.TryAdd(tech.Id, tech)) throw new InvalidDataException($"Duplicate technology id '{tech.Id}'");
        }

        foreach (TechnologyDefinition tech in tree.Technologies)
        {
            if (tech.Era < 0 || tech.Era >= EraCost.Length) throw new InvalidDataException($"{tech.Id}: era {tech.Era} out of range");
            if (!tree.Categories.Contains(tech.Category)) throw new InvalidDataException($"{tech.Id}: unknown category '{tech.Category}'");
            foreach (string id in tech.Requires.Concat(tech.RequiresAny))
            {
                if (!tree.byId.ContainsKey(id)) throw new InvalidDataException($"{tech.Id}: unknown prerequisite '{id}'");
            }
            foreach (string key in tech.Effects.Keys)
            {
                if (!TechEffect.All.Contains(key)) throw new InvalidDataException($"{tech.Id}: unknown effect '{key}'");
            }
            if (tech.LearnedByNames.Count == 0) throw new InvalidDataException($"{tech.Id}: no learnedBy activities");
            tech.LearnedBy = tech.LearnedByNames.ToDictionary(
                kv => Enum.TryParse(kv.Key, true, out TechActivity a) ? a : throw new InvalidDataException($"{tech.Id}: unknown activity '{kv.Key}'"),
                kv => kv.Value);
            tech.Cost = EraCost[tech.Era] * tech.CostFactor;
        }

        tree.CheckForCycles();
        return tree;
    }

    private void CheckForCycles()
    {
        var state = new Dictionary<string, int>(); // 1 = visiting, 2 = done
        void Visit(TechnologyDefinition tech)
        {
            if (state.TryGetValue(tech.Id, out int s))
            {
                if (s == 1) throw new InvalidDataException($"Prerequisite cycle through '{tech.Id}'");
                return;
            }
            state[tech.Id] = 1;
            foreach (string id in tech.Requires.Concat(tech.RequiresAny)) Visit(byId[id]);
            state[tech.Id] = 2;
        }
        foreach (TechnologyDefinition tech in Technologies) Visit(tech);
    }
}
