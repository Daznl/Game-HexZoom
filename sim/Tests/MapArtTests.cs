using System;
using Xunit;
using static MapData;

// Terrain layering and river/road piece shapes for the map art (docs/MAP_ART_PLAN.md).
public class MapArtTests
{
    [Fact]
    public void LandDrawsItsChainButNotOtherBranches()
    {
        Assert.True(TerrainLayering.OnChain(Blocktype.Land, Blocktype.Land));
        Assert.True(TerrainLayering.OnChain(Blocktype.Land, Blocktype.Lowland));
        Assert.True(TerrainLayering.OnChain(Blocktype.Land, Blocktype.Sand));
        Assert.False(TerrainLayering.OnChain(Blocktype.Land, Blocktype.Hill));
        Assert.False(TerrainLayering.OnChain(Blocktype.Land, Blocktype.Swamp));
        Assert.False(TerrainLayering.OnChain(Blocktype.Land, Blocktype.DryLand));
        Assert.True(TerrainLayering.OnChain(Blocktype.Peak, Blocktype.Hill));
        Assert.False(TerrainLayering.OnChain(Blocktype.Shallowwater, Blocktype.Sand));
    }

    [Fact]
    public void EveryLandTerrainHasALayerAndSandUnderIt()
    {
        foreach (Blocktype t in Enum.GetValues(typeof(Blocktype)))
        {
            if (TerrainLayering.IsWater(t)) continue;
            Assert.Contains(t, TerrainLayering.Layers);
            Assert.True(TerrainLayering.OnChain(t, Blocktype.Sand), $"{t} has no coast under it");
        }
    }

    [Fact]
    public void ParentsAreDrawnBeforeChildren()
    {
        var layers = TerrainLayering.Layers;
        for (int i = 0; i < layers.Length; i++)
            for (int j = 0; j < layers.Length; j++)
                if (i != j && TerrainLayering.OnChain(layers[i], layers[j]))
                    Assert.True(j < i, $"{layers[j]} must be drawn before {layers[i]}");
    }

    [Fact]
    public void HillNextToLandAndLowlandUsesOneTilePerLayer()
    {
        // NW hill, NE land, SW lowland, SE land.
        Blocktype nw = Blocktype.Hill, ne = Blocktype.Land, sw = Blocktype.Lowland, se = Blocktype.Land;
        Assert.Equal(15, TerrainLayering.CornerCode(Blocktype.Lowland, nw, ne, sw, se));
        Assert.Equal(8 + 4 + 1, TerrainLayering.CornerCode(Blocktype.Land, nw, ne, sw, se));
        Assert.Equal(8, TerrainLayering.CornerCode(Blocktype.Hill, nw, ne, sw, se));
        Assert.Equal(0, TerrainLayering.CornerCode(Blocktype.Highland, nw, ne, sw, se));
    }

    [Fact]
    public void PieceWithNoArmsIsEmpty()
    {
        Assert.Null(LinePieces.SignedDistance(0, 0, 0, 0, 2));
    }

    [Fact]
    public void PiecesJoinWithoutSeams()
    {
        const int s = LinePieces.Size;
        // A straight east-west piece and the piece to its right, which comes in from the left.
        float[] straight = LinePieces.SignedDistance(2, 2, 0, 0, 2);
        foreach (float[] next in new[]
        {
            LinePieces.SignedDistance(2, 2, 0, 0, 2),  // straight
            LinePieces.SignedDistance(0, 2, 2, 0, 2),  // bend left-up
            LinePieces.SignedDistance(0, 2, 0, 2, 2),  // bend left-down
            LinePieces.SignedDistance(2, 2, 2, 0, 2),  // junction
            LinePieces.SignedDistance(0, 2, 0, 0, 2),  // end
        })
        {
            for (int y = 0; y < s; y++)
            {
                float a = straight[y * s + s - 1], b = next[y * s];
                Assert.Equal(a <= 0, b <= 0);
                Assert.True(Math.Abs(a - b) < 0.75f, $"row {y}: {a} vs {b}");
            }
        }
    }

    [Fact]
    public void RiverWidensTowardsItsWiderEdge()
    {
        float[] f = LinePieces.SignedDistance(3, 1, 0, 0, 2);
        int Width(int x) { int n = 0; for (int y = 0; y < LinePieces.Size; y++) if (f[y * LinePieces.Size + x] <= 0) n++; return n; }
        Assert.True(Width(LinePieces.Size - 1) > Width(0));
    }
}
