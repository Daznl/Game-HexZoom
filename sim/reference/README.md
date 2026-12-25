# Reference histories

What the race simulation did before it moved here, to prove that stage 2 of the god simulator plan
(`docs/GOD_SIMULATOR_PLAN.md`) changes nothing. Each folder is one 150-year run: `timeline.txt` (the
sparkline report), `timeline.csv` (every race, every year) and `timeline-events.csv`.

| Folder | World | Seed | Made by |
|---|---|---|---|
| `everly-seed1`, `-seed2`, `-seed3` | the bundled `sim/Data/world1.json` (Everly, 100x100) | 1, 2, 3 | `TimelineMonitor` (`TIMELINE_YEARS=150`) |
| `aethelgard-seed1` | `Aethelgard.json` (400x400, 13 territories), **not in git** | 1 | `ReferenceHistory` (`sim/Tests/ReferenceHistory.cs`) |

All four were made on 2026-12-12 in a temporary clone of God Simulator Rebuilt at `detailed-terrain` `8998d86`, untouched
apart from adding `ReferenceHistory.cs` (a test file; no simulation code), in Release on .NET 8. `ReferenceHistory` on the
bundled world, seed 1, gave the same three files as `TimelineMonitor`, byte for byte.

**Aethelgard's map** is 20 MB, so it stays where the old game saved it:
`%APPDATA%\Godot\app_userdata\God Simulator Rebuilt\worlds\Aethelgard.json` (`world.txt`). Its SHA-256 is in
`world.sha256`; `compare.ps1` skips the run (exit code 3) if the file is missing or has changed. Keep a copy somewhere safe
if that folder is ever cleaned out.

## Comparing

```powershell
powershell -ExecutionPolicy Bypass -File sim\reference\compare.ps1    # all four side by side, ~7 min
```

It builds `sim/Tests` in Release, reruns each history with `ReferenceHistory` into a temporary folder and compares the
three files by SHA-256, printing the first differing line of any that differ. Exit code 0: all identical; 1: something
differs (the new runs are kept and their folder printed); 3: some skipped. `.gitattributes` here keeps the files byte for byte
(no line-ending changes).

A change that is *meant* to change the simulation (stage 3 on) makes new references; one that isn't must leave these
identical. Every random roll comes from one shared `Rng`, so a single extra roll changes everything after it.
