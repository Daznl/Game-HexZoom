# Handoff: Hex Zoom. "Real world" plan: L7 is built, untested; next is its merge, then the land tests

**Written:** 2026-12-17 by Claude (Sonnet 5.5). **Repo:** `C:\Users\danie\Desktop\Gamemaker\HexZoom` (Windows; GitHub `Daznl/HexZoom`,
**public**). You need no memory beyond this file and the ones it names. (Earlier: `.agenthub/handoff-l6.md`, `-l5`, `-l4`, `-l3`,
`-d1`, `-l2`, `-l1`, `-r0`, `-alive1`.)

## Rules
- **`docs/GOD_BUILD_RULES.md` applies:** work without asking questions, log choices in `docs/DECISIONS.md` (next number **182**),
  commit by file name, never change `..\HexZoomWorld\world.json`, no paid art, God Simulator Rebuilt is read-only.
- **Push nothing. Never touch `main`.** (The global rule about pushing finished stages to `main` doesn't apply: the sim is private.)
- **Stays uncommitted, don't discard:** the modified `godot/art/*.png.import`, `.agenthub/`, `TODO.md`, `orchestration/`.
  Untracked `godot/**/*.uid` files are Godot's own.
- AgentHub sessions: no question box. Put a decision in the reply with options and a recommendation, and end the turn.
- Anything that could open a window goes through `tools\hidden.ps1`.
- `sim/Races/Diagnostics/` is git-ignored: `git add -f` there, or the whole `git add` fails.

Then read `CLAUDE.md`, the top of `HANDOFF.md` with all of **"Land checks to do"**, `docs/REAL_WORLD_PLAN.md`,
`docs/REAL_WORLD_TARGETS.md`, `docs/REAL_WORLD_BASELINE.md`, `docs/DECISIONS.md` 106-181.

## State
- Branch `real-7-other-land`, two commits on `real-world` (`6d62649`):
  - `0be748c`: fishing camps, logging camps, mines, quarries, orchards and drying racks are `Site` land (built, costed, staffed,
    neglected, ruined). Each forest, ore, stone and water tile keeps one job by hand. Ore and rare stone only out of seams (seams
    10x bigger). Mine shafts cost more as they deepen; orchards bear after 6 years; racks add storage. The picture reads the sites.
  - `d5d1ed4`: orchards, drying racks and unkept logging and fishing camps are drawn. A use is 4 bits (fourth in the alpha of the
    folk texture's uses part, `use_at` in `works.gdshaderinc`).
- **Tests:** both solutions build (0 errors); one hidden game start on a world copy (Vulkan) showed no `SHADER ERROR`. **Nothing
  else run or tested; no history; the new drawing has never been seen.**
- **`sim/Tests/state_fields.txt` was edited by hand** (again, as in L1-L6).

## Decisions (`docs/DECISIONS.md` 169-181)
169 six new site kinds and their costs; 170 first place by hand (wood 0.6, ore and stone 0.5 of the old yield); 171 seams only,
10x; 172 shaft depth; 173 orchards from surplus, one per 40 people; 174 when camps, mines and quarries are wanted; 175 drying
racks; 176 floods hit fishing camps, clearing removes logging camps; 177 picture from sites; 178 built untested; 179 four-bit use;
180 shapes; 181 every kind gets its first small hex before any gets a second.

**Limit:** a level 3 hex has seven small hexes and the settlement takes some, so with nine kinds of land the later ones may not
show (order: fields, pasture, camps, fishing, mine, quarry, logging, orchard, racks). The tile inspector lists all of them.

## Next tasks, in order
1. **This stage's commit:** the documents are uncommitted: `HANDOFF.md`, `CLAUDE.md`, `sim/docs/BUILDINGS.md`,
   `sim/docs/RESOURCES_PLAN.md`. The code is committed.
2. **Merge `real-7-other-land` into `real-world`** (a fast-forward). Push nothing.
3. **Next stage, the quick tests of the land section,** on branch `real-land-checks` cut from `real-world`: write and run the land
   tests collected under "Land checks to do" in `HANDOFF.md` (L1 to L7).
   - Start with `StateGuardTests` (if it fails: `$env:HEXZOOM_WRITE_STATE_FIELDS = 1`), then `LedgerTests`.
   - L7 changed jobs per tile, wood yields and seam sizes, so expect older tests to need a look. 3 `Climate_zones` failures are
     known (decision 100); `compare.ps1` fails until new references are frozen (decision 101).
   - **`realism.ps1` columns still missing:** L3 fallow share and exhausted tiles; L4 herd growth, herders' food share, worst
     winter; L5 slots in each state at years 50, 100, 150; L6 how often each shock fired and famines against before; L7 how many
     of each camp, mine, quarry, orchard and rack, and seams worked out. Their acceptance checks need them.
4. **After that, the towns section** (package S1 on). Don't start it before.

## Main doubts (more in `HANDOFF.md`)
- Less wood early (by hand, and camps wait for autumn), so houses may stall; founding bands may starve (L1-L6 doubts stand).
- Mines and orchards may rarely be built; ore is slower than before.
- `.agenthub/l7-design.md` is a leftover design note, superseded by this file and the decisions.
