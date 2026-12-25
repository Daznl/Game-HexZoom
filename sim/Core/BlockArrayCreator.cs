using System.Collections.Generic;
using System.Linq;
using RaceProgression.Compat;
using static MapData;

public class BlockArrayCreator
{
    private Block[,] loadedMapBlocks; // The array of blocks

    public Block[,] CreateBlockArray(World world)
    {
        Debug.Log("Creating Block Array");
        int mapSize = world.worldSize;
        loadedMapBlocks = new Block[mapSize, mapSize];

        // Populate blocks based on world data
        for (int i = 0; i < mapSize; i++)
        {
            for (int j = 0; j < mapSize; j++)
            {
                Blocktype bt = world.worldBlockTypesArray[i, j];
                bool isWater = (bt == Blocktype.Water || bt == Blocktype.Shallowwater || bt == Blocktype.Deepwater);
                bool isBlockRiver = !isWater && world.riverBlockDataArray[i, j].isRiver;
                RiverBlockData riverData = isBlockRiver ? world.riverBlockDataArray[i, j] : default(RiverBlockData);

                loadedMapBlocks[i, j] = new Block
                {
                    Coordinate = new GenericCoordinate(i, j),
                    blockType = bt,
                    isOcean = false,
                    ocean = -1,
                    isRiver = isBlockRiver,
                    river = riverData,
                    isSnowCovered = world.snowCover != null && world.snowCover[i, j]
                };
            }
        }

        // Fast ocean mapping: directly mark ocean blocks in O(1) per block
        if (world.ocean?.blocks != null)
        {
            foreach (var oceanBlock in world.ocean.blocks)
            {
                if (oceanBlock.x >= 0 && oceanBlock.x < mapSize && oceanBlock.y >= 0 && oceanBlock.y < mapSize)
                {
                    loadedMapBlocks[oceanBlock.x, oceanBlock.y].isOcean = true;
                    loadedMapBlocks[oceanBlock.x, oceanBlock.y].ocean = 1;
                }
            }
        }

        // Name every tile of a map feature
        if (world.features != null)
        {
            foreach (var feature in world.features)
            {
                foreach (var c in feature.blocks)
                {
                    if (c.x < 0 || c.x >= mapSize || c.y < 0 || c.y >= mapSize) continue;
                    var block = loadedMapBlocks[c.x, c.y];
                    (block.features ??= new List<MapFeature>()).Add(feature);
                }
            }
        }

        // Assign territories and resources to blocks
        AssignTerritoriesToBlocks(world);
        AssignResourcesToBlocks(world);

        return loadedMapBlocks;
    }
    private bool IsBlockOcean(World world, int x, int y)
    {
        if (world.ocean?.blocks == null) return false;
        foreach (var oceanBlock in world.ocean.blocks)
        {
            if (oceanBlock.x == x && oceanBlock.y == y)
                return true;
        }
        return false;
    }
    private bool IsBlockRiver(World world, int x, int y)
    {
        return world.riverBlockDataArray[x, y].isRiver;
    }

    private RiverBlockData GetRiverBlock(World world, int x, int y)
    {
        return world.riverBlockDataArray[x, y];
    }

    public void AssignTerritoriesToBlocks(World world)
    {
        if (world.territory == null) return;

        foreach (Territory territory in world.territory)
        {
            if (territory == null) continue;

            // Assign territory properties to blocks within this territory
            if (territory.blocks != null)
            {
                foreach (GenericCoordinate coord in territory.blocks)
                {
                    loadedMapBlocks[coord.x, coord.y].isTerritory = true;
                    loadedMapBlocks[coord.x, coord.y].territory = territory.id;
                }
            }

            // Directly assign lakes without scanning all territory blocks
            if (territory.lakes != null)
            {
                for (int lakeIndex = 0; lakeIndex < territory.lakes.Count; lakeIndex++)
                {
                    var lake = territory.lakes[lakeIndex];
                    if (lake?.blocks != null)
                    {
                        foreach (var block in lake.blocks)
                        {
                            loadedMapBlocks[block.x, block.y].isLake = true;
                            loadedMapBlocks[block.x, block.y].Lake = lakeIndex;
                        }
                    }
                }
            }

            // Directly assign mountain ranges without scanning all territory blocks
            if (territory.mountainRanges != null)
            {
                for (int mountainRangeIndex = 0; mountainRangeIndex < territory.mountainRanges.Count; mountainRangeIndex++)
                {
                    var range = territory.mountainRanges[mountainRangeIndex];
                    if (range?.blocks != null)
                    {
                        foreach (var block in range.blocks)
                        {
                            loadedMapBlocks[block.x, block.y].isMountainRange = true;
                            loadedMapBlocks[block.x, block.y].mountainRange = mountainRangeIndex;
                        }
                    }
                }
            }

            // Directly assign coast blocks
            if (territory.coast?.blocks != null)
            {
                foreach (var block in territory.coast.blocks)
                {
                    loadedMapBlocks[block.x, block.y].isCoast = true;
                }
            }
        }
    }

    public void AssignResourcesToBlocks(World world)
    {
        // Assign food resources
        foreach (var foodResource in world.worldResources.mainFood)
        {
            loadedMapBlocks[foodResource.x, foodResource.y].resourcesAmount[0] += foodResource.amount;
            loadedMapBlocks[foodResource.x, foodResource.y].hasFood = true;
        }
        // Assign bonus food resources
        foreach (var bonusFoodResource in world.worldResources.bonusFood)
        {
            loadedMapBlocks[bonusFoodResource.x, bonusFoodResource.y].resourcesAmount[1] += bonusFoodResource.amount;
            loadedMapBlocks[bonusFoodResource.x, bonusFoodResource.y].hasBonusFood = true;
        }
        // Assign main wood resources
        foreach (var mainWoodResource in world.worldResources.mainWood)
        {
            loadedMapBlocks[mainWoodResource.x, mainWoodResource.y].resourcesAmount[2] += mainWoodResource.amount;
            loadedMapBlocks[mainWoodResource.x, mainWoodResource.y].hasWood = true;
        }
        // Assign bonus wood resources
        foreach (var bonusWoodResource in world.worldResources.bonusWood)
        {
            loadedMapBlocks[bonusWoodResource.x, bonusWoodResource.y].resourcesAmount[3] += bonusWoodResource.amount;
            loadedMapBlocks[bonusWoodResource.x, bonusWoodResource.y].hasBonusWood = true;
        }
        // Assign main ore resources
        foreach (var mainOreResource in world.worldResources.mainOre)
        {
            loadedMapBlocks[mainOreResource.x, mainOreResource.y].resourcesAmount[4] += mainOreResource.amount;
            loadedMapBlocks[mainOreResource.x, mainOreResource.y].hasMainOre = true;
        }
        // Assign bonus ore resources
        foreach (var bonusOreResource in world.worldResources.bonusOre)
        {
            loadedMapBlocks[bonusOreResource.x, bonusOreResource.y].resourcesAmount[5] += bonusOreResource.amount;
            loadedMapBlocks[bonusOreResource.x, bonusOreResource.y].hasBonusOre = true;
        }
        // Assign luxury resources
        foreach (var luxuryResource in world.worldResources.luxuryResource)
        {
            loadedMapBlocks[luxuryResource.x, luxuryResource.y].resourcesAmount[6] += luxuryResource.amount;
            loadedMapBlocks[luxuryResource.x, luxuryResource.y].hasLuxuryResource = true;
        }
    }
    public void PrintRandomBlockDetails(World world)
    {
        System.Random random = new System.Random();

        for (int i = 0; i < 20; i++)
        {
            // Generating random coordinates within the array boundaries
            int x = random.Next(world.worldSize);
            int y = random.Next(world.worldSize);

            // Accessing the block at the random coordinates
            Block block = loadedMapBlocks[x, y];

            // Creating a string to log the details of the block
            string blockDetails = $"Block at ({x}, {y}): " +
                                  $"Type: {block.blockType}, " +
                                  $"Is Ocean: {block.isOcean}, " +
                                  $"Is River: {block.isRiver}, " +
                                  $"Is Territory: {block.isTerritory}, " +
                                  $"Territory ID: {block.territory}, " +
                                  $"Is Lake: {block.isLake}, " +
                                  $"Lake ID: {block.Lake}, " +
                                  $"Is Mountain Range: {block.isMountainRange}, " +
                                  $"Mountain Range ID: {block.mountainRange}, " +
                                  $"Is Coast: {block.isCoast}";

            // Append resource details if the block has resources
            if (block.resourcesAmount.Any(amount => amount > 0))
            {
                blockDetails += ", Resources: ";
                if (block.hasFood) blockDetails += $"Food: {block.resourcesAmount[0]}, ";
                if (block.hasBonusFood) blockDetails += $"Bonus Food: {block.resourcesAmount[1]}, ";
                if (block.hasWood) blockDetails += $"Main Wood: {block.resourcesAmount[2]}, ";
                if (block.hasBonusWood) blockDetails += $"Bonus Wood: {block.resourcesAmount[3]}, ";
                if (block.hasMainOre) blockDetails += $"Main Ore: {block.resourcesAmount[4]}, ";
                if (block.hasBonusOre) blockDetails += $"Bonus Ore: {block.resourcesAmount[5]}, ";
                if (block.hasLuxuryResource) blockDetails += $"Luxury Resource: {block.resourcesAmount[6]}";
                blockDetails = blockDetails.TrimEnd(',', ' '); // Removing trailing comma and space
            }

            // Logging the details to the console
            Debug.Log(blockDetails);
        }
    }
}