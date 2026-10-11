using System;
using System.Linq;
using RaceProgression.Compat;
using Xunit;

// Everyday illness that takes many children, towns that grow unhealthy as they grow, and
// epidemics that sweep through a town, spread, and leave the survivors immune for a while.
public class HealthTests
{
    private const double Frame = 1.0 / 60;

    [Fact]
    public void Medicine_helps_with_diminishing_returns_and_never_ends_disease()
    {
        Assert.Equal(1f, HealthManager.DiseaseMultiplier(0f));
        Assert.Equal(0.725f, HealthManager.DiseaseMultiplier(-1f), 3);
        Assert.True(HealthManager.DiseaseMultiplier(-2f) < HealthManager.DiseaseMultiplier(-1f));
        Assert.True(HealthManager.DiseaseMultiplier(-100f) > HealthManager.MinDiseaseMultiplier);
        Assert.Equal(1.2f, HealthManager.DiseaseMultiplier(0.2f), 3);
    }

    // Without medicine, 30-50 % of children die before adulthood (as before ~1800), whatever the
    // lifespan; races with few children (long-lived ones) raise hardier ones.
    [Theory]
    [InlineData(20, 7, 0.30, 0.50)]
    [InlineData(60, 7, 0.30, 0.50)]
    [InlineData(100, 7, 0.30, 0.50)]
    [InlineData(100, 4, 0.18, 0.30)]
    public void Without_medicine_a_third_or_more_of_children_never_grow_up(int lifeSpan, int maxChildren, double min, double max)
    {
        int birthingAge = (int)(0.2f * (lifeSpan + 5));
        float[] yearly = HealthManager.YearlyIllness(birthingAge, lifeSpan, maxChildren);
        double survive = 1 - yearly[HealthManager.Infant];
        for (int age = 1; age < birthingAge; age++) survive *= 1 - yearly[HealthManager.Child];
        Assert.InRange(1 - survive, min, max);

        // Babies are most at risk, then the old; adults least.
        Assert.True(yearly[HealthManager.Infant] > yearly[HealthManager.Elderly]);
        Assert.True(yearly[HealthManager.Elderly] > yearly[HealthManager.Adult]);
    }

    [Fact]
    public void Stages_follow_age()
    {
        Assert.Equal(HealthManager.Infant, HealthManager.Stage(0, 15, 70));
        Assert.Equal(HealthManager.Child, HealthManager.Stage(14, 15, 70));
        Assert.Equal(HealthManager.Adult, HealthManager.Stage(15, 15, 70));
        Assert.Equal(HealthManager.Elderly, HealthManager.Stage(56, 15, 70));
    }

    [Fact]
    public void Overcrowded_settlements_are_unhealthy_and_sanitation_lets_them_grow()
    {
        // A village is comfortable up to 120 people.
        Assert.Equal(1f, HealthManager.Crowding(50, 120, 0f));
        Assert.Equal(1f, HealthManager.Crowding(120, 120, 0f));
        Assert.Equal(1.5f, HealthManager.Crowding(180, 120, 0f), 3);
        Assert.Equal(2f, HealthManager.Crowding(240, 120, 0f), 3);
        Assert.Equal(HealthManager.MaxCrowding, HealthManager.Crowding(1000000, 120, 0f));
        Assert.True(HealthManager.Crowding(240, 120, 1.5f) < HealthManager.Crowding(240, 120, 0f));
    }

    [Fact]
    public void New_technologies_fight_disease()
    {
        var tree = TechnologyTree.Standard;
        Assert.True(tree.Get("wells").Effects[TechEffect.Sanitation] > 0);
        Assert.True(tree.Get("sanitation").Effects[TechEffect.Sanitation] > 0);
        Assert.True(tree.Get("quarantine").Effects[TechEffect.Contagion] < 0);
    }

    // In a real world: children die of illness, and an epidemic in the biggest race's capital kills
    // 10-30 % of the town, ends within months, and the town is then immune.
    [Fact]
    public void Children_die_of_illness_and_an_epidemic_sweeps_a_town()
    {
        Rng.InitState(3);
        var previousSink = Debug.Sink;
        Debug.Sink = (level, message) => { };
        try
        {
            var gameManager = TestWorld.LoadedGameManager();
            var clock = new TimeCounter();
            var races = new RaceSystem(gameManager, clock);
            races.CreateRaces.CreateRacesStart();
            var rms = races.RaceDataHolder.raceManagersList.Where(r => r.aliveCharacters != null).ToList();

            clock.Update(true, Frame);
            while (clock.totalDays < 70 * clock.daysInYear) clock.Update(false, Frame);
            // Until some town is big enough for an epidemic (a few residents either way is luck).
            while (clock.totalDays < 90 * clock.daysInYear && rms.All(r => !r.hasSpawnedInitialCharacters || r.buildingManager.AllTowns.All(t => t.Residents < 50))) clock.Update(false, Frame);

            var spawned = rms.Where(r => r.hasSpawnedInitialCharacters).ToList();
            Assert.True(spawned.Sum(r => r.health.ChildDeaths) > 0, "no child died of illness");
            Assert.All(spawned, r => Assert.InRange(r.health.ChildMortality(), 0.05f, 0.5f));

            // The biggest town of any race: an epidemic needs a town of some size.
            var (race, capital) = spawned.SelectMany(r => r.buildingManager.AllTowns.Select(t => (r, t)))
                .OrderByDescending(p => p.t.Residents).First();
            int before = capital.Residents;
            Assert.True(before >= 50, $"capital has only {before} residents");

            // End any outbreak already there, then start one.
            var health = race.health.Towns.First(t => t.Town == capital);
            health.Outbreak = null;
            health.ImmuneUntilYear = int.MinValue;
            var outbreak = race.health.Begin(capital, null);
            Assert.NotNull(outbreak);

            int endDay = clock.totalDays + 7 * clock.daysInYear / 12;
            while (clock.totalDays < endDay) clock.Update(false, Frame);

            Assert.Null(health.Outbreak);
            Assert.True(health.ImmuneUntilYear > clock.currentYear);
            float share = outbreak.Deaths / (float)outbreak.Residents;
            Assert.InRange(share, 0.04f, 0.45f);
            // An immune town can't catch it again.
            Assert.False(race.health.Catch(capital.Location, "test"));
        }
        finally
        {
            Debug.Sink = previousSink;
        }
    }
}
