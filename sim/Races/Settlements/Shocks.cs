using RaceProgression.Compat;
using System;
using System.Collections.Generic;
using System.Linq;
using static MapData;

// Real causes of loss, local and not world-wide (package L6, docs/DECISIONS.md 159 on): drought and blight over a region,
// river floods, the land a plague leaves unworked, and families leaving a settlement starved two years running. Raids are
// only a hook until the sim has war. Checked once a month for the whole world, with the seeded dice.
public enum ShockKind { Drought, Flood, Blight, Raid, Plague, Exodus }

// A drought or a blight over the land within Radius steps of its centre.
public class Region
{
    public ShockKind Kind;
    public int X, Y, Radius, YearsLeft;
    public float Loss;      // the share of a harvest a drought takes, before technology softens it
    public int Crop;        // the crop a blight takes (Crops)
}

// Something that happened, for the history (SimPlanet.Chronicle) and the timeline.
public class Shock
{
    public int Seq, Day, Year, X, Y;
    public ShockKind Kind;
    public RaceManager Race;
    public string Text;
    public bool Important;
}

public class ShockState
{
    public List<Region> Regions = new List<Region>();
    // The latest of them; Seq counts every one, so a reader knows what it hasn't had.
    public List<Shock> Log = new List<Shock>();
    public int Seq;
}

public static class Shocks
{
    public const int LogKept = 2000;
    private const int BigTown = 200;

    // ---- Drought: a chance a year for a settlement of one starting over it, by how dry its land is ----
    public const int DroughtRadius = 8;
    public const float AridRate = 0.12f, DryRate = 0.08f, MildRate = 0.05f, WetRate = 0.03f;
    public const int Arid = 50, Dry = 90, Mild = 140;   // wetness: rain as a percentage of what the warmth could dry up
    public const float LongDroughtChance = 0.3f;        // of lasting 2 or 3 years
    public const float MinDroughtLoss = 0.35f, MaxDroughtLoss = 0.6f;
    // A harvest under this share of a normal one is a poor one (a hard winter for herds).
    public const float PoorHarvestBelow = 0.75f;

    // ---- Blight: one crop over a region, for a year or two ----
    public const int BlightRadius = 6;
    public const float BlightRate = 0.02f, BlightLoss = 0.5f, RotationBlightLoss = 0.25f;

    // ---- Flood: fields on a river, in spring, by the river's size (1 a river, 2 a big one, 3 a great one) ----
    public const float FloodPerSize = 0.03f;
    public const int FloodMonths = 6;                   // the flooded slots can't be worked: that year's crop is gone
    public const double Silt = 0.1;

    // ---- Famine: hungry in a month of each of two years running drives a share of the families away ----
    public const float FamineShare = 0.15f;             // of a day's food need unmet
    public const int FamineYearsToLeave = 2;
    public const float LeavingShare = 0.25f;

    private const int Spring = 3;                        // months 0-2

    // ---- What a shock does to a harvest ----

    // The share of a normal harvest a settlement gets under the worst drought over it (1: none).
    public static float DroughtFactor(RaceManager race, Town town)
    {
        ShockState state = race.shocks;
        if (state == null || state.Regions.Count == 0) return 1f;
        float loss = 0f;
        foreach (Region region in state.Regions)
            if (region.Kind == ShockKind.Drought && Covers(race.gameManager, region, town.Location.x, town.Location.y))
                loss = Math.Max(loss, region.Loss);
        if (loss <= 0f) return 1f;
        // Irrigation, calendars and divination soften it; nothing stops it.
        float soften = Math.Min(1f, race.technology?.Multiplier(TechEffect.PoorHarvest) ?? 1f);
        return 1f - loss * (0.5f + 0.5f * soften);
    }

    // The share of its crop a field job gets: less than 1 on a field growing what a blight is taking.
    public static float BlightFactor(RaceManager race, Job job)
    {
        ShockState state = race.shocks;
        if (state == null || state.Regions.Count == 0 || job.SiteTag != "food" || job.Stock == null) return 1f;
        foreach (Region region in state.Regions)
        {
            if (region.Kind != ShockKind.Blight || !Covers(race.gameManager, region, job.Stock.X, job.Stock.Y)) continue;
            if (CropAt(race, job.Stock.X, job.Stock.Y) != region.Crop) continue;
            return 1f - (race.technology?.Knows("crop_rotation") == true ? RotationBlightLoss : BlightLoss);
        }
        return 1f;
    }

    // "Drought in 2 settlements", for the race's screen (null: none).
    public static string HarvestNote(RaceManager race)
    {
        ShockState state = race.shocks;
        if (state == null || state.Regions.Count == 0) return null;
        var notes = new List<string>();
        foreach (var (kind, name) in new[] { (ShockKind.Drought, "Drought"), (ShockKind.Blight, "Blight") })
        {
            int towns = race.buildingManager.AllTowns.Count(t =>
                state.Regions.Any(r => r.Kind == kind && Covers(race.gameManager, r, t.Location.x, t.Location.y)));
            if (towns > 0) notes.Add($"{name} in {towns} settlement{(towns == 1 ? "" : "s")}");
        }
        return notes.Count == 0 ? null : string.Join(", ", notes);
    }

    private static bool Covers(GameManager game, Region region, int x, int y) => game.Grid.Steps(region.X, region.Y, x, y) <= region.Radius;

    private static Block BlockOf(GameManager game, int x, int y) =>
        game.globalMap != null && game.globalMap.TryGetValue(new GenericCoordinate(x, y), out Block block) ? block : null;

    private static int CropAt(RaceManager race, int x, int y)
    {
        Block block = BlockOf(race.gameManager, x, y);
        if (block == null || block.rain < 0) return Crops.Wheat;    // a map without a climate
        return Crops.Of(block.temperature, block.rain, block.isRiver || race.technology?.Knows("irrigation") == true);
    }

    private static float DroughtRate(Block block)
    {
        if (block == null || block.rain < 0) return MildRate;
        int wet = block.rain * 100 / (350 + 4 * Math.Max(block.temperature, 0));
        return wet < Arid ? AridRate : wet < Dry ? DryRate : wet < Mild ? MildRate : WetRate;
    }

    // ---- Monthly ----

    public static void Month(GameManager game, RaceDataHolder holder, TimeCounter clock)
    {
        if (game?.Land == null || holder == null) return;
        ShockState state = holder.shocks ??= new ShockState();
        foreach (RaceManager race in holder.raceManagersList) race.shocks = state;
        List<RaceManager> races = holder.raceManagersList
            .Where(r => r.jobManager != null && r.aliveCharacters.Characters.Count > 0).ToList();

        int month = Sites.MonthOfYear(clock);
        foreach (RaceManager race in races)
            foreach (Town town in race.buildingManager.AllTowns)
                if (town.FoodState.People > 0 && town.FoodState.UnfedFraction >= FamineShare) town.HungryThisYear = true;

        if (month == 0)
        {
            foreach (RaceManager race in races) Famine(game, state, race, clock);
            foreach (Region region in state.Regions) region.YearsLeft--;
            state.Regions.RemoveAll(r => r.YearsLeft <= 0);
            Droughts(game, state, races, clock);
            Blights(game, state, races, clock);
        }
        if (month < Spring) Floods(game, state, races, clock);
        PlagueLand(game, state, races, clock);
        Raids(races);
    }

    private static void Add(GameManager game, ShockState state, TimeCounter clock, ShockKind kind, RaceManager race, int x, int y,
                            string text, bool important = false)
    {
        state.Log.Add(new Shock
        {
            Seq = ++state.Seq, Day = clock.totalDays, Year = clock.currentYear, Kind = kind,
            Race = race, X = x, Y = y, Text = text, Important = important,
        });
        if (state.Log.Count > LogKept) state.Log.RemoveRange(0, state.Log.Count - LogKept);
        game.Ledger.Tally(kind.ToString(), "events", 1);
    }

    // Every settlement with people, in a fixed order.
    private static List<(RaceManager race, Town town, int people)> Settled(List<RaceManager> races)
    {
        var settled = new List<(RaceManager, Town, int)>();
        foreach (RaceManager race in races)
        {
            var census = Settlements.Census(race);
            foreach (Town town in race.buildingManager.AllTowns)
                if (census.GetValueOrDefault(town) > 0) settled.Add((race, town, census[town]));
        }
        return settled;
    }

    // A settlement's chance is shared among those near it, so that a crowded country has no more droughts than an empty one.
    private static int Near(GameManager game, List<(RaceManager race, Town town, int people)> settled, Town town, int radius) =>
        Math.Max(1, settled.Count(s => game.Grid.Steps(town.Location.x, town.Location.y, s.town.Location.x, s.town.Location.y) <= radius));

    private static bool Under(GameManager game, ShockState state, ShockKind kind, Town town) =>
        state.Regions.Any(r => r.Kind == kind && Covers(game, r, town.Location.x, town.Location.y));

    private static void Droughts(GameManager game, ShockState state, List<RaceManager> races, TimeCounter clock)
    {
        var settled = Settled(races);
        foreach (var (race, town, _) in settled)
        {
            if (Under(game, state, ShockKind.Drought, town)) continue;
            float rate = DroughtRate(BlockOf(game, town.Location.x, town.Location.y));
            // Irrigation, calendars and divination make a poor year rarer too.
            rate *= 0.5f + 0.5f * Math.Min(1f, race.technology?.Multiplier(TechEffect.PoorHarvest) ?? 1f);
            if (Rng.value >= rate / Near(game, settled, town, DroughtRadius)) continue;
            var region = new Region
            {
                Kind = ShockKind.Drought, X = town.Location.x, Y = town.Location.y, Radius = DroughtRadius,
                YearsLeft = Rng.value < LongDroughtChance ? Rng.Range(2, 4) : 1,
                Loss = Rng.Range(MinDroughtLoss, MaxDroughtLoss),
            };
            state.Regions.Add(region);
            Announce(game, state, clock, settled, region, ShockKind.Drought, "Drought comes to the land round");
        }
    }

    private static void Blights(GameManager game, ShockState state, List<RaceManager> races, TimeCounter clock)
    {
        var settled = Settled(races);
        foreach (var (race, town, _) in settled)
        {
            if (Under(game, state, ShockKind.Blight, town)) continue;
            List<Job> fields = race.jobManager.Jobs.Where(j => j.Town == town && j.SiteTag == "food" && j.Site?.Standing == true && j.Stock != null).ToList();
            if (fields.Count == 0 || Rng.value >= BlightRate / Near(game, settled, town, BlightRadius)) continue;
            Job field = fields[Rng.Range(0, fields.Count)];
            var region = new Region
            {
                Kind = ShockKind.Blight, X = town.Location.x, Y = town.Location.y, Radius = BlightRadius,
                YearsLeft = Rng.Range(1, 3), Crop = CropAt(race, field.Stock.X, field.Stock.Y),
            };
            state.Regions.Add(region);
            Announce(game, state, clock, settled, region, ShockKind.Blight, $"Blight takes the {Crops.Names[region.Crop]} round");
        }
    }

    // One event for each race with a settlement under it, at the biggest of them.
    private static void Announce(GameManager game, ShockState state, TimeCounter clock, List<(RaceManager race, Town town, int people)> settled,
                                 Region region, ShockKind kind, string opening)
    {
        var told = new HashSet<RaceManager>();
        foreach (var (race, town, people) in settled.Where(s => Covers(game, region, s.town.Location.x, s.town.Location.y)).OrderByDescending(s => s.people))
        {
            game.Ledger.Tally(kind.ToString(), "settlements", 1);
            if (told.Add(race))
                Add(game, state, clock, kind, race, town.Location.x, town.Location.y,
                    $"{opening} {town.Name} of the {race.raceProperties.RaceName}", people >= BigTown);
        }
    }

    private static void Floods(GameManager game, ShockState state, List<RaceManager> races, TimeCounter clock)
    {
        var lost = new Dictionary<(RaceManager race, Town town), (int slots, int x, int y)>();
        var order = new List<(RaceManager race, Town town)>();
        foreach (TileStock stock in game.Land.Tiles.Values.Where(s => s.Field.Capacity + s.Fishing.Capacity > 0).OrderBy(s => s.X).ThenBy(s => s.Y).ToList())
        {
            Block block = BlockOf(game, stock.X, stock.Y);
            if (block == null || !block.isRiver) continue;
            // A square map's rivers have no size: they count as the smallest.
            float chance = FloodPerSize * Math.Max(1, block.riverSize) / Spring;
            if (Rng.value >= chance) continue;

            Site field = stock.Field;
            int want = Rng.Range(1, 3), taken = 0;
            for (int slot = field.Capacity - 1; slot >= 0 && taken < want; slot--)
            {
                if (field.SpoiledAt(slot)) continue;
                Sites.Spoil(field, slot, FloodMonths);
                taken++;
            }
            // The same water washes out a place at a fishing camp on the bank.
            for (int slot = stock.Fishing.Capacity - 1; slot >= 0; slot--)
            {
                if (stock.Fishing.SpoiledAt(slot)) continue;
                Sites.Spoil(stock.Fishing, slot, FloodMonths);
                game.Ledger.Tally(nameof(ShockKind.Flood), "fishing slots", 1);
                break;
            }
            if (taken == 0) continue;
            stock.Soil = Math.Min(1.0, stock.Soil + Silt);
            game.Ledger.Tally(nameof(ShockKind.Flood), "field slots", taken);

            RaceManager owner = races.FirstOrDefault(r => r.jobManager.IsWorked(stock.X, stock.Y));
            Town town = owner?.jobManager.TownOfTile(stock.X, stock.Y);
            if (town == null) continue;
            if (!lost.TryGetValue((owner, town), out var sum)) order.Add((owner, town));
            lost[(owner, town)] = (sum.slots + taken, stock.X, stock.Y);
        }
        foreach (var (race, town) in order)
        {
            var (slots, x, y) = lost[(race, town)];
            Add(game, state, clock, ShockKind.Flood, race, x, y,
                $"The river floods the fields of {town.Name} of the {race.raceProperties.RaceName}, drowning {slots} plot{(slots == 1 ? "" : "s")}",
                town.FoodState.People >= BigTown);
        }
    }

    // A plague that has killed leaves the land nobody is working neglected at once (and so on the road back to the wild).
    private static void PlagueLand(GameManager game, ShockState state, List<RaceManager> races, TimeCounter clock)
    {
        var sick = races.Where(r => r.health != null && r.health.Towns.Any(t => t.Outbreak != null && t.Outbreak.Deaths > 0)).ToList();
        if (sick.Count == 0) return;
        var worked = new HashSet<(Site, int)>();
        foreach (RaceManager race in races)
            foreach (Job job in race.jobManager.Jobs)
                if (job.Site != null && job.AssignedCharacter != null) worked.Add((job.Site, job.SiteSlot));
        int year = clock.currentYear, month = Sites.MonthOfYear(clock);

        foreach (RaceManager race in sick)
        {
            var tiles = race.jobManager.WorkedTiles.ToList();
            foreach (HealthManager.TownHealth health in race.health.Towns)
            {
                if (health.Outbreak == null || health.Outbreak.Deaths == 0) continue;
                Town town = health.Town;
                int left = 0;
                foreach (var (x, y) in tiles)
                {
                    if (race.jobManager.TownOfTile(x, y) != town || game.Land.At(x, y) is not TileStock stock) continue;
                    foreach (Site site in stock.AllSites)
                    {
                        if (site == stock.Racks) continue;
                        if (site == stock.Pasture && site.Herd.Animals > 0) continue;
                        bool ripening = site.NewSlots > 0 && site.Maturity(year, month) < 1f;
                        for (int slot = 0; slot < site.Capacity; slot++)
                        {
                            if (worked.Contains((site, slot)) || site.Rests(slot) || ripening && slot >= site.Capacity - site.NewSlots) continue;
                            if (Sites.Neglect(site, slot)) left++;
                        }
                    }
                }
                if (left == 0) continue;
                game.Ledger.Tally(nameof(ShockKind.Plague), "plots left unworked", left);
                if (health.Outbreak.LandLogged) continue;
                health.Outbreak.LandLogged = true;
                Add(game, state, clock, ShockKind.Plague, race, town.Location.x, town.Location.y,
                    $"Plague leaves the fields of {town.Name} of the {race.raceProperties.RaceName} unworked", health.Residents >= BigTown);
            }
        }
    }

    private static void Famine(GameManager game, ShockState state, RaceManager race, TimeCounter clock)
    {
        List<Town> towns = race.buildingManager.AllTowns;
        foreach (Town town in towns)
        {
            town.FamineYears = town.HungryThisYear ? town.FamineYears + 1 : 0;
            town.HungryThisYear = false;
        }
        var away = race.aliveCharacters.OnExpedition;
        foreach (Town from in towns)
        {
            if (from.FamineYears < FamineYearsToLeave) continue;
            // The best fed of the race's other settlements, the nearest of equals.
            Town to = towns.Where(t => t != from && t.FamineYears == 0)
                           .OrderByDescending(t => t.FoodState.FoodOutlook)
                           .ThenBy(t => game.Grid.Steps(from.Location.x, from.Location.y, t.Location.x, t.Location.y))
                           .FirstOrDefault();
            if (to == null) continue;
            List<LivingGroup> households = race.livingTogetherManager.LivingGroups
                .Where(g => g.Members.Count > 0 && Migration.Of(g, race) == from && !g.Members.Any(away.Contains))
                .ToList();
            if (households.Count == 0) continue;
            int leaving = Math.Max(1, (int)(households.Count * LeavingShare)), people = 0;
            for (int i = 0; i < leaving; i++)
            {
                int pick = Rng.Range(0, households.Count);
                LivingGroup group = households[pick];
                households.RemoveAt(pick);
                Migration.Move(group, from, to);
                people += group.Members.Count;
            }
            game.Ledger.Tally(nameof(ShockKind.Exodus), "families", leaving);
            game.Ledger.Tally(nameof(ShockKind.Exodus), "people", people);
            Add(game, state, clock, ShockKind.Exodus, race, from.Location.x, from.Location.y,
                $"Hunger drives {leaving} famil{(leaving == 1 ? "y" : "ies")} of the {race.raceProperties.RaceName} from {from.Name} to {to.Name}",
                people >= BigTown / 4);
        }
    }

    // ---- Raids: only the hook ----

    // The sim has contact between races but no war or hostility, so nobody is hostile yet. The war stage answers this.
    public static bool Hostile(RaceManager attacker, RaceManager other) => false;

    private static void Raids(List<RaceManager> races)
    {
        foreach (RaceManager attacker in races)
            foreach (RaceManager other in races)
                if (attacker != other && attacker.technology?.Contacts.Contains(other) == true && Hostile(attacker, other))
                    Raid(attacker, other);
    }

    // For the war stage (REAL_WORLD_PLAN.md, L6): burn up to a third of a border settlement's fields (Sites.Spoil), kill part
    // of its herds (booked out of the ledger), cut both by its walls (palisade, stone walls), and log it (ShockKind.Raid).
    // It must also call Needs.Raided for the settlement, so that it raises walls (package S3, DefenceNeed).
    private static void Raid(RaceManager attacker, RaceManager other) { }
}
