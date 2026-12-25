# Handoff: Hex Zoom. "Real world" plan: D1 (drawing built land) is built, unseen; next is its merge, then package L3

**Written:** 2026-12-17 by Claude (Sonnet 5.5). **Repo:** `C:\Users\danie\Desktop\Gamemaker\HexZoom` (Windows; GitHub `Daznl/HexZoom`, **public**).
You need no memory beyond this file and the ones it names. (Earlier handoffs: `.agenthub/handoff-l2.md`, `handoff-l1.md`, `handoff-r0.md`,
`handoff-alive1.md`.)

## Rules
- **`docs/GOD_BUILD_RULES.md` applies:** work without asking questions, log choices in `docs/DECISIONS.md` (next number: **130**), commit by
  file name, never change `..\HexZoomWorld\world.json`, no paid art, God Simulator Rebuilt is read-only.
- **Push nothing. Don't touch `main`.** (The global rule about pushing finished stages to `main` does not apply: the sim is private.)
- **Leave uncommitted, and don't discard:** the modified `godot/art/*.png.import` files, `.agenthub/`, `TODO.md`, `orchestration/`.
  Untracked `godot/**/*.uid` files are Godot's own; leave them too.
- **Testing of the land packages is deferred** (owner's instruction for L1, L2 and D1). What must be tested, and what is unsure, is
  collected under **"Land checks to do"** in `HANDOFF.md`. Add later packages' checks to that list. For L3 follow its own brief; the
  plan's text asks for tests, so if the brief is silent, keep deferring and say so.
- AgentHub sessions: don't use the question box. Put a decision in the reply with options and a recommendation, and end the turn.
- If anything is run that could open a window, use `tools\hidden.ps1`.

Then read `CLAUDE.md`, the top of `HANDOFF.md` (with "Land checks to do"), `docs/REAL_WORLD_PLAN.md` sections 0-3, 9 and package L3,
`docs/DECISIONS.md` 106-129.

## Where things stand
- Branches, all local: `real-world` (`dd1e1b6`, the integration branch: R0, L1, L2) -> `real-d1-built-land-picture` (checked out,
  `3896a08` = D1).
- This stage's documents (`HANDOFF.md`'s "START HERE" after D1) are **written, not yet committed**.

## What D1 built (commit `3896a08`; display only, no simulation state changed)
- **From the sites:** `LiveSim.ReadWorked` reads every tile's `LandStocks` sites (`Peak` > 0), worked or not. Logging, mines, quarries
  and fishing have no sites and still follow the workers.
- **One slot, one small hex** (`FolkMap.Deal`, `FolkMap.Homes`): the hex's seven have a fixed order; fields own 3 places, pasture 2,
  camps 2. `FolkMap.Share` gives what is left to the workers' uses.
- **Folk texture has a fourth part of rows:** 3 bits of `LandState` a small hex, 2 bits of soil band a level 3 hex. The shader finds the
  parts by `textureSize(folk, 0).y / 4` (`works.gdshaderinc` `part_bits`, `towns.gdshaderinc` `town_bits`).
- **States drawn:** `Standing`, `Sown`, `Fallow`, `Neglected`, `Scrub`, `YoungForest`, `Ruin` (value 7 is spare). Ground in
  `works.gdshaderinc` (`let_go`) and `farms.gdshaderinc` (`draw_field`); parts in groups (`neglected_part`, `ruin_part`); scrub and
  young forest reuse the tree loop in `hex_map.gdshader` `stands_on`.
- The sim gives only `Standing`, `Sown` (a new field with `Maturity` 0) and `Ruin` (slots between `Capacity` and `Peak`).

## Test status
| Check | Result |
|---|---|
| `dotnet build dotnet/HexZoom.Net.sln -c Release` | 0 errors |
| `dotnet build godot/HexZoomGame.sln` | 0 errors |
| One hidden start of the game on a copy of `god-world.json` | no `SHADER ERROR`, no exception |
| A history run, pictures, frame times, `dotnet test`, `live.gd`, `drive.gd`, `resume.ps1` | **nothing run** |

**The new picture has never been seen, and `FolkMap.Deal` has never run** (no history was started).

## Decisions (`docs/DECISIONS.md` 124-129)
- **124:** one slot one small hex in a place of its own; slots beyond a kind's places or built over take what is free and may move;
  slots past seven aren't drawn.
- **125:** every tile's sites are drawn, abandoned too; a field is a gatherers' camp if the hex's owner doesn't farm, a farm if unowned.
- **126:** lost slots are drawn as ruins until rebuilt.
- **127:** a new field with no crop yet is drawn ploughed and sown; land under construction (`Raising`) isn't drawn.
- **128:** the folk texture's state and soil band; band written as 0 (not told) until L3; fallow drawn for fields only.
- **129:** built without testing.

## Limits
- "The same slot takes the same small hex" holds only within a kind's own places (decision 124).
- Fallow pasture and camps look the same as standing ones.
- Trees on a tile cleared for a plot still stand on its other small hexes.
- Ruins never go away until rebuilt, so L1's decay may leave many.
- A saved history from before L1 is refused, so `..\HexZoomWorld\test-histories\god-y130` needs making again before pictures.

## What L3 and L5 must feed the picture (both in `sim/Planet/LiveSim.cs`)
- **Slot states:** `SlotStates(Site, TimeCounter)` returns one `LandState` a slot, indexed as `Job.SiteSlot` is. Today it can only be
  called per site, so pass it whatever it needs (stock, tile).
  - **L3:** `Fallow` for each resting field slot: the **same slots** whose jobs L3 closes.
  - **L5:** `Neglected`, `Scrub`, `YoungForest` from its timers. When a site goes wild, reset `Peak`, or its slots keep showing as
    ruins (and decide then what still counts as `Ruin`, which L5's state list doesn't have).
- **Soil band (L3):** the last argument of `new Worked(...)` in `ReadWorked`, now `0`: 1 tired, 2 middling, 3 rich, from
  `TileStock.Soil`. It is one band for all a tile's fields.
- The picture is remade monthly, and the signature in `Publish` already covers states and band. A new state needs `LandState`
  (`FolkMap.cs`), the constants in `farms.gdshaderinc` and drawing in `works.gdshaderinc`; numbers from `Neglected` up mean "let go" to
  the shader.

## Next tasks, in order
1. **This stage's commit:** `HANDOFF.md` (by file name; `.agenthub/` stays uncommitted).
2. **Merge `real-d1-built-land-picture` into `real-world`** (a fast-forward).
3. **Package L3, soil and fallow** (`docs/REAL_WORLD_PLAN.md`), on `real-3-soil-and-fallow` cut from `real-world`.
   - It changes the simulation: `sim/Tests/state_fields.txt`, `resume.ps1`, and `compare.ps1` still fails (decision 101).
   - Check `Sites.Month`: a resting slot has nobody on it and must not count as neglected, or L1's decay removes it after 36 months.
   - Dung uses the pasture's `Capacity` until L4 has herds.

## Open, to raise with the owner
- When the deferred land testing is to be run. D1's picture has not been looked at at all.
- L2's main risks: woodland bands may never clear a field; small bands may never fill a store past half; camps may rarely be built;
  whether a founding band survives two years on wild food is unchecked.
- From R0: food workers above the band (check before S2); the 3 `Climate_zones...` test failures (decision 100).
