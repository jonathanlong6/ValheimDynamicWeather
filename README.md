# Dynamic Weather for Valheim

Rain in one place, sun in another. Storms you can see coming, sail around
or run from, with rough seas under them. Built only from Valheim's own
weather, so it still looks and feels like the base game.

> Early development. See `VISION.md` for what the mod is and the roadmap.

## Install

1. Install [BepInEx 5 for Valheim](https://thunderstore.io/c/valheim/p/denikson/BepInExPack_Valheim/).
2. Copy `DynamicWeather.dll` into `Valheim/BepInEx/plugins/`.
3. Start the game. Settings appear in
   `BepInEx/config/jonathanlong6.valheim.dynamicweather.cfg` after the
   first run. Press **F7** in game for a readout of the weather around you, and
   **F8** to see the storm cells on the large map.

Every player in a multiplayer game should run the same version, so that
everyone sees the same weather.

## Contributing

Read `VISION.md` and `RULES.md` first. If you develop with Claude or another
AI assistant, `CLAUDE.md` points it at both. Ideas that stretch the scope
are welcome through scope review (`RULES.md` R1.3).

## Building

You need the .NET SDK (8 or later) and Valheim with BepInEx installed:

    dotnet build src/DynamicWeather -c Release -p:ValheimDir="C:\Program Files (x86)\Steam\steamapps\common\Valheim"
    dotnet test tests/DynamicWeather.Tests

No game files are included in this repo; the build reads them from your
install.

## License

MIT (see `LICENSE`). Valheim and its assets belong to Iron Gate AB; none
are included here.
