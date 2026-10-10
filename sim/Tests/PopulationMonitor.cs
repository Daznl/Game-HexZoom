using System.Collections.Generic;
using System.Linq;
using RaceProgression.Compat;
using Xunit;
using Xunit.Abstractions;

// Diagnostic: runs a normal simulation and prints a yearly population breakdown per race.
// Run with: dotnet test Tests --filter PopulationMonitor --logger "console;verbosity=detailed"
[Trait("Category", "Diagnostic")]
public class PopulationMonitor
{
    private const double Frame = 1.0 / 60;
    private readonly ITestOutputHelper output;

    public PopulationMonitor(ITestOutputHelper output) => this.output = output;

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    public void Monitor_Population(int seed)
    {
        Rng.InitState(seed);
        var previousSink = Debug.Sink;
        Debug.Sink = (level, message) => { };
        try
        {
            var gameManager = TestWorld.LoadedGameManager();
            var clock = new TimeCounter();
            var races = new RaceSystem(gameManager, clock);
            races.CreateRaces.CreateRacesStart();
            var rms = races.RaceDataHolder.raceManagersList.Where(r => r.aliveCharacters != null).ToList();

            foreach (var rm in rms)
            {
                var p = rm.raceProperties;
                output.WriteLine($"{p.RaceName}: start={p.RaceStart} lifespan={p.LifeSpan} birthingAge={p.BirthingAge} " +
                                 $"birthChance={p.BirthChance}/{p.BirthStaticChance} maxKids={p.MaximumChildAmount} fertileUntil={p.FertileUntilAge} spacing={p.BirthSpacingDays}d workAge={p.WorkingAge} " +
                                 $"linkWait={p.TimeBeforeCanGiveBirth} randDeath={p.RandomDeathChance}/{p.RandomDeathStaticChance}");
            }

            const int Period = 5;
            var prevBorn = rms.ToDictionary(r => r, r => 0);
            var prevDeadCount = rms.ToDictionary(r => r, r => 0);
            var poorHarvests = rms.ToDictionary(r => r, r => 0);
            var lowestFood = rms.ToDictionary(r => r, r => int.MaxValue);

            // Track the leanest point (usually late winter) between reports.
            clock.OnMonthIncremented += () =>
            {
                foreach (var rm in rms.Where(r => r.hasSpawnedInitialCharacters))
                    lowestFood[rm] = System.Math.Min(lowestFood[rm], rm.resourceManager.resourceStruct.Food);
            };

            clock.OnYearIncremented += () =>
            {
                foreach (var rm in rms.Where(r => r.hasSpawnedInitialCharacters))
                    if (rm.resourceManager.IsPoorHarvest) poorHarvests[rm]++;

                if (clock.currentYear % Period != 0) return;
                foreach (var rm in rms.Where(r => r.hasSpawnedInitialCharacters))
                {
                    var a = rm.aliveCharacters;
                    int born = a.Characters.Count + rm.deadCharacters.Characters.Count - 10;
                    var newDead = rm.deadCharacters.Characters.Skip(prevDeadCount[rm]).ToList();
                    int Died(DeathCause cause) => newDead.Count(c => c.Data.deathCause == cause);
                    int linkedF = a.Adults.Count(c => c.Data.gender == Gender.Female && c.LinkManager.IsLinked);
                    output.WriteLine($"Y{clock.currentYear,3} {rm.raceProperties.RaceName,-12} alive={a.Characters.Count,4} kids={a.Children.Count,3} linkedF={linkedF,3} | " +
                                     $"births+{born - prevBorn[rm],3} deaths+{newDead.Count,3} (old={Died(DeathCause.OldAge)} acc={Died(DeathCause.Accident)} " +
                                     $"HUNGER={Died(DeathCause.Hunger)} DISEASE={Died(DeathCause.Disease)} exp={Died(DeathCause.Expedition)}) | " +
                                     $"poorHarvests={poorHarvests[rm]} lowestFood={lowestFood[rm]} food={rm.resourceManager.resourceStruct.Food} wood={rm.resourceManager.resourceStruct.Wood} | " +
                                     $"houses={rm.buildingManager.StartingTown.Houses.Count + rm.buildingManager.Expansion.Sum(t => t.Houses.Count)} " +
                                     $"perHouse={CharacterFunctions.PeoplePerHouse(rm):0.0} towns={rm.buildingManager.Expansion.Count} " +
                                     $"foodJobs={rm.jobManager.Jobs.Count(j => j.ResourceType == GameResource.MainFood)}");
                    prevBorn[rm] = born;
                    prevDeadCount[rm] = rm.deadCharacters.Characters.Count;
                    poorHarvests[rm] = 0;
                    lowestFood[rm] = int.MaxValue;
                }
            };

            clock.Update(true, Frame);
            while (clock.totalDays < 200 * clock.daysInYear) clock.Update(false, Frame);
        }
        finally
        {
            Debug.Sink = previousSink;
        }
    }
}
