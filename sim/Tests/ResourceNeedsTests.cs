using System;
using System.Collections.Generic;
using System.Linq;
using RaceProgression.Compat;
using Xunit;
using static MapData;

// Settling for what is short: a race measures how short it is of ore, wood and rare stones and
// founds a settlement by a known source when its own are all worked (see
// docs/EXPLORATION_AND_SETTLEMENTS.md, "Settling for what is short").
public class ResourceNeedsTests
{
    [Fact]
    public void Shortage_follows_what_the_trades_want_and_cannot_have()
    {
        var previous = Debug.Sink;
        try
        {
            RaceManager race = World().First();
            ResourceNeeds needs = race.explorationManager.Needs;
            // Wanting nothing: no shortage.
            race.trades.ShortfallOf(race.buildingManager.StartingTown).Clear();
            needs.Month();
            Assert.True(needs.Shortage(ExploreReason.Luxury) < 0.01f);

            // Wanting far more rare stones than come in: the shortage climbs month by month.
            race.trades.ShortfallOf(race.buildingManager.StartingTown)[TradeMaterial.Luxury] = 500f;
            float last = 0f;
            for (int month = 0; month < 12; month++)
            {
                needs.Month();
                Assert.True(needs.Shortage(ExploreReason.Luxury) > last);
                last = needs.Shortage(ExploreReason.Luxury);
            }
            Assert.True(last > 0.9f, $"shortage {last}");
            // It has no rare-stone workings at all, so there is no idle source to blame.
            Assert.True(needs.Wants(ExploreReason.Luxury));

            // And it falls back once the want is met.
            race.trades.ShortfallOf(race.buildingManager.StartingTown).Clear();
            for (int month = 0; month < 12; month++) needs.Month();
            Assert.True(needs.Shortage(ExploreReason.Luxury) < 0.1f);
            Assert.False(needs.Wants(ExploreReason.Luxury));
        }
        finally { Debug.Sink = previous; }
    }

    [Fact]
    public void A_race_short_of_ore_with_its_mines_all_worked_founds_a_camp_by_another_seam()
    {
        var previous = Debug.Sink;
        try
        {
            var races = World();
            // A race with no ore on its own land (on the mainland, so another seam is in reach).
            foreach (RaceManager r in races) { r.technology.Learn("stone_tools", 0); r.technology.Learn("mining", 0); }
            RaceManager race = races.Where(r => r.explorationManager.NeedsOre())
                .OrderByDescending(r => IslandMonitor.Landmass(r.gameManager.globalMap, r.spawnPoint.x, r.spawnPoint.y).Count).First();
            var exploration = race.explorationManager;
            var map = race.gameManager.globalMap;
            race.buildingManager.StartingTown.Store.Wood = 1000;
            // Founding takes a race of some size (ExplorationManager.MinPeopleToFound).
            while (race.aliveCharacters.Characters.Count < ExplorationManager.MinPeopleToFound)
                race.characterFunctions.SpawnInitialCharacters(race, race.timeCounter);

            // First, no ore at all: it founds a mining camp by the nearest seam (as before).
            var seams = map.Values.Where(b => b.hasMainOre)
                .OrderBy(b => Math.Abs(b.Coordinate.x - race.spawnPoint.x) + Math.Abs(b.Coordinate.y - race.spawnPoint.y)).ToList();
            exploration.ExploreAround(seams[0].Coordinate.x, seams[0].Coordinate.y, 4);
            Assert.Equal(ExploreReason.Ore, exploration.WhyFound());
            exploration.HandleExpansion(race);
            // It surveys the site first, when it doesn't know all the land round it.
            for (int day = 0; exploration.Survey != null && day < 1000; day++) exploration.expeditionManager.UpdateExpeditions(race);
            exploration.HandleExpansion(race);
            var founding = race.buildingManager.Foundings.Single();
            race.buildingManager.CompleteTownConstruction(race, founding);
            exploration.constructingNewTown = false;
            var oreJobs = race.jobManager.Jobs.Where(j => ResourceNeeds.IsSource(ExploreReason.Ore, j.ResourceType) && JobManager.IsOpen(j, race)).ToList();
            Assert.NotEmpty(oreJobs);

            // Another seam is known, well away from the camp, and the smiths want far more ore.
            Town camp = founding.town;
            var other = seams.FirstOrDefault(s => race.buildingManager.AllTowns.All(t =>
                Math.Abs(t.Location.x - s.Coordinate.x) + Math.Abs(t.Location.y - s.Coordinate.y) > JobManager.Reach(race) + ExplorationManager.ResourceReach + ExplorationManager.MinTownSpacing)
                && Math.Abs(camp.Location.x - s.Coordinate.x) + Math.Abs(camp.Location.y - s.Coordinate.y) <= ExplorationManager.MaxSettleDistance);
            Assert.NotNull(other);
            exploration.ExploreAround(other.Coordinate.x, other.Coordinate.y, 4);
            for (int month = 0; month < 12; month++)
            {
                foreach (Town town in race.buildingManager.AllTowns) race.trades.ShortfallOf(town)[TradeMaterial.Ore] = 500f; // the smiths in every settlement
                exploration.Needs.Month();
            }
            Assert.True(exploration.Needs.Shortage(ExploreReason.Ore) > 0.9f);
            Assert.False(exploration.Needs.Missing(ExploreReason.Ore));

            // While its own mines stand empty it is short of hands, not land: no new camp for ore.
            Assert.False(exploration.Needs.Wants(ExploreReason.Ore));
            Assert.NotEqual(ExploreReason.Ore, exploration.WhyFound());

            // With every mine worked, it settles by the other seam.
            var miner = new Character(race, null, null, race.timeCounter);
            foreach (Job job in oreJobs) job.AssignedCharacter = miner;
            foreach (Town town in race.buildingManager.AllTowns) race.trades.ShortfallOf(town)[TradeMaterial.Ore] = 500f; // the smiths in every settlement
            exploration.Needs.Month();
            Assert.True(exploration.Needs.Wants(ExploreReason.Ore));
            camp.FoundedYear = -10; // long enough ago
            Assert.Equal(ExploreReason.Ore, exploration.WhyFound());
            var site = exploration.ResourceSite(ExploreReason.Ore);
            Assert.True(map.Values.Where(b => b.hasMainOre && race.jobManager.IsFree(race, b.Coordinate.x, b.Coordinate.y))
                .Any(b => Math.Abs(b.Coordinate.x - site.x) + Math.Abs(b.Coordinate.y - site.y) <= ExplorationManager.ResourceReach));
            foreach (Job job in oreJobs) job.AssignedCharacter = null;
        }
        finally { Debug.Sink = previous; }
    }

    private static List<RaceManager> World()
    {
        Rng.InitState(1);
        Debug.Sink = (level, message) => { };
        var gameManager = TestWorld.LoadedGameManager();
        var races = new RaceSystem(gameManager, new TimeCounter());
        races.CreateRaces.CreateRacesStart();
        return races.RaceDataHolder.raceManagersList.Where(r => r.jobManager?.Jobs != null).ToList();
    }
}
