using System;
using System.Collections.Generic;
using System.Linq;
using static MapData;

// Why a settlement raises a building that isn't a home, a plain workshop or land (docs/REAL_WORLD_PLAN.md, package S3): the
// market, the walls, the temple appear because the place needs them, never because it reached a tier. Each rule is one small
// class; which building answers to which rule is in Needs.Rules. Needs.Month takes the month's figures, TownPlanner asks the
// scores. A score of 1 or more is a need. Scores only read.
public interface INeed
{
    float Score(RaceManager race, Town town);
}

// When a settlement's need for a building first arose and when the building stood (days; -1: not yet), for the lag.
public class NeedRecord
{
    public int Arose = -1, Finished = -1;
}

// What a settlement remembers for its needs.
public class NeedState
{
    // The month's traded wealth through the settlement, and the part of it carried by boat.
    public float TradeThisMonth, SeaTradeThisMonth;
    public Queue<float> Trade = new Queue<float>();
    public Queue<float> SeaTrade = new Queue<float>();
    public int BusyMonths;                      // in a row with trade above the threshold
    public Queue<int> Fish = new Queue<int>();  // food a day from fishing, a sample a month
    public Queue<int> Crops = new Queue<int>(); // and from the fields
    public int SickThisMonth;                   // people dead of disease
    public Queue<int> Sick = new Queue<int>();
    public bool SickAboveMedian;
    public float AutumnCover = -1f;             // fewest days of food in store this autumn (-1: not autumn)
    public int ShortAutumns;                    // in a row
    public int SurplusMonths;                   // in a row
    public int Workers, NonFarmers;
    public int LastRaidDay = -1;
    public List<RouteTraffic> Routes = new List<RouteTraffic>();  // loads the market carries to and from each partner
    public Dictionary<string, NeedRecord> Records = new Dictionary<string, NeedRecord>();

    // The market has set out with this many loads between here and there.
    public void Carried(Town other, float loads)
    {
        RouteTraffic route = Routes.Find(r => r.Other == other);
        if (route == null) Routes.Add(route = new RouteTraffic { Other = other });
        route.ThisMonth += loads;
    }
}

// What is carried between a settlement and one other: this month, a month on average over about a year, and the months in a
// row that average has been busy.
public class RouteTraffic
{
    public Town Other;
    public float ThisMonth, Average;
    public int BusyMonths;
}

// A route busy for a year is worth a road of its own, to a race whose carts can use it (package S4; laid by Roads).
public class RoadNeed : INeed
{
    public const float Loads = 20f;     // a month: what one porter carries
    public const int Months = 12;

    public float Score(RaceManager race, Town town) =>
        race.technology?.Knows("the_wheel") != true || town.Needs.Routes.Count == 0 ? 0f
        : town.Needs.Routes.Max(r => r.BusyMonths) / (float)Months;
}

// Trade above a threshold for two years.
public class MarketNeed : INeed
{
    public const float Threshold = 10f;     // wealth a month, averaged over a year
    public const int Months = 24;
    public float Score(RaceManager race, Town town) => town.Needs.BusyMonths / (float)Months;
}

// The store holds under 90 days of food in autumn, two years running.
public class GranaryNeed : INeed
{
    public const float CoverDays = 90f;
    public const int Years = 2;
    public float Score(RaceManager race, Town town) => town.Needs.ShortAutumns / (float)Years;
}

// The first well: no river or lake by the place, or more disease than the race's median. Another whenever water is what
// holds the place back (Settlements.WantsWell, decision 189).
public class WellNeed : INeed
{
    public float Score(RaceManager race, Town town)
    {
        if (Settlements.WantsWell(town)) return 1f;
        if (Settlements.Wells(town) > 0) return 0f;
        return town.Needs.SickAboveMedian || (town.Headcount > 0 && !Needs.HasFreshWater(town, race)) ? 1f : 0f;
    }
}

// More disease than the race's median (baths, the later answer to it).
public class SanitationNeed : INeed
{
    public float Score(RaceManager race, Town town) => town.Needs.SickAboveMedian ? 1f : 0f;
}

// Raid losses in the last ten years, or a hostile race in contact with a settlement within reach.
public class DefenceNeed : INeed
{
    public const int RaidYears = 10, ReachSteps = 20;

    public float Score(RaceManager race, Town town)
    {
        if (town.Needs.LastRaidDay >= 0 && race.timeCounter.totalDays - town.Needs.LastRaidDay <= RaidYears * race.timeCounter.daysInYear) return 1f;
        var contacts = race.technology?.Contacts;
        if (contacts == null) return 0f;
        foreach (RaceManager other in contacts)
        {
            if (!Shocks.Hostile(other, race)) continue;
            if (other.buildingManager.AllTowns.Any(t => race.Grid.Steps(town.Location.x, town.Location.y, t.Location.x, t.Location.y) <= ReachSteps)) return 1f;
        }
        return 0f;
    }
}

// Surplus above a fifth of production for five years and, where a trade is named, posts in it with no room to work.
public class FaithNeed : INeed
{
    public const float Surplus = 0.2f;
    public const int Months = 60;

    private readonly string trade;
    public FaithNeed(string trade) => this.trade = trade;

    public float Score(RaceManager race, Town town)
    {
        float years = town.Needs.SurplusMonths / (float)Months;
        if (trade == null) return years;
        int room = town.Works.Where(b => b.Definition.Trade == trade).Sum(b => b.Definition.Workers);
        return race.works != null && race.works.Wanted(town, trade) > room ? years : 0f;
    }
}

// Beside the water, with fishing or trade by boat.
public class DockNeed : INeed
{
    public const float FishFed = 5f;        // people fed by fishing, averaged over a year
    public const float SeaTrade = 3f;       // wealth a month by boat, averaged over a year

    public float Score(RaceManager race, Town town)
    {
        if (!Settlements.IsCoastal(town, race)) return 0f;
        float fed = town.Needs.Fish.Count == 0 ? 0f : (float)town.Needs.Fish.Average() / Math.Max(1, race.raceProperties.FoodConsumption);
        float carried = town.Needs.SeaTrade.Count == 0 ? 0f : town.Needs.SeaTrade.Average();
        return Math.Max(fed / FishFed, carried / SeaTrade);
    }
}

// Enough grain off the fields to keep a mill turning.
public class MillNeed : INeed
{
    public const float CropFed = 60f;       // people fed by the fields, averaged over a year

    public float Score(RaceManager race, Town town) => town.Needs.Crops.Count < Needs.Year
        ? 0f
        : (float)town.Needs.Crops.Average() / Math.Max(1, race.raceProperties.FoodConsumption) / CropFed;
}

// A race that writes, and a settlement where enough people do something other than raise food.
public class LearningNeed : INeed
{
    public const float Share = 0.25f;

    private readonly int people;    // the fewest who don't farm
    public LearningNeed(int people) => this.people = people;

    public float Score(RaceManager race, Town town)
    {
        NeedState needs = town.Needs;
        if (race.technology?.Knows("writing") != true || needs.Workers == 0) return 0f;
        return Math.Min(needs.NonFarmers / (float)people, needs.NonFarmers / (float)needs.Workers / Share);
    }
}

// Too many households to settle things round one fire.
public class CouncilNeed : INeed
{
    public const float People = 30f;
    public float Score(RaceManager race, Town town) => town.Headcount / People;
}

public static class Needs
{
    public const float Threshold = 1f;
    // Months of samples: a year of trade, fish and crops, three years of the dead.
    public const int Year = 12, SickMonths = 36;
    // Disease counts as above the median only from this many dead, in a place of at least this many.
    public const int FewestDead = 3, FewestPeople = 10;

    private static readonly INeed Market = new MarketNeed();
    private static readonly INeed Defence = new DefenceNeed();
    private static readonly INeed Dock = new DockNeed();
    private static readonly INeed Learning = new LearningNeed(10);
    private static readonly INeed Rites = new FaithNeed(null);
    private static readonly INeed Shamans = new FaithNeed("shaman");

    // Building id -> rule. A building not listed is a house, land, or a workshop built when its trade wants room.
    public static readonly IReadOnlyDictionary<string, INeed> Rules = new Dictionary<string, INeed>
    {
        ["marketplace"] = Market,
        ["trading_post"] = Market,
        ["granary"] = new GranaryNeed(),
        ["well"] = new WellNeed(),
        ["bathhouse"] = new SanitationNeed(),
        ["palisade"] = Defence,
        ["watch_post"] = Defence,
        ["stone_walls"] = Defence,
        ["warded_walls"] = Defence,
        ["castle"] = Defence,
        ["temple"] = Shamans,
        ["spirit_lodge"] = Shamans,
        ["chieftains_hall"] = new FaithNeed("official"),
        ["monastery"] = new FaithNeed("monk"),
        ["spirit_shrine"] = Rites,
        ["stone_circle"] = Rites,
        ["oracle"] = Rites,
        ["meeting_hall"] = new CouncilNeed(),
        ["landing"] = Dock,
        ["harbour"] = Dock,
        ["mill"] = new MillNeed(),
        ["school"] = Learning,
        ["scriptorium"] = Learning,
        ["courthouse"] = Learning,
        ["great_library"] = new LearningNeed(100),
        // Not a building: a road laid between two settlements (see Roads).
        ["road"] = new RoadNeed(),
    };

    // Whether the settlement may raise this: always for a building with no rule.
    public static bool Met(RaceManager race, Town town, string building) =>
        !Rules.TryGetValue(building, out INeed need) || need.Score(race, town) >= Threshold;

    // Writes down when the need first arose.
    public static void Arose(RaceManager race, Town town, string building)
    {
        if (Rules.ContainsKey(building) && !town.Needs.Records.ContainsKey(building))
            town.Needs.Records[building] = new NeedRecord { Arose = race.timeCounter.totalDays };
    }

    // Writes down when the building first stood.
    public static void Finished(RaceManager race, Town town, string building)
    {
        if (town.Needs.Records.TryGetValue(building, out NeedRecord record) && record.Finished < 0)
            record.Finished = race.timeCounter.totalDays;
    }

    // For whatever makes raids (Shocks.Raid, a hook so far): the settlement lost something to raiders today.
    public static void Raided(RaceManager race, Town town) => town.Needs.LastRaidDay = race.timeCounter.totalDays;

    // A river or lake on the settlement's tile or beside it (the sea is no drink).
    public static bool HasFreshWater(Town town, RaceManager race)
    {
        if (race.gameManager?.globalMap == null) return true;   // a map that isn't there says nothing
        IGrid grid = race.Grid;
        bool Fresh(int x, int y)
        {
            Block block = race.gameManager.BlockAt(x, y);
            return block != null && (block.isRiver || block.isLake);
        }
        if (grid.Contains(town.Location.x, town.Location.y) && Fresh(town.Location.x, town.Location.y)) return true;
        foreach (var (x, y) in grid.Touching(town.Location.x, town.Location.y))
            if (Fresh(x, y)) return true;
        return false;
    }

    private static void Sample<T>(Queue<T> months, T value, int kept)
    {
        months.Enqueue(value);
        while (months.Count > kept) months.Dequeue();
    }

    // Monthly, for one race, after its market and trades: takes each settlement's figures and notes the needs that have arisen.
    public static void Month(RaceManager race)
    {
        List<Town> towns = race.buildingManager.AllTowns;
        var census = Settlements.Census(race);
        var workers = new Dictionary<Town, (int all, int other)>();
        foreach (Character c in race.aliveCharacters.Employed)
        {
            Town home = Settlements.HomeOf(c, race);
            var (all, other) = workers.GetValueOrDefault(home);
            workers[home] = (all + 1, other + (JobManager.IsFood(c.Data.job.ResourceType) ? 0 : 1));
        }
        bool autumn = race.resourceManager.CurrentSeason == ResourceManager.Season.Autumn;

        foreach (Town town in towns)
        {
            NeedState needs = town.Needs;
            int people = census.GetValueOrDefault(town);
            (needs.Workers, needs.NonFarmers) = workers.GetValueOrDefault(town);

            Sample(needs.Trade, needs.TradeThisMonth, Year);
            Sample(needs.SeaTrade, needs.SeaTradeThisMonth, Year);
            needs.TradeThisMonth = needs.SeaTradeThisMonth = 0f;
            needs.BusyMonths = needs.Trade.Average() >= MarketNeed.Threshold ? needs.BusyMonths + 1 : 0;
            foreach (RouteTraffic route in needs.Routes)
            {
                route.Average += (route.ThisMonth - route.Average) / Year;
                route.ThisMonth = 0f;
                route.BusyMonths = route.Average >= RoadNeed.Loads ? route.BusyMonths + 1 : 0;
            }

            Sample(needs.Fish, town.FoodState.FishFood, Year);
            Sample(needs.Crops, town.FoodState.CropFood, Year);
            Sample(needs.Sick, needs.SickThisMonth, SickMonths);
            needs.SickThisMonth = 0;

            if (autumn && people > 0)
            {
                float cover = town.Store.Food / (float)(people * Math.Max(1, race.raceProperties.FoodConsumption));
                needs.AutumnCover = needs.AutumnCover < 0f ? cover : Math.Min(needs.AutumnCover, cover);
            }
            else if (needs.AutumnCover >= 0f)
            {
                needs.ShortAutumns = needs.AutumnCover < GranaryNeed.CoverDays ? needs.ShortAutumns + 1 : 0;
                needs.AutumnCover = -1f;
            }

            var months = town.FoodState.Months;
            long produced = months.Sum(m => m.produced), needed = months.Sum(m => m.needed);
            bool surplus = months.Count >= Year && produced > 0 && produced - needed > FaithNeed.Surplus * produced;
            needs.SurplusMonths = surplus ? needs.SurplusMonths + 1 : 0;
        }

        // Disease: each settlement's dead a head against the race's middle one.
        float Rate(Town town) => town.Needs.Sick.Sum() / (float)Math.Max(1, census.GetValueOrDefault(town));
        var rates = towns.Where(t => census.GetValueOrDefault(t) >= FewestPeople).Select(Rate).OrderBy(r => r).ToList();
        float median = rates.Count == 0 ? 0f : (rates[(rates.Count - 1) / 2] + rates[rates.Count / 2]) / 2f;
        foreach (Town town in towns)
        {
            town.Needs.SickAboveMedian = rates.Count >= 2 && census.GetValueOrDefault(town) >= FewestPeople
                                         && town.Needs.Sick.Sum() >= FewestDead && Rate(town) > median;
        }

        BuildingCatalogue catalogue = BuildingCatalogue.Standard;
        foreach (Town town in towns)
        {
            foreach (BuildingDefinition kind in catalogue.Buildings)
            {
                if (Rules.TryGetValue(kind.Id, out INeed need) && !town.Needs.Records.ContainsKey(kind.Id) && need.Score(race, town) >= Threshold)
                    Arose(race, town, kind.Id);
            }
        }
    }
}
