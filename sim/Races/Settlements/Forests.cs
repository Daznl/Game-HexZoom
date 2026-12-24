using System;
using System.Collections.Generic;
using System.Linq;

// Each settlement manages its forests by what it needs (docs/RESOURCES_PLAN.md, phase 2), monthly:
//
// - How much wood it wants on hand: what its building sites still owe, a year of its trades' use,
//   and a reserve for its people. Below that it opens woodcutting jobs to make it up within half a
//   year (the best-yielding forests first); with enough it closes them, so nobody cuts wood the
//   settlement doesn't need.
// - Its forests are **kept** (cut only down to half, where they regrow fastest) or, while it is
//   short, **worked hard** (down to a quarter); they regrow when left.
// - When its farmland is full and it has forest within reach that its wood doesn't depend on, it
//   **clears** the best tile for crops: more woodcutters there, cut to nothing, then the tile is
//   cleared land and gets fields. One tile at a time per settlement. While any settlement of the
//   race is clearing or could clear, the race doesn't found a settlement for farmland.
public class Forests
{
    // Wood a settlement keeps on hand beyond its sites and trades: a little for everyone.
    public const int ReservePerPerson = 2, MinReserve = 100;
    // Months in which a settlement short of wood means to make it up.
    public const int MakeUpMonths = 6;
    // Times its wants in wood a clearing settlement keeps; the rest of what is felled is burnt.
    public const float WoodKept = 2f;
    // A forest being cleared counts as cleared once this share of its wood is left.
    public const float BareShare = 0.05f;
    // A forest is cleared only with at least this share of its wood standing (below what cutting ever leaves a kept one).
    public const float RegrownShare = 0.2f;
    // Firewood each person burns a year where winters are mild, about a tonne (a timber house for a family takes some 5): cooking, warmth,
    // kilns. Less in hot lands, up to twice as much in cold ones (decision 283).
    public const float WoodPerPersonYear = 12f;
    public const float LeastWarmth = 0.6f, MostWarmth = 2f;
    // Where the average year is this warm (tenths of a degree) a person burns WoodPerPersonYear; each 20 degrees colder adds as much again.
    public const int MildYear = 100, YearRange = 200;
    // What burns besides forest wood, in the same units a year: brush, reeds and hedges on a tile of open land, straw and stalks off
    // a plot of field, dung of a grazing animal.
    public const float BrushPerTile = 25f, StrawPerSlot = 5f, DungPerAnimal = 3f;

    // Firewood a person of the settlement burns a year.
    public static float FuelPerPerson(RaceManager race, Town town)
    {
        MapData.Block block = null;
        race.gameManager?.globalMap?.TryGetValue(new MapData.GenericCoordinate(town.Location.x, town.Location.y), out block);
        if (block == null || block.rain < 0) return WoodPerPersonYear;    // a map without a climate
        return WoodPerPersonYear * Math.Clamp(1f + (MildYear - block.temperature) / (float)YearRange, LeastWarmth, MostWarmth);
    }

    // Wood its people need from forests in a year, once brush, straw and dung are burnt.
    public static float FirewoodNeed(RaceManager race, Town town, int people) =>
        Math.Max(0f, FuelPerPerson(race, town) * people - (float)race.jobManager.OtherFuel(race, town));

    private readonly RaceManager race;

    // Whether a settlement of the race is clearing forest for fields, or could (its farmland is
    // full and it has forest to spare): the race then clears before it founds for farmland.
    public bool Clearing { get; private set; }
    public int TilesCleared { get; private set; }

    public Forests(RaceManager race) { this.race = race; }

    public void Month()
    {
        if (race.gameManager?.Land == null) return;
        int year = race.timeCounter.currentYear;
        var census = Settlements.Census(race);
        Town capital = race.Capital;
        var woodJobs = race.jobManager.Jobs.Where(j => j.Stock != null && j.ResourceType is GameResource.MainWood or GameResource.BonusWood)
                                           .GroupBy(j => j.Town ?? capital).ToDictionary(g => g.Key, g => g.ToList());
        bool changed = false;
        Clearing = false;
        foreach (Town town in race.buildingManager.AllTowns)
        {
            if (!woodJobs.TryGetValue(town, out var jobs)) continue;
            int people = census.GetValueOrDefault(town);
            var forests = jobs.Select(j => j.Stock).Distinct().Where(s => s.WoodFull > 0f && s.Forest != Forestry.Cleared).ToList();

            // Forests cut bare become fields.
            foreach (TileStock s in forests.Where(s => s.Forest == Forestry.Clearing && s.Wood <= BareShare * s.WoodFull).ToList())
            {
                s.Forest = Forestry.Cleared;
                s.ClearedYear = year;
                race.jobManager.ClearForest(race, s.X, s.Y);
                forests.Remove(s);
                TilesCleared++;
                changed = true;
                race.explorationManager?.Log($"{town.Name} cleared the forest at {s.X},{s.Y} for fields");
            }
            jobs = jobs.Where(j => j.Stock.Forest != Forestry.Cleared).ToList();

            // What it wants on hand, and whether it is short.
            float owed = town.constructionsInProgress.Sum(c => Math.Max(0, c.CostOf(BuildingMaterial.Wood) - c.paid.GetValueOrDefault(BuildingMaterial.Wood)));
            float use = race.trades?.MaterialWanted(town, TradeMaterial.Wood) ?? 0f;
            float target = owed + 12f * use + Math.Max(MinReserve, ReservePerPerson * people);
            float have = BuildingMaterial.Stock(town.Store, BuildingMaterial.Wood);
            bool shortOfWood = have < target;

            // Felling for fields brings far more wood than a settlement can use: what is beyond twice its wants is burnt where it
            // fell, to clear the ground, as long as it is clearing.
            bool felling = forests.Any(s => s.Forest == Forestry.Clearing) || town.constructionsInProgress.Any(c => c.Clears);
            if (felling && have > WoodKept * target) Burn(town, have - WoodKept * target);
            foreach (TileStock s in forests.Where(s => s.Forest is Forestry.Kept or Forestry.WorkedHard))
                s.Forest = shortOfWood ? Forestry.WorkedHard : Forestry.Kept;

            // Clearing for fields.
            if (!forests.Any(s => s.Forest == Forestry.Clearing) && LandFull(town))
            {
                TileStock clear = Spare(town, forests, people, use);
                if (clear != null)
                {
                    clear.Forest = Forestry.Clearing;
                    clear.ClearingYear = year;
                    race.jobManager.BeginClearing(race, clear.X, clear.Y);
                    // The new clearing jobs join the settlement's woodcutting.
                    var known = new HashSet<Job>(jobs);
                    jobs.AddRange(race.jobManager.Jobs.Where(j => j.Stock == clear && j.ResourceType is GameResource.MainWood or GameResource.BonusWood && !known.Contains(j)));
                }
            }
            if (forests.Any(s => s.Forest == Forestry.Clearing)) Clearing = true;

            // Woodcutters: those clearing always work; the rest as many as the shortfall needs.
            // Only the jobs that can be worked now: by hand, or at a logging camp that stands.
            bool Built(Job j) => j.Site == null || j.SiteSlot < j.Site.Capacity;
            var cutting = jobs.Where(j => Built(j) && j.Stock.Forest != Forestry.Clearing && j.Stock.Wood - Land.WoodFloor(j.Stock) >= 1f)
                              .OrderByDescending(j => j.ResourcesGathered).ThenBy(j => j.TileX).ThenBy(j => j.TileY).ToList();
            float perCutter = Math.Max(1f, cutting.Count > 0 ? (float)cutting.Average(j => j.ResourcesGathered) : 1f);
            int wanted = shortOfWood ? Math.Max(1, (int)Math.Ceiling((target - have) / (perCutter * MakeUpMonths * race.timeCounter.daysInMonth))) : 0;
            var working = new HashSet<Job>(cutting.Take(wanted));
            foreach (Job job in jobs)
            {
                // Places not yet built stay open, so that a camp can be wanted for them.
                bool open = job.Stock.Forest == Forestry.Clearing || working.Contains(job) || !Built(job);
                race.jobManager.SetClosed(race, job, !open);
            }
        }
        if (changed) race.gameManager.UpdateLand();
    }

    private void Burn(Town town, float wood)
    {
        int left = (int)wood;
        int main = Math.Clamp(left, 0, Math.Max(0, (int)town.Store.Wood));
        town.Store.Wood -= main;
        int bonus = Math.Clamp(left - main, 0, Math.Max(0, (int)town.Store.BonusWood));
        town.Store.BonusWood -= bonus;
        Ledger.Out(race, TradeMaterial.Wood, "burnt clearing land", main + bonus);
    }

    // "farmland full; 6 forests (4 kept, 1 worked hard, 1 being cleared); could clear 41,52"
    public string Explain(Town town)
    {
        Town capital = race.Capital;
        var jobs = race.jobManager.Jobs.Where(j => j.Stock != null && (j.Town ?? capital) == town && j.ResourceType is GameResource.MainWood or GameResource.BonusWood).ToList();
        var forests = jobs.Select(j => j.Stock).Distinct().Where(s => s.WoodFull > 0f && s.Forest != Forestry.Cleared).ToList();
        int people = Settlements.Census(race).GetValueOrDefault(town);
        TileStock spare = Spare(town, forests, people, race.trades?.MaterialWanted(town, TradeMaterial.Wood) ?? 0f);
        return $"{(LandFull(town) ? "farmland full" : "farmland to spare")}; {forests.Count} forests ({forests.Count(s => s.Forest == Forestry.Kept)} kept, "
               + $"{forests.Count(s => s.Forest == Forestry.WorkedHard)} worked hard, {forests.Count(s => s.Forest == Forestry.Clearing)} being cleared); "
               + (spare != null ? $"could clear {spare.X},{spare.Y}" : "none to spare");
    }

    // The settlement's farmland is full: nearly all its open fields are worked, or the best one
    // left is poor (as ExplorationManager.FoodLandTaken, for one settlement).
    private bool LandFull(Town town)
    {
        int open = 0, taken = 0;
        float bestFree = 0f;
        foreach (Job j in race.jobManager.Jobs)
        {
            if (j.Town != town || j.ResourceType != GameResource.MainFood || j.SiteTag == "orchard" || !JobManager.IsOpen(j, race)) continue;
            open++;
            if (j.AssignedCharacter != null) taken++;
            else bestFree = Math.Max(bestFree, j.Amount);
        }
        float poor = ExplorationManager.PoorFieldShare * (race.explorationManager?.NewFieldYield() ?? 0f);
        return open == 0 || bestFree < poor || taken >= ExplorationManager.LandFullShare * open;
    }

    // What a standing forest regrows in a year when kept, and nothing for one going or gone: a plot is cleared out of woodland
    // only if the settlement's other forests regrow what it uses in a year (the rule Spare keeps; see JobManager.LandCandidates).
    public static double Regrowth(TileStock stock) =>
        stock.Forest is Forestry.Kept or Forestry.WorkedHard && stock.Field.Raising == 0 ? Land.WoodGrowth / 4f * stock.WoodFull : 0;

    public float YearlyUse(Town town) =>
        Math.Max(12f * (race.trades?.MaterialWanted(town, TradeMaterial.Wood) ?? 0f), FirewoodNeed(race, town, Settlements.People(town, race)));

    // The forest tile best cleared for crops (the most fertile, then the nearest), as long as the
    // forests left regrow at least the wood its people use in a year; null if it can spare none.
    private TileStock Spare(Town town, List<TileStock> forests, int people, float monthlyUse)
    {
        float yearly = Math.Max(12f * monthlyUse, FirewoodNeed(race, town, people));
        var map = race.gameManager.globalMap;
        TileStock best = null;
        float bestFertility = -1f;
        int bestDistance = int.MaxValue;
        double allRegrowth = forests.Where(o => o.Forest != Forestry.Clearing).Sum(o => Land.WoodGrowth / 4f * o.WoodFull);
        // A forest only now growing back (a tile gone wild) isn't cleared again before it has trees.
        foreach (TileStock s in forests.Where(s => s.Forest != Forestry.Clearing && s.Field.Raising == 0 && s.Wood >= RegrownShare * s.WoodFull))
        {
            double regrowth = allRegrowth - Land.WoodGrowth / 4f * s.WoodFull;
            if (regrowth < yearly) continue;
            map.TryGetValue(new MapData.GenericCoordinate(s.X, s.Y), out MapData.Block block);
            if (ExpeditionManager.IsWater(block)) continue;
            float fertility = Terrain.Fertility(race, block);
            int distance = race.Grid.Steps(s.X, s.Y, town.Location.x, town.Location.y);
            if (fertility > bestFertility || (fertility == bestFertility && distance < bestDistance))
            {
                best = s; bestFertility = fertility; bestDistance = distance;
            }
        }
        return best;
    }
}
