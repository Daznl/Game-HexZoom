using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using static MapData;

namespace SimPlanet
{
    /// <summary>
    /// What a map holds, counted over its blocks, for holding a planet's up beside Aethelgard's (the owner's flat map the
    /// simulation was balanced on). Shares are of the land unless it says otherwise.
    /// </summary>
    public sealed class BlockCensus
    {
        public string Name;
        public int Tiles;
        public readonly List<(string row, double value)> Rows = new List<(string, double)>();

        private static bool IsWater(Block b) => b.isOcean || b.isLake || b.blockType == Blocktype.Water
            || b.blockType == Blocktype.Shallowwater || b.blockType == Blocktype.Deepwater || b.blockType == Blocktype.Nothing;

        public static BlockCensus Of(string name, IEnumerable<Block> blocks)
        {
            var all = blocks.ToList();
            var land = all.Where(b => !IsWater(b)).ToList();
            var water = all.Where(IsWater).ToList();
            double L = land.Count == 0 ? 1 : land.Count;
            double Share(IEnumerable<Block> of, System.Func<Block, bool> test) => 100.0 * of.Count(test) / (of.Count() == 0 ? 1 : of.Count());
            double Average(IEnumerable<Block> of, System.Func<Block, bool> has, System.Func<Block, int> amount)
            {
                var some = of.Where(has).ToList();
                return some.Count == 0 ? 0 : some.Average(amount);
            }

            var census = new BlockCensus { Name = name, Tiles = all.Count };
            void Add(string row, double value) => census.Rows.Add((row, value));
            Add("land share of the map %", 100.0 * land.Count / all.Count);
            Add("water share of the map %", 100.0 * water.Count / all.Count);
            Add("  of which lakes (of the water) %", Share(water, b => b.isLake));
            Add("desert (sand + dry land) %", Share(land, b => b.blockType == Blocktype.Sand || b.blockType == Blocktype.DryLand));
            Add("snow (snow tiles) %", Share(land, b => b.blockType == Blocktype.Snow));
            Add("under snow cover %", Share(land, b => b.isSnowCovered));
            Add("mountain + peak %", Share(land, b => b.blockType == Blocktype.Mountain || b.blockType == Blocktype.Peak));
            Add("hill + highland %", Share(land, b => b.blockType == Blocktype.Hill || b.blockType == Blocktype.Highland));
            Add("land + lowland %", Share(land, b => b.blockType == Blocktype.Land || b.blockType == Blocktype.Lowland));
            Add("swamp %", Share(land, b => b.blockType == Blocktype.Swamp || b.blockType == Blocktype.Swamplowland));
            Add("wood (tiles with trees) %", Share(land, b => b.hasWood || b.hasBonusWood));
            Add("  richness of a wooded tile", Average(land, b => b.hasWood || b.hasBonusWood, b => b.resourcesAmount[2] + b.resourcesAmount[3]));
            Add("game %", Share(land, b => b.hasBonusFood));
            Add("  richness of a game tile", Average(land, b => b.hasBonusFood, b => b.resourcesAmount[1]));
            Add("river tiles %", Share(land, b => b.isRiver));
            Add("  of which big or great rivers %", land.Any(b => b.riverSize >= 0) ? Share(land, b => b.isRiver && b.riverSize >= 2) : double.NaN);
            Add("ore (iron, copper, tin, coal) %", Share(land, b => b.hasMainOre || b.hasBonusOre));
            Add("  of which main ore %", Share(land, b => b.hasMainOre));
            Add("  richness of an ore tile", Average(land, b => b.hasMainOre || b.hasBonusOre, b => b.resourcesAmount[4] + b.resourcesAmount[5]));
            Add("rare stones %", Share(land, b => b.hasLuxuryResource));
            Add("  richness of a stone tile", Average(land, b => b.hasLuxuryResource, b => b.resourcesAmount[6]));
            Add("coast (land beside the sea) %", Share(land, b => b.isCoast));
            Add("land tiles beside a lake %", 0); // filled by the planet's own count where a grid is at hand
            return census;
        }

        /// <summary>Several censuses side by side, one column each.</summary>
        public static string Table(IReadOnlyList<BlockCensus> columns)
        {
            var sb = new StringBuilder();
            int width = columns[0].Rows.Max(r => r.row.Length) + 2;
            sb.Append("".PadRight(width));
            foreach (var c in columns) sb.Append(c.Name.PadLeft(12));
            sb.AppendLine();
            sb.Append("tiles".PadRight(width));
            foreach (var c in columns) sb.Append(c.Tiles.ToString(CultureInfo.InvariantCulture).PadLeft(12));
            sb.AppendLine();
            for (int i = 0; i < columns[0].Rows.Count; i++)
            {
                if (columns[0].Rows[i].row.StartsWith("land tiles beside a lake")) continue;
                sb.Append(columns[0].Rows[i].row.PadRight(width));
                foreach (var c in columns) sb.Append((double.IsNaN(c.Rows[i].value) ? "n/a" : c.Rows[i].value.ToString("0.0", CultureInfo.InvariantCulture)).PadLeft(12));
                sb.AppendLine();
            }
            return sb.ToString();
        }
    }
}
