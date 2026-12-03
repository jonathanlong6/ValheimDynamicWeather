# Vision — Dynamic Weather for Valheim

Valheim's weather, placed in the world. In vanilla, everyone in the same
biome gets the same weather at the same moment. This mod gives each place
its own weather: rain over the hill while the meadow stays in sun, a storm
you can watch roll in across the sea, rough water under the storm and calm
water beside it.

It adds **where** weather happens and **how it looks from a distance**. It
does not add new kinds of weather or new survival systems.

## The feel

The same deep colors and heavy atmosphere as the base game. Cozy by the
fire, uneasy when the sky darkens on the horizon. Someone playing it should
believe Iron Gate shipped it.

## Pillars

Every change must serve at least one pillar and break none of them.

1. **It feels like Valheim.** Only the game's own weather types (`EnvSetup`),
   colors, textures, effects and sounds, loaded from the player's install
   at runtime. Weather odds stay vanilla where storms form: a storm's
   strength is rolled with the odds of the biome it forms over, and every
   biome it drifts across shows it as that biome's own matching weather.
   Near borders a biome can borrow a neighbour's storm; that trade keeps
   storms whole (pillar 2; decided 2026-12-03).
2. **You can read it.** Weather has a place and a direction. You can see it
   coming and decide to shelter, sail around it or push through.
3. **Every player sees the same sky.** Weather comes from the world seed,
   the world clock and the position. No network messages, no host
   authority: every client computes the same answer on its own.
4. **It costs nothing you can feel.** No per-frame CPU work that grows
   with the world. Visuals spend GPU time, not CPU time (Valheim is usually
   CPU-bound).
5. **It plays well with others.** Raids, events, forced environments and
   other mods keep working. Patches are small and documented. With the mod
   disabled in config, the game is exactly vanilla.

## In scope

- Where and when weather happens: a drifting weather field, its timing and
  its settings.
- Transitions: weather fading in as you approach a storm's edge.
- Distant weather you can see: rain curtains, storm clouds, lightning seen
  from far away, thunder delayed by distance.
- The sea following the weather: rough water under storms, calm beside them.
- Settings to tune all of the above, and a debug overlay.

## Out of scope

Don't open a PR for these. They belong in a separate mod.

- New gameplay systems: temperature or exposure survival, lightning damage,
  floods, crops or building affected by weather, seasons.
- New weather types not built from the game's own `EnvSetup`s, or changes
  to a biome's weather odds beyond the storm-matching rule in pillar 1.
- Admin or server tools to control weather, beyond the debug overlay.
- New UI beyond settings and the debug overlay.
- Bundling any Iron Gate asset or game file in this repo.

## Pushing the boundary

An idea that doesn't clearly fit "In scope" is still welcome as a
proposal, but it goes through scope review (see `RULES.md` R1): label the
PR `scope-review` and say which pillar it serves and why it isn't on the
out-of-scope list. The maintainer decides, and a decision that widens the
scope is written into this file.

## Roadmap

Each step is one PR, verified in game before the next one starts.

| Step | What | Status |
|---|---|---|
| s1 | Repo foundation: this vision, rules, a plugin that builds and loads | built |
| s2 | Core: weather chosen by position from a drifting, seeded storm field; debug overlay | building |
| s3 | Edge blending: weather fades in by distance to a storm's edge | planned |
| s4 | Distant visuals: rain curtains and storm clouds over storm cells | planned |
| s5 | Lightning seen from afar; thunder delayed by distance | planned |
| s6 | Distant sea state: rough water visible under far-off storms | planned |
