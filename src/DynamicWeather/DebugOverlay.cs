// DebugOverlay.cs — an on-screen readout of the weather field, for testing and bug reports.
//
// Toggled with a hotkey (default F7; setting "Debug / Overlay Key"). Shows
// the weather chosen here, the cell you are in, its roll, how long until it
// rolls again, and the drift. Off by default; when hidden it does nothing
// each frame but check the key (RULES R3.1). Its string building allocates,
// which is accepted only because it is a debug view the player opts into.
//
// Reads: EnvManPatch's last sample and choice, EnvMan, settings.
// Writes: nothing but the screen.

using DynamicWeather.Core;
using DynamicWeather.Patches;
using UnityEngine;

namespace DynamicWeather
{
    internal class DebugOverlay : MonoBehaviour
    {
        private bool _visible;
        private GUIStyle _style;
        private string _text = "";
        private float _nextRefresh;

        private void Start()
        {
            _visible = Plugin.ShowOverlay.Value;
        }

        private void Update()
        {
            if (Plugin.OverlayKey.Value.IsDown())
            {
                _visible = !_visible;
                Plugin.ShowOverlay.Value = _visible;
            }
            if (!_visible || Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + 0.25f;
            _text = BuildText();
        }

        private static string BuildText()
        {
            EnvMan env = EnvMan.instance;
            if (env == null) return "Dynamic Weather: no world loaded";
            if (!Plugin.Enabled.Value) return "Dynamic Weather: OFF (vanilla)";

            WeatherSample s = EnvManPatch.LastSample;
            FieldSettings fs = EnvManPatch.CurrentSettings(env);
            double angle = WeatherField.DriftAngle(EnvManPatch.WorldSeed()) * Mathf.Rad2Deg;
            EnvSetup now = env.GetCurrentEnvironment();
            string current = now != null ? now.m_name : "?";
            string source = EnvManPatch.OverrideActive
                ? $"override: {EnvManPatch.LastOverride} (field paused)"
                : $"field pick: {EnvManPatch.LastEnvName}";

            return
                $"Dynamic Weather {BuildVersion.Value}\n" +
                $"Weather now: {current}   ({source})\n" +
                $"Biome: {EnvManPatch.LastBiomeKind}   Wet: {EnvMan.IsWet()}   Wind: {env.GetWindIntensity():0.00}\n" +
                $"Cell: {s.CellId:X16}   roll {s.U:0.000}   next roll in {s.SecondsToNextRoll:0}s\n" +
                $"Cells ~{fs.CellSize:0} m, drift {fs.DriftSpeed:0.0} m/s toward {angle:0}°, roll every {fs.Lifetime:0}s";
        }

        private void OnGUI()
        {
            if (!_visible) return;
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.box)
                {
                    alignment = TextAnchor.UpperLeft,
                    fontSize = 14,
                    wordWrap = false,
                };
            }
            GUI.Box(new Rect(10, 10, 620, 112), _text, _style);
        }
    }
}
