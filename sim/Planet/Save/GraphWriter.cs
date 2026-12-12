using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Text;

namespace SimPlanet.Saving
{
    /// <summary>
    /// Writes everything reachable from one object. The layout: the string table, the type table (with each type's field
    /// names), the object table (type, anchor key, array length), the root's number, then every object's contents in order.
    /// Objects are written from a queue, not by recursion: family links run very deep.
    ///
    /// The simulation waits while this runs, so it reads fields with code compiled for each class (no reflection and no boxing
    /// for each value).
    /// </summary>
    public sealed class GraphWriter
    {
        private readonly GraphRules rules;
        private readonly Dictionary<object, int> numbers;
        private readonly List<object> objects;
        private readonly Dictionary<string, int> strings = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly List<string> stringList = new List<string>();
        private readonly Dictionary<Type, TypeInfo> types = new Dictionary<Type, TypeInfo>();
        private readonly List<Type> typeList = new List<Type>();
        private readonly ByteSink body;

        /// <summary>How a type's contents are written, made once for the type and these rules.</summary>
        private sealed class TypeInfo
        {
            public int Number = -1;                  // in this file's type table
            public Action<GraphWriter, object> Contents;
            public bool Reference;                   // passed Allowed, ExternalOnly and InPlaceOnly checks already
            public bool InPlaceOnly;
        }

        private GraphWriter(GraphRules rules, int expected)
        {
            this.rules = rules;
            body = new ByteSink(Math.Max(1 << 16, expected * 24));
            numbers = new Dictionary<object, int>(expected, ReferenceEqualityComparer.Instance);
            objects = new List<object>(expected);
        }

        private static int lastObjects;   // how many the last save had: saves grow slowly, so tables are made about that size

        public static byte[] Write(GraphRules rules, object root)
        {
            var w = new GraphWriter(rules, lastObjects + lastObjects / 8);
            w.Number(root);
            for (int i = 0; i < w.objects.Count; i++)
            {
                object o = w.objects[i];
                try { w.types[o.GetType()].Contents(w, o); }
                catch (Exception e) when (!(e is SaveException)) { throw new SaveException($"Couldn't save a {o.GetType().FullName}: {e.Message}", e); }
            }
            lastObjects = w.objects.Count;

            // The object table first, as making its entries adds types and strings.
            var table = new ByteSink(w.objects.Count * 3 + 16);
            table.Count(w.objects.Count);
            foreach (object o in w.objects)
            {
                table.Count(w.TypeNumber(o.GetType()));
                table.Count(rules.Anchors.TryGetValue(o, out string key) ? w.StringNumber(key) + 1 : 0);
                if (o is Array array) table.Count(array.Length);
            }
            table.Count(0); // the root is the first object

            var schema = new MemoryStream();
            var s = new BinaryWriter(schema);
            for (int i = 0; i < w.typeList.Count; i++) w.Describe(s, w.typeList[i]); // the list grows as arguments are met
            s.Flush();

            var head = new MemoryStream();
            var a = new BinaryWriter(head);
            a.Write7BitEncodedInt(w.stringList.Count);
            foreach (string text in w.stringList) a.Write(text);
            a.Write7BitEncodedInt(w.typeList.Count);
            a.Flush();

            var all = new byte[head.Length + schema.Length + table.Length + w.body.Length];
            head.GetBuffer().AsSpan(0, (int)head.Length).CopyTo(all);
            int at = (int)head.Length;
            schema.GetBuffer().AsSpan(0, (int)schema.Length).CopyTo(all.AsSpan(at));
            at += (int)schema.Length;
            table.Written.CopyTo(all.AsSpan(at));
            at += table.Length;
            w.body.Written.CopyTo(all.AsSpan(at));
            return all;
        }

        private TypeInfo InfoOf(Type type)
        {
            if (!types.TryGetValue(type, out TypeInfo info)) types[type] = info = new TypeInfo();
            return info;
        }

        private int Number(object o)
        {
            if (numbers.TryGetValue(o, out int n)) return n;
            Type type = o.GetType();
            TypeInfo info = InfoOf(type);
            if (!info.Reference)
            {
                if (!rules.Allowed(type)) throw new SaveException($"A {type.FullName} is in the history's state, which the save can't hold.");
                if (rules.ExternalOnly.Contains(type)) throw new SaveException($"A {type.FullName} that isn't one of the shared ones is in the history's state ({o}).");
                info.InPlaceOnly = rules.InPlaceOnly.Contains(type);
                info.Contents = Writers.Contents(rules, type);
                info.Reference = true;
            }
            if (info.InPlaceOnly && !rules.Anchors.ContainsKey(o))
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

        // The number a type has in the file, given out in the order first written.
        private int TypeNumber(Type type)
        {
            TypeInfo info = InfoOf(type);
            if (info.Number < 0)
            {
                info.Number = typeList.Count;
                typeList.Add(type);
            }
            return info.Number;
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

        // ---- Values ----

        private void Null() => body.Byte((byte)Tag.Null);

        private void Text(string text)
        {
            if (text == null) { Null(); return; }
            body.Byte((byte)Tag.Text);
            body.Count(StringNumber(text));
        }

        private void Whole(long whole)
        {
            body.Byte((byte)Tag.Integer);
            body.Long(unchecked((whole << 1) ^ (whole >> 63))); // small either side of zero stays short
        }

        // Anything held as a reference: an external, a string, an object, or a value in a box.
        private void Reference(object value)
        {
            if (value == null) { Null(); return; }
            if (value is string text)
            {
                if (External(value)) return;
                Text(text);
                return;
            }
            Type type = value.GetType();
            if (type.IsValueType)
            {
                Writers.Boxed(rules, type)(this, value);
                return;
            }
            if (External(value)) return;
            if (value is Delegate) throw new SaveException($"A subscription ({type.Name}) is held in a collection, which can't be saved.");
            body.Byte((byte)Tag.Object);
            body.Count(Number(value));
        }

        private bool External(object value)
        {
            if (!rules.Externals.TryGetValue(value, out string key))
            {
                key = rules.ExternalOf?.Invoke(value);
                if (key == null) return false;
            }
            body.Byte((byte)Tag.External);
            body.Count(StringNumber(key));
            return true;
        }

        // ---- The compiled writers ----

        // Code to write a type's values and contents. It depends only on the rules' saved fields, so it is kept by the set
        // of fields left out (nearly always the same one).
        private static class Writers
        {
            private static readonly Dictionary<string, Dictionary<Type, Delegate>> values = new Dictionary<string, Dictionary<Type, Delegate>>();
            private static readonly Dictionary<(string, Type), Action<GraphWriter, object>> contents = new Dictionary<(string, Type), Action<GraphWriter, object>>();
            private static readonly Dictionary<(string, Type), Action<GraphWriter, object>> boxed = new Dictionary<(string, Type), Action<GraphWriter, object>>();
            private static readonly object gate = new object();

            private static string KeyOf(GraphRules rules) =>
                rules.ignoredKey ??= string.Join(";", rules.Ignored.Select(i => i.Item1.FullName + "." + i.Item2).OrderBy(x => x, StringComparer.Ordinal));

            private static MethodInfo Method(string name) => typeof(Writers).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic);
            private static MethodInfo Writer(string name) => typeof(GraphWriter).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic);

            public static Action<GraphWriter, object> Contents(GraphRules rules, Type type)
            {
                lock (gate)
                {
                    string key = KeyOf(rules);
                    if (!contents.TryGetValue((key, type), out var made)) contents[(key, type)] = made = MakeContents(rules, type);
                    return made;
                }
            }

            /// <summary>A struct or primitive held as object or interface.</summary>
            public static Action<GraphWriter, object> Boxed(GraphRules rules, Type type)
            {
                lock (gate)
                {
                    string key = KeyOf(rules);
                    if (!boxed.TryGetValue((key, type), out var made))
                    {
                        ParameterExpression w = Expression.Parameter(typeof(GraphWriter)), o = Expression.Parameter(typeof(object));
                        Expression write = Write(rules, type, w, Expression.Unbox(o, type));
                        if (type.IsPrimitive || type.IsEnum)
                            write = Expression.Block(Expression.Call(Method(nameof(BoxTag)), w, Expression.Constant(type)), write);
                        boxed[(key, type)] = made = Expression.Lambda<Action<GraphWriter, object>>(write, w, o).Compile();
                    }
                    return made;
                }
            }

            private static void BoxTag(GraphWriter w, Type type)
            {
                w.body.Byte((byte)Tag.Boxed);
                w.body.Count(w.TypeNumber(type));
            }

            // The expression that writes one value of a declared type.
            private static Expression Write(GraphRules rules, Type declared, ParameterExpression w, Expression value)
            {
                if (declared == typeof(string)) return Expression.Call(Method(nameof(WriteText)), w, value);
                if (!declared.IsValueType) return Expression.Call(w, Writer(nameof(Reference)), Expression.Convert(value, typeof(object)));
                if (declared == typeof(float)) return Expression.Call(Method(nameof(WriteSingle)), w, value);
                if (declared == typeof(double)) return Expression.Call(Method(nameof(WriteDouble)), w, value);
                if (declared == typeof(ulong)) return Expression.Call(w, Writer(nameof(Whole)), Expression.Convert(value, typeof(long)));
                if (declared == typeof(bool)) return Expression.Call(w, Writer(nameof(Whole)), Expression.Condition(value, Expression.Constant(1L), Expression.Constant(0L)));
                if (declared.IsPrimitive || declared.IsEnum)
                {
                    Expression number = declared.IsEnum ? Expression.Convert(value, Enum.GetUnderlyingType(declared)) : value;
                    return Expression.Call(w, Writer(nameof(Whole)), Expression.Convert(number, typeof(long)));
                }
                Type under = Nullable.GetUnderlyingType(declared);
                if (under != null)
                {
                    ParameterExpression held = Expression.Variable(declared);
                    return Expression.Block(new[] { held }, Expression.Assign(held, value),
                        Expression.IfThenElse(Expression.Property(held, "HasValue"),
                            Write(rules, under, w, Expression.Property(held, "Value")),
                            Expression.Call(w, Writer(nameof(Null)))));
                }
                // A struct: through its own delegate, as a struct may hold itself in a list and so on.
                return Expression.Call(Method(nameof(WriteStruct)).MakeGenericMethod(declared), w, value);
            }

            private static void WriteText(GraphWriter w, string text) => w.Text(text);
            private static void WriteSingle(GraphWriter w, float value) { w.body.Byte((byte)Tag.Single); w.body.Single(value); }
            private static void WriteDouble(GraphWriter w, double value) { w.body.Byte((byte)Tag.Double); w.body.Double(value); }

            private static void WriteStruct<T>(GraphWriter w, T value)
            {
                w.body.Byte((byte)Tag.Struct);
                w.body.Count(w.TypeNumber(typeof(T)));
                ((Action<GraphWriter, T>)Struct<T>(w.rules))(w, value);
            }

            private static Delegate Struct<T>(GraphRules rules)
            {
                lock (gate)
                {
                    string key = KeyOf(rules);
                    if (!values.TryGetValue(key, out var made)) values[key] = made = new Dictionary<Type, Delegate>();
                    if (!made.TryGetValue(typeof(T), out Delegate writer))
                    {
                        if (!rules.Allowed(typeof(T))) throw new SaveException($"A {typeof(T).FullName} is in the history's state, which the save can't hold.");
                        ParameterExpression w = Expression.Parameter(typeof(GraphWriter)), value = Expression.Parameter(typeof(T));
                        made[typeof(T)] = writer = Expression.Lambda<Action<GraphWriter, T>>(Fields(rules, typeof(T), w, value), w, value).Compile();
                    }
                    return writer;
                }
            }

            private static Expression Fields(GraphRules rules, Type type, ParameterExpression w, Expression target)
            {
                var writes = rules.FieldsOf(type).Select(f => Write(rules, f.FieldType, w, Expression.Field(target, f))).ToList();
                return writes.Count == 0 ? (Expression)Expression.Empty() : Expression.Block(typeof(void), writes);
            }

            private static Action<GraphWriter, object> MakeContents(GraphRules rules, Type type)
            {
                Kind kind = GraphRules.KindOf(type);
                if (kind == Kind.Class)
                {
                    if (type == typeof(object)) return (w, o) => { };
                    ParameterExpression w = Expression.Parameter(typeof(GraphWriter)), o = Expression.Parameter(typeof(object));
                    ParameterExpression it = Expression.Variable(type);
                    return Expression.Lambda<Action<GraphWriter, object>>(
                        Expression.Block(new[] { it }, Expression.Assign(it, Expression.Convert(o, type)), Fields(rules, type, w, it)), w, o).Compile();
                }
                Type[] arguments = kind == Kind.Array ? new[] { type.GetElementType() } : type.GetGenericArguments();
                string name = kind switch
                {
                    Kind.Array => nameof(ArrayContents), Kind.List => nameof(ListContents), Kind.Queue => nameof(QueueContents),
                    Kind.Stack => nameof(StackContents), Kind.Dictionary => nameof(DictionaryContents),
                    Kind.SortedDictionary => nameof(SortedContents), Kind.HashSet => nameof(SetContents),
                    _ => throw new SaveException($"A {type.FullName} can't be saved."),
                };
                return (Action<GraphWriter, object>)Method(name).MakeGenericMethod(arguments).Invoke(null, new object[] { rules });
            }

            private static Action<GraphWriter, T> Item<T>(GraphRules rules)
            {
                ParameterExpression w = Expression.Parameter(typeof(GraphWriter)), value = Expression.Parameter(typeof(T));
                return Expression.Lambda<Action<GraphWriter, T>>(Write(rules, typeof(T), w, value), w, value).Compile();
            }

            private static Action<GraphWriter, object> ArrayContents<T>(GraphRules rules)
            {
                var item = Item<T>(rules);
                return (w, o) => { foreach (T value in (T[])o) item(w, value); };
            }

            private static Action<GraphWriter, object> ListContents<T>(GraphRules rules)
            {
                var item = Item<T>(rules);
                return (w, o) =>
                {
                    var list = (List<T>)o;
                    w.body.Count(list.Count);
                    foreach (T value in list) item(w, value);
                };
            }

            private static Action<GraphWriter, object> QueueContents<T>(GraphRules rules)
            {
                var item = Item<T>(rules);
                return (w, o) =>
                {
                    var queue = (Queue<T>)o;
                    w.body.Count(queue.Count);
                    foreach (T value in queue) item(w, value);
                };
            }

            // Written top first; the reader pushes them backwards.
            private static Action<GraphWriter, object> StackContents<T>(GraphRules rules)
            {
                var item = Item<T>(rules);
                return (w, o) =>
                {
                    var stack = (Stack<T>)o;
                    w.body.Count(stack.Count);
                    foreach (T value in stack) item(w, value);
                };
            }

            private static Action<GraphWriter, object> DictionaryContents<K, V>(GraphRules rules)
            {
                var key = Item<K>(rules);
                var item = Item<V>(rules);
                var slots = Slots.Reader(typeof(Dictionary<K, V>));
                return (w, o) =>
                {
                    var map = (Dictionary<K, V>)o;
                    // A reader makes every dictionary and set with the ordinary comparer, so a special one would be lost.
                    if (!ReferenceEquals(map.Comparer, EqualityComparer<K>.Default) && !map.Comparer.Equals(EqualityComparer<K>.Default))
                        throw new SaveException("A dictionary with its own comparer is in the history's state.");
                    w.Slotted(slots(o));
                    foreach (var pair in map) { key(w, pair.Key); item(w, pair.Value); }
                };
            }

            private static Action<GraphWriter, object> SetContents<T>(GraphRules rules)
            {
                var item = Item<T>(rules);
                var slots = Slots.Reader(typeof(HashSet<T>));
                return (w, o) =>
                {
                    var set = (HashSet<T>)o;
                    if (!ReferenceEquals(set.Comparer, EqualityComparer<T>.Default) && !set.Comparer.Equals(EqualityComparer<T>.Default))
                        throw new SaveException("A set with its own comparer is in the history's state.");
                    w.Slotted(slots(o));
                    foreach (T value in set) item(w, value);
                };
            }

            private static Action<GraphWriter, object> SortedContents<K, V>(GraphRules rules)
            {
                var key = Item<K>(rules);
                var item = Item<V>(rules);
                return (w, o) =>
                {
                    var map = (SortedDictionary<K, V>)o;
                    w.body.Count(map.Count);
                    foreach (var pair in map) { key(w, pair.Key); item(w, pair.Value); }
                };
            }
        }

        private void Slotted((int used, List<int> free) slots)
        {
            body.Count(slots.used);
            body.Count(slots.free?.Count ?? 0);
            if (slots.free != null) foreach (int slot in slots.free) body.Count(slot);
        }

        /// <summary>A growing array of bytes with the forms BinaryReader reads.</summary>
        private sealed class ByteSink
        {
            private byte[] bytes;
            public int Length { get; private set; }

            public ByteSink(int capacity) => bytes = new byte[capacity];

            public ReadOnlySpan<byte> Written => new ReadOnlySpan<byte>(bytes, 0, Length);

            private void Room(int more)
            {
                if (Length + more > bytes.Length) Array.Resize(ref bytes, checked(Math.Max(bytes.Length * 2, Length + more)));
            }

            public void Byte(byte b)
            {
                Room(1);
                bytes[Length++] = b;
            }

            public void Count(int value) // as BinaryWriter.Write7BitEncodedInt
            {
                Room(5);
                uint v = unchecked((uint)value);
                while (v > 0x7F) { bytes[Length++] = (byte)(v | 0x80); v >>= 7; }
                bytes[Length++] = (byte)v;
            }

            public void Long(long value) // as BinaryWriter.Write7BitEncodedInt64
            {
                Room(10);
                ulong v = unchecked((ulong)value);
                while (v > 0x7F) { bytes[Length++] = (byte)((uint)v | 0x80); v >>= 7; }
                bytes[Length++] = (byte)v;
            }

            public void Single(float value)
            {
                Room(4);
                System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(Length), value);
                Length += 4;
            }

            public void Double(double value)
            {
                Room(8);
                System.Buffers.Binary.BinaryPrimitives.WriteDoubleLittleEndian(bytes.AsSpan(Length), value);
                Length += 8;
            }
        }
    }
}
