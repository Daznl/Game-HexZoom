using System;
using System.Collections.Generic;
using System.Linq;

// Monthly, for one race: the buildings that aren't homes (see docs/BUILDINGS.md).
//   Workplaces - a trade works only in its buildings (a Smithy holds 3 smiths), and each
//                settlement runs its own trades. When a settlement's trade wants more workers than
//                its buildings there hold (TradeManager.Plan records what it wanted), more are
//                started there, the best kind the settlement can get the materials for.
//   Needed     - civic buildings, and the workplaces in Needs.Rules (market, walls, temple...), are raised where the
//                settlement needs them (Settlements/Needs.cs), biggest settlements first; never by tier.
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

    // Workers each settlement's trades wanted at their last plan, before its buildings' room capped them.
    private readonly Dictionary<(Town town, string trade), int> wanted = new Dictionary<(Town, string), int>();

    public void SetWanted(Town town, string tradeId, int workers) => wanted[(town, tradeId)] = workers;
    public int Wanted(Town town, string tradeId) => wanted.GetValueOrDefault((town, tradeId));

    public float Modifier(string effect) => modifiers.GetValueOrDefault(effect);
    // Workers a trade's finished buildings hold: all the race's, or one settlement's.
    public int Room(string tradeId) => room.GetValueOrDefault(tradeId);
    public int Room(Town town, string tradeId) =>
        town.Works.Where(b => b.Definition.Trade == tradeId).Sum(b => b.Definition.Workers);

    public static int MaxSites(RaceManager race) => 1 + BuilderWorkforce.Capacity(race) / BuildersPerSite;

    public void Update(RaceManager race)
    {
        Recount(race);
        if (race.technology == null || race.trades == null) return;
        var sites = HousingPlanner.Sites(race);
        // Land doesn't count against the cap, so workplaces aren't starved of sites.
        int free = MaxSites(race) - sites.Count(s => !s.building.Definition.IsHouse && !s.building.Definition.IsLand);
        if (free <= 0) return;

        var towns = race.buildingManager.AllTowns;
        // Each settlement pays for its own buildings.
        var materials = towns.ToDictionary(t => t, t => new MaterialCheck(race, t));
        BuildingCatalogue catalogue = BuildingCatalogue.Standard;
        void Start(Town town, BuildingDefinition kind)
        {
            Needs.Arose(race, town, kind.Id);
            race.buildingManager.StartHouse(town, kind);
            raising[town].Add(kind.Id);
            materials[town].Reserve(kind);
            free--;
        }

        // Wells first: the first where there is no fresh water or much disease, then as many as water needs.
        BuildingDefinition well = catalogue.Civic.FirstOrDefault(b => b.Id == "well");
        if (well != null && catalogue.Unlocked(well, race.technology))
        {
            foreach (Town town in towns.Where(t => Needs.Met(race, t, well.Id)).OrderByDescending(t => people[t]))
            {
                if (raising[town].Contains(well.Id) || !materials[town].CanGet(well)) continue;
                Start(town, well);
                if (free <= 0) return;
            }
        }

        // Workplaces, for the trades that matter most first, in the biggest settlements first.
        foreach (TradeDefinition trade in race.trades.Catalogue.Trades.Where(t => t.Unlocked(race.technology)).OrderByDescending(t => t.Priority))
        {
            foreach (Town town in towns.OrderByDescending(t => people[t]))
            {
                int missing = Wanted(town, trade.Id) - RoomIn(town, trade.Id); // room built and being built
                while (missing > 0 && free > 0)
                {
                    BuildingDefinition kind = catalogue.WorkplacesOf(trade.Id)
                        .Where(b => catalogue.Unlocked(b, race.technology) && materials[town].CanGet(b) && Needs.Met(race, town, b.Id))
                        .OrderByDescending(b => b.Workers).FirstOrDefault();
                    if (kind == null) break;
                    Start(town, kind);
                    missing -= kind.Workers;
                }
                if (free <= 0) return;
            }
        }

        // Civic buildings and the needed workplaces, the roomiest first (a marketplace before a trading post).
        foreach (BuildingDefinition kind in catalogue.Buildings.Where(b => (b.IsCivic || b.IsWorkplace) && b.Id != "well"
                                                                           && Needs.Rules.ContainsKey(b.Id) && catalogue.Unlocked(b, race.technology))
                                                              .OrderByDescending(b => b.Workers))
        {
            foreach (Town town in towns.Where(t => !kind.Coastal || Settlements.IsCoastal(t, race)).OrderByDescending(t => people[t]))
            {
                if (built[town].Contains(kind.Id) || raising[town].Contains(kind.Id) || Replaced(town, kind.Id)) continue;
                if (Answered(town, kind) || !Needs.Met(race, town, kind.Id) || !materials[town].CanGet(kind)) continue;
                Start(town, kind);
                if (free <= 0) return;
            }
        }
    }

    // A workplace whose need another of its trade already answers there (a temple's by the spirit lodge).
    private bool Answered(Town town, BuildingDefinition kind) =>
        kind.IsWorkplace && built[town].Concat(raising[town]).Any(id =>
            BuildingCatalogue.Standard.Get(id).Trade == kind.Trade && Needs.Rules.GetValueOrDefault(id) == Needs.Rules[kind.Id]);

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
