using System.Collections.Generic;

// What the game's panels (Races, Technology, People) ask for, and what they get back. The simulation's thread fills these between
// two days (PanelReader) and never changes them afterwards, so the screen can read them without a lock. Nothing here is live data.
namespace SimPlanet
{
    /// <summary>What is open. Never changed once handed to LiveSim.Ask; only what it asks for goes into the next snapshot.</summary>
    public sealed class PanelQuery
    {
        public bool Races;
        public int TechRace = -1;           // the race whose technology is shown, or -1
        public PeopleFilter People;         // the list of people, or null
        public PersonKey? Person;           // the person whose page is open
        public PersonKey? Follow;           // the person the map follows
    }

    public readonly struct PersonKey
    {
        public readonly int Race, Id;
        public PersonKey(int race, int id) { Race = race; Id = id; }
    }

    /// <summary>Which people to list. Never changed once it is in a query.</summary>
    public sealed class PeopleFilter
    {
        public int Race = -1;       // -1 every race
        public string Name = "";
        public int Status;          // 0 alive, 1 dead, 2 everyone
        public int Age;             // 0 any, 1 children, 2 adults, 3 elders
        public int Gender;          // 0 any, 1 male, 2 female
        public int Town = -1;       // the home settlement's tile, or -1 anywhere
        public string Work;         // kind of work now; null any, "" out of work
        public string Calling;      // kind most practised; null any, "" none yet
        public int Level = -1;      // level in their calling, -1 any
        public int Family;          // 0 any, 1 partnered, 2 never partnered, 3 widowed, 4 parents, 5 no children
        public int Cause;           // 0 any, else (int)DeathCause
        public int Sort;            // 0 name, 1 oldest, 2 youngest, 3 newest born, 4 highest level, 5 most children, 6 longest story
        public int Page;
        public const int PageSize = 200;
        public PeopleFilter Copy() => (PeopleFilter)MemberwiseClone();
    }

    // ---- Races ----

    public readonly struct Cell
    {
        public readonly double Sort;
        public readonly string Text;
        public Cell(double sort, string text) { Sort = sort; Text = text; }
    }

    /// <summary>A group of columns in the Races panel, and the yearly series its little graphs draw (empty: none).</summary>
    public sealed class RaceTab
    {
        public string Name;
        public string[] Columns;
        public string[] Series;
    }

    /// <summary>One race's line in the Races panel.</summary>
    public sealed class RaceRow
    {
        public int Index;
        public string Name;
        public bool Extinct;
        public int CapitalTile = -1;
        public string CapitalName = "";
        public Cell[][] Tabs;                        // per tab, per column
        public IReadOnlyList<string> About;          // its nature, capital, founding, scouting, the races it has met: lines of text
        public IReadOnlyList<StatLine> Stats;        // every counter the simulation keeps for it
    }

    public readonly struct StatLine
    {
        public readonly string Section, Label, Value, Hover;
        public StatLine(string section, string label, string value, string hover) { Section = section; Label = label; Value = value; Hover = hover; }
    }

    public sealed class RacesView
    {
        public static readonly RaceTab[] Columns =
        {
            new RaceTab { Name = "Overview", Columns = new[] { "People", "Born/yr", "Died/yr", "Unfed", "Settlements", "Capital" }, Series = new[] { "pop" } },
            new RaceTab { Name = "Lives", Columns = new[] { "Born ever", "Dead", "Old age", "Hunger", "Illness", "Accident", "Scouting" }, Series = new[] { "births", "deaths" } },
            new RaceTab { Name = "Settlements", Columns = new[] { "Capital", "Camps", "Villages", "Towns", "Cities", "Beds", "Homeless" }, Series = new[] { "towns" } },
            new RaceTab { Name = "Stores", Columns = new[] { "Food", "Food days", "Wood", "Ore", "Wealth", "Market paid" }, Series = new[] { "food", "wealth" } },
            new RaceTab { Name = "Work", Columns = new[] { "Jobs", "Idle", "Farmers", "Crafts", "Services", "Masters", "Techs" }, Series = new[] { "employed" } },
            new RaceTab { Name = "Scouting", Columns = new[] { "Out now", "Back", "Lost", "Known land", "Met", "Seen towns" }, Series = new[] { "known" } },
            new RaceTab { Name = "Nature", Columns = new[] { "Likes", "Lifespan", "Works at", "Has children", "Most children", "Eats/day", "Stamina", "Gathers", "Move cost" }, Series = new string[0] },
        };

        public int Day;
        public IReadOnlyList<RaceRow> Rows;
        /// <summary>For each series name, a list per race (in Rows' order) of a value per year from Years[race].</summary>
        public IReadOnlyDictionary<string, float[][]> Series;
        public int[][] Years;
    }

    // ---- Technology ----

    public readonly struct TechStatus
    {
        public readonly int State;          // 0 locked, 1 being learned or could be, 2 known, 3 closed
        public readonly float Progress;     // 0 to 1
        public readonly int Year;           // discovered, or -1
        public readonly string From;        // the race it was learned from, or null
        public TechStatus(int state, float progress, int year, string from) { State = state; Progress = progress; Year = year; From = from; }
    }

    public sealed class TechView
    {
        public int Day, Race;
        public string RaceName, Era, Government;
        public bool Started;
        public int StartYear, People, Settlements, Contacts, KnownCount;
        public IReadOnlyDictionary<string, TechStatus> Techs;
        public IReadOnlyList<string> Bonuses, Activities;
        public IReadOnlyList<(int year, string tech, string from)> Discoveries;
        public IReadOnlyDictionary<string, int> Built, Raising;   // building id -> how many stand, how many are going up
    }

    // ---- People ----

    public sealed class PersonLine
    {
        public int Race, Id, Age;
        public string Name, Role, Town;
        public bool Alive, Master;
    }

    public sealed class PeopleView
    {
        public int Day;
        public PeopleFilter Filter;         // the one this answers
        public int Total, Page, Alive, Dead, Masters;
        public IReadOnlyList<PersonLine> Rows;
        public IReadOnlyList<(int tile, string name)> Towns;       // of the chosen race (none for every race)
        public IReadOnlyList<(string id, string title)> Kinds;     // kinds of work
        public IReadOnlyList<string> Levels;
    }

    public readonly struct PersonRef
    {
        public readonly int Id;
        public readonly string Name;
        public readonly bool Alive;
        public PersonRef(int id, string name, bool alive) { Id = id; Name = name; Alive = alive; }
    }

    public readonly struct LifeLine
    {
        public readonly string Date, Text;  // "{0}" and "{1}" in Text stand for Other and Other2
        public readonly int Kind;           // LifeEventKind
        public readonly PersonRef? Other, Other2;
        public LifeLine(string date, string text, int kind, PersonRef? other, PersonRef? other2) { Date = date; Text = text; Kind = kind; Other = other; Other2 = other2; }
    }

    public sealed class PersonView
    {
        public int Day, Race, Id;
        public string RaceName, Name, Gender;
        public bool Alive;
        public string Death;                    // "Died Y12 M3, hunger"
        public int Age, LifeSpan;
        public string Arrived;                  // "born Y3 M2" or "arrived Y0 M1"
        public string Town;
        public int Tile = -1;                   // where they are (or lie)
        public string Now, Job, Calling, Home;
        public bool Master;
        public IReadOnlyList<string> WorkDone, Health;
        public PersonRef? Partner;
        public IReadOnlyList<PersonRef> Parents, Children, Siblings, StepSiblings, Household;
        public IReadOnlyList<LifeLine> Life;
    }

    public sealed class FollowView
    {
        public int Race, Id, Tile;
        public string Name, Now;
        public bool Alive;
    }

    /// <summary>The answers to a PanelQuery, each null when it wasn't asked for.</summary>
    public sealed class PanelData
    {
        public RacesView Races;
        public TechView Technology;
        public PeopleView People;
        public PersonView Person;
        public FollowView Follow;
    }
}
