"""The acceptance figures of docs/REAL_WORLD_PLAN.md (L1-L7, S1-S5) that realism.ps1's table doesn't hold.

    py sim/reference/realism_extra.py OUT [--base BASELINE_OUT]

OUT is a folder realism.ps1 has run into (OUT/runs/seed-N); BASELINE_OUT one made before the packages, for trade and
technology. Writes OUT/extra.md. Reads only.
"""
import collections
import csv
import pathlib
import statistics
import sys

YEARS = (25, 50, 100, 150)
TIERS = ("Camp", "Village", "Town", "City", "Great City")


def table(path):
    with open(path, encoding="utf-8-sig", newline="") as f:
        return list(csv.DictReader(f))


def num(value):
    try:
        return float(value)
    except (TypeError, ValueError):
        return 0.0


def load(folder):
    seeds = {}
    for d in sorted((pathlib.Path(folder) / "runs").glob("seed-*")):
        files = {"timeline": "timeline.csv", "events": "timeline-events.csv", "land": "realism.csv", "towns": "realism-towns.csv",
                 "race": "realism-race.csv", "world": "realism-world.csv", "end": "realism-end.csv"}
        seeds[int(d.name[5:])] = {k: table(d / v) if (d / v).exists() and k != "events" else [] for k, v in files.items()}
        lines = (d / "timeline-events.csv").read_text(encoding="utf-8-sig").splitlines()[1:]
        seeds[int(d.name[5:])]["events"] = [(line.split(",", 2)) for line in lines]
    return seeds


def at(rows, year):
    return [r for r in rows if int(r["year"]) == year]


def mean(values):
    values = [v for v in values if v is not None]
    return sum(values) / len(values) if values else None


def show(value, digits=0):
    return "n/a" if value is None else f"{value:,.{digits}f}"


def share(part, whole):
    return 100 * part / whole if whole else None


def main():
    out = pathlib.Path(sys.argv[1])
    seeds = load(out)
    base = load(sys.argv[sys.argv.index("--base") + 1]) if "--base" in sys.argv else {}
    md = ["# The other figures", ""]

    def head(title, columns):
        md.extend(["", f"## {title}", "", "| " + " | ".join(columns) + " |", "|" + "---|" * len(columns)])

    def row(*cells):
        md.append("| " + " | ".join(str(c) for c in cells) + " |")

    by_year = ["Figure"] + [f"Year {y}" for y in YEARS]

    # ---- Per seed ----
    head("Per seed at year 150", ["Figure"] + [f"Seed {s}" for s in seeds] + ["Mean"])

    def per_seed(name, value, digits=0):
        values = [value(d) for d in seeds.values()]
        row(name, *[show(v, digits) for v in values], show(mean(values), max(digits, 1)))

    per_seed("People", lambda d: sum(num(r["pop"]) for r in at(d["timeline"], 150)))
    per_seed("Settlements", lambda d: len(at(d["towns"], 150)))
    per_seed("Median settlement, people", lambda d: statistics.median([num(r["people"]) for r in at(d["towns"], 150)]))
    per_seed("Largest settlement", lambda d: max(num(r["people"]) for r in at(d["towns"], 150)))
    per_seed("Extinctions", lambda d: sum(e[2] == "EXTINCT" for e in d["events"]))
    for kind, test in (("Hunger (settlement)", lambda t: t.startswith("HUNGER")), ("Droughts", lambda t: t == "DROUGHT"), ("Blights", lambda t: t == "BLIGHT")):
        per_seed(f"Famine events: {kind}", lambda d: sum(test(e[2]) for e in d["events"]))
    per_seed("Deaths by hunger", lambda d: sum(num(r["d.hunger"]) for r in d["timeline"] if int(r["year"]) <= 150))
    md.append("")
    md.append("Extinct: " + ("; ".join(f"seed {s}: {e[0]} in year {e[1]}" for s, d in seeds.items() for e in d["events"] if e[2] == "EXTINCT") or "none"))

    # ---- Settlements ----
    head("Settlements by derived tier (mean of seeds)", ["Tier"] + [f"Year {y}" for y in YEARS])
    for tier, name in enumerate(TIERS, 1):
        row(name, *[show(mean([sum(int(r["tier"]) == tier for r in at(d["towns"], y)) for d in seeds.values()]), 1) for y in YEARS])

    head("Where the biggest are: the five biggest of each seed, against all settlements (%)", by_year)
    for name, test in (("on a river or lake", lambda r: r["river"] == "1"), ("on the coast", lambda r: r["coast"] == "1"),
                       ("on a river, lake or coast", lambda r: r["river"] == "1" or r["coast"] == "1"), ("with a road", lambda r: r["road"] == "1"),
                       ("inland with no river or road", lambda r: r["river"] == "0" and r["coast"] == "0" and r["road"] == "0")):
        big, every = [], []
        for y in YEARS:
            tops = [r for d in seeds.values() for r in sorted(at(d["towns"], y), key=lambda r: -num(r["people"]))[:5]]
            all_ = [r for d in seeds.values() for r in at(d["towns"], y)]
            big.append(share(sum(map(test, tops)), len(tops)))
            every.append(share(sum(map(test, all_)), len(all_)))
        row(name, *[f"{show(b)} (all: {show(e)})" for b, e in zip(big, every)])

    # ---- People ----
    head("Food workers, % of those at work", by_year)
    for name, wanted in (("races with neither iron nor the plough", False), ("races with iron or the plough", True)):
        cells = []
        for y in YEARS:
            food = jobs = 0.0
            for d in seeds.values():
                flags = {r["race"]: r["plough"] == "1" or r["iron"] == "1" for r in at(d["race"], y)}
                for r in at(d["land"], y):
                    if flags.get(r["race"]) == wanted:
                        food += num(r["food_jobs"])
                        jobs += num(r["jobs"])
            cells.append(show(share(food, jobs), 1))
        row(name, *cells)

    head("Urban births per death", ["Figure"] + ["Years 1-50", "51-100", "101-150"])
    for name, urban, sanitary in (("tier 3+, before wells and sanitation", lambda r: int(r["tier"]) >= 3, False),
                                  ("tier 3+, with either", lambda r: int(r["tier"]) >= 3, True),
                                  ("120+ people, before wells and sanitation", lambda r: num(r["people"]) >= 120, False),
                                  ("120+ people, with either", lambda r: num(r["people"]) >= 120, True),
                                  ("villages under 120, all", lambda r: num(r["people"]) < 120, None)):
        cells = []
        for low in (1, 51, 101):
            births = deaths = 0.0
            for d in seeds.values():
                flags = {(r["race"], r["year"]): r["wells"] == "1" or r["sanitation"] == "1" for r in d["race"]}
                for r in d["towns"]:
                    if low <= int(r["year"]) < low + 50 and urban(r) and (sanitary is None or flags.get((r["race"], r["year"])) == sanitary):
                        births += num(r["births"])
                        deaths += num(r["deaths"])
            cells.append(f"{show(births / deaths if deaths else None, 2)} ({show(deaths)} deaths)")
        row(name, *cells)

    head("Specialists (sum over races, mean of seeds)", by_year)
    for name, value in (("craft and service jobs", lambda r: num(r["specialists"])), ("specialists the surplus could feed", lambda r: num(r["surplus_fed"]))):
        row(name, *[show(mean([sum(value(r) for r in at(d["race"], y)) for d in seeds.values()])) for y in YEARS])
    row("builder jobs", *[show(mean([sum(num(r["builder_jobs"]) for r in at(d["land"], y)) for d in seeds.values()]), 1) for y in YEARS])
    row("of them on land", *[show(mean([sum(num(r["land_builder_jobs"]) for r in at(d["land"], y)) for d in seeds.values()]), 1) for y in YEARS])

    # ---- Trade and technology ----
    head("Trade and technology (mean of seeds; baseline in brackets)", by_year)

    def both(name, value, digits=0):
        cells = []
        for y in YEARS:
            now = mean([value(d, y) for d in seeds.values()])
            was = mean([value(d, y) for d in base.values()]) if base else None
            cells.append(f"{show(now, digits)} ({show(was, digits)})")
        row(name, *cells)

    def techs(d, y):
        return mean([num(r["techs"]) for r in at(d["timeline"], y) if num(r["pop"]) > 0])

    both("technologies a living race knows", techs, 1)
    for column, name in (("exports", "exports that year"), ("market", "market that year")):
        both(name, lambda d, y, c=column: sum(num(r[c]) for r in at(d["timeline"], y)))

    head("Food loads carried that year, by mode (sum over seeds)", by_year)
    for mode in ("porter", "pack", "cart", "road", "boat", "ship"):
        row(mode, *[show(sum(num(r["load_" + mode]) for d in seeds.values() for r in at(d["race"], y))) for y in YEARS])
    md.append("")
    md.append("Roads laid for trade, all seeds: " + str(sum(r["kind"] == "built" and r["what"] == "road" for d in seeds.values() for r in d["end"])))

    # ---- Land ----
    head("Fallow: share of field slots resting that year, %", by_year)
    for name, level in (("no crop rotation", 0), ("crop rotation", 1), ("rotation and selective breeding", 2)):
        cells = []
        for y in YEARS:
            fields = resting = 0.0
            for d in seeds.values():
                for r in at(d["race"], y):
                    has = 0 if r["crop_rotation"] == "0" else 2 if r["selective_breeding"] == "1" else 1
                    if has == level:
                        fields += num(r["field_slots"])
                        resting += num(r["resting_slots"])
            cells.append(f"{show(share(resting, fields), 1)} of {show(fields)}")
        row(name, *cells)

    head("Land slots by state, tiles gone wild, worked out (mean of seeds)", by_year)
    for name in ("standing", "neglected", "scrub", "young", "wild_tiles", "exhausted", "seams_out"):
        row(name.replace("_", " "), *[show(mean([num(r[name]) for d in seeds.values() for r in at(d["world"], y)])) for y in YEARS])

    head("Built slots by kind (mean of seeds)", by_year)
    for column in next(iter(seeds.values()))["world"][0]:
        if column.startswith("sites_"):
            row(column[6:], *[show(mean([num(r[column]) for d in seeds.values() for r in at(d["world"], y)])) for y in YEARS])

    head("Herds (mean of seeds)", by_year)
    for name in ("animals", "cattle", "sheep", "pigs", "horses", "herds"):
        row(name, *[show(mean([num(r[name]) for d in seeds.values() for r in at(d["world"], y)])) for y in YEARS])
    row("herd food, % of food brought in", *[show(mean([100 * num(r["herd_food_share"]) for d in seeds.values() for r in at(d["race"], y)]), 1) for y in YEARS])
    changes = {s: [(num(b["animals"]) / num(a["animals"]) - 1, b["year"]) for a, b in zip(d["world"], d["world"][1:]) if num(a["animals"]) >= 50]
               for s, d in seeds.items()}
    md.append("")
    md.append("Animals in the world, change a year: median " + "; ".join(f"seed {s} {100 * statistics.median([c for c, _ in v]):+.1f}%" for s, v in changes.items() if v)
              + ". Worst year: " + "; ".join(f"seed {s} {100 * min(v)[0]:+.0f}% (year {min(v)[1]})" for s, v in changes.items() if v) + ".")

    head("Shocks, all years", ["Shock"] + [f"Seed {s}" for s in seeds])
    for kind in ("Drought", "Flood", "Blight", "Raid", "Plague", "Exodus"):
        row(kind, *[sum(r["kind"] == "shock" and r["what"] == kind for r in d["end"]) for d in seeds.values()])

    # ---- Needs and life ----
    head("Buildings from need standing at year 150 (all seeds)", ["Building", "Standing", "Years from need to building, median", "Longest", "Without a need"])
    ids = sorted({r["what"] for d in seeds.values() for r in d["end"] if r["kind"] in ("built", "unneeded")})
    for what in ids:
        lags = [num(r["value"]) / 360 for d in seeds.values() for r in d["end"] if r["kind"] == "built" and r["what"] == what]
        unneeded = sum(r["kind"] == "unneeded" and r["what"] == what for d in seeds.values() for r in d["end"])
        row(what, len(lags) + unneeded, show(statistics.median(lags), 1) if lags else "n/a", show(max(lags), 1) if lags else "n/a", unneeded)

    head("The life of settlements (all years)", ["Figure"] + [f"Seed {s}" for s in seeds])
    row("abandoned", *[sum(r["kind"] == "town" and num(r["value"]) >= 0 for r in d["end"]) for d in seeds.values()])
    row("declining at year 150", *[show(sum(num(r["declining"]) for r in at(d["race"], 150))) for d in seeds.values()])
    row("capital moves", *[show(sum(num(r["capital_moves"]) for r in at(d["race"], 150))) for d in seeds.values()])
    row("races whose capital moved", *[sum(num(r["capital_moves"]) > 0 for r in at(d["race"], 150)) for d in seeds.values()])
    for purpose in ("first", "land", "crowding", "ore", "wood", "luxury", "trade", "split"):
        row(f"founded: {purpose}", *[sum(r["kind"] == "town" and r["what"] == purpose for r in d["end"]) for d in seeds.values()])

    (out / "extra.md").write_text("\n".join(md) + "\n", encoding="utf-8")
    print("\n".join(md))


main()
