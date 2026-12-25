using Xunit;
using static MapData;

public class RoadTests
{
    private static TileLayer<Block> Land(int size)
    {
        var map = new TileLayer<Block>(new SquareGrid(size, size));
        for (int x = 0; x < size; x++)
            for (int y = 0; y < size; y++)
                map[x, y] = new Block { blockType = Blocktype.Land };
        return map;
    }

    private static TileLayer<byte> Links(TileLayer<Block> map) => new TileLayer<byte>(map.Grid);

    private static bool Has(TileLayer<byte> links, int x, int y, Direction d) => (links[x, y] & GameManager.RoadBit(d)) != 0;

    [Fact]
    public void Lay_JoinsEachStepBothWays()
    {
        var map = Land(10);
        var links = Links(map);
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
        var links = Links(map);
        Assert.True(Roads.Lay(map, links, (2, 5), (8, 5)));

        for (int y = 2; y < 9; y++) Assert.Equal(0, links[5, y]);
        Assert.NotEqual(0, links[5, 9]);
    }

    [Fact]
    public void Lay_FailsWithNoWayOverLand()
    {
        var map = Land(10);
        for (int y = 0; y < 10; y++) map[5, y] = new Block { blockType = Blocktype.Water };
        var links = Links(map);
        Assert.False(Roads.Lay(map, links, (2, 5), (8, 5)));
        Assert.Equal(0, links[2, 5]);
    }

    [Fact]
    public void A_steep_climb_costs_more_than_a_gentle_way_round()
    {
        var map = Land(10);
        var heights = new int[map.Grid.Count];
        for (int y = 0; y < 9; y++) heights[map.Grid.Index(5, y)] = 600; // a ridge, low at one end
        var links = Links(map);
        Assert.True(Roads.Lay(map, links, (3, 5), (7, 5), heights));
        Assert.Equal(0, links[5, 5]);
        Assert.NotEqual(0, links[5, 9]);
        Assert.True(2 * Roads.SlopeCost(0, 200) < Roads.SlopeCost(0, 400));
    }

    [Fact]
    public void No_road_climbs_more_than_its_builders_can_in_one_step()
    {
        var map = Land(10);
        var heights = new int[map.Grid.Count];
        for (int y = 0; y < 10; y++) heights[map.Grid.Index(5, y)] = 250; // a step right across
        Assert.Null(Roads.Plan(map, Links(map), (3, 5), (7, 5), out _, heights, 200));
        Assert.NotNull(Roads.Plan(map, Links(map), (3, 5), (7, 5), out _, heights, 300));
    }

    [Fact]
    public void A_river_is_crossed_only_between_its_two_sides()
    {
        int river = 1 << 0 | 1 << 3;
        Assert.True(Roads.Crosses(river, 1, 4));
        Assert.False(Roads.Crosses(river, 1, 2));
        Assert.False(Roads.Crosses(river, -1, 2));
    }

    [Fact]
    public void Lay_FollowsAnExistingRoad()
    {
        var map = Land(12);
        var links = Links(map);
        Roads.Lay(map, links, (1, 1), (10, 1));
        // A road from just above one end to just above the other runs along the first.
        Roads.Lay(map, links, (1, 3), (10, 3));
        Assert.Equal(0, links[5, 3]);
    }
}
