using System;
using System.Collections.Generic;
using static MapData;

namespace SimPlanet
{
    /// <summary>
    /// Who each tile belongs to, for showing borders. The simulation has no live territory (a homeland is only where a race starts), so
    /// this is worked out from the settlements: each grows its claim at the same pace through one queue, rough and wet ground costing
    /// more (the costs of the homelands, PlanetTuning), up to a reach that grows with its size, and a tile goes to whoever reaches it
    /// cheapest, then to the lowest race. Water and ice belong to nobody. Nothing here is ever read by the simulation.
    /// </summary>
    public static class Claims
    {
        /// <summary>How many steps over open ground a settlement of each size (1 camp to 5 great city) claims.</summary>
        public static readonly int[] ReachBySize = { 0, 2, 3, 4, 5, 6 };

        public static byte[] Compute(PlanetWorld planet, IReadOnlyList<TownInfo> towns)
        {
            int count = planet.Grid.Count;
            var owner = new byte[count];
            // Each claim carries what is left of its reach, so a city's claim goes further than a camp's beside it.
            var queue2 = new PriorityQueue<(int tile, int race, long left), (long cost, int race, int tile)>();
            foreach (TownInfo town in towns)
                queue2.Enqueue((town.Tile, town.Race, ReachBySize[Math.Clamp(town.Level, 1, 5)] * (long)PlanetTuning.StepCost), (0, town.Race, town.Tile));

            var grid = planet.Grid;
            while (queue2.TryDequeue(out var item, out var key))
            {
                if (owner[item.tile] != 0) continue;
                owner[item.tile] = (byte)(item.race + 1);
                for (int side = 0; side < 6; side++)
                {
                    int next = grid.NeighbourNumber(item.tile, side);
                    if (owner[next] != 0) continue;
                    Block block = planet.Blocks[next];
                    if (ExpeditionManager.IsWater(block) || block.blockType == Blocktype.Snow) continue;
                    long step = Cost(block);
                    if (step > item.left) continue;
                    queue2.Enqueue((next, item.race, item.left - step), (key.cost + step, item.race, next));
                }
            }
            return owner;
        }

        /// <summary>What it costs to claim a tile: the homelands' costs.</summary>
        public static int Cost(Block b)
        {
            int cost = PlanetTuning.StepCost;
            switch (b.blockType)
            {
                case Blocktype.Mountain: cost += PlanetTuning.MountainCost; break;
                case Blocktype.Peak: cost += PlanetTuning.PeakCost; break;
                case Blocktype.Highland: cost += PlanetTuning.HighlandCost; break;
                case Blocktype.Hill: cost += PlanetTuning.HillCost; break;
                case Blocktype.Swamp: case Blocktype.Swamplowland: cost += PlanetTuning.SwampCost; break;
                case Blocktype.Sand: case Blocktype.DryLand: cost += PlanetTuning.DesertCost; break;
            }
            if (b.isRiver && b.riverSize >= 2) cost += b.riverSize >= 3 ? PlanetTuning.GreatRiverCost : PlanetTuning.BigRiverCost;
            if (b.isSnowCovered) cost += PlanetTuning.SnowCoverCost;
            return cost;
        }
    }
}
