using RaceProgression.Compat;
using System;
using System.Collections.Generic;
using System.Linq;

// A race's health: everyday illness (which kills many infants and children, as it did before
// modern medicine), towns that grow unhealthy as they grow big, and epidemics that sweep through a
// town, spread to the race's other towns and to races in contact, and leave the survivors immune
// for a while. Medicine, healers, clothing and sanitation push it back. See docs/DISEASE.md.
public class HealthManager
{
    // Stages of life, from the person's age.
    public const int Infant = 0, Child = 1, Adult = 2, Elderly = 3;

    // Everyday illness with no medicine at all. Before ~1800 a fifth of babies died in their first
    // year and about as many again before adulthood, so 30-50 % never grew up.
    public const float InfantDeathsPerYear = 0.22f;
    public const float ChildhoodDeaths = 0.22f;     // spread over the rest of childhood
    public const float AdultDeaths = 0.35f;         // spread over the adult years (fevers, flux, childbirth)
    public const float ElderlyDeathsPerYear = 0.05f;
    public const float HungerFactor = 2f;           // hunger weakens people

    // Everyday illness follows the race's size. A small band has few diseases to catch (half
    // the illness at first, all of it at BandPopulation people); a big race keeps diseases going
    // among its people (measles and smallpox need a large population to stay around): +50 % per
    // doubling beyond EndemicPopulation (x1.5 at 2000 people, x2 at 6000, x2.5 at 14000).
    public const float BandPopulation = 200f;
    public const float EndemicPopulation = 2000f;
    public const float EndemicPerDoubling = 0.5f;

    // A settlement is healthy up to its capacity (see Settlements); beyond it,
    // illness rises in step with the crowding: x2 at twice the size, up to x3. Sanitation raises
    // the healthy size (+100 % sanitation = twice as big).
    public const float MaxCrowding = 3f;

    // Epidemics. A town of 1000 starts one about every 70 years on its own (more if crowded or
    // hungry); most outbreaks are caught from another town or race. A big race keeps diseases
    // going among its many towns, so each of its towns starts them more often: twice as often
    // per RacePopulationForTwice people.
    public const float OutbreaksPerYearPer1000 = 0.015f;
    public const float RacePopulationForTwice = 3000f;
    public const int MinOutbreakTown = 30;             // hamlets are too small to start one
    public const float MinOutbreakDeaths = 0.10f, MaxOutbreakDeaths = 0.30f;
    public const int MinOutbreakMonths = 2, MaxOutbreakMonths = 5;
    public const int ImmunityYears = 15;
    public const float NearTownTiles = 15f;
    public const float SpreadNearPerMonth = 0.25f;     // to a town of the same race within NearTownTiles
    public const float SpreadFarPerMonth = 0.06f;      // to its other towns
    public const float SpreadToContactPerMonth = 0.06f; // to a race in contact (into its nearest town)
    // Murrain: the chance a year that a herd falls sick, and the share of it lost. A crowded pasture (more animals a slot than
    // this) catches it twice as often and loses more.
    public const float MurrainChance = 0.03f;
    public const int CrowdedPerSlot = 6;
    public const float MinMurrainLoss = 0.3f, MaxMurrainLoss = 0.5f, CrowdedMurrainLoss = 0.1f;
    // Children and the old suffer most in an outbreak.
    public static readonly float[] OutbreakVulnerability = { 1.4f, 1.2f, 0.8f, 1.4f };

    public class TownHealth
    {
        public Town Town;
        public int Residents;
        public float Crowding = 1f;
        public Outbreak Outbreak;
        public int ImmuneUntilYear = int.MinValue;
        internal readonly float[] Daily = new float[4];      // today's chance of dying, by stage
        internal readonly float[] Everyday = new float[4];   // the everyday-illness part of it
    }

    public class Outbreak
    {
        public string Town;
        public int Year;
        public string From;        // null when it started here; else a town or race name
        public bool FromOtherRace;
        public int MonthsLeft;
        public float DailyChance;
        public int Deaths;
        public int Residents;      // when it began
        public bool LandLogged;    // the land it left unworked has been told of (see Shocks)
    }

    private readonly RaceManager race;
    private readonly Dictionary<Town, TownHealth> towns = new Dictionary<Town, TownHealth>();
    private readonly List<TownHealth> order = new List<TownHealth>(); // fixed iteration order

    // Every outbreak this race has had, oldest first (ongoing ones too).
    public List<Outbreak> Outbreaks { get; } = new List<Outbreak>();
    public int EpidemicDeaths { get; private set; }
    public int IllnessDeaths { get; private set; }
    public int ChildDeaths { get; private set; }   // disease deaths before adulthood
    public int Murrains { get; private set; }
    public int ActiveOutbreaks => order.Count(t => t.Outbreak != null);
    public float WorstCrowding => order.Count == 0 ? 1f : order.Max(t => t.Crowding);
    public IReadOnlyList<TownHealth> Towns => order;

    private readonly float[] everydayDaily = new float[4];
    private float raceMultiplier = 1f;
    // Today's everyday-illness factor from the race's size (see Endemic).
    public float EndemicFactor { get; private set; } = 1f;

    public HealthManager(RaceManager race)
    {
        this.race = race;
    }

    // An abandoned settlement is no longer watched (its past outbreaks stay on record).
    public void Forget(Town town)
    {
        if (!towns.Remove(town, out TownHealth health)) return;
        order.Remove(health);
    }

    // 1 for no medicine. Disease effects (technologies, healers, clothing...) add up, but with
    // diminishing returns, and medicine before germ theory could do only so much: illness never
    // falls below MinDiseaseMultiplier (-100 % gives 0.73, -200 % 0.63).
    public const float MinDiseaseMultiplier = 0.45f;
    public static float DiseaseMultiplier(float modifier) =>
        modifier < 0 ? MinDiseaseMultiplier + (1f - MinDiseaseMultiplier) / (1f - modifier) : 1f + modifier;

    public float DiseaseMultiplier() => DiseaseMultiplier(race.technology?.Modifier(TechEffect.Disease) ?? 0f);

    public static int Stage(int age, int birthingAge, int lifeSpan)
    {
        if (age >= 0.8f * lifeSpan) return Elderly;
        if (age == 0) return Infant;
        return age < birthingAge ? Child : Adult;
    }

    // Races with few children raise hardier ones: childhood illness is scaled by
    // maxChildren / MostChildren (7 children: 39 % die young, 4 children: 23 %).
    public const int MostChildren = 7;

    // Yearly chance of dying of everyday illness at each stage, with no medicine.
    public static float[] YearlyIllness(int birthingAge, int lifeSpan, int maxChildren = MostChildren)
    {
        int childYears = Math.Max(1, birthingAge - 1);
        int adultYears = Math.Max(1, (int)(0.8f * lifeSpan) - birthingAge);
        float hardiness = Math.Clamp(maxChildren / (float)MostChildren, 0.3f, 1f);
        return new[]
        {
            InfantDeathsPerYear * hardiness,
            (1f - (float)Math.Pow(1f - ChildhoodDeaths, 1.0 / childYears)) * hardiness,
            1f - (float)Math.Pow(1f - AdultDeaths, 1.0 / adultYears),
            ElderlyDeathsPerYear,
        };
    }

    public static float Daily(float yearly, int daysInYear) => 1f - (float)Math.Pow(1f - yearly, 1.0 / daysInYear);

    public static float Endemic(int population) =>
        Math.Min(1f, 0.5f + 0.5f * population / BandPopulation) + EndemicPerDoubling * (float)Math.Log2(1f + population / EndemicPopulation);

    // How much sicker a settlement of this many people is than one within its capacity.
    public static float Crowding(int residents, int comfortable, float sanitation)
    {
        float healthy = comfortable * Math.Max(0.1f, 1f + sanitation);
        return Math.Min(MaxCrowding, Settlements.IllnessFactor(residents / Math.Max(1f, healthy)));
    }

    private TownHealth HealthOf(Town town)
    {
        if (town == null) return null;
        if (!towns.TryGetValue(town, out var health))
        {
            health = new TownHealth { Town = town };
            towns[town] = health;
            order.Add(health);
        }
        return health;
    }

    private int Year => race.timeCounter.currentYear;
    private float Contagion => Math.Max(0f, race.technology?.Multiplier(TechEffect.Contagion) ?? 1f);

    // Monthly: town sizes, outbreaks that end, spread and begin.
    public void Month()
    {
        var all = race.buildingManager.AllTowns;
        foreach (var town in all) HealthOf(town);
        float sanitation = race.technology?.Modifier(TechEffect.Sanitation) ?? 0f;
        int housed = 0;
        foreach (var t in order)
        {
            t.Residents = t.Town.Residents;
            housed += t.Residents;
        }
        // The homeless camp by the first town.
        HealthOf(race.Capital).Residents += Math.Max(0, race.aliveCharacters.Characters.Count - housed);
        foreach (var t in order) t.Crowding = Crowding(t.Residents, (int)Settlements.Capacity(t.Town), sanitation);

        // Outbreaks that were running at the start of the month spread before they can end.
        var sick = order.Where(t => t.Outbreak != null).ToList();
        foreach (var source in sick) Spread(source);

        foreach (var t in sick)
        {
            if (--t.Outbreak.MonthsLeft > 0) continue;
            t.Outbreak = null;
            t.ImmuneUntilYear = Year + ImmunityYears;
        }

        float size = 1f + race.aliveCharacters.Characters.Count / RacePopulationForTwice;
        foreach (var t in order)
        {
            if (t.Residents < MinOutbreakTown || !CanCatch(t)) continue;
            float hunger = Hunger(t.Town);
            float chance = OutbreaksPerYearPer1000 * t.Residents / 1000f / 12f * size * t.Crowding * hunger * Contagion;
            if (Rng.value < chance) Begin(t, null);
        }
    }

    private bool CanCatch(TownHealth t) => t.Outbreak == null && Year >= t.ImmuneUntilYear && t.Residents > 0;

    private void Spread(TownHealth source)
    {
        float contagion = Contagion;
        foreach (var t in order)
        {
            if (t == source || !CanCatch(t)) continue;
            float chance = Distance(source.Town.Location, t.Town.Location) <= NearTownTiles ? SpreadNearPerMonth : SpreadFarPerMonth;
            if (Rng.value < chance * contagion) Begin(t, TownName(source.Town));
        }

        // Races in contact, in a fixed order (Contacts is a set).
        foreach (var other in race.AllRaces)
        {
            if (other == race || other.health == null || race.technology == null || !race.technology.Contacts.Contains(other)) continue;
            if (!other.hasSpawnedInitialCharacters || other.aliveCharacters.Characters.Count == 0) continue;
            if (Rng.value < SpreadToContactPerMonth * contagion * other.health.Contagion)
                other.health.Catch(source.Town.Location, race.raceProperties.RaceName);
        }
    }

    // Once a year for each herd: the share of it a murrain takes (0: it is spared).
    public float Murrain(int animals, int slots)
    {
        bool crowded = animals > CrowdedPerSlot * slots;
        if (Rng.value >= MurrainChance * (crowded ? 2f : 1f)) return 0f;
        Murrains++;
        return Rng.Range(MinMurrainLoss, MaxMurrainLoss) + (crowded ? CrowdedMurrainLoss : 0f);
    }

    // Another race brings an outbreak: it reaches the town nearest to where it came from.
    public bool Catch(Vector2Int from, string fromRace)
    {
        var target = race.buildingManager.AllTowns
            .Select(HealthOf)
            .Where(t => t.Residents > 0)
            .OrderBy(t => Distance(from, t.Town.Location))
            .FirstOrDefault();
        if (target == null || !CanCatch(target)) return false;
        Begin(target, fromRace).FromOtherRace = true;
        return true;
    }

    // Starts an outbreak in a town (tests use this directly).
    public Outbreak Begin(Town town, string from) => Begin(HealthOf(town), from);

    private Outbreak Begin(TownHealth t, string from)
    {
        int months = Rng.Range(MinOutbreakMonths, MaxOutbreakMonths + 1);
        // Medicine did little against plague; crowded towns suffer more.
        float deaths = Math.Min(0.6f, Rng.Range(MinOutbreakDeaths, MaxOutbreakDeaths) * (float)Math.Sqrt(DiseaseMultiplier()) * (float)Math.Sqrt(t.Crowding));
        int days = months * race.timeCounter.daysInYear / 12;
        t.Outbreak = new Outbreak
        {
            Town = TownName(t.Town), Year = Year, From = from, MonthsLeft = months,
            DailyChance = Daily(deaths, days), Residents = Math.Max(t.Residents, t.Town.Residents),
        };
        Outbreaks.Add(t.Outbreak);
        return t.Outbreak;
    }

    public string TownName(Town town)
    {
        return town.Name;
    }

    private float Distance(Vector2Int a, Vector2Int b) => race.Grid.Straight(a.x, a.y, b.x, b.y);

    // Daily, before the death rolls: today's chance of dying of disease in each town, by stage.
    public void Day()
    {
        raceMultiplier = DiseaseMultiplier();
        EndemicFactor = Endemic(race.aliveCharacters.Characters.Count);
        float[] yearly = YearlyIllness(race.raceProperties.BirthingAge, race.raceProperties.LifeSpan, race.raceProperties.MaximumChildAmount);
        for (int s = 0; s < 4; s++) everydayDaily[s] = Daily(yearly[s], race.timeCounter.daysInYear) * raceMultiplier * EndemicFactor;

        if (order.Count == 0) HealthOf(race.Capital);
        foreach (var t in order)
        {
            for (int s = 0; s < 4; s++)
            {
                t.Everyday[s] = everydayDaily[s] * t.Crowding * Hunger(t.Town) * Diet.IllnessFactor(t.Town.FoodState.Variety) * Settlements.StrainIllnessFactor(t.Town);
                t.Daily[s] = t.Everyday[s] + (t.Outbreak != null ? t.Outbreak.DailyChance * OutbreakVulnerability[s] : 0f);
            }
        }
    }

    // A hungry settlement falls ill more (each settlement eats from its own store).
    private static float Hunger(Town town) => town.FoodState.UnfedFraction > 0 ? HungerFactor : 1f;

    // Rolls one person's chance of dying of disease today. True if they died.
    public bool Roll(Character character) => Roll(character, Settlements.HomeOf(character, race));

    // The same, for the town they live in (the daily death rolls have already looked it up).
    public bool Roll(Character character, Town town)
    {
        var data = character.Data;
        if (!towns.TryGetValue(town, out var t)) t = HealthOf(race.Capital);
        int stage = Stage(data.age, race.raceProperties.BirthingAge, data.lifeSpan);

        float roll = Rng.value;
        if (roll >= t.Daily[stage]) return false;

        if (roll < t.Everyday[stage]) IllnessDeaths++;
        else
        {
            EpidemicDeaths++;
            t.Outbreak.Deaths++;
        }
        if (data.age < race.raceProperties.BirthingAge) ChildDeaths++;
        t.Town.Needs.SickThisMonth++;
        return true;
    }

    // The share of children who would die of illness before adulthood at today's medicine and
    // race size, in a small town with food (for the dashboard).
    public float ChildMortality()
    {
        float[] yearly = YearlyIllness(race.raceProperties.BirthingAge, race.raceProperties.LifeSpan, race.raceProperties.MaximumChildAmount);
        float m = raceMultiplier * EndemicFactor;
        float survive = 1f - Math.Min(1f, yearly[Infant] * m);
        for (int age = 1; age < race.raceProperties.BirthingAge; age++) survive *= 1f - Math.Min(1f, yearly[Child] * m);
        return 1f - survive;
    }
}
