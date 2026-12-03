// MapOverlay.cs — draws the weather field on the large map, for testing.
//
// Toggled with a hotkey (default F8; setting "Debug / Map Key"). While the
// large map is open it lays a see-through image over the map showing every
// storm cell, outlined in white, with the cell you are in outlined in yellow.
// The shading is the weather the game would choose at each spot: calm =
// faint, wet = blue, stormiest = dark violet. It is worked out per pixel from
// that spot's own biome, exactly as EnvManPatch does for the player, so a
// cell that straddles a biome border or coast shows each side's weather.
// Each cell is labelled with the weather at its centre and the time until it
// re-rolls. It redraws twice a second, so you can watch cells drift and re-roll.
//
// Cost: only while the map is open and the overlay is on. The header shows
// the measured time of the last redraw (RULES R9). Allocations here are
// accepted because this is a debug view the player opts into.
//
// Reads: the Minimap's large image and its pan/zoom, the weather field,
// EnvMan's lists, the player's position. Writes: its own image and labels.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using DynamicWeather.Core;
using DynamicWeather.Patches;
using UnityEngine;
using UnityEngine.UI;

namespace DynamicWeather
{
    internal class MapOverlay : MonoBehaviour
    {
        private const int Height = 200;          // texture rows across the visible map
        private const float RefreshSeconds = 0.5f;
        private const int MaxLabels = 150;       // zoomed far out, labels would be a wall of text

        private struct CellInfo
        {
            public double X, Z;      // centre, world metres
            public string Name;
            public double NextRoll;
        }

        private bool _visible;
        private RawImage _image;
        private Texture2D _tex;
        private Color32[] _pixels;
        private ulong[] _ids;
        private int _w, _h;
        private float _nextRefresh;
        private Rect _lastUv;
        private double _lastMs;
        private ulong _playerCell;
        private readonly Dictionary<ulong, CellInfo> _cells = new Dictionary<ulong, CellInfo>();
        private readonly Dictionary<(ulong, BiomeSector, bool, bool), Color32> _shades = new Dictionary<(ulong, BiomeSector, bool, bool), Color32>();
        private readonly Vector3[] _corners = new Vector3[4];
        private GUIStyle _labelStyle, _headerStyle;

        private void Start()
        {
            _visible = Plugin.ShowOnMap.Value;
        }

        private void Update()
        {
            if (Plugin.MapKey.Value.IsDown())
            {
                _visible = !_visible;
                Plugin.ShowOnMap.Value = _visible;
                _nextRefresh = 0;
            }

            Minimap map = Minimap.instance;
            bool show = _visible && Plugin.Enabled.Value && map != null && map.m_mode == Minimap.MapMode.Large
                        && EnvMan.instance != null;
            if (!show)
            {
                if (_image != null && _image.gameObject.activeSelf) _image.gameObject.SetActive(false);
                return;
            }

            EnsureImage(map);
            if (!_image.gameObject.activeSelf) _image.gameObject.SetActive(true);

            Rect uv = map.m_mapImageLarge.uvRect;
            if (Time.unscaledTime >= _nextRefresh || uv != _lastUv)
            {
                _nextRefresh = Time.unscaledTime + RefreshSeconds;
                _lastUv = uv;
                Redraw(map, uv);
            }
        }

        /// <summary>Creates the overlay image as a child of the large map image, filling it, under the pins.</summary>
        private void EnsureImage(Minimap map)
        {
            if (_image != null) return;
            var go = new GameObject("DynamicWeatherFieldOverlay", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(map.m_mapImageLarge.transform, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            _image = go.AddComponent<RawImage>();
            _image.raycastTarget = false; // clicks still reach the map (pins, panning)
        }

        private void Redraw(Minimap map, Rect uv)
        {
            var sw = Stopwatch.StartNew();
            EnvMan env = EnvMan.instance;
            var mapRect = ((RectTransform)map.m_mapImageLarge.transform).rect;
            float aspect = mapRect.height > 0 ? mapRect.width / mapRect.height : 1f;
            int h = Height;
            int w = Mathf.Clamp(Mathf.RoundToInt(h * aspect), 64, 512);
            if (_tex == null || w != _w || h != _h)
            {
                _w = w;
                _h = h;
                if (_tex != null) Destroy(_tex);
                _tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                _pixels = new Color32[w * h];
                _ids = new ulong[w * h];
                _image.texture = _tex;
            }

            // Same mapping as Minimap.WorldToMapPoint: uv = world / (textureSize * pixelSize) + 0.5.
            double worldSize = map.m_textureSize * (double)map.m_pixelSize;
            int seed = EnvManPatch.WorldSeed();
            FieldSettings fs = EnvManPatch.CurrentSettings(env);
            double time = ZNet.instance != null ? ZNet.instance.GetTimeSeconds() : 0;

            _playerCell = 0;
            if (Player.m_localPlayer != null)
            {
                Vector3 p = Player.m_localPlayer.transform.position;
                _playerCell = WeatherField.Sample(seed, p.x, p.z, time, fs).CellId;
            }

            _cells.Clear();
            _shades.Clear();
            WorldGenerator wg = WorldGenerator.instance;
            for (int y = 0; y < h; y++)
            {
                double wz = (uv.yMin + (y + 0.5) / h * uv.height - 0.5) * worldSize;
                for (int x = 0; x < w; x++)
                {
                    double wx = (uv.xMin + (x + 0.5) / w * uv.width - 0.5) * worldSize;
                    WeatherSample s = WeatherField.Sample(seed, wx, wz, time, fs);
                    int i = y * w + x;
                    _ids[i] = s.CellId;
                    if (!_cells.ContainsKey(s.CellId))
                    {
                        _cells[s.CellId] = Describe(env, s);
                    }

                    // The weather at this very spot: this spot's biome, the cell's roll.
                    Color32 fill = default;
                    if (wg != null)
                    {
                        float fx = (float)wx, fz = (float)wz;
                        BiomeSector sector = wg.GetBiomeSector(new Vector3(fx, 0f, fz), clamp: true);
                        bool ash = WorldGenerator.IsAshlands(fx, fz), deep = WorldGenerator.IsDeepnorth(fx, fz);
                        var key = (s.CellId, sector, ash, deep);
                        if (!_shades.TryGetValue(key, out fill))
                        {
                            EnvSetup e = EnvManPatch.Choose(env, sector, s.U, ash, deep);
                            fill = Shade(e);
                            _shades[key] = fill;
                        }
                    }
                    _pixels[i] = fill;
                }
            }

            // Outlines: a pixel whose right or upper neighbour is another cell.
            var edge = new Color32(255, 255, 255, 220);
            var mine = new Color32(255, 220, 40, 255);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    ulong id = _ids[i];
                    bool border = (x + 1 < w && _ids[i + 1] != id) || (y + 1 < h && _ids[i + w] != id)
                                  || (x > 0 && _ids[i - 1] != id) || (y > 0 && _ids[i - w] != id);
                    if (border) _pixels[i] = id == _playerCell ? mine : edge;
                }
            }

            _tex.SetPixels32(_pixels);
            _tex.Apply(false);
            _lastMs = sw.Elapsed.TotalMilliseconds;
        }

        /// <summary>The weather a cell gives at its centre (its label).</summary>
        private static CellInfo Describe(EnvMan env, WeatherSample s)
        {
            var info = new CellInfo { X = s.CenterX, Z = s.CenterZ, NextRoll = s.SecondsToNextRoll, Name = "?" };
            if (WorldGenerator.instance != null)
            {
                float cx = (float)s.CenterX, cz = (float)s.CenterZ;
                BiomeSector sector = WorldGenerator.instance.GetBiomeSector(new Vector3(cx, 0f, cz), clamp: true);
                EnvSetup e = EnvManPatch.Choose(env, sector, s.U, WorldGenerator.IsAshlands(cx, cz), WorldGenerator.IsDeepnorth(cx, cz));
                if (e != null) info.Name = e.m_name;
            }
            return info;
        }

        /// <summary>Calm = faint warm tint; wet = blue; the stormiest = dark violet, more opaque.</summary>
        private static Color32 Shade(EnvSetup e)
        {
            float severity = e != null ? EnvSelector.Severity(e.m_isWet, e.m_windMax, e.m_rainCloudAlpha, e.m_alwaysDark) : 0f;
            Color calm = new Color(1f, 0.92f, 0.6f, 0.06f);
            Color wet = new Color(0.25f, 0.45f, 0.95f, 0.35f);
            Color storm = new Color(0.2f, 0.05f, 0.4f, 0.65f);
            Color c = severity < 2f
                ? Color.Lerp(calm, new Color(0.8f, 0.8f, 0.85f, 0.2f), severity / 2f)
                : Color.Lerp(wet, storm, Mathf.Clamp01((severity - 2.5f) / 2f));
            return c;
        }

        private void OnGUI()
        {
            if (_image == null || !_image.gameObject.activeInHierarchy) return;
            if (_labelStyle == null)
            {
                _labelStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 12, fontStyle = FontStyle.Bold };
                _labelStyle.normal.textColor = Color.white;
                _headerStyle = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontSize = 14 };
            }

            EnvMan env = EnvMan.instance;
            if (env == null) return;
            FieldSettings fs = EnvManPatch.CurrentSettings(env);
            double angle = WeatherField.DriftAngle(EnvManPatch.WorldSeed()) * Mathf.Rad2Deg;
            string header = $"Weather cells: drift toward {angle:0}° (0° = east, 90° = north) at {fs.DriftSpeed:0.0} m/s, " +
                            $"re-roll every {fs.Lifetime:0}s.  Shading = weather at each spot (blue wet, violet stormy).  Yellow = your cell.  Redraw {_lastMs:0.0} ms.  F8 hides.";
            GUI.Box(new Rect(Screen.width / 2f - 560, 8, 1120, 26), header, _headerStyle);

            if (_cells.Count > MaxLabels) return;

            // Map rect in screen pixels (overlay canvas: world corners are screen points).
            var rt = (RectTransform)_image.transform;
            rt.GetWorldCorners(_corners);
            Canvas canvas = _image.canvas;
            Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            Vector2 bl = RectTransformUtility.WorldToScreenPoint(cam, _corners[0]);
            Vector2 tr = RectTransformUtility.WorldToScreenPoint(cam, _corners[2]);

            Minimap map = Minimap.instance;
            if (map == null) return;
            double worldSize = map.m_textureSize * (double)map.m_pixelSize;
            Rect uv = _lastUv;

            foreach (CellInfo c in _cells.Values)
            {
                double u = c.X / worldSize + 0.5, v = c.Z / worldSize + 0.5;
                if (u < uv.xMin || u > uv.xMax || v < uv.yMin || v > uv.yMax) continue;
                float sx = bl.x + (float)((u - uv.xMin) / uv.width) * (tr.x - bl.x);
                float sy = bl.y + (float)((v - uv.yMin) / uv.height) * (tr.y - bl.y);
                int secs = (int)Math.Max(0, c.NextRoll);
                string text = $"{c.Name}\n{secs / 60}:{secs % 60:00}";
                var r = new Rect(sx - 60, Screen.height - sy - 16, 120, 32);
                var shadow = new Rect(r.x + 1, r.y + 1, r.width, r.height);
                Color keep = _labelStyle.normal.textColor;
                _labelStyle.normal.textColor = Color.black;
                GUI.Label(shadow, text, _labelStyle);
                _labelStyle.normal.textColor = keep;
                GUI.Label(r, text, _labelStyle);
            }
        }
    }
}
