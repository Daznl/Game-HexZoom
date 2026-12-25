> **Newer work, do this first:** see "NOW" at the top of `HANDOFF.md` (branch `god-11-waves`: waves and animals).
> What follows is the god simulator handoff as it stood before.

# Handoff: god simulator. Stage 6 (save and load) is done; next is stage 7 (be a god)

**Written:** 2026-12-12 by Claude (Sonnet 5.5). **Repo:** `C:\Users\danie\Desktop\Gamemaker\HexZoom` (Windows; GitHub `Daznl/HexZoom`, public).
You need no memory beyond this file and the ones it names.

## Read first
- `docs/GOD_BUILD_RULES.md`: **binding**. Work without asking questions, **never push**, never touch `main`, God Simulator Rebuilt is
  read-only, never change `..\HexZoomWorld\world.json`, no paid art, `TODO.md` and `orchestration/` are not ours. Commit by file name.
- `CLAUDE.md`, `HANDOFF.md` (the stage 6 section), `docs/GOD_SIMULATOR_PLAN.md`, `docs/DECISIONS.md` (stage 6 is 75-85).
- AgentHub sessions: **don't use the question box** (AskUserQuestion). Put a decision in your reply with options and a recommendation, and end the turn.
- The owner found the long test runs too slow. Use short runs while developing; keep the 150-year ones for when they are needed.

## Branch state
- On `god-simulator`, which was fast-forwarded to `god-6-save-and-load` (`570a5f9`), so it holds stages 0-6. **Nothing pushed. `main` untouched.**
- Stage 6's commits, oldest first (from `728e42f`):
  - `5f3f96a` design of the save
  - `139b5ad` the sim's own dice · `3782ea8` serializer · `f6fe015` history session and save file
  - `907547e` command-line options and `resume.ps1` · `3b1b66b` tests and guard · `f61e245` docs · `d23cf18` faster saving
  - `2b487e4` saving a running history, the saves folder · `07c6c14` menus, autosave, carrying on · `942f511` game tests
  - `62fda39` docs · `f849c59` fix of the "world changed" message
  - `570a5f9` documents brought up to date (`HANDOFF.md`, `docs/DECISIONS.md`, `dotnet/README.md`). Everything of ours is committed.
- `godot/art/*.png.import` files show as modified: line endings only, leave them. `.agenthub/` (this file), `TODO.md`, `orchestration/` stay untracked.

## What stage 6 built

**Save format** (`sim/Planet/Save/`, decisions 75-77, 79)
- A file apart from the world file: version, content hash, the world the history started on (seed, radius, levels, edits), hashes of the generated
  tiles and of the data files, compressed state. Written to a temporary file and swapped in. Taken only between two days.
- A generic reflection serializer (`GraphWriter`, `GraphReader`): every instance field is saved without anyone writing saving code. Shared objects
  stay shared; lists, dictionaries and sets keep their order and free slots (`Slots.cs`). Statics are carried by name (`SimState.cs`), the dice last.
- Loading (`HistorySession.Load`) makes the planet from the saved world, runs `PlanetHistory.Begin`, then overwrites the state. Blocks (tiles) are
  saved only when changed since the start (`TileMarks.cs`).
- The dice are the sim's own class, draw for draw .NET's seeded `Random`.

**Command line** (decision 78)
- `hexzoom history --world FILE --years N --out DIR [--save FILE [--save-at 1,50,day400,voyage@60]] [--load FILE]`. `--load` keeps the save's seed.

**In the game** (decisions 80-84)
- **Saves** button or Ctrl+O: the world's histories with picture, name, year, people, races, date; Load; Delete (asks first). Ctrl+S saves,
  Ctrl+Shift+S saves under a new name. `godot/panels/SavesMenu.cs`, `godot/SimHost.cs`, `godot/main.gd`.
- Autosave every 10 game years (menu: never, 5, 10, 25, 50), at least 20 real seconds apart, and on leaving; last 3 per history.
  `sim/Planet/LiveSaving.cs` takes the state on the sim's thread; another thread draws the picture, compresses and writes.
- Opening a world carries its latest history on, paused, with view, speed, layers, selected hex and event-list switches as they were
  (`main.gd` `_note_view` / `_restore_view`), and offers a new one.
- Saves in `<world name>.histories` beside the world file (`sim/Planet/Save/SaveStore.cs`). A save that failed to load is listed in
  `failed.txt` and never written over or pruned. Each kind of failure has its own message; a world painted since gives a warning.

## Test status
Full pass on 2026-12-12, one after another:

| Test | Result |
|---|---|
| `dotnet test` | 49 HexZoom + 296 sim passed (~12 min) |
| `sim\reference\compare.ps1` | all 4 square histories identical (~6 min) |
| `godot/tests/fingerprints.gd` | passed |
| `godot/tests/drive.gd` 1280x720 | passed |
| `godot/tests/live.gd` | 1 failure, fixed by `f849c59`, **then only `live.gd` rerun: passed** |
| `godot/tests/resume.gd` | year 100 saved, carried on to 150 by a restarted game: timeline files byte for byte |

So `drive.gd`, `resume.gd` and `dotnet test` have not been run since that one-line change to `main.gd` `_stop_history`.
`sim\reference\resume.ps1` was last run before the menus (decision 78).

Measured in the game at year 150, seed 1 (decision 85): 14.2 MB, history held 2.2 s, written after 3.5 s, loading 4.9 s. Year 100: 2.7 MB, 0.5 s.
Screenshots: `..\HexZoomWorld\stage6-pictures\` (25-32).

## How to run the tests
Run them one at a time. Copy `..\HexZoomWorld\god-world.json` into a scratch folder first, **named `world.json`**, with no `world.histories` beside it.

```powershell
dotnet test dotnet\HexZoom.Net.sln -c Release
powershell -ExecutionPolicy Bypass -File sim\reference\compare.ps1
dotnet build godot\HexZoomGame.sln
& 'C:\Tools\Godot-dotnet\Godot_v4.6.3-stable_mono_win64\Godot_v4.6.3-stable_mono_win64_console.exe' --headless --path godot -s tests/fingerprints.gd
# the game tests open windows; each needs its own fresh copy
powershell -ExecutionPolicy Bypass -File tools\play.ps1 -World COPY\world.json -Wait -Script tests/drive.gd -Extra "--shots DIR --size 1280x720"
# live.gd: first, for each case seed:years of 1:1, 2:2, 3:3, 1:25, run
#   dotnet\HexZoom.Cli\bin\Release\net9.0\hexzoom.exe history --world COPY\world.json --seed S --years Y --pictures no --out REFS\seedS-yY
powershell -ExecutionPolicy Bypass -File tools\play.ps1 -World COPY\world.json -Wait -Script tests/live.gd -Extra "--refs REFS --out DIR"
# resume.gd (~10 min): REF = hexzoom history --seed 1 --years 150 on a world.json copy (~8 min); then, on one other copy, three runs in order
powershell -ExecutionPolicy Bypass -File tools\play.ps1 -World COPY\world.json -Wait -Script tests/resume.gd -Extra "--phase save"    # then load, then time
#   the load phase also needs: --ref REF --out DIR
```

- `drive.gd` restarts the game by itself (`--resume`, `--broken`) and leaves a deliberately damaged save in that copy's folder.
- PowerShell `*>` logs are UTF-16: search them with `Select-String`, not `grep`.
- `StateGuardTests` fails on any change of the sim's fields: check the notes below, then rewrite `sim/Tests/state_fields.txt` with `$env:HEXZOOM_WRITE_STATE_FIELDS = 1`.

## Loose ends
- **Saving holds the history 2.2 s at year 150,** against 0.7 s before the menus (`d23cf18`). Cause unknown. The game runs a Debug build of the
  sim; whether that explains it has not been measured. The screen stays smooth.
- **Loading hitches the screen 0.2 s:** `SimHost.Open` reads and checks the whole file on the screen's thread.
- **Old saves are refused** after a change to the generator (tile hash) or the sim's name lists and data files (data hash). Stage 7 changing
  either on purpose must decide what happens to older saves.
- **Reliance on .NET internals:** `Slots.cs` reads the private fields of `Dictionary` and `HashSet` to keep their order.
- A save that fails on the sim's thread (those two hashes) is found after the running history was closed (and autosaved).
- Deleting the running history's saves doesn't stop it: leaving saves it again if it has moved on.
- Older loose ends (garbage-collection stalls late in a history, empty new camps) are in `HANDOFF.md`.

## Next tasks, in order
1. **Stage 7: be a god** (`docs/GOD_SIMULATOR_PLAN.md`), on a new branch `god-7-<name>` from `god-simulator`:
   1. **Design the powers.** The plan says stage 7 is designed with the owner first: propose it (which powers, free or paid for by belief,
      whether people notice and worship), with a recommendation, and end the turn before building.
   2. **Make painted land reach the people.**
   3. **Build the powers.**
   4. **Belief and worship.**

### Painted land must now reach a running history
Today it deliberately doesn't. The history runs on a copy of the world taken at its start (`HistorySession.Start`, `startedOn`;
`SimHost.Begin` also copies), and a save holds that starting world. Changing this touches saving:
- The change has to be applied on the sim's thread between two days (`LiveSim.Post`), never from the screen's thread, and must not use the dice
  unless it is meant to be part of the history.
- Loading rebuilds the planet **from the starting world**. Changed `Block`s are saved and filled back, but everything else `PlanetWorld` and
  `HexGrid` derive from land (lands, grounds, water and sea, deposits, landmasses, rivers, travel and site caches) is rebuilt from the start. So
  the save probably needs the god's edits as a dated list, applied again on loading before the saved state is put back. Also check
  `TileMarks` (what counts as a changed block) and the tile hash, which is of the starting planet.
- `Landmasses` numbering depends on the order first asked (`Landfall.Landmass` stores the number): raising or sinking land can move it.
- The warning "the world has been changed since this history started" (`SaveFile.Compare`) must not fire for edits the history already holds.

### Saves must keep whatever stage 7 adds
- A new **field** on a saved object is saved by itself. Older saves then lack it and are **refused** until a line in `SaveMigrations.Current()`.
- A new **static** must be carried in `SimState.cs`. A new **subscription** must be made in `PlanetHistory.Begin`. A new **top-level system**
  must be reachable from what `SimState.Gather` collects, and made again by `Begin` if it isn't saved.
- A renamed or removed field or class needs its migration line. A change to the file's layout is a new `SaveFile.Version`.
- Keep the main check passing: saved and carried on is byte for byte never stopped, including with powers used before and after the save.
  Add such a case to `SaveTests`, and to `StateFingerprint` if the new state is something it would not walk.
- With no power used and nothing painted, histories must stay as they are (`compare.ps1`, `live.gd`).
