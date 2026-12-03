// WeatherField.cs — where weather is, as a pure function of seed, time and position.
//
// The world is covered by weather cells: an irregular (Voronoi) tiling, one
// cell per grid square with its centre jittered so cells look organic rather
// than square. The whole tiling drifts across the world at a steady speed
// in a prevailing direction taken from the world seed, so storms travel.
//
// Each cell rolls a fresh weather value u in [0, 1) every Lifetime seconds.
// Cells are out of phase with each other (each has its own offset), so the
// world never changes weather all at once. EnvSelector turns u into one of
// the biome's own weathers with vanilla odds (pillar 1, RULES R4.2).
//
// Reads: nothing but its arguments. Writes: nothing. Deterministic (R2.1):
// every client given the same seed, time and position gets the same sample.
// Uses doubles throughout: drift over a long-lived world reaches millions of
// metres, beyond what a float can place to the metre.

using System;

namespace DynamicWeather.Core
{
    /// <summary>Tuning for the field. All distances in metres, times in seconds.</summary>
    public readonly struct FieldSettings
    {
        /// <summary>Average spacing between cell centres. Bigger = larger storms.</summary>
        public readonly double CellSize;
        /// <summary>How fast the tiling drifts, metres per second.</summary>
        public readonly double DriftSpeed;
        /// <summary>How long one roll of a cell's weather lasts, seconds.</summary>
        public readonly double Lifetime;

        public FieldSettings(double cellSize, double driftSpeed, double lifetime)
        {
            if (!(cellSize > 0)) throw new ArgumentOutOfRangeException(nameof(cellSize), "must be > 0");
            if (driftSpeed < 0 || double.IsNaN(driftSpeed)) throw new ArgumentOutOfRangeException(nameof(driftSpeed), "must be >= 0");
            if (!(lifetime > 0)) throw new ArgumentOutOfRangeException(nameof(lifetime), "must be > 0");
            CellSize = cellSize;
            DriftSpeed = driftSpeed;
            Lifetime = lifetime;
        }
    }

    /// <summary>The weather field at one place and moment.</summary>
    public readonly struct WeatherSample
    {
        /// <summary>Which cell the place is in. Stable while the cell exists.</summary>
        public readonly ulong CellId;
        /// <summary>Which roll of that cell's weather is current.</summary>
        public readonly long Epoch;
        /// <summary>The roll, in [0, 1). Low = calm end of the biome's list, high = stormy end.</summary>
        public readonly double U;
        /// <summary>Seconds until this cell rolls again.</summary>
        public readonly double SecondsToNextRoll;
        /// <summary>Where the cell's centre is in the world right now (it drifts), metres.</summary>
        public readonly double CenterX, CenterZ;
        /// <summary>
        /// Where the centre was when this roll began, metres. The biome there sets the
        /// storm's strength for the whole roll (Jonathan, 2026-12-03: storms keep their
        /// strength across borders), so drifting over a coast doesn't change it mid-roll.
        /// </summary>
        public readonly double OriginX, OriginZ;

        public WeatherSample(ulong cellId, long epoch, double u, double secondsToNextRoll, double centerX, double centerZ,
                             double originX, double originZ)
        {
            OriginX = originX;
            OriginZ = originZ;
            CellId = cellId;
            Epoch = epoch;
            U = u;
            SecondsToNextRoll = secondsToNextRoll;
            CenterX = centerX;
            CenterZ = centerZ;
        }
    }

    public static class WeatherField
    {
        // Salts keep each use of the hash independent of the others.
        private const ulong SaltDirection = 0xD1F7_0001UL;
        private const ulong SaltJitterX = 0xD1F7_0002UL;
        private const ulong SaltJitterZ = 0xD1F7_0003UL;
        private const ulong SaltPhase = 0xD1F7_0004UL;
        private const ulong SaltRoll = 0xD1F7_0005UL;

        /// <summary>Jitter keeps cell centres inside the middle of their square, so no cell vanishes.</summary>
        private const double JitterMin = 0.15, JitterSpan = 0.70;

        /// <summary>The prevailing drift direction for a world, radians (0 = +x). Fixed per seed.</summary>
        public static double DriftAngle(int worldSeed) =>
            WeatherHash.To01(WeatherHash.Hash((ulong)(uint)worldSeed, SaltDirection)) * 2.0 * Math.PI;

        /// <summary>How far the tiling has drifted at time t: (dx, dz) in metres.</summary>
        public static void Drift(int worldSeed, double t, in FieldSettings s, out double dx, out double dz)
        {
            double a = DriftAngle(worldSeed);
            dx = Math.Cos(a) * s.DriftSpeed * t;
            dz = Math.Sin(a) * s.DriftSpeed * t;
        }

        /// <summary>Samples the field at world position (x, z) and world time t (ZNet seconds).</summary>
        public static WeatherSample Sample(int worldSeed, double x, double z, double t, in FieldSettings s)
        {
            ulong seed = (ulong)(uint)worldSeed;

            // Move into the drifting frame: a fixed point there is a moving storm in the world.
            Drift(worldSeed, t, s, out double dx, out double dz);
            double qx = (x - dx) / s.CellSize;
            double qz = (z - dz) / s.CellSize;

            long gx = (long)Math.Floor(qx);
            long gz = (long)Math.Floor(qz);

            // Nearest jittered centre among the 3x3 neighbouring squares (Voronoi).
            long bestI = gx, bestJ = gz;
            double bestD = double.MaxValue, bestCx = 0, bestCz = 0;
            for (long j = gz - 1; j <= gz + 1; j++)
            {
                for (long i = gx - 1; i <= gx + 1; i++)
                {
                    ulong cell = WeatherHash.Hash(seed, (ulong)i, (ulong)j);
                    double cx = i + JitterMin + JitterSpan * WeatherHash.To01(WeatherHash.Hash(cell, SaltJitterX));
                    double cz = j + JitterMin + JitterSpan * WeatherHash.To01(WeatherHash.Hash(cell, SaltJitterZ));
                    double d = (cx - qx) * (cx - qx) + (cz - qz) * (cz - qz);
                    if (d < bestD)
                    {
                        bestD = d;
                        bestI = i;
                        bestJ = j;
                        bestCx = cx;
                        bestCz = cz;
                    }
                }
            }

            ulong cellId = WeatherHash.Hash(seed, (ulong)bestI, (ulong)bestJ);

            // Each cell rolls on its own clock, offset so neighbours don't change together.
            double phase = WeatherHash.To01(WeatherHash.Hash(cellId, SaltPhase)) * s.Lifetime;
            double local = t + phase;
            long epoch = (long)Math.Floor(local / s.Lifetime);
            double u = WeatherHash.To01(WeatherHash.Hash(cellId, (ulong)epoch, SaltRoll));
            double next = (epoch + 1) * s.Lifetime - local;

            // The centre's position when this roll began (t0), for the storm's strength.
            double t0 = epoch * s.Lifetime - phase;
            Drift(worldSeed, t0, s, out double ox, out double oz);

            return new WeatherSample(cellId, epoch, u, next,
                bestCx * s.CellSize + dx, bestCz * s.CellSize + dz,
                bestCx * s.CellSize + ox, bestCz * s.CellSize + oz);
        }
    }
}
