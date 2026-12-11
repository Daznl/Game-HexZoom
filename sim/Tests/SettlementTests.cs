using System;
using System.Collections.Generic;
using System.Linq;
using RaceProgression.Compat;
using Xunit;
using static MapData;

// Settlement tiers, overcrowding, the known map, scouts and founding settlements
// (see docs/EXPLORATION_AND_SETTLEMENTS.md).
public class SettlementTests
{
    private const double Frame = 1.0 / 60;

    // ---- Tiers and overcrowding ----

    [Fact]
    public void Overcrowding_drawbacks_start_at_the_comfortable_size_and_grow_steeply()
    {
        Assert.Equal(0f, Settlements.FoodLoss(1f));
        Assert.Equal(0.1f, Settlements.FoodLoss(1.5f), 3);
        Assert.Equal(0.25f, Settlements.FoodLoss(2f), 3);
        Assert.Equal(0.5f, Settlements.FoodLoss(3f), 3);
        Assert.Equal(0.25f, Settlements.BirthLoss(2f), 3);
        Assert.Equal(1f, Settlements.AccidentFactor(0.5f));
        Assert.Equal(1.5f, Settlements.AccidentFactor(2f), 3);
        Assert.Equal(2.5f, Settlements.AccidentFactor(3f), 3);
        Assert.Equal(2f, Settlements.IllnessFactor(2f), 3);
        // No cap on size, but the drawbacks keep growing (food never quite to nothing).
        Assert.True(Settlements.FoodLoss(5f) > Settlements.FoodLoss(3f));
        Assert.True(Settlements.FoodLoss(100f) < 1f);
    }

    [Fact]
    public void A_settlement_rises_only_with_the_people_and_the_technology()
    {
        Func<SettlementTier, bool> knowsAll = _ => true;
        Func<SettlementTier, bool> knowsNothing = t => t.Tech == null && t.Level != 5;
        Assert.Equal(1, Settlements.RiseTo(1, 29, knowsAll));
        Assert.Equal(2, Settlements.RiseTo(1, 30, knowsAll));
        Assert.Equal(1, Settlements.RiseTo(1, 500, knowsNothing));    // no Kinship & Clans: still a camp
        Assert.Equal(4, Settlements.RiseTo(1, 300, knowsAll));        // straight up to a city
        Assert.Equal(5, Settlements.RiseTo(2, 5000, knowsAll));
        Assert.Equal(3, Settlements.RiseTo(3, 10, knowsAll));         // never drops here (that takes years)

        // Kinship & Clans lets a camp become a village; Chiefdom a town.
        Assert.Equal("kinship", Settlements.Tiers[1].Tech);
        Assert.Equal("chiefdom", Settlements.Tiers[2].Tech);
        Assert.Equal(new[] { 40, 120, 400, 1200, 3000 }, Settlements.Tiers.Select(t => t.Comfortable));
    }

    // ---- In the real world (seed 1) ----

    private static (GameManager, TimeCounter, List<RaceManager>) World()
    {
        Rng.InitState(1);
        Debug.Sink = (level, message) => { };
        var gameManager = TestWorld.LoadedGameManager();
        var clock = new TimeCounter();
        var races = new RaceSystem(gameManager, clock);
        races.CreateRaces.CreateRacesStart();
        return (gameManager, clock, races.RaceDataHolder.raceManagersList.Where(r => r.jobManager?.Jobs != null).ToList());
    }

    private static RaceManager Race(List<RaceManager> races, string name) => races.First(r => r.raceProperties.RaceName == name);

    // The tile a gathering job is on, from its name ("Gathering 3 food at (x, y)").
    private static (int, int) TileOf(Job job)
    {
        var at = job.JobName.Substring(job.JobName.LastIndexOf("(") + 1).TrimEnd(')').Split(',').Select(s => int.Parse(s.Trim())).ToArray();
        return (at[0], at[1]);
    }

    [Fact]
    public void Races_start_knowing_the_land_around_them_and_work_only_that()
    {
        var previous = Debug.Sink;
        try
        {
            var (gameManager, _, races) = World();
            foreach (RaceManager race in races)
            {
                var known = race.explorationManager;
                var spawn = race.spawnPoint;
                Assert.True(known.IsExplored(spawn.x + ExplorationManager.StartExplored, spawn.y), race.raceProperties.RaceName);
                Assert.False(known.IsExplored(spawn.x + 20, spawn.y + 20), race.raceProperties.RaceName + " knows far-off land");
                Assert.All(race.jobManager.Jobs, j =>
                {
                    var at = j.JobName.Substring(j.JobName.LastIndexOf("(") + 1).TrimEnd(')').Split(',').Select(s => int.Parse(s.Trim())).ToArray();
                    Assert.True(known.IsExplored(at[0], at[1]));
                });
            }
        }
        finally { Debug.Sink = previous; }
    }

    // Pellanor has no ore by its spawn but knows Mining. With nothing in sight it scouts towards
    // high ground; once ore is known it founds a mining camp beside it, outside its home land.
    [Fact]
    public void A_race_short_of_ore_scouts_for_it_and_founds_a_mining_camp_beside_it()
    {
        var previous = Debug.Sink;
        try
        {
            var (gameManager, _, races) = World();
            // A race with no ore on its own land.
            foreach (RaceManager r in races) { r.technology.Learn("stone_tools", 0); r.technology.Learn("mining", 0); }
            RaceManager pellanor = races.First(r => r.explorationManager.NeedsOre());
            var exploration = pellanor.explorationManager;

            // If there is high ground in sight within reach, that is where they go.
            Town home = pellanor.buildingManager.StartingTown;
            var target = exploration.PickTarget(ExploreReason.Ore, home);
            Assert.NotNull(target);
            int range = ExpeditionManager.Range(pellanor.technology);
            bool hillsInSight = exploration.accessibleBlocks.SeenBlocks
                .Where(c => !exploration.accessibleBlocks.ExploredBlocks.Contains(c))
                .Where(c => Math.Abs(c.x - home.Location.x) + Math.Abs(c.y - home.Location.y) <= range)
                .Any(c => ExpeditionManager.IsHigh(exploration.BlockAt(c.x, c.y)));
            Block aimed = exploration.BlockAt(target.Value.x, target.Value.y);
            if (hillsInSight) Assert.True(ExpeditionManager.IsHigh(aimed), $"scouts for ore head for {aimed.blockType}");

            // Scouts come back with news of a seam: the race wants a camp there.
            var seam = gameManager.globalMap.Values.Where(b => b.hasMainOre)
                .OrderBy(b => Math.Abs(b.Coordinate.x - pellanor.spawnPoint.x) + Math.Abs(b.Coordinate.y - pellanor.spawnPoint.y)).First();
            exploration.ExploreAround(seam.Coordinate.x, seam.Coordinate.y, 4);
            Assert.Equal(ExploreReason.Ore, exploration.WhyFound());
            var site = exploration.ResourceSite(ExploreReason.Ore);
            Assert.NotNull(site);
            Assert.Contains(gameManager.globalMap.Values, b => b.hasMainOre && exploration.IsExplored(b.Coordinate.x, b.Coordinate.y)
                && Math.Abs(site.x - b.Coordinate.x) + Math.Abs(site.y - b.Coordinate.y) <= ExplorationManager.ResourceReach);

            // Founding it brings mining jobs.
            pellanor.buildingManager.StartingTown.Store.Wood = 1000;
            exploration.HandleExpansion(pellanor);
            // It surveys the site first, when it doesn't know all the land round it (ScoutingTests).
            for (int day = 0; exploration.Survey != null && day < 1000; day++) exploration.expeditionManager.UpdateExpeditions(pellanor);
            exploration.HandleExpansion(pellanor);
            var founding = pellanor.buildingManager.StartingTown.townConstructionInProgress.Single();
            Assert.Equal("ore", founding.town.FoundedFor);
            // It says why: no ore at all, and the seam it settled by.
            string story = founding.town.FoundingStory;
            Assert.StartsWith("For ore, Y", story);
            Assert.Contains($"had no ore at all", story);
            Assert.Contains("known ore tile", story);
            Assert.Contains($"from {pellanor.buildingManager.StartingTown.Name}", story);
            Assert.NotNull(pellanor.buildingManager.StartingTown.FoundingStory);
            pellanor.buildingManager.CompleteTownConstruction(pellanor, founding);
            Assert.Contains(pellanor.jobManager.Jobs, j => j.ResourceType == GameResource.MainOre);
            Assert.False(exploration.NeedsOre());
        }
        finally { Debug.Sink = previous; }
    }

    [Fact]
    public void A_race_on_an_islet_without_boats_sends_no_scouts()
    {
        var previous = Debug.Sink;
        try
        {
            var (gameManager, _, races) = World();
            // The race on the smallest landmass, once it knows all of it.
            var map = gameManager.globalMap;
            RaceManager islanders = races.Where(r => r.spawnPoint != null)
                .OrderBy(r => IslandMonitor.Landmass(map, r.spawnPoint.x, r.spawnPoint.y).Count).First();
            foreach (var (x, y) in IslandMonitor.Landmass(map, islanders.spawnPoint.x, islanders.spawnPoint.y))
                islanders.explorationManager.ExploreAround(x, y, 0);
            Assert.Null(islanders.explorationManager.PickTarget(ExploreReason.Curiosity, islanders.buildingManager.StartingTown));
        }
        finally { Debug.Sink = previous; }
    }

    // Scouts walk out and back; what they saw joins the map only when they get home. Reaching
    // another race's settlement is how races meet.
    [Fact]
    public void Scouts_bring_their_news_home_and_meet_other_races()
    {
        var previous = Debug.Sink;
        try
        {
            var (_, clock, races) = World();
            RaceManager pellanor = Race(races, "Pellanor");
            RaceManager dalia = Race(races, "Dalia");
            clock.Update(true, Frame);
            while (pellanor.aliveCharacters.Workers.Count < 4) clock.Update(false, Frame);

            var exploration = pellanor.explorationManager;
            int knownBefore = exploration.accessibleBlocks.ExploredBlocks.Count;
            Town home = pellanor.buildingManager.StartingTown;
            var target = exploration.PickTarget(ExploreReason.Curiosity, home);
            Assert.NotNull(target);
            var party = exploration.expeditionManager.Send(pellanor, ExploreReason.Curiosity, home, target.Value, 2);
            Assert.NotNull(party);
            Assert.All(party.Members, m => Assert.Contains(m, pellanor.aliveCharacters.OnExpedition));

            int sent = exploration.ExpeditionsSent;
            int days = 0;
            while (exploration.expeditionManager.expeditions.Contains(party) && days++ < 1000)
            {
                exploration.expeditionManager.UpdateExpeditions(pellanor);
                if (exploration.expeditionManager.expeditions.Contains(party))
                    Assert.Equal(knownBefore, exploration.accessibleBlocks.ExploredBlocks.Count);
            }
            Assert.True(days < 1000, "the scouts never came home");
            Assert.Equal(sent + 1, exploration.ExpeditionsSent);
            // (Where the party could go depends on where the race started; the century test checks
            // that scouting opens up new land.)
            if (party.Members.Count > 0) Assert.Subset(exploration.accessibleBlocks.ExploredBlocks, party.Explored);
            Assert.All(party.Members, m => Assert.DoesNotContain(m, pellanor.aliveCharacters.OnExpedition));

            // A party at Dalia's capital meets Dalia on the spot.
            Assert.DoesNotContain(dalia, pellanor.technology.Contacts);
            var visit = new Expedition { X = dalia.buildingManager.StartingTown.Location.x + 2, Y = dalia.buildingManager.StartingTown.Location.y };
            exploration.expeditionManager.MeetOthers(pellanor, visit);
            Assert.Contains(dalia, pellanor.technology.Contacts);
            Assert.Contains(pellanor, dalia.technology.Contacts);
        }
        finally { Debug.Sink = previous; }
    }

    // Over a few generations: races found settlements only on land they explored, settlements
    // rise with population and technology, and races meet only through their scouts.
    [Trait("Category", "Simulation")]
    [Fact]
    public void Over_a_century_races_explore_found_settlements_and_meet()
    {
        var previous = Debug.Sink;
        try
        {
            var (_, clock, races) = World();
            var knownAtStart = races.ToDictionary(r => r, r => r.explorationManager.accessibleBlocks.ExploredBlocks.Count);
            clock.Update(true, Frame);
            while (clock.totalDays < 140 * clock.daysInYear) clock.Update(false, Frame);

            // Scouts open up new land.
            Assert.Contains(races, r => r.explorationManager.accessibleBlocks.ExploredBlocks.Count > knownAtStart[r] + 50);

            Assert.Contains(races, r => r.buildingManager.AllTowns.Count > 1);
            Assert.Contains(races, r => r.buildingManager.AllTowns.Any(t => t.TownLevel >= 3));
            Assert.Contains(races, r => r.technology.Contacts.Count > 0);
            Assert.Contains(races, r => r.explorationManager.ExpeditionsSent > 0);
            foreach (RaceManager race in races)
            {
                foreach (Town town in race.buildingManager.AllTowns)
                {
                    Assert.True(race.explorationManager.IsExplored(town.Location.x, town.Location.y), $"{town.Name} on unexplored land");
                    if (town.TownLevel >= 2) Assert.True(race.technology.Knows("kinship"), $"{town.Name} a village without Kinship");
                    if (town.TownLevel >= 3) Assert.True(race.technology.Knows("chiefdom"), $"{town.Name} a town without Chiefdom");
                }
                // Scouting never bleeds a race: never more scouts lost than trips sent.
                Assert.True(race.DeathsByCause.GetValueOrDefault(DeathCause.Expedition) <= race.explorationManager.ExpeditionsSent,
                    $"{race.raceProperties.RaceName} lost {race.DeathsByCause.GetValueOrDefault(DeathCause.Expedition)} scouts in {race.explorationManager.ExpeditionsSent} trips");
            }
            // And over all races, about one scout lost in three trips. A whole party lost is one roll
            // that kills them all, so a small race can lose several in a row (Elsie, seed 1: 4 parties).
            int lost = races.Sum(r => r.DeathsByCause.GetValueOrDefault(DeathCause.Expedition));
            int sent = races.Sum(r => r.explorationManager.ExpeditionsSent);
            Assert.True(lost <= races.Count + sent / 3, $"{lost} scouts lost in {sent} trips");

            // No tile is worked by two races, and nobody farms another race's settlement.
            var owner = new Dictionary<(int, int), RaceManager>();
            foreach (RaceManager race in races)
            {
                foreach (var at in race.jobManager.Jobs.Where(j => j.JobName.StartsWith("Gathering")).Select(TileOf).Distinct())
                {
                    Assert.False(owner.TryGetValue(at, out RaceManager other),
                        $"{at} worked by {race.raceProperties.RaceName} and {other?.raceProperties.RaceName}");
                    owner[at] = race;
                }
            }
            foreach (RaceManager race in races)
                foreach (Town town in race.buildingManager.AllTowns)
                    Assert.True(!owner.TryGetValue((town.Location.x, town.Location.y), out RaceManager farmer) || farmer == race,
                        $"{town.Name} farmed by {farmer?.raceProperties.RaceName}");
        }
        finally { Debug.Sink = previous; }
    }
}
