using RaceProgression.Compat;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using static BuildingManager;
using static ResourceManager;

public class CharacterFunctions
{
    public void SpawnInitialCharacters(RaceManager raceManager, TimeCounter timeCounter)
    {
        raceManager.hasSpawnedInitialCharacters = true;
        SpawnCharacters(raceManager, timeCounter, 5, null, null, Gender.Male);
        SpawnCharacters(raceManager, timeCounter, 5, null, null, Gender.Female);

        // The founders arrive as young adults (they used to be newborns, so a race had no
        // workers or parents for its first generation and starved).
        RaceProperties props = raceManager.raceProperties;
        int spread = System.Math.Max(2, props.LifeSpan / 10);
        foreach (Character founder in raceManager.aliveCharacters.Characters)
        {
            founder.Data.age = Rng.Range(props.BirthingAge, props.BirthingAge + spread + 1);
        }
        UpdateAdultStatus(raceManager);
        UpdateWorkingStatus(raceManager);
        Debug.Log("spawned initial Characters");

        // Assuming initial characters are considered homeless and part of a larger homeless group
        //List<Character> initialHomelessGroup = new List<Character>(raceManager.Characters);

        CreateInitialHomes(raceManager);
        if (raceManager.spawnPoint != null) raceManager.jobManager?.FoundSpawnLand(raceManager);
        UpdateCounterText(raceManager);
    }

    private void CreateInitialHomes(RaceManager raceManager)
    {
        Town initialTown = raceManager.buildingManager.StartingTown;
        for (int i = 0; i < 5; i++)
        {
            // The founders arrive with simple mud huts (no technology or materials needed).
            Building newHome = new Building(BuildingCatalogue.Standard.Get("mud_hut"));
            initialTown.AddUnoccupiedHouse(newHome);
        }
    }

    public void SpawnCharacters(RaceManager raceManager, TimeCounter timeCounter, int numCharacters, Character parent1, Character parent2, Gender? specifiedGender = null)
    {
        for (int i = 0; i < numCharacters; i++)
        {
            Character newCharacter = new Character(raceManager, parent1, parent2, timeCounter, specifiedGender);
            
            raceManager.aliveCharacters.Characters.Add(newCharacter);
            raceManager.aliveCharacters.Children.Add(newCharacter);
            raceManager.aliveCharacters.NotWorkers.Add(newCharacter);
        }
    }

    public void UpdateAdultThings(RaceManager raceManager)
    {
        List<Character> AdultCopy = new List<Character>(raceManager.aliveCharacters.Adults);
        foreach (Character character in AdultCopy)
        {
            if (character.LinkManager.IsLinked)
            {
                ProcessBirth(character, raceManager);
            }
            else
            {
                ProcessLinking(character, raceManager);
            }
        }
    }

    public void ProcessBirth(Character character, RaceManager raceManager)
    {
        if (CanGiveBirth(raceManager, character))
        {
            character.LastBirthDay = raceManager.timeCounter.totalDays;
            SpawnCharacters(raceManager, raceManager.timeCounter, 1, character, character.LinkManager.LinkedCharacter, null);
        }
    }

    public void ProcessLinking(Character character, RaceManager raceManager)
    {
        // A 0.2% chance a day of looking for a partner.
        if (Rng.Range(0, 1000) < 2)
        {
            Character closestCharacter = FindAcceptableCharacter(raceManager, character);
            if (closestCharacter != null)
            {
                character.LinkManager.Link(raceManager, character, closestCharacter);
            }
        }
    }

    public Character FindAcceptableCharacter(RaceManager raceManager, Character currentCharacter)
    {
        Character closestCharacter = null;
        float closestAgeDifference = Mathf.Infinity;

        // People meet where they are (Travel.MeetingSpot): in a settlement, those in it or one within
        // Travel.MeetDays of it; away, those at the same site, in the same party, porters or
        // carriers, or on the same tile of the road. The couple's home is one of theirs, and the
        // other walks there once back.
        Travel travel = raceManager.travel;
        object spot = travel.MeetingSpot(currentCharacter);
        if (spot == null) return null;
        HashSet<Town> meeting = spot is Town here ? travel.MeetingPlaces(here) : null;
        var away = raceManager.aliveCharacters.OnExpedition;

        // Find the unlinked adult of the opposite gender closest in age, excluding close family
        foreach (Character otherCharacter in raceManager.aliveCharacters.Adults)
        {
            // Cheap checks first; the family lists are only searched for a closer match.
            if (otherCharacter == currentCharacter || otherCharacter.LinkManager.IsLinked
                || otherCharacter.Data.gender == currentCharacter.Data.gender) continue;

            float ageDifference = Mathf.Abs(otherCharacter.Data.age - currentCharacter.Data.age);
            if (ageDifference >= closestAgeDifference) continue;
            if (meeting != null)
            {
                Town there = travel.SettlementOf(otherCharacter);
                if (there == null || !meeting.Contains(there)) continue;
            }
            // Away from settlements, only others away can be there (checked before the slower lookup).
            else if (!away.Contains(otherCharacter) || !Equals(travel.MeetingSpot(otherCharacter), spot)) continue;

            bool isFamilyMember = currentCharacter.FamilyRelations.Parents.Contains(otherCharacter) ||
                              currentCharacter.FamilyRelations.Children.Contains(otherCharacter) ||
                              currentCharacter.FamilyRelations.Siblings.Contains(otherCharacter) ||
                              currentCharacter.FamilyRelations.StepSiblings.Contains(otherCharacter);
            if (isFamilyMember) continue;

            closestAgeDifference = ageDifference;
            closestCharacter = otherCharacter;
        }

        return closestCharacter;
    }

    // Births by the food and work of the mother's settlement (a band too small to lose keeps
    // having children whatever the work).
    private static float BirthModifiers(RaceManager raceManager, Character character)
    {
        TownFood food = Settlements.HomeOf(character, raceManager).FoodState;
        float work = raceManager.aliveCharacters.Characters.Count < RaceManager.SmallBand ? 1f : food.WorkBirthModifier;
        return food.BirthModifier * work * Settlements.StrainBirthFactor(Settlements.HomeOf(character, raceManager));
    }

    public bool CanGiveBirth(RaceManager raceManager, Character character)
    {
        RaceProperties props = raceManager.raceProperties;
        // birthModifier scales the chance: plenty of food means more births, starvation fewer.
        if (character.LinkManager.IsLinked
            && character.Data.gender == Gender.Female
            && character.Data.age <= props.FertileUntilAge
            && character.LinkManager.LinkTime >= props.TimeBeforeCanGiveBirth
            && raceManager.timeCounter.totalDays - character.LastBirthDay >= props.BirthSpacingDays
            && character.FamilyRelations.Children.Count < props.MaximumChildAmount
            && Rng.Range(1, props.BirthStaticChance) <= props.BirthChance * BirthModifiers(raceManager, character) * TechMultiplier(raceManager, TechEffect.BirthRate)
                                                          * (1f - Settlements.BirthLoss(CrowdingAtHome(raceManager, character))))
        {
            return true;
        }
        else
        {
            return false;
        }
    }

    //iterate through the list of children to determine if they are now an adult
    public void UpdateAdultStatus(RaceManager raceManager)
    {
        List<Character> newlyAdults = new List<Character>();

        foreach (Character character in raceManager.aliveCharacters.Children)
        {
                // Check if the child has reached the birthing age to become an adult
                if (character.Data.age >= raceManager.raceProperties.BirthingAge)
                {
                    newlyAdults.Add(character); // Add to temporary list for processing after the loop
                }
        }

        // Process the transition of newly adults from children to adults
        foreach (Character adult in newlyAdults)
        {
            raceManager.aliveCharacters.Children.Remove(adult); // Remove from the children list
            raceManager.aliveCharacters.Adults.Add(adult); // Add to the adults list
            raceManager.SingleLookingForHome.Add(adult);
            adult.Life.Add(adult.timeCounter.totalDays, LifeEventKind.CameOfAge, "Came of age");
        }
    }

    public void UpdateWorkingStatus(RaceManager raceManager)
    {
        foreach (Character character in raceManager.aliveCharacters.NotWorkers.ToList())
        {
            // Check if the NotWorker has reached the working age
            if (character.Data.age >= raceManager.raceProperties.WorkingAge)
            {
                // Directly modify the original list during iteration over its copy
                raceManager.aliveCharacters.NotWorkers.Remove(character);
                raceManager.aliveCharacters.Workers.Add(character);
                raceManager.aliveCharacters.UnEmployed.Add(character);
            }
        }
    }

    public void IncrementAge(RaceManager raceManager)
    {
        foreach (Character character in raceManager.aliveCharacters.Characters)
        {
            character.Data.age++;
            if (character.LinkManager.IsLinked)
            {
                character.LinkManager.LinkTime++;
            }
        }
        UpdateCounterText(raceManager);
    }


    // The day's dead, while the death rolls run: they leave the alive lists in one pass at the end
    // (each List.Remove searched the whole list, which was a fifth of a big race's time).
    private class DeathBatch
    {
        public readonly HashSet<Character> Dead = new HashSet<Character>();
        public readonly List<Character> InOrder = new List<Character>();
        public readonly HashSet<Job> FreedJobs = new HashSet<Job>();
    }
    private DeathBatch deathBatch;

    public void HandleCharacterDeath(RaceManager raceManager)
    {
        // Well-fed settlements have fewer accidents, starving ones more (TownFood.DeathModifier).
        float accidentChance = raceManager.raceProperties.RandomDeathChance * TechMultiplier(raceManager, TechEffect.Accidents);
        deathBatch = new DeathBatch();
        try
        {
            // No copy needed: the dead stay in the list until the rolls are done.
            foreach (Character character in raceManager.aliveCharacters.Characters)
            {
                // Each check only runs if the character survived the previous one. Overcrowded
                // settlements have more accidents and fires.
                Town home = Settlements.HomeOf(character, raceManager);
                float crowding = raceManager.TownCrowding.GetValueOrDefault(home);
                float accident = accidentChance * home.FoodState.DeathModifier;
                if (ProcessRandomDeath(raceManager, character, crowding > 1f ? accident * Settlements.AccidentFactor(crowding) : accident)) continue;
                if (ProcessHuntingDeath(raceManager, character)) continue;
                if (ProcessNaturalDeath(raceManager, character)) continue;
                if (ProcessHungerDeath(raceManager, character, home)) continue;
                // Everyday illness and epidemics (HealthManager.Day worked out today's chances).
                if (raceManager.health != null && raceManager.health.Roll(character, home)) ProcessDeath(raceManager, character, DeathCause.Disease);
            }
        }
        finally
        {
            DeathBatch batch = deathBatch;
            deathBatch = null;
            if (batch.InOrder.Count > 0) RemoveDead(raceManager, batch);
        }
    }

    // A day with more deaths than this (an epidemic) clears the lists in one pass each; fewer are
    // removed one by one, which stops at the first match.
    private const int BatchRemovalDeaths = 8;

    // Takes the day's dead off the alive lists, keeping everyone else in order, as removing them one
    // at a time did.
    private static void RemoveDead(RaceManager raceManager, DeathBatch batch)
    {
        var alive = raceManager.aliveCharacters;
        if (batch.InOrder.Count <= BatchRemovalDeaths)
        {
            foreach (Character character in batch.InOrder)
            {
                alive.Characters.Remove(character);
                if (alive.Adults.Remove(character)) raceManager.deadCharacters.Adults.Add(character);
                else if (alive.Children.Remove(character)) raceManager.deadCharacters.Children.Add(character);
                else Debug.LogError("Character was not part adult or child list");
                if (alive.Workers.Remove(character))
                {
                    if (!alive.Employed.Remove(character)) alive.UnEmployed.Remove(character);
                }
                else alive.NotWorkers.Remove(character);
            }
            raceManager.jobManager.RemoveFreedJobs(batch.FreedJobs);
            return;
        }
        HashSet<Character> dead = batch.Dead;
        alive.Characters.RemoveAll(dead.Contains);
        var wereAdults = new HashSet<Character>();
        var wereChildren = new HashSet<Character>();
        alive.Adults.RemoveAll(c => dead.Contains(c) && wereAdults.Add(c));
        alive.Children.RemoveAll(c => dead.Contains(c) && wereChildren.Add(c));
        foreach (Character character in batch.InOrder)
        {
            if (wereAdults.Contains(character) && wereChildren.Contains(character)) Debug.LogError("SHiettt");
            else if (wereAdults.Contains(character)) raceManager.deadCharacters.Adults.Add(character);
            else if (wereChildren.Contains(character)) raceManager.deadCharacters.Children.Add(character);
            else Debug.LogError("Character was not part adult or child list");
        }
        alive.Workers.RemoveAll(dead.Contains);
        alive.Employed.RemoveAll(dead.Contains);
        alive.UnEmployed.RemoveAll(dead.Contains);
        alive.NotWorkers.RemoveAll(dead.Contains);
        raceManager.jobManager.RemoveFreedJobs(batch.FreedJobs);
    }

    // Hunger: when the food stock can't cover today's need, people may starve.
    // A day short of food rarely kills outright; children and the elderly are 2.5x as vulnerable.
    // (At 0.004 a short winter killed a quarter of a village; real famines took ~5-15 %.)
    public const float HungerDeathChancePerDay = 0.0015f;
    public const float HungerVulnerability = 2.5f;

    private bool ProcessHungerDeath(RaceManager raceManager, Character character, Town home)
    {
        float unfed = home.FoodState.UnfedFraction;
        if (unfed <= 0) return false;

        // Children by age (searching the children list for every person was slow in big races).
        bool vulnerable = character.Data.age < raceManager.raceProperties.BirthingAge
                          || character.Data.age >= 0.8f * character.Data.lifeSpan;
        float chance = HungerDeathChancePerDay * unfed * (vulnerable ? HungerVulnerability : 1f);
        if (Rng.Range(0f, 1f) >= chance) return false;

        ProcessDeath(raceManager, character, DeathCause.Hunger);
        return true;
    }

    // The Settlements section: settlements by tier, the capital, the most crowded, and scouting.
    private static List<CounterStat> SettlementStats(RaceManager race)
    {
        string V(object value, string color) => $"<color={color}>{value}</color>";
        var towns = race.buildingManager.AllTowns;
        string Count(int level) => V(towns.Count(t => t.TownLevel == level), "#FFFFFF");
        string Describe(Town t)
        {
            float over = race.TownCrowding.GetValueOrDefault(t);
            return V($"{t.Name} ({Settlements.Tier(t).Name.ToLowerInvariant()}) {Settlements.People(t, race)}/{Settlements.Capacity(t):0}", over > 1f ? "red" : over > 0.8f ? "orange" : "lime");
        }
        Town crowded = towns.OrderByDescending(t => race.TownCrowding.GetValueOrDefault(t)).First();
        Town capital = race.Capital;
        var hungry = towns.Where(t => t.FoodState.UnfedFraction > 0).ToList();
        // Days the settlement's store would feed its people (settlements with people only).
        float DaysOfFood(Town t) => t.Store.Food / System.Math.Max(1f, t.FoodState.Rations(t.FoodState.People) * race.raceProperties.FoodConsumption);
        Town leanest = towns.Where(t => t.FoodState.People > 0).DefaultIfEmpty(capital).OrderBy(DaysOfFood).First();
        Town newest = towns.OrderByDescending(t => t.FoundedYear).First();
        ExplorationManager exploration = race.explorationManager;
        var parties = exploration.expeditionManager.expeditions;
        string scouts = parties.Count == 0 ? V("none out", "#FFFFFF")
            : V(string.Join(", ", parties.Select(e => $"{e.Members.Count} for {ExpeditionManager.Describe(e.Goal)}")), "lightblue");
        // Short, so the column stays narrow; the whole story is in the timeline.
        string lastNews = "-";
        if (exploration.Events.Count > 0)
        {
            var news = exploration.Events[^1];
            string text = news.Text.Length > 26 ? news.Text[..25] + "…" : news.Text;
            lastNews = $"Y{news.Year} {text}";
        }
        return new List<CounterStat>
        {
            new CounterStat("Settlements", "Camps", Count(1)),
            new CounterStat("Settlements", "Villages", Count(2)),
            new CounterStat("Settlements", "Towns", Count(3)),
            new CounterStat("Settlements", "Cities", Count(4)),
            new CounterStat("Settlements", "Great Cities", Count(5)),
            new CounterStat("Settlements", "Capital", Describe(race.Capital)),
            new CounterStat("Settlements", "Most Crowded", Describe(crowded)),
            new CounterStat("Settlements", "Newest", newest == race.buildingManager.StartingTown ? "-" : V($"{newest.Name}, Y{newest.FoundedYear}, for {newest.FoundedFor}", "#FFFFFF")),
            new CounterStat("Settlements", "Workplaces", V(towns.Sum(t => t.Works.Count(b => b.Function == Building.BuildingFunction.Workplace)), "#FFFFFF")),
            new CounterStat("Settlements", "Civic Buildings", V(towns.Sum(t => t.Works.Count(b => b.Function == Building.BuildingFunction.Civic)), "#FFFFFF")),
            new CounterStat("Settlements", "Being Built", V(string.Join(", ", HousingPlanner.Sites(race).Where(s => !s.building.Definition.IsHouse)
                                                                  .GroupBy(s => s.building.Definition.Name).Take(3).Select(g => g.Count() == 1 ? g.Key : $"{g.Key} x{g.Count()}")) is { Length: > 0 } b ? b : "-", "#FFFFFF")),
            // A settlement being founded: how far along, what has arrived, who is there.
            new CounterStat("Settlements", "Founding", V(race.buildingManager.Foundings.FirstOrDefault() is TownConstruction site ? Founding.Describe(race, site) : "-", "#FFFFFF")),
            new CounterStat("Settlements", "Food Lost", V($"{1f - race.crowdingFoodFactor:P0} to crowding", race.crowdingFoodFactor < 0.99f ? "red" : "lime")),
            // Each settlement keeps its own store and goes hungry on its own.
            new CounterStat("Settlements", "Hungry", hungry.Count == 0 ? V("none", "lime") : V(string.Join(", ", hungry.Take(3).Select(t => t.Name)) + (hungry.Count > 3 ? $" +{hungry.Count - 3}" : ""), "red")),
            new CounterStat("Settlements", "Least Food", V($"{leanest.Name}: {DaysOfFood(leanest):0} days", DaysOfFood(leanest) < 30 ? "red" : DaysOfFood(leanest) < 180 ? "orange" : "lime")),
            new CounterStat("Settlements", "Wealth", V($"{Wealth.Total(race):N0} (+{race.buildingManager.AllTowns.Sum(t => t.WealthIncome):N0} a month)", "gold")),
            new CounterStat("Settlements", "Richest", V(RichestAndPoorest(race), "#FFFFFF")),
            // What its settlements bought from one another this year, the wealth paid, and the carriers on the road.
            new CounterStat("Settlements", "Market", V(MarketLedger.Describe(race.market.Current(race.timeCounter.currentYear).Own) + CarriersAway(race), "#FFFFFF")),
            new CounterStat("Settlements", "Capital Store", V($"food {capital.Store.Food:N0}, wood {BuildingMaterial.Stock(capital.Store, BuildingMaterial.Wood):N0}, ore {BuildingMaterial.Stock(capital.Store, BuildingMaterial.Ore):N0}", "#FFFFFF")),
            new CounterStat("Settlements", "Scouts", scouts),
            new CounterStat("Settlements", "Expeditions", V($"{exploration.ExpeditionsSent - exploration.ExpeditionsLost} back, {exploration.ExpeditionsLost} lost", "#FFFFFF")),
            new CounterStat("Settlements", "Known Land", V($"{exploration.accessibleBlocks.ExploredBlocks.Count} tiles", "#FFFFFF")),
            new CounterStat("Settlements", "Latest News", V(lastNews, "yellow")),
        }.Concat(ReportRows(exploration)).Concat(NeighbourRows(race)).ToList();
    }

    // "; 12 carriers on the road (5 loads)"
    private static string CarriersAway(RaceManager race)
    {
        var caravans = race.market.Caravans;
        if (caravans.Count == 0) return "";
        int carriers = caravans.Sum(c => c.Carriers.Count);
        return $"; {carriers} {(carriers == 1 ? "carrier" : "carriers")} on the road ({caravans.Count} {(caravans.Count == 1 ? "load" : "loads")})";
    }

    // What the race's scouts have seen of other races: who, their settlements, how big and when.
    // "Halenfell 2,400; poorest Linodale 35", by wealth per person (the richest and poorest purse
    // for their size); a race with one settlement shows just its purse.
    private static string RichestAndPoorest(RaceManager race)
    {
        var towns = race.buildingManager.AllTowns;
        if (towns.Count == 1) return $"{towns[0].Name} {towns[0].Wealth:N0}";
        var census = Settlements.Census(race);
        var byPerson = towns.OrderByDescending(t => t.Wealth / System.Math.Max(1, census.GetValueOrDefault(t))).ToList();
        return $"{byPerson[0].Name} {byPerson[0].Wealth:N0}; poorest {byPerson[^1].Name} {byPerson[^1].Wealth:N0}";
    }

    private static IEnumerable<CounterStat> NeighbourRows(RaceManager race)
    {
        string V(object value, string color) => $"<color={color}>{value}</color>";
        var known = race.explorationManager.KnownSettlements;
        int now = race.timeCounter.currentYear;
        var byRace = Sightings.ByRace(known).ToList();
        if (byRace.Count == 0)
        {
            yield return new CounterStat("Other Races", "Known", V("none seen", "#888888"));
            yield return new CounterStat("Other Races", "Settlements Seen", V("-", "#888888"));
            yield return new CounterStat("Other Races", "Biggest Seen", V("-", "#888888"));
            yield return new CounterStat("Other Races", "Latest Sighting", V("-", "#888888"));
            yield break;
        }
        string all = string.Join("\n", byRace.Select(r =>
            $"{r.race.raceProperties.RaceName}: {string.Join("; ", r.seen.Select(s => s.Describe(now)))}"));
        yield return new CounterStat("Other Races", "Known", V(string.Join(", ", byRace.Take(2).Select(r => r.race.raceProperties.RaceName)) + (byRace.Count > 2 ? $" +{byRace.Count - 2}" : ""), "#FFFFFF"), all);
        yield return new CounterStat("Other Races", "Settlements Seen", V($"{known.Count} of {byRace.Count} {(byRace.Count == 1 ? "race" : "races")}", "#FFFFFF"), all);
        Sighting biggest = known.Values.OrderByDescending(s => s.People).First();
        yield return new CounterStat("Other Races", "Biggest Seen", V($"{biggest.Name} ({biggest.Size})", "#FFFFFF"),
                                     $"{biggest.Race.raceProperties.RaceName}: {biggest.Describe(now)}");
        Sighting latest = known.Values.OrderByDescending(s => s.Year).First();
        yield return new CounterStat("Other Races", "Latest Sighting", V($"Y{latest.Year} {latest.Name}", now - latest.Year >= Sightings.OldYears ? "#888888" : "#FFFFFF"),
                                     $"{latest.Race.raceProperties.RaceName}: {latest.Describe(now)}");
    }

    // The race's latest scout reports, newest first: a few words each, the whole report on hover.
    private static readonly string[] ReportLabels = { "Latest", "Earlier", "Before That" };

    private static IEnumerable<CounterStat> ReportRows(ExplorationManager exploration)
    {
        var reports = exploration.Reports;
        for (int i = 0; i < ReportLabels.Length; i++)
        {
            ScoutReport r = reports.Count > i ? reports[reports.Count - 1 - i] : null;
            yield return r == null
                ? new CounterStat("Scout Reports", ReportLabels[i], "<color=#888888>-</color>")
                : new CounterStat("Scout Reports", ReportLabels[i], $"<color=#FFFFFF>{r.Short}</color>",
                                  $"Y{r.Year}, scouts from {r.Home} looking for {ExpeditionManager.Describe(r.Goal)}: {r.Text}.");
        }
    }

    // How overcrowded the settlement a person lives in is (worked out monthly; 0 before then).
    private static float CrowdingAtHome(RaceManager raceManager, Character character) =>
        raceManager.TownCrowding.GetValueOrDefault(Settlements.HomeOf(character, raceManager));

    public const float ComfortablePeoplePerHouse = 6f; // used before a race has any houses

    // How many people the race's houses sleep, on average (bigger houses come with technology).
    public static float AverageHouseCapacity(RaceManager raceManager)
    {
        var houses = raceManager.buildingManager.AllTowns.SelectMany(t => t.Houses).ToList();
        return houses.Count == 0 ? ComfortablePeoplePerHouse : (float)houses.Average(h => h.Capacity);
    }

    // 1 + the race's technology modifier for an effect (1 if it has no technology yet).
    public static float TechMultiplier(RaceManager raceManager, string effect)
    {
        return raceManager.technology?.Multiplier(effect) ?? 1f;
    }

    public static float PeoplePerHouse(RaceManager raceManager)
    {
        BuildingManager buildings = raceManager.buildingManager;
        int houses = buildings.AllTowns.Sum(t => t.Houses.Count);
        return raceManager.aliveCharacters.Characters.Count / (float)System.Math.Max(1, houses);
    }


    // accidentChance: RandomDeathChance scaled by the death modifier and accident effects, worked
    // out once a day rather than per person.
    private bool ProcessRandomDeath(RaceManager raceManager, Character character, float accidentChance)
    {
        int deathRoll = Rng.Range(0, raceManager.raceProperties.RandomDeathStaticChance);
        if (deathRoll <= accidentChance)
        {
            ProcessDeath(raceManager, character, DeathCause.Accident); // Assuming this method handles the consequences of death
            return true;
        }
        return false;
    }

    // Big game fights back: whoever hunts it for a living may be killed by it (see Animals.Danger). No dice are thrown for
    // anyone else, or where the animals aren't known.
    private bool ProcessHuntingDeath(RaceManager raceManager, Character character)
    {
        Job job = character.Data.job;
        if (job?.ResourceType != GameResource.BonusFood || job.Stock == null || job.Stock.Animals == 0) return false;
        float danger = Animals.Danger(job.Stock.Animals) * TechMultiplier(raceManager, TechEffect.Accidents) / character.timeCounter.daysInYear;
        if (danger <= 0 || Rng.Range(0f, 1f) >= danger) return false;
        ProcessDeath(raceManager, character, DeathCause.Hunting);
        return true;
    }

    private bool ProcessNaturalDeath(RaceManager raceManager, Character character)
    {

        // Past their lifespan the daily chance of dying grows each year (about 16% in the first
        // year over, 42% by the third). It was a flat 0.02% a day, so many lived 15+ years past it.
        int yearsOver = character.Data.age - character.Data.lifeSpan;
        if (yearsOver >= 0 && Rng.Range(0f, 1f) <= 0.0005f * (1 + yearsOver))
        {
            ProcessDeath(raceManager, character, DeathCause.OldAge);
            return true;
        }
        return false;
    }
    public void ProcessDeath(RaceManager raceManager, Character character, DeathCause cause = DeathCause.Accident)
    {
        character.Data.deathCause = cause;
        character.Life.Add(character.timeCounter.totalDays, LifeEventKind.Death, LifeRecorder.DeathText(cause, character.Data.age));
        raceManager.technology?.RecordDeath();
        raceManager.DeathsByCause[cause] = raceManager.DeathsByCause.GetValueOrDefault(cause) + 1;
        UpdateAliveAndDeadLists(raceManager, character);

        RecordDeathDate(character);

        UpdateLivingGroups(raceManager, character);

        MoveAdultsOrChildrenToDead(raceManager, character);

        UpdateWorkRelatedGroups(raceManager, character);

        UpdateHomeSeekerGroups(raceManager, character);

        FreeSurvivingPartner(character);
    }

    // Bug #2 fix: the surviving partner is widowed and can link again.
    private void FreeSurvivingPartner(Character character)
    {
        Character partner = character.LinkManager.LinkedCharacter;
        if (!character.LinkManager.IsLinked || partner == null) return;

        partner.LinkManager.IsLinked = false;
        partner.LinkManager.LinkedCharacter = null;
        partner.LinkManager.LinkTime = 0;
        partner.LinkManager.DelinkDates.Add(character.Data.deathDate);
        partner.Life.Add(character.timeCounter.totalDays, LifeEventKind.Widowed, "Widowed: {0} died", character);
    }

    private void UpdateAliveAndDeadLists(RaceManager raceManager, Character character)
    {
        if (deathBatch != null && deathBatch.Dead.Add(character)) deathBatch.InOrder.Add(character);
        else raceManager.aliveCharacters.Characters.Remove(character);
        raceManager.deadCharacters.Characters.Add(character);
    }
    private void RecordDeathDate(Character character)
    {
        int currentYear = character.timeCounter.currentYear;
        int daysInYear = character.timeCounter.daysInYear;
        character.Data.deathDate = new Date(currentYear, character.timeCounter.totalDays % daysInYear);
    }

    private void UpdateLivingGroups(RaceManager raceManager, Character character)
    {
        var livingGroup = character.Data.LivingGroup;
        if (livingGroup != null)
        {
            // Remove the character from the living group
            raceManager.livingTogetherManager.RemoveCharacterFromGroup(character, livingGroup);

            // Check if the living group needs to be disbanded or updated
            raceManager.livingTogetherManager.UpdateLivingGroupAfterRemoval(livingGroup);
        }
    }

    private void MoveAdultsOrChildrenToDead(RaceManager raceManager, Character character)
    {
        if (deathBatch != null) return; // done by RemoveDead
        // Remove the character from the appropriate list based on their adult status
        if (raceManager.aliveCharacters.Adults.Contains(character)
            && raceManager.aliveCharacters.Children.Contains(character))
        {
            Debug.LogError("SHiettt");
        }
        else if (raceManager.aliveCharacters.Adults.Contains(character))
        {
            raceManager.aliveCharacters.Adults.Remove(character);
            raceManager.deadCharacters.Adults.Add(character);
        }
        else if (raceManager.aliveCharacters.Children.Contains(character))
        {
            raceManager.aliveCharacters.Children.Remove(character);
            raceManager.deadCharacters.Children.Add(character);
        }
        else
        {
            Debug.LogError("Character was not part adult or child list");
        }
    }

    private void UpdateWorkRelatedGroups(RaceManager raceManager, Character character)
    {
        if (deathBatch != null)
        {
            // The lists are cleared by RemoveDead.
            if (character.Data.job != null) raceManager.jobManager.FreeJobOfDead(character, character.Data.job, deathBatch.FreedJobs);
            return;
        }
        // Directly handle the job associated with the character, if any.
        if (character.Data.job != null)
        {
            Job currentJob = character.Data.job;

            raceManager.jobManager.UnassignJob(raceManager, character, currentJob);
        }

        // Remove the character from the workers or not-workers list, as appropriate.
        if (raceManager.aliveCharacters.Workers.Contains(character))
        {
            raceManager.aliveCharacters.Workers.Remove(character);
            // Remove the character from employed or unemployed lists based on their current status.
            if (raceManager.aliveCharacters.Employed.Contains(character))
            {
                raceManager.aliveCharacters.Employed.Remove(character);
            }
            else if (raceManager.aliveCharacters.UnEmployed.Contains(character))
            {
                raceManager.aliveCharacters.UnEmployed.Remove(character);
            }
        }
        else if (raceManager.aliveCharacters.NotWorkers.Contains(character))
        {
            raceManager.aliveCharacters.NotWorkers.Remove(character);
        }

        // Optionally, handle any additional cleanup or notifications needed due to the character's job status change.
    }

    private void UpdateHomeSeekerGroups(RaceManager raceManager, Character character)
    {
        // Remove the character from the SingleLookingForHome list if they are in it
        if (raceManager.SingleLookingForHome.Contains(character))
        {
            raceManager.SingleLookingForHome.Remove(character);
        }

        var couplesWithCharacter = raceManager.CoupleLookingForHome.Where(couple => couple.characters.Contains(character)).ToList();

        foreach (var couple in couplesWithCharacter)
        {
            // If you decide to remove the deceased character from the couple
            couple.characters.Remove(character);

            // If a couple should be disbanded when one dies (optional, based on your game logic):
            // Check if the couple should be removed entirely (e.g., if there are no characters left or if your logic requires couples to always be pairs)
            if (couple.characters.Count < 2)
            {
                raceManager.CoupleLookingForHome.Remove(couple);
                // Handle any additional cleanup or reclassification of the surviving character
                // For example, moving them to SingleLookingForHome if they're not part of a couple anymore
                if (couple.characters.Count == 1)
                {
                    Character survivingCharacter = couple.characters.First();
                    if (!raceManager.SingleLookingForHome.Contains(survivingCharacter))
                    {
                        raceManager.SingleLookingForHome.Add(survivingCharacter);
                    }
                }
            }
        }
    } 
    public int CountHomelessGroups(List<LivingGroup> livingGroups)
    {
        int homelessCount = 0;

        foreach (LivingGroup group in livingGroups)
        {
            if (!group.IsHoused)
            {
                homelessCount++;
            }
        }

        return homelessCount;
    }

    public void UpdateCounterText(RaceManager raceManager)
    {
        int totalCharacters = raceManager.aliveCharacters.Characters.Count + raceManager.deadCharacters.Characters.Count;

        int totalAlive = raceManager.aliveCharacters.Characters.Count;
        int totalAliveAdults = raceManager.aliveCharacters.Adults.Count;
        int totalAliveChildren = raceManager.aliveCharacters.Children.Count;

        int totalDead = raceManager.deadCharacters.Characters.Count;
        int totalDeadAdults = raceManager.deadCharacters.Adults.Count;
        int totalDeadChildren = raceManager.deadCharacters.Children.Count;

        int man = raceManager.aliveCharacters.Adults.Count(c => c.Data.gender == Gender.Male);
        int woman = raceManager.aliveCharacters.Adults.Count(c => c.Data.gender == Gender.Female);

        int childMale = raceManager.aliveCharacters.Children.Count(c => c.Data.gender == Gender.Male);
        int childFemale = raceManager.aliveCharacters.Children.Count(c => c.Data.gender == Gender.Female);

        int totalUnLinked = raceManager.aliveCharacters.Adults.Count(c => !c.LinkManager.IsLinked);
        int totalLinked = raceManager.aliveCharacters.Adults.Count(c => c.LinkManager.IsLinked);
        int totalParents = raceManager.aliveCharacters.Adults.Count(c => c.LinkManager.IsLinked && c.FamilyRelations.Children.Count > 0);       

        // Additional statistics
        int totalWorkers = raceManager.aliveCharacters.Workers.Count;
        int totalNotWorkers = raceManager.aliveCharacters.NotWorkers.Count;

        int totalJobs = raceManager.jobManager.Jobs.Count;
        int totalActiveJobs = raceManager.jobManager.activeJobs.Count;
        int totalAvailableJobs = raceManager.jobManager.availableJobs.Count;

        int employed = raceManager.aliveCharacters.Employed.Count;
        int unEmployed = raceManager.aliveCharacters.UnEmployed.Count;

        float deathModifier = raceManager.deathModifier;
        float birthModifier = raceManager.birthModifier;
        float foodConsumptionModifier = raceManager.foodConsumptionModifier;

        // Food resources, all settlements together
        ResourceStruct store = raceManager.resourceManager.Totals;
        float food = store.Food;
        float foodProductionRate = store.FoodProductionRate;
        float foodConsumptionRate = store.FoodConsumptionRate;

        // Wood resources
        float wood = store.Wood;
        float woodProductionRate = store.WoodProductionRate;
        float woodConsumptionRate = store.WoodConsumptionRate;

        // Ore resources
        float ore = store.Ore;
        float oreProductionRate = store.OreProductionRate;
        float oreConsumptionRate = store.OreConsumptionRate;

        // Bonus Food resources
        float bonusFood = store.BonusFood;
        float bonusFoodProductionRate = store.BonusFoodProductionRate;
        float bonusFoodConsumptionRate = store.BonusFoodConsumptionRate;

        // Bonus Wood resources
        float bonusWood = store.BonusWood;
        float bonusWoodProductionRate = store.BonusWoodProductionRate;
        float bonusWoodConsumptionRate = store.BonusWoodConsumptionRate;

        // Bonus Ore resources
        float bonusOre = store.BonusOre;
        float bonusOreProductionRate = store.BonusOreProductionRate;
        float bonusOreConsumptionRate = store.BonusOreConsumptionRate;

        // Luxury Resource
        float luxuryResource = store.LuxuryResource;
        float luxuryResourceProductionRate = store.LuxuryResourceProductionRate;
        float luxuryResourceConsumptionRate = store.LuxuryResourceConsumptionRate;

        int totalUnoccupiedHomes = raceManager.buildingManager.AllTowns.Sum(t => t.UnoccupiedHouse.Count);
        int totalOccupiedHomes = raceManager.buildingManager.AllTowns.Sum(t => t.OccupiedHouse.Count);

        int totalHomelessGroups = CountHomelessGroups(raceManager.livingTogetherManager.LivingGroups);
        int totalCouplesLookingForHomes = raceManager.CoupleLookingForHome.Count;
        int singleLookingForHomesForHomes = raceManager.SingleLookingForHome.Count;
        //

        int totalConstructionsInProgress = HousingPlanner.Sites(raceManager).Count;
        int totalConstructionsJobsActive = HousingPlanner.Sites(raceManager).Sum(construction => construction.jobs.Count(j => j.AssignedCharacter != null));


        string totalText = "<color=#000000>Total Characters:</color> <color=red>" + totalCharacters + "</color>\n" +
                           
                           
                           "<color=#000000>Total Alive:</color> <color=lime>" + totalAlive + "</color>\n" +
                           "<color=#000000>Total Adults:</color> <color=yellow>" + totalAliveAdults + "</color>\n" +
                           "<color=#000000>Total Children:</color> <color=orange>" + totalAliveChildren + "</color>\n" +
                           "<color=#000000>Total Man:</color> <color=yellow>" + man + "</color>\n" +
                           "<color=#000000>Total Women:</color> <color=orange>" + woman + "</color>\n\n" +

                           "<color=#000000>Total Dead:</color> <color=#FFFFFF>" + totalDead + "</color>\n" +
                           "<color=#000000>Total Adults:</color> <color=yellow>" + totalDeadAdults + "</color>\n" +
                           "<color=#000000>Total Children:</color> <color=orange>" + totalDeadChildren + "</color>\n\n" +

                           "<color=#000000>Total Not Linked:</color> <color=lightblue>" + totalUnLinked + "</color>\n" +
                           "<color=#000000>Total Linked:</color> <color=lightblue>" + totalLinked + "</color>\n" +
                           "<color=#000000>Total Parents:</color> <color=purple>" + totalParents + "</color>\n\n" +

                           "<color=#000000>Workers:</color> <color=green>" + totalWorkers + "</color>\n" +
                           "<color=#000000>NotWorkers:</color> <color=green>" + totalNotWorkers + "</color>\n" +

                           "<color=#000000>Jobs:</color> <color=yellow>" + totalJobs + "</color>\n" +
                           "<color=#000000>Active Jobs:</color> <color=yellow>" + totalActiveJobs + "</color>\n" +
                           "<color=#000000>Available Jobs:</color> <color=orange>" + totalAvailableJobs + "</color>\n" +

                           "<color=#000000>Employed:</color> <color=orange>" + employed + "</color>\n" +
                           "<color=#000000>UnEmployed:</color> <color=orange>" + unEmployed + "</color>\n\n" +

                           "<color=#000000>DeathModifier:</color> <color=lime>" + deathModifier + "</color>\n" +
                           "<color=#000000>BirthModifier:</color> <color=lime>" + birthModifier + "</color>\n" +
                           "<color=#000000>FoodConsumptionModifier:</color> <color=lime>" + foodConsumptionModifier + "</color>\n\n" +

                           "<color=#000000>Unoccupied Homes:</color> <color=color=#FFFFFF>" + totalUnoccupiedHomes + "</color>\n" +
                           "<color=#000000>Occupied Homes:</color> <color=color=#FFFFFF>" + totalOccupiedHomes + "</color>\n\n" +

                           "<color=#000000>Homeless Groups:</color> <color=#FFFFFF>" + totalHomelessGroups + "</color>\n" +
                           "<color=#000000>Couple Groups:</color> <color=#FFFFFF>" + totalCouplesLookingForHomes + "</color>\n" +
                           "<color=#000000>Single Groups:</color> <color=red>" + singleLookingForHomesForHomes + "</color>\n\n"+

                           "<color=#000000>Food:</color> <color=lime>" + food + "</color>\n" +
                           "<color=#000000>Wood:</color> <color=lime>" + wood + "</color>\n" +
                           "<color=#000000>Ore:</color> <color=lime>" + ore + "</color>\n" +
                           "<color=#000000>Bonus Food:</color> <color=lime>" + bonusFood + "</color>\n" +
                           "<color=#000000>Bonus Wood:</color> <color=lime>" + bonusWood + "</color>\n" +
                           "<color=#000000>Bonus Ore:</color> <color=lime>" + bonusOre + "</color>\n" +
                           "<color=#000000>Luxury Resource:</color> <color=lime>" + luxuryResource + "</color>\n\n" +

                           "<color=#000000>Production:Consumption</color>\n" +
                           "<color=#000000>Food:</color> <color=lime>" + foodProductionRate + "</color> : <color=red>" + foodConsumptionRate + "</color>\n" +
                           "<color=#000000>Wood:</color> <color=lime>" + woodProductionRate + "</color> : <color=red>" + woodConsumptionRate + "</color>\n" +
                           "<color=#000000>Ore:</color> <color=lime>" + oreProductionRate + "</color> : <color=red>" + oreConsumptionRate + "</color>\n" +
                           "<color=#000000>Bonus Food:</color> <color=lime>" + bonusFoodProductionRate + "</color> : <color=red>" + bonusFoodConsumptionRate + "</color>\n" +
                           "<color=#000000>Bonus Wood:</color> <color=lime>" + bonusWoodProductionRate + "</color> : <color=red>" + bonusWoodConsumptionRate + "</color>\n" +
                           "<color=#000000>Bonus Ore:</color> <color=lime>" + bonusOreProductionRate + "</color> : <color=red>" + bonusOreConsumptionRate + "</color>\n" +
                           "<color=#000000>Luxury Resource:</color> <color=lime>" + luxuryResourceProductionRate + "</color> : <color=red>" + luxuryResourceConsumptionRate + "</color>\n\n" +

                           "<color=#000000>Total Construction in Progress:</color> <color=yellow>" + totalConstructionsInProgress + "</color>\n" +
                           "<color=#000000>Total Construction jobs Active:</color> <color=yellow>" + totalConstructionsJobsActive + "</color>\n";


        // Same numbers as the text above, grouped into sections so the UI can lay races out side by side.
        const string lime = "lime", red = "red", yellow = "yellow", orange = "orange", white = "#FFFFFF";
        string V(object value, string color) => $"<color={color}>{value}</color>";
        string Rate(object production, object consumption) => $"{V(production, lime)} : {V(consumption, red)}";

        ResourceManager village = raceManager.resourceManager;
        string shock = Shocks.HarvestNote(raceManager);
        string harvest = shock != null ? V($"{shock} (×{village.HarvestFactor:0.00})", red) : V($"×{village.HarvestFactor:0.00}", lime);
        string hungry = village.UnfedFraction > 0 ? V($"{village.UnfedFraction:P0} unfed", red) : V("Fed", lime);
        int Deaths(DeathCause cause) => raceManager.DeathsByCause.GetValueOrDefault(cause);

        TechnologyManager tech = raceManager.technology;
        HealthManager health = raceManager.health;
        string government = tech?.Known.Select(id => tech.Tree.Get(id)).FirstOrDefault(t => t.ExclusiveGroup == "government")?.Name ?? "Tribe";
        string lastLearned = tech != null && tech.Discoveries.Count > 0 ? tech.Tree.Get(tech.Discoveries[^1].TechId).Name : "-";

        var stats = new List<CounterStat>
        {
            new CounterStat("Village", "Season", V(village.CurrentSeason, village.CurrentSeason == ResourceManager.Season.Winter ? "lightblue" : lime)),
            new CounterStat("Village", "Harvest", harvest),
            new CounterStat("Village", "Hunger", hungry),
            new CounterStat("Village", "People per House", V($"{PeoplePerHouse(raceManager):0.0}", PeoplePerHouse(raceManager) > AverageHouseCapacity(raceManager) ? red : lime)),
            new CounterStat("Village", "Settlements", V(raceManager.buildingManager.AllTowns.Count, white)),

            new CounterStat("Technology", "Era", V(tech?.CurrentEraName ?? "-", yellow)),
            new CounterStat("Technology", "Known", V(tech?.Known.Count ?? 0, lime)),
            new CounterStat("Technology", "Rule", V(government, white)),
            new CounterStat("Technology", "Races Met", V(tech?.Contacts.Count ?? 0, "lightblue")),
            new CounterStat("Technology", "Last Learned", V(lastLearned, "violet")),

            new CounterStat("Causes of Death", "Old Age", V(Deaths(DeathCause.OldAge), white)),
            new CounterStat("Causes of Death", "Hunger", V(Deaths(DeathCause.Hunger), red)),
            new CounterStat("Causes of Death", "Disease", V(Deaths(DeathCause.Disease), orange)),
            new CounterStat("Causes of Death", "Accident", V(Deaths(DeathCause.Accident) + Deaths(DeathCause.Hunting), yellow)),
            new CounterStat("Causes of Death", "Expedition", V(Deaths(DeathCause.Expedition), yellow)),
            new CounterStat("Causes of Death", "Raids", V(Deaths(DeathCause.Raid), yellow)),

            new CounterStat("Health", "Child Deaths", V($"{health?.ChildMortality() ?? 0:P0} of children", (health?.ChildMortality() ?? 0) > 0.3f ? red : orange)),
            new CounterStat("Health", "Disease Risk", V($"×{health?.DiseaseMultiplier() ?? 1:0.00}", white)),
            new CounterStat("Health", "Biggest Town", V($"{health?.Towns.Select(t => t.Residents).DefaultIfEmpty(0).Max() ?? 0} (×{health?.WorstCrowding ?? 1:0.00} illness)", (health?.WorstCrowding ?? 1) > 1.5f ? red : lime)),
            new CounterStat("Health", "Epidemics", V(health == null ? "-" : health.ActiveOutbreaks > 0 ? $"{health.ActiveOutbreaks} raging" : $"{health.Outbreaks.Count} so far", health?.ActiveOutbreaks > 0 ? red : lime)),
            new CounterStat("Health", "Epidemic Deaths", V(health?.EpidemicDeaths ?? 0, orange)),

            new CounterStat("Population", "Total Characters", V(totalCharacters, red)),
            new CounterStat("Population", "Alive", V(totalAlive, lime)),
            new CounterStat("Population", "Adults", V(totalAliveAdults, yellow)),
            new CounterStat("Population", "Children", V(totalAliveChildren, orange)),
            new CounterStat("Population", "Men", V(man, yellow)),
            new CounterStat("Population", "Women", V(woman, orange)),

            new CounterStat("Dead", "Total Dead", V(totalDead, white)),
            new CounterStat("Dead", "Adults", V(totalDeadAdults, yellow)),
            new CounterStat("Dead", "Children", V(totalDeadChildren, orange)),

            new CounterStat("Relationships", "Not Linked", V(totalUnLinked, "lightblue")),
            new CounterStat("Relationships", "Linked", V(totalLinked, "lightblue")),
            new CounterStat("Relationships", "Parents", V(totalParents, "violet")),

            new CounterStat("Work", "Workers", V(totalWorkers, "lightgreen")),
            new CounterStat("Work", "Farmers", V(raceManager.jobManager.activeJobs.Count(j => j.ResourceType == GameResource.MainFood), "lightgreen")),
            new CounterStat("Work", "Fishers", V(raceManager.jobManager.activeJobs.Count(j => j.ResourceType == GameResource.Fish), "lightgreen")),
            new CounterStat("Work", "Herders", V(raceManager.jobManager.activeJobs.Count(j => j.ResourceType == GameResource.Herd), "lightgreen")),
            new CounterStat("Work", "Hunters", V(raceManager.jobManager.activeJobs.Count(j => j.ResourceType == GameResource.BonusFood), "lightgreen")),
            new CounterStat("Work", "Craftspeople", V(raceManager.trades?.CraftWorkers ?? 0, "lightgreen")),
            new CounterStat("Work", "Services", V(raceManager.trades?.ServiceWorkers ?? 0, "lightgreen")),
            new CounterStat("Work", "Skill", V($"×{raceManager.professions?.AverageSkill ?? 0:0.00} (1 = journeyman)", "lightgreen")),
            new CounterStat("Work", "Masters", V(raceManager.professions?.Masters ?? 0, "lightgreen")),
            new CounterStat("Work", "Not Workers", V(totalNotWorkers, "lightgreen")),
            new CounterStat("Work", "Jobs", V(totalJobs, yellow)),
            new CounterStat("Work", "Active Jobs", V(totalActiveJobs, yellow)),
            new CounterStat("Work", "Available Jobs", V(totalAvailableJobs, orange)),
            new CounterStat("Work", "Employed", V(employed, orange)),
            new CounterStat("Work", "Unemployed", V(unEmployed, orange)),

            new CounterStat("Modifiers", "Death", V(deathModifier, lime)),
            new CounterStat("Modifiers", "Birth", V(birthModifier, lime)),
            new CounterStat("Modifiers", "Birth (work)", V($"{raceManager.workBirthModifier:0.00}", raceManager.workBirthModifier < 0.9f ? orange : lime)),
            new CounterStat("Resources", "Food Storage", V($"{food:0} / {village.StorageCapacity:0}", food > village.StorageCapacity ? orange : lime)),
            new CounterStat("Modifiers", "Food Consumption", V(foodConsumptionModifier, lime)),

            new CounterStat("Housing", "Unoccupied Homes", V(totalUnoccupiedHomes, white)),
            new CounterStat("Housing", "Occupied Homes", V(totalOccupiedHomes, white)),
            new CounterStat("Housing", "Homeless Groups", V(totalHomelessGroups, white)),
            new CounterStat("Housing", "Couple Groups", V(totalCouplesLookingForHomes, white)),
            new CounterStat("Housing", "Single Groups", V(singleLookingForHomesForHomes, red)),
            new CounterStat("Housing", "Constructions", V(totalConstructionsInProgress, yellow)),
            new CounterStat("Housing", "Construction Jobs", V(totalConstructionsJobsActive, yellow)),
            new CounterStat("Housing", "Beds", V(raceManager.buildingManager.AllTowns.Sum(t => t.Beds), white)),
            new CounterStat("Housing", "Homeless People", V(raceManager.housing?.HomelessPeople ?? 0, (raceManager.housing?.HomelessPeople ?? 0) > 0 ? red : white)),
            new CounterStat("Housing", "Crowded Households", V(raceManager.housing?.CrowdedHouseholds ?? 0, orange)),
            new CounterStat("Housing", "Builder Jobs", V(HousingPlanner.Sites(raceManager).Sum(s => s.jobs.Count) + " / " + BuilderWorkforce.Capacity(raceManager), yellow)),
            new CounterStat("Housing", "Building Companies", V(raceManager.housing?.Builders.Companies.Count ?? 0, yellow)),

            new CounterStat("Resources", "Food", V(food, lime)),
            new CounterStat("Resources", "Wood", V(wood, lime)),
            new CounterStat("Resources", "Ore", V(ore, lime)),
            new CounterStat("Resources", "Bonus Food", V(bonusFood, lime)),
            new CounterStat("Resources", "Bonus Wood", V(bonusWood, lime)),
            new CounterStat("Resources", "Bonus Ore", V(bonusOre, lime)),
            new CounterStat("Resources", "Luxury", V(luxuryResource, lime)),

            new CounterStat("Production : Consumption", "Food", Rate(foodProductionRate, foodConsumptionRate)),
            new CounterStat("Production : Consumption", "Wood", Rate(woodProductionRate, woodConsumptionRate)),
            new CounterStat("Production : Consumption", "Ore", Rate(oreProductionRate, oreConsumptionRate)),
            new CounterStat("Production : Consumption", "Bonus Food", Rate(bonusFoodProductionRate, bonusFoodConsumptionRate)),
            new CounterStat("Production : Consumption", "Bonus Wood", Rate(bonusWoodProductionRate, bonusWoodConsumptionRate)),
            new CounterStat("Production : Consumption", "Bonus Ore", Rate(bonusOreProductionRate, bonusOreConsumptionRate)),
            new CounterStat("Production : Consumption", "Luxury", Rate(luxuryResourceProductionRate, luxuryResourceConsumptionRate)),
        };

        stats.AddRange(SettlementStats(raceManager));

        // Skill in each kind of work: the workers' average level multiplier and how many are masters.
        // Gathering kinds have fixed rows; trades show theirs on their own row below.
        ProfessionManager professions = raceManager.professions;
        string Skill(string kind)
        {
            var s = professions?.Summary.FirstOrDefault(k => k.Kind == kind);
            return s == null ? "" : $" · skill ×{s.AverageSkill:0.00}" + (s.Masters > 0 ? $", {s.Masters} master{(s.Masters == 1 ? "" : "s")}" : "");
        }
        if (professions != null)
        {
            foreach (string kind in ProfessionCatalogue.GatheringKinds)
            {
                var s = professions.Summary.FirstOrDefault(k => k.Kind == kind);
                string title = professions.Catalogue.Title(professions.Catalogue.Kind(kind), tech);
                stats.Add(new CounterStat("Skill", title, V(s == null ? "-" : s.Workers + Skill(kind), white)));
            }
        }

        // Every trade (the dashboard's rows are fixed, so all of them, by their first title): workers,
        // the title they go by now, and the share of users their good serves or of posts filled.
        TradeManager trades = raceManager.trades;
        if (trades != null)
        {
            foreach (TradeDefinition trade in trades.Catalogue.Trades)
            {
                string value = "-";
                string color = white;
                if (trade.Unlocked(tech))
                {
                    float share = trades.Coverage.GetValueOrDefault(trade.IsCraft ? trade.Makes : trade.Id);
                    string title = trade.Title(tech);
                    value = trades.Workers(trade) + (title != trade.Titles[0].Name ? " " + title : "")
                          + (trade.IsCraft ? $" ({trades.Catalogue.Good(trade.Makes).Name} {share:P0})" : $" ({share:P0} of posts)")
                          + Skill(trade.Id);
                    color = share >= 0.9f ? lime : orange;
                }
                stats.Add(new CounterStat("Trades & Goods", trade.Titles[0].Name, V(value, color)));
            }
        }

        raceManager.SetCounterText(totalText, stats);
    }
}
