using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace SimPlanet.Saving
{
    /// <summary>
    /// Reads what GraphWriter wrote. Every object is made first (empty), so links can be set as they are read; dictionaries and
    /// sets are filled last, when their keys are whole and can be hashed. No constructor of the sim runs: an object is exactly
    /// its saved fields. Anchors are the caller's own objects, emptied and filled in place.
    /// </summary>
    public sealed class GraphReader
    {
        private sealed class TypeEntry
        {
            public Kind Kind;
            public string Name;              // as in the file, after renames
            public int[] Arguments;          // type numbers (an array's: its element)
            public string[] Fields;
            public Type Type;
            public FieldInfo[] Targets;      // a field to set for each saved one; null to drop it
            public (FieldInfo field, Func<object, object> make)[] Missing;
        }

        private readonly GraphRules rules;
        private readonly BinaryReader reader;
        private string[] strings;
        private TypeEntry[] types;
        private object[] objects;
        private readonly Dictionary<string, object> externals = new Dictionary<string, object>(StringComparer.Ordinal);
        private readonly List<Action> hashed = new List<Action>();
        private readonly List<Action> added = new List<Action>();

        private GraphReader(GraphRules rules, Stream stream)
        {
            this.rules = rules;
            reader = new BinaryReader(stream);
            foreach (var pair in rules.Externals) externals[pair.Value] = pair.Key;
        }

        public static object Read(GraphRules rules, byte[] bytes)
        {
            try { return new GraphReader(rules, new MemoryStream(bytes, writable: false)).Read(); }
            catch (Exception e) when (!(e is SaveException)) { throw new SaveException("The saved state can't be read: " + e.Message, e); }
        }

        private int Count() => reader.Read7BitEncodedInt();

        private object Read()
        {
            strings = new string[Count()];
            for (int i = 0; i < strings.Length; i++) strings[i] = reader.ReadString();
            ReadTypes();

            var anchors = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var pair in rules.Anchors) anchors[pair.Value] = pair.Key;
            objects = new object[Count()];
            var kinds = new TypeEntry[objects.Length];
            var lengths = new int[objects.Length];
            for (int i = 0; i < objects.Length; i++)
            {
                TypeEntry type = kinds[i] = types[Count()];
                int key = Count() - 1;
                if (type.Kind == Kind.Array) lengths[i] = Count();
                if (key >= 0)
                {
                    if (!anchors.TryGetValue(strings[key], out object anchor) || anchor.GetType() != type.Type)
                        throw new SaveException($"The save fills {strings[key]} ({type.Name}), which this history doesn't have.");
                    objects[i] = anchor;
                }
                else if (type.Kind == Kind.Array) objects[i] = Array.CreateInstance(type.Type.GetElementType(), lengths[i]);
                else if (type.Kind != Kind.Class) objects[i] = Activator.CreateInstance(type.Type);
                else if (type.Type == typeof(object)) objects[i] = new object();
                else
                {
                    if (rules.ExternalOnly.Contains(type.Type) || type.Type.IsAbstract) throw new SaveException($"The save wants a new {type.Name}, which can't be made.");
                    objects[i] = RuntimeHelpers.GetUninitializedObject(type.Type);
                }
            }
            int root = Count();
            for (int i = 0; i < objects.Length; i++) Contents(objects[i], kinds[i]);
            foreach (Action fill in hashed) fill();
            foreach (Action fill in added) fill();
            if (reader.BaseStream.Position != reader.BaseStream.Length) throw new SaveException("The saved state has bytes left over.");
            return objects[root];
        }

        private void ReadTypes()
        {
            types = new TypeEntry[Count()];
            for (int i = 0; i < types.Length; i++)
            {
                var t = types[i] = new TypeEntry { Kind = (Kind)reader.ReadByte() };
                if (t.Kind == Kind.Array) { t.Arguments = new[] { Count() }; continue; }
                t.Name = reader.ReadString();
                if (rules.Migrations.Types.TryGetValue(t.Name, out string renamed)) t.Name = renamed;
                t.Arguments = new int[Count()];
                for (int a = 0; a < t.Arguments.Length; a++) t.Arguments[a] = Count();
                if (t.Kind == Kind.Class || t.Kind == Kind.Struct)
                {
                    t.Fields = new string[Count()];
                    for (int f = 0; f < t.Fields.Length; f++) t.Fields[f] = reader.ReadString();
                }
            }
            foreach (TypeEntry t in types) Resolve(t);
            foreach (TypeEntry t in types)
                if (t.Fields != null) Match(t);
        }

        private Type Resolve(TypeEntry t)
        {
            if (t.Type != null) return t.Type;
            if (t.Kind == Kind.Array) return t.Type = Resolve(types[t.Arguments[0]]).MakeArrayType();
            Type named = Named(t.Name);
            if (t.Arguments.Length > 0) named = named.MakeGenericType(t.Arguments.Select(a => Resolve(types[a])).ToArray());
            if (!rules.Allowed(named)) throw new SaveException($"The save names {t.Name}, which is not something it may hold.");
            return t.Type = named;
        }

        private Type Named(string name)
        {
            if (name == typeof(string).FullName) return typeof(string);
            if (name == typeof(object).FullName) return typeof(object);
            foreach (Type known in GraphRules.Containers.Concat(GraphRules.Tuples).Append(typeof(Nullable<>)))
                if (known.FullName == name) return known;
            foreach (Assembly assembly in rules.Assemblies)
                if (assembly.GetType(name) is Type found) return found;
            Type primitive = typeof(int).Assembly.GetType(name);
            if (primitive != null && primitive.IsPrimitive) return primitive;
            throw new SaveException(SaveProblem.Older, $"The save holds a {name}, which this version doesn't have (a migration is needed for it).");
        }

        // The saved field names against today's fields.
        private void Match(TypeEntry t)
        {
            if (t.Type == typeof(object)) { t.Targets = Array.Empty<FieldInfo>(); t.Missing = Array.Empty<(FieldInfo, Func<object, object>)>(); return; }
            var current = rules.FieldsOf(t.Type).ToDictionary(GraphRules.NameOf, StringComparer.Ordinal);
            string name = t.Type.IsGenericType ? t.Type.GetGenericTypeDefinition().FullName : t.Type.FullName;
            t.Targets = new FieldInfo[t.Fields.Length];
            for (int i = 0; i < t.Fields.Length; i++)
            {
                string field = t.Fields[i];
                if (rules.Migrations.Fields.TryGetValue((name, field), out string renamed))
                {
                    if (renamed == null) continue;
                    field = renamed;
                }
                if (!current.Remove(field, out t.Targets[i]))
                    throw new SaveException(SaveProblem.Older, $"The save has {name}.{field}, which this version doesn't (a migration is needed for it).");
            }
            t.Missing = current.Select(left =>
            {
                if (!rules.Migrations.Added.TryGetValue((name, left.Key), out var make))
                    throw new SaveException(SaveProblem.Older, $"The save lacks {name}.{left.Key} (a migration is needed for it).");
                return (left.Value, make);
            }).ToArray();
        }

        private void Contents(object o, TypeEntry type)
        {
            switch (type.Kind)
            {
                case Kind.Array:
                {
                    var array = (Array)o;
                    Type element = type.Type.GetElementType();
                    for (int i = 0; i < array.Length; i++) array.SetValue(Value(element), i);
                    break;
                }
                case Kind.List:
                {
                    var list = (IList)o;
                    Type element = type.Type.GetGenericArguments()[0];
                    int n = Count();
                    list.Clear();
                    for (int i = 0; i < n; i++) list.Add(Value(element));
                    break;
                }
                case Kind.Queue:
                case Kind.Stack:
                {
                    Type element = type.Type.GetGenericArguments()[0];
                    var items = new object[Count()];
                    for (int i = 0; i < items.Length; i++) items[i] = Value(element);
                    type.Type.GetMethod("Clear").Invoke(o, null);
                    if (type.Kind == Kind.Stack) Array.Reverse(items);
                    MethodInfo add = type.Type.GetMethod(type.Kind == Kind.Stack ? "Push" : "Enqueue");
                    foreach (object item in items) add.Invoke(o, new[] { item });
                    break;
                }
                case Kind.SortedDictionary:
                {
                    var map = (IDictionary)o;
                    Type key = type.Type.GetGenericArguments()[0], value = type.Type.GetGenericArguments()[1];
                    int n = Count();
                    map.Clear();
                    for (int i = 0; i < n; i++) { object k = Value(key); map.Add(k, Value(value)); }
                    break;
                }
                case Kind.Dictionary:
                {
                    var (used, free) = ReadSlots();
                    Type key = type.Type.GetGenericArguments()[0], value = type.Type.GetGenericArguments()[1];
                    var entries = new (object key, object value)[used - free.Count];
                    for (int i = 0; i < entries.Length; i++) { object k = Value(key); entries[i] = (k, Value(value)); }
                    var map = (IDictionary)o;
                    hashed.Add(() =>
                    {
                        map.Clear();
                        object none = value.IsValueType ? Activator.CreateInstance(value) : null;
                        Slots.Fill(used, free, entries, key, e => map.Add(e.key, e.value), standIn => map.Add(standIn, none), standIn => map.Remove(standIn));
                    });
                    break;
                }
                case Kind.HashSet:
                {
                    var (used, free) = ReadSlots();
                    Type element = type.Type.GetGenericArguments()[0];
                    var items = new object[used - free.Count];
                    for (int i = 0; i < items.Length; i++) items[i] = Value(element);
                    MethodInfo clear = type.Type.GetMethod("Clear"), add = type.Type.GetMethod("Add"), remove = type.Type.GetMethod("Remove");
                    hashed.Add(() =>
                    {
                        clear.Invoke(o, null);
                        Action<object> put = item => add.Invoke(o, new[] { item });
                        Slots.Fill(used, free, items, element, put, put, standIn => remove.Invoke(o, new[] { standIn }));
                    });
                    break;
                }
                default:
                    Fields(o, type);
                    break;
            }
        }

        private (int used, List<int> free) ReadSlots()
        {
            int used = Count(), freeCount = Count();
            var free = new List<int>(freeCount);
            for (int i = 0; i < freeCount; i++) free.Add(Count());
            return (used, free);
        }

        private void Fields(object o, TypeEntry type)
        {
            foreach (FieldInfo f in type.Targets)
            {
                if (f == null) Value(null);
                else f.SetValue(o, Value(f.FieldType));
            }
            foreach (var (field, make) in type.Missing)
            {
                if (type.Kind == Kind.Struct) field.SetValue(o, make(o));
                else added.Add(() => field.SetValue(o, make(o)));
            }
        }

        // The next value, as what the place it goes to is declared to hold (null: it is being thrown away).
        private object Value(Type declared)
        {
            Type target = declared == null ? null : Nullable.GetUnderlyingType(declared) ?? declared;
            var tag = (Tag)reader.ReadByte();
            switch (tag)
            {
                case Tag.Null:
                    return null;
                case Tag.Object:
                    return objects[Count()];
                case Tag.External:
                {
                    string key = strings[Count()];
                    if (!externals.TryGetValue(key, out object known)) throw new SaveException($"The save refers to {key}, which this history doesn't have.");
                    return known;
                }
                case Tag.Text:
                    return strings[Count()];
                case Tag.Boxed:
                {
                    Type actual = types[Count()].Type;
                    return Value(actual);
                }
                case Tag.Single:
                    return Number(reader.ReadSingle(), target);
                case Tag.Double:
                    return Number(reader.ReadDouble(), target);
                case Tag.Integer:
                {
                    long coded = reader.Read7BitEncodedInt64();
                    long whole = unchecked((long)((ulong)coded >> 1) ^ -(coded & 1));
                    if (target == null) return null;
                    if (target.IsEnum) return Enum.ToObject(target, whole);
                    if (target == typeof(ulong)) return unchecked((ulong)whole);
                    return Number(whole, target);
                }
                case Tag.Struct:
                {
                    TypeEntry type = types[Count()];
                    object box = RuntimeHelpers.GetUninitializedObject(type.Type);
                    Fields(box, type);
                    return box;
                }
                default:
                    throw new SaveException($"The saved state is damaged (a value of kind {(int)tag}).");
            }
        }

        private static object Number(object value, Type target) =>
            target == null || target == typeof(object) || value.GetType() == target ? value : Convert.ChangeType(value, target);
    }
}
