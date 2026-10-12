using System.Collections.Generic;
using System.Linq;

// What a race's settlements bought and sold on the market, this year and last (see Market,
// docs/WEALTH.md), and the goods on the road. Trades between the race's own settlements count
// once, as bought, when the carriers set out.
public class MarketLedger
{
    public List<Caravan> Caravans { get; } = new List<Caravan>();

    public sealed class Year
    {
        public int Number = -1;
        // Units and wealth per item: bought from the race's own settlements, from other races, and
        // sold to other races.
        public readonly Dictionary<string, (float units, float paid)> Own = new Dictionary<string, (float, float)>();
        public readonly Dictionary<string, (float units, float paid)> Imported = new Dictionary<string, (float, float)>();
        public readonly Dictionary<string, (float units, float paid)> Exported = new Dictionary<string, (float, float)>();
        // Wealth each settlement spent and earned.
        public readonly Dictionary<Town, (float spent, float earned)> Towns = new Dictionary<Town, (float, float)>();

        public float OwnPaid => Own.Values.Sum(v => v.paid);
        public float ImportPaid => Imported.Values.Sum(v => v.paid);
        public float ExportPaid => Exported.Values.Sum(v => v.paid);
    }

    public Year This { get; private set; } = new Year();
    public Year Last { get; private set; } = new Year();

    // This year's record, or an empty one when nothing has been traded yet this year.
    public Year Current(int year) => This.Number == year ? This : new Year { Number = year };

    // "1,240 ore, 300 wood, 40 tools (2,310)": the most-paid items of a table, and the wealth paid.
    public static string Describe(Dictionary<string, (float units, float paid)> table, int count = 4)
    {
        if (table.Count == 0) return "nothing";
        var top = table.OrderByDescending(kv => kv.Value.paid).Take(count).Select(kv => $"{kv.Value.units:N0} {kv.Key.Replace('_', ' ')}");
        return $"{string.Join(", ", top)}{(table.Count > count ? ", ..." : "")} ({table.Values.Sum(v => v.paid):N0})";
    }

    public void Record(int year, Market.Deal deal)
    {
        if (This.Number != year)
        {
            if (This.Number >= 0) Last = This;
            This = new Year { Number = year };
        }
        bool buying = deal.BuyerRace.market == this;
        var table = deal.SameRace ? This.Own : buying ? This.Imported : This.Exported;
        var (units, paid) = table.GetValueOrDefault(deal.Item.Id);
        table[deal.Item.Id] = (units + deal.Amount, paid + deal.Paid);

        Town mine = buying ? deal.Buyer : deal.Seller;
        var (spent, earned) = This.Towns.GetValueOrDefault(mine);
        This.Towns[mine] = buying ? (spent + deal.Paid, earned) : (spent, earned + deal.Paid);
        if (deal.SameRace)
        {
            var (s2, e2) = This.Towns.GetValueOrDefault(deal.Seller);
            This.Towns[deal.Seller] = (s2, e2 + deal.Paid);
        }
    }
}
