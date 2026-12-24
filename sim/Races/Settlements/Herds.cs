using System;
using System.Collections.Generic;
using System.Linq;

// Herds are animals (package L4, docs/DECISIONS.md 139 on). A pasture holds a counted herd: caught from the wild game round
// about and driven to it, or driven in from another pasture, never made from nothing. It breeds once a year, starves in a short winter, falls to murrain,
// is held to what the pasture carries, and its herders live off it. Every animal in or out of the world is booked in the Ledger.
public static class Herds
{
    // Animals one pasture slot carries, and one herder tends: a whole pasture's.
    public const int PerSlot = 8, PerHerder = 3 * PerSlot;
    // Animals one slot of field feeds the year round, on its fallow and the stubble. Half the fields rest in a year, so a resting
    // slot carries twice this, as much as the same ground under grass does.
    public const int PerFieldSlot = 4;
    // How full a new pasture is reckoned to be, over its first ten years: it is stocked to half its room, and breeds from there.
    public const float NewShare = 0.75f;
    // Selective breeding adds this share to the yearly growth.
    public const float BreedingBonus = 1.2f;
    // Winter: a settlement with less food than this many days at the start of it has no fodder to spare.
    public const int FodderDays = 90;
    public const float WinterLoss = 0.15f, HardWinterLoss = 0.40f;
    // The share of an untended herd (nobody works the land) that strays or dies in a year.
    public const float StrayLoss = 0.40f;
    // How far animals are driven between settlements, in tiles.
    public const float DriveRange = 30f;
    // How far off wild animals are caught to be driven to a pasture, in tiles.
    public const int CatchRange = 6;
    // Hides and wool a herder with a full pasture brings in a day.
    public const float HidesPerHerder = 0.6f, WoolPerHerder = 3f;

    public const string FromHerd = "from the herd";

    public static float Growth(HerdSpecies s) => s switch { HerdSpecies.Sheep => 0.20f, HerdSpecies.Pigs => 0.25f, _ => 0.10f };

    // What one beast is worth, in the units of the tile's game stock and, butchered, in food.
    public static int Meat(HerdSpecies s) => s switch { HerdSpecies.Sheep => 25, HerdSpecies.Pigs => 35, HerdSpecies.Horses => 80, _ => 100 };
    private static float Hides(HerdSpecies s) => s switch { HerdSpecies.Cattle => 4f, HerdSpecies.Horses => 3f, _ => 1f };
    private static float Price(HerdSpecies s) => s switch { HerdSpecies.Sheep => 2f, HerdSpecies.Pigs => 2f, HerdSpecies.Horses => 10f, _ => 6f };
    public static string Name(HerdSpecies s) => s switch { HerdSpecies.Sheep => "sheep and goats", HerdSpecies.Pigs => "pigs", HerdSpecies.Horses => "horses", _ => "cattle" };

    public static int Room(Site site) => site.Capacity == 0 ? 0 : site.Capacity * PerSlot + site.Herd.Stubble;

    // The share of a full load the herder in this place brings in: how many of the animals one can tend are left for them, and how
    // grown they are. The first place tends a pasture's own; the next are work only where the fields feed more.
    public static float Share(Site site, int slot)
    {
        Herd herd = site?.Herd;
        // One beast is nobody's work.
        if (herd == null || herd.Animals < 2) return 0f;
        int left = herd.Animals - slot * PerHerder;
        // A few over are no work for another.
        if (slot > 0 && left < PerSlot) return 0f;
        return Math.Min(left, PerHerder) / (float)PerHerder * (0.5f + 0.5f * herd.Age);
    }

    // ---- Where animals can come from ----

    private static bool Keeps(RaceManager race, HerdSpecies species) =>
        species != HerdSpecies.Horses || race.technology?.Knows("horseback_riding") == true;

    // What can be tamed on the tile: the kind asked for, or for none the first of cattle, sheep, pigs and horses
    // living there. Where the animals aren't known at all (square maps), game is taken for sheep and goats.
    private static HerdSpecies Wild(RaceManager race, TileStock stock, HerdSpecies now)
    {
        if (stock.Animals == 0)
        {
            if (race.technology?.AnimalsAtHand != 0) return HerdSpecies.None;
            return now == HerdSpecies.None ? HerdSpecies.Sheep : now;
        }
        bool Lives(params Animal[] wild) => wild.Any(a => Animals.Has(stock.Animals, a));
        foreach (HerdSpecies s in new[] { HerdSpecies.Cattle, HerdSpecies.Sheep, HerdSpecies.Pigs, HerdSpecies.Horses })
        {
            if (now != HerdSpecies.None && s != now || !Keeps(race, s)) continue;
            bool here = s switch
            {
                HerdSpecies.Cattle => Lives(Animal.WildCattle, Animal.WaterBuffalo, Animal.WildCamel),
                HerdSpecies.Sheep => Lives(Animal.WildSheep, Animal.WildGoat, Animal.Guanaco, Animal.Reindeer),
                HerdSpecies.Pigs => Lives(Animal.WildBoar),
                _ => Lives(Animal.WildHorse, Animal.WildAss),
            };
            if (here) return s;
        }
        return HerdSpecies.None;
    }

    // Where animals for this pasture can be caught: the nearest ground the race works, the pasture's own first, that has a
    // kind the race can keep (the herd's own, if it has one) and more than the last few of it.
    private static bool CanTame(RaceManager race, TileStock stock, out HerdSpecies species, out TileStock source)
    {
        species = HerdSpecies.None;
        source = null;
        if (race.technology?.Knows("animal_taming") != true) return false;
        HerdSpecies now = stock.Pasture.Herd.Animals > 0 ? stock.Pasture.Herd.Species : HerdSpecies.None;
        if (Catchable(race, stock, now, out species)) { source = stock; return true; }
        if (race.gameManager?.Land == null) return false;
        IGrid grid = race.Grid;
        foreach (var (x, y) in race.jobManager.WorkedTiles.Where(t => grid.Steps(stock.X, stock.Y, t.x, t.y) <= CatchRange)
                                                         .OrderBy(t => grid.Steps(stock.X, stock.Y, t.x, t.y)).ThenBy(t => t.x).ThenBy(t => t.y))
        {
            if (race.gameManager.Land.At(x, y) is not TileStock wild || !Catchable(race, wild, now, out species)) continue;
            source = wild;
            return true;
        }
        return false;
    }

    // Whether the tile's game can spare one more to be caught, of the kind the herd has.
    private static bool Catchable(RaceManager race, TileStock wild, HerdSpecies now, out HerdSpecies species)
    {
        species = Wild(race, wild, now);
        // The last of the wild ones are left alone.
        return species != HerdSpecies.None && wild.Game - Meat(species) >= Land.GoneShare * wild.GameFull;
    }

    // Whether a herd has animals to spare for another pasture: more than a slot's worth and over half its room.
    private static int Spare(Site site) => site.Herd.Animals <= PerSlot ? 0 : Math.Max(0, site.Herd.Animals - Room(site) / 2);

    // Whether the race has a herd anywhere it works with animals to spare.
    public static bool HasSpare(RaceManager race) =>
        race.gameManager?.Land != null && race.jobManager.WorkedTiles.Any(t => race.gameManager.Land.At(t.x, t.y) is TileStock s && Spare(s.Pasture) > 0);

    // What further room here would add, as a share of a full herder's load, going by the animals that will be there: a new
    // pasture that can be stocked, or one more slot where the herd has filled the old. 0 if it would stand empty.
    public static float Promise(RaceManager race, TileStock stock, bool spare)
    {
        Site site = stock.Pasture;
        if (site.Capacity == 0) return spare || CanTame(race, stock, out _, out _) ? NewShare : 0f;
        return site.Herd.Animals >= Room(site) - PerSlot / 2 ? PerSlot / (float)PerHerder : 0f;
    }

    // ---- The month ----

    private sealed class Pen
    {
        public TileStock Stock;
        public RaceManager Owner;
        public Town Town;
        public Site Site => Stock.Pasture;
        public Herd Herd => Stock.Pasture.Herd;
    }

    // Once a month for the whole world, before the races' months.
    public static void Month(GameManager game, RaceDataHolder holder, TimeCounter clock)
    {
        int month = Sites.MonthOfYear(clock);
        List<RaceManager> races = holder?.raceManagersList.Where(r => r.jobManager != null && r.aliveCharacters.Characters.Count > 0).ToList()
                                  ?? new List<RaceManager>();
        // In a fixed order, as the dice are rolled herd by herd.
        var pens = new List<Pen>();
        foreach (TileStock stock in game.Land.Tiles.Values.Where(s => s.Pasture.Standing || s.Pasture.Herd.Animals > 0)
                                                          .OrderBy(s => s.X).ThenBy(s => s.Y))
        {
            var pen = new Pen { Stock = stock, Owner = races.FirstOrDefault(r => r.jobManager.IsWorked(stock.X, stock.Y)) };
            pen.Town = pen.Owner?.jobManager.TownOfTile(stock.X, stock.Y);
            pens.Add(pen);
        }

        Graze(game, pens);
        foreach (Pen pen in pens)
        {
            // A herd without pasture dies off.
            if (!pen.Site.Standing)
            {
                Remove(game, pen, pen.Herd.Animals, "died without pasture");
                continue;
            }
            if (pen.Owner == null || pen.Town == null)
            {
                Remove(game, pen, pen.Herd.Animals - Room(pen.Site), "died without pasture");
                if (month == 0) Lose(game, pen, StrayLoss, "strayed");
                continue;
            }
            if (month == 0) Breed(game, pen);
            else if (month == 3) Murrain(pen);
            else if (month == 9) Winter(game, pen);
            // What the pasture can't carry is driven to one that can, or butchered.
            int over = pen.Herd.Animals - Room(pen.Site);
            if (over > 0) Cull(game, pen, over - Drive(pen, pens, over));
        }

        foreach (Pen pen in pens)
        {
            if (pen.Town == null || !pen.Site.Standing || pen.Owner.technology?.Knows("husbandry") != true) continue;
            if (pen.Herd.Animals < Room(pen.Site) / 2) Tame(game, pen);
            if (pen.Herd.Animals < Room(pen.Site) / 4) Restock(pen, pens);
        }
    }

    // What the settlement's fields on this tile and beside it would feed of a new pasture's herd here, going shares with the pastures
    // that use them already.
    public static float StubbleFor(RaceManager race, Town town, int x, int y)
    {
        TileStock Ours(int tx, int ty) => race.jobManager.TownOfTile(tx, ty) == town ? race.gameManager.Land.At(tx, ty) : null;
        float feeds = 0f;
        foreach (var (fx, fy) in race.Grid.Neighbours(x, y).Append((x, y)))
        {
            if (Ours(fx, fy) is not TileStock field || !field.Field.Standing) continue;
            int users = race.Grid.Neighbours(fx, fy).Append((fx, fy))
                            .Count(t => Ours(t.Item1, t.Item2)?.Pasture is Site p && (p.Standing || p.Raising > 0));
            feeds += field.Field.Capacity * PerFieldSlot / (1f + users);
        }
        return feeds;
    }

    // The fields a settlement keeps up feed the herds of the pastures on their tile and beside it, shared between them.
    private static void Graze(GameManager game, List<Pen> pens)
    {
        var at = new Dictionary<(int, int), Pen>();
        foreach (Pen pen in pens)
        {
            pen.Herd.Stubble = 0;
            if (pen.Town != null && pen.Site.Standing) at[(pen.Stock.X, pen.Stock.Y)] = pen;
        }
        var fields = new HashSet<(int x, int y)>();
        foreach (Pen pen in at.Values)
        {
            fields.Add((pen.Stock.X, pen.Stock.Y));
            foreach (var (x, y) in game.Grid.Neighbours(pen.Stock.X, pen.Stock.Y)) fields.Add((x, y));
        }
        foreach (var (x, y) in fields)
        {
            if (game.Land.At(x, y) is not TileStock stock || !stock.Field.Standing) continue;
            int kept = Enumerable.Range(0, stock.Field.Capacity).Count(slot => Sites.StateOf(stock, stock.Field, slot) == SlotState.Standing);
            // Its own pasture first, for the odd one over.
            var by = game.Grid.Neighbours(x, y).Prepend((x, y)).Select(t => at.GetValueOrDefault((t.Item1, t.Item2)))
                         .Where(p => p != null && p.Owner.jobManager.TownOfTile(x, y) == p.Town).ToList();
            for (int i = 0; i < by.Count; i++) by[i].Herd.Stubble += (kept * PerFieldSlot + by.Count - 1 - i) / by.Count;
        }
    }

    private static void Add(Herd herd, int count, float age)
    {
        int total = herd.Animals + count;
        if (total > 0) herd.Age = (herd.Age * herd.Animals + age * count) / total;
        herd.Animals = total;
    }

    // Takes animals off a herd and out of the world.
    private static void Remove(GameManager game, Pen pen, int count, string why)
    {
        count = Math.Min(count, pen.Herd.Animals);
        if (count <= 0) return;
        pen.Herd.Animals -= count;
        if (pen.Herd.Animals == 0) pen.Herd.Carry = 0;
        game.Ledger.Out(Ledger.Livestock, why, count);
    }

    private static void Lose(GameManager game, Pen pen, float share, string why) =>
        Remove(game, pen, (int)Math.Ceiling(pen.Herd.Animals * share), why);

    // Spring: the young grow up and the year's young are born.
    private static void Breed(GameManager game, Pen pen)
    {
        Herd herd = pen.Herd;
        herd.Age = Math.Min(1f, herd.Age + 0.5f);
        if (herd.Animals < 2) return;
        float rate = Growth(herd.Species) * (pen.Owner.technology?.Knows("selective_breeding") == true ? BreedingBonus : 1f);
        herd.Carry += herd.Animals * rate;
        int born = (int)herd.Carry;
        herd.Carry -= born;
        Add(herd, born, 0f);
        game.Ledger.In(Ledger.Livestock, "bred", born);
    }

    private static void Murrain(Pen pen)
    {
        if (pen.Herd.Animals == 0 || pen.Owner.health == null) return;
        float share = pen.Owner.health.Murrain(pen.Herd.Animals, Room(pen.Site) / PerSlot);
        if (share <= 0f) return;
        int before = pen.Herd.Animals;
        Lose(pen.Owner.gameManager, pen, share, "murrain");
        pen.Owner.explorationManager?.Log($"{pen.Town.Name}: murrain took {before - pen.Herd.Animals} of its {before} {Name(pen.Herd.Species)}",
            null, pen.Stock.X, pen.Stock.Y);
    }

    private static void Winter(GameManager game, Pen pen)
    {
        if (pen.Herd.Animals == 0) return;
        float need = pen.Town.FoodState.Rations(Settlements.People(pen.Town, pen.Owner)) * pen.Owner.raceProperties.FoodConsumption * FodderDays;
        if (pen.Town.Store.Food >= need) return;
        bool hard = pen.Owner.resourceManager.HarvestFactor * Shocks.DroughtFactor(pen.Owner, pen.Town) < Shocks.PoorHarvestBelow;
        Lose(game, pen, hard ? HardWinterLoss : WinterLoss, "starved in winter");
    }

    // Moves surplus animals to the settlement's other pastures with room. Returns how many went.
    private static int Drive(Pen from, List<Pen> pens, int count)
    {
        int moved = 0;
        foreach (Pen to in pens)
        {
            if (moved >= count) break;
            if (to == from || to.Town != from.Town || !to.Site.Standing) continue;
            if (to.Herd.Animals > 0 && to.Herd.Species != from.Herd.Species) continue;
            int k = Math.Min(count - moved, Room(to.Site) - to.Herd.Animals);
            if (k <= 0) continue;
            Move(from, to, k);
            moved += k;
        }
        return moved;
    }

    private static void Move(Pen from, Pen to, int count)
    {
        to.Herd.Species = from.Herd.Species;
        Add(to.Herd, count, from.Herd.Age);
        from.Herd.Animals -= count;
    }

    // Raiders drive off a share of a settlement's animals: to their own settlement's pastures where there is room among their kind, and the
    // rest are butchered there. Returns how many went.
    public static int DriveOff(GameManager game, RaceManager owner, Town from, RaceManager raider, Town to, float share)
    {
        List<Pen> Pens(RaceManager race, Town town) => race.jobManager.WorkedTiles
            .Where(t => race.jobManager.TownOfTile(t.x, t.y) == town).OrderBy(t => t.x).ThenBy(t => t.y)
            .Select(t => game.Land.At(t.x, t.y)).Where(s => s != null && s.Pasture.Standing)
            .Select(s => new Pen { Stock = s, Owner = race, Town = town }).ToList();
        List<Pen> theirs = Pens(raider, to);
        int taken = 0;
        foreach (Pen pen in Pens(owner, from))
        {
            int left = (int)(pen.Herd.Animals * share);
            if (left <= 0) continue;
            taken += left;
            foreach (Pen pasture in theirs)
            {
                if (left <= 0) break;
                if (!Keeps(raider, pen.Herd.Species) || pasture.Herd.Animals > 0 && pasture.Herd.Species != pen.Herd.Species) continue;
                int k = Math.Min(left, Room(pasture.Site) - pasture.Herd.Animals);
                if (k <= 0) continue;
                Move(pen, pasture, k);
                left -= k;
            }
            // Eaten: the meat and hides go to the raiders.
            if (left > 0) Cull(game, pen, left, raider, to);
        }
        return taken;
    }

    // Butchered: the meat goes to the settlement's store and the hides to its workshops.
    private static void Cull(GameManager game, Pen pen, int count) => Cull(game, pen, count, pen.Owner, pen.Town);

    private static void Cull(GameManager game, Pen pen, int count, RaceManager owner, Town town)
    {
        count = Math.Min(count, pen.Herd.Animals);
        if (count <= 0) return;
        HerdSpecies species = pen.Herd.Species;
        Remove(game, pen, count, "culled");
        int food = count * Meat(species);
        town.Store.Food += food;
        game.Ledger.In(TradeMaterial.Food, FromHerd, food);
        if (owner.trades == null) return;
        float hides = count * Hides(species);
        owner.trades.AddMaterial(town, TradeMaterial.Hides, hides);
        game.Ledger.In(TradeMaterial.Hides, FromHerd, hides);
    }

    // One young animal a month is caught out of the tile's game until the pasture is half full.
    private static void Tame(GameManager game, Pen pen)
    {
        if (!CanTame(pen.Owner, pen.Stock, out HerdSpecies species, out TileStock source)) return;
        int units = Meat(species);
        source.Game -= units;
        source.GameTaken += units;
        game.Land.Regrowing.Add(source);
        game.Ledger.Out(Ledger.Game, "tamed", units);
        if (pen.Herd.Animals == 0)
        {
            pen.Herd.Species = species;
            pen.Owner.explorationManager?.Log($"{pen.Town.Name} began a herd of {Name(species)}, {(source == pen.Stock ? "caught on the spot" : "driven in from the wild")}", null, pen.Stock.X, pen.Stock.Y);
        }
        Add(pen.Herd, 1, 0f);
        game.Ledger.In(Ledger.Livestock, "tamed", 1);
    }

    // A nearly empty pasture is stocked from the nearest herd with animals to spare: a gift within the race, or bought from a
    // race it trades with.
    private static void Restock(Pen to, List<Pen> pens)
    {
        Town town = to.Town;
        foreach (Pen from in pens.Where(p => p != to && p.Town != null && Spare(p.Site) > 0)
                                 .OrderBy(p => p.Owner == to.Owner ? 0 : 1)
                                 .ThenBy(p => Market.Distance(to.Owner.Grid, town, p.Town)))
        {
            HerdSpecies species = from.Herd.Species;
            if (!Keeps(to.Owner, species) || to.Herd.Animals > 0 && to.Herd.Species != species) continue;
            if (Market.Distance(to.Owner.Grid, town, from.Town) > DriveRange) continue;
            bool own = from.Owner == to.Owner;
            if (!own && Market.RaceReach(to.Owner, from.Owner) <= 0f) continue;
            int k = Math.Min(Spare(from.Site), Room(to.Site) / 2 - to.Herd.Animals);
            if (!own)
            {
                k = Math.Min(k, (int)(town.Wealth / Price(species)));
                if (k <= 0) continue;
                town.Wealth -= k * Price(species);
                from.Town.Wealth += k * Price(species);
            }
            if (k <= 0) continue;
            Move(from, to, k);
            return;
        }
    }
}
