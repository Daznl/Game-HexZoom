using System;
using System.Collections.Generic;
using Xunit;
using static MapData;

public class TileInspectorTests
{
    private (GameManager manager, World world) CreateTestWorld(int size = 20)
    {
        var world = new World(size)
        {
            mapName = "TestRealm",
            worldSize = size,
            generationSeed = 12345
        };

        var territory = new Territory(new GenericCoordinate(5, 5), 0, "Sunvale", "Temperate")
        {
            blocks = new List<GenericCoordinate>
            {
                new GenericCoordinate(5, 5),
                new GenericCoordinate(5, 6),
                new GenericCoordinate(6, 5),
                new GenericCoordinate(7, 7)
            },
            peaks = new List<GenericLocation>
            {
                new GenericLocation(7, 7, "Mount Sol")
            },
            mountainRanges = new List<GenericArea>
            {
                new GenericArea(7, 7, "Solar Crest")
                {
                    number = 0,
                    blocks = new List<GenericCoordinate> { new GenericCoordinate(7, 7) }
                }
            },
            lakes = new List<GenericArea>
            {
                new GenericArea(5, 6, "Mirror Lake")
                {
                    number = 0,
                    blocks = new List<GenericCoordinate> { new GenericCoordinate(5, 6) }
                }
            },
            landConnections = new List<int> { 1 }
        };

        world.territory.Add(territory);

        world.rivers.Add(new GenericArea(5, 5, "River Silver")
        {
            number = 0,
            blocks = new List<GenericCoordinate> { new GenericCoordinate(5, 5) }
        });

        world.worldResources.bonusFood.Add(new CoordinateWithAmount(5, 5, 4));
        world.worldResources.mainWood.Add(new CoordinateWithAmount(5, 5, 12));
        world.worldResources.luxuryResource.Add(new CoordinateWithAmount(5, 5, 2));

        var json = new Json(null);
        var creator = new BlockArrayCreator();
        var manager = new GameManager(json, creator);
        manager.LoadWorld(world);
        manager.LoadMap();

        return (manager, world);
    }

    [Fact]
    public void FormatTileDetails_NullOrOutOfBounds_ReturnsHelpfulError()
    {
        string nullResult = TileInspectorFormatter.FormatTileDetails(null, 0, 0);
        Assert.Contains("No map data loaded", nullResult);

        var (manager, _) = CreateTestWorld(10);
        string oobResult = TileInspectorFormatter.FormatTileDetails(manager, -1, 5);
        Assert.Contains("outside the map boundaries", oobResult);

        string oobResult2 = TileInspectorFormatter.FormatTileDetails(manager, 15, 5);
        Assert.Contains("outside the map boundaries", oobResult2);
    }

    [Fact]
    public void FormatTileDetails_TerritoryCenterAndResources_FormattedProperly()
    {
        var (manager, world) = CreateTestWorld(20);

        string text = TileInspectorFormatter.FormatTileDetails(manager, 5, 5, id => "High Elves");

        Assert.Contains("Tile (5, 5)", text);
        Assert.Contains("Sunvale", text);
        Assert.Contains("Temperate", text);
        Assert.Contains("CAPITAL / CENTER", text);
        Assert.Contains("Bonus Food", text);
        Assert.Contains("Timber / Wood", text);
        Assert.Contains("Luxury Resource", text);
    }

    [Fact]
    public void FormatTileDetails_RiverSegment_FormattedWithFlowAndPieceStyle()
    {
        var (manager, world) = CreateTestWorld(20);

        // Configure (5, 5) as a river tile
        world.riverBlockDataArray[5, 5] = new RiverBlockData
        {
            x = 5,
            y = 5,
            isRiver = true,
            riverNumber = 0,
            internalRiverNumber = 3,
            previousRiverDirection = Direction.up,
            nextRiverDirection = Direction.right,
            firstMergeDirection = Direction.left,
            secondMergeDirection = Direction.NoDirection
        };

        manager.LoadMap();

        string text = TileInspectorFormatter.FormatTileDetails(manager, 5, 5);

        Assert.Contains("River Silver", text);
        Assert.Contains("Step 3 from source", text);
        Assert.Contains("Inflow From:", text);
        Assert.Contains("Outflow Towards:", text);
        Assert.Contains("Tributary Confluence:", text);
    }

    [Fact]
    public void FormatTileDetails_LakeAndMountainFeatures_FormattedProperly()
    {
        var (manager, world) = CreateTestWorld(20);

        // (5, 6) is in territory.lakes[0]
        string lakeText = TileInspectorFormatter.FormatTileDetails(manager, 5, 6);
        Assert.Contains("Lake: [color=#56b6c2]Mirror Lake[/color]", lakeText);

        // (7, 7) is a mountain peak
        world.worldBlockTypesArray[7, 7] = Blocktype.Peak;
        manager.LoadMap();

        string peakText = TileInspectorFormatter.FormatTileDetails(manager, 7, 7);
        Assert.Contains("Solar Crest", peakText);
        Assert.Contains("Mount Sol", peakText);
        Assert.Contains("Peak (Snowcapped)", peakText);
    }

    [Fact]
    public void FormatTileDetails_WaterBody_ShowsNameAndType()
    {
        var (manager, world) = CreateTestWorld(20);
        world.waterBodies.Add(new WaterBody
        {
            name = "Crystal Lagoon",
            type = "Lagoon",
            x = 5,
            y = 6,
            deepest = "Shallowwater",
            blocks = new List<GenericCoordinate> { new GenericCoordinate(5, 6), new GenericCoordinate(4, 6) }
        });

        string waterText = TileInspectorFormatter.FormatTileDetails(manager, 5, 6);
        Assert.Contains("Water Body: [color=#56b6c2]Crystal Lagoon[/color] (Lagoon, 2 tiles)", waterText);

        string landText = TileInspectorFormatter.FormatTileDetails(manager, 7, 7);
        Assert.DoesNotContain("Water Body:", landText);
    }

    [Fact]
    public void FormatTileDetails_CivilizationBuilding_DisplaysOwnerAndType()
    {
        var (manager, world) = CreateTestWorld(20);
        manager.InitialiseBuildingArray();

        manager.mapBuildings[5, 5] = new GameManager.BuildingInfo(
            new RaceProgression.Compat.Vector2Int(5, 5),
            "SpawnPoint",
            0,
            BuildingType.SpawnPoint
        );

        string text = TileInspectorFormatter.FormatTileDetails(manager, 5, 5, id => "Dwarves");

        Assert.Contains("SpawnPoint", text);
        Assert.Contains("Dwarves", text);
        Assert.Contains("Owner ID: #0", text);
    }

    [Fact]
    public void FormatTileDetails_Settlement_ListsItsBuildings()
    {
        var (manager, world) = CreateTestWorld(20);
        manager.InitialiseBuildingArray();

        var town = new Town("Ashmere", new RaceProgression.Compat.Vector2Int(5, 5), 2);
        town.AddWork(new Building(BuildingCatalogue.Standard.Get("smithy")));
        town.AddWork(new Building(BuildingCatalogue.Standard.Get("smithy")));
        town.AddWork(new Building(BuildingCatalogue.Standard.Get("meeting_hall")));
        manager.mapBuildings[5, 5] = new GameManager.BuildingInfo(new RaceProgression.Compat.Vector2Int(5, 5), "Village", 0, BuildingType.Town)
        {
            Name = "Ashmere (village)",
            Buildings = TownPlanner.Describe(town),
            Founded = "For wood, Y75. The Dwarves had no wood at all.",
        };

        string text = TileInspectorFormatter.FormatTileDetails(manager, 5, 5, id => "Dwarves");

        Assert.Contains("Buildings:[/b] Smithy x2, Meeting Hall", text);
        Assert.Contains("Founded:[/b] For wood, Y75. The Dwarves had no wood at all.", text);
    }
}
