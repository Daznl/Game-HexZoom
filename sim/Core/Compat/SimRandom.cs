using System;

namespace RaceProgression.Compat
{
    // .NET's seeded System.Random (the Knuth subtractive generator it keeps for seeds, unchanged since .NET Framework),
    // written out so that its state can be read and saved. Draw for draw the same: SimRandomTests checks it.
    public sealed class SimRandom
    {
        private readonly int[] state = new int[56];
        private int next, nextPartner;

        public SimRandom(int seed)
        {
            int subtraction = seed == int.MinValue ? int.MaxValue : Math.Abs(seed);
            int mj = 161803398 - subtraction;
            state[55] = mj;
            int mk = 1;
            int ii = 0;
            for (int i = 1; i < 55; i++)
            {
                if ((ii += 21) >= 55) ii -= 55;
                state[ii] = mk;
                mk = mj - mk;
                if (mk < 0) mk += int.MaxValue;
                mj = state[ii];
            }
            for (int k = 1; k < 5; k++)
            {
                for (int i = 1; i < 56; i++)
                {
                    int n = i + 30;
                    if (n >= 55) n -= 55;
                    state[i] -= state[1 + n];
                    if (state[i] < 0) state[i] += int.MaxValue;
                }
            }
            next = 0;
            nextPartner = 21;
        }

        // Everything needed to carry on: the two positions, then the 56 numbers.
        public int[] Save()
        {
            var saved = new int[58];
            saved[0] = next;
            saved[1] = nextPartner;
            Array.Copy(state, 0, saved, 2, 56);
            return saved;
        }

        public void Restore(int[] saved)
        {
            if (saved == null || saved.Length != 58) throw new ArgumentException("Not the state of the dice.");
            next = saved[0];
            nextPartner = saved[1];
            Array.Copy(saved, 2, state, 0, 56);
        }

        private int Sample31()
        {
            int a = next + 1;
            if (a >= 56) a = 1;
            int b = nextPartner + 1;
            if (b >= 56) b = 1;
            int value = state[a] - state[b];
            if (value == int.MaxValue) value--;
            if (value < 0) value += int.MaxValue;
            state[a] = value;
            next = a;
            nextPartner = b;
            return value;
        }

        public double NextDouble() => Sample31() * (1.0 / int.MaxValue);

        public int Next(int minValue, int maxValue)
        {
            if (minValue > maxValue) throw new ArgumentOutOfRangeException(nameof(minValue));
            long range = (long)maxValue - minValue;
            if (range <= int.MaxValue) return (int)(NextDouble() * range) + minValue;
            int large = Sample31();
            if (Sample31() % 2 == 0) large = -large;
            double sample = large;
            sample += int.MaxValue - 1;
            sample /= 2u * int.MaxValue - 1;
            return (int)((long)(sample * range) + minValue);
        }
    }
}
