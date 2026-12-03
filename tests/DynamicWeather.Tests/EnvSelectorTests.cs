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
        public void TiesAreBrokenByName()
        {
            var a = new List<Candidate> { new Candidate("B", 1, 1, false), new Candidate("A", 1, 1, false) };
            var scratch = new List<int>();
            Assert.Equal("A", a[EnvSelector.Pick(a, 0.1, scratch)].Name);
            Assert.Equal("B", a[EnvSelector.Pick(a, 0.9, scratch)].Name);
        }
    }
}
