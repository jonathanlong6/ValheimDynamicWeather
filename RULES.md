# RULES — working on this mod

Binding on every change, by a person or by an AI assistant working for
one. Read this file whole, and `VISION.md`, before your first change.
Cite rules by number (`R3.2`).

## R1 Scope
1. Every change serves a pillar in `VISION.md` and breaks none.
2. Out of scope (the `VISION.md` list) means no PR. Make it a separate mod.
3. Unsure, or deliberately pushing the boundary: open the PR with the
   `scope-review` label and a **Scope** section saying which pillar it
   serves and why it isn't on the out-of-scope list. It is not reviewed as
   code until the maintainer accepts the scope.
4. One feature per PR. A side idea found along the way becomes an issue,
   not part of the PR.

## R2 Determinism (pillar 3)
1. Weather is a pure function of world seed, world time
   (`ZNet.GetTimeSeconds()`) and position. Same inputs give the same
   answer on every client, on every platform.
2. No `UnityEngine.Random`, `System.Random` or `string.GetHashCode()` in
   weather logic. Use the hash in `WeatherField.cs`.
3. No network messages and no host-only state for weather.
4. Pure logic (no Unity or game types) lives in `src/DynamicWeather/Core/`
   and has unit tests in `tests/`. Game-facing code stays thin.

## R3 Performance (pillar 4)
1. No allocations, raycasts, physics queries or `Find*` calls in code that
   runs every frame. Cache in `Awake`/`Start`.
2. Weather is re-chosen only when its inputs change (cell, epoch, biome),
   never every frame.
3. A visual feature's PR states its measured cost: the frame time with
   and without it, from the same spot, and how it was measured.

## R4 Vanilla look and assets (pillars 1 and 5)
1. Use the game's own `EnvSetup`s, textures, effects and sounds, loaded
   at runtime. Never commit an Iron Gate asset, game DLL or decompiled
   game code.
2. Odds stay vanilla where a storm forms: its strength is picked from the
   weighted list of the biome under its centre when its roll began
   (`EnvSelector.Pick`); elsewhere each biome shows its own weather of the
   same name, else the closest in strength (`EnvSelector.Match`). Changing
   this rule is a scope review (R1.3).
3. Overrides win: events, raids, the intro, forced environments and
   `EnvZone`s keep their vanilla priority over the field.
4. `Enabled = false` in config means exactly vanilla behaviour.

## R5 Patching the game
1. Prefer a Postfix. A Prefix that replaces a vanilla method says in its
   comment which method it replaces, which game version it was copied
   from, and what it changes. Keep the copy line for line where it can be.
2. Reach private members through `AccessTools` delegates built once, not
   per call.
3. After a game update, re-check every replaced method against the new
   game code before releasing.

## R6 Comments
Every file, class and non-obvious function says what it does, why, what it
reads and writes, and which rule or pillar it serves.

## R7 Git and pull requests
1. Never push to `main`. One branch per feature; a feature is split into
   steps, each working end to end and verified in game, each its own PR,
   stacked (step N's branch starts from step N-1's).
2. Branch `s3-edge-blending`; PR title `s3: what it does`.
3. Every PR says: what changed and why; how it was verified (the build,
   the tests, and what you saw in game, with the settings used); what the
   maintainer must decide.
4. Never commit build output, `bin/`, `obj/`, game files or vendor DLLs.
5. Only the maintainer merges. Merges happen in stack order.

## R8 Versions
1. The version lives once, in `src/DynamicWeather/DynamicWeather.csproj`
   (`<Version>`); `Plugin.cs` reads it from the build.
2. The maintainer moves it at release and writes the `CHANGELOG.md` entry.
   Branches don't edit either.

## R9 Measure, don't guess
No number in a PR, comment or doc that wasn't measured or run. Say how it
was measured.
