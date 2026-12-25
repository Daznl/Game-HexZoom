using System.Collections.Generic;
using static MapData;

// Where the races start, when the world has no territories of its own (a planet): how many races there are room for, and, once
// they exist, a homeland for each, made to suit the land each likes. Square maps leave CreateRaces.Homelands null and keep
// the territories their file holds.
public interface IHomelands
{
    // How many races the world has room for.
    int RaceCount(World world);
    // Fills world.territory and gives each race its own: allocatedTerritory, and the state TerritoryAllocate would have set.
    // The races are in the order they start.
    // The least farmland (Terrain.Fertility of the land plus water's site value, summed over 3 steps) a race may start on, and whether it
    // must start with trees in reach: a start short of either sends its whole first band away and the home starves.
    float MinStartFertility { get; }
    bool RequireWoodAtStart { get; }
    void Allocate(IReadOnlyList<RaceManager> races, World world);
}
