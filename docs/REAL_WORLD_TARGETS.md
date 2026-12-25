# Targets: what the realism figures are judged by

The owner's agreed targets, from `REAL_WORLD_PLAN.md` section 2. **This is the place to edit them.** They are orders of
magnitude. `sim\reference\realism.ps1` measures them; what the sim did before any package is in `REAL_WORLD_BASELINE.md`.
A package that misses a target says so and stops: it never fixes one by quietly changing another system.

The target column of the script's table is written in `sim/reference/realism.ps1` (`$figures`): change it there too.

| Figure | Target | Why |
|---|---|---|
| Food-producing share of workers | 60-80% before iron tools and the plough; 50-70% after | Early farmers fed about 1.2-1.5 people each; the sim's first slot feeds about 3, so far too many people are free for other work |
| Land worked per person | 0.3-1.0 slot-equivalents a person; no jump when a town is founded | Land grows with people, not in steps |
| Sustained population growth, after year 30, per settlement | at most about 1.5-2% a year, with short bursts after good harvests | Pre-industrial growth over long spans was far lower than the sim's early 5%+ |
| Fallow share of cropland | 0% for hoe gardens with long forest fallow; a half (two-field) or a third (three-field) with `crop_rotation` | |
| Herd growth | 10% a year cattle, 20% a year sheep and goats, minus losses | |
| Herds' share of food | 5-15% at year 150 | England 1270-1310: meat and dairy 5-6% of calories, crops about 75% (Broadberry and others 2010, table 23) |
| Field to pasture | at least 5 slots of field to one of fenced pasture | Most grazing was rough, unfenced land: 519 of 664 million ha in 1700, against 145 of managed pasture and 293 of crops (HYDE 3.2). Five to one is a choice, stricter than the 2 to 1 of those figures, as rough grazing isn't drawn |
| Urban share (people in tier 3+ settlements) | under 15% before `trade_routes`; up to 25% after | Cities need a large surplus |
| Urban births against deaths | below replacement before `sanitation` and `wells`; kept up by arrivals | Real cities were population sinks |
| Time from founding to first harvest | one growing season at least; first-year yield about half | |
| Years from abandonment to scrub / young forest | 5 / 20 | |
