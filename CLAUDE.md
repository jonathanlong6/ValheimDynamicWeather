# ValheimDynamicWeather — router

A BepInEx mod that gives Valheim location-based weather. Read `RULES.md`
whole and `VISION.md` once a session, before the first change. Then find
the task below and open only what its row names.

## Repo facts
| | |
|---|---|
| default branch | `main` |
| language | C# (`netstandard2.1`), BepInEx 5 + Harmony |
| version | `<Version>` in `src/DynamicWeather/DynamicWeather.csproj` (R8) |
| build | `dotnet build src/DynamicWeather -c Release -p:ValheimDir="<Valheim folder>"` (BepInEx must be installed there) |
| tests | `dotnet test tests/DynamicWeather.Tests` (pure logic only; no game needed) |
| install for testing | copy `src/DynamicWeather/bin/Release/netstandard2.1/DynamicWeather.dll` to `<Valheim>/BepInEx/plugins/` |
| game code | never committed (R4.1). Read it locally with ILSpy from `<Valheim>/valheim_Data/Managed/assembly_valheim.dll` |

## Layout
    VISION.md                  what the mod is and isn't; roadmap
    RULES.md                   the rules (every change)
    src/DynamicWeather/
      Plugin.cs                entry point: config, Harmony, version
      DebugOverlay.cs          F7 readout of the field
      MapOverlay.cs            F8: storm cells drawn on the large map
      Core/                    pure, deterministic logic (no Unity), unit tested
      Patches/                 Harmony patches into the game
    tests/DynamicWeather.Tests unit tests for Core/

## Tasks → where to go
| Asked to… | Open |
|---|---|
| change where or how often weather happens | `Core/WeatherField.cs`, `Patches/EnvManPatch.cs` |
| change which weather a biome picks | `Core/EnvSelector.cs` (odds stay vanilla, R4.2) |
| add a setting | `Plugin.cs` (config section) |
| the debug overlay | `DebugOverlay.cs` |
| the storm cells on the map | `MapOverlay.cs` |
| CI | `.github/workflows/tests.yml` (unit tests only; CI has no game files) |
| propose something new | `VISION.md` first; R1 |
