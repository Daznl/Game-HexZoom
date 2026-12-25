using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using RaceProgression.Compat;
using static MapData;

// The figures of docs/REAL_WORLD_PLAN.md section 2 that the timeline doesn't have: farmers' share of workers, land worked and
// standing, and each settlement's people, tier, births and deaths, year by year (docs/DECISIONS.md 102-104). It only reads the
// simulation. It is not part of a saved history, and its figures are not in timeline.csv, so neither changes.
public class RealismRecorder
{
    public const int UrbanTier = 3;

    private class TownTrack
    {
        public int Id, Births, Deaths;
        public string Name;
    }

    private class RaceState
    {
        public RaceManager Race;
        public string Name;
        public int Months;
        public long FoodJobs, Jobs, LandWorked, BuilderJobs, LandBuilderJobs;
        public readonly Dictionary<Town, TownTrack> Towns = new Dictionary<Town, TownTrack>();
        // Everyone alive at the last month end, and where they lived then.
        public Dictionary<Character, Town> Homes;
        public int DeadSeen;
        // For realism-race.csv (the acceptance figures of the land and town packages).
        public double HerdFood, AllFood, Specialists;
        public readonly double[] Loads = new double[6];
        public readonly HashSet<Caravan> Carried = new HashSet<Caravan>();
        public Town Capital;
        public int CapitalMoves;
    }

    private readonly TimeCounter clock;
    private readonly GameManager game;
    private readonly List<RaceState> races;
    private readonly StringBuilder raceRows = new StringBuilder("race,year,people,food_jobs,jobs,land_worked,slots_standing,builder_jobs,land_builder_jobs\n");
    private readonly StringBuilder townRows = new StringBuilder("race,year,town,name,founded,tier,people,births,deaths,river,coast,road,capital,town_work,market,gold,ornaments\n");
    private readonly StringBuilder moreRows = new StringBuilder("race,year,people,techs,crop_rotation,selective_breeding,plough,iron,trade_routes,wells,sanitation,"
        + "field_slots,resting_slots,herd_food_share,specialists,surplus_fed,trade_spent,load_porter,load_pack,load_cart,load_road,load_boat,load_ship,"
        + "abandoned,declining,capital_moves\n");
    private readonly StringBuilder worldRows = new StringBuilder("year,standing,neglected,scrub,young,wild_tiles,exhausted,seams_out,animals,cattle,sheep,pigs,horses,herds,"
        + string.Join(",", global::Sites.Kinds.Select(k => "sites_" + k)) + "\n");
    private readonly HashSet<TileStock> built = new HashSet<TileStock>();
    private int wildTiles;

    public RealismRecorder(TimeCounter clock, GameManager game, IEnumerable<RaceManager> managers)
    {
        this.clock = clock;
        this.game = game;
        races = managers.Where(r => r.aliveCharacters != null && r.technology != null)
            .Select(r => new RaceState { Race = r, Name = r.raceProperties.RaceName }).ToList();
        clock.OnMonthIncremented += OnMonth;
        clock.OnYearIncremented += OnYear;
    }

    public string RaceCsv => raceRows.ToString();
    public string TownCsv => townRows.ToString();
    public string MoreCsv => moreRows.ToString();
    public string WorldCsv => worldRows.ToString();

    // What stands at the end: civic buildings and their lag from need, how settlements came and went, and the shocks.
    public string EndCsv()
    {
        var rows = new StringBuilder("race,kind,what,town,value\n");
        foreach (RaceState s in races)
        {
            RaceManager r = s.Race;
            if (r.buildingManager == null) continue;
            foreach (Town town in r.buildingManager.AllTowns.Concat(r.buildingManager.Ruins))
            {
                bool ruin = town.Abandoned;
                rows.AppendLine($"{s.Name},town,{town.FoundedFor ?? "first"},{town.Name},{(ruin ? town.AbandonedYear : -1)}");
                if (ruin) continue;
                foreach (Building work in town.Works)
                {
                    string id = work.Definition.Id;
                    if (!Needs.Rules.ContainsKey(id)) continue;
                    bool recorded = town.Needs.Records.TryGetValue(id, out NeedRecord record) && record.Finished >= 0;
                    rows.AppendLine($"{s.Name},{(recorded ? "built" : "unneeded")},{id},{town.Name},{(recorded ? record.Finished - record.Arose : -1)}");
                }
                if (town.Needs.Records.TryGetValue("road", out NeedRecord road) && road.Finished >= 0)
                    rows.AppendLine($"{s.Name},built,road,{town.Name},{road.Finished - road.Arose}");
            }
            foreach (Shock shock in r.shocks?.Log ?? new List<Shock>()) rows.AppendLine($"{s.Name},shock,{shock.Kind},,{shock.Year}");
        }
        return rows.ToString();
    }

    // Every field and pasture at the end: whose it is, how good its ground is for crops and for grazing, how far it lies from its
    // settlement, and whether it is used. For judging which land herds take (docs/REAL_WORLD_TARGETS.md).
    public string LandCsv()
    {
        var rows = new StringBuilder("race,town,x,y,kind,capacity,peak,neglected,resting,workers,animals,crops,grazing,wooded,steps,terrain,field_here,soil\n");
        string F(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);
        foreach (TileStock stock in game.Land.Tiles.Values.OrderBy(t => t.X).ThenBy(t => t.Y))
        {
            RaceState owner = races.FirstOrDefault(s => s.Race.jobManager?.IsWorked(stock.X, stock.Y) == true);
            RaceManager r = owner?.Race;
            Town town = r?.jobManager.TownOfTile(stock.X, stock.Y);
            Block block = null;
            game.globalMap?.TryGetValue(new GenericCoordinate(stock.X, stock.Y), out block);
            foreach (string kind in new[] { "field", "pasture" })
            {
                Site site = global::Sites.OfKind(stock, kind);
                if (site.Peak == 0 && site.Capacity == 0) continue;
                int neglected = Enumerable.Range(0, site.Capacity).Count(i => global::Sites.StateOf(stock, site, i) == SlotState.Neglected);
                int resting = Enumerable.Range(0, site.Capacity).Count(i => site.Rests(i));
                int workers = r == null ? 0 : r.jobManager.activeJobs.Count(j => j.Site == site);
                int steps = town == null ? -1 : r.Grid.Steps(town.Location.x, town.Location.y, stock.X, stock.Y);
                bool wooded = block != null && (block.hasWood || block.hasBonusWood);
                rows.Append(string.Join(",", owner?.Name, town?.Name, stock.X, stock.Y, kind, site.Capacity, site.Peak, neglected, resting, workers,
                    kind == "pasture" ? site.Herd.Animals : 0, r == null ? "" : F(Terrain.Fertility(r, block)), r == null ? "" : F(Terrain.Grazing(r, block)),
                    wooded ? 1 : 0, steps, block?.blockType, stock.Field.Capacity, F((float)(stock.SoilFull > 0 ? stock.Soil / stock.SoilFull : 0)))).Append('\n');
            }
        }
        return rows.ToString();
    }

    private static bool IsFood(GameResource r) =>
        r == GameResource.MainFood || r == GameResource.Fish || r == GameResource.Herd || r == GameResource.BonusFood;

    private static TownTrack TrackOf(RaceState s, Town town)
    {
        if (!s.Towns.TryGetValue(town, out TownTrack track)) s.Towns[town] = track = new TownTrack { Id = s.Towns.Count + 1, Name = town.Name };
        return track;
    }

    private void OnMonth()
    {
        foreach (RaceState s in races)
        {
            RaceManager r = s.Race;
            if (!r.hasSpawnedInitialCharacters) continue;
            s.Months++;
            foreach (Job job in r.jobManager.activeJobs)
            {
                s.Jobs++;
                if (IsFood(job.ResourceType)) s.FoodJobs++;
                // Land that feeds: mines, quarries and logging camps are not counted here.
                if (IsFood(job.ResourceType) && job.Site != null && job.SiteSlot < job.Site.Capacity) s.LandWorked++;
                if (job.ResourceType == GameResource.Builder)
                {
                    s.BuilderJobs++;
                    if (job.Building?.IsLand == true) s.LandBuilderJobs++;
                }
            }
            CountBirthsAndDeaths(s);
            CountMore(s);
        }
    }

    private void CountMore(RaceState s)
    {
        RaceManager r = s.Race;
        s.Specialists += r.jobManager.activeJobs.Count(j => j.ResourceType is GameResource.Craft or GameResource.Service);
        foreach (Town town in r.buildingManager.AllTowns)
        {
            s.HerdFood += town.FoodState.HerdFood;
            s.AllFood += town.FoodState.BaseFoodProductionRate;
        }
        foreach (Caravan caravan in r.market.Caravans)
        {
            if (!s.Carried.Add(caravan)) continue;
            s.Loads[(int)Transport.Way(r, caravan.Home, caravan.Other).Mode] += caravan.Goods.Sum(g => (double)g.amount * g.item.Bulk);
        }
        if (s.Capital != null && r.Capital != s.Capital) s.CapitalMoves++;
        s.Capital = r.Capital;
    }

    private void MoreYear(RaceState s, int year)
    {
        RaceManager r = s.Race;
        var inv = CultureInfo.InvariantCulture;
        int Knows(string id) => r.technology.Knows(id) ? 1 : 0;
        double fields = 0, resting = 0;
        foreach (var (x, y) in r.jobManager.WorkedTiles)
        {
            if (game.Land?.At(x, y) is not TileStock stock) continue;
            fields += stock.Field.Capacity;
            resting += Enumerable.Range(0, stock.Field.Capacity).Count(stock.Field.Rests);
        }
        double months = Math.Max(1, s.Months);
        int people = r.aliveCharacters.Characters.Count;
        int fed = people == 0 ? 0 : global::Specialists.Fed(r);
        moreRows.AppendLine(string.Format(inv, "{0},{1},{2},{3},{4},{5},{6},{7},{8},{9},{10},{11},{12},{13:0.###},{14:0.##},{15},{16:0.##},{17:0},{18:0},{19:0},{20:0},{21:0},{22:0},{23},{24},{25}",
            s.Name, year, people, r.technology.Known.Count, Knows("crop_rotation"), Knows("selective_breeding"), Knows("plough"), Knows("iron_working"),
            Knows("trade_routes"), Knows("wells"), Knows("sanitation"), fields, resting, s.AllFood > 0 ? s.HerdFood / s.AllFood : 0, s.Specialists / months,
            fed == int.MaxValue ? "" : fed.ToString(inv),
            r.market.Current(year - 1).Towns.Values.Sum(t => (double)t.spent),
            s.Loads[0], s.Loads[1], s.Loads[2], s.Loads[3], s.Loads[4], s.Loads[5],
            r.buildingManager.Ruins.Count, r.buildingManager.AllTowns.Count(LifeCycle.Failing), s.CapitalMoves));
        s.HerdFood = s.AllFood = s.Specialists = 0;
        Array.Clear(s.Loads);
        s.Carried.RemoveWhere(c => !r.market.Caravans.Contains(c));
    }

    private void WorldYear(int year)
    {
        if (game.Land == null) return;
        double[] states = new double[4], kinds = new double[global::Sites.Kinds.Length], species = new double[5];
        int exhausted = 0, seams = 0, herds = 0;
        foreach (TileStock stock in game.Land.Tiles.Values)
        {
            if (stock.AnyBuilt) built.Add(stock);
            else if (built.Remove(stock)) wildTiles++;
            for (int k = 0; k < kinds.Length; k++)
            {
                Site site = global::Sites.OfKind(stock, global::Sites.Kinds[k]);
                kinds[k] += site.Capacity;
                for (int slot = 0; slot < site.Peak; slot++) states[(int)global::Sites.StateOf(stock, site, slot)]++;
            }
            if (stock.Field.LetGo && stock.Soil < 0.5 * stock.SoilFull) exhausted++;
            if (stock.Mine.Peak > 0 && stock.Ore < 1 || stock.Quarry.Peak > 0 && stock.Stone < 1) seams++;
            Herd herd = stock.Pasture.Herd;
            if (herd.Animals > 0)
            {
                herds++;
                species[0] += herd.Animals;
                int at = herd.Species switch { HerdSpecies.Cattle => 1, HerdSpecies.Sheep => 2, HerdSpecies.Pigs => 3, HerdSpecies.Horses => 4, _ => 0 };
                if (at > 0) species[at] += herd.Animals;
            }
        }
        worldRows.AppendLine(string.Join(",", new double[] { year, states[0], states[1], states[2], states[3], wildTiles, exhausted, seams }
            .Concat(species).Append(herds).Concat(kinds).Select(v => v.ToString(CultureInfo.InvariantCulture))));
    }

    // The waterside of a settlement: a river (or lake) or the sea on its tile or beside it, and whether a road leaves it.
    private (int river, int coast, int road) Site_(RaceManager r, Town town)
    {
        IGrid grid = r.Grid;
        int x = town.Location.x, y = town.Location.y;
        if (game.globalMap == null || !grid.Contains(x, y)) return (0, 0, 0);
        bool river = false, coast = false;
        foreach (var (cx, cy) in grid.Touching(x, y).Append((x, y)))
        {
            MapData.Block block = game.BlockAt(cx, cy);
            if (block == null) continue;
            river |= block.isRiver || block.isLake;
            coast |= block.isCoast || !block.isLake && ExpeditionManager.IsWater(block);
        }
        return (river ? 1 : 0, coast ? 1 : 0, game.roadLinks != null && game.roadLinks[x, y] != 0 ? 1 : 0);
    }

    // Who is new and who has gone since the last month end, each counted to the settlement they lived in (a newborn: a parent's).
    private static void CountBirthsAndDeaths(RaceState s)
    {
        RaceManager r = s.Race;
        List<Character> dead = r.deadCharacters.Characters;
        var now = new Dictionary<Character, Town>();
        foreach (Character c in r.aliveCharacters.Characters) now[c] = Settlements.HomeOf(c, r);
        if (s.Homes != null)
        {
            Town BirthPlace(Character c)
            {
                foreach (Character parent in c.FamilyRelations.Parents)
                    if (parent != null && (now.TryGetValue(parent, out Town home) || s.Homes.TryGetValue(parent, out home))) return home;
                return Settlements.HomeOf(c, r);
            }
            foreach (Character c in now.Keys)
                if (!s.Homes.ContainsKey(c)) TrackOf(s, BirthPlace(c)).Births++;
            for (int i = s.DeadSeen; i < dead.Count; i++)
            {
                Character c = dead[i];
                if (s.Homes.TryGetValue(c, out Town home)) TrackOf(s, home).Deaths++;
                else
                {
                    // Born and died within the month.
                    Town born = BirthPlace(c);
                    TrackOf(s, born).Births++;
                    TrackOf(s, born).Deaths++;
                }
            }
        }
        s.Homes = now;
        s.DeadSeen = dead.Count;
    }

    private void OnYear()
    {
        int year = clock.currentYear;
        var inv = CultureInfo.InvariantCulture;
        foreach (RaceState s in races)
        {
            RaceManager r = s.Race;
            if (!r.hasSpawnedInitialCharacters) continue;
            int people = r.aliveCharacters.Characters.Count;
            double months = Math.Max(1, s.Months);
            // Slots standing on the tiles this race has work on (each site once).
            int standing = r.jobManager.Jobs.Where(j => j.Site != null && IsFood(j.ResourceType)).Select(j => j.Site).Distinct().Sum(site => site.Capacity);
            raceRows.AppendLine(string.Format(inv, "{0},{1},{2},{3:0.##},{4:0.##},{5:0.##},{6},{7:0.##},{8:0.##}",
                s.Name, year, people, s.FoodJobs / months, s.Jobs / months, s.LandWorked / months, people == 0 ? 0 : standing, s.BuilderJobs / months, s.LandBuilderJobs / months));
            var census = people == 0 ? new Dictionary<Town, int>() : Settlements.Census(r);
            var standingTowns = r.buildingManager.AllTowns;
            foreach (Town town in standingTowns)
            {
                TownTrack t = TrackOf(s, town);
                var (river, coast, road) = Site_(r, town);
                townRows.AppendLine($"{s.Name},{year},{t.Id},{t.Name},{town.FoundedYear},{town.TownLevel},{census.GetValueOrDefault(town)},{t.Births},{t.Deaths},{river},{coast},{road},{(r.Capital == town ? 1 : 0)},{town.TownWork.ToString("0.###", inv)},{(Settlements.HasMarket(town) ? 1 : 0)},{town.Store.Precious},{(r.trades?.GoodStock(town, "ornaments") ?? 0f).ToString("0", inv)}");
                t.Births = t.Deaths = 0;
            }
            MoreYear(s, year);
            s.Months = 0;
            s.FoodJobs = s.Jobs = s.LandWorked = s.BuilderJobs = s.LandBuilderJobs = 0;
        }
        WorldYear(year);
    }
}
