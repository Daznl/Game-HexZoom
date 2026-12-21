# Handoff: Hex Zoom. Land section tested and growth tuned; next is its merge, then the towns (S1)

**Written:** 2026-12-18 by Claude (Sonnet 5.5). **Repo:** `C:\Users\danie\Desktop\Gamemaker\HexZoom` (Windows; GitHub `Daznl/HexZoom`,
**public**). You need no memory beyond this file and the ones it names. (Earlier: `.agenthub/handoff-l7.md` and older.)

## Rules
- **`docs/GOD_BUILD_RULES.md` applies:** work without asking questions, log choices in `docs/DECISIONS.md` (next number **187**),
  commit by file name, never change `..\HexZoomWorld\world.json`, no paid art, God Simulator Rebuilt is read-only.
- **Push nothing. Never touch `main`.** (The global rule about pushing finished stages to `main` doesn't apply: the sim is private.)
- **Stays uncommitted, don't discard:** the modified `godot/art/*.png.import`, `.agenthub/`, `TODO.md`, `orchestration/`.
  Untracked `godot/**/*.uid` files are Godot's own.
- AgentHub sessions: no question box. Put a decision in the reply with options and a recommendation, and end the turn.
- Anything that could open a window goes through `tools\hidden.ps1`.
- `sim/Races/Diagnostics/` is git-ignored: `git add -f` there, or the whole `git add` fails.

Then read `CLAUDE.md`, the top of `HANDOFF.md` with "Land checks to do", `docs/REAL_WORLD_PLAN.md` (sections 0-3 and package S1),
`docs/REAL_WORLD_TARGETS.md`, `docs/REAL_WORLD_BASELINE.md`, `docs/DECISIONS.md` 182-186.

## Done on `real-land-checks` (on `real-world` at `6ea4422`)
- `727b59a`: land tests for L1-L7 and D1 (`LandBuildingTests`, `SoilAndDecayTests`, `HerdTests`, `ShockTests`, `LandPictureTests`,
  `LandFixture`); `state_fields.txt` rewritten by the test.
- `c7b2412`: founding-land fix. Plots were laid at world setup and were scrub when the race arrived; now laid on arrival.
- `fee8d94`: documents for the above.
- `b38b3da`: growth tuning (surplus 3 months in 12 with a quarter-full store; land opening three times faster; a full store no
  longer lowers the food target from 1.25) and the wood fix (felled wood a clearing settlement can't use is burnt; stores were 6M).
- `8ea4d0f`: two old `LandTests` updated to what replaced the old behaviour (decision 118; L7's unbuilt camp places, 170 and 174).

## Test status
- After `b38b3da`, the land tests, `StateGuardTests`, `LedgerTests`, `GridUseTests`, `LandTests` and `JobTests`: 77 run, 75 passed,
  the 2 failures being the two `LandTests` above.
- After `8ea4d0f` (tests and documents only): `LandTests` 8 of 8. The others were not rerun.
- **Not run:** full `dotnet test`, five seeds, pictures, frame times, `resume.ps1`, `compare.ps1`. They run **once, after the towns
  are built**. (3 `Climate_zones` failures are known; `compare.ps1` fails until new references are frozen.)

## Decisions 182-186
- 182 founding plots are laid when the band arrives.
- 183 the land checks changed no balance numbers (that was before 184).
- 184 land growth loosened on the owner's word (the values above).
- 185 surplus wood from clearing is burnt (`Forests.WoodKept`).
- 186 forest is still cleared while open ground is unploughed: stopping it gave four extinctions against one.

## Seed 1, 150 years (one seed, noisy)
| Year | 25 | 50 | 100 | 150 |
|---|---|---|---|---|
| Now | 108 | 284 | 1,386 | 4,392 |
| Baseline, seed 1 | 102 | 350 | 3,015 | 14,089 |

At year 150: 25 settlements, 17 of tier 3 or more, largest 443, median settlement growth 1.8% a year, no extinctions. (Five-seed
baseline mean 16,135.) Nearer the baseline likely needs more settlements, not faster growth in each.

## Next tasks, in order
1. ~~This stage's commit~~ done: `ad0e260` (the documents). Nothing of this stage is uncommitted.
2. ~~Merge `real-land-checks` into `real-world`~~ done: fast-forward, `real-world` is at `ad0e260`.
3. **The towns section,** starting with **package S1** of `docs/REAL_WORLD_PLAN.md` (size from the food hinterland; tiers become
   labels) on branch `real-s1-hinterland` cut from `real-world`.
4. After the towns are built: the long checks above, once, and the rest of "Land checks to do" (`realism.ps1` columns for L3-L7).
