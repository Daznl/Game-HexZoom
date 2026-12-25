using System.Text;

namespace HexZoom.Cli;

/// <summary>hexzoom fish: where each fish and the coral reefs are on a world (HexZoom.Core's Sealife), in figures.</summary>
public static class FishRanges
{
    public static string Run(HexWorld world)
    {
        WorldMap map = world.Map;
        const int level = Sealife.Level;
        Land[] lands = map.Lands[level];
        WaterKind[] waters = map.Waters[level];
        int count = lands.Length;
        var sea = Enumerable.Range(0, count).Where(n => lands[n] <= Land.ShallowWater && waters[n] == WaterKind.Ocean).ToList();
        var shelf = sea.Where(n => lands[n] == Land.ShallowWater).ToList();
        int[] fish = map.Fish;
        bool[] reefs = map.Reefs;

        var sb = new StringBuilder();
        int reef = reefs.Count(r => r);
        sb.AppendLine($"Coral reefs: {reef:N0} hexes, {100.0 * reef / Math.Max(1, sea.Count):0.00}% of the sea, "
            + $"{100.0 * reef / Math.Max(1, shelf.Count):0.0}% of its shallows");
        sb.AppendLine("Fish             in the sea  in rivers and lakes");
        for (int kind = 0; kind < Sealife.Kinds; kind++)
        {
            int bit = 1 << kind;
            int salt = sea.Count(n => (fish[n] & bit) != 0);
            int fresh = Enumerable.Range(0, count).Count(n => (fish[n] & bit) != 0) - salt;
            sb.AppendLine($"{Sealife.Names[kind],-16}{salt,11:N0}{fresh,21:N0}");
        }
        return sb.ToString();
    }
}
