# Rules for building the god simulator

Standing rules for every session that works on `docs/GOD_SIMULATOR_PLAN.md`. Read them before starting a stage. They come
on top of `CLAUDE.md` and `HANDOFF.md` section 7, not instead of them.

## Working

1. **Work through without asking questions.** Where something is open, take the plan's suggestion, or else the most
   sensible choice. Log it in `docs/DECISIONS.md` with the reason and how to change it.
2. **Build complete features** that can be reached in the game, with tests, not stubs. Report failures exactly as they are.
3. **Commit each finished, working part** to the stage's branch with a clear message.

## Git

4. **Never push, never open a pull request, never touch `main`.** This GitHub repository (`Daznl/HexZoom`) is public, and
   the simulation code is private. Each stage has its own branch (`god-<n>-<name>`). Finished stages are merged into the
   local branch `god-simulator`.
5. **`C:\Users\danie\Desktop\Gamemaker\God-Simulator-Rebuilt` is read-only.** No edits, and no git commands that change
   anything there (no checkout, switch, fetch, worktree). If git work on it is needed, clone it into a temporary folder
   (`git clone <path> <scratch folder>`) and work on the clone. Its branch with every stage is `detailed-terrain` (`8998d86`).
6. **`TODO.md` is not ours:** never edit or commit it. Leave the untracked `orchestration/` folder alone too.

## Worlds and art

7. **Never change `..\HexZoomWorld\world.json`.** The planet for the simulation is `..\HexZoomWorld\god-world.json`
   (radius 30, seed 42, the same names and edits). Run tests that paint or rename (`drive.gd`) on a copy of a world.
8. **No paid art generation** (no PixelLab or other paid generators). Reuse pictures that exist in either project, or
   draw them with a script.

## The project's own rules

9. **Every hex is an identical hexagon with 6 neighbours.** No pentagons, no poles.
10. **`HexZoom.Core` stays netstandard2.1, C# 9 and package free.** The simulation reaches the planet through its own
    bridge project, and Core knows nothing of races.
11. **One generator, watched by fingerprints.** Since stage 1 the game gets its planet from `HexZoom.Core`; there is no
    GDScript copy. After any change that could touch the world, run `dotnet test` (FingerprintTests) and
    `godot/tests/fingerprints.gd`. Rewrite the fingerprints (`HEXZOOM_WRITE_FINGERPRINTS=1`) only for a change that's meant,
    and log it in `docs/DECISIONS.md`. Open the game with `tools\play.ps1`, which builds first.
