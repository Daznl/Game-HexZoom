using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using static MapData;

namespace SimPlanet.Saving
{
    // A number for what each tile's block held when the history began, so a save need only keep the tiles that changed.
    // Every field but the coordinate goes in, whatever fields there are.
    internal static class TileMarks
    {
        private const ulong Start = 14695981039346656037UL;

        public static ulong[] Of(TileLayer<Block> blocks)
        {
            var rules = new GraphRules();
            rules.Ignored.Add((typeof(Block), "Coordinate"));
            var marks = new ulong[blocks.Count];
            for (int n = 0; n < marks.Length; n++)
            {
                ulong mark = Start;
                Block block = blocks[n];
                foreach (FieldInfo f in rules.FieldsOf(typeof(Block))) mark = Add(mark, f.GetValue(block), rules);
                marks[n] = mark;
            }
            return marks;
        }

        private static ulong Mix(ulong mark, ulong value) => (mark ^ value) * 1099511628211UL;

        private static ulong Add(ulong mark, object value, GraphRules rules)
        {
            switch (value)
            {
                case null: return Mix(mark, 0x9E37);
                case bool b: return Mix(mark, b ? 2UL : 1UL);
                case int i: return Mix(mark, unchecked((ulong)i));
                case float s: return Mix(mark, unchecked((ulong)BitConverter.SingleToInt32Bits(s)));
                case string text:
                    foreach (char c in text) mark = Mix(mark, c);
                    return Mix(mark, (ulong)text.Length);
                case Enum e: return Mix(mark, unchecked((ulong)Convert.ToInt64(e)));
                case IEnumerable list:
                    int count = 0;
                    foreach (object item in list) { mark = Add(mark, item, rules); count++; }
                    return Mix(mark, (ulong)count);
                default:
                    Type type = value.GetType();
                    if (type.IsPrimitive) return Mix(mark, unchecked((ulong)Convert.ToInt64(value)));
                    foreach (FieldInfo f in rules.FieldsOf(type)) mark = Add(mark, f.GetValue(value), rules);
                    return mark;
            }
        }
    }
}
