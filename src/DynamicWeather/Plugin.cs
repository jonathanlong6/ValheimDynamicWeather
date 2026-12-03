// Plugin.cs — the mod's entry point.
//
// BepInEx loads this class when the game starts. It binds the settings
// (BepInEx/config/jonathanlong6.valheim.dynamicweather.cfg), applies every
// Harmony patch in this assembly, and logs the version so a bug report can
// name it. It holds no weather logic itself (see Core/ and Patches/).

using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace DynamicWeather
{
    [BepInPlugin(Guid, Name, BuildVersion.Value)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "jonathanlong6.valheim.dynamicweather";
        public const string Name = "Dynamic Weather";

        /// <summary>The mod's logger, for any class in the assembly.</summary>
        internal static ManualLogSource Log;

        /// <summary>Master switch. Off means exactly vanilla behaviour (RULES R4.4).</summary>
        internal static ConfigEntry<bool> Enabled;

        private Harmony _harmony;

        private void Awake()
        {
            Log = Logger;

            Enabled = Config.Bind("General", "Enabled", true,
                "Turns location-based weather on. Off = vanilla weather, exactly.");

            _harmony = new Harmony(Guid);
            _harmony.PatchAll(typeof(Plugin).Assembly);

            Log.LogInfo($"{Name} {BuildVersion.Value} loaded.");
        }

        private void OnDestroy()
        {
            // Unpatch so a reload (e.g. ScriptEngine during development) starts clean.
            _harmony?.UnpatchSelf();
        }
    }
}
