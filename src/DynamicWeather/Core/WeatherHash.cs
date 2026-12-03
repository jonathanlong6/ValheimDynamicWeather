// WeatherHash.cs — the one source of randomness for weather (RULES R2.2).
//
// SplitMix64 mixing: a fixed, well-tested integer hash that gives the same
// bits on every machine, runtime and platform. UnityEngine.Random,
// System.Random and string.GetHashCode() are all banned in weather logic
// because their output can differ between clients or game versions, and
// pillar 3 needs every client to compute the identical sky on its own.
//
// Pure C#: no Unity or game types, so it is unit tested outside the game.

namespace DynamicWeather.Core
{
    public static class WeatherHash
    {
        /// <summary>SplitMix64 finaliser: scrambles one 64-bit value into another.</summary>
        public static ulong Mix(ulong z)
        {
            z += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        /// <summary>Hash of two values. Order matters: (a, b) != (b, a).</summary>
        public static ulong Hash(ulong a, ulong b) => Mix(Mix(a) ^ (b * 0xD6E8FEB86659FD93UL));

        /// <summary>Hash of three values.</summary>
        public static ulong Hash(ulong a, ulong b, ulong c) => Hash(Hash(a, b), c);

        /// <summary>Maps a hash to a double in [0, 1), using its top 53 bits.</summary>
        public static double To01(ulong h) => (h >> 11) * (1.0 / (1UL << 53));
    }
}
