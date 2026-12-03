// EnvSelector.cs — turns a field roll u into one of the biome's own weathers.
//
// Vanilla picks a weather from the biome's weighted list with a random
// number. This does the same pick with the field's u instead, so each
// biome keeps its exact vanilla odds (pillar 1, RULES R4.2): over all
// places and times, a weather with weight w out of W is chosen w/W of the
// time.
//
// One difference, on purpose: the list is ordered calm to stormy (by
// Severity) before picking. So a high u means "the stormiest this biome
// offers" in every biome, and a storm cell that drifts over a biome border
// stays stormy on both sides instead of turning into a random roll. The
// order changes which u gives which weather, never how often each happens.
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
    }
}
