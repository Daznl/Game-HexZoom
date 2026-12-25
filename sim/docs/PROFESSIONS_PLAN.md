# Plan: professions, skill and family trades

**Status:** planned 2026-10-09, owner's answers folded in the same day. Phases 1-3 built on branch `professions` (see `PROFESSIONS.md`); phase 3 balance still being checked. **Branch to use:** `professions` (race-progression only;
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
  or, before any, the family trade they were raised in (section 5). Shown as "Master Blacksmith", "Journeyman Potter",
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

Each person has an **affinity** for each kind of work: their experience, plus their family's
trade. All assignment uses it:
- **Filling a job:** of the people free to take it, the one with the most affinity, not the
  first in the list.
- **Taking someone off a kind of work** (a trade shrinking, a job removed): the one with the least
  affinity goes first.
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

### 4. Food first, masters last (owner's answer)

When food runs short, the fields still come first (`BalanceFoodWorkers`), and anyone may be
pulled, masters included. But:
- **Masters go last.** The pull order is idle people first, then labourers, then people by
  rising skill in their calling (Novices before Journeymen, before Skilled, before Masters).
  Within a level, the less important work goes first, as now.
- **Nobody loses their standing for it.** Time on the fields during a shortage is marked as
  food duty: their calling's experience doesn't fade while they're there, and their level is
  kept exactly.
- **They go back first.** When food recovers (`ReleaseSurplusFarmers`), people on food duty
  are released before regular farmers, highest skill first, straight back to their calling's
  work if it has a place. If it doesn't, they wait at the head of its call-back list.

### 5. Born into it (family trades, owner's answer)

- **A child is likely to follow a parent's calling.** One base chance for now (about 60 %,
  data), the same in every society. It's a hook: later factors can raise or lower it per child
  (personal stats, when those come; whether the trade has room; a society like Guilds or
  Feudalism). For now, technology does not change it.
- Which parent: the one with the higher skill in their calling. If neither parent has a calling,
  or the chance fails, the child picks their work as now (by need, then affinity).
- A child who follows a calling **starts as an Apprentice**: they learned at home (half a year
  of experience per year from age 8 until adulthood, capped).
- The household shows its **family trade** ("the smiths of Ashmere") once two generations have
  worked it.
- **Inclinations** (a person leaning towards a kind of work by temperament) are **left for
  later**, to come with personal stats (owner's answer). Nothing in this plan requires them.
  Any adult can take any work.

### 6. Masters teach

A trade with masters learns faster: a newcomer's experience grows faster while the trade has a
master for every few apprentices (data, e.g. 1 per 5, up to x1.5). With Guilds this rises further
(formal apprenticeship). Without masters (all lost to plague) a trade learns slowly again.

### 7. Family names and trade surnames (owner: "if there's a good method, but be careful")

**Today** every person gets a random first name and a random last name at birth
(`Character.GenerateFullName`, from `TextFile/CharacterFirstNames` and `CharacterLastNames`).
Brothers don't share a surname, and nothing in a name means anything. The UI finds a person by
their full name (`GameTextDisplay`).

**Proposed method**, in two steps:
1. **Family names are inherited.** Founders keep a random surname. A child takes the surname of
   the parent whose calling they follow, or else of the parent in whose household they're born.
   Given names stay random.
2. **A trade surname is earned, once, by a family line.** When someone reaches **Skilled** in a
   calling they inherited (the second generation in the trade), and the race keeps records
   (knows **Writing**), that person and their children from then on take the trade's surname:
   Smith, Potter, Weaver, Cooper (carpenter), Fletcher, Mason (builder), Tanner, Brewer,
   Shepherd, Fisher, Hunter... Data: per kind of work, a short list of surnames in
   `professions.json`, picked by the race's naming style. Once given, it's kept, like real
   surnames: a Smith who becomes a farmer is still a Smith. Siblings already grown keep their
   old surname, so a family can split into the Smiths and the rest.

**Being careful:**
- **Never touch the simulation's random numbers.** Names are drawn from the shared stream
  today, so changing how names are drawn would change every run (as tile claims showed).
  Names move to their own random generator, seeded from the world seed. A run is the same
  with or without trade surnames.
- **No gameplay effect.** A surname never changes skill, jobs or anything else. It's flavour
  and a record of the family's past.
- **Not everyone becomes a Smith.** Only lines that keep a trade for two generations and reach
  Skilled get one, and only after Writing. The timeline counts how many families have a trade
  surname, so we can check it stays a minority (aim under about a third).
- **Find people by id, not name.** As inherited surnames make more people share names, the
  character lookup in `GameTextDisplay` moves to a per-character id.
- **Neutral names only.** Plain trade words fitting a fantasy world, per race style (a race
  could use "Ironhand" for a smith line instead of "Smith"). No real-world family or ethnic name
  lists.

## Data

`Races/Work/professions.json`, checked against `trades.json`, like buildings:
- Each kind of work: `masterYears`, `related` (kind -> share), titles per level if not
  "<level> <trade title>", `surnames` (by naming style).
- Skill multipliers per level (0.8 Novice to 1.3 Master), fade rate, inherit chance (0.6), the
  apprenticeship from age 8.

## On screen

- Character details (`GameTextDisplay`): calling and level ("Journeyman Potter, 4 years"),
  the work they've done, a parent's trade if they followed it, "on food duty" while pulled to
  the fields.
- Races tab: masters and skill per trade ("smith 72 (9 masters)"), job changes per worker a
  year, families with a trade surname.
- Timeline: `churn` (changes of kind of work per worker-year), `skill%` (average skill
  multiplier of workers), `masters`, `tradeNames%`, and events such as "first master smith".

## Build order (phases, each committed and tested)

1. **Measure:** turn the probe into `JobChurnMonitor` (the numbers above for any seed and race).
   Record a baseline for seeds 1-3.
2. **Experience and callings:** track experience per person and kind, levels and titles, on
   screen. No effect on the simulation yet.
3. **Skill counts:** the multipliers (0.8-1.3) on yield, goods, services, building, practice.
   Retune if races outgrow the old balance (the multiplier averages about 1 for a typical
   workforce).
4. **Fit-based assignment:** affinity in every assignment and removal, the switching cost,
   calling idle workers back, masters last to the fields with food duty keeping their level.
   Target: craft and builder spells measured in years, not months; food workers still follow
   the food balance; no rise in hunger or idle share.
5. **Family trades:** children following a parent (60 %), apprentices from childhood, family
   trade on the household.
6. **Masters teach, guilds:** the mentoring speed-up.
7. **Names:** names on their own random generator (check runs are unchanged), inherited family
   names, trade surnames after Writing, lookup by id.
8. **Tune and document** (`PROFESSIONS.md`): churn, skill and growth against the baseline on
   seeds 1-3; per-character performance (big races have 15-20k people).

## Owner's answers (2026-10-09)

1. **How much skill matters:** 0.8 to 1.3 is fine.
2. **Born into it:** a child is likely to follow a parent, and other factors may change that
   later. Built as one base chance (about 60 %) with a hook for those factors.
3. **Who can do what:** comes later with personal stats; forget it for now. Inclinations are
   left for that stage too.
4. **Famine:** masters can be pulled to the fields if food is needed, last of all, and must
   not lose their master status when they come back.
5. **Surnames:** yes, if the method is good and careful. Method above (section 7), for the
   owner to confirm before phase 7.
