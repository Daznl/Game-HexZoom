using RaceProgression.Compat;
using Xunit;

// Button sequences a player can trigger, run against the simulation without Godot.
public class UiFlowTests
{
    private static void RunFrames(TimeCounter clock, int frames)
    {
        clock.Update(togglePressed: true, 1.0 / 60);
        for (int i = 1; i < frames; i++) clock.Update(togglePressed: false, 1.0 / 60);
    }

    // Regression: pressing Create Races (or P) twice used to add a second set of races, and a race whose
    // random name repeated an earlier one crashed in JobManager.CreateJobsAroundSpawn.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void CreateRacesTwice_SecondPressIsIgnored(int seed)
    {
        Rng.InitState(seed);
        var gameManager = TestWorld.LoadedGameManager();
        var clock = new TimeCounter();
        var races = new RaceSystem(gameManager, clock);
        races.CreateRaces.CreateRacesStart();
        var firstRaces = races.RaceDataHolder.raceManagersList.ToArray();

        races.CreateRaces.CreateRacesStart();

        Assert.Equal(firstRaces, races.RaceDataHolder.raceManagersList.ToArray());
        RunFrames(clock, 2000);
    }

    [Fact]
    public void ReloadWorldAndMapAfterRaces_ThenRunClock()
    {
        Rng.InitState(9);
        var gameManager = TestWorld.LoadedGameManager();
        var clock = new TimeCounter();
        var races = new RaceSystem(gameManager, clock);
        races.CreateRaces.CreateRacesStart();
        gameManager.LoadWorld();
        gameManager.LoadMap();
        RunFrames(clock, 2000);
    }
}
