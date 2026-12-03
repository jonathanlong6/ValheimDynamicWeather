// Plugin.cs — the mod's entry point.
//
// BepInEx loads this class when the game starts. It binds the settings
// (BepInEx/config/jonathanlong6.valheim.dynamicweather.cfg), applies every
// Harmony patch in this assembly, adds the debug overlay, and logs the
// version so a bug report can name it. It holds no weather logic itself
// (see Core/ and Patches/).
//
// Every player in a game should use the same Field settings: they are
// inputs to the weather (RULES R2.1), so different values mean different skies.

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

        /// <summary>Average spacing of storm cells, metres (Core/WeatherField.cs).</summary>
        internal static ConfigEntry<float> CellSize;
        /// <summary>How fast storms drift, metres per second.</summary>
        internal static ConfigEntry<float> DriftSpeed;
        /// <summary>Multiplies the game's own weather duration to get how long a cell's weather lasts.</summary>
        internal static ConfigEntry<float> DurationMultiplier;

        internal static ConfigEntry<bool> ShowOverlay;
        internal static ConfigEntry<KeyboardShortcut> OverlayKey;
        internal static ConfigEntry<bool> ShowOnMap;
        internal static ConfigEntry<KeyboardShortcut> MapKey;

        private Harmony _harmony;

        private void Awake()
        {
            Log = Logger;

            Enabled = Config.Bind("General", "Enabled", true,
                "Turns location-based weather on. Off = vanilla weather, exactly.");

            CellSize = Config.Bind("Field", "Cell Size", 1200f,
                "Average distance between storm centres, in metres. Bigger = larger weather areas. " +
                "All players must use the same value.");
            DriftSpeed = Config.Bind("Field", "Drift Speed", 3f,
                "How fast weather moves across the world, in metres per second (a player runs about 7). " +
                "0 = weather stays put. All players must use the same value.");
            DurationMultiplier = Config.Bind("Field", "Duration Multiplier", 1f,
                "How long a place keeps its weather, as a multiple of the game's own weather duration. " +
                "All players must use the same value.");

            ShowOverlay = Config.Bind("Debug", "Show Overlay", false,
                "Shows the weather-field readout on screen.");
            OverlayKey = Config.Bind("Debug", "Overlay Key", new KeyboardShortcut(UnityEngine.KeyCode.F7),
                "Toggles the weather-field readout.");

            ShowOnMap = Config.Bind("Debug", "Show On Map", false,
                "Draws the storm cells on the large map, with each cell's weather and time to its next change.");
            MapKey = Config.Bind("Debug", "Map Key", new KeyboardShortcut(UnityEngine.KeyCode.F8),
                "Toggles the storm cells on the large map.");

            gameObject.AddComponent<DebugOverlay>();
            gameObject.AddComponent<MapOverlay>();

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
