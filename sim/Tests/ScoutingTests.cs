using System;
using System.Collections.Generic;
using System.Linq;
using RaceProgression.Compat;
using Xunit;
using static MapData;

// Scouting (see docs/EXPLORATION_AND_SETTLEMENTS.md, "Scouts", and docs/SCOUTING_PLAN.md): where
// trips aim, reports, surveys before founding, supplies and seasons, what scouts learn of others.
public class ScoutingTests
{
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

    private static int Distance(int ax, int ay, int bx, int by) => Math.Abs(ax - bx) + Math.Abs(ay - by);

    // Trips for a need aim only at land the race could settle or work: within MaxSettleDistance
    // (plus ResourceReach for a source) of one of its settlements. Curiosity may go further.
    [Fact]
    public void Need_trips_aim_at_land_the_race_could_use()
    {
        var previous = Debug.Sink;
        try
        {
            var (_, _, races) = World();
            foreach (RaceManager race in races)
            {
                race.technology.Learn("horseback_riding", 0); // a 30-tile range, as far as settling
                var exploration = race.explorationManager;
                Town home = race.buildingManager.StartingTown;
                // Let the race see a wide ring of land it hasn't explored, some of it too far to use.
                ExplorationManager.AddCircle(race.Grid, home.Location.x, home.Location.y, 45, exploration.accessibleBlocks.SeenBlocks);
                foreach (ExploreReason reason in new[] { ExploreReason.Ore, ExploreReason.Wood, ExploreReason.Land })
                {
                    for (int i = 0; i < 5; i++)
                    {
                        var target = exploration.PickTarget(reason, home);
                        if (target == null || exploration.LastPickWasVoyage) continue;
                        int limit = ExplorationManager.MaxSettleDistance + (reason == ExploreReason.Land ? 0 : ExplorationManager.ResourceReach);
                        Assert.True(race.buildingManager.AllTowns.Any(t => Distance(t.Location.x, t.Location.y, target.Value.x, target.Value.y) <= limit),
                            $"{race.raceProperties.RaceName} scouts for {reason} aim at {target}, too far to use");
                    }
                }
            }
        }
        finally { Debug.Sink = previous; }
    }

    // Of two equally good places, need trips take the nearer; curiosity the further.
    [Fact]
    public void Need_trips_scout_nearby_land_first()
    {
        var previous = Debug.Sink;
        try
        {
            var (_, _, races) = World();
            RaceManager race = races.First();
            race.technology.Learn("horseback_riding", 0);
            var exploration = race.explorationManager;
            Town home = race.buildingManager.StartingTown;
            ExplorationManager.AddCircle(race.Grid, home.Location.x, home.Location.y, 30, exploration.accessibleBlocks.SeenBlocks);
            double need = Enumerable.Range(0, 20).Select(_ => exploration.PickTarget(ExploreReason.Land, home))
                .Where(t => t != null && !exploration.LastPickWasVoyage).Average(t => Distance(t.Value.x, t.Value.y, home.Location.x, home.Location.y));
            double curious = Enumerable.Range(0, 20).Select(_ => exploration.PickTarget(ExploreReason.Curiosity, home))
                .Where(t => t != null && !exploration.LastPickWasVoyage).Average(t => Distance(t.Value.x, t.Value.y, home.Location.x, home.Location.y));
            Assert.True(need < curious, $"need trips aim {need:0.0} tiles out, curiosity {curious:0.0}");
            Assert.True(need < 15, $"need trips aim {need:0.0} tiles out with land in sight next door");
        }
        finally { Debug.Sink = previous; }
    }

    // ---- Surveys before founding (phase 3) ----

    // A race that means to found at a site it hasn't fully explored sends a survey party there
    // first (urgent needs too: the owner's choice), then founds at the best site on what it now
    // knows; the founding note says what it was chosen over and when the survey was.
    [Fact]
    public void A_race_surveys_a_site_before_founding_there()
    {
        var previous = Debug.Sink;
        try
        {
            var (gameManager, clock, races) = World();
            foreach (RaceManager r in races) { r.technology.Learn("stone_tools", 0); r.technology.Learn("mining", 0); }
            RaceManager race = races.First(r => r.explorationManager.NeedsOre());
            clock.Update(true, 1.0 / 60);
            while (race.aliveCharacters.Workers.Count < ExplorationManager.MinWorkersToSurvey) clock.Update(false, 1.0 / 60);
            var exploration = race.explorationManager;
            Town home = race.buildingManager.StartingTown;
            Block seam = gameManager.globalMap.Values.Where(b => b.hasMainOre && !exploration.IsExplored(b.Coordinate.x, b.Coordinate.y))
                .OrderBy(b => Distance(b.Coordinate.x, b.Coordinate.y, home.Location.x, home.Location.y)).First();
            // Only the seam's own tile and its neighbours are known: the land round it isn't.
            exploration.ExploreAround(seam.Coordinate.x, seam.Coordinate.y, 1);
            home.Store.Wood = 1000;
            var site = exploration.ResourceSite(ExploreReason.Ore);
            Assert.NotNull(site);
            Assert.False(exploration.FullyExplored(site));

            exploration.HandleExpansion(race);
            Expedition survey = exploration.Survey;
            Assert.NotNull(survey);
            Assert.True(survey.Survey);
            Assert.Empty(home.townConstructionInProgress);
            exploration.HandleExpansion(race); // waits for it
            Assert.Empty(home.townConstructionInProgress);

            int known = exploration.accessibleBlocks.ExploredBlocks.Count;
            for (int day = 0; exploration.Survey != null && day < 1000; day++) exploration.expeditionManager.UpdateExpeditions(race);
            Assert.Null(exploration.Survey);
            Assert.True(exploration.accessibleBlocks.ExploredBlocks.Count > known, "the survey explored nothing");
            Assert.Contains("survey", exploration.Reports.Last().Short);

            exploration.HandleExpansion(race);
            var founding = race.buildingManager.AllTowns.SelectMany(t => t.townConstructionInProgress).Single();
            Assert.Equal("ore", founding.town.FoundedFor);
            Assert.Contains($"after a survey in Y{clock.currentYear}", founding.town.FoundingStory);
        }
        finally { Debug.Sink = previous; }
    }

    // ---- Supplies, ground, season (phase 4) ----

    // A party packs food for the trip it plans, as far as its settlement's store allows; one
    // from an empty store turns back far sooner than one from a full store.
    [Fact]
    public void Supplies_set_how_far_a_party_goes()
    {
        var previous = Debug.Sink;
        try
        {
            var (_, clock, races) = World();
            RaceManager race = races.First();
            clock.Update(true, 1.0 / 60);
            while (race.aliveCharacters.Workers.Count < 6) clock.Update(false, 1.0 / 60);
            Town home = race.buildingManager.StartingTown;
            int range = ExpeditionManager.Range(race.technology);

            home.Store.Food = 100000;
            float full = ExpeditionManager.Pack(race, home, range, false, 2);
            Assert.True(full >= 2 * range * 2, $"a full store packs {full} scout-days for {range} tiles out");
            home.Store.Food = 20;
            Assert.True(ExpeditionManager.Pack(race, home, range, false, 2) <= 20 * ExpeditionManager.MaxStoreShare + 0.01f);

            int Furthest(int food)
            {
                home.Store.Food = food;
                var exploration = race.explorationManager;
                var target = (home.Location.x + range, home.Location.y);
                var party = exploration.expeditionManager.Send(race, ExploreReason.Curiosity, home, target, 2);
                Assert.NotNull(party);
                int furthest = 0;
                for (int day = 0; exploration.expeditionManager.expeditions.Contains(party) && day < 1000; day++)
                {
                    exploration.expeditionManager.UpdateExpeditions(race);
                    furthest = Math.Max(furthest, party.Path.Count);
                }
                return furthest;
            }
            int rich = Furthest(100000), poor = Furthest(10);
            Assert.True(poor < rich, $"a hungry settlement's scouts went {poor} tiles, a fed one's {rich}");
        }
        finally { Debug.Sink = previous; }
    }

    [Fact]
    public void Rough_ground_eats_supplies_and_scouts_get_lost_without_trails()
    {
        var mountain = new Block { blockType = Blocktype.Mountain };
        var plain = new Block { blockType = Blocktype.Land };
        Assert.True(ExpeditionManager.GroundHunger(mountain) > ExpeditionManager.GroundHunger(plain));
        Assert.Equal(1f, ExpeditionManager.GroundHunger(plain));
        Assert.True(ExpeditionManager.CanGetLost(mountain, null));
        Assert.False(ExpeditionManager.CanGetLost(plain, null));
        var previous = Debug.Sink;
        try
        {
            var tech = World().Item3.First().technology;
            tech.Learn("trails", 0);
            Assert.False(ExpeditionManager.CanGetLost(mountain, tech));
        }
        finally { Debug.Sink = previous; }
    }

    // Winter trips set out with a shorter range.
    [Fact]
    public void Winter_trips_are_shorter()
    {
        var previous = Debug.Sink;
        try
        {
            var (_, clock, races) = World();
            RaceManager race = races.First();
            clock.Update(true, 1.0 / 60);
            while (race.aliveCharacters.Workers.Count < 4) clock.Update(false, 1.0 / 60);
            Town home = race.buildingManager.StartingTown;
            home.Store.Food = 100000;
            // Run to winter, then to spring, sending a party in each.
            while (!ExpeditionManager.IsWinter(race)) clock.Update(false, 1.0 / 60);
            var em = race.explorationManager.expeditionManager;
            var winter = em.Send(race, ExploreReason.Curiosity, home, (home.Location.x + 5, home.Location.y), 1);
            while (ExpeditionManager.IsWinter(race)) clock.Update(false, 1.0 / 60);
            var spring = em.Send(race, ExploreReason.Curiosity, home, (home.Location.x + 5, home.Location.y), 1);
            Assert.True(winter.Winter);
            Assert.False(spring.Winter);
            Assert.True(winter.MaxSteps < spring.MaxSteps, $"winter {winter.MaxSteps} tiles, spring {spring.MaxSteps}");
        }
        finally { Debug.Sink = previous; }
    }

    // ---- Knowing other races (phase 5) ----

    [Fact]
    public void Scouts_remember_the_settlements_of_other_races_they_see()
    {
        Assert.Equal("a handful of people", Sightings.RoughPeople(6));
        Assert.Equal("a few dozen people", Sightings.RoughPeople(30));
        Assert.Equal("about 300 people", Sightings.RoughPeople(284));
        Assert.Equal("about 2,000 people", Sightings.RoughPeople(2140));

        var previous = Debug.Sink;
        try
        {
            var (_, clock, races) = World();
            clock.Update(true, 1.0 / 60);
            while (races.Count(r => r.hasSpawnedInitialCharacters) < 2) clock.Update(false, 1.0 / 60);
            var spawned = races.Where(r => r.hasSpawnedInitialCharacters).ToList();
            RaceManager pellanor = spawned[0], dalia = spawned[1];
            Town theirs = dalia.buildingManager.StartingTown;
            var exploration = pellanor.explorationManager;
            Assert.Empty(exploration.KnownSettlements);

            // A party that passes within sight of Dalia's capital remembers it once home.
            var seen = Sightings.InSight(pellanor, theirs.Location.x + 2, theirs.Location.y, 3).ToList();
            Sighting sighting = Assert.Single(seen, s => s.Town == theirs);
            Assert.Equal(dalia, sighting.Race);
            Assert.Equal("camp", sighting.Size);
            exploration.Remember(sighting);
            Assert.Equal(sighting, exploration.KnownSettlements[theirs]);
            Assert.Contains($"{theirs.Name}, a camp of", sighting.Describe(clock.currentYear));

            // An older sighting doesn't replace a newer one; a newer one does.
            exploration.Remember(new Sighting { Race = dalia, Town = theirs, Name = theirs.Name, Size = "camp", People = 5, Year = sighting.Year - 1 });
            Assert.Equal(sighting, exploration.KnownSettlements[theirs]);
            var later = new Sighting { Race = dalia, Town = theirs, Name = theirs.Name, Size = "village", People = 80, Year = sighting.Year + 30 };
            exploration.Remember(later);
            Assert.Equal("village", exploration.KnownSettlements[theirs].Size);
            Assert.Contains("long ago", later.Describe(later.Year + Sightings.OldYears));
            Assert.Single(Sightings.ByRace(exploration.KnownSettlements));
        }
        finally { Debug.Sink = previous; }
    }

    // ---- Reports (phase 2) ----

    [Fact]
    public void Reports_round_sizes_and_give_directions()
    {
        Assert.Equal("one", ScoutReports.Amount(1));
        Assert.Equal("a few", ScoutReports.Amount(3));
        Assert.Equal("about a dozen", ScoutReports.Amount(12));
        Assert.Equal("a great many", ScoutReports.Amount(100));
        Assert.Equal("east", SquareGrid.Unbounded.Compass(0, 0, 5, 0));
        Assert.Equal("north", SquareGrid.Unbounded.Compass(0, 0, 0, -5)); // y grows southwards
        Assert.Equal("south-west", SquareGrid.Unbounded.Compass(0, 0, -4, 4));
    }

    // A forest shows from afar: a race that has only seen it (not walked it) knows where wood
    // is and can found by it. Ore needs a scout on the spot.
    [Fact]
    public void A_forest_is_known_from_afar_but_ore_is_not()
    {
        var previous = Debug.Sink;
        try
        {
            var (gameManager, _, races) = World();
            RaceManager race = races.First();
            var exploration = race.explorationManager;
            Town home = race.buildingManager.StartingTown;
            Block forest = gameManager.globalMap.Values
                .Where(b => ResourceNeeds.Has(ExploreReason.Wood, b) && !exploration.accessibleBlocks.SeenBlocks.Contains(b.Coordinate))
                .OrderBy(b => Distance(b.Coordinate.x, b.Coordinate.y, home.Location.x, home.Location.y)).First();
            exploration.accessibleBlocks.SeenBlocks.Add(forest.Coordinate);
            Assert.Contains(forest.Coordinate, exploration.KnownFor(ExploreReason.Wood));
            Assert.DoesNotContain(forest.Coordinate, exploration.KnownFor(ExploreReason.Ore));
        }
        finally { Debug.Sink = previous; }
    }

    // Scouts come home with a report in words; the race keeps it, the event log has it, and a
    // settlement founded on what they found cites it.
    [Fact]
    public void Scouts_file_a_report_and_a_founding_cites_it()
    {
        var previous = Debug.Sink;
        try
        {
            var (gameManager, _, races) = World();
            foreach (RaceManager r in races) { r.technology.Learn("stone_tools", 0); r.technology.Learn("mining", 0); }
            RaceManager race = races.First(r => r.explorationManager.NeedsOre());
            var exploration = race.explorationManager;
            Town home = race.buildingManager.StartingTown;
            Block seam = gameManager.globalMap.Values.Where(b => b.hasMainOre && !exploration.IsExplored(b.Coordinate.x, b.Coordinate.y))
                .OrderBy(b => Distance(b.Coordinate.x, b.Coordinate.y, home.Location.x, home.Location.y)).First();

            // A party that walked round the seam, just home.
            var party = new Expedition { Goal = ExploreReason.Ore, Home = home, X = home.Location.x, Y = home.Location.y,
                                         TargetX = seam.Coordinate.x, TargetY = seam.Coordinate.y, StartYear = 3 };
            ExplorationManager.AddCircle(gameManager.Grid, seam.Coordinate.x, seam.Coordinate.y, 4, party.Explored);
            ExplorationManager.AddCircle(gameManager.Grid, seam.Coordinate.x, seam.Coordinate.y, 6, party.Seen);
            var newOre = party.Explored.Where(c => gameManager.globalMap[c].hasMainOre && !exploration.IsExplored(c.x, c.y)).ToList();
            ScoutReport report = ScoutReports.Make(race, party, new List<GenericCoordinate>(), newOre, new List<GenericCoordinate>(), new List<GenericCoordinate>(), new List<string>());
            Assert.StartsWith(newOre.Count == 1 ? "an ore seam" : $"{ScoutReports.Amount(newOre.Count)} ore seams", report.Text);
            ScoutReport.Find find = report.Finds.Single();
            Assert.Contains(newOre, c => c.x == find.X && c.y == find.Y);
            Assert.Contains($"{Distance(find.X, find.Y, home.Location.x, home.Location.y)} tiles {gameManager.Grid.Compass(home.Location.x, home.Location.y, find.X, find.Y)} of {home.Name}", report.Text);
            Assert.StartsWith("Y3 ore ", report.Short);

            exploration.AddReport(report);
            exploration.accessibleBlocks.ExploredBlocks.UnionWith(party.Explored);
            Assert.Equal(ExploreReason.Ore, exploration.WhyFound());
            string story = exploration.FoundingStory(ExploreReason.Ore, exploration.ResourceSite(ExploreReason.Ore));
            Assert.Contains($"Scouts reported {report.Finds[0].Text} in Y3.", story);

            // A trip that finds nothing says so.
            var empty = ScoutReports.Make(race, new Expedition { Goal = ExploreReason.Wood, Home = home, TargetX = home.Location.x + 10, TargetY = home.Location.y },
                new List<GenericCoordinate>(), new List<GenericCoordinate>(), new List<GenericCoordinate>(), new List<GenericCoordinate>(), new List<string>());
            Assert.Equal("no wood to the east", empty.Text);
            Assert.Contains("no wood", empty.Short);
        }
        finally { Debug.Sink = previous; }
    }
}
