using System;
using System.Collections;
using System.Linq.Expressions;
using System.Reflection;
using static MapData;

namespace SimPlanet.Saving
{
    // A number for what each tile's block held when the history began, so a save need only keep the tiles that changed.
    // Every field but the coordinate goes in, whatever fields there are. Compiled, as every save looks at every tile while the
    // simulation waits.
    internal static class TileMarks
    {
        private const ulong Start = 14695981039346656037UL;

        private static readonly Func<Block, ulong> Mark = Make();

        public static ulong[] Of(TileLayer<Block> blocks)
        {
            var marks = new ulong[blocks.Count];
            for (int n = 0; n < marks.Length; n++) marks[n] = Mark(blocks[n]);
            return marks;
        }

        private static ulong Mix(ulong mark, ulong value) => (mark ^ value) * 1099511628211UL;

        private static FieldInfo[] FieldsOf(Type type)
        {
            var rules = new GraphRules();
            rules.Ignored.Add((typeof(Block), "Coordinate"));
            return rules.FieldsOf(type);
        }

        private static Func<Block, ulong> Make()
        {
            ParameterExpression block = Expression.Parameter(typeof(Block)), mark = Expression.Variable(typeof(ulong));
            var steps = new System.Collections.Generic.List<Expression> { Expression.Assign(mark, Expression.Constant(Start)) };
            foreach (FieldInfo f in FieldsOf(typeof(Block))) steps.Add(Add(mark, Expression.Field(block, f), f.FieldType));
            steps.Add(mark);
            return Expression.Lambda<Func<Block, ulong>>(Expression.Block(new[] { mark }, steps), block).Compile();
        }

        // Code that mixes one value into the mark.
        private static Expression Add(ParameterExpression mark, Expression value, Type type)
        {
            Expression Mixed(Expression number) => Expression.Assign(mark, Expression.Call(Method(nameof(Mix)), mark, number));
            Expression Whole(Expression number) => Mixed(Expression.Convert(Expression.Convert(number, typeof(long)), typeof(ulong)));

            if (type == typeof(bool)) return Mixed(Expression.Condition(value, Expression.Constant(2UL), Expression.Constant(1UL)));
            if (type.IsEnum) return Whole(Expression.Convert(value, Enum.GetUnderlyingType(type)));
            if (type == typeof(float)) return Whole(Expression.Call(typeof(BitConverter).GetMethod(nameof(BitConverter.SingleToInt32Bits)), value));
            if (type.IsPrimitive) return Whole(value);
            if (type == typeof(int[])) return Expression.Assign(mark, Expression.Call(Method(nameof(Numbers)), mark, value));
            if (type.IsValueType)
            {
                var steps = new System.Collections.Generic.List<Expression>();
                foreach (FieldInfo f in FieldsOf(type)) steps.Add(Add(mark, Expression.Field(value, f), f.FieldType));
                steps.Add(Expression.Empty());
                return Expression.Block(typeof(void), steps);
            }
            return Expression.Assign(mark, Expression.Call(Method(nameof(Anything)), mark, Expression.Convert(value, typeof(object))));
        }

        private static MethodInfo Method(string name) => typeof(TileMarks).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic);

        private static ulong Numbers(ulong mark, int[] list)
        {
            if (list == null) return Mix(mark, 0x9E37);
            foreach (int i in list) mark = Mix(mark, unchecked((ulong)i));
            return Mix(mark, (ulong)list.Length);
        }

        // What a block rarely has (names, lists of features): read the slow way.
        private static ulong Anything(ulong mark, object value)
        {
            switch (value)
            {
                case null: return Mix(mark, 0x9E37);
                case bool b: return Mix(mark, b ? 2UL : 1UL);
                case float s: return Mix(mark, unchecked((ulong)BitConverter.SingleToInt32Bits(s)));
                case string text:
                    foreach (char c in text) mark = Mix(mark, c);
                    return Mix(mark, (ulong)text.Length);
                case IEnumerable list:
                    int count = 0;
                    foreach (object item in list) { mark = Anything(mark, item); count++; }
                    return Mix(mark, (ulong)count);
                default:
                    Type type = value.GetType();
                    if (type.IsPrimitive || type.IsEnum) return Mix(mark, unchecked((ulong)Convert.ToInt64(value)));
                    foreach (FieldInfo f in FieldsOf(type)) mark = Anything(mark, f.GetValue(value));
                    return mark;
            }
        }
    }
}
