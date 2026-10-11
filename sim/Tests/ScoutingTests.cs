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
                ExplorationManager.AddCircle(home.Location.x, home.Location.y, 45, exploration.accessibleBlocks.SeenBlocks, exploration.Map);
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
            ExplorationManager.AddCircle(home.Location.x, home.Location.y, 30, exploration.accessibleBlocks.SeenBlocks, exploration.Map);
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

    // ---- Reports (phase 2) ----

    [Fact]
    public void Reports_round_sizes_and_give_directions()
    {
        Assert.Equal("one", ScoutReports.Amount(1));
        Assert.Equal("a few", ScoutReports.Amount(3));
        Assert.Equal("about a dozen", ScoutReports.Amount(12));
        Assert.Equal("a great many", ScoutReports.Amount(100));
        Assert.Equal("east", ScoutReports.Direction(5, 0));
        Assert.Equal("north", ScoutReports.Direction(0, -5)); // y grows southwards
        Assert.Equal("south-west", ScoutReports.Direction(-4, 4));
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
            ExplorationManager.AddCircle(seam.Coordinate.x, seam.Coordinate.y, 4, party.Explored, gameManager.globalMap);
            ExplorationManager.AddCircle(seam.Coordinate.x, seam.Coordinate.y, 6, party.Seen, gameManager.globalMap);
            var newOre = party.Explored.Where(c => gameManager.globalMap[c].hasMainOre && !exploration.IsExplored(c.x, c.y)).ToList();
            ScoutReport report = ScoutReports.Make(race, party, new List<GenericCoordinate>(), newOre, new List<GenericCoordinate>(), new List<GenericCoordinate>(), new List<string>());
            Assert.StartsWith(newOre.Count == 1 ? "an ore seam" : $"{ScoutReports.Amount(newOre.Count)} ore seams", report.Text);
            ScoutReport.Find find = report.Finds.Single();
            Assert.Contains(newOre, c => c.x == find.X && c.y == find.Y);
            Assert.Contains($"{Distance(find.X, find.Y, home.Location.x, home.Location.y)} tiles {ScoutReports.Direction(find.X - home.Location.x, find.Y - home.Location.y)} of {home.Name}", report.Text);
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
