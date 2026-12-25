# Handoff: Hex Zoom. "Real world" plan: R0 (the measuring stick) is built; next is its merge, then package L1

**Written:** 2026-12-17 by Claude (Sonnet 5.5). **Repo:** `C:\Users\danie\Desktop\Gamemaker\HexZoom` (Windows; GitHub `Daznl/HexZoom`, **public**).
You need no memory beyond this file and the ones it names. (The earlier handoff is `.agenthub/handoff-alive1.md`.)

## Rules
- **`docs/GOD_BUILD_RULES.md` applies:** work without asking questions, log choices in `docs/DECISIONS.md` (next number: 106), commit by
  file name, never change `..\HexZoomWorld\world.json`, no paid art, God Simulator Rebuilt is read-only.
- **Push nothing. Don't touch `main`.** (The global rule about pushing finished stages to `main` does not apply: the sim is private.)
- **Leave uncommitted, and don't discard:** the 48 modified `godot/art/*.png.import` files, and `.agenthub/`, `TODO.md`, `orchestration/`.
  About 25 untracked `godot/**/*.uid` files are Godot's own; leave them too.
- AgentHub sessions: don't use the question box. Put a decision in the reply with options and a recommendation, and end the turn.
- Tests must not open windows (`tools\hidden.ps1`). Match checks to the change; long runs only before a merge.

Then read `CLAUDE.md`, the top of `HANDOFF.md`, `docs/REAL_WORLD_PLAN.md` sections 0-3, 9, 10 and the package in hand,
`docs/REAL_WORLD_TARGETS.md`, `docs/REAL_WORLD_BASELINE.md`, `docs/DECISIONS.md` 101-105.

## Where things stand
- Branches, all local: `alive-3-built-land` (`a955b34`) -> `real-world` (same commit; the integration branch) ->
  `real-0-measuring-stick` (`c36b8c6`, checked out).
- `c36b8c6` holds the `HANDOFF.md` and `CLAUDE.md` updates, on top of R0 (`418ca41`). Nothing of R0 is left uncommitted.
- A sketch of L1 that was in the working tree was discarded, as the plan says. It is saved as
  `..\HexZoomWorld\L1-sketch-2026-12-17.patch`. The plan says don't merge it.

## What R0 built (commit `418ca41`; reads only, no sim change)
- `sim/reference/realism.ps1`: seeds side by side on a copy of `god-world.json`, writes `realism-<label>.md` (the section 2 figures at years
  25/50/100/150, mean and per seed). Default output `..\HexZoomWorld\realism\<label>\`; about 6 minutes for 5 seeds, 150 years.
  `-Label l1 -Seeds 1,2,3,4,5 -Years 150 -World FILE -Out DIR -NoBuild -NoRun`.
- `sim/Races/Diagnostics/RealismRecorder.cs`, on with `hexzoom history --realism yes`: `realism.csv`, `realism-towns.csv`.
  **`sim/.gitignore` ignores `diagnostics/`**: a new file in that folder needs `git add -f`.
- `godot/tests/work_shots.gd`: `--year 5,15,40,100` (from saves made first with `hexzoom history --save-at`; see its header),
  `--picture-set towns`, `--id ID`. **Syntax check only: no pictures have been taken with these.**
- `docs/REAL_WORLD_TARGETS.md` (the owner's to edit), `docs/REAL_WORLD_BASELINE.md`.

## Test status (2026-12-17)
| Check | Result |
|---|---|
| `realism.ps1`, 5 seeds, 150 years, twice | runs end to end; table and 20 CSV files identical between runs |
| Recorder on against the untouched base program (planet, seed 1) | three timeline files identical |
| `sim\reference\compare.ps1` | **fails, and failed the same on the untouched base:** all 12 files differ from the references |
| `compare.ps1` output, base against R0 | all 12 files identical to each other |
| `dotnet test`, `resume.ps1`, `fingerprints.gd`, `drive.gd`, pictures | **not run in R0** |

**Why `compare.ps1` fails:** its references were made from God Simulator Rebuilt (`8998d86`) and were not remade when land became something
built (decision 101, `50154ab`), which changes every history. The plan's R0 acceptance ("passes on the base") assumed otherwise. To prove a
change left histories alone until new references are frozen: run `compare.ps1 -Keep` in a scratch `git clone` of the earlier commit and in
the repo, and compare the two output folders byte for byte.

## Baseline (mean of 5 seeds; full tables in `docs/REAL_WORLD_BASELINE.md`)
Year 150: 16,135 people, 56 settlements, 0.4 races extinct. Furthest from target: urban share 97.7% (under 15-25%), urban births per
death 1.63 (under 1), settlement growth 3.7% a year at years 50-100 (1.5-2%), food workers 72-86% (60-80 / 50-70%).
Not measurable yet: fallow share, herd growth, time to first harvest, abandonment to scrub and forest.

## Decisions (`docs/DECISIONS.md` 102-105)
- **102:** the figures are a recorder of their own, not columns in `TimelineRecorder`, so timeline files and the save format don't change.
- **103:** how each figure is worked out (food workers over jobs held; growth as the median 20-year rate from year 30; urban = tier 3+).
- **104:** the base is `a955b34` (`a1f86a2`'s code). Its founding land is narrow, though the plan calls it "wide".
- **105:** `work_shots.gd --year` reads saves made beforehand; the towns set is the oldest, the youngest and the one most unlike both.

## Next tasks, in order
1. **Finish this stage:** merge into `real-world`:
   `git switch real-world; git merge --ff-only real-0-measuring-stick`. No push.
2. **Package L1, land as buildings** (`docs/REAL_WORLD_PLAN.md`), on `real-1-land-buildings` cut from `real-world`. Build it exactly as
   written; report the realism table (`-Label l1`) and the pictures. Cautions:
   - L1's acceptance says **no extinctions** and mean people within 25% of the baseline. The baseline itself loses 0.4 races a seed
     (seeds 1 and 4). The plan's 26,640 and 21,155 are from the older, wider founding land: judge against the baseline table.
   - L1 changes histories: rewrite `sim/Tests/state_fields.txt`, pass `resume.ps1`, freeze new references at the end (this also repairs
     `compare.ps1`).
   - The plan's section 10 item 1 (builders or farmers raise land) has its suggested answer, builders, unless the owner says otherwise.

## Open, to raise with the owner
- Food workers come out above the band, where the plan expected too many non-farmers: check this before S2.
- The 3 `Climate_zones...` test failures (a generator matter; decision 100) and why settlements are founded later than before.
