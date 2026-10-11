using System;
using System.Collections.Generic;
using System.Linq;
using RaceProgression.Compat;
using Xunit;
using static MapData;

// Boats, docks and voyages of discovery (see docs/EXPLORATION_AND_SETTLEMENTS.md, "Scouts").
public class SailingTests
{
    private static (GameManager gameManager, RaceManager islanders) Island()
    {
        Rng.InitState(1);
        var previous = Debug.Sink;
        Debug.Sink = (level, message) => { };
        try
        {
            var gameManager = TestWorld.LoadedGameManager();
            var races = new RaceSystem(gameManager, new TimeCounter());
            races.CreateRaces.CreateRacesStart();
            var map = gameManager.globalMap;
            // The race on the smallest landmass, once it knows all of it.
            RaceManager islanders = races.RaceDataHolder.raceManagersList.Where(r => r.jobManager?.Jobs != null)
                .OrderBy(r => IslandMonitor.Landmass(map, r.spawnPoint.x, r.spawnPoint.y).Count).First();
            foreach (var (x, y) in IslandMonitor.Landmass(map, islanders.spawnPoint.x, islanders.spawnPoint.y))
                islanders.explorationManager.ExploreAround(x, y, 0);
            return (gameManager, islanders);
        }
        finally { Debug.Sink = previous; }
    }

    [Fact]
    public void Fishing_peoples_learn_sailing_from_their_boats()
    {
        TechnologyDefinition sailing = TechnologyTree.Standard.Get("sailing");
        Assert.Contains("rafts", sailing.Requires);
        Assert.Contains("fishing", sailing.Requires);
        Assert.DoesNotContain("weaving", sailing.Requires);
        Assert.Contains(TechActivity.Fish, sailing.LearnedBy.Keys);
        Assert.Contains(TechActivity.Fish, TechnologyTree.Standard.Get("rafts").LearnedBy.Keys);
    }

    [Fact]
    public void An_island_race_with_boats_and_no_land_in_sight_sets_out_on_a_voyage()
    {
        var (gameManager, islanders) = Island();
        var exploration = islanders.explorationManager;
        Town home = islanders.buildingManager.StartingTown;
        Assert.Null(exploration.PickTarget(ExploreReason.Land, home));

        foreach (string tech in new[] { "woodworking", "rafts" }) islanders.technology.Learn(tech, 0);
        var target = exploration.PickTarget(ExploreReason.Land, home);
        Assert.NotNull(target);
        Assert.True(exploration.LastPickWasVoyage);
        // Out over the water, beyond the coast it knows, and a tile its boats can reach.
        Assert.True(Math.Abs(target.Value.x - home.Location.x) + Math.Abs(target.Value.y - home.Location.y) > ExplorationManager.SeenBeyond);
        Assert.True(ExpeditionManager.Passable(exploration.BlockAt(target.Value.x, target.Value.y), islanders.technology));
        Assert.False(exploration.IsExplored(target.Value.x, target.Value.y));
    }

    [Fact]
    public void Landings_go_beside_water_and_voyages_from_them_go_further()
    {
        var (gameManager, islanders) = Island();
        Town home = islanders.buildingManager.StartingTown;
        Assert.True(Settlements.IsCoastal(home, islanders));
        // A tile with land all round is not beside water.
        var inland = gameManager.globalMap.Values.First(b => !ExpeditionManager.IsWater(b)
            && Enumerable.Range(-1, 3).All(dx => Enumerable.Range(-1, 3).All(dy =>
                gameManager.globalMap.TryGetValue(new GenericCoordinate(b.Coordinate.x + dx, b.Coordinate.y + dy), out Block n) && !ExpeditionManager.IsWater(n))));
        Assert.False(Settlements.IsCoastal(new Town("Inland", new Vector2Int(inland.Coordinate.x, inland.Coordinate.y), 1), islanders));
        Assert.True(BuildingCatalogue.Standard.Get("landing").Coastal);
        Assert.Equal("landing", BuildingCatalogue.Standard.Get("harbour").Replaces);

        foreach (string tech in new[] { "woodworking", "rafts" }) islanders.technology.Learn(tech, 0);
        int range = ExpeditionManager.Range(islanders.technology);
        Assert.Equal(range, ExpeditionManager.VoyageRange(islanders, home));
        home.AddWork(new Building(BuildingCatalogue.Standard.Get("landing")));
        Assert.True(Settlements.HasDock(home));
        Assert.Equal((int)(range * ExpeditionManager.DockRange), ExpeditionManager.VoyageRange(islanders, home));
    }
}
