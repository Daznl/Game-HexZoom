# Plan: professions, skill and family trades

**Status:** planned 2026-10-09, nothing built. **Branch to use:** `professions` (race-progression only;
no map format change).

## Owner's brief

Are jobs assigned to individuals, and do those individuals look realistic, or do they swap jobs
all the time? Add a profession system: a person who works a job long enough gets better at it.
People can lean towards a kind of work, or be born into it because their family does it.

## Where things stand

**Jobs are held by individuals** (`Job.AssignedCharacter` <-> `CharacterData.job`), but who gets
which job is decided without looking at the person:
- `AssignJobsToUnemployed`: any idle person takes the most important open job.
- `ReassignJobsBasedOnPriority`: each month up to 1 in 50 workers moves from the least important
  job to a more important open one, whoever they are.
- `BalanceFoodWorkers`: when food runs short, it pulls the worker on the least important job onto
  the fields. `ReleaseSurplusFarmers` sends the least productive farmers to other work when there's
  plenty of food. `KeepMiners` pulls someone into the mines.
- Builder jobs are created and removed with each site (`BuilderWorkforce`), and trade jobs grow and
  shrink every month with demand (`TradeManager.SetJobs`). When a job goes, its worker goes idle
  and takes whatever is top of the list.
- Nobody remembers what they did before. Building companies (Master Builders) are the only memory:
  members are called back to their company's next site.

**Measured: Pellanor, seed 1, Y100-Y130**, every worker followed monthly (a temporary probe;
the plan below makes it a permanent monitor):

| | |
|---|---|
| Changes of kind of work, per worker per year | 0.34 (one every 3 years) |
| Workers who never changed kind in 10+ years | 10 % |
| Kinds of work a worker held over 10+ years | median 5, most 10 |

| Kind of work | Median months before leaving it |
|---|---|
| Farming, fishing, herding | 51-54 |
| Mining, smoking | 4 |
| Cutting wood | 3 |
| Building, toolmaking, leatherworking, potting, basket weaving | 2 |
| Hunting, scouting, idle | 1 |

The commonest moves are a loop: farm -> wood (957), wood -> build (855), build -> farm (747),
wood -> farm (677), idle -> build (585). Food workers are steady, because only the food balance
moves them. Everyone else is an interchangeable labourer: a potter is a potter for two months,
then cuts wood, builds a house, farms. Services (healers, priests, guards) rarely shrink, so they
are steadier, but who fills them is still chance.

So yes, it works as a labour market, but not as people with trades. That is what this plan adds.

## Design

### 1. A person's working life (`Profession`, on each character)

- **Experience** in each kind of work, in years, grown monthly while they do it. Kinds: the
  gathering kinds (farming, fishing, herding, hunting, woodcutting, mining, gathering rare stones),
  building, scouting, and every trade in `trades.json`.
- **Skill level** from experience, with a title: *Novice* (under 1 year), *Apprentice* (1),
  *Journeyman* (3), *Skilled* (7), *Master* (12). How fast someone gets there depends on the
  work: `masterYears` per kind in data. A field hand masters farming sooner than a smith masters
  iron.
- **Related work** shares some experience (data: `related` with a share): farming <-> herding
  0.5, smith <-> weaponsmith 0.6, healer <-> alchemist 0.3, carpenter <-> builder 0.4. A smith
  who takes up arms-making doesn't start from nothing.
- **Unused skill fades** slowly (say 5 % of the gap a year once out of the work for 2 years).
  It never drops below Journeyman once Skilled was reached.
- **Calling:** the kind of work the person thinks of as theirs: the one with most experience,
  or, before any, their inclination (below). Shown as "Master Blacksmith", "Journeyman Potter",
  "Farmer".

### 2. Skill matters

A multiplier on what the person's work gives, from about **0.8 (Novice) to 1.3 (Master)**:
- Gatherers: what the job brings in (`ResourceManager.JobYield`).
- Crafts: goods made a day (`TradeManager.Day` counts each worker's skill, not just heads).
- Services: a filled post counts by its holder's skill, so a Master Physician covers more than a
  Novice (`UpdateCoverageAndModifiers`).
- Builders: work a day (`BuildingManager.ProgressBuilding`).
- Practice towards technologies: a master's day teaches more (`TechnologyManager.RecordDay`,
  e.g. x1.5), so skilled smiths push Bronze and Iron Working faster.

Losing masters hurts: a plague that kills the race's smiths sets smithing back years, not just
until someone else is moved in.

### 3. Who gets which job (fit, not chance)

Each person has an **affinity** for each kind of work: experience, plus inclination, plus family
trade. All assignment uses it:
- **Filling a job:** of the people free to take it, the one with the most affinity, not the
  first in the list.
- **Taking someone off a kind of work** (food shortage, a trade shrinking, a job removed): the one
  with the least affinity goes first. Masters are moved last.
- **Changing jobs costs something:** a monthly move (`ReassignJobsBasedOnPriority`) only happens
  if the new job is worth clearly more than the old one, weighed by what the person loses (their
  skill in the old work). An experienced potter stays a potter through a slow month.
- **Laid off, not lost:** when a trade shrinks or a site finishes, the worker goes idle but keeps
  their calling. When the trade grows again, its idle people are called back first, the way
  building companies already call their members back. While idle they take labouring work and
  come back when their kind of work opens.
- **Builders become a profession** once a race has building companies: members don't drift
  back to farming between sites unless food is short.
- Performance: assignment must not compare every person with every job. Keep, per race, the
  people grouped by calling (and idle people by calling), so finding the best person for a job is
  a lookup in that group, with a fallback to anyone.

### 4. Inclinations

At coming of age each person gets one or two **inclinations** from a small set of temperaments,
each pointing at kinds of work:
- *Hands* (crafts: smith, potter, carpenter, weaver...)
- *Land* (farming, herding)
- *Wild* (hunting, scouting, woodcutting)
- *Spirit* (shaman, healer, runecarver, wizard)
- *Learning* (scribe, teacher, monk)
- *Arms* (guard, knight, weaponsmith)
- *Trade* (merchant, carter)

The odds lean on the race's character: a race whose preferences favour mountains gets more *Hands*
and *Arms*, and magic-leaning races get more *Spirit*. An inclination adds affinity, and makes
the person learn that work faster (x1.25).

### 5. Born into it (family trades)

- A child **follows a parent's calling** with a chance that depends on how the society works:
  low for bands and tribes (people do what's needed), higher with Kinship & Clans, much higher
  with Guilds (craft families) and Feudalism (serfs farm, knights' sons become knights). Data:
  per technology, `inheritCalling`.
- A child who follows a calling **starts as an Apprentice**: they learned at home (half a year
  of experience per year from age 8 until adulthood, capped).
- Inherited callings give a household a **family trade** shown in the house/household view
  ("the Smiths of Ashmere"). Names could later take the trade ("Tamsin Cooper").

### 6. Masters teach

A trade with masters learns faster: a newcomer's experience grows faster while the trade has a
master for every few apprentices (data, e.g. 1 per 5, up to x1.5). With Guilds this rises further
(formal apprenticeship). Without masters (all lost to plague) a trade learns slowly again.

## Data

`Races/Work/professions.json`, checked against `trades.json`, like buildings:
- Each kind of work: `masterYears`, `inclination`, `related` (kind -> share), titles per level if
  not "<level> <trade title>".
- Skill multipliers per level, fade rate, inclination learning bonus.
- Per technology: `inheritCalling` (chance a child follows a parent's calling).

## On screen

- Character details (`GameTextDisplay`): calling and level ("Journeyman Potter, 4 years"),
  inclinations, the work they've done, a parent's trade if they followed it.
- Races tab: masters and skill per trade ("smith 72 (9 masters)"), job changes per worker a year.
- Timeline: `churn` (changes of kind of work per worker-year), `skill%` (average skill
  multiplier of workers), `masters`, and events such as "first master smith".

## Build order (phases, each committed and tested)

1. **Measure:** turn the probe into `JobChurnMonitor` (the numbers above for any seed and race).
   Record a baseline for seeds 1-3.
2. **Experience and callings:** track experience per person and kind, levels and titles, on
   screen. No effect on the simulation yet.
3. **Skill counts:** the multipliers on yield, goods, services, building, practice. Retune if
   races outgrow the old balance (the multiplier averages about 1 for a typical workforce).
4. **Fit-based assignment:** affinity in every assignment and removal, the switching cost,
   calling idle workers back. Target: craft and builder spells measured in years, not months;
   food workers still follow the food balance; no rise in hunger or idle share.
5. **Inclinations and family trades:** coming-of-age inclinations, inheritance by technology,
   apprentices from childhood, family trade on the household.
6. **Masters teach, guilds:** the mentoring speed-up.
7. **Tune and document** (`PROFESSIONS.md`): churn, skill and growth against the baseline on
   seeds 1-3; per-character performance (big races have 15-20k people).

## Decisions for the owner

1. **How much skill matters:** 0.8 to 1.3 as proposed, or wider (a master twice a novice)?
2. **Born into it:** a chance that grows with Guilds and Feudalism as proposed, or something
   stricter (castes, where a child almost always follows the parent)?
3. **Who can do what:** any adult can take any work, with inclinations only tilting the odds
   (proposed)? Or should some work need an inclination or a family trade (a wizard must have
   *Spirit*)?
4. **Food first still:** in a famine masters are still pulled onto the fields (proposed, last of
   all), or are some callings never pulled (priests, wizards)?
5. **Names:** should family trades turn into surnames (Smith, Cooper, Fletcher)?
