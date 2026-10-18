using System.Collections.Generic;
using static MapData;

// Which terrain the map draws where (docs/MAP_ART_PLAN.md). Water is painted by a shader from
// WaterDepth. Each land terrain is one layer of 16 corner tiles drawn on a grid offset by half a
// tile, so each drawn tile sits where four cells meet and takes their terrains as its corners.
// A layer counts a cell as "on" when the layer is the cell's terrain or one of its ancestors
// (Parent); layers are drawn in Layers order, so higher ground lays its edge over lower ground and
// no drawn tile ever has to show three terrains.
public static class TerrainLayering
{
    // Drawing order, lowest first.
    public static readonly Blocktype[] Layers =
    {
        Blocktype.Sand, Blocktype.Swamplowland, Blocktype.Lowland, Blocktype.Swamp, Blocktype.DryLand,
        Blocktype.Land, Blocktype.Hill, Blocktype.Highland, Blocktype.Mountain, Blocktype.Snow, Blocktype.Peak,
    };

    // The terrain each one sits on. Sand sits on water and is under all land, so its edge is the coast.
    private static readonly Dictionary<Blocktype, Blocktype> Parent = new Dictionary<Blocktype, Blocktype>
    {
        { Blocktype.Swamplowland, Blocktype.Sand },
        { Blocktype.Lowland, Blocktype.Sand },
        { Blocktype.DryLand, Blocktype.Sand },
        { Blocktype.Swamp, Blocktype.Swamplowland },
        { Blocktype.Land, Blocktype.Lowland },
        { Blocktype.Hill, Blocktype.Land },
        { Blocktype.Highland, Blocktype.Hill },
        { Blocktype.Mountain, Blocktype.Highland },
        { Blocktype.Snow, Blocktype.Mountain },
        // Peaks sit on snow, so a peak in a snowfield has no bare rock round it (elsewhere it gets a
        // thin snowy fringe).
        { Blocktype.Peak, Blocktype.Snow },
    };

    public static bool IsWater(Blocktype type) =>
        type == Blocktype.Water || type == Blocktype.Shallowwater || type == Blocktype.Deepwater || type == Blocktype.Nothing;

    // True when layer is drawn under (or as) a cell of this terrain.
    public static bool OnChain(Blocktype cell, Blocktype layer)
    {
        if (IsWater(cell)) return false;
        Blocktype t = cell;
        while (true)
        {
            if (t == layer) return true;
            if (!Parent.TryGetValue(t, out t)) return false;
        }
    }

    // The tile of a layer whose corners are these cells: NW*8 + NE*4 + SW*2 + SE*1 (1 = on).
    // 0 means nothing to draw, 15 the layer's full tile.
    public static int CornerCode(Blocktype layer, Blocktype nw, Blocktype ne, Blocktype sw, Blocktype se) =>
        CornerCode(OnChain(nw, layer), OnChain(ne, layer), OnChain(sw, layer), OnChain(se, layer));

    public static int CornerCode(bool nw, bool ne, bool sw, bool se) =>
        (nw ? 8 : 0) + (ne ? 4 : 0) + (sw ? 2 : 0) + (se ? 1 : 0);

    // The Snow layer also lies over snow-covered land, hill and highland (drawn on top of their
    // own layers, so the ground's edges stay underneath).
    public static bool OnSnowLayer(Blocktype cell, bool snowCovered) =>
        OnChain(cell, Blocktype.Snow) || (snowCovered && !IsWater(cell));

    // Ids of the territories with the Mountain biome; their mountains and highlands get snowy
    // symbols on the map.
    public static HashSet<int> MountainBiomeTerritories(World world)
    {
        var ids = new HashSet<int>();
        if (world?.territory == null) return ids;
        foreach (Territory t in world.territory)
        {
            if (t != null && t.biome == "Mountain") ids.Add(t.id);
        }
        return ids;
    }

    // Water depth at a cell centre for the water shader: 0 deep, 1 water, 2 shallow, 3 land.
    public static float WaterDepth(Blocktype type)
    {
        switch (type)
        {
            case Blocktype.Deepwater:
            case Blocktype.Nothing: return 0f;
            case Blocktype.Water: return 1f;
            case Blocktype.Shallowwater: return 2f;
            default: return 3f;
        }
    }
}
