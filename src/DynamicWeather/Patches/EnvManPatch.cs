// EnvManPatch.cs — makes the game choose weather by position instead of by biome alone.
//
// Replaces EnvMan.UpdateEnvironment (copied from Valheim 1.0.32, the
// Steam build of 2026-12-03; RULES R5.1). Vanilla re-rolls weather for the camera's
// biome every m_environmentDuration seconds, seeded only by the clock, so
// the whole biome shares one weather. This copy keeps vanilla line for line
// except for the roll:
//   - the roll comes from WeatherField at the camera's position (a drifting
//     storm cell) instead of UnityEngine.Random seeded by the clock;
//   - the pick uses EnvSelector (vanilla odds, ordered calm to stormy);
//   - weather is re-chosen when the cell, its epoch, the biome or the
//     Ashlands/Deep North flag changes, instead of when the clock period or
//     biome changes.
// Unchanged: overrides (debug, intro, raids/events, AltBiome forced
// environments, persistent events, EnvZones) still win first (R4.3); the
// Ashlands/Deep North override entries still apply; the directional light's
// render mode is still set every call.
//
// Wind (UpdateWind), waves (WaterVolume reads EnvMan's wind) and the Wet
// status (CalculateWet) all read the chosen weather, so they follow the
// local storm with no further patching.
//
// Reads: EnvMan state, ZNet world time and seed, the camera position, settings.
// Writes: EnvMan's queued environment and its period/biome bookkeeping.
// With Enabled off the original runs untouched (R4.4).

using System;
using System.Collections.Generic;
using DynamicWeather.Core;
using HarmonyLib;
using UnityEngine;

namespace DynamicWeather.Patches
{
    [HarmonyPatch(typeof(EnvMan), "UpdateEnvironment")]
    internal static class EnvManPatch
    {
        // Private members, bound once (R5.2).
        private static readonly AccessTools.FieldRef<EnvMan, long> EnvironmentPeriod =
            AccessTools.FieldRefAccess<EnvMan, long>("m_environmentPeriod");
        private static readonly AccessTools.FieldRef<EnvMan, BiomeSector> CurrentBiome =
            AccessTools.FieldRefAccess<EnvMan, BiomeSector>("m_currentBiome");
        private static readonly AccessTools.FieldRef<EnvMan, bool> InAshlandsOrDeepnorth =
            AccessTools.FieldRefAccess<EnvMan, bool>("m_inAshlandsOrDeepnorth");
        private static readonly Func<EnvMan, string> GetEnvironmentOverride =
            AccessTools.MethodDelegate<Func<EnvMan, string>>(AccessTools.Method(typeof(EnvMan), "GetEnvironmentOverride"));
        private static readonly Func<EnvMan, BiomeSector> GetBiome =
            AccessTools.MethodDelegate<Func<EnvMan, BiomeSector>>(AccessTools.Method(typeof(EnvMan), "GetBiome"));
        private static readonly Action<EnvMan, string> QueueEnvironmentByName =
            AccessTools.MethodDelegate<Action<EnvMan, string>>(AccessTools.Method(typeof(EnvMan), "QueueEnvironment", new[] { typeof(string) }));
        private static readonly Action<EnvMan, EnvSetup> QueueEnvironment =
            AccessTools.MethodDelegate<Action<EnvMan, EnvSetup>>(AccessTools.Method(typeof(EnvMan), "QueueEnvironment", new[] { typeof(EnvSetup) }));

        // What the last choice was made from; weather is re-chosen only when it changes (R3.2).
        private static bool _hasChoice;
        private static ulong _lastCell;
        private static long _lastEpoch;
        private static BiomeSector _lastBiome;
        private static bool _lastAshDeep;

        // Reused buffers: a pick allocates nothing (R3.1).
        private static readonly List<Candidate> Candidates = new List<Candidate>();
        private static readonly List<EnvSetup> CandidateEnvs = new List<EnvSetup>();
        private static readonly List<int> Scratch = new List<int>();

        // Biomes whose calm-to-stormy order has been logged (once each, for checking the order in real data).
        private static readonly HashSet<Heightmap.Biome> LoggedBiomes = new HashSet<Heightmap.Biome>();

        /// <summary>The latest sample and choice, for the debug overlay. Read-only elsewhere.</summary>
        internal static WeatherSample LastSample;
        internal static string LastEnvName = "";
        internal static Heightmap.Biome LastBiomeKind;
        internal static bool OverrideActive;
        internal static string LastOverride = "";

        /// <summary>Settings for the field, built from config and the game's own weather duration.</summary>
        internal static FieldSettings CurrentSettings(EnvMan env) =>
            new FieldSettings(
                Math.Max(50.0, Plugin.CellSize.Value),
                Math.Max(0.0, Plugin.DriftSpeed.Value),
                Math.Max(10.0, env.m_environmentDuration * (double)Math.Max(0.05f, Plugin.DurationMultiplier.Value)));

        /// <summary>The world seed every client shares (0 before a world is loaded).</summary>
        internal static int WorldSeed() => ZNet.World != null ? ZNet.World.m_seed : 0;

        [HarmonyPrefix]
        private static bool Prefix(EnvMan __instance, long sec, BiomeSector biome)
        {
            if (!Plugin.Enabled.Value)
            {
                _hasChoice = false; // so re-enabling re-chooses at once
                return true;        // run vanilla, untouched (R4.4)
            }

            // Overrides first, exactly as vanilla (R4.3).
            string environmentOverride = GetEnvironmentOverride(__instance);
            if (!string.IsNullOrEmpty(environmentOverride))
            {
                OverrideActive = true;
                LastOverride = environmentOverride;
                _hasChoice = false; // re-choose from the field the moment the override ends
                EnvironmentPeriod(__instance) = -1L;
                CurrentBiome(__instance) = GetBiome(__instance);
                QueueEnvironmentByName(__instance, environmentOverride);
                return false;
            }
            OverrideActive = false;

            Camera mainCamera = Utils.GetMainCamera();
            if (mainCamera == null)
            {
                return false;
            }
            Vector3 position = mainCamera.transform.position;
            bool inAshlands = WorldGenerator.IsAshlands(position.x, position.z);
            bool inDeepnorth = WorldGenerator.IsDeepnorth(position.x, position.y); // vanilla passes y here too
            bool ashDeep = inAshlands || inDeepnorth;
            if (Player.m_localPlayerExists && Player.m_localPlayer.InInterior())
            {
                __instance.m_dirLight.renderMode = LightRenderMode.ForceVertex;
            }
            else
            {
                __instance.m_dirLight.renderMode = LightRenderMode.ForcePixel;
            }

            double time = ZNet.instance != null ? ZNet.instance.GetTimeSeconds() : sec;
            WeatherSample sample = WeatherField.Sample(WorldSeed(), position.x, position.z, time, CurrentSettings(__instance));
            LastSample = sample;
            LastBiomeKind = biome.Biome;

            if (_hasChoice && sample.CellId == _lastCell && sample.Epoch == _lastEpoch
                && _lastBiome == biome && _lastAshDeep == ashDeep)
            {
                return false;
            }
            _hasChoice = true;
            _lastCell = sample.CellId;
            _lastEpoch = sample.Epoch;
            _lastBiome = biome;
            _lastAshDeep = ashDeep;

            // Keep vanilla's bookkeeping meaningful: -1 makes vanilla re-roll at
            // once if the mod is switched off mid-game.
            EnvironmentPeriod(__instance) = -1L;
            CurrentBiome(__instance) = biome;
            InAshlandsOrDeepnorth(__instance) = ashDeep;

            EnvSetup envSetup = Choose(__instance, biome, sample.U, inAshlands, inDeepnorth, logOrder: true);
            if (envSetup != null)
            {
                if (envSetup.m_name != LastEnvName)
                {
                    // One line per weather change, for tuning and bug reports (rare: not per frame).
                    Plugin.Log.LogInfo($"Weather -> {envSetup.m_name} at ({position.x:0}, {position.z:0}), {biome.Biome}, " +
                                       $"cell {sample.CellId:X16} roll {sample.U:0.000}; game fade {__instance.m_transitionDuration:0.#}s");
                }
                LastEnvName = envSetup.m_name;
                QueueEnvironment(__instance, envSetup);
            }
            return false;
        }

        /// <summary>
        /// The weather a roll u gives in a biome: the biome's own list (with any
        /// AltBiome additions and blocks), picked by EnvSelector with vanilla odds,
        /// then vanilla's Ashlands / Deep North override entries. Null if the biome
        /// offers nothing. Also used by the map overlay to predict a cell's weather.
        /// Reads EnvMan's lists; writes only this class's reused buffers.
        /// </summary>
        internal static EnvSetup Choose(EnvMan env, BiomeSector biome, double u, bool inAshlands, bool inDeepnorth, bool logOrder = false)
        {
            List<EnvEntry> available = env.GetAvailableEnvironments(biome);
            if (available == null || available.Count == 0)
            {
                return null;
            }

            Candidates.Clear();
            CandidateEnvs.Clear();
            foreach (EnvEntry entry in available)
            {
                EnvSetup e = entry.m_env;
                float severity = e != null
                    ? EnvSelector.Severity(e.m_isWet, e.m_windMax, e.m_rainCloudAlpha, e.m_alwaysDark)
                    : 0f;
                bool excluded = entry.m_ashlandsOverride || entry.m_deepnorthOverride || e == null;
                Candidates.Add(new Candidate(entry.m_environment, entry.m_weight, severity, excluded));
                CandidateEnvs.Add(e);
            }

            int picked = EnvSelector.Pick(Candidates, u, Scratch);
            if (logOrder && LoggedBiomes.Add(biome.Biome))
            {
                LogOrder(biome.Biome, env.m_environmentDuration);
            }
            EnvSetup envSetup = picked >= 0 ? CandidateEnvs[picked] : null;

            // Ashlands / Deep North override entries, exactly as vanilla.
            foreach (EnvEntry item in available)
            {
                if (item.m_ashlandsOverride && inAshlands) envSetup = item.m_env;
                if (item.m_deepnorthOverride && inDeepnorth) envSetup = item.m_env;
            }
            return envSetup;
        }

        /// <summary>
        /// Logs a biome's weathers in the order rolls map to them (calm to stormy), with
        /// weights, so the Severity order can be checked against the game's real values.
        /// Runs once per biome per session; allocation here is fine.
        /// </summary>
        private static void LogOrder(Heightmap.Biome biome, long environmentDuration)
        {
            var parts = new List<string>();
            foreach (int i in Scratch)
            {
                parts.Add($"{Candidates[i].Name} (w {Candidates[i].Weight:0.##}, sev {Candidates[i].Severity:0.00})");
            }
            Plugin.Log.LogInfo($"{biome}: calm to stormy = {string.Join(" < ", parts)}; game weather duration {environmentDuration}s");
        }
    }
}
