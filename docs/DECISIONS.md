# Decisions for the god simulator

Choices made while building `docs/GOD_SIMULATOR_PLAN.md`, newest last. Each says why, and how to change it. The rules
for making them are in `docs/GOD_BUILD_RULES.md`.

## Stage 0 (2026-12-11)

### 1. Nothing is pushed until the code's home is settled
- **Decision:** no branch of the god simulator work is pushed and no pull request is opened. Work stays on local branches
  and is merged into the local branch `god-simulator`. `main` and `origin/main` are not touched.
- **Why:** Hex Zoom is public on GitHub and God Simulator Rebuilt is private, so pushing would publish the simulation
  (plan question 1). The plan suggests making Hex Zoom private; that is the owner's call, on GitHub.
- **To change it:** once the owner makes `Daznl/HexZoom` private (or chooses another home), record it here and push
  `god-simulator` as usual.

### 2. One game from now on
- **Decision:** the simulation lives and grows in Hex Zoom. God Simulator Rebuilt stays as it is, read-only, for
  reference (plan question 2, the plan's suggestion).
- **Why:** keeping both going would mean making every change twice.
- **To change it:** carry changes back by hand; nothing here depends on the old project after stage 2's copy.

### 3. The planet is radius 30
- **Decision:** the simulation's planet is `..\HexZoomWorld\god-world.json`: seed 42, radius 30, a copy of
  `preview-radius30.json` (the map the owner approved every stage on), with the same names and edits as `world.json`
  (checked: Greenhollow 4-000, Eastmark 1-000, Old Watch 0-250 with its Peak; nothing was missing). `world.json`
  (radius 20) is not changed. (Plan question 3, the plan's suggestion: about 13 races, like Aethelgard.)
- **Why:** radius 20 has half the land and only 3 big landmasses. Keeping `world.json` as it is means nothing of the owner's is lost.
- **To change it:** point the game and `hexzoom history` at another world file. If the owner wants radius 30 in
  `world.json` itself, back it up first, then copy `god-world.json` over it.

### 4. river-directions is in, main is unchanged
- **Decision:** `god-simulator` (and every stage branch from it) contains `river-directions` (`3f8a017`, "Make every
  river run the right way"). `main` stays at `8972209` (map art).
- **Why:** the fix is built and tested, but the owner hasn't looked at it yet (`..\HexZoomWorld\preview-river-directions.png`),
  and `main` only gets approved stages.
- **To change it:** only on the owner's word (the build rules forbid touching `main` otherwise): when they approve the rivers, fast-forward `main` to `river-directions` (`3f8a017`) and push
  `main`. If they reject it, the fix has to be reverted on `god-simulator` too.

## Baseline (stage 0, 2026-12-11)

The tests before anything of the simulation moves in, on `god-0-groundwork` at `2e5f340` (with `river-directions`). Nothing needed fixing.

| Check | Result | Time |
|---|---|---|
| `dotnet build dotnet/HexZoom.Net.sln -c Release` | succeeded, 0 warnings, 0 errors | 10 s |
| `dotnet test dotnet/HexZoom.Net.sln` | 42 passed, 0 failed, 0 skipped | 46 s of tests, 59 s with the build |
| `py godot/tests/parity.py` | all hexes match on all 7 worlds (radius 1, 3, 3, 5, 20, 30, 30) | 3 min 21 s |
| `godot/tests/drive.gd` on a copy of `god-world.json` | 37 checks ok, ALL PASSED (a paint redraw took 4.2 ms) | 35 s |

Godot's own load times in `parity.py`: radius 20 4.8 s, radius 30 11.4 s (seed 42) and 11.1 s (seed 99). Godot was the standard 4.6.3
build, on the owner's RX 9070 XT.

## Stage 1, first half (2026-12-12, branch `god-1-one-engine`)

### 5. The game reaches the C# planet through a GDScript wrapper
- **Decision:** `godot/WorldBridge.cs` (a `RefCounted`) holds Core's `HexWorld` and a new Core class, `ShownWorld`, and hands
  everything over a whole level at a time as packed arrays. `hex_world.gd` keeps the class name `HexWorld` and wraps it, so
  `main.gd`, `shot.gd` and the shader barely changed. `terrain()` now returns a dictionary (`biome`, `altitude`, `high_low`,
  `land`) instead of a 7-slot array. `planet.gd` stays in GDScript: `main.gd` calls it many times a frame, and crossing into
  C# that often would cost more than it saves.
- **Why:** GDScript can't use a C# class as a type or read its constants, and keeping the game's GDScript as it was keeps the
  move small. Whole arrays, never a call per hex.
- **To change it:** move more into C# (`main.gd`'s picking, say) only if a frame ever needs it.

### 6. ShownWorld, the level arrays, lives in Core
- **Decision:** `dotnet/HexZoom.Core/ShownWorld.cs` is `hex_world.gd`'s arrays in C#: shown land, tops, tallest, lowest and
  roofs for levels 1-4, worked out again only inside changed edits (`Update`), more than 50 at once redoes everything. It is
  plain netstandard2.1, so `hexzoom` and the simulation's bridge can use it too.
- **Why:** Core's `TerrainAt` walks the address and the edits for each hex and `LandsOn` redoes a whole level, far too slow for
  painting. Its tests compare it hex by hex with `TerrainAt`, `LandsOn` and `GroundAt` after random edits.
- **Found on the way:** `_lift_roof` stopped when a level 2 hex's own roof was already high enough, so its neighbours' roofs
  could stay under a painted peak (the shader could skip past its side). `ShownWorld` raises them all; the old source still has it.
- **To change it:** the rules it copies are `HexWorld.RawTerrainAt` and `LandsOn`: change them together, the tests will say.

### 7. The game's C# targets net9.0 and is always optimised
- **Decision:** `godot/HexZoomGame.csproj` targets net9.0 (Godot's template says net8.0), turns `Optimize` on, and builds Core in
  Release (`AdditionalProperties`). Godot runs the Debug build of the game's assembly.
- **Why:** .NET 9 is the SDK and runtime on this PC, the same as `dotnet/`. Unoptimised, the generator is several times slower.
- **To change it:** for net8.0 the 8.0 runtime is installed too; set `TargetFramework`.

### 8. Old and new source side by side, new by default
- **Decision:** `--source old` (after `--`) runs the game on the GDScript copy (`hex_world.gd` became `hex_world_old.gd`, class
  `OldHexWorld`; `world_map.gd` only had that name changed). The default is the C# planet. `parity.py` checks both against
  `hexzoom`; `drive.gd` passes on both.
- **Why:** the plan deletes the copy only once both are shown to give the same hexes.
- **To change it:** the second half of stage 1 deletes `world_map.gd`, `hex_world_old.gd`, the flag and `--source old` in `parity.py`.

### 9. Loading on another thread
- **Decision:** `hex_world.gd`'s `start_reload()` runs `reload()` on a `Thread`; `main.gd` hides the map and shows "Making the
  planet..." until `busy()` is false, and ignores input meanwhile. Changes to the file are noticed on the main thread by its
  digest (`file_changed()`, every 0.5 s) and then read on the thread too, as another seed means a new planet. Scripts wait
  for `main.loaded`.
- **Why:** asked for; with the old source a radius 30 load froze the window for 11 s.

### 10. The bridge reads and writes the file; creating a world works again
- **Decision:** `WorldBridge` reads and saves the world file with Godot's own JSON, so files look exactly as before. A world
  that doesn't exist yet is written by `hex_world.gd`'s `create()` and then loaded like any other.
- **Found on the way:** the old `create()` saved, which set the digest, so its `reload()` found nothing new and returned false:
  starting the game on a world file that didn't exist said "Couldn't save a new world".

### 11. Launching
- **Decision:** `tools\play.ps1` builds `godot/HexZoomGame.sln`, then starts the .NET Godot on the visible desktop (the 2D
  project's `CreateProcess` on `WinSta0\Default` trick, copied in). `..\HexZoomWorld\Play.cmd` was backed up as `Play.cmd.bak`
  and now calls it; `PlayGod.cmd` opens `god-world.json`. Both fall back to the standard Godot if `play.ps1` isn't there (when
  `main` is checked out). `world.json` was not touched.
- **To change it:** `play.ps1 -Godot PATH` for another engine; restore `Play.cmd.bak` to go back.

### Measurements (stage 1, first half)

On the owner's RX 9070 XT, .NET Godot 4.6.3. "Planet" is the time to make the world and every level's arrays; "ready" is from
starting the game until it can be played (including Godot's start and the art).

| | New source (C#) | Old source (GDScript) |
|---|---|---|
| Radius 30, seed 42 (`parity.py`) | 0.46 s | 10.7 s |
| Radius 30, seed 99, with edits | 0.48 s | 10.5 s |
| Radius 20, seed 42, with edits | 0.28 s | 4.6 s |
| `god-world.json` in the game (`drive.gd`) | planet 0.50-0.52 s, ready 2.6-2.7 s | planet 10.7 s, ready 12.7 s |
| Redraw after a paint (`_upload`) | 3.0-3.6 ms | 3.2 ms |
| Working out and saving one painted hex (`set_edit`) | 6.6 ms | 5.9 ms |

Plan question: this plan said 0.3 s for radius 30, `dotnet/README.md` about a second; it is about half a second.

Tests: `dotnet test` 48 passed (42 + 6 for `ShownWorld`); `parity.py` all hexes match on all 7 worlds for both sources (5 min);
`drive.gd` ALL PASSED on both sources, on copies of `god-world.json`, and through `tools\play.ps1 -Script tests/drive.gd`.
