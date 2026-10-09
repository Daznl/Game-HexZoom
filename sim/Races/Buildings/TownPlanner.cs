using System;
using System.Collections.Generic;
using System.Linq;

// Monthly, for one race: the buildings that aren't homes (see docs/BUILDINGS.md).
//   Workplaces - a trade works only in its buildings (a Smithy holds 3 smiths). When a trade wants
//                more workers than its buildings hold (TradeManager.Plan records what it wanted),
//                more are started, the best kind the race can build, in the settlement with the
//                most people for the room the trade already has there.
//   Civic      - one of each to a settlement of at least the building's tier (a Meeting Hall in
//                every village), biggest settlements first.
// Both are paid and built like houses. Their effects add to the race's modifiers, in proportion to
// the share of the race's people who live in a settlement that has one.
public class TownPlanner
{
    // Building sites other than houses at once: one, plus one per this many builder jobs the race
    // supports, so homes keep most of the builders.
    public const int BuildersPerSite = 12;

    private static readonly ILookup<string, string> ReplacedBy =
        BuildingCatalogue.Standard.Buildings.Where(b => b.Replaces != null).ToLookup(b => b.Replaces, b => b.Id);

    private readonly Dictionary<string, int> room = new Dictionary<string, int>();
    private readonly Dictionary<string, float> modifiers = new Dictionary<string, float>();
    // This month: the ids of the buildings each settlement has, and of those it is raising.
    private readonly Dictionary<Town, HashSet<string>> built = new Dictionary<Town, HashSet<string>>();
    private readonly Dictionary<Town, HashSet<string>> raising = new Dictionary<Town, HashSet<string>>();
    private readonly Dictionary<Town, int> people = new Dictionary<Town, int>();

    // Workers each trade wanted at its last plan, before its buildings' room capped it.
    public Dictionary<string, int> Wanted { get; } = new Dictionary<string, int>();

    public float Modifier(string effect) => modifiers.GetValueOrDefault(effect);
    // Workers a trade's finished buildings hold.
    public int Room(string tradeId) => room.GetValueOrDefault(tradeId);

    public static int MaxSites(RaceManager race) => 1 + BuilderWorkforce.Capacity(race) / BuildersPerSite;

    public void Update(RaceManager race)
    {
        Recount(race);
        if (race.technology == null || race.trades == null) return;
        var sites = HousingPlanner.Sites(race);
        int free = MaxSites(race) - sites.Count(s => !s.building.Definition.IsHouse);
        if (free <= 0) return;

        var towns = race.buildingManager.AllTowns;
        var materials = new MaterialCheck(race, sites);
        BuildingCatalogue catalogue = BuildingCatalogue.Standard;
        void Start(Town town, BuildingDefinition kind)
        {
            race.buildingManager.StartHouse(town, kind);
            raising[town].Add(kind.Id);
            materials.Reserve(kind);
            free--;
        }

        // Workplaces, for the trades that matter most first.
        foreach (TradeDefinition trade in race.trades.Catalogue.Trades.Where(t => t.Unlocked(race.technology)).OrderByDescending(t => t.Priority))
        {
            int wanted = Wanted.GetValueOrDefault(trade.Id);
            if (wanted <= Room(trade.Id)) continue;
            var roomIn = towns.ToDictionary(t => t, t => RoomIn(t, trade.Id));
            int missing = wanted - roomIn.Values.Sum(); // room built and being built
            while (missing > 0 && free > 0)
            {
                BuildingDefinition kind = catalogue.WorkplacesOf(trade.Id)
                    .Where(b => catalogue.Unlocked(b, race.technology) && materials.CanGet(b))
                    .OrderByDescending(b => b.Workers).FirstOrDefault();
                if (kind == null) break;
                Town town = towns.OrderByDescending(t => people[t] / (1f + roomIn[t])).First();
                Start(town, kind);
                roomIn[town] += kind.Workers;
                missing -= kind.Workers;
            }
            if (free <= 0) return;
        }

        // Civic buildings, biggest settlements first.
        foreach (BuildingDefinition kind in catalogue.Civic.Where(b => catalogue.Unlocked(b, race.technology)))
        {
            foreach (Town town in towns.Where(t => t.TownLevel >= kind.MinTier).OrderByDescending(t => people[t]))
            {
                if (built[town].Contains(kind.Id) || raising[town].Contains(kind.Id) || Replaced(town, kind.Id)) continue;
                if (!materials.CanGet(kind)) break;
                Start(town, kind);
                if (free <= 0) return;
            }
        }
    }

    // A settlement's buildings other than houses, e.g. "Smithy x2, Temple, Well"; null if none.
    public static string Describe(Town town)
    {
        if (town.Works.Count == 0) return null;
        return string.Join(", ", town.Works.GroupBy(b => b.Definition.Name)
                                           .Select(g => g.Count() == 1 ? g.Key : $"{g.Key} x{g.Count()}"));
    }

    // A settlement that has (or, unless finishedOnly, is raising) a building that takes over this one's work.
    private bool Replaced(Town town, string id, bool finishedOnly = false) =>
        ReplacedBy[id].Any(r => built[town].Contains(r) || (!finishedOnly && raising[town].Contains(r)));

    private static int RoomIn(Town town, string tradeId) =>
        town.Works.Where(b => b.Definition.Trade == tradeId).Sum(b => b.Definition.Workers)
        + town.constructionsInProgress.Where(c => c.building.Definition.Trade == tradeId).Sum(c => c.building.Definition.Workers);

    // The room each trade has, what each settlement has and is raising, and the effects of the
    // race's buildings.
    public void Recount(RaceManager race)
    {
        room.Clear();
        modifiers.Clear();
        built.Clear();
        raising.Clear();
        people.Clear();
        var towns = race.buildingManager.AllTowns;
        float everyone = 0f;
        foreach (Town town in towns)
        {
            people[town] = Settlements.People(town, race);
            everyone += people[town];
            built[town] = new HashSet<string>(town.Works.Select(b => b.Definition.Id));
            raising[town] = new HashSet<string>(town.constructionsInProgress.Where(c => !c.building.Definition.IsHouse).Select(c => c.building.Definition.Id));
            foreach (Building b in town.Works)
            {
                if (b.Definition.Trade != null) room[b.Definition.Trade] = room.GetValueOrDefault(b.Definition.Trade) + b.Definition.Workers;
            }
        }
        if (everyone <= 0f) return;

        foreach (BuildingDefinition kind in BuildingCatalogue.Standard.WithEffects)
        {
            float served = 0f;
            foreach (Town town in towns)
            {
                if (built[town].Contains(kind.Id) && !Replaced(town, kind.Id, finishedOnly: true)) served += people[town];
            }
            if (served <= 0f) continue;
            foreach (var (effect, value) in kind.Effects) modifiers[effect] = modifiers.GetValueOrDefault(effect) + value * served / everyone;
        }
    }
}
