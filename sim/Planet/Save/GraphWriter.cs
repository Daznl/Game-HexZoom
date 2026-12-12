using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace SimPlanet.Saving
{
    /// <summary>
    /// Writes everything reachable from one object. The layout: the string table, the type table (with each type's field
    /// names), the object table (type, anchor key, array length), the root's number, then every object's contents in order.
    /// Objects are written from a queue, not by recursion: family links run very deep.
    /// </summary>
    public sealed class GraphWriter
    {
        private readonly GraphRules rules;
        private readonly Dictionary<object, int> numbers = new Dictionary<object, int>(ReferenceEqualityComparer.Instance);
        private readonly List<object> objects = new List<object>();
        private readonly Dictionary<string, int> strings = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly List<string> stringList = new List<string>();
        private readonly Dictionary<Type, int> types = new Dictionary<Type, int>();
        private readonly List<Type> typeList = new List<Type>();
        private readonly BinaryWriter body;

        private GraphWriter(GraphRules rules, Stream stream)
        {
            this.rules = rules;
            body = new BinaryWriter(stream);
        }

        public static byte[] Write(GraphRules rules, object root)
        {
            var bodies = new MemoryStream();
            var w = new GraphWriter(rules, bodies);
            int first = w.Number(root);
            for (int i = 0; i < w.objects.Count; i++)
            {
                object o = w.objects[i];
                try { w.Contents(o); }
                catch (Exception e) when (!(e is SaveException)) { throw new SaveException($"Couldn't save a {o.GetType().FullName}: {e.Message}", e); }
            }
            w.body.Flush();

            // The object table first, as making its entries adds types and strings.
            var table = new MemoryStream();
            var t = new BinaryWriter(table);
            t.Write7BitEncodedInt(w.objects.Count);
            foreach (object o in w.objects)
            {
                t.Write7BitEncodedInt(w.TypeNumber(o.GetType()));
                t.Write7BitEncodedInt(rules.Anchors.TryGetValue(o, out string key) ? w.StringNumber(key) + 1 : 0);
                if (o is Array array) t.Write7BitEncodedInt(array.Length);
            }
            t.Write7BitEncodedInt(first);
            t.Flush();

            var schema = new MemoryStream();
            var s = new BinaryWriter(schema);
            for (int i = 0; i < w.typeList.Count; i++) w.Describe(s, w.typeList[i]); // the list grows as arguments are met
            s.Flush();

            var all = new MemoryStream();
            var a = new BinaryWriter(all);
            a.Write7BitEncodedInt(w.stringList.Count);
            foreach (string text in w.stringList) a.Write(text);
            a.Write7BitEncodedInt(w.typeList.Count);
            a.Flush();
            schema.WriteTo(all);
            table.WriteTo(all);
            bodies.WriteTo(all);
            return all.ToArray();
        }

        private int Number(object o)
        {
            if (numbers.TryGetValue(o, out int n)) return n;
            Type type = o.GetType();
            if (!rules.Allowed(type)) throw new SaveException($"A {type.FullName} is in the history's state, which the save can't hold.");
            if (rules.ExternalOnly.Contains(type)) throw new SaveException($"A {type.FullName} that isn't one of the shared ones is in the history's state ({o}).");
            if (rules.InPlaceOnly.Contains(type) && !rules.Anchors.ContainsKey(o))
                throw new SaveException($"A {type.FullName} that the history didn't begin with is in its state.");
            numbers[o] = n = objects.Count;
            objects.Add(o);
            return n;
        }

        private int StringNumber(string text)
        {
            if (strings.TryGetValue(text, out int n)) return n;
            strings[text] = n = stringList.Count;
            stringList.Add(text);
            return n;
        }

        private int TypeNumber(Type type)
        {
            if (types.TryGetValue(type, out int n)) return n;
            types[type] = n = typeList.Count;
            typeList.Add(type);
            return n;
        }

        // A type: what kind, its name, its arguments, and for classes and structs its field names.
        private void Describe(BinaryWriter s, Type type)
        {
            Kind kind = GraphRules.KindOf(type);
            s.Write((byte)kind);
            if (kind == Kind.Array)
            {
                s.Write7BitEncodedInt(TypeNumber(type.GetElementType()));
                return;
            }
            Type named = type.IsGenericType ? type.GetGenericTypeDefinition() : type;
            s.Write(named.FullName);
            Type[] arguments = type.IsGenericType ? type.GetGenericArguments() : Type.EmptyTypes;
            s.Write7BitEncodedInt(arguments.Length);
            foreach (Type argument in arguments) s.Write7BitEncodedInt(TypeNumber(argument));
            if (kind == Kind.Class || kind == Kind.Struct)
            {
                FieldInfo[] fields = type == typeof(object) ? Array.Empty<FieldInfo>() : rules.FieldsOf(type);
                s.Write7BitEncodedInt(fields.Length);
                foreach (FieldInfo f in fields) s.Write(GraphRules.NameOf(f));
            }
        }

        private void Contents(object o)
        {
            Type type = o.GetType();
            switch (GraphRules.KindOf(type))
            {
                case Kind.Array:
                {
                    Type element = type.GetElementType();
                    foreach (object item in (Array)o) Value(item, element);
                    break;
                }
                case Kind.List:
                case Kind.Queue:
                case Kind.Stack: // written top first; the reader pushes them backwards
                {
                    Type element = type.GetGenericArguments()[0];
                    body.Write7BitEncodedInt((int)type.GetProperty("Count").GetValue(o));
                    foreach (object item in (IEnumerable)o) Value(item, element);
                    break;
                }
                case Kind.Dictionary:
                {
                    CheckComparer(o, type.GetGenericArguments()[0]);
                    WriteSlots(o);
                    Type key = type.GetGenericArguments()[0], value = type.GetGenericArguments()[1];
                    IDictionaryEnumerator e = ((IDictionary)o).GetEnumerator();
                    while (e.MoveNext()) { Value(e.Key, key); Value(e.Value, value); }
                    break;
                }
                case Kind.SortedDictionary:
                {
                    Type key = type.GetGenericArguments()[0], value = type.GetGenericArguments()[1];
                    body.Write7BitEncodedInt(((IDictionary)o).Count);
                    IDictionaryEnumerator e = ((IDictionary)o).GetEnumerator();
                    while (e.MoveNext()) { Value(e.Key, key); Value(e.Value, value); }
                    break;
                }
                case Kind.HashSet:
                {
                    Type element = type.GetGenericArguments()[0];
                    CheckComparer(o, element);
                    WriteSlots(o);
                    foreach (object item in (IEnumerable)o) Value(item, element);
                    break;
                }
                default:
                    if (type != typeof(object))
                        foreach (FieldInfo f in rules.FieldsOf(type)) Value(f.GetValue(o), f.FieldType);
                    break;
            }
        }

        private void WriteSlots(object collection)
        {
            var (used, free) = Slots.Of(collection);
            body.Write7BitEncodedInt(used);
            body.Write7BitEncodedInt(free.Count);
            foreach (int slot in free) body.Write7BitEncodedInt(slot);
        }

        // A reader makes every dictionary and set with the ordinary comparer, so a special one would be lost.
        private static void CheckComparer(object collection, Type key)
        {
            object comparer = collection.GetType().GetProperty("Comparer").GetValue(collection);
            object usual = typeof(EqualityComparer<>).MakeGenericType(key).GetProperty("Default").GetValue(null);
            if (!Equals(comparer, usual)) throw new SaveException($"A {collection.GetType().Name} with its own comparer is in the history's state.");
        }

        private void Value(object value, Type declared)
        {
            if (value == null) { body.Write((byte)Tag.Null); return; }
            if (rules.Externals.TryGetValue(value, out string key))
            {
                body.Write((byte)Tag.External);
                body.Write7BitEncodedInt(StringNumber(key));
                return;
            }
            Type type = value.GetType();
            if (type == typeof(string))
            {
                body.Write((byte)Tag.Text);
                body.Write7BitEncodedInt(StringNumber((string)value));
                return;
            }
            if (type.IsPrimitive || type.IsEnum)
            {
                Type expected = Nullable.GetUnderlyingType(declared) ?? declared;
                if (expected != type)
                {
                    body.Write((byte)Tag.Boxed);
                    body.Write7BitEncodedInt(TypeNumber(type));
                }
                if (value is float single) { body.Write((byte)Tag.Single); body.Write(single); }
                else if (value is double number) { body.Write((byte)Tag.Double); body.Write(number); }
                else
                {
                    long whole = value is ulong big ? unchecked((long)big) : Convert.ToInt64(value);
                    body.Write((byte)Tag.Integer);
                    body.Write7BitEncodedInt64(unchecked((whole << 1) ^ (whole >> 63))); // small either side of zero stays short
                }
                return;
            }
            if (type.IsValueType)
            {
                if (!rules.Allowed(type)) throw new SaveException($"A {type.FullName} is in the history's state, which the save can't hold.");
                body.Write((byte)Tag.Struct);
                body.Write7BitEncodedInt(TypeNumber(type));
                foreach (FieldInfo f in rules.FieldsOf(type)) Value(f.GetValue(value), f.FieldType);
                return;
            }
            if (value is Delegate) throw new SaveException($"A subscription ({type.Name}) is held in a collection, which can't be saved.");
            body.Write((byte)Tag.Object);
            body.Write7BitEncodedInt(Number(value));
        }
    }
}
