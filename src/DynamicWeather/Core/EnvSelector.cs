// EnvSelector.cs — turns a storm cell's roll into the weather a place gets.
//
// Two steps (RULES R4.2):
//  1. Pick: where the storm forms (its origin biome), the roll u picks one of
//     that biome's own weathers with vanilla odds, just as vanilla's random
//     number would: weight w out of W is chosen w/W of the time. The list is
//     ordered calm to stormy (by Severity) first, so a high u is stormy.
//  2. Match: wherever the storm then is, each biome shows it as its own
//     weather of the same name if it has one (a thunderstorm stays a
//     thunderstorm), else its weather closest in Severity.
// So a storm keeps its strength across coasts and biome borders (pillar 2;
// Jonathan chose this over exact per-biome odds, 2026-12-03). Odds stay
// vanilla where storms form; near borders a biome can borrow a neighbour's.
//
// Pure C#: no Unity or game types. The patch layer builds the Candidates
// from the game's EnvEntry list.

using System;
using System.Collections.Generic;

namespace DynamicWeather.Core
{
    /// <summary>One entry of a biome's weather list, as the selector sees it.</summary>
    public readonly struct Candidate
    {
        public readonly string Name;
        public readonly float Weight;
        public readonly float Severity;
        /// <summary>Vanilla skips some entries in the weighted pick (Ashlands/Deep North overrides).</summary>
        public readonly bool Excluded;

        public Candidate(string name, float weight, float severity, bool excluded)
        {
            Name = name ?? "";
            Weight = weight;
            Severity = severity;
            Excluded = excluded;
        }
    }

    public static class EnvSelector
    {
        /// <summary>
        /// How stormy a weather is, from the game's own EnvSetup values. Only the
        /// order it gives matters. Wet weather ranks above dry; within each, more
        /// wind and heavier rain clouds rank higher; always-dark adds a little.
        /// </summary>
        public static float Severity(bool isWet, float windMax, float rainCloudAlpha, bool alwaysDark) =>
            (isWet ? 2f : 0f) + windMax + rainCloudAlpha + (alwaysDark ? 0.5f : 0f);

        /// <summary>
        /// Picks a candidate for roll u in [0, 1). Returns its index in the list
        /// given, or -1 if nothing can be picked (empty list, or all weights zero).
        /// The scratch list is reused so a pick allocates nothing (RULES R3.1).
        /// </summary>
        public static int Pick(IReadOnlyList<Candidate> candidates, double u, List<int> scratch)
        {
            if (candidates == null || candidates.Count == 0) return -1;

            scratch.Clear();
            double total = 0;
            for (int k = 0; k < candidates.Count; k++)
            {
                Candidate c = candidates[k];
                if (c.Excluded || !(c.Weight > 0)) continue;
                scratch.Add(k);
                total += c.Weight;
            }
            if (scratch.Count == 0) return -1;

            // Calm to stormy; ties broken by name, then index, so every client
            // orders identically whatever order the game's list arrives in.
            scratch.Sort((a, b) =>
            {
                int bySeverity = candidates[a].Severity.CompareTo(candidates[b].Severity);
                if (bySeverity != 0) return bySeverity;
                int byName = string.CompareOrdinal(candidates[a].Name, candidates[b].Name);
                return byName != 0 ? byName : a.CompareTo(b);
            });

            double target = Math.Min(Math.Max(u, 0.0), 1.0) * total;
            double running = 0;
            for (int k = 0; k < scratch.Count; k++)
            {
                running += candidates[scratch[k]].Weight;
                if (target < running) return scratch[k];
            }
            return scratch[scratch.Count - 1]; // u == 1 or rounding at the very top.
        }

        /// <summary>
        /// Finds this biome's version of a storm that formed as weather originName with
        /// severity originSeverity. Same name first; otherwise the closest severity, ties
        /// going to the calmer one, then by name, then index (identical on every client).
        /// Returns its index, or -1 if the list has nothing pickable.
        /// </summary>
        public static int Match(IReadOnlyList<Candidate> candidates, string originName, float originSeverity)
        {
            if (candidates == null) return -1;
            int best = -1;
            for (int k = 0; k < candidates.Count; k++)
            {
                Candidate c = candidates[k];
                if (c.Excluded || !(c.Weight > 0)) continue;
                if (string.Equals(c.Name, originName, StringComparison.Ordinal)) return k;
                if (best < 0 || Closer(c, candidates[best], originSeverity, k, best)) best = k;
            }
            return best;
        }

        private static bool Closer(Candidate a, Candidate b, float target, int ia, int ib)
        {
            float da = Math.Abs(a.Severity - target), db = Math.Abs(b.Severity - target);
            if (da != db) return da < db;
            if (a.Severity != b.Severity) return a.Severity < b.Severity;
            int byName = string.CompareOrdinal(a.Name, b.Name);
            return byName != 0 ? byName < 0 : ia < ib;
        }
    }
}
