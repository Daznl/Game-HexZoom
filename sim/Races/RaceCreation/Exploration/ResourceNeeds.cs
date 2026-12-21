using System;
using System.Collections.Generic;
using System.Linq;
using static MapData;

// How short a race is of wood, ore and rare stones, worked out monthly (see
// docs/EXPLORATION_AND_SETTLEMENTS.md, "Settling for what is short"). Each settlement keeps its
// own store, so each is measured on its own. What it wants and doesn't have: its trades' shortfall
// at their last plan (TradeManager.ShortfallIn) plus what its stalled building sites still owe
// beyond its store, spread over a few months. Against what comes in each month:
//   shortage = wanted-and-not-had / (wanted-and-not-had + income + 1),
// averaged over the settlements by their people and smoothed over months.
// A material the race uses but has no source of at all counts as fully short at once.
// A shortage only sends settlers when the race's own seams or forests are all worked: if they
// stand idle, the race is short of hands, not land.
public class ResourceNeeds
{
    public static readonly ExploreReason[] Materials = { ExploreReason.Ore, ExploreReason.Wood, ExploreReason.Luxury };

    // Months over which stalled building sites hope to be paid.
    public const float BuildMonths = 6f;
    // Weight of this month's figure in the smoothed shortage.
    public const float Smoothing = 0.25f;
    // Shortage at which the race founds a settlement by a known source (and scouts for one).
    public const float FoundAt = 0.4f;
    // A source counts as fully worked when fewer than this share of its jobs stand empty.
    public const float VacantShare = 0.2f;

    private readonly RaceManager race;
    private readonly Dictionary<ExploreReason, float> shortage = Materials.ToDictionary(m => m, m => 0f);
    private readonly Dictionary<ExploreReason, bool> missing = Materials.ToDictionary(m => m, m => false);
    private readonly Dictionary<ExploreReason, bool> worked = Materials.ToDictionary(m => m, m => false);

    public ResourceNeeds(RaceManager race) => this.race = race;

    // 0 (enough) to 1 (none to be had).
    public float Shortage(ExploreReason material) => shortage.GetValueOrDefault(material);
    // The race uses the material but has no source of it at all.
    public bool Missing(ExploreReason material) => missing.GetValueOrDefault(material);
    // Short enough to settle for, and its own sources are all worked (or it has none).
    public bool Wants(ExploreReason material) =>
        Missing(material) || (Shortage(material) >= FoundAt && worked.GetValueOrDefault(material));

    public static string TradeMaterialOf(ExploreReason material) => material switch
    {
        ExploreReason.Ore => TradeMaterial.Ore,
        ExploreReason.Wood => TradeMaterial.Wood,
        _ => TradeMaterial.Luxury,
    };

    public static bool IsSource(ExploreReason material, GameResource resource) => material switch
    {
        ExploreReason.Ore => resource is GameResource.MainOre or GameResource.BonusOre,
        ExploreReason.Wood => resource is GameResource.MainWood or GameResource.BonusWood,
        ExploreReason.Luxury => resource is GameResource.LuxuryResource or GameResource.Precious,
        _ => false,
    };

    // A map tile with the material on it (as a site's resource: main ore, any wood, rare stones).
    public static bool Has(ExploreReason material, Block block) => material switch
    {
        ExploreReason.Ore => block.hasMainOre,
        ExploreReason.Wood => block.hasWood || block.hasBonusWood,
        ExploreReason.Luxury => block.hasLuxuryResource || block.hasPrecious,
        _ => false,
    };

    public void Month()
    {
        ExplorationManager exploration = race.explorationManager;
        var towns = race.buildingManager.AllTowns;
        var census = Settlements.Census(race);
        // Each settlement by its people (plus one, so a race not yet counted still measures).
        int people = census.Values.Sum() + towns.Count;
        foreach (ExploreReason material in Materials)
        {
            string id = TradeMaterialOf(material);
            float now = 0f;
            foreach (Town town in towns)
            {
                float wanted = race.trades?.ShortfallIn(town, id) ?? 0f;
                if (material != ExploreReason.Luxury)
                {
                    string building = material == ExploreReason.Ore ? BuildingMaterial.Ore : BuildingMaterial.Wood;
                    float owed = town.constructionsInProgress.Where(s => s.waitingForMaterials)
                                     .Sum(s => s.CostOf(building) - s.paid.GetValueOrDefault(building));
                    wanted += Math.Max(0f, owed - BuildingMaterial.Stock(town.Store, building)) / BuildMonths;
                }
                float income = race.trades?.Income(town, id) ?? 0f;
                now += (census.GetValueOrDefault(town) + 1) * wanted / (wanted + income + 1f);
            }
            now /= people;

            int jobs = 0, vacant = 0;
            foreach (Job job in race.jobManager.Jobs)
            {
                if (!IsSource(material, job.ResourceType) || !JobManager.Unlocked(job, race)) continue;
                // A job its settlement closed (it needed no more) is a source it could open again,
                // unless its forest is resting (cut down to its floor; see Forests).
                if (job.Closed && job.Stock != null && job.Stock.Wood - Land.HardFloor * job.Stock.WoodFull < 1f) continue;
                jobs++;
                if (job.AssignedCharacter == null) vacant++;
            }
            worked[material] = jobs == 0 || vacant < VacantShare * jobs;
            missing[material] = material switch
            {
                ExploreReason.Ore => exploration.NeedsOre(),
                ExploreReason.Wood => exploration.NeedsWood(),
                _ => jobs == 0 && UsesLuxury(),
            };
            shortage[material] = missing[material] ? 1f : shortage[material] + Smoothing * (now - shortage[material]);
        }
    }

    // Whether any trade the race knows works rare stones.
    private bool UsesLuxury() =>
        race.trades != null && race.technology != null
        && race.trades.Catalogue.Trades.Any(t => t.Inputs.ContainsKey(TradeMaterial.Luxury) && t.Unlocked(race.technology));
}
