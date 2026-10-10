using Xunit;
using static MapData;

public class RoadTests
{
    private static Block[,] Land(int size)
    {
        var map = new Block[size, size];
        for (int x = 0; x < size; x++)
            for (int y = 0; y < size; y++)
                map[x, y] = new Block { blockType = Blocktype.Land };
        return map;
    }

    private static bool Has(byte[,] links, int x, int y, Direction d) => (links[x, y] & GameManager.RoadBit(d)) != 0;

    [Fact]
    public void Lay_JoinsEachStepBothWays()
    {
        var map = Land(10);
        var links = new byte[10, 10];
        Assert.True(Roads.Lay(map, links, (1, 5), (6, 5)));

        Assert.True(Has(links, 1, 5, Direction.right));
        for (int x = 2; x < 6; x++)
        {
            Assert.True(Has(links, x, 5, Direction.left));
            Assert.True(Has(links, x, 5, Direction.right));
        }
        Assert.True(Has(links, 6, 5, Direction.left));
        Assert.Equal(0, links[1, 4]);
    }

    [Fact]
    public void Lay_GoesAroundWaterAndMountains()
    {
        var map = Land(10);
        // A lake across the straight way, and a mountain wall beside it.
        for (int y = 2; y < 9; y++) map[5, y] = new Block { blockType = Blocktype.Water };
        for (int y = 0; y < 2; y++) map[5, y] = new Block { blockType = Blocktype.Mountain };
        var links = new byte[10, 10];
        Assert.True(Roads.Lay(map, links, (2, 5), (8, 5)));

        for (int y = 2; y < 9; y++) Assert.Equal(0, links[5, y]);
        Assert.NotEqual(0, links[5, 9]);
    }

    [Fact]
    public void Lay_FailsWithNoWayOverLand()
    {
        var map = Land(10);
        for (int y = 0; y < 10; y++) map[5, y] = new Block { blockType = Blocktype.Water };
        var links = new byte[10, 10];
        Assert.False(Roads.Lay(map, links, (2, 5), (8, 5)));
        Assert.Equal(0, links[2, 5]);
    }

    [Fact]
    public void Lay_FollowsAnExistingRoad()
    {
        var map = Land(12);
        var links = new byte[12, 12];
        Roads.Lay(map, links, (1, 1), (10, 1));
        // A road from just above one end to just above the other runs along the first.
        Roads.Lay(map, links, (1, 3), (10, 3));
        Assert.Equal(0, links[5, 3]);
    }
}
