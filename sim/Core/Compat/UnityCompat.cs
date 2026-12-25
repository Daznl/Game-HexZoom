using System;

// Minimal stand-ins for the handful of UnityEngine types the ported logic used.
// They keep the Unity semantics the simulation relies on (e.g. Random.Range's
// exclusive int max / inclusive float max) so behaviour matches the Unity build.
namespace RaceProgression.Compat
{
    public struct Vector2Int : IEquatable<Vector2Int>
    {
        public int x;
        public int y;

        public Vector2Int(int x, int y)
        {
            this.x = x;
            this.y = y;
        }

        public static Vector2Int zero => new Vector2Int(0, 0);

        public static Vector2Int operator +(Vector2Int a, Vector2Int b) => new Vector2Int(a.x + b.x, a.y + b.y);
        public static Vector2Int operator -(Vector2Int a, Vector2Int b) => new Vector2Int(a.x - b.x, a.y - b.y);
        public static bool operator ==(Vector2Int a, Vector2Int b) => a.x == b.x && a.y == b.y;
        public static bool operator !=(Vector2Int a, Vector2Int b) => !(a == b);

        public static Vector2Int Max(Vector2Int a, Vector2Int b) => new Vector2Int(Math.Max(a.x, b.x), Math.Max(a.y, b.y));
        public static Vector2Int Min(Vector2Int a, Vector2Int b) => new Vector2Int(Math.Min(a.x, b.x), Math.Min(a.y, b.y));

        public bool Equals(Vector2Int other) => this == other;
        public override bool Equals(object obj) => obj is Vector2Int other && this == other;
        public override int GetHashCode() => x ^ (y << 2);
        public override string ToString() => $"({x}, {y})";
    }

    // Replacement for UnityEngine.Random. One shared generator; call InitState to make runs reproducible.
    public static class Rng
    {
        private static SimRandom random = new SimRandom(Environment.TickCount);

        public static void InitState(int seed)
        {
            random = new SimRandom(seed);
        }

        // The state of the dice, for a saved history.
        public static int[] SaveState() => random.Save();
        public static void RestoreState(int[] state) => random.Restore(state);

        // Unity: int overload, max is exclusive. Returns min when max <= min.
        public static int Range(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) return minInclusive;
            return random.Next(minInclusive, maxExclusive);
        }

        // Unity: float overload, both ends inclusive.
        public static float Range(float minInclusive, float maxInclusive)
        {
            return minInclusive + (float)random.NextDouble() * (maxInclusive - minInclusive);
        }

        // Unity: Random.value, in [0, 1].
        public static float value => (float)random.NextDouble();
    }

    public enum LogLevel { Info, Warning, Error }

    // Replacement for UnityEngine.Debug. The host (Godot or tests) sets Sink to route messages.
    public static class Debug
    {
        public static Action<LogLevel, string> Sink = (level, message) => Console.WriteLine($"[{level}] {message}");

        // Set to false to silence Info messages (the simulation logs a lot).
        public static bool InfoEnabled = true;

        public static void Log(object message)
        {
            if (InfoEnabled) Sink(LogLevel.Info, message?.ToString());
        }

        public static void LogWarning(object message) => Sink(LogLevel.Warning, message?.ToString());
        public static void LogError(object message) => Sink(LogLevel.Error, message?.ToString());
    }

    public static class Mathf
    {
        public const float Infinity = float.PositiveInfinity;
        public static float Abs(float f) => Math.Abs(f);
        public static int FloorToInt(float f) => (int)Math.Floor(f);
        public static int Min(int a, int b) => Math.Min(a, b);
        public static int Max(int a, int b) => Math.Max(a, b);
    }
}
