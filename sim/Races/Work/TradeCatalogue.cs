using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

// A made thing people use and wear out (tools, clothes, pots), from trades.json. While enough are
// in use it gives its effects; as they wear out, crafters are needed to replace them.
public class GoodDefinition
{
    [JsonProperty("id")] public string Id;
    [JsonProperty("name")] public string Name;
    [JsonProperty("description")] public string Description = "";
    // Who uses it: "people", "workers", "households" or "guards" (see TradeManager.Users).
    [JsonProperty("usedBy")] public string UsedBy;
    // How many each user needs.
    [JsonProperty("perUser")] public float PerUser = 1f;
    // How long one lasts in use.
    [JsonProperty("lifeMonths")] public float LifeMonths = 12f;
    // Effect key (see TechEffect) -> amount when every user has what they need (scaled by the share who do).
    [JsonProperty("effects")] public Dictionary<string, float> Effects = new Dictionary<string, float>();
    // A better good that does the same job: users who have one don't need this.
    [JsonProperty("replacedBy")] public string ReplacedBy;
    // False for goods too bulky or perishable to sell to other races.
    [JsonProperty("traded")] public bool Traded = true;
    // Base price in wealth, and how much carrying costs for that price (see docs/WEALTH.md).
    [JsonProperty("price")] public float Price;
    [JsonProperty("bulk")] public float Bulk;
    // 3 for comforts (furniture, jewellery...), kept out of the market for now.
    [JsonProperty("tier")] public int Tier = 2;
}

// A material's base price and bulk (see docs/WEALTH.md).
public class MaterialDefinition
{
    [JsonProperty("id")] public string Id;
    [JsonProperty("price")] public float Price;
    [JsonProperty("bulk")] public float Bulk;
}

// The title a trade goes by once a technology is known (the last known title wins).
public class TradeTitle
{
    [JsonProperty("tech")] public string Tech;
    [JsonProperty("name")] public string Name;
}

// A kind of work beyond gathering, from trades.json.
//   craft:   turns materials into a good; as many workers as the materials and the demand allow.
//   service: serves the people (healers, guards); one worker per `ratio` of the basis, and its
//            effects scale with how many of those posts are filled.
public class TradeDefinition
{
    [JsonProperty("id")] public string Id;
    [JsonProperty("kind")] public string Kind;
    [JsonProperty("description")] public string Description = "";
    [JsonProperty("titles")] public List<TradeTitle> Titles = new List<TradeTitle>();
    // All of these must be known, and one of requiresAny if any are listed.
    [JsonProperty("requires")] public List<string> Requires = new List<string>();
    [JsonProperty("requiresAny")] public List<string> RequiresAny = new List<string>();
    // Material -> amount one worker uses a day.
    [JsonProperty("inputs")] public Dictionary<string, float> Inputs = new Dictionary<string, float>();

    // craft
    [JsonProperty("makes")] public string Makes;
    [JsonProperty("perDay")] public float PerDay;

    // service: one worker per `ratio` of `basis` ("people" or "towns").
    [JsonProperty("basis")] public string Basis = "people";
    [JsonProperty("ratio")] public float Ratio;
    [JsonProperty("effects")] public Dictionary<string, float> Effects = new Dictionary<string, float>();

    // What the work teaches (a TechActivity name), points per worker-day.
    [JsonProperty("activity")] public string ActivityName;
    [JsonProperty("activityPoints")] public float ActivityPoints = 1f;
    // Exploring done by the work (merchants and carters travel), points per worker-day.
    [JsonProperty("explore")] public float ExplorePoints;
    // Job priority against gathering jobs (a gatherer's is its daily yield, about 1-7).
    [JsonProperty("priority")] public int Priority = 10;

    [JsonIgnore] public TechActivity? Activity { get; internal set; }
    [JsonIgnore] public bool IsCraft => Kind == "craft";
    [JsonIgnore] public bool IsService => Kind == "service";

    public bool Unlocked(TechnologyManager tech) =>
        tech != null && Requires.All(tech.Knows) && (RequiresAny.Count == 0 || RequiresAny.Any(tech.Knows));

    public string Title(TechnologyManager tech)
    {
        string title = Titles.Count > 0 ? Titles[0].Name : Id;
        foreach (TradeTitle t in Titles)
        {
            if (t.Tech == null || (tech != null && tech.Knows(t.Tech))) title = t.Name;
        }
        return title;
    }
}

// Materials a trade can use, mapped onto the race's stores. Hides and wool come from hunters and
// herders and are kept by the TradeManager.
public static class TradeMaterial
{
    public const string Food = "food";
    public const string Wood = "wood";
    public const string Ore = "ore";
    public const string Luxury = "luxury";
    public const string Hides = "hides";
    public const string Wool = "wool";
    public const string Precious = "precious";

    public static readonly string[] All = { Food, Wood, Ore, Luxury, Hides, Wool, Precious };
}

// Every good and trade, loaded once from the trades.json embedded in this assembly.
public class TradeCatalogue
{
    public static readonly string[] Users = { "people", "workers", "households", "guards" };
    public static readonly string[] Bases = { "people", "towns" };

    public List<GoodDefinition> Goods { get; private set; } = new List<GoodDefinition>();
    public List<TradeDefinition> Trades { get; private set; } = new List<TradeDefinition>();
    public List<MaterialDefinition> Materials { get; private set; } = new List<MaterialDefinition>();

    private readonly Dictionary<string, GoodDefinition> goodsById = new Dictionary<string, GoodDefinition>();
    private readonly Dictionary<string, TradeDefinition> tradesById = new Dictionary<string, TradeDefinition>();

    public GoodDefinition Good(string id) => id != null && goodsById.TryGetValue(id, out var g) ? g : null;
    public TradeDefinition Trade(string id) => id != null && tradesById.TryGetValue(id, out var t) ? t : null;
    public MaterialDefinition Material(string id) => Materials.FirstOrDefault(m => m.Id == id);
    // The trades that make a good, in the order listed (the first is preferred).
    public IEnumerable<TradeDefinition> MakersOf(GoodDefinition good) => Trades.Where(t => t.IsCraft && t.Makes == good.Id);

    private static TradeCatalogue standard;
    public static TradeCatalogue Standard => standard ??= LoadEmbedded();

    private class FileModel
    {
        [JsonProperty("goods")] public List<GoodDefinition> Goods = new List<GoodDefinition>();
        [JsonProperty("trades")] public List<TradeDefinition> Trades = new List<TradeDefinition>();
        [JsonProperty("materials")] public List<MaterialDefinition> Materials = new List<MaterialDefinition>();
    }

    public static TradeCatalogue LoadEmbedded()
    {
        var assembly = typeof(TradeCatalogue).Assembly;
        string resource = assembly.GetManifestResourceNames().First(n => n.EndsWith("trades.json"));
        using Stream stream = assembly.GetManifestResourceStream(resource);
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd(), TechnologyTree.Standard);
    }

    // Parses and checks the catalogue. Throws on duplicate ids, unknown technologies, materials,
    // effects, users or activities, and on crafts without a good or services without a ratio.
    public static TradeCatalogue Parse(string json, TechnologyTree tree)
    {
        FileModel model = JsonConvert.DeserializeObject<FileModel>(json);
        var catalogue = new TradeCatalogue { Goods = model.Goods, Trades = model.Trades, Materials = model.Materials };

        void CheckTech(string owner, string id)
        {
            if (tree.Get(id) == null) throw new InvalidDataException($"{owner}: unknown technology '{id}'");
        }
        void CheckEffects(string owner, Dictionary<string, float> effects)
        {
            foreach (string key in effects.Keys)
            {
                if (!TechEffect.All.Contains(key)) throw new InvalidDataException($"{owner}: unknown effect '{key}'");
            }
        }

        foreach (GoodDefinition g in catalogue.Goods)
        {
            if (!catalogue.goodsById.TryAdd(g.Id, g)) throw new InvalidDataException($"Duplicate good id '{g.Id}'");
            if (!Users.Contains(g.UsedBy)) throw new InvalidDataException($"{g.Id}: unknown users '{g.UsedBy}'");
            if (g.PerUser <= 0 || g.LifeMonths <= 0) throw new InvalidDataException($"{g.Id}: perUser and lifeMonths must be positive");
            if (g.Price < 0 || g.Bulk < 0) throw new InvalidDataException($"{g.Id}: price and bulk can't be negative");
            CheckEffects(g.Id, g.Effects);
        }
        foreach (GoodDefinition g in catalogue.Goods)
        {
            if (g.ReplacedBy != null && catalogue.Good(g.ReplacedBy) == null) throw new InvalidDataException($"{g.Id}: unknown replacement '{g.ReplacedBy}'");
        }

        foreach (MaterialDefinition m in catalogue.Materials)
        {
            if (!TradeMaterial.All.Contains(m.Id)) throw new InvalidDataException($"unknown material '{m.Id}'");
            if (catalogue.Materials.Count(o => o.Id == m.Id) > 1) throw new InvalidDataException($"Duplicate material '{m.Id}'");
            if (m.Price < 0 || m.Bulk < 0) throw new InvalidDataException($"{m.Id}: price and bulk can't be negative");
        }

        foreach (TradeDefinition t in catalogue.Trades)
        {
            if (!catalogue.tradesById.TryAdd(t.Id, t)) throw new InvalidDataException($"Duplicate trade id '{t.Id}'");
            foreach (string id in t.Requires.Concat(t.RequiresAny)) CheckTech(t.Id, id);
            foreach (TradeTitle title in t.Titles)
            {
                if (title.Tech != null) CheckTech(t.Id, title.Tech);
            }
            if (t.Titles.Count == 0) throw new InvalidDataException($"{t.Id}: needs a title");
            foreach (var (material, amount) in t.Inputs)
            {
                if (!TradeMaterial.All.Contains(material)) throw new InvalidDataException($"{t.Id}: unknown material '{material}'");
                if (amount <= 0) throw new InvalidDataException($"{t.Id}: input amounts must be positive");
            }
            CheckEffects(t.Id, t.Effects);
            if (t.ActivityName != null)
            {
                t.Activity = Enum.TryParse(t.ActivityName, true, out TechActivity a) ? a : throw new InvalidDataException($"{t.Id}: unknown activity '{t.ActivityName}'");
            }

            if (t.IsCraft)
            {
                if (catalogue.Good(t.Makes) == null) throw new InvalidDataException($"{t.Id}: unknown good '{t.Makes}'");
                if (t.PerDay <= 0) throw new InvalidDataException($"{t.Id}: perDay must be positive");
            }
            else if (t.IsService)
            {
                if (t.Ratio <= 0) throw new InvalidDataException($"{t.Id}: ratio must be positive");
                if (!Bases.Contains(t.Basis)) throw new InvalidDataException($"{t.Id}: unknown basis '{t.Basis}'");
            }
            else
            {
                throw new InvalidDataException($"{t.Id}: kind must be craft or service");
            }
        }
        return catalogue;
    }
}
