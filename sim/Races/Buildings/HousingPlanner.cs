using System;
using System.Collections.Generic;
using System.Linq;

// Monthly housing for one race. Houses are built only when someone needs one; there is no cap.
//   1. Households larger than their house split: a grown child's couple (with their children)
//      moves out first, then a grown single.
//   2. Empty houses are filled: homeless households first (largest first), then couples who
//      live with family and want their own home.
//   3. New houses are started for every homeless household, and, while wood is plentiful, for
//      couples who want to move out. Each is the roomiest house the race can build.
//   4. Builder jobs are matched to the sites (see BuilderWorkforce), and wood/ore gathering is
//      raised while sites wait for materials.
public class HousingPlanner
{
    // Wood in store beyond what sites still need, in houses' worth, before couples may move out by choice.
    public const float SpareWoodHouses = 2f;

    public BuilderWorkforce Builders { get; } = new BuilderWorkforce();

    // Last month's picture, for the counters and the timeline.
    public int HomelessPeople { get; private set; }
    public int HomelessHouseholds { get; private set; }
    public int CrowdedHouseholds { get; private set; }
    public int CouplesWaiting { get; private set; }

    public void Update(RaceManager race)
    {
        foreach (Town town in race.buildingManager.AllTowns) race.livingGroupMovement.UpdateHouseOccupancyStatus(race, town);
        var adults = new HashSet<Character>(race.aliveCharacters.Adults);
        DropSettledCouples(race, adults);

        SplitCrowdedHouseholds(race, adults);
        MoveIntoFreeHouses(race, adults);

        BuildingDefinition best = BuildingCatalogue.Standard.BestHouse(race, race.Capital);
        bool plentifulWood = race.buildingManager.AllTowns.Any(t => PlentifulWood(race, t, best));
        StartNeededHouses(race, best, plentifulWood);
        // Fields, pasture and camps the settlements want (see LandPlanner).
        LandPlanner.Update(race);
        // Workplaces and civic buildings (see TownPlanner).
        race.works?.Update(race);

        // Food land is staffed first, as people eat before they are housed; then logging camps (small, and houses need the wood),
        // then houses, so families aren't left homeless for a temple or a mine.
        int Rank(BuildingDefinition b) =>
            b.IsLand && global::Sites.Feeds(b.SiteKind) ? 0 : b.IsLand && b.SiteKind == "logging" ? 1 : b.IsHouse ? 2 : 3;
        List<Construction> sites = Sites(race).OrderBy(s => Rank(s.building.Definition)).ToList();
        // Out of season the land waits, and the builders stay on the houses.
        bool landSeason = global::Sites.BuildingSeason(race);
        foreach (Construction site in sites.Where(s => !landSeason && s.building.Definition.IsLand)) Builders.StandDown(race, site);
        Builders.Update(race, sites.Where(s => landSeason || !s.building.Definition.IsLand).ToList(), BuilderPriority());
        // Roads get the builders the sites leave over.
        Roads.Staff(race, BuilderWorkforce.Capacity(race) - sites.Sum(s => s.jobs.Count));
        foreach (Town town in race.buildingManager.AllTowns)
            SetMaterialPriorities(town, sites.Where(s => s.town == town).ToList(), PlentifulWood(race, town, best));

        var groups = race.livingTogetherManager.LivingGroups;
        HomelessPeople = groups.Where(g => !g.IsHoused).Sum(g => g.Members.Count);
        CrowdedHouseholds = groups.Count(g => g.IsHoused && g.CurrentHome != null && g.Members.Count > g.CurrentHome.Capacity);
    }

    public static List<Construction> Sites(RaceManager race) =>
        race.buildingManager.AllTowns.SelectMany(t => t.constructionsInProgress).ToList();

    private int BuilderPriority() => Math.Clamp(10 + 5 * HomelessHouseholds, 10, 40);

    // ---- 1. Crowded households ----

    private void SplitCrowdedHouseholds(RaceManager race, HashSet<Character> adults)
    {
        foreach (LivingGroup group in race.livingTogetherManager.LivingGroups.ToList())
        {
            if (!group.IsHoused || group.CurrentHome == null) continue;
            while (group.Members.Count > group.CurrentHome.Capacity)
            {
                List<Character> movers = PickMovers(race, group, adults);
                if (movers == null) break;
                MoveToNewHousehold(race, movers, null, null);
            }
        }
    }

    // Who leaves a crowded household: the youngest couple that isn't the household's eldest, with
    // their children; else the eldest grown single who isn't one of the heads, with their children.
    public static List<Character> PickMovers(RaceManager race, LivingGroup group, HashSet<Character> adults)
    {
        var members = group.Members;
        var grown = members.Where(adults.Contains).ToList();
        if (grown.Count < 2) return null;

        var couples = new List<Character[]>();
        var paired = new HashSet<Character>();
        foreach (Character c in grown)
        {
            Character partner = c.LinkManager.LinkedCharacter;
            if (!c.LinkManager.IsLinked || partner == null || !members.Contains(partner) || paired.Contains(c)) continue;
            paired.Add(c);
            paired.Add(partner);
            couples.Add(new[] { c, partner });
        }
        int Age(Character[] pair) => pair.Max(c => c.Data.age);

        Character[] heads = couples.OrderByDescending(Age).FirstOrDefault() ?? new[] { grown.OrderByDescending(c => c.Data.age).First() };
        List<Character> leaving;
        Character[] movingCouple = couples.Where(p => p != heads).OrderBy(Age).FirstOrDefault();
        if (movingCouple != null)
        {
            leaving = movingCouple.ToList();
        }
        else
        {
            Character single = grown.Where(c => !heads.Contains(c) && !(c.LinkManager.IsLinked && members.Contains(c.LinkManager.LinkedCharacter)))
                                    .OrderByDescending(c => c.Data.age).FirstOrDefault();
            if (single == null) return null;
            leaving = new List<Character> { single };
        }

        var descendants = race.livingGroupMovement.GetDescendants(leaving);
        var movers = members.Where(m => leaving.Contains(m) || (descendants.Contains(m) && !adults.Contains(m))).ToList();
        return movers.Count < members.Count ? movers : null;
    }

    // Takes people out of their household into a new one, housed in `home` or homeless.
    private static LivingGroup MoveToNewHousehold(RaceManager race, List<Character> movers, Building home, Town town)
    {
        // Until housed, they stay in the settlement they lived in.
        var group = new LivingGroup(new List<Character>(), false) { Town = movers.Count > 0 ? Settlements.HomeOf(movers[0], race) : null };
        race.livingTogetherManager.LivingGroups.Add(group);
        foreach (Character c in movers) race.livingTogetherManager.MoveCharacterBetweenGroups(c, group);
        race.CoupleLookingForHome.RemoveAll(couple => couple.characters.All(movers.Contains));
        if (home != null)
        {
            home.SetOccupantGroup(group);
            town.OccupyHouse(home);
        }
        return group;
    }

    // ---- 2. Moving into empty houses ----

    private void MoveIntoFreeHouses(RaceManager race, HashSet<Character> adults)
    {
        var free = race.buildingManager.AllTowns.SelectMany(t => t.UnoccupiedHouse.Select(h => (town: t, home: h))).ToList();

        // The homeless take a house in the settlement they live in.
        Town capital = race.Capital;
        foreach (LivingGroup group in race.livingTogetherManager.LivingGroups.Where(g => !g.IsHoused && g.Members.Count > 0)
                                         .OrderByDescending(g => g.Members.Count).ToList())
        {
            Town own = group.Town ?? capital;
            var here = free.Where(f => f.town == own).ToList();
            if (here.Count == 0) continue;
            var (town, home) = TakeBestFit(here, group.Members.Count);
            free.Remove((town, home));
            home.SetOccupantGroup(group);
            town.OccupyHouse(home);
        }

        foreach (Couple couple in race.CoupleLookingForHome.ToList())
        {
            if (free.Count == 0) break;
            List<Character> movers = CoupleWithChildren(race, couple, adults);
            var (town, home) = TakeBestFit(free, movers.Count);
            MoveToNewHousehold(race, movers, home, town);
        }
    }

    // The smallest free house that fits, else the biggest.
    private static (Town, Building) TakeBestFit(List<(Town town, Building home)> free, int people)
    {
        var fits = free.Where(f => f.home.Capacity >= people).OrderBy(f => f.home.Capacity).ToList();
        var pick = fits.Count > 0 ? fits[0] : free.OrderByDescending(f => f.home.Capacity).First();
        free.Remove(pick);
        return pick;
    }

    private static List<Character> CoupleWithChildren(RaceManager race, Couple couple, HashSet<Character> adults)
    {
        LivingGroup current = couple.characters[0].Data.LivingGroup;
        var descendants = race.livingGroupMovement.GetDescendants(couple.characters);
        return (current?.Members ?? couple.characters)
            .Where(m => couple.characters.Contains(m) || (descendants.Contains(m) && !adults.Contains(m)))
            .ToList();
    }

    // A couple stops looking once they have a home of their own (just them and their children).
    private static void DropSettledCouples(RaceManager race, HashSet<Character> adults)
    {
        race.CoupleLookingForHome.RemoveAll(couple =>
        {
            if (couple.characters.Count < 2) return true;
            LivingGroup group = couple.characters[0].Data.LivingGroup;
            return group != null && group.IsHoused && group.Members.Count == CoupleWithChildren(race, couple, adults).Count;
        });
    }

    // ---- 3. New houses ----

    private void StartNeededHouses(RaceManager race, BuildingDefinition best, bool plentifulWood)
    {
        var homeless = race.livingTogetherManager.LivingGroups.Where(g => !g.IsHoused && g.Members.Count > 0 && !IsLoneFounder(g)).ToList();
        HomelessHouseholds = homeless.Count;
        CouplesWaiting = race.CoupleLookingForHome.Count;

        List<Construction> sites = Sites(race).Where(s => s.building.Definition.IsHouse).ToList();
        int maxSites = Math.Max(1, BuilderWorkforce.Capacity(race) / best.Builders);

        // A house for each homeless household, in the settlement it lives in.
        Town capital = race.Capital;
        // One started for them that waits for what nobody there is gathering is built of what there is instead.
        foreach (Town town in homeless.Select(g => g.Town ?? capital).Distinct().ToList())
        {
            foreach (Construction site in town.constructionsInProgress
                         .Where(c => c.building.Definition.IsHouse && c.progress == 0 && c.waitingForMaterials).ToList())
            {
                BuildingDefinition now = HouseNow(race, town, site);
                if (now != site.building.Definition) Replace(race, town, site, now);
            }
        }
        foreach (var group in homeless.GroupBy(g => g.Town ?? capital))
        {
            Town town = group.Key;
            int missing = group.Count() - town.UnoccupiedHouse.Count - town.constructionsInProgress.Count(c => c.building.Definition.IsHouse);
            for (int i = 0; i < missing && sites.Count < maxSites; i++)
            {
                sites.Add(race.buildingManager.StartHouse(town, HouseNow(race, town)));
            }
        }

        // Couples who want a home of their own, while wood is plentiful.
        int wanted = HomelessHouseholds + (plentifulWood ? CouplesWaiting : 0);
        int freeHouses = race.buildingManager.AllTowns.Sum(t => t.UnoccupiedHouse.Count);
        int toStart = Math.Min(wanted - sites.Count - freeHouses, maxSites - sites.Count);

        for (int i = 0; i < toStart; i++)
        {
            // New houses go to the settlement with the most room (beds, built and being built,
            // against what it can support), so a newly founded camp fills up first
            // and people don't pile into an overcrowded one while another has room.
            Town town = race.buildingManager.AllTowns
                .OrderBy(t => (t.Beds + t.constructionsInProgress.Sum(c => c.building.Capacity)) / Settlements.Capacity(t)).First();
            race.buildingManager.StartHouse(town, BuildingCatalogue.Standard.BestHouse(race, town));
        }
    }

    // The roomiest house a family without one can have built now: of what is in the store beyond what the other sites are
    // owed, or of what someone is at work gathering. A wood job nobody works (everyone is after food) brings in no timber;
    // the house of no materials can always be had.
    private static BuildingDefinition HouseNow(RaceManager race, Town town, Construction instead = null)
    {
        bool Had(string material, int amount) =>
            BuildingMaterial.Stock(town.Store, material)
            - town.constructionsInProgress.Where(c => c != instead).Sum(c => c.CostOf(material) - c.paid.GetValueOrDefault(material)) >= amount
            || race.jobManager.activeJobs.Any(j => j.AssignedCharacter != null && (material == BuildingMaterial.Wood ? j.ResourceType is GameResource.MainWood or GameResource.BonusWood
                                                        : j.ResourceType is GameResource.MainOre or GameResource.BonusOre)
                                                   && JobManager.Fits(j, town));
        return BuildingCatalogue.Standard.Houses
            .Where(h => BuildingCatalogue.Standard.Unlocked(h, race.technology) && h.Cost.All(c => Had(c.Key, c.Value)))
            .OrderByDescending(h => h.Capacity)
            .First();
    }

    private static void Replace(RaceManager race, Town town, Construction site, BuildingDefinition with)
    {
        foreach (Job job in site.jobs.ToList()) race.jobManager.RemoveJob(race, job);
        site.jobs.Clear();
        if (site.company != null) site.company.Site = null;
        town.constructionsInProgress.Remove(site);
        race.buildingManager.StartHouse(town, with);
    }

    // The founders arrive as singles; they pair up rather than each getting a house.
    private static bool IsLoneFounder(LivingGroup group) =>
        group.Members.Count == 1 && group.Members[0].FamilyRelations.Parents.Count == 0 && !group.Members[0].LinkManager.IsLinked;

    // A settlement with wood in store beyond what its own sites still need.
    private static bool PlentifulWood(RaceManager race, Town town, BuildingDefinition best)
    {
        int owed = town.constructionsInProgress.Sum(s => s.CostOf(BuildingMaterial.Wood) - s.paid.GetValueOrDefault(BuildingMaterial.Wood));
        int houseWood = Math.Max(1, best.Cost.GetValueOrDefault(BuildingMaterial.Wood));
        return town.Store.Wood >= owed + SpareWoodHouses * houseWood;
    }

    // ---- 4. Materials ----

    // A settlement whose sites wait for wood or ore gathers more of it.
    private static void SetMaterialPriorities(Town town, List<Construction> sites, bool plentifulWood)
    {
        foreach (string material in BuildingMaterial.All)
        {
            var needing = sites.Where(s => s.building.Definition.Cost.ContainsKey(material)).ToList();
            float? priority =
                needing.Any(s => s.waitingForMaterials) ? 1.5f :
                needing.Count > 0 ? 1.0f :
                material == BuildingMaterial.Wood ? (plentifulWood ? 0.25f : 0.5f) :
                null; // ore keeps what the food state gave it
            if (priority == null) continue;
            GameResource main = BuildingMaterial.Resource(material);
            town.Store.AdjustResourcePriority(main, priority.Value);
            town.Store.AdjustResourcePriority(main == GameResource.MainOre ? GameResource.BonusOre : GameResource.BonusWood, priority.Value);
        }
    }
}
