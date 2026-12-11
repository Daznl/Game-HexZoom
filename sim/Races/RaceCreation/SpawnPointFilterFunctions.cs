using RaceProgression.Compat;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using static FindSpawnPointsByPreference;
using static MapData;

public class SpawnPointFilterFunctions
{
    public GameManager gameManager;

    public void Initialize(GameManager inGameManager)
    {
        gameManager = inGameManager;
    }
    public int CalculateWaterFeatureScore(GenericCoordinate block, WaterFeatureScores scores)
    {
        int waterScore = 0;
        if (IsRiverBlock(block)) waterScore += scores.RiverScore;
        if (IsLakeAdjacent(block)) waterScore += scores.LakeScore;
        if (IsCoastBlock(block)) waterScore += scores.CoastScore;
        return waterScore;
    }
    // Trees within the same walking reach the spawn's resource score looks over.
    public bool HasWoodInReach(GenericCoordinate block)
    {
        foreach (var (x, y) in gameManager.Grid.WithinBox(block.x, block.y, 3))
        {
            var b = gameManager.gameMapBlocks[x, y];
            if (b.hasWood || b.hasBonusWood) return true;
        }
        return false;
    }

    // How much farming the land in reach holds, in flat fields: each tile's fertility for ordinary land, water at its site value.
    public float FertilityInReach(GenericCoordinate block)
    {
        float sum = 0f;
        foreach (var (x, y) in gameManager.Grid.WithinBox(block.x, block.y, 3))
        {
            var b = gameManager.gameMapBlocks[x, y];
            sum += ExpeditionManager.IsWater(b) ? Terrain.WaterSiteValue : Terrain.Fertility(RacePreference.RaceLandPreference.Land, b);
        }
        return sum;
    }

    public bool IsRiverBlock(GenericCoordinate block)
    {
        int checkRange = 3; // Define the range to check around the block

        foreach (var (x, y) in gameManager.Grid.WithinBox(block.x, block.y, checkRange))
        {
            if (Terrain.IsMajorRiver(gameManager.gameMapBlocks[x, y])) return true; // River found near block
        }

        return false;
    }

    public bool IsLakeAdjacent(GenericCoordinate block)
    {
        foreach (var (x, y) in gameManager.Grid.Neighbours(block.x, block.y))
        {
            if (gameManager.gameMapBlocks[x, y].isLake) return true;
        }

        return false;
    }

    public bool IsCoastBlock(GenericCoordinate block)
    {
        return gameManager.gameMapBlocks[block.x, block.y].isCoast;
    }

    // How much a race of this land preference likes starting on this terrain (water scores 0).
    public int ScoreForLandType(Blocktype blockType, LandTypeScores scores) => blockType switch
    {
        Blocktype.Lowland => scores.Lowland,
        Blocktype.Land => scores.Land,
        Blocktype.Hill => scores.Hill,
        Blocktype.Sand => scores.Sand,
        Blocktype.Mountain => scores.Mountain,
        Blocktype.Highland => scores.Highland,
        Blocktype.Peak => scores.Peak,
        Blocktype.DryLand => scores.DryLand,
        Blocktype.Swamp => scores.Swamp,
        Blocktype.Swamplowland => scores.Swamplowland,
        // Snow farms very poorly: a race likes starting on it as much as on a peak.
        Blocktype.Snow => scores.Peak,
        _ => 0,
    };

    public int ScoreResourcesAroundBlock(GenericCoordinate block, ResourceScores scores)
    {
        int totalScore = 0;
        int range = 3; // Check 3 blocks in each direction

        List<GenericCoordinate> coordinatesToCheck = new List<GenericCoordinate>();
        foreach (var (x, y) in gameManager.Grid.WithinBox(block.x, block.y, range))
            coordinatesToCheck.Add(new GenericCoordinate(x, y));


        // Calculations
        totalScore += CalculateTotalResourceScore(coordinatesToCheck, scores.MainFoodMultiplier, block => block.hasFood);
        totalScore += CalculateTotalResourceScore(coordinatesToCheck, scores.BonusFoodMultiplier, block => block.hasBonusFood);
        totalScore += CalculateTotalResourceScore(coordinatesToCheck, scores.MainWoodMultiplier, block => block.hasWood);
        totalScore += CalculateTotalResourceScore(coordinatesToCheck, scores.BonusWoodMultiplier, block => block.hasBonusWood);
        totalScore += CalculateTotalResourceScore(coordinatesToCheck, scores.MainOreMultiplier, block => block.hasMainOre);
        totalScore += CalculateTotalResourceScore(coordinatesToCheck, scores.BonusOreMultiplier, block => block.hasBonusOre);
        totalScore += CalculateTotalResourceScore(coordinatesToCheck, scores.LuxuryResourceMultiplier, block => block.hasLuxuryResource);

        //Debug.Log($"Total Score for block at ({block.x}, {block.y}): {totalScore}");

        return totalScore;
    }

    private int CalculateTotalResourceScore(List<GenericCoordinate> checkCoordinates, float baseScore, Func<Block, bool> resourcePresenceCheck)
    {
        int score = 0;
        foreach (var coord in checkCoordinates)
        {
            Block block = gameManager.gameMapBlocks[coord.x, coord.y];
            if (resourcePresenceCheck(block))
            {
                score += (int)baseScore;
            }
        }
        return score;
    }
}
