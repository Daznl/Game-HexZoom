using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using static MapData;

namespace SimPlanet.Saving
{
    // A Dictionary or HashSet keeps its entries in numbered slots and enumerates them by slot. Removing leaves a free slot, and
    // the next entry added takes the slot freed last. The simulation's dice follow that order, so a save keeps which slots are
    // free and in what order; adding the entries back without them would drift later.
    internal static class Slots
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

        private static object Field(object collection, string name)
        {
            FieldInfo f = collection.GetType().GetField(name, Hidden)
                ?? throw new SaveException($"This .NET keeps {collection.GetType().Name} differently (no {name}): saving needs changing for it.");
            return f.GetValue(collection);
        }

        /// <summary>Of, with the count fields read by compiled code: most collections have no free slot, and that is all they need.</summary>
        public static Func<object, (int used, List<int> free)> Reader(Type type)
        {
            FieldInfo used = type.GetField("_count", Hidden), freed = type.GetField("_freeCount", Hidden);
            if (used == null || freed == null) throw new SaveException($"This .NET keeps {type.Name} differently: saving needs changing for it.");
            ParameterExpression o = Expression.Parameter(typeof(object));
            var it = Expression.Convert(o, type);
            var count = Expression.Lambda<Func<object, int>>(Expression.Field(it, used), o).Compile();
            var freeCount = Expression.Lambda<Func<object, int>>(Expression.Field(it, freed), o).Compile();
            return collection => freeCount(collection) == 0 ? (count(collection), null) : Of(collection);
        }

        /// <summary>The number of slots in use (entries and free ones), and the free slots in the order they will be filled.</summary>
        public static (int used, List<int> free) Of(object collection)
        {
            int used = (int)Field(collection, "_count");
            int freeCount = (int)Field(collection, "_freeCount");
            var free = new List<int>(freeCount);
            if (freeCount > 0)
            {
                var entries = (Array)Field(collection, "_entries");
                FieldInfo next = entries.GetType().GetElementType().GetField("Next") ?? entries.GetType().GetElementType().GetField("next");
                if (next == null) throw new SaveException("This .NET keeps free slots differently: saving needs changing for it.");
                int slot = (int)Field(collection, "_freeList");
                for (int i = 0; i < freeCount; i++)
                {
                    free.Add(slot);
                    slot = -3 - (int)next.GetValue(entries.GetValue(slot)); // a free entry's next is -3 - the following free slot
                }
            }
            return (used, free);
        }

        /// <summary>
        /// Fills an empty collection so that its slots are as they were: the entries in slot order with a stand-in in each free
        /// slot, then the stand-ins removed, the last of the free list first.
        /// </summary>
        public static void Fill<T>(int used, List<int> free, IReadOnlyList<T> entries, Type keyType, Action<T> add, Action<object> addStandIn, Action<object> remove)
        {
            var isFree = new Dictionary<int, object>();
            foreach (int slot in free) isFree.Add(slot, null);
            int real = 0;
            for (int slot = 0; slot < used; slot++)
            {
                if (isFree.ContainsKey(slot))
                {
                    object standIn = StandIn(keyType, slot);
                    isFree[slot] = standIn;
                    addStandIn(standIn);
                }
                else add(entries[real++]);
            }
            for (int i = free.Count - 1; i >= 0; i--) remove(isFree[free[i]]);
        }

        // A key that no entry can be equal to.
        private static object StandIn(Type type, int slot)
        {
            int number = int.MinValue + slot;
            if (type == typeof(int)) return number;
            if (type == typeof(long)) return (long)number;
            if (type == typeof(string)) return "\0free " + slot;
            if (type.IsEnum) return Enum.ToObject(type, number);
            if (type == typeof(GenericCoordinate)) return new GenericCoordinate(number, number);
            if (type.IsValueType)
            {
                object box = RuntimeHelpers.GetUninitializedObject(type);
                foreach (FieldInfo f in type.GetFields(Hidden | BindingFlags.Public))
                {
                    if (f.FieldType == typeof(float) || f.FieldType == typeof(double)) f.SetValue(box, Convert.ChangeType(number, f.FieldType));
                    else if (f.FieldType == typeof(bool)) continue;
                    else f.SetValue(box, StandIn(f.FieldType, slot));
                }
                return box;
            }
            // Everything else in the sim is equal only to itself.
            return RuntimeHelpers.GetUninitializedObject(type);
        }
    }
}
