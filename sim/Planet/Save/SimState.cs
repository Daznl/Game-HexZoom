using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using RaceProgression.Compat;
using static MapData;

namespace SimPlanet.Saving
{
    // Everything a save holds, gathered under one object. Its field names are part of the format.
    internal sealed class SaveRoot
    {
        public GameManager Game;                 // land stocks, the ledger, roads, what is drawn on tiles
        public TimeCounter Clock;
        public RaceDataHolder Races;             // the races, and through them people, settlements, technology, everything of theirs
        public TimelineRecorder Recorder;
        public Chronicle Chronicle;
        public List<SimEvent> Events;
        public object Landmasses;                // Landmasses' numbering of this map, or null if never asked
        public List<Block> Blocks;               // the tiles that have changed since the history began
        // What the sim keeps in statics.
        public int[] Dice;
        public int NextRaceId;
        public int ProfessionChanges;
        public float WealthPerPerson;
    }

    /// <summary>
    /// Where a history's state is and how it goes back: what Begin makes again (referred to, or filled in place so that the
    /// clock's and technology's subscriptions stay), and the statics. A new class of objects needs nothing here; a new static
    /// that the history depends on does (StateGuardTests lists them all).
    /// </summary>
    internal static class SimState
    {
        private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static FieldInfo Static(Type type, string name) => type.GetField(name, Any)
            ?? throw new SaveException($"{type.Name}.{name} has gone: saving needs changing for it.");

        private static readonly FieldInfo NextRaceId = Static(typeof(RaceManager), "nextInstanceId");
        private static readonly PropertyInfo ProfessionChanges = typeof(Profession).GetProperty("Changes", Any);
        private static readonly FieldInfo LandmassTable = Static(typeof(Landmasses), "indexes");

        private static readonly Lazy<List<(object, string)>> Tables = new Lazy<List<(object, string)>>(() =>
        {
            var found = new List<(object, string)>();
            foreach (Assembly assembly in new[] { typeof(MapData).Assembly, typeof(RaceManager).Assembly, typeof(HistorySession).Assembly })
                foreach (Type type in assembly.GetTypes())
                {
                    if (type.ContainsGenericParameters || type.Namespace == "SimPlanet.Saving" || type.IsDefined(typeof(CompilerGeneratedAttribute))) continue;
                    foreach (FieldInfo f in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                        if (f.IsInitOnly && !f.FieldType.IsValueType && f.FieldType != typeof(string) && !f.Name.Contains('<') && f.GetValue(null) is object table)
                            found.Add((table, $"static:{type.FullName}.{f.Name}"));
                }
            return found;
        });

        private static object LandmassIndex(Dictionary<GenericCoordinate, Block> map)
        {
            object table = LandmassTable.GetValue(null);
            var arguments = new object[] { map, null };
            return (bool)table.GetType().GetMethod("TryGetValue").Invoke(table, arguments) ? arguments[1] : null;
        }

        private static void SetLandmassIndex(Dictionary<GenericCoordinate, Block> map, object index)
        {
            object table = LandmassTable.GetValue(null);
            if (index == null) table.GetType().GetMethod("Remove", new[] { typeof(Dictionary<GenericCoordinate, Block>) }).Invoke(table, new object[] { map });
            else table.GetType().GetMethod("AddOrUpdate").Invoke(table, new[] { map, index });
        }

        /// <summary>The rules to write (changedBlocks: the ones to keep) or read (null) the history of a session.</summary>
        public static GraphRules Rules(HistorySession session, List<Block> changedBlocks)
        {
            var rules = new GraphRules { Migrations = SaveMigrations.Current() };
            rules.Assemblies.Add(typeof(MapData).Assembly);
            rules.Assemblies.Add(typeof(RaceManager).Assembly);
            rules.Assemblies.Add(typeof(HistorySession).Assembly);

            rules.Ignored.Add((typeof(GameManager), "globalMap"));       // the same blocks as the planet's, by coordinate
            rules.Ignored.Add((typeof(GameManager), "gameMapBlocks"));   // the planet's blocks; the changed ones are saved
            rules.Ignored.Add((typeof(GameManager), "heights"));         // the planet's
            rules.Ignored.Add((typeof(GameManager), "small"));           // the planet's
            rules.Ignored.Add((typeof(TimeCounter), "raceStartActions")); // subscriptions: Begin makes them, Apply drops the past ones

            GameManager game = session.Run.GameManager;
            PlanetWorld planet = session.Planet;

            void Shared(object o, string key)
            {
                if (o == null) return;
                rules.Externals.TryAdd(o, key);
                rules.ExternalOnly.Add(o.GetType());
            }
            Shared(planet.Grid, "grid");
            Shared(planet.World, "world");
            for (int i = 0; i < planet.World.territory.Count; i++) Shared(planet.World.territory[i], "territory:" + i);
            Shared(game.json, "json");
            Shared(game.blockArrayCreator, "blockArrayCreator");

            TechnologyTree tree = TechnologyTree.Standard;
            Shared(tree, "technologies");
            foreach (var d in tree.Technologies) Shared(d, "technology:" + d.Id);
            BuildingCatalogue buildings = BuildingCatalogue.Standard;
            Shared(buildings, "buildings");
            foreach (var d in buildings.Buildings) Shared(d, "building:" + d.Id);
            TradeCatalogue trades = TradeCatalogue.Standard;
            Shared(trades, "trades");
            foreach (var d in trades.Trades) Shared(d, "trade:" + d.Id);
            foreach (var d in trades.Goods) Shared(d, "good:" + d.Id);
            foreach (var d in trades.Materials) Shared(d, "material:" + d.Id);
            ProfessionCatalogue professions = ProfessionCatalogue.Standard;
            Shared(professions, "professions");
            foreach (var d in professions.Kinds) Shared(d, "kind:" + d.Id);
            foreach (var d in professions.Levels) Shared(d, "level:" + d.Id);

            // The fixed tables the sim shares (a tile's slots of work, say): a copy would no longer be the same list.
            foreach (var (table, key) in Tables.Value) rules.Externals.TryAdd(table, key);

            // Blocks: changed ones are filled in place, the rest only referred to.
            var changed = changedBlocks == null ? null : new HashSet<Block>(changedBlocks, ReferenceEqualityComparer.Instance);
            for (int n = 0; n < planet.Blocks.Count; n++)
            {
                Block block = planet.Blocks[n];
                if (changed == null || changed.Contains(block)) rules.Anchors.Add(block, "block:" + n);
                if (changed == null || !changed.Contains(block)) rules.Externals.Add(block, "block:" + n);
            }

            void InPlace(object o, string key) => rules.Anchors.Add(o, key);
            RaceDataHolder holder = session.Run.Races.RaceDataHolder;
            InPlace(game, "game");
            InPlace(session.Run.Clock, "clock");
            InPlace(holder, "raceHolder");
            InPlace(holder.raceManagersList, "races");
            for (int i = 0; i < holder.raceManagersList.Count; i++)
            {
                InPlace(holder.raceManagersList[i], "race:" + i);
                InPlace(holder.raceManagersList[i].technology, "technology of race:" + i);
            }
            InPlace(session.Run.Recorder, "recorder");
            InPlace(session.Run.Recorder.Tracks, "tracks");
            for (int i = 0; i < session.Run.Recorder.Tracks.Count; i++) InPlace(session.Run.Recorder.Tracks[i], "track:" + i);
            InPlace(session.Chronicle, "chronicle");
            InPlace(session.Events, "events");

            // These have subscriptions or are what Begin made: a second one would be a copy that nothing drives.
            foreach (Type only in new[] { typeof(GameManager), typeof(TimeCounter), typeof(RaceManager), typeof(TechnologyManager),
                         typeof(TimelineRecorder), typeof(TimelineRecorder.RaceTrack), typeof(Chronicle) })
                rules.InPlaceOnly.Add(only);
            return rules;
        }

        public static SaveRoot Gather(HistorySession session, List<Block> changedBlocks) => new SaveRoot
        {
            Game = session.Run.GameManager,
            Clock = session.Run.Clock,
            Races = session.Run.Races.RaceDataHolder,
            Recorder = session.Run.Recorder,
            Chronicle = session.Chronicle,
            Events = session.Events,
            Landmasses = LandmassIndex(session.Run.GameManager.globalMap),
            Blocks = changedBlocks,
            Dice = Rng.SaveState(),
            NextRaceId = (int)NextRaceId.GetValue(null),
            ProfessionChanges = (int)ProfessionChanges.GetValue(null),
            WealthPerPerson = Wealth.PerPerson,
        };

        /// <summary>After the objects are filled: the statics, the dice last.</summary>
        public static void Apply(HistorySession session, SaveRoot root)
        {
            SetLandmassIndex(session.Run.GameManager.globalMap, root.Landmasses);
            NextRaceId.SetValue(null, root.NextRaceId);
            ProfessionChanges.SetValue(null, root.ProfessionChanges);
            Wealth.PerPerson = root.WealthPerPerson;

            // Races due to start in years already gone have started.
            object starts = typeof(TimeCounter).GetField("raceStartActions", Any).GetValue(session.Run.Clock);
            var pending = (Dictionary<int, List<Action<TimeCounter>>>)starts;
            foreach (int year in new List<int>(pending.Keys))
                if (year <= session.Run.Clock.currentYear) pending.Remove(year);

            Roads.Retrace(session.Run.GameManager); // saves from before roads were laid on the small hexes
            session.Run.Recorder.Upgrade();         // and from before the newest yearly figures

            // Saves from before crops came before herds and people wanted variety (decisions 269-276).
            foreach (RaceManager race in session.Races)
            {
                if (race.jobManager == null || race.buildingManager == null) continue;
                var old = race.buildingManager.AllTowns.Concat(race.buildingManager.Ruins).Where(t => t.FoodState.Variety == TownFood.Unknown).ToList();
                if (old.Count == 0) continue;
                foreach (Town town in old) town.FoodState.Variety = new TownFood().Variety;
                race.jobManager.NewYields(race);
            }

            foreach (RaceManager race in session.Races) race.jobManager?.NewDiggings(race);

            Rng.RestoreState(root.Dice);
        }
    }
}
