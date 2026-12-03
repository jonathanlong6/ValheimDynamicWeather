// EnvSelectorTests.cs — checks that picking by roll keeps vanilla odds (RULES R4.2),
// orders calm to stormy, skips what vanilla skips, and is order-independent (R2.1).

using System.Collections.Generic;
using System.Linq;
using DynamicWeather.Core;
using Xunit;

namespace DynamicWeather.Tests
{
    public class EnvSelectorTests
    {
        // A Meadows-like list: weights and severities shaped like the game's.
        private static List<Candidate> Meadows() => new List<Candidate>
        {
            new Candidate("Clear", 5f, EnvSelector.Severity(false, 0.6f, 0f, false), false),
            new Candidate("Rain", 1f, EnvSelector.Severity(true, 0.8f, 0.6f, false), false),
            new Candidate("Misty", 1f, EnvSelector.Severity(false, 0.4f, 0.1f, false), false),
            new Candidate("ThunderStorm", 0.5f, EnvSelector.Severity(true, 1f, 1f, true), false),
            new Candidate("LightRain", 1f, EnvSelector.Severity(true, 0.6f, 0.3f, false), false),
        };

        [Fact]
        public void OddsMatchTheWeights()
        {
            var list = Meadows();
            var scratch = new List<int>();
            const int n = 100_000;
            var counts = new int[list.Count];
            for (int k = 0; k < n; k++) counts[EnvSelector.Pick(list, (k + 0.5) / n, scratch)]++;
            double total = list.Sum(c => c.Weight);
            for (int i = 0; i < list.Count; i++)
                Assert.Equal(list[i].Weight / total, counts[i] / (double)n, 3);
        }

        [Fact]
        public void LowRollsAreCalmAndHighRollsAreStormy()
        {
            var list = Meadows();
            var scratch = new List<int>();
            Assert.False(EnvSelector.Severity(false, 1f, 0.3f, false) >= EnvSelector.Severity(true, 0f, 0f, false),
                "any wet weather must rank above any ordinary dry weather");
            Assert.Equal("Misty", list[EnvSelector.Pick(list, 0.0, scratch)].Name); // least wind, dry
            Assert.Equal("ThunderStorm", list[EnvSelector.Pick(list, 0.999, scratch)].Name);
        }

        [Fact]
        public void ListOrderDoesNotMatter()
        {
            var list = Meadows();
            var reversed = Enumerable.Reverse(list).ToList();
            var scratch = new List<int>();
            for (int k = 0; k < 1000; k++)
            {
                double u = k / 1000.0;
                Assert.Equal(list[EnvSelector.Pick(list, u, scratch)].Name, reversed[EnvSelector.Pick(reversed, u, scratch)].Name);
            }
        }

        [Fact]
        public void ExcludedAndZeroWeightEntriesAreNeverPicked()
        {
            var list = new List<Candidate>
            {
                new Candidate("Clear", 1f, 0f, false),
                new Candidate("AshlandsOverride", 10f, 5f, true),
                new Candidate("Never", 0f, 1f, false),
            };
            var scratch = new List<int>();
            for (int k = 0; k < 100; k++) Assert.Equal(0, EnvSelector.Pick(list, k / 100.0, scratch));
        }

        [Fact]
        public void NothingToPickReturnsMinusOne()
        {
            var scratch = new List<int>();
            Assert.Equal(-1, EnvSelector.Pick(new List<Candidate>(), 0.5, scratch));
            Assert.Equal(-1, EnvSelector.Pick(new List<Candidate> { new Candidate("X", 1, 0, true) }, 0.5, scratch));
        }

        [Fact]
        public void MatchKeepsTheSameWeatherByName()
        {
            // A thunderstorm that formed over the sea stays a thunderstorm in the Meadows.
            var meadows = Meadows();
            Assert.Equal("ThunderStorm", meadows[EnvSelector.Match(meadows, "ThunderStorm", 99f)].Name);
            Assert.Equal("Rain", meadows[EnvSelector.Match(meadows, "Rain", 0f)].Name);
        }

        [Fact]
        public void MatchFallsBackToTheClosestStrength()
        {
            var meadows = Meadows();
            float storm = EnvSelector.Severity(true, 1f, 1f, true);
            float mist = EnvSelector.Severity(false, 0.4f, 0.1f, false);
            Assert.Equal("ThunderStorm", meadows[EnvSelector.Match(meadows, "SnowStorm", storm)].Name);
            Assert.Equal("Misty", meadows[EnvSelector.Match(meadows, "DeepForest Mist", mist)].Name);
        }

        [Fact]
        public void MatchTiesGoToTheCalmerWeather()
        {
            var list = new List<Candidate>
            {
                new Candidate("Strong", 1f, 3f, false),
                new Candidate("Weak", 1f, 1f, false),
            };
            Assert.Equal("Weak", list[EnvSelector.Match(list, "Other", 2f)].Name);
        }

        [Fact]
        public void MatchSkipsWhatVanillaSkips()
        {
            var list = new List<Candidate>
            {
                new Candidate("Clear", 1f, 0f, false),
                new Candidate("ThunderStorm", 1f, 5f, true),   // an override entry
                new Candidate("Rain", 0f, 4f, false),          // zero weight
            };
            Assert.Equal("Clear", list[EnvSelector.Match(list, "ThunderStorm", 5f)].Name);
            Assert.Equal(-1, EnvSelector.Match(new List<Candidate> { new Candidate("X", 1, 0, true) }, "X", 0f));
        }

        [Fact]
        public void PickThenMatchInTheSameBiomeIsJustPick()
        {
            // Inside the biome a storm formed in, matching changes nothing: vanilla odds hold there.
            var list = Meadows();
            var scratch = new List<int>();
            for (int k = 0; k < 1000; k++)
            {
                int picked = EnvSelector.Pick(list, k / 1000.0, scratch);
                Assert.Equal(picked, EnvSelector.Match(list, list[picked].Name, list[picked].Severity));
            }
        }

        [Fact]
        public void TiesAreBrokenByName()
        {
            var a = new List<Candidate> { new Candidate("B", 1, 1, false), new Candidate("A", 1, 1, false) };
            var scratch = new List<int>();
            Assert.Equal("A", a[EnvSelector.Pick(a, 0.1, scratch)].Name);
            Assert.Equal("B", a[EnvSelector.Pick(a, 0.9, scratch)].Name);
        }
    }
}
