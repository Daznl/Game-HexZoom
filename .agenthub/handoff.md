# Handoff: Hex Zoom (2026-12-21 evening)

**Read `HANDOFF.md`, "START HERE (2026-12-21, evening)".** All work is on local `main`; nothing is pushed (public repo).
Next decision number: **269**. What follows is older.

---

# Handoff: Hex Zoom (updated 2026-12-20 evening, Claude Sonnet 5.5)

**Read `HANDOFF.md`, "START HERE (2026-12-20, evening)". Next task: two-pass roads, approved by the owner.** Start a new
branch from local `main`. Push nothing. Next decision number: **243**. What follows is older.

---

# Handoff: Hex Zoom (updated 2026-12-20 by Claude, Sonnet 5.5)

**Read `HANDOFF.md`, "START HERE (2026-12-20)", first.** All work is on local `main`; nothing is pushed (public repo).
The owner played the build and three faults were fixed (decisions 236-238). Next decision number: **239**.
The notes below are from 2026-12-18: their next tasks still stand, but their branch lines are out of date.

---

# Handoff: Hex Zoom. Land and towns have quick tests; judging the whole build was started and cancelled

**Written:** 2026-12-18 by Claude (Sonnet 5.5). **Repo:** `C:\Users\danie\Desktop\Gamemaker\HexZoom` (Windows; GitHub
`Daznl/HexZoom`, **public**). Branch `real-town-checks`, head `d0e8f51`, not merged into `real-world` (`42de6a6`). Nothing
pushed. The owner's last word: "cancel and handoff, we will test next time". You need no memory beyond this file and the
ones it names.

## Rules
- `docs/GOD_BUILD_RULES.md` applies: no questions, log choices in `docs/DECISIONS.md` (next number **236**), commit by file name,
  never change `..\HexZoomWorld\world.json`, no paid art, God Simulator Rebuilt is read-only.
- **Push nothing. Never touch `main`.**
- Stays uncommitted: `godot/art/*.png.import`, `.agenthub/`, `TODO.md`, `orchestration/` (and Godot's untracked `*.uid`).
- AgentHub sessions: no question box. Put a decision in the reply with options and a recommendation, and end the turn.
- No windows: run the game through `tools\hidden.ps1`, on a copy of a world.

Read: `CLAUDE.md`, `HANDOFF.md` ("Town checks to do", "Land checks to do"), `docs/REAL_WORLD_PLAN.md` sections 0-3 and the
Acceptance parts, `docs/REAL_WORLD_TARGETS.md`, `docs/REAL_WORLD_BASELINE.md`.

## Built this session
- **Quick tests for S1-S5 and D2** (`sim/Tests/TownFixture`, `TownTests`, `NeedTests` + `NeedHistoryTests`, `LogisticsTests`,
  `LifeCycleTests`, two more in `LandPictureTests`); `state_fields.txt` rewritten.
- **Two fixes:** the surplus is measured before builders are staffed (231); a homeless family builds what can be had (232).
- **Measuring, never run** (`d0e8f51`, 235): `RealismRecorder` writes `realism-race.csv`, `-world.csv`, `-end.csv` and river,
  coast, road, capital in `-towns.csv`; `sim/reference/realism_extra.py OUT --base ..\HexZoomWorld\realism\base` tables them;
  `godot/tests/place_shots.gd --shots LIST.json` photographs named hexes from the saves of given years.

## Architecture notes
- Order in `RaceManager.OnMonthIncremented` matters: Migrate, `Settlements.Measure`, housing, LifeCycle, ..., trades, Needs.
- Founding sites are `buildingManager.Foundings` (the first settlement's list); the capital is `race.Capital`; ruins are
  `buildingManager.Ruins`. A founding takes a race of 40 and often a survey first (`HandleExpansion` twice).
- `sim/Races/Diagnostics` is git-ignored: `git add -f`. It only reads.
- Tests: `sim/Tests/LandFixture.cs` + `TownFixture.cs` set up one state and call the monthly rules directly.

## Test status
- Last full run of the chosen set: **126 passed, 0 failed** (on `bc0ec53`; `05b1eb6` changed documents only). Filter:
  TownTests, NeedTests, NeedHistoryTests, LogisticsTests, LifeCycleTests, LandPictureTests, LandBuildingTests,
  SoilAndDecayTests, HerdTests, ShockTests, StateGuardTests, LedgerTests, GridUseTests, LandTests, JobTests, HousingTests,
  ResourceNeedsTests (about 3 min).
- **`d0e8f51` is not tested.** Its CLI build had no errors; the run of the set on it was cancelled partway.
- `sim/Tests/ZzPlaces.cs` (untracked, temporary) has never been compiled; if the test project doesn't build, delete it. With
  `ZZ_SAVES=<folder>` set it writes a JSON beside each save listing towns, ruins and land states. Never commit it.
- Not run at all: full `dotnet test` (older tests such as `SettlementTests`, `FoundingTests`, `ScoutingTests` will likely
  fail on new rules), `resume.ps1`, `compare.ps1`, frame times, any picture.

## Figures so far
Seed 1, 150 years, current rules (231, 232): 109 / 292 / 1,222 / 6,655 people at years 25 / 50 / 100 / 150; 98 settlements,
largest 252, 371 famines, Zephyra extinct in year 148. Why, and why nothing was changed: `HANDOFF.md`, decision 234.

**New: before S1 (land packages only), five seeds** (mean, years 25 / 50 / 100 / 150; baseline in `REAL_WORLD_BASELINE.md`):
people 78 / 281 / 1,320 / 4,523 (baseline 89 / 383 / 3,157 / 16,135); settlements 5 / 14 / 18 / 24; races extinct
0 / 0 / 0.6 / 0.8 a seed; famines 2 / 16 / 66 / 134; food workers % 84 / 78 / 88 / 88 (target 60-80); land worked a person
0.25 / 0.33 / 0.56 / 0.59; growth % 2.57 (y50), 3.17, 2.43 (target under 2); urban share 96 % at 150; urban births per
death 1.57. So the **land packages already miss L1's "within 25 % of baseline"** and lose a race in most seeds, before any
town rule. Seed 1 alone never showed the extinctions.

## Next tasks, in order
1. Build and run the test set above on `d0e8f51`.
2. Five seeds on current code (about 10 min):
   `powershell -ExecutionPolicy Bypass -File sim\reference\realism.ps1 -World <copy of god-world.json> -Label r1`,
   then `py sim/reference/realism_extra.py ..\HexZoomWorld\realism\r1 --base ..\HexZoomWorld\realism\base`.
   First check seed 1 ends on 6,655 (proves the recorder only reads).
3. Report against the Acceptance parts of L1-L7, D1, S1-S5, D2 beside the baseline: tiers, biggest on rivers/coasts/roads,
   food share, urban births/deaths, need lag, unneeded buildings, abandoned, capital moves, trade, technology, per-seed
   extinctions, famines and settlement count. Fix extinctions and faults only through starting values those packages name,
   log each, don't add rules, report what is still missed.
4. Saves for pictures: `hexzoom history --world COPY.json --years 150 --seed 1 --pictures no --save "COPY.histories/Seed 1.hxz"
   --save-at 5,15,25,30,40,50,60,70,80,90,100,110,120,130,140,150`.
5. Pictures (look at them, fix faults, say what exists in no history, e.g. cities and walls: no raids, so no walls):
   `..\HexZoomWorld\real-land-pictures\` (a town at years 5, 15, 40, 100; every land state; herds of different sizes; a mine
   and a fishing ground over time) and `real-town-pictures\` (river city against inland town; two towns with different
   functions; three towns of different ages; a ruin over 30 years). `work_shots.gd --year` / `--picture-set towns` or
   `place_shots.gd`.
6. Frame times: `tests/live_frames.gd --saved yes --uncapped yes --look big --at-level 4` at 1600x900 and 2560x1400, against
   the stage 2 picture (within 10 %). Those figures were never written down: measure them from branch `alive-2-settlements`
   or `a1f86a2` (first see whether it loads `..\HexZoomWorld\test-histories\god-y130`). Also: same save twice, same picture.
7. Then the long checks: full `dotnet test` (20+ min, 3 `Climate_zones` failures known), `resume.ps1`, `compare.ps1`.

## Open with the owner
Offered after seed 1 and answered only by "judge the whole build": keep the rules (recommended), raise poor-land farm
yields, or let small bands marry into neighbouring races. The five-seed figures should decide.

Scratch from this session (may be gone): `%TEMP%\claude\s\906754756489\scratchpad` holds `realism-before-s1\` (the table
above) and `before-s1\` (a clone at the commit before S1). The other two runs were stopped unfinished.
