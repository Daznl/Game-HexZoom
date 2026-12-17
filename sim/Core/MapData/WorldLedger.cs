using System.Collections.Generic;
using System.Linq;

// The world's books (see race-progression/docs/RESOURCES_PLAN.md, "The world ledger"): every way
// stuff enters what the world holds (a tile's opening stock, growth, things made) or leaves it
// (eaten, rotted, burnt, built into buildings, used to make something), by material and reason.
// Moving stuff (tile to store, store to store, onto a traveller's back) isn't booked: it stays in
// the world. So at any moment, everything held (Races: LedgerCheck) must equal the sum of the
// flows. Stuff that still appears from nothing is booked under a reason starting "from nothing",
// so the books balance and the report lists what is left to fix.
public class WorldLedger
{
    public const string FromNothing = "from nothing";

    public readonly Dictionary<(string material, string reason), double> Flows = new Dictionary<(string, string), double>();

    // What shocks have done that isn't a material: plots drowned, families gone (Races: Shocks).
    public readonly Dictionary<(string shock, string what), double> Tallies = new Dictionary<(string, string), double>();

    public void Tally(string shock, string what, double amount) =>
        Tallies[(shock, what)] = Tallies.GetValueOrDefault((shock, what)) + amount;

    public void In(string material, string reason, double amount)
    {
        if (amount == 0) return;
        Flows[(material, reason)] = Flows.GetValueOrDefault((material, reason)) + amount;
    }

    public void Out(string material, string reason, double amount) => In(material, reason, -amount);

    // What the books say the world holds of a material.
    public double Net(string material) => Flows.Where(kv => kv.Key.material == material).Sum(kv => kv.Value);

    public IEnumerable<string> Materials => Flows.Keys.Select(k => k.material).Distinct().OrderBy(m => m);
}
