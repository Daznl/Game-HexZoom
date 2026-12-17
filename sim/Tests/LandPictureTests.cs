using System.Collections.Generic;
using System.Linq;
using HexZoom;
using SimPlanet;
using Xunit;

// What the picture is told of the built land (D1).
public class LandPictureTests
{
    private static BuiltLand Land_(Use use, int slots) => new BuiltLand(use, Enumerable.Repeat(LandState.Standing, slots).ToArray());

    private static FolkMap Build(PlanetWorld planet, int tile, int fields, int pasture, int mine)
    {
        int n = planet.Source.Map.Neighbours[3].Length / 6;
        var worked = new[]
        {
            new Worked(tile, Land_(Use.Farm, fields), Land_(Use.Pasture, pasture), Land_(Use.Camp, 0), Land_(Use.Logging, 0),
                       Land_(Use.Mine, mine), Land_(Use.Quarry, 0), Land_(Use.Fishing, 0), Land_(Use.Orchard, 0), Land_(Use.Racks, 0), false, 3),
        };
        return FolkMap.Build(planet, new List<TownInfo>(), new byte[n], new byte[n], new int[33], new int[0], new int[0], worked);
    }

    // The use drawn on each of the hex's seven small hexes.
    private static int[] Uses(FolkMap folk, int tile)
    {
        int at = ((folk.Rows / 4 + folk.RowLevel3) * FolkMap.Wide + tile) * 4;
        int bits = folk.Pixels[at] | folk.Pixels[at + 1] << 8 | folk.Pixels[at + 2] << 16, high = folk.Pixels[at + 3];
        return Enumerable.Range(0, 7).Select(k => (bits >> 3 * k & 7) | (high >> k & 1) << 3).ToArray();
    }

    [Fact]
    public void The_same_land_gives_the_same_picture_and_a_slot_keeps_its_small_hex()
    {
        var planet = new PlanetWorld(new HexWorld { Seed = 42, Radius = 12 });
        WorldMap map = planet.Source.Map;
        // A hex that is dry land all over.
        int tile = Enumerable.Range(0, map.Neighbours[3].Length / 6)
            .First(t => Enumerable.Range(0, 7).All(k => map.Lands[4][t * 7 + k] == HexZoom.Land.LowLand || map.Lands[4][t * 7 + k] == HexZoom.Land.Land));

        FolkMap one = Build(planet, tile, 1, 0, 0), again = Build(planet, tile, 1, 0, 0);
        Assert.Equal(one.Pixels, again.Pixels);
        int[] first = Uses(one, tile);
        Assert.Single(first, u => u == (int)Use.Farm);

        int[] more = Uses(Build(planet, tile, 3, 2, 1), tile);
        Assert.Equal((int)Use.Farm, more[System.Array.IndexOf(first, (int)Use.Farm)]);
        Assert.Equal(3, more.Count(u => u == (int)Use.Farm));
        Assert.Equal(2, more.Count(u => u == (int)Use.Pasture));
    }
}
