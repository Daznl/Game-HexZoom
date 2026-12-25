using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

// A graph of objects written to bytes and read back (docs/DECISIONS.md 76). Every field of every object is saved by itself, so
// state added to the simulation is saved without anyone writing code for it. Shared objects stay shared, collections keep their
// order (and dictionaries and sets their free slots), and the file names its types and fields so a later version can still read it.
namespace SimPlanet.Saving
{
    /// <summary>What is wrong with a save, so the game can say it plainly.</summary>
    public enum SaveProblem { Other, Missing, NotASave, Damaged, Older, Newer, OtherWorld, ChangedProgram }

    public sealed class SaveException : Exception
    {
        public SaveProblem Problem { get; }
        public SaveException(string message, Exception inner = null) : base(message, inner) { }
        public SaveException(SaveProblem problem, string message, Exception inner = null) : base(message, inner) => Problem = problem;
    }

    // The first byte of every value in the file. The numbers are part of the format.
    internal enum Tag : byte
    {
        Null = 0,
        Object = 1,    // an object's number
        Integer = 2,   // any whole number, bool, char or enum
        Single = 3,
        Double = 4,
        Text = 5,      // a number in the string table
        Struct = 6,    // a type number, then its fields
        External = 7,  // a key (string table) of something the reader makes itself
        Boxed = 8,     // a type number, then an Integer, Single or Double: for a value held as object or interface
    }

    internal enum Kind : byte { Class, Struct, Array, List, Dictionary, HashSet, Queue, Stack, SortedDictionary, Primitive, Text }

    /// <summary>What a graph is written and read against.</summary>
    public sealed class GraphRules
    {
        /// <summary>Only types of these assemblies (and the collections below) are ever made from a file.</summary>
        public readonly List<Assembly> Assemblies = new List<Assembly>();
        /// <summary>Things the reader has already (the planet, the catalogues): saved as their key only.</summary>
        public readonly Dictionary<object, string> Externals = new Dictionary<object, string>(ReferenceEqualityComparer.Instance);
        /// <summary>Objects the reader has already but whose contents are saved: they are filled in place.</summary>
        public readonly Dictionary<object, string> Anchors = new Dictionary<object, string>(ReferenceEqualityComparer.Instance);
        /// <summary>Types that must be an external: meeting one that isn't registered is a mistake, not something to copy.</summary>
        public readonly HashSet<Type> ExternalOnly = new HashSet<Type>();
        /// <summary>Types that must be one of the anchors: a new one would be driven by nothing.</summary>
        public readonly HashSet<Type> InPlaceOnly = new HashSet<Type>();
        /// <summary>Fields left alone, by declaring type and name.</summary>
        public readonly HashSet<(Type, string)> Ignored = new HashSet<(Type, string)>();
        public SaveMigrations Migrations = new SaveMigrations();
        /// <summary>More externals, found when asked for rather than listed: the tens of thousands of tiles. Null when it isn't one.</summary>
        public Func<object, string> ExternalOf;
        internal string ignoredKey;   // Ignored as one string, for the writer's compiled code; made once the rules are set

        private readonly Dictionary<Type, FieldInfo[]> fields = new Dictionary<Type, FieldInfo[]>();

        /// <summary>The field's name in the file: a property's backing field goes by the property's name.</summary>
        public static string NameOf(FieldInfo f) => f.Name.Length > 0 && f.Name[0] == '<' ? f.Name.Substring(1, f.Name.IndexOf('>') - 1) : f.Name;

        /// <summary>Every saved field of a type, its base types' first. Delegates (subscriptions) are never saved.</summary>
        public FieldInfo[] FieldsOf(Type type)
        {
            if (fields.TryGetValue(type, out FieldInfo[] known)) return known;
            var found = new List<FieldInfo>();
            var chain = new List<Type>();
            for (Type t = type; t != null && t != typeof(object) && t != typeof(ValueType); t = t.BaseType) chain.Add(t);
            chain.Reverse();
            foreach (Type t in chain)
                foreach (FieldInfo f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly).OrderBy(f => f.MetadataToken))
                    if (!typeof(Delegate).IsAssignableFrom(f.FieldType) && !Ignored.Contains((t, NameOf(f)))) found.Add(f);
            if (found.Select(NameOf).Distinct().Count() != found.Count) throw new SaveException($"{type.FullName} has two fields of one name.");
            return fields[type] = found.ToArray();
        }

        internal static readonly Type[] Containers =
        {
            typeof(List<>), typeof(Dictionary<,>), typeof(HashSet<>), typeof(Queue<>), typeof(Stack<>), typeof(SortedDictionary<,>),
        };

        internal static readonly Type[] Tuples =
        {
            typeof(ValueTuple<>), typeof(ValueTuple<,>), typeof(ValueTuple<,,>), typeof(ValueTuple<,,,>), typeof(ValueTuple<,,,,>),
            typeof(ValueTuple<,,,,,>), typeof(ValueTuple<,,,,,,>),
        };

        internal bool Allowed(Type t)
        {
            if (t.IsArray) return t.GetArrayRank() == 1 && Allowed(t.GetElementType());
            if (t.IsPrimitive || t == typeof(string) || t == typeof(object)) return true;
            if (t.IsGenericType)
            {
                Type open = t.GetGenericTypeDefinition();
                return (Containers.Contains(open) || Tuples.Contains(open) || open == typeof(Nullable<>) || Assemblies.Contains(open.Assembly))
                    && t.GetGenericArguments().All(Allowed);
            }
            return Assemblies.Contains(t.Assembly);
        }

        internal static Kind KindOf(Type t)
        {
            if (t == typeof(string)) return Kind.Text;
            if (t.IsPrimitive || t.IsEnum) return Kind.Primitive;
            if (t.IsArray) return Kind.Array;
            if (t.IsGenericType)
            {
                int i = Array.IndexOf(Containers, t.GetGenericTypeDefinition());
                if (i >= 0) return (Kind)((int)Kind.List + i);
            }
            return t.IsValueType ? Kind.Struct : Kind.Class;
        }
    }

    /// <summary>
    /// What to do with a save written before a type or field changed. A save names every type and field it holds; a name that no
    /// longer fits must be dealt with here, or the save is refused (rather than half read).
    /// </summary>
    public sealed class SaveMigrations
    {
        /// <summary>Old type name (as in the file, without type arguments) to the new one.</summary>
        public readonly Dictionary<string, string> Types = new Dictionary<string, string>();
        /// <summary>(type, old field name) to the new name; null when the field is gone and its value is to be dropped.</summary>
        public readonly Dictionary<(string type, string field), string> Fields = new Dictionary<(string, string), string>();
        /// <summary>(type, field) a save may lack, with what to give an object read from such a save (called once it is filled).</summary>
        public readonly Dictionary<(string type, string field), Func<object, object>> Added = new Dictionary<(string, string), Func<object, object>>();

        /// <summary>The migrations of this version of the program.</summary>
        public static SaveMigrations Current()
        {
            var migrations = new SaveMigrations();
            // Saves from before roads took work to lay.
            migrations.Added[("RaceManager", "roadWorks")] = _ => new List<RoadProject>();
            // Saves from before footpaths and roads to sites.
            migrations.Added[("RaceManager", "trackWear")] = _ => new Dictionary<int, int>();
            // Saves from before fields remembered being farmed: the next month marks those farmers hold.
            migrations.Added[("Site", "Farmed")] = _ => false;
            migrations.Added[("JobManager+WorkedTile", "Effort")] = _ => 0f;
            migrations.Added[("RoadProject", "ToSite")] = _ => false;
            // Saves from before roads were laid on the small hexes: SimState.Apply traces the old ones there.
            migrations.Added[("GameManager", "smallRoads")] = _ => new Dictionary<int, byte>();
            migrations.Added[("RoadProject", "Small")] = _ => null;
            // Saves from before footpaths stayed in the land and roads wore out.
            migrations.Added[("GameManager", "trails")] = _ => new Dictionary<int, Trail>();
            migrations.Added[("GameManager", "smallTrails")] = _ => new Dictionary<int, byte>();
            migrations.Added[("GameManager", "trailNodes")] = _ => new Dictionary<int, int>();
            migrations.Added[("GameManager", "roadIdle")] = _ => new Dictionary<int, int>();
            // Saves from before gold and silver were their own.
            migrations.Added[("TileStock", "Precious")] = _ => 0.0;
            migrations.Added[("TileStock", "PreciousFull")] = _ => 0.0;
            migrations.Added[("TileStock", "PreciousTaken")] = _ => 0.0;
            migrations.Added[("TileStock", "GoldMine")] = _ => new Site();
            migrations.Added[("ResourceStruct", "Precious")] = _ => 0;
            migrations.Added[("ResourceStruct", "PreciousProductionRate")] = _ => 0;
            migrations.Added[("ResourceStruct", "PreciousPriority")] = _ => 0f;
            migrations.Added[("Block", "hasPrecious")] = _ => false;
            // Saves from before cliffs stopped walkers.
            migrations.Added[("Job", "CutOff")] = _ => false;
            // Saves from before crops came before herds and people wanted variety: SimState.Apply brings their land to today's yields.
            migrations.Added[("TownFood", "Variety")] = _ => TownFood.Unknown;
            // Decision 282: everyone counts as grown until the first day is played.
            migrations.Added[("TownFood", "Ration")] = _ => 1f;
            // Decision 284: nobody had raided anybody.
            migrations.Added[("Shock", "By")] = _ => null;
            // Saves from before herds grazed the fields: the next month works it out.
            migrations.Added[("Herd", "Stubble")] = _ => 0;
            // Decision 287: made up over the following year; until then its places are villages.
            migrations.Added[("Town", "TownWork")] = _ => 0f;
            return migrations;
        }
    }
}
