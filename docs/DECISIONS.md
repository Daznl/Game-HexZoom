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
