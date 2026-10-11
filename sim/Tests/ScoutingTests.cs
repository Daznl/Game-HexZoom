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
}
