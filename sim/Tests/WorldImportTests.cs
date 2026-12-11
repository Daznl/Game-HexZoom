using System.Linq;
using Xunit;
using static MapData;

// The simulation shares static state (Rng), so run tests one at a time.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

public class WorldImportTests
{
    [Fact]
    public void LoadWorld_ReadsBundledWorld()
    {
        var gameManager = TestWorld.CreateGameManager();
        string info = null;
        gameManager.MapInformationChanged += text => info = text;

        gameManager.LoadWorld();

        Assert.NotNull(gameManager.LoadedWorld);
        Assert.Equal(100, gameManager.mapSize);
        Assert.Equal(6, gameManager.numberOfTerritories);
        Assert.Equal(100, gameManager.LoadedWorld.worldBlockTypesArray.GetLength(0));
        Assert.Equal(100, gameManager.LoadedWorld.riverBlockDataArray.GetLength(1));
        Assert.Contains("World size: 100x100", info);
        Assert.Contains("Number of Territories: 6", info);
    }

    [Fact]
    public void LoadMap_BuildsBlocksMatchingTheWorld()
    {
        var gameManager = TestWorld.LoadedGameManager();
        World world = gameManager.LoadedWorld;
        Block[,] blocks = gameManager.gameMapBlocks;

        Assert.Equal(100 * 100, gameManager.globalMap.Count);

        // Block types and rivers copied straight from the world arrays.
        for (int x = 0; x < world.worldSize; x++)
        {
            for (int y = 0; y < world.worldSize; y++)
            {
                Assert.Equal(world.worldBlockTypesArray[x, y], blocks[x, y].blockType);
                Assert.Equal(world.riverBlockDataArray[x, y].isRiver, blocks[x, y].isRiver);
            }
        }

        // Every territory block is marked with its territory id.
        foreach (Territory territory in world.territory)
        {
            Assert.All(territory.blocks, c => Assert.Equal(territory.id, blocks[c.x, c.y].territory));
        }

        // Resource totals on blocks equal the world resource lists.
        Assert.Equal(world.worldResources.mainWood.Sum(r => r.amount), blocks.Cast<Block>().Sum(b => b.resourcesAmount[2]));
        Assert.Equal(world.worldResources.luxuryResource.Count > 0, blocks.Cast<Block>().Any(b => b.hasLuxuryResource));
        Assert.Equal(world.ocean.blocks.Count, blocks.Cast<Block>().Count(b => b.isOcean));
    }

    [Fact]
    public void ParseWorldJson_LoadsGodot2DMapFormat()
    {
        string godotMapJson = @"{
            ""format"": ""godot-2d-map"",
            ""version"": 1,
            ""mapName"": ""Aethelgard"",
            ""worldSize"": 4,
            ""seed"": 12345,
            ""blockTypes"": [
                [3, 3, 3, 3],
                [3, 4, 4, 3],
                [3, 4, 5, 3],
                [3, 3, 3, 3]
            ],
            ""territories"": [
                {
                    ""id"": 0,
                    ""name"": ""North Realm"",
                    ""biome"": ""Mountain"",
                    ""center"": [1, 1],
                    ""blocks"": [[1, 1], [1, 2], [2, 1], [2, 2]],
                    ""peaks"": [{""x"": 2, ""y"": 2, ""name"": ""Eagle Peak""}],
                    ""mountainRanges"": [
                        {""name"": ""Eagles"", ""x"": 2, ""y"": 2, ""number"": 0, ""blocks"": [[2, 2]], ""keyLocations"": []}
                    ],
                    ""lakes"": [],
                    ""landConnections"": [],
                    ""borders"": [],
                    ""coast"": {""name"": """", ""x"": 0, ""y"": 0, ""number"": -1, ""blocks"": [[1, 1], [1, 2]], ""keyLocations"": []},
                    ""rivers"": [
                        {
                            ""x"": 2, ""y"": 1, ""riverNumber"": 1, ""internalRiverNumber"": 0,
                            ""previousDirection"": ""up"", ""nextDirection"": ""left"",
                            ""firstMergeDirection"": ""none"", ""secondMergeDirection"": ""none""
                        }
                    ],
                    ""resources"": {
                        ""mainFood"": [],
                        ""bonusFood"": [[1, 1, 50]],
                        ""mainWood"": [[1, 2, 80]],
                        ""bonusWood"": [],
                        ""mainOre"": [[2, 2, 100]],
                        ""bonusOre"": [],
                        ""luxuryResource"": []
                    }
                }
            ],
            ""ocean"": {
                ""name"": ""The Great Sea"",
                ""x"": 0, ""y"": 0, ""number"": -1,
                ""blocks"": [[0, 0], [0, 1], [0, 2], [0, 3], [3, 0], [3, 1], [3, 2], [3, 3]],
                ""keyLocations"": []
            },
            ""rivers"": [
                {""name"": ""Swift River"", ""x"": 2, ""y"": 1, ""number"": 1, ""blocks"": [[2, 1]], ""keyLocations"": []}
            ],
            ""riverBlocks"": [
                {
                    ""x"": 2, ""y"": 1, ""riverNumber"": 1, ""internalRiverNumber"": 0,
                    ""previousDirection"": ""up"", ""nextDirection"": ""left"",
                    ""firstMergeDirection"": ""none"", ""secondMergeDirection"": ""none""
                }
            ],
            ""forests"": [],
            ""resources"": {
                ""mainFood"": [],
                ""bonusFood"": [[1, 1, 50]],
                ""mainWood"": [[1, 2, 80]],
                ""bonusWood"": [],
                ""mainOre"": [[2, 2, 100]],
                ""bonusOre"": [],
                ""luxuryResource"": []
            }
        }";

        World world = Json.ParseWorldJson(godotMapJson);

        Assert.NotNull(world);
        Assert.Equal("Aethelgard", world.mapName);
        Assert.Equal(4, world.worldSize);
        Assert.Equal(12345, world.generationSeed);
        Assert.Equal(Blocktype.Deepwater, world.worldBlockTypesArray[0, 0]);
        Assert.Equal(Blocktype.Land, world.worldBlockTypesArray[1, 1]);
        Assert.Equal(Blocktype.Mountain, world.worldBlockTypesArray[2, 2]);

        // Ocean
        Assert.Equal(8, world.ocean.blocks.Count);
        Assert.Equal("The Great Sea", world.ocean.name);

        // Rivers & river blocks
        Assert.Single(world.rivers);
        Assert.True(world.riverBlockDataArray[2, 1].isRiver);
        Assert.Equal(1, world.riverBlockDataArray[2, 1].riverNumber);
        Assert.Equal(Direction.up, world.riverBlockDataArray[2, 1].previousRiverDirection);
        Assert.Equal(Direction.left, world.riverBlockDataArray[2, 1].nextRiverDirection);
        Assert.False(world.riverBlockDataArray[0, 0].isRiver);

        // Territory
        Assert.Single(world.territory);
        var t = world.territory[0];
        Assert.Equal("North Realm", t.name);
        Assert.Equal("Mountain", t.biome);
        Assert.Equal(1, t.center.x);
        Assert.Equal(1, t.center.y);
        Assert.Equal(4, t.blocks.Count);
        Assert.Single(t.peaks);
        Assert.Equal("Eagle Peak", t.peaks[0].name);
        Assert.Single(t.mountainRanges);
        Assert.Equal("Eagles", t.mountainRanges[0].name);
        Assert.Equal(2, t.coast.blocks.Count);
        Assert.Single(t.rivers);
        Assert.Equal(1, t.rivers[0].riverNumber);

        // Resources
        Assert.Single(world.worldResources.bonusFood);
        Assert.Equal(50, world.worldResources.bonusFood[0].amount);
        Assert.Single(world.worldResources.mainWood);
        Assert.Equal(80, world.worldResources.mainWood[0].amount);
        Assert.Single(world.worldResources.mainOre);
        Assert.Equal(100, world.worldResources.mainOre[0].amount);

        // Version 1 files have no water bodies.
        Assert.Empty(world.waterBodies);
    }

    [Fact]
    public void ParseWorldJson_ReadsWaterBodies()
    {
        string godotMapJson = @"{
            ""format"": ""godot-2d-map"",
            ""version"": 2,
            ""mapName"": ""Tidewater"",
            ""worldSize"": 4,
            ""seed"": 7,
            ""blockTypes"": [
                [3, 3, 3, 3],
                [3, 4, 4, 3],
                [3, 4, 2, 3],
                [3, 3, 3, 3]
            ],
            ""territories"": [],
            ""ocean"": {""name"": ""Ocean"", ""x"": 0, ""y"": 0, ""number"": -1, ""blocks"": [], ""keyLocations"": []},
            ""rivers"": [],
            ""riverBlocks"": [],
            ""forests"": [],
            ""waterBodies"": [
                {""name"": ""Ocean"", ""type"": ""Ocean"", ""x"": 0, ""y"": 0, ""size"": 2, ""deepest"": ""Deepwater"", ""blocks"": [[0, 0], [0, 1]]},
                {""name"": ""Crystal Pond"", ""type"": ""Pond"", ""x"": 2, ""y"": 2, ""size"": 1, ""deepest"": ""Shallowwater"", ""blocks"": [[2, 2]]}
            ],
            ""resources"": {}
        }";

        World world = Json.ParseWorldJson(godotMapJson);

        Assert.Equal(2, world.waterBodies.Count);
        var pond = world.FindWaterBody(2, 2);
        Assert.NotNull(pond);
        Assert.Equal("Crystal Pond", pond.name);
        Assert.Equal("Pond", pond.type);
        Assert.Equal("Shallowwater", pond.deepest);
        Assert.Equal("Ocean", world.FindWaterBody(0, 1).type);
        Assert.Null(world.FindWaterBody(1, 1));
    }

    [Fact]
    public void ParseWorldJson_ReadsSnowCover()
    {
        string godotMapJson = @"{
            ""format"": ""godot-2d-map"",
            ""version"": 4,
            ""mapName"": ""Frostholm"",
            ""worldSize"": 3,
            ""blockTypes"": [
                [3, 3, 3],
                [3, 7, 4],
                [3, 6, 3]
            ],
            ""territories"": [],
            ""ocean"": {""name"": ""Ocean"", ""x"": 0, ""y"": 0, ""number"": -1, ""blocks"": [], ""keyLocations"": []},
            ""rivers"": [],
            ""riverBlocks"": [],
            ""forests"": [],
            ""snow"": [[1, 1], [2, 1]],
            ""resources"": {}
        }";

        World world = Json.ParseWorldJson(godotMapJson);
        Block[,] blocks = new BlockArrayCreator().CreateBlockArray(world);

        // Snow lies on the hill and the highland, which keep their type; the land beside them is bare.
        Assert.True(blocks[1, 1].isSnowCovered);
        Assert.Equal(Blocktype.Hill, blocks[1, 1].blockType);
        Assert.True(blocks[2, 1].isSnowCovered);
        Assert.Equal(Blocktype.Highland, blocks[2, 1].blockType);
        Assert.False(blocks[1, 2].isSnowCovered);
        Assert.False(blocks[0, 0].isSnowCovered);
    }

    [Fact]
    public void ParseWorldJson_NamesFeatureTiles()
    {
        World world = Json.ParseWorldJson(@"{""format"": ""godot-2d-map"", ""version"": 5, ""worldSize"": 3,
            ""blockTypes"": [[11, 11, 11], [9, 9, 9], [11, 11, 11]], ""territories"": [], ""ocean"": {""blocks"": []},
            ""rivers"": [], ""riverBlocks"": [], ""resources"": {},
            ""features"": [{""id"": 0, ""type"": ""Canyon"", ""name"": ""Redwall Canyon"", ""territory"": 0,
                ""x"": 1, ""y"": 1, ""blocks"": [[1, 0], [1, 1], [1, 2]], ""keyLocations"": []}]}");
        Assert.Single(world.features);
        Block[,] blocks = new BlockArrayCreator().CreateBlockArray(world);

        // The canyon floor tiles know their canyon; the walls beside them are in no feature.
        Assert.Equal("Redwall Canyon", blocks[1, 1].Feature(MapFeature.Canyon)?.name);
        Assert.Equal(3, blocks[1, 2].Feature(MapFeature.Canyon).blocks.Count);
        Assert.Null(blocks[0, 1].Feature(MapFeature.Canyon));
        Assert.Null(blocks[0, 1].features);
    }

    [Fact]
    public void Maps_without_snow_have_no_snow_cover()
    {
        World world = Json.ParseWorldJson(@"{""format"": ""godot-2d-map"", ""version"": 3, ""worldSize"": 2,
            ""blockTypes"": [[4, 4], [4, 4]], ""territories"": [], ""ocean"": {""blocks"": []}, ""rivers"": [], ""riverBlocks"": [], ""resources"": {}}");
        Assert.Null(world.snowCover);
        Block[,] blocks = new BlockArrayCreator().CreateBlockArray(world);
        Assert.False(blocks[1, 1].isSnowCovered);
    }

    [Fact]
    public void LoadMap_BuildsBlocksFromGodot2DMap()
    {
        string godotMapJson = @"{
            ""format"": ""godot-2d-map"",
            ""version"": 1,
            ""mapName"": ""Isle Test"",
            ""worldSize"": 3,
            ""blockTypes"": [
                [3, 3, 3],
                [3, 4, 3],
                [3, 3, 3]
            ],
            ""territories"": [
                {
                    ""id"": 0,
                    ""name"": ""Single Isle"",
                    ""biome"": ""Island"",
                    ""center"": [1, 1],
                    ""blocks"": [[1, 1]],
                    ""peaks"": [],
                    ""mountainRanges"": [],
                    ""lakes"": [],
                    ""landConnections"": [],
                    ""borders"": [],
                    ""coast"": {""name"": """", ""x"": 1, ""y"": 1, ""number"": -1, ""blocks"": [[1, 1]], ""keyLocations"": []},
                    ""rivers"": [],
                    ""resources"": {
                        ""mainFood"": [], ""bonusFood"": [], ""mainWood"": [[1, 1, 100]],
                        ""bonusWood"": [], ""mainOre"": [], ""bonusOre"": [], ""luxuryResource"": []
                    }
                }
            ],
            ""ocean"": {""name"": ""Ocean"", ""x"": 0, ""y"": 0, ""number"": -1, ""blocks"": [[0, 0], [0, 1], [0, 2], [1, 0], [1, 2], [2, 0], [2, 1], [2, 2]], ""keyLocations"": []},
            ""rivers"": [],
            ""riverBlocks"": [],
            ""forests"": [],
            ""resources"": {
                ""mainFood"": [], ""bonusFood"": [], ""mainWood"": [[1, 1, 100]],
                ""bonusWood"": [], ""mainOre"": [], ""bonusOre"": [], ""luxuryResource"": []
            }
        }";

        World world = Json.ParseWorldJson(godotMapJson);
        var creator = new BlockArrayCreator();
        Block[,] blocks = creator.CreateBlockArray(world);

        Assert.Equal(3, blocks.GetLength(0));
        Assert.Equal(3, blocks.GetLength(1));

        // Center is land, territory 0, coast, has wood
        Block center = blocks[1, 1];
        Assert.Equal(Blocktype.Land, center.blockType);
        Assert.True(center.isTerritory);
        Assert.Equal(0, center.territory);
        Assert.True(center.isCoast);
        Assert.False(center.isOcean);
        Assert.True(center.hasWood);
        Assert.Equal(100, center.resourcesAmount[2]);

        // Border is ocean
        Block edge = blocks[0, 0];
        Assert.Equal(Blocktype.Deepwater, edge.blockType);
        Assert.True(edge.isOcean);
        Assert.False(edge.isTerritory);
    }

    [Theory]
    [InlineData("right", Direction.right)]
    [InlineData("left", Direction.left)]
    [InlineData("up", Direction.up)]
    [InlineData("down", Direction.down)]
    [InlineData("none", Direction.NoDirection)]
    [InlineData(1, Direction.right)]
    [InlineData(2, Direction.left)]
    [InlineData(3, Direction.up)]
    [InlineData(4, Direction.down)]
    [InlineData(0, Direction.NoDirection)]
    public void ParseDirection_HandlesVariousInputs(object input, Direction expected)
    {
        Newtonsoft.Json.Linq.JToken token = input is int i 
            ? new Newtonsoft.Json.Linq.JValue(i) 
            : new Newtonsoft.Json.Linq.JValue(input.ToString());
        Assert.Equal(expected, Json.ParseDirection(token));
    }

    [Fact]
    public void WaterTiles_NeverReceiveRiverFlags_EvenIfJsonContainsThem()
    {
        string jsonWithRiverOnWater = @"{
            ""format"": ""godot-2d-map"",
            ""version"": 1,
            ""mapName"": ""WaterRiverTest"",
            ""worldSize"": 3,
            ""seed"": 42,
            ""blockTypes"": [
                [3, 1, 2],
                [4, 4, 2],
                [3, 1, 2]
            ],
            ""territories"": [
                {
                    ""id"": 0,
                    ""name"": ""Land"",
                    ""biome"": ""Temperate"",
                    ""center"": [1, 1],
                    ""blocks"": [[1, 0], [1, 1]],
                    ""peaks"": [],
                    ""mountainRanges"": [],
                    ""lakes"": [],
                    ""landConnections"": [],
                    ""borders"": [],
                    ""coast"": {""name"": """", ""x"": 0, ""y"": 0, ""number"": -1, ""blocks"": [], ""keyLocations"": []},
                    ""rivers"": [
                        {""x"": 0, ""y"": 0, ""riverNumber"": 0, ""nextDirection"": ""right"", ""previousDirection"": ""none""},
                        {""x"": 1, ""y"": 0, ""riverNumber"": 0, ""nextDirection"": ""none"", ""previousDirection"": ""none""}
                    ],
                    ""resources"": {}
                }
            ],
            ""ocean"": {""name"": ""Ocean"", ""x"": 0, ""y"": 0, ""number"": -2, ""blocks"": [[0, 0]], ""keyLocations"": []},
            ""rivers"": [],
            ""riverBlocks"": [
                {""x"": 0, ""y"": 0, ""riverNumber"": 0, ""nextDirection"": ""right"", ""previousDirection"": ""none""},
                {""x"": 0, ""y"": 1, ""riverNumber"": 0, ""nextDirection"": ""right"", ""previousDirection"": ""none""},
                {""x"": 0, ""y"": 2, ""riverNumber"": 0, ""nextDirection"": ""right"", ""previousDirection"": ""none""},
                {""x"": 1, ""y"": 0, ""riverNumber"": 0, ""nextDirection"": ""none"", ""previousDirection"": ""none""}
            ],
            ""forests"": [],
            ""resources"": {}
        }";

        var world = Json.ParseWorldJson(jsonWithRiverOnWater);
        Assert.NotNull(world);

        // Water tiles (0,0 is Deepwater=3, 0,1 is Water=1, 0,2 is Shallowwater=2) must have isRiver == false
        Assert.False(world.riverBlockDataArray[0, 0].isRiver);
        Assert.False(world.riverBlockDataArray[0, 1].isRiver);
        Assert.False(world.riverBlockDataArray[0, 2].isRiver);
        // Land tile (1,0 is Land=4) keeps its river flag
        Assert.True(world.riverBlockDataArray[1, 0].isRiver);

        // Territory rivers on water must be stripped
        Assert.DoesNotContain(world.territory[0].rivers, r => r.x == 0 && r.y == 0);
        Assert.Contains(world.territory[0].rivers, r => r.x == 1 && r.y == 0);

        // BlockArrayCreator must also guarantee no water block has isRiver == true
        var creator = new BlockArrayCreator();
        var blocks = creator.CreateBlockArray(world);

        Assert.False(blocks[0, 0].isRiver);
        Assert.False(blocks[0, 1].isRiver);
        Assert.False(blocks[0, 2].isRiver);
        Assert.False(blocks[0, 0].river.isRiver);
        Assert.False(blocks[0, 1].river.isRiver);
        Assert.False(blocks[0, 2].river.isRiver);
        Assert.True(blocks[1, 0].isRiver);
        Assert.True(blocks[1, 0].river.isRiver);
    }
}
