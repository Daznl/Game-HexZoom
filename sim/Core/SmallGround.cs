// A planet's small hexes (level 4), seven in each tile, for what is laid out finer than the tiles: roads. Small hex n lies
// in tile n / 7 and the middle one of tile t is t * 7. Read from the world, so never saved; a square map has none.
public sealed class SmallGround
{
    public enum Kind : byte { Open, Forest, Swamp, Rough, Water, Peak }

    public int[] Neighbours; // small hex n's neighbour in side d at 6n + d
    public int[] Heights;    // metres above sea level
    public Kind[] Land;
    public byte[] Rivers;    // the sides its river runs through, a bit for each, 0 for none
    public byte[] RiverSize; // 0 a stream, 1 to 3 a river and bigger

    // Which pairs of neighbouring tiles can be walked between, as found out (see Tracks.CanWalk). From the land, so not saved.
    public readonly System.Collections.Generic.Dictionary<long, bool> Walkable = new System.Collections.Generic.Dictionary<long, bool>();

    public static int Tile(int small) => small / 7;
    public static int Middle(int tile) => tile * 7;

    // The side of a on which b lies, or -1.
    public int SideTo(int a, int b)
    {
        for (int side = 0; side < 6; side++)
            if (Neighbours[a * 6 + side] == b) return side;
        return -1;
    }
}
