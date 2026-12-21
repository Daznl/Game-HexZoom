using System;
using System.Collections.Generic;
using System.Linq;

namespace SimPlanet
{
    /// <summary>
    /// Where the worn footpaths run over the small hexes (display only: the sim walks tile by tile). A path need not cross the
    /// exact middle of a tile, which may sit on a knoll or in a hollow: it passes the small hex of the tile that is most level
    /// with the tiles it goes on to. Where a road runs it keeps to the middle, so that the two meet.
    /// </summary>
    public sealed class Footpaths
    {
        private readonly Dictionary<(int link, int from, int to), List<int>> ways = new Dictionary<(int, int, int), List<int>>();

        /// <summary>The way of each link (Tracks.Link) as small hexes; a link with no way over land is left out.</summary>
        public List<List<int>> Lines(GameManager game, IEnumerable<int> worn)
        {
            IGrid grid = game.Grid;
            var links = new List<(int link, int a, int b)>();
            foreach (int link in worn.Distinct().OrderBy(k => k))
            {
                var (x, y) = grid.TileAt(link / 6);
                if ((game.roadLinks[x, y] & GameManager.RoadBit(link % 6)) != 0) continue;
                foreach (var (nx, ny) in grid.Neighbours(x, y))
                    if (grid.SideTo(x, y, nx, ny) == link % 6) links.Add((link, link / 6, grid.Index(nx, ny)));
            }
            var goes = new Dictionary<int, List<int>>();
            foreach (var (_, a, b) in links)
                foreach (var (tile, other) in new[] { (a, b), (b, a) })
                {
                    if (!goes.TryGetValue(tile, out List<int> to)) goes[tile] = to = new List<int>();
                    to.Add(other);
                }
            var node = goes.ToDictionary(g => g.Key, g => Node(game, g.Key, g.Value));

            var lines = new List<List<int>>();
            foreach (var (link, a, b) in links)
            {
                var key = (link, node[a], node[b]);
                if (!ways.TryGetValue(key, out List<int> way))
                    // Over the land as it is, not along the roads, so that a loaded save shows what was seen before it.
                    way = ways[key] = Roads.Route(game, a, b, int.MaxValue / 2, null, out _, node[a], node[b])?.cells;
                if (way != null) lines.Add(way);
            }
            return lines;
        }

        private static int Node(GameManager game, int tile, List<int> goes)
        {
            int middle = SmallGround.Middle(tile);
            var (x, y) = game.Grid.TileAt(tile);
            if (game.roadLinks[x, y] != 0) return middle;
            SmallGround small = game.small;
            int Uneven(int cell) => goes.Sum(other => Math.Abs(small.Heights[cell] - small.Heights[SmallGround.Middle(other)]));
            int best = middle, least = Uneven(middle);
            for (int cell = middle + 1; cell < middle + 7; cell++)
            {
                if (small.Land[cell] is SmallGround.Kind.Water or SmallGround.Kind.Peak || small.Rivers[cell] != 0) continue;
                int uneven = Uneven(cell);
                if (uneven < least) (best, least) = (cell, uneven);
            }
            return best;
        }
    }
}
