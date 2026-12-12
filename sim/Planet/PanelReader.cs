using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace SimPlanet
{
    /// <summary>
    /// Reads what the panels ask for out of the living simulation, on its own thread between two days.
    ///
    /// Reading must not change anything, or opening a panel would change the history. Several of the simulation's lookups make an entry
    /// on first asking (Land.Of, TradeManager.Of, HealthManager.HealthOf) or keep a cache (Profession.CurrentLevel), so none of those
    /// is used here. PanelTests keeps all the panels asking through a history and compares its timeline byte for byte.
    /// </summary>
    internal sealed class PanelReader
    {
        private const int RacesEvery = 500, PeopleEvery = 1000, PersonEvery = 300;   // milliseconds, while the days pass

        private sealed class Kept<T> where T : class
        {
            public object Key;
            public int Day;
            public long At, Cost;
            public T Value;

            // The last answer is kept while nothing was asked differently and either no day has passed or it is still fresh. A slow
            // answer (a long list late in a history) is made less often, so that a panel never takes much of the simulation's time.
            public T Get(object key, int day, long now, int every, bool still, Func<T> make)
            {
                if (Value != null && Equals(Key, key) && (Day == day || !still && now - At < Math.Max(every, Cost * 20))) return Value;
                Value = make();
                Key = key; Day = day; At = now; Cost = clock.ElapsedMilliseconds - now;
                return Value;
            }
        }

        private static readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly PlanetHistory.HistoryRun run;
        private readonly IReadOnlyList<RaceManager> races;
        private readonly Kept<RacesView> keptRaces = new Kept<RacesView>();
        private readonly Kept<TechView> keptTech = new Kept<TechView>();
        private readonly Kept<PeopleView> keptPeople = new Kept<PeopleView>();
        private readonly Kept<PersonView> keptPerson = new Kept<PersonView>();
        private readonly Dictionary<(int, int), Character> found = new Dictionary<(int, int), Character>();

        public PanelReader(PlanetHistory.HistoryRun run, IReadOnlyList<RaceManager> races)
        {
            this.run = run;
            this.races = races;
        }

        /// <summary>True when the last answers were kept from an earlier day: once the days stop, they must be made again.</summary>
        public bool Behind { get; private set; }

        /// <param name="still">The days aren't passing, so every answer must be of this day.</param>
        public PanelData Read(PanelQuery q, int day, bool still)
        {
            Behind = false;
            if (q == null) return null;
            long now = clock.ElapsedMilliseconds;
            var data = new PanelData();
            if (q.Races) data.Races = keptRaces.Get(true, day, now, RacesEvery, still, () => ReadRaces(day));
            if (q.TechRace >= 0 && q.TechRace < races.Count) data.Technology = keptTech.Get(q.TechRace, day, clock.ElapsedMilliseconds, RacesEvery, still, () => ReadTech(q.TechRace, day));
            if (q.People != null) data.People = keptPeople.Get(q.People, day, clock.ElapsedMilliseconds, PeopleEvery, still, () => ReadPeople(q.People, day));
            if (q.Person is PersonKey p) data.Person = keptPerson.Get((p.Race, p.Id), day, clock.ElapsedMilliseconds, PersonEvery, still, () => ReadPerson(p, day));
            if (q.Follow is PersonKey f) data.Follow = ReadFollow(f);
            Behind = data.Races != null && data.Races.Day != day || data.Technology != null && data.Technology.Day != day
                || data.People != null && data.People.Day != day || data.Person != null && data.Person.Day != day;
            return data;
        }

        // ---- Races ----

        public static readonly RaceTab[] RaceTabs =
        {
            new RaceTab { Name = "Overview", Columns = new[] { "People", "Born/yr", "Died/yr", "Unfed", "Settlements", "Capital" }, Series = new[] { "pop" } },
            new RaceTab { Name = "Lives", Columns = new[] { "Born ever", "Dead", "Old age", "Hunger", "Illness", "Accident", "Scouting" }, Series = new[] { "births", "deaths" } },
            new RaceTab { Name = "Settlements", Columns = new[] { "Capital", "Camps", "Villages", "Towns", "Cities", "Beds", "Homeless" }, Series = new[] { "towns" } },
            new RaceTab { Name = "Stores", Columns = new[] { "Food", "Food days", "Wood", "Ore", "Wealth", "Market paid" }, Series = new[] { "food", "wealth" } },
            new RaceTab { Name = "Work", Columns = new[] { "Jobs", "Idle", "Farmers", "Crafts", "Services", "Masters", "Techs" }, Series = new[] { "employed" } },
            new RaceTab { Name = "Scouting", Columns = new[] { "Out now", "Back", "Lost", "Known land", "Met", "Seen towns" }, Series = new[] { "known" } },
            new RaceTab { Name = "Nature", Columns = new[] { "Likes", "Lifespan", "Works at", "Has children", "Most children", "Eats/day", "Stamina", "Gathers", "Move cost" }, Series = new string[0] },
        };

        private static readonly string[] SeriesNames = { "pop", "births", "deaths", "towns", "food", "wealth", "employed", "known" };

        private static Cell Num(double v, string format = "N0") => new Cell(v, v.ToString(format, CultureInfo.InvariantCulture));
        private static Cell Words(string text) => new Cell(0, text);
        private static string N(double v) => Math.Floor(v).ToString("N0", CultureInfo.InvariantCulture);

        private RacesView ReadRaces(int day)
        {
            var rows = new List<RaceRow>(races.Count);
            var series = SeriesNames.ToDictionary(n => n, n => new float[races.Count][]);
            var years = new int[races.Count][];
            var index = TimelineRecorder.Metrics.Select((m, i) => (m.Name, i)).ToDictionary(x => x.Name, x => x.i);
            for (int i = 0; i < races.Count; i++)
            {
                RaceManager r = races[i];
                var track = run.Recorder.Tracks.FirstOrDefault(t => t.Source == r);
                rows.Add(ReadRace(i, r, track, index));

                var sampled = track?.Years.ToList() ?? new List<KeyValuePair<int, float[]>>();
                years[i] = sampled.Select(y => y.Key).ToArray();
                foreach (string name in SeriesNames)
                    series[name][i] = sampled.Select(y => name == "deaths"
                        ? y.Value[index["d.old"]] + y.Value[index["d.accid"]] + y.Value[index["d.hunger"]] + y.Value[index["d.disease"]] + y.Value[index["d.exped"]]
                        : y.Value[index[name]]).ToArray();
            }
            return new RacesView { Day = day, Rows = rows, Series = series, Years = years };
        }

        private RaceRow ReadRace(int i, RaceManager r, TimelineRecorder.RaceTrack track, Dictionary<string, int> index)
        {
            var towns = r.buildingManager.AllTowns;
            Town capital = r.buildingManager.StartingTown;
            var census = Settlements.Census(r);
            var store = r.resourceManager.Totals;
            var p = r.raceProperties;
            var last = track != null && track.Years.Count > 0 ? track.Years.Values.Last() : null;
            double Last(string name) => last == null ? 0 : last[index[name]];
            double born = Last("births"), died = Last("d.old") + Last("d.accid") + Last("d.hunger") + Last("d.disease") + Last("d.exped");
            int people = r.aliveCharacters.Characters.Count;
            int Deaths(DeathCause c) => r.DeathsByCause.GetValueOrDefault(c);
            int Active(GameResource g) => r.jobManager.activeJobs.Count(j => j.ResourceType == g);
            var scouting = r.explorationManager;
            int met = r.technology.Contacts.Count, idle = r.aliveCharacters.UnEmployed.Count;
            double eat = Math.Max(1, people * p.FoodConsumption);
            double wealth = Wealth.Total(r), market = r.market.Current(r.timeCounter.currentYear).OwnPaid;
            bool extinct = track?.ExtinctYear != null;

            var tabs = new[]
            {
                new[] { Num(people), Num(born), Num(died), Num(r.resourceManager.UnfedFraction * 100, "0'%'"), Num(towns.Count), Num(census.GetValueOrDefault(capital)) },
                new[] { Num(r.CharactersEverBorn), Num(r.deadCharacters.Characters.Count), Num(Deaths(DeathCause.OldAge)), Num(Deaths(DeathCause.Hunger)),
                        Num(Deaths(DeathCause.Disease)), Num(Deaths(DeathCause.Accident)), Num(Deaths(DeathCause.Expedition)) },
                new[] { Words(capital.Name), Num(towns.Count(t => t.TownLevel == 1)), Num(towns.Count(t => t.TownLevel == 2)), Num(towns.Count(t => t.TownLevel == 3)),
                        Num(towns.Count(t => t.TownLevel >= 4)), Num(towns.Sum(t => t.Beds)), Num(r.housing?.HomelessPeople ?? 0) },
                new[] { Num(store.Food + store.BonusFood), Num(people == 0 ? 0 : (store.Food + store.BonusFood) / eat), Num(store.Wood + store.BonusWood),
                        Num(store.Ore + store.BonusOre), Num(wealth), Num(market) },
                new[] { Num(r.jobManager.activeJobs.Count), Num(idle), Num(Active(GameResource.MainFood)), Num(r.trades?.CraftWorkers ?? 0),
                        Num(r.trades?.ServiceWorkers ?? 0), Num(r.professions?.Masters ?? 0), Num(r.technology.Known.Count) },
                new[] { Num(scouting.expeditionManager.expeditions.Sum(e => e.Members.Count)), Num(scouting.ExpeditionsSent - scouting.ExpeditionsLost),
                        Num(scouting.ExpeditionsLost), Num(scouting.accessibleBlocks.ExploredBlocks.Count), Num(met), Num(scouting.KnownSettlements.Count) },
                new[] { Words(p.LandPreference.ToString()), Num(p.LifeSpan), Num(p.WorkingAge), Num(p.BirthingAge), Num(p.MaximumChildAmount),
                        Num(p.FoodConsumption), Num(p.Stamina), Num(p.GatheringRate), Num(p.MovementCost) },
            };

            return new RaceRow
            {
                Index = i, Name = p.RaceName, Extinct = extinct,
                CapitalTile = r.hasSpawnedInitialCharacters ? capital.Location.y * HexGrid.Row + capital.Location.x : -1,
                CapitalName = capital.Name, Tabs = tabs, About = About(r, track),
                Stats = r.CounterStats.Select(s => new StatLine(s.Section, s.Label, s.Value, s.Tooltip)).ToList(),
            };
        }

        private List<string> About(RaceManager r, TimelineRecorder.RaceTrack track)
        {
            var p = r.raceProperties;
            var lines = new List<string>();
            if (!string.IsNullOrEmpty(p.Description)) lines.Add(p.Description);
            if (!r.hasSpawnedInitialCharacters) { lines.Add($"They arrive in year {p.RaceStart}."); return lines; }
            if (track?.ExtinctYear != null) lines.Add($"The last of them died in year {track.ExtinctYear}.");
            Town capital = r.buildingManager.StartingTown;
            lines.Add($"Capital: {capital.Name}, {Settlements.Tier(capital).Name.ToLowerInvariant()} of {N(Settlements.People(capital, r))}");

            var newest = r.buildingManager.AllTowns.Where(t => t != capital).OrderByDescending(t => t.FoundedYear).Take(3).ToList();
            foreach (Town t in newest) lines.Add($"Founded {t.Name} in year {t.FoundedYear}: {t.FoundingStory ?? "for " + t.FoundedFor}");
            foreach (TownConstruction site in capital.townConstructionInProgress)
                if (!site.Built && !site.Abandoned) lines.Add("Founding now: " + Plain(Founding.Describe(r, site)));

            var exploration = r.explorationManager;
            var reports = exploration.Reports;
            for (int n = 0; n < Math.Min(3, reports.Count); n++)
            {
                ScoutReport s = reports[reports.Count - 1 - n];
                lines.Add($"Scouts, year {s.Year}, from {s.Home}: {s.Text}");
            }
            if (reports.Count == 0) lines.Add("No scouts have reported yet.");

            var known = Sightings.ByRace(exploration.KnownSettlements).ToList();
            if (known.Count == 0) lines.Add(r.technology.Contacts.Count == 0 ? "They have met no other race." : "Met: " + string.Join(", ", r.technology.Contacts.Select(c => c.raceProperties.RaceName).OrderBy(x => x)));
            int now = r.timeCounter.currentYear;
            foreach (var (race, seen) in known)
                lines.Add($"Knows of the {race.raceProperties.RaceName}: {string.Join("; ", seen.Take(4).Select(s => s.Describe(now)))}{(seen.Count > 4 ? $" and {seen.Count - 4} more" : "")}");

            lines.Add("Market this year: " + MarketLedger.Describe(r.market.Current(now).Own));
            return lines;
        }

        private static readonly Regex Tags = new Regex("<[^>]+>");
        private static string Plain(string text) => Tags.Replace(text ?? "", "");

        // ---- Technology ----

        private TechView ReadTech(int i, int day)
        {
            RaceManager r = races[i];
            TechnologyManager tech = r.technology;
            var states = new Dictionary<string, TechStatus>();
            var found = tech.Discoveries.ToDictionary(d => d.TechId);
            foreach (TechnologyDefinition def in tech.Tree.Technologies)
            {
                int state = tech.State(def) switch
                {
                    TechnologyManager.TechState.Known => 2,
                    TechnologyManager.TechState.Available => 1,
                    TechnologyManager.TechState.Closed => 3,
                    _ => 0,
                };
                found.TryGetValue(def.Id, out var d);
                states[def.Id] = new TechStatus(state, Math.Min(1f, tech.Progress(def.Id) / def.Cost), d?.Year ?? -1, d?.LearnedFrom);
            }

            var built = new Dictionary<string, int>();
            var raising = new Dictionary<string, int>();
            foreach (Town town in r.buildingManager.AllTowns)
            {
                foreach (Building b in town.Works.Concat(town.Houses))
                    if (b.Definition != null) built[b.Definition.Id] = built.GetValueOrDefault(b.Definition.Id) + 1;
                foreach (Construction c in town.constructionsInProgress)
                    if (c.building.Definition != null) raising[c.building.Definition.Id] = raising.GetValueOrDefault(c.building.Definition.Id) + 1;
            }

            return new TechView
            {
                Day = day, Race = i, RaceName = r.raceProperties.RaceName, Era = tech.CurrentEraName,
                Government = tech.Known.Select(tech.Tree.Get).FirstOrDefault(t => t.ExclusiveGroup == "government")?.Name ?? "Tribe",
                Started = r.hasSpawnedInitialCharacters, StartYear = r.raceProperties.RaceStart, People = tech.Population,
                Settlements = tech.Towns, Contacts = tech.Contacts.Count, KnownCount = tech.Known.Count, Techs = states,
                Bonuses = TechEffect.All.Where(k => Math.Abs(tech.TechModifier(k)) >= 0.0001f).Select(k => TechEffect.Describe(k, tech.TechModifier(k))).ToList(),
                Activities = tech.ActivityTotals.Where(kv => kv.Value > 0).OrderByDescending(kv => kv.Value).Take(6).Select(kv => TechEffect.DescribeActivity(kv.Key)).ToList(),
                Discoveries = tech.Discoveries.Reverse().Select(d => (d.Year, d.TechId, d.LearnedFrom)).ToList(),
                Built = built, Raising = raising,
            };
        }

        // ---- People ----

        private static ProfessionCatalogue Catalogue(RaceManager r) => r.professions?.Catalogue ?? ProfessionCatalogue.Standard;

        private static bool Alive(Character c) => c.Data.deathCause == DeathCause.None;

        // The month their experience is reckoned at: today, or the month they died.
        private static int MonthOf(RaceManager r, Character c)
        {
            int death = Alive(c) ? -1 : c.Life.DeathDay;
            return (death >= 0 ? death : r.timeCounter.totalDays) / r.timeCounter.daysInMonth;
        }

        private static (string kind, int level) CallingOf(RaceManager r, Character c)
        {
            if (!c.Profession.HasExperience) return (null, -1);
            int month = MonthOf(r, c);
            string kind = c.Profession.Calling(month, Catalogue(r));
            return kind == null ? (null, -1) : (kind, c.Profession.Level(kind, month, Catalogue(r)));
        }

        // Where they live, or where they last lived.
        private static Town HomeTown(RaceManager r, Character c) =>
            Alive(c) ? Settlements.HomeOf(c, r) : c.Life.LastTown ?? r.buildingManager.StartingTown;

        private static string KindTitle(RaceManager r, string kind) => Catalogue(r).Title(Catalogue(r).Kind(kind), r.technology);

        private PeopleView ReadPeople(PeopleFilter f, int day)
        {
            var chosen = Enumerable.Range(0, races.Count).Where(i => f.Race < 0 || f.Race == i).ToList();
            var matches = new List<(int race, Character c)>();
            int alive = 0, dead = 0, masters = 0;
            string name = (f.Name ?? "").Trim();
            foreach (int i in chosen)
            {
                RaceManager r = races[i];
                alive += r.aliveCharacters.Characters.Count;
                dead += r.deadCharacters.Characters.Count;
                masters += r.professions?.Masters ?? 0;
                IEnumerable<Character> pool = f.Status == 0 ? r.aliveCharacters.Characters
                    : f.Status == 1 ? r.deadCharacters.Characters : r.aliveCharacters.Characters.Concat(r.deadCharacters.Characters);
                int adult = r.raceProperties.BirthingAge;
                foreach (Character c in pool)
                {
                    var d = c.Data;
                    if (name.Length > 0 && d.name.IndexOf(name, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (f.Age == 1 && d.age >= adult || f.Age == 2 && d.age < adult || f.Age == 3 && d.age < 0.8f * d.lifeSpan) continue;
                    if (f.Gender == 1 && d.gender != Gender.Male || f.Gender == 2 && d.gender != Gender.Female) continue;
                    if (f.Cause > 0 && (int)d.deathCause != f.Cause) continue;
                    if (f.Family == 1 && !c.LinkManager.IsLinked || f.Family == 2 && c.LinkManager.LinkDates.Count > 0) continue;
                    if (f.Family == 3 && (c.LinkManager.IsLinked || !c.Life.Events.Any(e => e.Kind == LifeEventKind.Widowed))) continue;
                    if (f.Family == 4 && c.FamilyRelations.Children.Count == 0 || f.Family == 5 && c.FamilyRelations.Children.Count > 0) continue;
                    if (f.Town >= 0)
                    {
                        Town t = HomeTown(r, c);
                        if (t == null || t.Location.y * HexGrid.Row + t.Location.x != f.Town) continue;
                    }
                    if (f.Work != null && (Alive(c) && d.job != null ? WorkKind.Of(d.job) : "") != f.Work) continue;
                    if (f.Calling != null || f.Level >= 0)
                    {
                        var (kind, level) = CallingOf(r, c);
                        if (f.Calling != null && (kind ?? "") != f.Calling) continue;
                        if (f.Level >= 0 && level != f.Level) continue;
                    }
                    matches.Add((i, c));
                }
            }

            IEnumerable<(int race, Character c)> ordered = f.Sort switch
            {
                1 => matches.OrderByDescending(m => m.c.Data.age),
                2 => matches.OrderBy(m => m.c.Data.age),
                3 => matches.OrderByDescending(m => m.c.Id),
                4 => matches.OrderByDescending(m => CallingOf(races[m.race], m.c).level).ThenBy(m => m.c.Data.name, StringComparer.Ordinal),
                5 => matches.OrderByDescending(m => m.c.FamilyRelations.Children.Count),
                6 => matches.OrderByDescending(m => m.c.Life.Events.Count),
                _ => matches.OrderBy(m => m.c.Data.name, StringComparer.Ordinal),
            };

            int page = Math.Clamp(f.Page, 0, Math.Max(0, (matches.Count - 1) / PeopleFilter.PageSize));
            var rows = new List<PersonLine>();
            foreach (var (i, c) in ordered.Skip(page * PeopleFilter.PageSize).Take(PeopleFilter.PageSize))
            {
                RaceManager r = races[i];
                var (kind, level) = CallingOf(r, c);
                rows.Add(new PersonLine
                {
                    Race = i, Id = c.Id, Name = c.Data.name, Age = c.Data.age, Alive = Alive(c), Town = HomeTown(r, c)?.Name ?? "",
                    Master = level == Catalogue(r).MasterLevel,
                    Role = kind == null ? (c.Data.age < r.raceProperties.BirthingAge ? "child" : "no calling yet") : Profession.Title(kind, level, Catalogue(r), r.technology),
                });
            }

            var one = f.Race >= 0 && f.Race < races.Count ? races[f.Race] : null;
            var kinds = ProfessionCatalogue.GatheringKinds.Concat(TradeCatalogue.Standard.Trades.Select(t => t.Id));
            return new PeopleView
            {
                Day = day, Filter = f, Total = matches.Count, Page = page, Alive = alive, Dead = dead, Masters = masters, Rows = rows,
                Towns = one == null ? new List<(int, string)>() : one.buildingManager.AllTowns.Select(t => (t.Location.y * HexGrid.Row + t.Location.x, t.Name)).OrderBy(t => t.Name, StringComparer.Ordinal).ToList(),
                Kinds = kinds.Select(k => (k, one == null ? ProfessionCatalogue.Standard.Title(ProfessionCatalogue.Standard.Kind(k), null) : KindTitle(one, k))).ToList(),
                Levels = ProfessionCatalogue.Standard.Levels.Select(l => l.Name).ToList(),
            };
        }

        private Character Find(PersonKey p)
        {
            if (p.Race < 0 || p.Race >= races.Count) return null;
            if (found.TryGetValue((p.Race, p.Id), out Character c)) return c;
            RaceManager r = races[p.Race];
            c = r.aliveCharacters.Characters.FirstOrDefault(x => x.Id == p.Id) ?? r.deadCharacters.Characters.FirstOrDefault(x => x.Id == p.Id);
            if (c != null) found[(p.Race, p.Id)] = c;
            return c;
        }

        private static string Date(RaceManager r, int day)
        {
            int year = r.timeCounter.daysInYear;
            return $"Y{day / year} M{day % year / r.timeCounter.daysInMonth + 1}";
        }

        // The simulation names places by their tile's two numbers, which mean nothing to a reader.
        private static readonly Regex TileNumbers = new Regex(@",? at \d+,\d+");

        private static string Now(RaceManager r, Character c) => TileNumbers.Replace(r.travel.Describe(c), "");

        private int TileOf(RaceManager r, Character c)
        {
            if (!Alive(c))
            {
                Town t = HomeTown(r, c);
                return t == null ? -1 : t.Location.y * HexGrid.Row + t.Location.x;
            }
            var (x, y) = r.travel.Position(c);
            return y * HexGrid.Row + x;
        }

        private static PersonRef Ref(Character c) => new PersonRef(c.Id, c.Data.name, Alive(c));
        private static PersonRef? MaybeRef(Character c) => c == null ? (PersonRef?)null : Ref(c);
        private static List<PersonRef> Refs(IEnumerable<Character> people) => people.Select(Ref).ToList();

        private static string Cause(DeathCause cause) => cause switch
        {
            DeathCause.Accident => "an accident",
            DeathCause.OldAge => "old age",
            DeathCause.Hunger => "hunger",
            DeathCause.Disease => "illness",
            DeathCause.Expedition => "lost on an expedition",
            _ => "unknown",
        };

        private static string Years(float years) =>
            years < 1f ? $"{Math.Max(1, (int)Math.Round(years * 12))} months" : (int)years == 1 ? "1 year" : $"{(int)years} years";

        // The simulation keeps no health for each person, only their age and what their settlement is going through.
        private static List<string> Health(RaceManager r, Character c, Town town)
        {
            var lines = new List<string>();
            if (!Alive(c)) return lines;
            if (c.Data.age >= 0.8f * c.Data.lifeSpan) lines.Add("Old for their people");
            else if (c.Data.age < 5) lines.Add("Very young, when illness takes the most");
            if (town != null)
            {
                var sick = r.health?.Towns.FirstOrDefault(t => t.Town == town);
                if (sick?.Outbreak != null) lines.Add($"An epidemic is in {town.Name}");
                if (sick != null && sick.Crowding > 1.2f) lines.Add($"{town.Name} is crowded: more illness");
                if (town.FoodState.UnfedFraction > 0) lines.Add($"{town.Name} is going hungry: {town.FoodState.UnfedFraction:P0} of its food need unmet");
            }
            if (lines.Count == 0) lines.Add("Nothing threatens them beyond everyday illness and accidents");
            return lines;
        }

        private PersonView ReadPerson(PersonKey key, int day)
        {
            Character c = Find(key);
            if (c == null) return null;
            RaceManager r = races[key.Race];
            Town town = HomeTown(r, c);
            bool alive = Alive(c);
            var (kind, level) = CallingOf(r, c);
            int month = MonthOf(r, c);
            var group = c.Data.LivingGroup;
            var life = c.Life.Events;
            return new PersonView
            {
                Day = day, Race = key.Race, Id = c.Id, RaceName = r.raceProperties.RaceName, Name = c.Data.name, Gender = c.Data.gender.ToString(),
                Alive = alive, Death = alive ? null : $"Died {Date(r, c.Life.DeathDay)}: {Cause(c.Data.deathCause)}",
                Age = c.Data.age, LifeSpan = c.Data.lifeSpan,
                // The first of a race arrived grown; everyone after was born into it.
                Arrived = life.Count == 0 ? "" : $"{(c.FamilyRelations.Parents.Count == 0 ? "arrived" : "born")} {Date(r, life[0].Day)}",
                Town = town == null ? "" : $"{town.Name} ({Settlements.Tier(town).Name.ToLowerInvariant()})",
                Tile = TileOf(r, c),
                Now = alive ? Now(r, c) : "",
                Home = !alive || group == null ? "" : group.IsHoused && group.CurrentHome?.Definition != null ? group.CurrentHome.Definition.Name : "no house",
                Job = !alive ? "" : c.Data.job == null ? "out of work" : KindTitle(r, WorkKind.Of(c.Data.job)),
                Calling = kind == null ? "" : $"{Profession.Title(kind, level, Catalogue(r), r.technology)}, {Years(c.Profession.Years(kind, month, Catalogue(r)))}",
                Master = level == Catalogue(r).MasterLevel,
                WorkDone = c.Profession.History(month, Catalogue(r)).Take(6).Select(h => $"{KindTitle(r, h.kind)} {Years(h.years)}").ToList(),
                Health = Health(r, c, town),
                Partner = MaybeRef(c.LinkManager.LinkedCharacter),
                Parents = Refs(c.FamilyRelations.Parents), Children = Refs(c.FamilyRelations.Children),
                Siblings = Refs(c.FamilyRelations.Siblings), StepSiblings = Refs(c.FamilyRelations.StepSiblings),
                Household = alive && group != null ? Refs(group.Members.Where(m => m != c)) : new List<PersonRef>(),
                Life = life.Select(e => new LifeLine(Date(r, e.Day), e.Text, (int)e.Kind, MaybeRef(e.Other), MaybeRef(e.Other2))).ToList(),
            };
        }

        private FollowView ReadFollow(PersonKey key)
        {
            Character c = Find(key);
            if (c == null) return null;
            RaceManager r = races[key.Race];
            return new FollowView { Race = key.Race, Id = c.Id, Name = c.Data.name, Alive = Alive(c), Tile = TileOf(r, c), Now = Alive(c) ? Now(r, c) : "died" };
        }
    }
}
