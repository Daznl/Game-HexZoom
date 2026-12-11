using System.Collections.Generic;

namespace SimPlanet
{
    // Names for seas, lakes and landmasses: whole-number dice from the planet's seed and the body's first tile, so a planet always
    // gives the same names. Syllables only; the owner's own names (edits) are carried over untouched.
    public static class Names
    {
        private static readonly string[] Onset = { "b", "br", "c", "d", "dr", "f", "g", "gr", "h", "k", "kr", "l", "m", "n", "p", "r", "s", "sh", "t", "th", "v", "w", "z" };
        private static readonly string[] Vowel = { "a", "e", "i", "o", "u", "ae", "ia", "ou" };
        private static readonly string[] Coda = { "", "", "n", "r", "l", "s", "th", "nd", "rk", "m" };

        public static ulong Mix(ulong x)
        {
            unchecked
            {
                x += 0x9E3779B97F4A7C15;
                x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9;
                x = (x ^ (x >> 27)) * 0x94D049BB133111EB;
                return x ^ (x >> 31);
            }
        }

        public static string Word(ulong hash)
        {
            int syllables = 2 + (int)(hash % 2);
            hash = Mix(hash);
            string word = "";
            for (int i = 0; i < syllables; i++)
            {
                word += Onset[(int)(hash % (ulong)Onset.Length)];
                hash = Mix(hash);
                word += Vowel[(int)(hash % (ulong)Vowel.Length)];
                hash = Mix(hash);
                if (i == syllables - 1) word += Coda[(int)(hash % (ulong)Coda.Length)];
                hash = Mix(hash);
            }
            return char.ToUpperInvariant(word[0]) + word.Substring(1);
        }

        // A name nobody has yet: the word for this body, or the next one by dice if it is taken.
        public static string Unused(ulong hash, HashSet<string> taken, string pattern)
        {
            for (int tries = 0; ; tries++)
            {
                string name = string.Format(pattern, Word(Mix(hash + (ulong)tries * 7919UL)));
                if (taken.Add(name)) return name;
            }
        }
    }
}
