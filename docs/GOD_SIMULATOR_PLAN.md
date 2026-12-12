# Plan: the god simulator on the hex planet

**Status:** a plan, written 2026-12-11 by Claude (Opus 5.5). Stages 0-5 are done (see below); stage 6 has its save format, not yet its menus. The questions at the end were settled by taking the suggestions (`docs/DECISIONS.md`); every session follows
`docs/GOD_BUILD_RULES.md`.
**Where from:** `C:\Users\danie\Desktop\Gamemaker\God-Simulator-Rebuilt`, branch `detailed-terrain` (`8998d86`), which holds every stage
so far, including the ones that never reached its `main`.

## The aim

Races are born, farm, scout, sail, trade and found cities on the Hex Zoom planet, and you watch over them: the whole
planet from level 1, one town and its people from level 4. The land you paint is the land they live on.

## What there is

God Simulator Rebuilt is two programs:

| Part | What it is | On the planet |
|---|---|---|
| `map-generator/` (GDScript) | Makes flat square maps | **Not needed.** Hex Zoom makes the world |
| `race-progression/Core` and `Races` (C#, 15,800 lines) | The whole simulation: people and families, jobs, food, housing, disease, technology, scouts, sailing, settlements, roads, trade, wealth | **Brought over.** It doesn't use Godot, so it can run anywhere |
| `race-progression/Game` (C#, 4,600 lines) | Flat map drawing, and the Races, Technology and People panels | Panels brought over, map drawing dropped |
| `race-progression/Tests` (200 run) | Checks on all of it | **Brought over.** They prove the move breaks nothing |

Measured in stage 2 on a clone of `8998d86`: **200 tests run and pass** (`dotnet test race-progression/Tests -c Release`, the
monitors left out as usual). That is stage 2's target. (The 186 counted before was the written `[Fact]`s and `[Theory]`s; theories run
once per case.)

### What fits well

- **The sizes match.** A radius 30 planet has 136,759 level 3 hexes. The owner's Aethelgard map has 160,000 tiles.
- **The land types nearly match** (lowland, hill, highland, mountain, peak, swamp, sand...), as do rivers, lakes, coasts, forest and ore.
- **The sim already expects the land to change under it:** it clears forests itself. Painting land can use the same route.

### What doesn't, and what the plan does about it

1. **It thinks in squares.** Distances, neighbours, "everything within 3 tiles" and walking in a line are written out by hand in about
   20 files, with 4 neighbours and edges to the map. The planet has 6 neighbours and no edges. (Stages 2 and 3)
2. **It needs the .NET version of Godot.** Done in stage 1: the game now runs on Godot .NET 4.6.3, with its planet from
   `HexZoom.Core`, so the simulation's C# can run inside it.
3. **It gets slow.** Aethelgard on this PC: a year takes 0.03 s at first, 0.8 s at year 100 and 11 s at year 150 (28,000 people, 91 settlements;
   5.5 minutes in all). The slowest single day took 0.87 s. Run in step with the drawing, as the old game does, the planet would
   freeze at every such day. (Stage 4)
4. **It can't be saved.** "Save Simulation" only writes a summary, so closing the game loses the history. (Stage 6)
5. **It wants things the planet doesn't have yet:** a homeland for each race, woods with an amount of timber, game to hunt. Ore and rare
   stones are also scarcer: 2 % of land hexes have ore, against 6 % on Aethelgard. (Stage 3)
6. **Its own roadmap is half way.** Resources is at phase 2 of 7, wealth isn't finished, there is no war. It comes over as it is; that
   work carries on once it plays here. (Stage 9)

## How it will work

- **One sim tile is one level 3 hex.** Level 4 would be 957,000 tiles, so races would take centuries to meet. Level 4 is for
  *showing* a place: a level 3 hex opens into 7, so a town can have its centre, fields, woods and mine on different ones. Levels 1-2 sum up.
- **One program.** The sim runs inside the game, on its own thread. Nothing on screen waits for it: it hands over a fresh picture of
  the world (who owns what, where towns, roads and travellers are) after each day.
- **The `hexzoom` command can run history too**, with no window: `hexzoom history --years 150` prints what happened and draws it. Every
  balance check is done that way, on several seeds.
- **The land decides.** Homelands, woods and game come from the climate, rivers and mountains already there, not stamped on.
- **The sim is a guest.** `HexZoom.Core` stays free of packages and knows nothing of races. The sim reads the planet through one small
  bridge project.

## The stages

Each is its own branch, shown to the owner before it goes to `main`. Sizes: S about a session, M a few, L many.

### Stage 0: close what's open (S) - done 2026-12-11, branch `god-0-groundwork`
- `docs/GOD_BUILD_RULES.md`: the standing rules for every later session. `docs/DECISIONS.md`: what was chosen and how to change it.
- The questions below: the suggestions taken (nothing pushed; one game; radius 30 in `..\HexZoomWorld\god-world.json`, with
  `world.json` left as it is).
- `river-directions` is in `god-simulator` but still waits for the owner's look, so `main` is unchanged.
- A baseline of the tests before anything moves: `docs/DECISIONS.md`, "Baseline".

### Stage 1: one engine (M)
*You see: the same game, loading in about a second or two instead of eleven.*
**Done 2026-12-12, branch `god-1-one-engine`:** the game runs on Godot .NET with the C# planet (half a second at radius 30). Old
and new were identical hex by hex on the 7 parity worlds; then the GDScript copy was deleted, and fingerprints of those worlds
took `parity.py`'s place. Painting is quicker than before. See `docs/DECISIONS.md`.
- Move the game to Godot .NET (`C:\Tools\Godot-dotnet\Godot_v4.6.3-stable_mono_win64`). `Play.cmd` lives outside this repo, in
  `..\HexZoomWorld\`, and starts whatever `godot` is on the PATH (the standard build); it and the launcher must point at the .NET one.
- Let the game use the C# planet. It is far quicker than the GDScript copy (about 10 s), but how quick isn't settled: this plan said
  0.3 s, `dotnet/README.md` says about a second for radius 30. Measure both at the start of the stage. That copy
  (`world_map.gd`, and the terrain rules in `hex_world.gd`) and the double work of keeping both the same can then go.
- When it goes, update what describes it: `CLAUDE.md` (the generator kept in both, `parity.py`, `STANDS`), `HANDOFF.md` section 7 rule 1
  and sections 2, 4, 5 and 8, and rule 11 of `docs/GOD_BUILD_RULES.md`.
- **Done when:** for the 7 parity worlds the game shows exactly the same hexes before the old copy is deleted, painting is as quick as now, and `drive.gd` passes.

### Stage 2: bring the simulation in, still on squares (M)
*You see: nothing new. This is the stage that makes the rest safe.*
**Done 2026-12-12, branch `god-2-simulation-in` (merged into `god-simulator`):** `sim/` with its history (116 commits), one solution
(`dotnet/HexZoom.Net.sln`), every bit of square maths behind one grid (`sim/Core/Grid`, `race.Grid`, guarded by `GridUseTests`),
218 sim tests + 49 HexZoom tests passing, all 4 reference histories (`sim/reference`, `compare.ps1`) byte identical, speed unchanged.
See `docs/DECISIONS.md` 16-23.
- Copy in `Core`, `Races`, `Tests` and the docs, with their git history, as `sim/`.
- Put every bit of square-grid maths behind one **grid**: how far, which neighbours, everything within reach, the next step towards,
  which compass direction. The first grid is the old square one.
- **Done when:** all the tests pass (200 for the sim, measured on `8998d86` at the start of the stage, plus HexZoom's own 49), and a 150-year history is the same to the last byte as before the move (the old project's own test for
  "nothing changed").

### Stage 3: the planet as their world (L)
**Done 2026-12-12, branch `god-3-planet-world` (merged into `god-simulator`):** the hex grid and the bridge (`sim/Planet/`: `HexGrid`, `PlanetWorld`), land, rivers, wood,
game, fish, ore and stones, names, homelands, `hexzoom history`, and the balance (`PlanetTuning.cs`). On six radius 30 planets at year 150: 0 extinctions (Aethelgard 1),
25.7-35.3k people (28.3k), 102-127 settlements (91); 49 HexZoom + 261 sim tests pass, the 4 square histories are byte identical. See `docs/DECISIONS.md` 24-43 and
`docs/PLANET_BALANCE.md` (tables and a picture per planet in `docs/planet-balance/`).
*You see: a picture of your planet after 150 years, with settlements, roads and borders on it.*
- The **hex grid**: 6 neighbours, wrapping all the way round. Tests that a walk round the planet comes home.
- **Land:** each level 3 hex becomes a tile. Forest and jungle become ground of the right height with trees on it; ice and tundra
  become snow; your painted land counts.
- **Woods, game and fish** by rain and warmth. Iron, copper, tin and coal are ore; gold, silver, gems, marble and salt are rare stones. Oil waits.
- **Homelands:** the land is shared out from good starting places, with borders falling on mountains, big rivers and coasts. None on the ice.
- `hexzoom history`.
- **Balance:** 3 steps reach 36 hexes, not 24 squares, so every town feeds more people; ore is scarcer. Measured on 6 planets beside
  Aethelgard's figures, then tuned in as few numbers as possible.
- **Done when:** on 6 seeds at year 150 no more races die out than on Aethelgard, people and settlements are in the same range, and the pictures look sensible to the owner.

### Stage 4: watch it happen (L) - the first playable version: DONE
**First part done 2026-12-12, branch `god-4-watch-it-happen`:** the simulation runs inside the game on its own thread (`sim/Planet/LiveSim.cs`, `godot/SimHost.cs`): a clock (Pause, Slow, Normal, Fast, Max; Space and 1-4), year and season, New history with a seed, progress, errors in the game, a clean stop, finished snapshots (date, owners, settlements, roads, travellers, race totals, events). Its history is byte for byte `hexzoom history`'s at every speed and after many pauses (`godot/tests/live.gd`, `LiveSimTests`). See `docs/DECISIONS.md` 44-51.
**Second part done 2026-12-12:** the history is drawn on the map: race tint and borders from level 1, settlements in 5 sizes from level 2, roads and bridges on levels 2 and 3, layer switches (F1-F4), settlement pictures drawn by script. Smooth at year 150. See `docs/DECISIONS.md` 52-58.
**Done 2026-12-12:** a click on a hex says whose it is, its land and climate, what's left on it, its forest, who works there and its settlement (levels 1 and 2 list the settlements inside); a totals bar; help. The map stays smooth at year 150 and the history played is byte for byte `hexzoom history`'s (`godot/tests/play150.gd`). See `docs/DECISIONS.md` 59-62.
*You see: press play, and camps appear, grow into cities, and roads join them, at every level.*
- The sim on its own thread. A clock: pause, slow, normal, fast. When history gets heavy the years pass more slowly, but the planet still turns smoothly.
- Settlements in 5 sizes, race colours and borders, roads that bend like the rivers do, and bridges. Borders show from level 1, settlements from level 2.
- New pictures to match the calm map art (PixelLab, shown to the owner first). Settlements stand clear of the river in their hex.
- Click a hex: whose it is, what's left on the land, why the town was founded.
- **Done when:** the map stays smooth at year 150, and the history on screen is the same as `hexzoom history` gives for that seed.

### Stage 5: meet the people (M) - DONE
*You see: the Races, Technology and People panels from the old game, over the planet.*
**Panels done 2026-12-12, branch `god-5-meet-the-people`:** Races, Technology (with Buildings) and People over the planet (`godot/panels/`, `sim/Planet/PanelViews.cs` and `PanelReader.cs`). See `docs/DECISIONS.md` 63-68. 
**Events and names done 2026-12-12:** the event feed with filters, pop-ups and pause-on-kind, the History view, and names of races and settlements on the map. See `docs/DECISIONS.md` 69-73.
- Those three panels, restyled to fit, and a feed of events (founded, plague, first contact, famine) that flies you to the place when clicked.
- Names on the map for towns and races. The owner's own named places stay.

### Stage 6: save and load (M-L)
*You see: close the game, open it tomorrow, carry on.*
- Everything kept beside the world file: people, families, stores, technology, roads, scouts' maps and the dice.
- **Done when:** saving at year 100, loading and running to 150 gives exactly the same history as never stopping.
- **The format is done** (branch `god-6-save-and-load`, `docs/DECISIONS.md` 75-79), from the command line. The game's save and load menus are not built.
- It comes before the god powers because those make a world worth keeping.

### Stage 7: be a god (L; designed with the owner first)
*You see: the world answer you.*
- Painting already changes the land. Now it reaches the people: raise a mountain and roads and fields on it are lost; plant a forest and it can be felled.
- Powers to choose from: rain, drought, a blessing on a harvest, a plague or a cure, a volcano, a flood, guiding scouts, speaking to one person.
- To settle together: are powers free, or does belief pay for them? Do people notice, and worship?

### Stage 8: life close up (L)
*You see: level 4 comes alive.*
- A town spreads over its 7 small hexes as it grows: houses, fields, felled woods, a mine, a harbour.
- Travellers on the map: settlers, porters, market carriers, scouts, ships. The sim already knows where every person is.

### Stage 9: on with the god simulator's own list
In the old project's order, now on the planet: ore that runs out (resources phase 3), animals, the farming year, tired soil, ruins, barter then coins, war.
New here, because the planet has real climate: farming by warmth and rain, so deserts, jungles and tundra feed people differently.
Its slow parts too (the daily death rolls take 40-50 % of a late run).

## What could go wrong

| Risk | What guards against it |
|---|---|
| The square-to-hex change breaks something quietly | Stage 2 changes no behaviour and proves it byte for byte; hexes only come after |
| Races boom or die on the planet | Measured on 6 seeds without a window before any drawing is done |
| Late history is too slow to enjoy | Its own thread in stage 4; speeding it up is in stage 9 and can be moved forward |
| The panels read people while the sim is changing them | Panels only ever see the picture handed over between days |
| Settlements, roads, rivers and resources crowd a hex | Pictures of the real map shown to the owner in stage 4 before it's finished |

## Questions for the owner

Settled in stage 0 by taking each suggestion, except that Hex Zoom's visibility is the owner's to change on GitHub: until then nothing
is pushed. Details and how to change each: `docs/DECISIONS.md`.

1. **The code's home.** God Simulator Rebuilt is **private** on GitHub and Hex Zoom is **public**, so pushing this would publish the
   simulation. *Suggested: make Hex Zoom private.* Nothing with simulation code in it is pushed until this is answered.
2. **One game from now on?** *Suggested: yes.* The simulation lives and grows here, and the old project stays as it is, for reference. Keeping both
   going would mean making every change twice.
3. **Which planet?** The owner's `world.json` is radius 20, with half the land of radius 30 and only 3 big landmasses. *Suggested: radius 30* (a backup is
   kept, names and edits carry over), for about 13 races like Aethelgard. The radius 30 map is a different-looking planet.
