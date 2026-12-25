# Handoff: Hex Zoom. Stage 1 of "a lived-in world" (working regions) is built; next is the merge, then stage 2

**Written:** 2026-12-14 by Claude (Sonnet 5.5). **Repo:** `C:\Users\danie\Desktop\Gamemaker\HexZoom` (Windows; GitHub `Daznl/HexZoom`, **public**).
You need no memory beyond this file and the ones it names.

## Rules
- **Push nothing. Don't touch `main`.** (The global rule about pushing finished stages to `main` does not apply to this work: the sim is private.)
- `docs/GOD_BUILD_RULES.md` is binding: work without asking questions, log choices in `docs/DECISIONS.md`, commit by file name,
  `TODO.md` and `orchestration/` are not ours, never change `..\HexZoomWorld\world.json`, no paid art, God Simulator Rebuilt is read-only.
- Leave uncommitted: 48 modified `godot/art/*.png.import` files, and untracked `.agenthub/`, `TODO.md`, `orchestration/`. Don't discard them.
- AgentHub sessions: don't use the question box. Put a decision in the reply with options and a recommendation, and end the turn.
- Tests must not open visible windows (`tools\hidden.ps1`). Match checks to the change; long runs only before a merge.

Then read `CLAUDE.md`, the top of `HANDOFF.md`, `docs/ALIVE_PLAN.md`, `docs/DECISIONS.md` 97-100.

## Where things stand
- Branch `alive-1-working-regions`, made from `god-13-farms` (`5de407a`). Everything of ours is committed. Nothing pushed.
- The owner has **not yet given a verdict** on the stage 1 pictures.

## What stage 1 built (display only: no sim, land, resource or Core change)
Every level 4 hex the history uses shows one use: fields, camp / hunting ground, logging, mine, quarry, pasture, fishing ground.
Ground marks on levels 2 to 4; standing shapes on level 4. Under the Settlements switch.
- `sim/Planet/LiveSim.cs` `ReadWorked`: hands at each kind of work on every level 3 hex, monthly, reading only.
- `sim/Planet/FolkMap.cs` `Share`: gives the 7 small hexes to those uses, 3 bits each, in the second half of the folk texture.
- `godot/works.gdshaderinc` (marks and shapes), `godot/farms.gdshaderinc` (fields), `stands_on` in `godot/hex_map.gdshader`.
- `godot/tests/work_shots.gd` (pictures from a saved history), `godot/tests/live_frames.gd` (`--saved yes --at-level --tile --looks --size`).

## Decisions (`docs/DECISIONS.md` 98-100)
- Dense: a region with w workers fills min(7, 2w + 1) small hexes, at least one a kind.
- Camps include food gathered without farming or in woods, so they are nearly as common as fields (5,162 small hexes to 6,127).
  One full camp a region; the others are its hunting ground (a tent, racks, pegged hides).
- Fishing takes at most 3 small hexes a region. Logging is rare in the data (84 small hexes).
- Upper levels draw no summaries: each pixel reads the very small hex under it.
- **Shader shapes are a table of parts in groups, traced by one loop.** Calling `box`/`blob`/`cone` once a plank cost 5-11 ms on every
  view, even with the history off. Stage 2 must follow this.
- 3D shapes kept, not replaced by flat sprites, though level 4 is slower (below).
- Three old tests were out of date and changed (100).

## Test status (2026-12-14)
| Test | Result |
|---|---|
| `dotnet test`: sim | 305 of 305 pass |
| `dotnet test`: HexZoom | 48 of 51; **3 fail, as before stage 1:** `Climate_zones_sit_apart_on_land_and_the_land_is_like_the_Earths` seeds 7, 42, 99 |
| `godot/tests/fingerprints.gd` | passed |
| `godot/tests/play150.gd` | passed: history byte for byte the one the build of `5de407a` makes |
| `godot/tests/drive.gd`, `live.gd`, `resume.gd`, `sim\reference\*.ps1` | not run this stage |

The climate tests fail at `map.Zones.Count >= 5`: those worlds come out with fewer than five weather zones. Fixing that changes how
worlds are generated (and the owner's world), so raise it with the owner; don't loosen the test.

`drive.gd` was last reported on the preview world with old failures ("close: names", a race's line about scouting): see `HANDOFF.md`.

## Frame times (ms, full smoothing, biggest settlement tilted; before stage 1 -> now)
| View | 1600x900 | 2560x1400 |
|---|---|---|
| Level 3 | 8.4 -> 10.6 | 19.1 -> 24.0 |
| Level 4 | 14.3 -> 22.4 | 34.4 -> 53.5 |
| Level 4, heaviest (`--tile 89526`) | 17.6 -> 25.9 | 41.8 -> 60.0 |

The game halves its smoothing while frames are over 20 ms: at 2560x1400 level 4 now settles at 1 look a pixel (13.6 ms), before at 2.
`play150`'s frame times sat flat at 30.5 ms under the hidden window: looks capped, don't use them.

## Files outside the repo (`C:\Users\danie\Desktop\Gamemaker\HexZoomWorld`)
- `alive1-pictures\` 25 pictures of stage 1.
- `test-histories\god-y130\` `god-world.json` and a year-130 history (seed 1), read only. **Copy it, and make the copy writable, before a test.**
  The same save is in `god-world.histories`, so the game opens that world on it.

## How to run
```powershell
dotnet test dotnet\HexZoom.Net.sln -c Release          # ~20 min
dotnet build godot\HexZoomGame.sln
# one hidden game run (15 minute limit in the script; play150 took about 12). Read LOG, and search it for SHADER ERROR.
powershell -ExecutionPolicy Bypass -File tools\hidden.ps1 -Exe C:\Tools\Godot-dotnet\Godot_v4.6.3-stable_mono_win64\Godot_v4.6.3-stable_mono_win64_console.exe -Folder <repo>\godot -Arguments "--path . --log-file LOG -s tests/work_shots.gd -- --world COPY\god-world.json --out DIR"
#   frame times: -s tests/live_frames.gd -- --world COPY\god-world.json --saved yes --look big --uncapped yes --size 1600x900 --at-level 4 --out DIR
#   play150: REF = hexzoom history --world COPY\god-world.json --seed 1 --years 150 --pictures no --out REF (~6 min), COPY without .histories
#            then -s tests/play150.gd -- --world COPY\god-world.json --ref REF --out DIR
& C:\Tools\Godot-dotnet\Godot_v4.6.3-stable_mono_win64\Godot_v4.6.3-stable_mono_win64_console.exe --headless --path godot -s tests/fingerprints.gd
```
To prove a change left histories alone, make REF with a build of the earlier commit (a scratch `git clone`; copy `godot/art` and
`godot/.godot` into it if the game is to run there, as some art isn't in git).

## Next tasks, in order
1. **Merge `alive-1-working-regions` into the local branch `god-simulator`.** It fast-forwards (`god-simulator` is at `731bb7c`):
   `git switch god-simulator; git merge --ff-only alive-1-working-regions`. No push.
   It brings everything stacked since `731bb7c` (bigger worlds, plate history, level 4 scenery, animals, waves, fish, farms, stage 1),
   several of which `HANDOFF.md` lists as waiting on the owner's verdict. The owner asked for this merge; say in the reply what it carried.
2. **Stage 2 of `docs/ALIVE_PLAN.md`: settlements**, on a new branch from `god-simulator` (e.g. `alive-2-settlements`). Five tiers, from a
   camp of tents to a walled great city spread over up to seven small hexes, only the landmarks that matter (walls, market, temple,
   castle, mill), roofs in the race's colour. Display only; pictures for the owner to judge. Starting points and cautions:
   - Today a settlement is a flat picture: `settlement` in `hex_map.gdshader`; tier and spot in `FolkMap`'s first half.
   - `Share` gives the town's small hex no use (`town`); a bigger city must keep its other hexes free of work the same way.
   - What a town has built is on the sim's `Town`; reading it must not change the sim (some lookups create entries).
   - A level 3 hex's second-half bytes are full (R, G, B); A is free. Levels 1 and 2 rows are empty.
   - Add shapes as parts in groups (decision 99), and measure frame time: level 4 has little to spare at 2560x1400.
   - A new field fails `StateGuardTests`: follow its message, then rewrite `sim/Tests/state_fields.txt`.
3. Later stages of the plan: roads and bridges, docks and ships, trade on the move, wayside inns.

## Open, to raise with the owner
- Their verdict on the stage 1 pictures, and whether level 4's frame time is acceptable (else: no shadows from these shapes, then flat sprites).
- Settlements are now founded later than when two tests were written (none new by year 50 on the test world), and `HANDOFF.md` records about
  22% fewer people since resources became common. Cause not traced; it is balance, and changes histories.
- The climate tests (above). Stage 7 of the god simulator (being a god) is still to be designed: `.agenthub/handoff-stage6.md` has its notes.
