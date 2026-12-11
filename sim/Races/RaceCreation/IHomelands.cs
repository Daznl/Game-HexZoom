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
    void Allocate(IReadOnlyList<RaceManager> races, World world);
}
