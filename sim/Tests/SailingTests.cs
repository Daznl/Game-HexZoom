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

        foreach (string tech in new[] { "woodworking", "rafts", "fishing", "sailing" }) islanders.technology.Learn(tech, 0);
        var target = exploration.PickTarget(ExploreReason.Land, home);
        Assert.NotNull(target);
        Assert.True(exploration.LastPickWasVoyage);
        // Out over the water, beyond the coast it can see, a tile its boats can reach and no further
        // than the party can go.
        Assert.True(Math.Abs(target.Value.x - home.Location.x) + Math.Abs(target.Value.y - home.Location.y) > ExplorationManager.SeenBeyond);
        Assert.True(Math.Abs(target.Value.x - home.Location.x) + Math.Abs(target.Value.y - home.Location.y) <= ExpeditionManager.TripRange(islanders, home, true, 2));
        Assert.True(ExpeditionManager.Passable(exploration.BlockAt(target.Value.x, target.Value.y), islanders.technology));
        Assert.DoesNotContain(new GenericCoordinate(target.Value.x, target.Value.y), exploration.accessibleBlocks.SeenBlocks);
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

    private static int Distance(Town home, int x, int y) => Math.Abs(x - home.Location.x) + Math.Abs(y - home.Location.y);

    // Land on another landmass, nearest the settlement first.
    private static List<Block> Overseas(GameManager gameManager, ExplorationManager exploration, Town home) =>
        gameManager.globalMap.Values.Where(b => !ExpeditionManager.IsWater(b) && b.blockType != Blocktype.Peak
                                                && exploration.IsOverseas(b.Coordinate.x, b.Coordinate.y))
            .OrderBy(b => Distance(home, b.Coordinate.x, b.Coordinate.y)).ToList();

    [Fact]
    public void Scouts_see_further_from_a_boat_than_on_land()
    {
        Assert.True(ExpeditionManager.SeaSight > 3);
    }

    [Fact]
    public void Land_sighted_from_a_voyage_is_sailed_back_to_with_food_for_the_distance()
    {
        var (gameManager, islanders) = Island();
        var exploration = islanders.explorationManager;
        Town home = islanders.buildingManager.StartingTown;
        foreach (string tech in new[] { "woodworking", "rafts", "fishing", "sailing" }) islanders.technology.Learn(tech, 0);
        home.Store.Food = 100000;

        // A voyage sees the nearest land across the sea and turns back.
        Block land = Overseas(gameManager, exploration, home).First();
        var voyage = new Expedition { Home = home, Voyage = true };
        voyage.Seen.Add(land.Coordinate);
        exploration.NoteLandfalls(voyage);
        var landfall = Assert.Single(exploration.Landfalls);
        Assert.Equal(Distance(home, land.Coordinate.x, land.Coordinate.y), landfall.Distance);
        Assert.Null(landfall.YearLanded);

        // The next voyage heads straight for it, packed for the distance and a little more.
        var target = exploration.PickTarget(ExploreReason.Curiosity, home);
        Assert.Equal((land.Coordinate.x, land.Coordinate.y), target);
        Assert.True(exploration.LastPickWasVoyage);
        Assert.Equal(landfall.Distance + ExplorationManager.LandfallMargin, exploration.LastPickSteps);
        Assert.True(ExpeditionManager.CanPack(islanders, home, exploration.LastPickSteps, true, 2));

        // A settlement that can't spare the food for that distance doesn't send the voyage there.
        home.Store.Food = 10;
        Assert.NotEqual((land.Coordinate.x, land.Coordinate.y), exploration.PickTarget(ExploreReason.Curiosity, home));
    }

    [Fact]
    public void A_voyage_packs_for_the_walk_to_the_shore()
    {
        var (gameManager, islanders) = Island();
        Town home = islanders.buildingManager.StartingTown;
        foreach (string tech in new[] { "woodworking", "rafts" }) islanders.technology.Learn(tech, 0);
        int shore = ExpeditionManager.ShoreSteps(islanders, home);
        float allAtSea = (1 + ExpeditionManager.HomeMargin) * 20 * ExpeditionManager.WaterDaysPerTile;
        float onLand = (1 + ExpeditionManager.HomeMargin) * ExpeditionManager.GroundCost(islanders, home);
        Assert.Equal(allAtSea + shore * (onLand - (1 + ExpeditionManager.HomeMargin) * ExpeditionManager.WaterDaysPerTile),
                     ExpeditionManager.Wanted(islanders, home, 20, voyage: true), 3);
    }

    [Fact]
    public void An_island_race_settles_near_where_its_scouts_landed_once_its_island_is_full()
    {
        var (gameManager, islanders) = Island();
        var exploration = islanders.explorationManager;
        Town home = islanders.buildingManager.StartingTown;
        foreach (string tech in new[] { "woodworking", "rafts", "fishing", "sailing" }) islanders.technology.Learn(tech, 0);
        var towns = islanders.buildingManager.AllTowns;
        var others = new List<Town>();

        // A shore across the sea, out of settling range of the race's settlements.
        bool Free(Block b) => !JobManager.ClaimedByOther(islanders, b.Coordinate.x, b.Coordinate.y);
        Block shore = Overseas(gameManager, exploration, home)
            .First(b => towns.All(t => Distance(t, b.Coordinate.x, b.Coordinate.y) > ExplorationManager.MaxSettleDistance)
                        && exploration.BesideWater(b.Coordinate.x, b.Coordinate.y) && Free(b));
        exploration.ExploreAround(shore.Coordinate.x, shore.Coordinate.y, 6);
        Assert.False(exploration.CanSettle(shore.Coordinate, shore, towns, others, out _));

        // Scouts land there.
        var voyage = new Expedition { Home = home, Voyage = true };
        ExplorationManager.AddCircle(shore.Coordinate.x, shore.Coordinate.y, 6, voyage.Explored, gameManager.globalMap);
        exploration.NoteLandfalls(voyage);
        Assert.NotNull(Assert.Single(exploration.Landfalls).YearLanded);
        Assert.True(exploration.CanSettle(shore.Coordinate, shore, towns, others, out _));
        // Not inland: the first settlement on new land is on the shore.
        Block inland = exploration.accessibleBlocks.ExploredBlocks.Select(c => exploration.BlockAt(c.x, c.y))
            .FirstOrDefault(b => b != null && !ExpeditionManager.IsWater(b) && b.blockType != Blocktype.Peak && Free(b)
                                 && exploration.IsOverseas(b.Coordinate.x, b.Coordinate.y)
                                 && !exploration.BesideWater(b.Coordinate.x, b.Coordinate.y));
        if (inland != null) Assert.False(exploration.CanSettle(inland.Coordinate, inland, towns, others, out _));

        // Once the island is full of farmers, the race settles across the sea, on the shore.
        foreach (Job j in islanders.jobManager.Jobs.Where(j => j.ResourceType == GameResource.MainFood))
            j.AssignedCharacter = new Character(islanders, null, null, islanders.timeCounter);
        Assert.True(exploration.FoodLandTaken() >= ExplorationManager.LandFullShare);
        var site = exploration.PickExpansionLocation();
        Assert.NotNull(site);
        Assert.True(exploration.IsOverseas(site.x, site.y));
        Assert.True(exploration.BesideWater(site.x, site.y));
    }
}
