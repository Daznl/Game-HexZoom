using System;
using System.Collections.Generic;
using System.Linq;
using HexZoom;
using static MapData;

namespace SimPlanet.Saving
{
    /// <summary>
    /// A history that can be saved and carried on: the sim as Begin sets it up, the chronicle watching it and every event so
    /// far. Days are run here; a save is made only between two of them, on the thread that runs them. One to a process at a
    /// time, as the sim keeps state in statics.
    /// </summary>
    public sealed class HistorySession
    {
        public PlanetWorld Planet { get; private set; }
        public PlanetHistory.HistoryRun Run { get; private set; }
        internal Chronicle Chronicle { get; private set; }
        /// <summary>Every event of the history so far, oldest first.</summary>
        public List<SimEvent> Events { get; } = new List<SimEvent>();
        public int Seed { get; private set; }
        /// <summary>The races in the order of their homelands: the numbers events and the game's colours go by.</summary>
        public List<RaceManager> Races { get; private set; }
        public string Title { get; set; }
        public int Day => Run.Clock.totalDays;

        internal Action<GraphRules> Tamper;   // tests: to show that a field left out is caught

        private HexWorld startedOn;
        private ulong[] marks;
        private string worldText, tileHash, dataHash;
        private string dataDirectory;

        public static HistorySession Start(PlanetWorld planet, int seed, string dataDirectory, string title = null)
        {
            var session = new HistorySession { Planet = planet, Seed = seed, Title = title ?? $"seed {seed}", dataDirectory = dataDirectory };
            session.startedOn = SaveFile.WorldFrom(SaveFile.WorldText(planet.Source)); // a copy: later painting never reaches it
            session.marks = TileMarks.Of(planet.Blocks);
            session.dataHash = SaveFile.DataHash(dataDirectory);
            session.Run = PlanetHistory.Begin(planet, seed, dataDirectory);
            session.Races = session.Run.Races.RaceDataHolder.raceManagersList.Where(r => r.allocatedTerritory != null).OrderBy(r => r.allocatedTerritory.id).ToList();
            session.Chronicle = new Chronicle(session.Races, session.Events);
            return session;
        }

        public void AdvanceOneDay()
        {
            Run.Clock.AdvanceOneDay();
            Chronicle.Observe(Run.Clock.totalDays);
        }

        public void Save(string path)
        {
            var (header, state) = Capture();
            SaveFile.Write(path, header, state);
        }

        /// <summary>
        /// The history as it is now, to be written later (SaveFile.Write) on any thread. Call between two days, on the thread
        /// that runs them; it is all the simulation has to wait for.
        /// </summary>
        public (SaveHeader header, byte[] state) Capture()
        {
            SaveHeader header = Header();
            var races = Run.Races.RaceDataHolder.raceManagersList;
            header.People = races.Sum(r => r.aliveCharacters.Characters.Count);
            header.Races = races.Count(r => r.aliveCharacters.Characters.Count > 0);
            header.SavedAt = DateTime.UtcNow;
            return (header, State());
        }

        private GraphRules Rules(List<Block> changed)
        {
            GraphRules rules = SimState.Rules(this, changed);
            Tamper?.Invoke(rules);
            return rules;
        }

        public SaveHeader Header() => new SaveHeader
        {
            Title = Title,
            SimSeed = Seed,
            Day = Day,
            World = worldText ??= SaveFile.WorldText(startedOn),
            TileHash = tileHash ??= SaveFile.TileHash(Planet, marks),
            DataHash = dataHash,
        };

        private byte[] State()
        {
            ulong[] now = TileMarks.Of(Planet.Blocks);
            var changed = new List<Block>();
            for (int n = 0; n < now.Length; n++)
                if (now[n] != marks[n]) changed.Add(Planet.Blocks[n]);
            return GraphWriter.Write(Rules(changed), SimState.Gather(this, changed));
        }

        /// <summary>
        /// The history in a save, ready for its next day. With the world it is wanted for (null: take the save's own): another
        /// planet is refused, changed edits are said in <paramref name="warning"/>.
        /// </summary>
        public static HistorySession Load(string path, HexWorld world, string dataDirectory, out string warning) =>
            Load(path, world, dataDirectory, out warning, null);

        internal static HistorySession Load(string path, HexWorld world, string dataDirectory, out string warning, Action<GraphRules> tamper)
        {
            var (header, state) = SaveFile.Read(path);
            warning = world == null ? null : SaveFile.Compare(header, world);
            if (SaveFile.DataHash(dataDirectory) != header.DataHash)
                throw new SaveException(SaveProblem.ChangedProgram, "The simulation's data files have changed since this history was saved, so it can't carry on as it was.");
            var planet = new PlanetWorld(SaveFile.WorldFrom(header.World));
            ulong[] marks = TileMarks.Of(planet.Blocks);
            if (SaveFile.TileHash(planet, marks) != header.TileHash)
                throw new SaveException(SaveProblem.ChangedProgram, "This program makes that planet differently from the one the history was saved on, so it can't carry on.");

            HistorySession session = Start(planet, header.SimSeed, dataDirectory, header.Title);
            session.Tamper = tamper;
            var root = (SaveRoot)GraphReader.Read(session.Rules(null), state);
            SimState.Apply(session, root);
            if (session.Day != header.Day) throw new SaveException("The save's day doesn't match its state.");
            return session;
        }
    }
}
