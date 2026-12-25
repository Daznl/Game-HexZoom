using System;
using System.Collections.Generic;
using System.Linq;
using RaceProgression.Compat;
using static MapData;

// Raids between peoples (docs/DECISIONS.md 284; the hook of REAL_WORLD_PLAN.md, L6). Small parties, no war: nobody conquers anything.
// Once a year, when the harvest is in, a settlement that went hungry, has been short of room for years, or was raided itself may send a
// party against the nearest settlement of another people it knows. The party carries off food and beasts and burns fields; a few die.
// Walls, a watch and better weapons turn raids away, and a place that has been raided wants them (DefenceNeed).
public static class Raids
{
    // The month raiders go (0-11): the first of autumn, with the harvest coming in.
    public const int Month = 6;
    // How far a party goes, in tiles, and the fewest people of a settlement that sends one.
    public const int Reach = 15, MinPeople = 30;
    // A party: this share of the settlement's workers at home, no fewer and no more than these.
    public const float PartyShare = 0.25f;
    public const int MinParty = 5, MaxParty = 40;
    // The chance in a year that a settlement with a reason goes: the strongest reason counts. Peoples who trade go half as often.
    public const float HungryChance = 0.3f, RevengeChance = 0.3f, PressedChance = 0.1f, TradeFactor = 0.5f;
    // Years a raid is remembered: the victims may pay it back, and fear another.
    public const int Grudge = 10;
    // The share of the workers attacked who fight, taken unawares, and with a watch kept.
    public const float Surprised = 0.4f, Warned = 0.7f;
    // Deaths for each raider in the party, among the people raided and among the raiders, when a raid succeeds and when it is beaten off.
    public const float KilledWon = 0.12f, KilledLost = 0.04f, FallenWon = 0.03f, FallenLost = 0.10f;
    // The most a raid takes or destroys, before walls.
    public const float FoodShare = 0.3f, GoldShare = 0.5f, HerdShare = 0.3f, FieldShare = 1f / 3f;
    // Months a burnt field can't be worked: that year's crop is gone.
    public const int BurntMonths = 6;

    // Whether one people has raided another within memory.
    public static bool Hostile(RaceManager attacker, RaceManager other)
    {
        ShockState state = other.shocks ?? attacker.shocks;
        int since = other.timeCounter.currentYear - Grudge;
        return state != null && state.Log.Exists(s => s.Kind == ShockKind.Raid && s.By == attacker && s.Race == other && s.Year >= since);
    }

    // How well armed a people is, against one with stone and clubs.
    public static float Arms(TechnologyManager tech)
    {
        bool Knows(string id) => tech?.Knows(id) == true;
        return Knows("iron_weapons") ? 2f : Knows("bronze_weapons") ? 1.6f : Knows("bow_and_arrow") ? 1.25f : 1f;
    }

    // How many times harder walls make a place to take; what they save of its stores and fields goes by the same.
    public static float Walls(Town town) => town.Has("castle") ? 4f : town.Has("stone_walls") || town.Has("warded_walls") ? 3f : town.Has("palisade") ? 2f : 1f;

    // The chance the settlement sends a party against this people this year.
    public static float Chance(RaceManager race, Town town, RaceManager other)
    {
        float chance = Math.Max(town.HungryThisYear || town.FamineYears > 0 ? HungryChance : 0f,
                       Math.Max(Hostile(other, race) ? RevengeChance : 0f, Settlements.Pressed(town) ? PressedChance : 0f));
        return Market.RaceReach(race, other) > 0f ? chance * TradeFactor : chance;
    }

    // Those who can fight or go: the settlement's workers at home.
    private static List<Character> Able(RaceManager race, Town town) =>
        race.aliveCharacters.Workers.Where(c => !race.aliveCharacters.OnExpedition.Contains(c) && Settlements.HomeOf(c, race) == town).ToList();

    // The nearest settlement of another people the race knows that a party could reach, or null.
    private static (RaceManager race, Town town) Target(RaceManager race, Town from)
    {
        IGrid grid = race.Grid;
        bool boats = race.technology.Knows("rafts");
        return race.technology.Contacts.Where(o => o.aliveCharacters.Characters.Count > 0).OrderBy(o => o.InstanceId)
            .SelectMany(o => o.buildingManager.AllTowns.Where(t => t.FoodState.People > 0).Select(t => (race: o, town: t)))
            .Where(t => grid.Steps(from.Location.x, from.Location.y, t.town.Location.x, t.town.Location.y) <= Reach
                        && (boats || !Founding.CrossesWater(race, from.Location.x, from.Location.y, t.town.Location.x, t.town.Location.y)))
            .OrderBy(t => grid.Steps(from.Location.x, from.Location.y, t.town.Location.x, t.town.Location.y))
            .FirstOrDefault();
    }

    // Once a year for the whole world, race by race, so that the dice fall the same every time.
    public static void Year(GameManager game, List<RaceManager> races, Action<RaceManager, RaceManager, Town, string, bool> tell)
    {
        foreach (RaceManager race in races)
        {
            if (race.technology == null || race.technology.Contacts.Count == 0) continue;
            foreach (Town town in race.buildingManager.AllTowns)
            {
                if (town.FoodState.People < MinPeople) continue;
                var (other, target) = Target(race, town);
                if (target == null) continue;
                float chance = Chance(race, town, other);
                if (chance <= 0f || Rng.value >= chance) continue;
                Raid(game, race, town, other, target, tell);
            }
        }
    }

    // One raid. Returns whether it got through.
    public static bool Raid(GameManager game, RaceManager race, Town from, RaceManager other, Town target,
                            Action<RaceManager, RaceManager, Town, string, bool> tell = null)
    {
        List<Character> able = Able(race, from), defenders = Able(other, target);
        int party = Math.Min(MaxParty, (int)(able.Count * PartyShare));
        if (party < MinParty) return false;
        float walls = Walls(target);
        bool watch = target.Has("watch_post") || target.Has("palisade") || target.Has("stone_walls");
        float attack = party * Arms(race.technology);
        float defence = defenders.Count * (watch ? Warned : Surprised) * Arms(other.technology) * walls;
        bool won = Rng.value < attack / Math.Max(0.01f, attack + defence);

        int killed = Kill(other, defenders, party * (won ? KilledWon : KilledLost));
        int fallen = Kill(race, able.Take(party).ToList(), party * (won ? FallenWon : FallenLost));
        int food = 0, gold = 0, beasts = 0, burnt = 0;
        if (won)
        {
            // As much as they can carry home, of what isn't behind the walls.
            food = (int)Math.Min(Math.Max(0, target.Store.Food) * FoodShare / walls, (party - fallen) * Founding.Load(race, byBoat: false));
            target.Store.Food -= food;
            from.Store.Food += food;
            // Gold weighs next to nothing: whatever they find.
            gold = (int)(Math.Max(0, target.Store.Precious) * GoldShare / walls);
            target.Store.Precious -= gold;
            from.Store.Precious += gold;
            beasts = Herds.DriveOff(game, other, target, race, from, HerdShare / walls);
            burnt = Burn(game, other, target, FieldShare / walls);
        }
        Needs.Raided(other, target);
        game.Ledger.Tally(nameof(ShockKind.Raid), won ? "won" : "beaten off", 1);
        game.Ledger.Tally(nameof(ShockKind.Raid), "killed", killed + fallen);
        var spoils = new List<string>();
        if (food > 0) spoils.Add($"{food:N0} food");
        if (gold > 0) spoils.Add($"{gold:N0} gold");
        if (beasts > 0) spoils.Add($"{beasts} beast{(beasts == 1 ? "" : "s")}");
        string took = spoils.Count > 0 ? $", carrying off {string.Join(" and ", spoils)}" : "";
        string fires = burnt > 0 ? $"{(took == "" ? "," : " and")} burning {burnt} plot{(burnt == 1 ? "" : "s")}" : "";
        string dead = killed + fallen > 0 ? $"; {killed} of the raided and {fallen} of the raiders died" : "";
        tell?.Invoke(other, race, target, won
            ? $"{race.raceProperties.RaceName} from {from.Name} raided {target.Name} of the {other.raceProperties.RaceName}{took}{fires}{dead}"
            : $"{target.Name} of the {other.raceProperties.RaceName} beat off raiders of the {race.raceProperties.RaceName} from {from.Name}{dead}", killed >= 5);
        return won;
    }

    // Kills about this many of the people given, chosen by the dice.
    private static int Kill(RaceManager race, List<Character> people, float expected)
    {
        int deaths = Math.Min(people.Count, (int)expected + (Rng.value < expected - (int)expected ? 1 : 0));
        for (int i = 0; i < deaths; i++)
        {
            int pick = Rng.Range(0, people.Count);
            Character c = people[pick];
            people.RemoveAt(pick);
            race.characterFunctions.ProcessDeath(race, c, DeathCause.Raid);
        }
        return deaths;
    }

    // Burns up to this share of the settlement's standing plots of field, the furthest from its houses first.
    private static int Burn(GameManager game, RaceManager race, Town town, float share)
    {
        var plots = race.jobManager.WorkedTiles.Where(t => race.jobManager.TownOfTile(t.x, t.y) == town)
            .Select(t => game.Land.At(t.x, t.y)).Where(s => s != null && s.Field.Capacity > 0)
            .OrderByDescending(s => race.Grid.Steps(town.Location.x, town.Location.y, s.X, s.Y)).ThenBy(s => s.X).ThenBy(s => s.Y)
            .SelectMany(s => Enumerable.Range(0, s.Field.Capacity).Where(slot => !s.Field.SpoiledAt(slot)).Select(slot => (site: s.Field, slot))).ToList();
        int most = (int)(plots.Count * share), burnt = most <= 0 ? 0 : Rng.Range(0, most + 1);
        foreach (var (site, slot) in plots.Take(burnt)) Sites.Spoil(site, slot, BurntMonths);
        if (burnt > 0) game.Ledger.Tally(nameof(ShockKind.Raid), "plots burnt", burnt);
        return burnt;
    }
}
