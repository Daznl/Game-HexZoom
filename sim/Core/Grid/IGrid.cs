using System.Collections.Generic;
using static MapData;

// The shape of the world: every question the simulation asks about where tiles are and how they
// join. The simulation never does this maths itself, so the map can change shape (the square map
// it was written for, a hex planet with no edges) without the simulation changing.
//
// Tiles are named by two numbers (x, y); what they mean is the grid's business. Everything that
// lists tiles gives only places that exist, always in the same order: that order decides which of
// two equally good tiles wins and the order dice are rolled in, so it is part of the answer.
public interface IGrid
{
    // ---- Places ----

    // Whether a place exists.
    bool Contains(int x, int y);
    // How many tiles there are, and a stable number for each (0 to Count - 1), and back.
    int Count { get; }
    int Index(int x, int y);
    (int x, int y) TileAt(int index);

    // ---- How far apart ----

    // In steps: the tiles a walker crosses, side to side.
    int Steps(int ax, int ay, int bx, int by);
    // In a straight line, in tiles.
    float Straight(int ax, int ay, int bx, int by);
    // In a box: the larger of the two ways apart (a square block of tiles round a place).
    int Box(int ax, int ay, int bx, int by);
    // Of a group of tiles, the one nearest its middle (the first of them on a tie).
    GenericCoordinate Central(IReadOnlyList<GenericCoordinate> tiles);

    // ---- Neighbours ----

    // The ways out of a tile, side by side, numbered 0 to Sides - 1.
    int Sides { get; }
    // The tile through side `side` (it may not exist), and the side that leads back.
    (int x, int y) Neighbour(int x, int y, int side);
    int Opposite(int side);
    // The side from a tile to a neighbour of it (-1 if they aren't neighbours).
    int SideTo(int ax, int ay, int bx, int by);
    // The neighbours that exist, in side order.
    IEnumerable<(int x, int y)> Neighbours(int x, int y);
    // The tiles touching it, by a side or a corner, that exist.
    IEnumerable<(int x, int y)> Touching(int x, int y);

    // ---- Within reach ----

    // Every tile at most `reach` steps away, the tile itself included.
    IEnumerable<(int x, int y)> Within(int x, int y, int reach);
    // Every tile exactly `steps` steps away.
    IEnumerable<(int x, int y)> Ring(int x, int y, int steps);
    // Every tile in the box `reach` round it (Box distance at most reach).
    IEnumerable<(int x, int y)> WithinBox(int x, int y, int reach);
    // Every tile in the round area of `radius` round it (what is seen from a place).
    IEnumerable<(int x, int y)> WithinCircle(int x, int y, int radius);

    // ---- Going places ----

    // The next tile from (x, y) on the way to (tx, ty) (itself when there).
    (int x, int y) StepTowards(int x, int y, int tx, int ty);
    // The tiles walked from a to b, one step at a time: b included, a not.
    IEnumerable<(int x, int y)> Walk(int ax, int ay, int bx, int by);
    // Where someone is a share `along` (0 to 1) of the straight way from a to b.
    (int x, int y) Along(int ax, int ay, int bx, int by, float along);
    // The tile `distance` tiles out from (x, y) on a bearing (radians, 0 along +x).
    (int x, int y) OnBearing(int x, int y, double angle, int distance);
    // Which way b lies from a, in words ("north-east"; "" for the same tile).
    string Compass(int ax, int ay, int bx, int by);
}
