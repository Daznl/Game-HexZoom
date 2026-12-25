using System;
using System.Collections.Generic;
using System.Linq;

// The history's events: what the game's feed, timeline and pop-ups tell of (and what a history can be paused on).
namespace SimPlanet
{
    /// <summary>What the feed filters by and a history can be paused on.</summary>
    public enum EventCategory { Settlements, Plague, Hunger, Contact, Discovery, Voyage, Lost, Races }

    public enum EventKind
    {
        Arrival, Extinct,
        Founded, GivenUp, Emptied, Grew, Shrank,
        Plague, Famine, Drought, Blight,
        Contact,
        Era, Technology,
        Voyage, Sighted, Landed,
        Lost,
        Flood, Exodus, Raid,
        Capital,
    }

    /// <summary>Something that happened, and where.</summary>
    public sealed class SimEvent
    {
        public int Seq;            // 1, 2, 3...: so a reader who missed a snapshot can see what it has not had
        public int Day, Year;
        public int Race;           // an index into SimSnapshot.Races
        public EventKind Kind;
        public EventCategory Category => Chronicle.CategoryOf(Kind);
        public int Tile;           // the level 3 hex it happened at
        public string Text;        // a whole sentence
        public bool Important;     // worth a pop-up and a place on the timeline
    }

    /// <summary>
    /// Watches the living simulation after each day, on its own thread, and writes down what happened and where. It only reads: a history
    /// watched is the same as one that isn't. It looks after every day, so the events are the same at every speed, and a history can be
    /// halted on the very day of one.
    ///
    /// The simulation has no "great people", so none is told of. Capitals that move and settlements abandoned come from the race's own log.
    /// </summary>
    internal sealed class Chronicle
    {
        public static EventCategory CategoryOf(EventKind kind) => kind switch
        {
            EventKind.Arrival or EventKind.Extinct => EventCategory.Races,
            EventKind.Founded or EventKind.GivenUp or EventKind.Emptied or EventKind.Grew or EventKind.Shrank => EventCategory.Settlements,
            EventKind.Plague => EventCategory.Plague,
            EventKind.Famine or EventKind.Drought or EventKind.Blight or EventKind.Flood or EventKind.Exodus or EventKind.Raid => EventCategory.Hunger,
            EventKind.Contact => EventCategory.Contact,
            EventKind.Era or EventKind.Technology => EventCategory.Discovery,
            EventKind.Voyage or EventKind.Sighted or EventKind.Landed => EventCategory.Voyage,
            _ => EventCategory.Lost,
        };

        // The technologies worth telling of: the rest are in the Technology panel.
        private static readonly HashSet<string> KeyTechnologies = new HashSet<string>
        {
            "agriculture", "pottery", "mining", "rafts", "sailing", "navigation", "bronze_working", "iron_working", "steel", "masonry",
            "writing", "code_of_laws", "mathematics", "medicine", "currency", "the_wheel", "roads", "despotism", "monarchy", "republic",
            "theocracy", "feudalism", "guilds", "enchanting",
        };

        private const float FamineShare = 0.15f;    // of a settlement's food need unmet
        private const int FamineOver = 720;         // days without hunger before it is a new famine
        private const int EmptyFor = 720;           // days with nobody before a place counts as left
        private const int BigTown = 200;            // people: a plague or famine there is important

        private sealed class Watched
        {
            public bool Spawned, Dead;
            public int Outbreaks, Logged, Discoveries, Era;
            public readonly HashSet<RaceManager> Contacts = new HashSet<RaceManager>();
            public readonly Dictionary<Town, int> Levels = new Dictionary<Town, int>();
            public readonly Dictionary<Town, int> Hungry = new Dictionary<Town, int>();   // the last day it was
            // When each place that has had people was last seen with any; a place told of as empty is not told of again.
            public readonly Dictionary<Town, int> Lived = new Dictionary<Town, int>();
            public readonly HashSet<Town> Emptied = new HashSet<Town>();
            public HashSet<Expedition> Voyages = new HashSet<Expedition>();
        }

        private readonly IReadOnlyList<RaceManager> races;
        private readonly Watched[] watched;
        private readonly HashSet<(int, int)> met = new HashSet<(int, int)>();
        private readonly HashSet<string> discovered = new HashSet<string>();     // key technologies somebody has
        private int worldEra;
        private bool anyLanded;
        private int shocksSeen;
        private readonly List<SimEvent> fresh;
        private int seq, day;

        public Chronicle(IReadOnlyList<RaceManager> races, List<SimEvent> into)
        {
            this.races = races;
            fresh = into;
            watched = races.Select(_ => new Watched()).ToArray();
            for (int i = 0; i < races.Count; i++)
            {
                Watched w = watched[i];
                foreach (Town t in races[i].buildingManager.AllTowns) w.Levels[t] = t.ToldLevel;
                w.Logged = races[i].explorationManager.EventsLogged;
                w.Discoveries = races[i].technology.Discoveries.Count;
            }
        }

        private string Name(int race) => races[race].raceProperties.RaceName;
        private static int Tile(int x, int y) => y * HexGrid.Row + x;
        private static int Tile(Town t) => Tile(t.Location.x, t.Location.y);
        private int Capital(int race) => Tile(races[race].Capital);

        private void Add(EventKind kind, int race, int tile, string text, bool important = false) =>
            fresh.Add(new SimEvent { Seq = ++seq, Day = day, Year = day / 360, Kind = kind, Race = race, Tile = tile, Text = text, Important = important });

        /// <summary>Call after every day.</summary>
        public void Observe(int today)
        {
            day = today;
            bool month = today % 30 == 0;
            for (int i = 0; i < races.Count; i++)
            {
                RaceManager r = races[i];
                Watched w = watched[i];
                if (!r.hasSpawnedInitialCharacters || w.Dead) continue;
                if (!w.Spawned)
                {
                    w.Spawned = true;
                    Town home = r.buildingManager.StartingTown;
                    Add(EventKind.Arrival, i, Tile(home), $"The {Name(i)} arrive at {home.Name}");
                }

                var towns = r.buildingManager.AllTowns;
                foreach (Town t in towns)
                {
                    if (!w.Levels.TryGetValue(t, out int level))
                    {
                        w.Levels[t] = t.ToldLevel;
                        Add(EventKind.Founded, i, Tile(t), $"The {Name(i)} found {t.Name}");
                    }
                    else if (level != t.ToldLevel)
                    {
                        w.Levels[t] = t.ToldLevel;
                        string tier = Settlements.Tiers[t.ToldLevel - 1].Name.ToLowerInvariant();
                        if (t.ToldLevel > level) Add(EventKind.Grew, i, Tile(t), $"{t.Name} of the {Name(i)} grows into a {tier}", t.ToldLevel >= 4);
                        else Add(EventKind.Shrank, i, Tile(t), $"{t.Name} of the {Name(i)} shrinks to a {tier}");
                    }
                }

                Log(i, r, w);
                Contacts(i, r, w);
                Discoveries(i, r, w);
                Voyages(i, r, w);
                Plagues(i, r, w, towns);
                if (month) Months(i, r, w, towns);

                if (r.aliveCharacters.Characters.Count == 0)
                {
                    w.Dead = true;
                    Add(EventKind.Extinct, i, Capital(i), $"The last of the {Name(i)} dies", true);
                }
            }
            ReadShocks();
        }

        // What the world's shocks have logged since yesterday.
        private void ReadShocks()
        {
            ShockState state = races.Count > 0 ? races[0].shocks : null;
            if (state == null || state.Seq == shocksSeen) return;
            foreach (Shock shock in state.Log)
            {
                if (shock.Seq <= shocksSeen) continue;
                int race = 0;
                while (race < races.Count && races[race] != shock.Race) race++;
                if (race == races.Count) continue;
                EventKind kind = shock.Kind switch
                {
                    ShockKind.Drought => EventKind.Drought,
                    ShockKind.Blight => EventKind.Blight,
                    ShockKind.Flood => EventKind.Flood,
                    ShockKind.Exodus => EventKind.Exodus,
                    ShockKind.Raid => EventKind.Raid,
                    _ => EventKind.Plague,
                };
                Add(kind, race, Tile(shock.X, shock.Y), shock.Text, shock.Important);
            }
            shocksSeen = state.Seq;
        }

        // What the race wrote in its own log today that has a place.
        private void Log(int i, RaceManager r, Watched w)
        {
            ExplorationManager exploration = r.explorationManager;
            int count = Math.Min(exploration.Events.Count, exploration.EventsLogged - w.Logged);
            w.Logged = exploration.EventsLogged;
            for (int n = exploration.Events.Count - count; n < exploration.Events.Count; n++)
            {
                var e = exploration.Events[n];
                if (e.Tag == null) continue;
                int tile = e.X < 0 ? Capital(i) : Tile(e.X, e.Y);
                switch (e.Tag)
                {
                    case "emptied": Add(EventKind.Emptied, i, tile, $"The {Name(i)}: {e.Text}"); break;
                    case "declined": Add(EventKind.Shrank, i, tile, $"The {Name(i)}: {e.Text}"); break;
                    case "capital": Add(EventKind.Capital, i, tile, $"The {Name(i)}: {e.Text}", true); break;
                    case "gaveup": Add(EventKind.GivenUp, i, tile, $"The {Name(i)}: {Lower(e.Text)}"); break;
                    case "lost": Add(EventKind.Lost, i, tile, $"The {Name(i)}: {Lower(e.Text)}"); break;
                    case "sighted": Add(EventKind.Sighted, i, tile, $"The {Name(i)}: {Lower(e.Text)}"); break;
                    case "landed":
                        Add(EventKind.Landed, i, tile, $"The {Name(i)}: {Lower(e.Text)}", !anyLanded);
                        anyLanded = true;
                        break;
                }
            }
        }

        private static string Lower(string text) => text.Length == 0 ? text : char.ToLowerInvariant(text[0]) + text.Substring(1);

        private void Contacts(int i, RaceManager r, Watched w)
        {
            if (r.technology.Contacts.Count == w.Contacts.Count) return;
            foreach (RaceManager other in r.technology.Contacts)
            {
                if (!w.Contacts.Add(other)) continue;
                int j = 0;
                while (j < races.Count && races[j] != other) j++;
                if (j == races.Count || !met.Add((Math.Min(i, j), Math.Max(i, j)))) continue;
                // where the scouts were, as either race wrote it down today
                int tile = MeetingPlace(r) ?? MeetingPlace(other) ?? Capital(j);
                Add(EventKind.Contact, i, tile, $"The {Name(i)} and the {Name(j)} meet for the first time", true);
            }
        }

        private static int? MeetingPlace(RaceManager r)
        {
            var log = r.explorationManager.Events;
            for (int n = log.Count - 1; n >= Math.Max(0, log.Count - 6); n--)
                if (log[n].Tag == "met" && log[n].X >= 0) return Tile(log[n].X, log[n].Y);
            return null;
        }

        private void Discoveries(int i, RaceManager r, Watched w)
        {
            TechnologyManager tech = r.technology;
            if (tech.Discoveries.Count == w.Discoveries) return;
            foreach (var d in tech.Discoveries.Skip(w.Discoveries))
            {
                TechnologyDefinition def = tech.Tree.Get(d.TechId);
                string from = d.LearnedFrom == null ? "" : $" from the {d.LearnedFrom}";
                if (def.Era > w.Era)
                {
                    w.Era = def.Era;
                    bool first = def.Era > worldEra;
                    worldEra = Math.Max(worldEra, def.Era);
                    Add(EventKind.Era, i, Capital(i), $"The {Name(i)} enter the {tech.Tree.Eras[def.Era]} era{(first ? ", the first to do so" : "")}", first);
                }
                if (KeyTechnologies.Contains(def.Id))
                {
                    bool first = discovered.Add(def.Id);
                    Add(EventKind.Technology, i, Capital(i), $"The {Name(i)} learn {def.Name}{from}{(first ? ", the first to do so" : "")}", first);
                }
            }
            w.Discoveries = tech.Discoveries.Count;
        }

        private void Voyages(int i, RaceManager r, Watched w)
        {
            var out_ = r.explorationManager.expeditionManager.expeditions;
            bool any = false;
            foreach (Expedition e in out_)
            {
                if (!e.Voyage) continue;
                any = true;
                if (w.Voyages.Add(e) && e.Home != null)
                    Add(EventKind.Voyage, i, Tile(e.Home), $"A voyage of discovery of the {Name(i)} sets out from {e.Home.Name}");
            }
            if (!any && w.Voyages.Count > 0) w.Voyages = new HashSet<Expedition>();
        }

        private void Plagues(int i, RaceManager r, Watched w, List<Town> towns)
        {
            if (r.health == null) return;
            var outbreaks = r.health.Outbreaks;
            for (; w.Outbreaks < outbreaks.Count; w.Outbreaks++)
            {
                var o = outbreaks[w.Outbreaks];
                Town town = towns.FirstOrDefault(t => t.Name == o.Town);
                Add(EventKind.Plague, i, town == null ? Capital(i) : Tile(town),
                    $"Plague in {o.Town} of the {Name(i)}{(o.From == null ? "" : o.FromOtherRace ? $", caught from the {o.From}" : $", spread from {o.From}")}",
                    o.Residents >= BigTown);
            }
        }

        private void Months(int i, RaceManager r, Watched w, List<Town> towns)
        {
            var census = Settlements.Census(r);
            foreach (Town t in towns)
            {
                census.TryGetValue(t, out int people);
                if (people == 0)
                {
                    // A new camp can stand empty for years before anyone moves in, so only a place people have left is told of.
                    if (w.Lived.TryGetValue(t, out int seen) && day - seen > EmptyFor && r.aliveCharacters.Characters.Count > 0 && w.Emptied.Add(t))
                        Add(EventKind.Emptied, i, Tile(t), $"{t.Name} of the {Name(i)} is left empty");
                    continue;
                }
                w.Lived[t] = day;
                if (t.FoodState.UnfedFraction < FamineShare || people < 10) continue;
                if (!w.Hungry.TryGetValue(t, out int last) || day - last > FamineOver)
                    Add(EventKind.Famine, i, Tile(t), $"Famine in {t.Name} of the {Name(i)}", people >= BigTown);
                w.Hungry[t] = day;
            }
        }
    }
}
