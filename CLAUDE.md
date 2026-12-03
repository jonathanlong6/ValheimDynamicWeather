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
| install for testing | copy `src/DynamicWeather/bin/Release/netstandard2.1/DynamicWeather.dll` to `<Valheim>/BepInEx/plugins/` |
| game code | never committed (R4.1). Read it locally with ILSpy from `<Valheim>/valheim_Data/Managed/assembly_valheim.dll` |

## Layout
    VISION.md                  what the mod is and isn't; roadmap
    RULES.md                   the rules (every change)
    src/DynamicWeather/
      Plugin.cs                entry point: config, Harmony, version

## Tasks → where to go
| Asked to… | Open |
|---|---|
| add a setting | `Plugin.cs` (config section) |
| propose something new | `VISION.md` first; R1 |
