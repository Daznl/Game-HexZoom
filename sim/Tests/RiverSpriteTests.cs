using Xunit;
using static MapData;

public class RiverSpriteTests
{
    private static RiverBlockData River(Direction previous, Direction next, Direction firstMerge = Direction.NoDirection, Direction secondMerge = Direction.NoDirection)
    {
        return new RiverBlockData
        {
            isRiver = true,
            previousRiverDirection = previous,
            nextRiverDirection = next,
            firstMergeDirection = firstMerge,
            secondMergeDirection = secondMerge,
        };
    }

    [Theory]
    [InlineData(Direction.NoDirection, Direction.left, "riverStartSpriteRight")]
    [InlineData(Direction.NoDirection, Direction.down, "riverStartSprite")]
    [InlineData(Direction.up, Direction.NoDirection, "riverEndSpriteUp")]
    [InlineData(Direction.left, Direction.right, "riverStraightSpriteHorizontal")]
    [InlineData(Direction.down, Direction.up, "riverStraightSprite")]
    [InlineData(Direction.up, Direction.right, "riverBendSpriteDL")]
    [InlineData(Direction.right, Direction.down, "riverBendSprite")]
    public void DetermineSprite_MatchesUnityRules(Direction previous, Direction next, string expected)
    {
        Assert.Equal(expected, new RiverSpriteManager().DetermineSprite(River(previous, next)));
    }

    [Fact]
    public void DetermineSprite_Merges()
    {
        var manager = new RiverSpriteManager();
        Assert.Equal("riverQuadSprite", manager.DetermineSprite(River(Direction.up, Direction.down, Direction.left, Direction.right)));
        Assert.Equal("riverTripleSprite2", manager.DetermineSprite(River(Direction.up, Direction.down, Direction.left)));

        // 2-connection river blocks with merge directions must return straight or bend, never triple
        Assert.Equal("riverBendSpriteUR", manager.DetermineSprite(River(Direction.NoDirection, Direction.down, Direction.left)));
        Assert.Equal("riverBendSprite", manager.DetermineSprite(River(Direction.NoDirection, Direction.down, Direction.right)));
        Assert.Equal("riverBendSpriteDL", manager.DetermineSprite(River(Direction.up, Direction.NoDirection, Direction.right)));
        Assert.Equal("riverStraightSprite", manager.DetermineSprite(River(Direction.up, Direction.down, Direction.down)));
    }
}
