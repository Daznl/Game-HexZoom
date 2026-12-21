using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RaceProgression.Compat;
using SimPlanet.Saving;

// A number for everything a history holds, written apart from the saver on purpose: it walks the objects its own way (no rules,
// no anchors, no saved list of changed tiles), so something the save forgets shows as a different number. One line per part,
// to say where.
internal static class StateFingerprint
{
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    public static List<string> Of(HistorySession session)
    {
        var walk = new Walk();
        var lines = new List<string>();
        void Part(string name, object root) => lines.Add($"{name}: {walk.Hash(root):x16}");

        var game = session.Run.GameManager;
        Part("dice", Rng.SaveState());
        Part("clock", session.Run.Clock);
        var races = session.Run.Races.RaceDataHolder.raceManagersList;
        for (int i = 0; i < races.Count; i++)
        {
            // Each in two goes, so a difference says which half.
            Part($"race {i} people", new object[] { races[i].aliveCharacters, races[i].deadCharacters, races[i].LivingTogether });
            Part($"race {i} rest", races[i]);
        }
        Part("land stocks", game.Land);
        Part("ledger", game.Ledger);
        Part("roads", game.roadLinks);
        Part("markers", game.mapBuildings);
        Part("blocks", game.gameMapBlocks);
        Part("recorder", session.Run.Recorder);
        Part("chronicle", session.Chronicle);
        Part("events", session.Events);
        object table = typeof(Landmasses).GetField("indexes", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        var asked = new object[] { game.globalMap, null };
        table.GetType().GetMethod("TryGetValue").Invoke(table, asked);
        Part("landmasses", asked[1]);
        Part("statics", new object[]
        {
            typeof(RaceManager).GetField("nextInstanceId", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null),
            Wealth.PerPerson,
        });
        return lines;
    }

    private sealed class Walk
    {
        private readonly Dictionary<object, int> seen = new Dictionary<object, int>(ReferenceEqualityComparer.Instance);
        private readonly Dictionary<Type, FieldInfo[]> fields = new Dictionary<Type, FieldInfo[]>();
        private ulong hash;

        private void Mix(ulong value) => hash = (hash ^ value) * 1099511628211UL;
        private void Mix(string text) { foreach (char c in text) Mix(c); Mix((ulong)text.Length); }

        public ulong Hash(object root)
        {
            hash = 14695981039346656037UL;
            var waiting = new Stack<object>();
            waiting.Push(root);
            while (waiting.Count > 0) One(waiting.Pop(), waiting);
            return hash;
        }

        // Values are mixed at once; objects the first time they are met, after that by their number.
        private void One(object value, Stack<object> waiting)
        {
            switch (value)
            {
                case null: Mix(0x9E37); return;
                case string text: Mix(text); return;
                case float s: Mix(unchecked((ulong)BitConverter.SingleToInt32Bits(s))); return;
                case double d: Mix(unchecked((ulong)BitConverter.DoubleToInt64Bits(d))); return;
                case Enum e: Mix(unchecked((ulong)Convert.ToInt64(e))); return;
                case ulong u: Mix(u); return;
                case Delegate: return;
                case Json: case BlockArrayCreator: return;
                case SimPlanet.HexGrid: return;
                case SmallGround: return; // the planet's; its cache of what can be walked follows from the land
            }
            Type type = value.GetType();
            if (type.IsPrimitive) { Mix(unchecked((ulong)Convert.ToInt64(value))); return; }
            if (!type.IsValueType)
            {
                if (seen.TryGetValue(value, out int number)) { Mix(0x5EE4); Mix((ulong)number); return; }
                seen[value] = seen.Count;
            }
            Mix(type.Name);
            var parts = new List<object>();
            if (value is IDictionary map)
                foreach (DictionaryEntry e in map) { parts.Add(e.Key); parts.Add(e.Value); }
            else if (value is IEnumerable list && type.Namespace != null && type.Namespace.StartsWith("System") || value is Array)
                foreach (object item in (IEnumerable)value) parts.Add(item);
            else
            {
                if (!fields.TryGetValue(type, out FieldInfo[] found))
                {
                    var all = new List<FieldInfo>();
                    for (Type t = type; t != null && t != typeof(object); t = t.BaseType) all.AddRange(t.GetFields(Fields));
                    // The clock's waiting race starts are subscriptions; the map by coordinate is the blocks again.
                    fields[type] = found = all.Where(f => f.Name != "raceStartActions" && f.Name != "globalMap").OrderBy(f => f.Name, StringComparer.Ordinal).ToArray();
                }
                // The count of changes in callings runs on from one history to the next in a process: a job's cache matters
                // only by whether it is up to date.
                foreach (FieldInfo f in found)
                    parts.Add(f.Name == "CachedLevelVersion" ? (object)(found.First(h => h.Name == "CachedLevelHolder").GetValue(value) != null && (int)f.GetValue(value) == Profession.Changes) : f.GetValue(value));
            }
            Mix((ulong)parts.Count);
            // Values first, in order; objects are pushed so that they are walked in order too.
            for (int i = parts.Count - 1; i >= 0; i--) waiting.Push(parts[i]);
        }
    }
}
