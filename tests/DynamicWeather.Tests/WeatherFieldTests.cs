// WeatherFieldTests.cs — checks the field's promises: deterministic (R2.1),
// spatially varied, drifting, rolling on schedule, and evenly distributed
// rolls (so EnvSelector keeps vanilla odds, R4.2).

using System;
using System.Collections.Generic;
using DynamicWeather.Core;
using Xunit;

namespace DynamicWeather.Tests
{
    public class WeatherFieldTests
    {
        private static readonly FieldSettings Settings = new FieldSettings(1200, 3, 600);
        private const int Seed = 123456789;
        private const ulong PinnedCell = 14220972452702563582UL; // pinned 2026-12-03
        private const long PinnedEpoch = 16;

        [Fact]
        public void SameInputsGiveSameSample()
        {
            for (int k = 0; k < 1000; k++)
            {
                double x = (k * 7919 % 20000) - 10000, z = (k * 104729 % 20000) - 10000, t = k * 37.5;
                WeatherSample a = WeatherField.Sample(Seed, x, z, t, Settings);
                WeatherSample b = WeatherField.Sample(Seed, x, z, t, Settings);
                Assert.Equal(a.CellId, b.CellId);
                Assert.Equal(a.Epoch, b.Epoch);
                Assert.Equal(a.U, b.U);
            }
        }

        [Fact]
        public void KnownValuesNeverChange()
        {
            // Pins the hash: if this fails, a change broke compatibility between
            // mod versions (players on different versions would see different skies).
            Assert.Equal(13679457532755275413UL, WeatherHash.Mix(42));
            WeatherSample s = WeatherField.Sample(Seed, 500, -250, 10_000, Settings);
            Assert.Equal(PinnedCell, s.CellId);
            Assert.Equal(PinnedEpoch, s.Epoch);
        }

        [Fact]
        public void DifferentSeedsGiveDifferentWeather()
        {
            int same = 0;
            for (int k = 0; k < 500; k++)
            {
                double x = k * 211.0, z = k * -97.0, t = k * 13.0;
                if (WeatherField.Sample(1, x, z, t, Settings).U == WeatherField.Sample(2, x, z, t, Settings).U) same++;
            }
            Assert.True(same < 5, $"{same} of 500 rolls matched across seeds");
        }

        [Fact]
        public void FarApartPlacesUsuallyDiffer()
        {
            // Places 5 km apart are in different cells almost always.
            int sameCell = 0;
            for (int k = 0; k < 1000; k++)
            {
                double x = k * 9.7 - 5000, z = k * -3.1;
                if (WeatherField.Sample(Seed, x, z, 0, Settings).CellId == WeatherField.Sample(Seed, x + 5000, z, 0, Settings).CellId)
                    sameCell++;
            }
            Assert.Equal(0, sameCell);
        }

        [Fact]
        public void NearbyPlacesUsuallyShareACell()
        {
            // Places 20 m apart are in the same cell most of the time: weather comes in patches, not noise.
            int sameCell = 0, n = 2000;
            for (int k = 0; k < n; k++)
            {
                double x = k * 13.3 - 9000, z = k * 7.1 - 4000;
                if (WeatherField.Sample(Seed, x, z, 0, Settings).CellId == WeatherField.Sample(Seed, x + 20, z, 0, Settings).CellId)
                    sameCell++;
            }
            Assert.True(sameCell > n * 0.95, $"only {sameCell} of {n} pairs shared a cell");
        }

        [Fact]
        public void TheFieldDriftsWithTime()
        {
            // A point that moves with the drift stays in the same cell (within one roll);
            // a point that stays still sees cells pass over it.
            FieldSettings s = new FieldSettings(1200, 3, 1e9); // one long roll, so only drift matters
            WeatherField.Drift(Seed, 1000, s, out double dx, out double dz);
            Assert.Equal(3000, Math.Sqrt(dx * dx + dz * dz), 6);

            int follows = 0, still = 0, n = 500;
            for (int k = 0; k < n; k++)
            {
                double x = k * 37.0 - 9000, z = k * -11.0 + 3000;
                ulong start = WeatherField.Sample(Seed, x, z, 0, s).CellId;
                if (WeatherField.Sample(Seed, x + dx, z + dz, 1000, s).CellId == start) follows++;
                if (WeatherField.Sample(Seed, x, z, 1000, s).CellId == start) still++;
            }
            Assert.Equal(n, follows);
            Assert.True(still < n / 2, $"{still} of {n} still points kept their cell after 3 km of drift");
        }

        [Fact]
        public void TheCentreIsInsideItsOwnCellAndDrifts()
        {
            for (int k = 0; k < 500; k++)
            {
                double x = k * 47.0 - 9000, z = k * -29.0 + 4000, t = k * 11.0;
                WeatherSample s = WeatherField.Sample(Seed, x, z, t, Settings);
                Assert.Equal(s.CellId, WeatherField.Sample(Seed, s.CenterX, s.CenterZ, t, Settings).CellId);
            }
            WeatherSample a = WeatherField.Sample(Seed, 0, 0, 0, Settings);
            WeatherField.Drift(Seed, 100, Settings, out double dx, out double dz);
            WeatherSample b = WeatherField.Sample(Seed, a.CenterX + dx, a.CenterZ + dz, 100, Settings);
            Assert.Equal(a.CellId, b.CellId);
            Assert.Equal(a.CenterX + dx, b.CenterX, 6);
            Assert.Equal(a.CenterZ + dz, b.CenterZ, 6);
        }

        [Fact]
        public void TheOriginIsFixedForTheWholeRoll()
        {
            // Where the storm formed doesn't move while the roll lasts, and it is where
            // the centre was at the roll's first moment.
            FieldSettings s = new FieldSettings(1200, 3, 600);
            for (int k = 0; k < 200; k++)
            {
                double x = k * 61.0 - 6000, z = k * -17.0 + 2000, t = 5000 + k * 3.0;
                WeatherSample a = WeatherField.Sample(Seed, x, z, t, s);
                double elapsed = s.Lifetime - a.SecondsToNextRoll;   // seconds into this roll
                WeatherField.Drift(Seed, t, s, out double dx, out double dz);
                WeatherField.Drift(Seed, t - elapsed, s, out double dx0, out double dz0);
                Assert.Equal(a.CenterX - dx + dx0, a.OriginX, 6);
                Assert.Equal(a.CenterZ - dz + dz0, a.OriginZ, 6);

                // Follow the cell 100 s later (still the same roll if there's time left).
                if (a.SecondsToNextRoll > 101)
                {
                    WeatherField.Drift(Seed, t + 100, s, out double dx1, out double dz1);
                    WeatherSample b = WeatherField.Sample(Seed, x + dx1 - dx, z + dz1 - dz, t + 100, s);
                    Assert.Equal(a.CellId, b.CellId);
                    Assert.Equal(a.OriginX, b.OriginX, 6);
                    Assert.Equal(a.OriginZ, b.OriginZ, 6);
                }
            }
        }

        [Fact]
        public void NoDriftMeansNoMovement()
        {
            FieldSettings s = new FieldSettings(1200, 0, 1e9);
            for (int k = 0; k < 200; k++)
            {
                double x = k * 51.0, z = k * -23.0;
                Assert.Equal(WeatherField.Sample(Seed, x, z, 0, s).CellId, WeatherField.Sample(Seed, x, z, 50_000, s).CellId);
            }
        }

        [Fact]
        public void EachCellRollsOncePerLifetime()
        {
            FieldSettings s = new FieldSettings(1200, 0, 600);
            WeatherSample a = WeatherField.Sample(Seed, 100, 100, 1000, s);
            Assert.InRange(a.SecondsToNextRoll, 0, 600);
            WeatherSample justBefore = WeatherField.Sample(Seed, 100, 100, 1000 + a.SecondsToNextRoll - 0.01, s);
            WeatherSample justAfter = WeatherField.Sample(Seed, 100, 100, 1000 + a.SecondsToNextRoll + 0.01, s);
            Assert.Equal(a.Epoch, justBefore.Epoch);
            Assert.Equal(a.Epoch + 1, justAfter.Epoch);
        }

        [Fact]
        public void CellsDoNotAllRollAtOnce()
        {
            // Neighbouring cells change at different times, so the world never flips weather together.
            FieldSettings s = new FieldSettings(1200, 0, 600);
            var nextRolls = new HashSet<long>();
            for (int k = 0; k < 50; k++)
                nextRolls.Add((long)WeatherField.Sample(Seed, k * 1500.0, 0, 0, s).SecondsToNextRoll);
            Assert.True(nextRolls.Count > 30, $"only {nextRolls.Count} distinct roll times among 50 cells");
        }

        [Fact]
        public void RollsAreEvenlySpread()
        {
            // Even rolls are what keep vanilla odds. Each distinct (cell, epoch) is one
            // independent roll, so count each once: nearby samples share a roll and
            // would inflate the statistic. Chi-square over 20 bins; 43.8 is the 0.1%
            // critical value for 19 degrees of freedom.
            const int bins = 20;
            var counts = new int[bins];
            var seen = new HashSet<(ulong, long)>();
            for (int k = 0; k < 200_000; k++)
            {
                double x = (k % 400) * 731.0 - 140_000, z = (k / 400) * 547.0 - 130_000, t = k * 0.37;
                WeatherSample s = WeatherField.Sample(Seed, x, z, t, Settings);
                if (!seen.Add((s.CellId, s.Epoch))) continue;
                Assert.InRange(s.U, 0.0, 0.9999999999);
                counts[(int)(s.U * bins)]++;
            }
            int n = seen.Count;
            Assert.True(n > 20_000, $"only {n} distinct rolls sampled");
            double expected = (double)n / bins, chi = 0;
            foreach (int c in counts) chi += (c - expected) * (c - expected) / expected;
            Assert.True(chi < 43.8, $"chi-square {chi:0.0} over {bins} bins");
        }

        [Fact]
        public void HugeTimesStayUsable()
        {
            // A long-lived world: 10 million seconds (~115 days) of drift.
            WeatherSample a = WeatherField.Sample(Seed, 1234, -5678, 1e7, Settings);
            WeatherSample b = WeatherField.Sample(Seed, 1244, -5678, 1e7, Settings);
            Assert.InRange(a.U, 0.0, 1.0);
            Assert.Equal(a.CellId, b.CellId);
        }

        [Fact]
        public void BadSettingsAreRefused()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new FieldSettings(0, 3, 600));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FieldSettings(1200, -1, 600));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FieldSettings(1200, 3, 0));
        }
    }
}
