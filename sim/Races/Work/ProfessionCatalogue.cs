using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

public class ProfessionLevel
{
    [JsonProperty("id")] public string Id;
    [JsonProperty("name")] public string Name;
    // Reached at this share of the kind's masterYears.
    [JsonProperty("atShare")] public float AtShare;
    // What a worker at this level gathers, makes, serves or builds against a Journeyman.
    [JsonProperty("multiplier")] public float Multiplier = 1f;
    // How much their working day teaches towards technologies, against a Journeyman.
    [JsonProperty("practice")] public float Practice = 1f;
}

public class ProfessionKind
{
    [JsonProperty("id")] public string Id;
    // Gathering kinds only; a trade is titled by its trade title.
    [JsonProperty("title")] public string TitleName;
    [JsonProperty("masterYears")] public float MasterYears;
    // Other kinds that lend a share of their experience to this one.
    [JsonProperty("related")] public Dictionary<string, float> Related = new Dictionary<string, float>();

    [JsonIgnore] public TradeDefinition Trade { get; internal set; }
}

// Kinds of work, skill levels and how experience fades, loaded once from the professions.json
// embedded in this assembly and checked against trades.json. See docs/PROFESSIONS_PLAN.md.
public class ProfessionCatalogue
{
    [JsonProperty("defaultMasterYears")] public float DefaultMasterYears = 12f;
    [JsonProperty("fadeAfterYears")] public float FadeAfterYears = 2f;
    [JsonProperty("fadePerYear")] public float FadePerYear = 0.05f;
    [JsonProperty("keepLevel")] public string KeepLevelId = "journeyman";
    // The average multiplier (and practice) of a typical seasoned workforce, which the old balance
    // stands for: a worker's level is divided by it, so skill is balance-neutral for such a race.
    [JsonProperty("balanceMultiplier")] public float BalanceMultiplier = 1f;
    [JsonProperty("balancePractice")] public float BalancePractice = 1f;
    [JsonProperty("levels")] public List<ProfessionLevel> Levels = new List<ProfessionLevel>();
    [JsonProperty("kinds")] public List<ProfessionKind> Kinds = new List<ProfessionKind>();

    // The level index nobody who climbed above it drops below when their skill fades.
    [JsonIgnore] public int KeepLevel { get; private set; }
    [JsonIgnore] public int MasterLevel => Levels.Count - 1;

    private readonly Dictionary<string, ProfessionKind> kindsById = new Dictionary<string, ProfessionKind>();

    // Every kind of work, including trades not listed in the file (they get the defaults).
    public ProfessionKind Kind(string id)
    {
        if (id == null) return null;
        if (!kindsById.TryGetValue(id, out var kind))
        {
            kind = new ProfessionKind { Id = id, MasterYears = DefaultMasterYears, TitleName = id };
            kindsById[id] = kind;
        }
        return kind;
    }

    // Years of experience to reach the level in the kind of work.
    public float YearsFor(ProfessionKind kind, int level) => Levels[level].AtShare * kind.MasterYears;

    public int LevelFor(ProfessionKind kind, float years)
    {
        for (int i = Levels.Count - 1; i > 0; i--)
        {
            // A little slack: twelve monthly steps of 1/12 fall just short of a whole year in floats.
            if (years + 0.001f >= YearsFor(kind, i)) return i;
        }
        return 0;
    }

    // "Farmer", "Blacksmith" (the trade's title as the race's technology names it today).
    public string Title(ProfessionKind kind, TechnologyManager tech) => kind.Trade?.Title(tech) ?? kind.TitleName;

    private static ProfessionCatalogue standard;
    public static ProfessionCatalogue Standard => standard ??= LoadEmbedded();

    public static ProfessionCatalogue LoadEmbedded()
    {
        var assembly = typeof(ProfessionCatalogue).Assembly;
        string resource = assembly.GetManifestResourceNames().First(n => n.EndsWith("professions.json"));
        using Stream stream = assembly.GetManifestResourceStream(resource);
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd(), TradeCatalogue.Standard);
    }

    // The gathering kinds every job maps to (WorkKind); everything else must be a trade.
    public static readonly string[] GatheringKinds =
        { "farming", "herding", "fishing", "hunting", "woodcutting", "mining", "rare stones", "building", "scouting" };

    // Parses and checks the catalogue. Throws on unknown or duplicate kinds, gathering kinds
    // without a title, unordered levels and bad shares.
    public static ProfessionCatalogue Parse(string json, TradeCatalogue trades)
    {
        var catalogue = JsonConvert.DeserializeObject<ProfessionCatalogue>(json);
        if (catalogue.Levels.Count < 2) throw new InvalidDataException("professions: needs at least two levels");
        if (catalogue.Levels[0].AtShare != 0) throw new InvalidDataException("professions: the first level starts at 0");
        for (int i = 1; i < catalogue.Levels.Count; i++)
        {
            if (catalogue.Levels[i].AtShare <= catalogue.Levels[i - 1].AtShare) throw new InvalidDataException($"professions: level '{catalogue.Levels[i].Id}' must come after the one before");
        }
        catalogue.KeepLevel = catalogue.Levels.FindIndex(l => l.Id == catalogue.KeepLevelId);
        if (catalogue.KeepLevel < 0) throw new InvalidDataException($"professions: unknown keepLevel '{catalogue.KeepLevelId}'");
        if (catalogue.DefaultMasterYears <= 0) throw new InvalidDataException("professions: defaultMasterYears must be positive");
        if (catalogue.BalanceMultiplier <= 0 || catalogue.BalancePractice <= 0) throw new InvalidDataException("professions: balance values must be positive");

        bool Known(string id) => GatheringKinds.Contains(id) || trades.Trade(id) != null;

        foreach (ProfessionKind kind in catalogue.Kinds)
        {
            if (!Known(kind.Id)) throw new InvalidDataException($"professions: unknown kind '{kind.Id}'");
            if (!catalogue.kindsById.TryAdd(kind.Id, kind)) throw new InvalidDataException($"professions: duplicate kind '{kind.Id}'");
            if (kind.MasterYears <= 0) kind.MasterYears = catalogue.DefaultMasterYears;
            kind.Trade = trades.Trade(kind.Id);
            if (kind.Trade == null && string.IsNullOrEmpty(kind.TitleName)) throw new InvalidDataException($"professions: '{kind.Id}' needs a title");
            foreach (var (other, share) in kind.Related)
            {
                if (!Known(other) || other == kind.Id) throw new InvalidDataException($"professions: '{kind.Id}' unknown related kind '{other}'");
                if (share <= 0 || share >= 1) throw new InvalidDataException($"professions: '{kind.Id}' related shares are between 0 and 1");
            }
        }
        foreach (string id in GatheringKinds)
        {
            if (!catalogue.kindsById.ContainsKey(id)) throw new InvalidDataException($"professions: missing gathering kind '{id}'");
        }
        foreach (TradeDefinition trade in trades.Trades)
        {
            catalogue.Kind(trade.Id).Trade = trade;
        }
        return catalogue;
    }
}
