using System.Collections.Generic;
using System.Linq;
using RaceProgression.Compat;
using Xunit;
using Xunit.Abstractions;

// Life stories (LifeLog): every person's dated events from birth to death, for the People tab.
[Trait("Category", "Simulation")]
public class LifeLogTests
{
    private const double Frame = 1.0 / 60;
    private readonly ITestOutputHelper output;

    public LifeLogTests(ITestOutputHelper output) => this.output = output;

    private static List<RaceManager> RunWorld(int seed, int years)
    {
        Rng.InitState(seed);
        var previousSink = Debug.Sink;
        Debug.Sink = (level, message) => { };
        try
        {
            var clock = new TimeCounter();
            var races = new RaceSystem(TestWorld.LoadedGameManager(), clock);
            races.CreateRaces.CreateRacesStart();
            clock.Update(true, Frame);
            while (clock.totalDays < years * clock.daysInYear) clock.Update(false, Frame);
            return races.RaceDataHolder.raceManagersList.Where(r => r.aliveCharacters != null).ToList();
        }
        finally
        {
            Debug.Sink = previousSink;
        }
    }

    private static IEnumerable<Character> Everyone(RaceManager race) =>
        race.aliveCharacters.Characters.Concat(race.deadCharacters.Characters);

    [Fact]
    public void Every_Life_Runs_From_Birth_To_Death_In_Order()
    {
        var races = RunWorld(1, 90);
        var kinds = new HashSet<LifeEventKind>();
        foreach (RaceManager race in races)
        {
            var everyone = Everyone(race).ToList();
            Assert.Equal(everyone.Count, everyone.Select(c => c.Id).Distinct().Count());
            foreach (Character c in everyone)
            {
                var events = c.Life.Events;
                Assert.NotEmpty(events);
                Assert.Equal(LifeEventKind.Birth, events[0].Kind);
                for (int i = 1; i < events.Count; i++) Assert.True(events[i].Day >= events[i - 1].Day, $"{c.Data.name}: events out of order");
                bool dead = c.Data.deathCause != DeathCause.None;
                Assert.Equal(dead, c.Life.DeathDay >= 0);
                if (dead) Assert.Equal(LifeEventKind.Death, events[^1].Kind);
                foreach (LifeEvent e in events) kinds.Add(e.Kind);
            }
        }
        foreach (LifeEventKind kind in new[] { LifeEventKind.Child, LifeEventKind.Partner, LifeEventKind.CameOfAge, LifeEventKind.Work,
                                               LifeEventKind.Level, LifeEventKind.Expedition, LifeEventKind.Death })
            Assert.Contains(kind, kinds);
    }

    [Fact]
    public void Family_Events_Name_Each_Other()
    {
        var races = RunWorld(1, 60);
        foreach (Character c in races.SelectMany(Everyone))
        {
            foreach (LifeEvent e in c.Life.Events)
            {
                if (e.Kind == LifeEventKind.Partner)
                    Assert.Contains(e.Other.Life.Events, o => o.Kind == LifeEventKind.Partner && o.Other == c && o.Day == e.Day);
                if (e.Kind == LifeEventKind.Child)
                {
                    LifeEvent birth = e.Other.Life.Events[0];
                    Assert.True(birth.Other == c || birth.Other2 == c);
                    Assert.Contains(e.Other, c.FamilyRelations.Children);
                }
            }
        }
    }

    [Fact]
    public void Prints_A_Sample_Life()
    {
        var races = RunWorld(1, 90);
        RaceManager race = races.OrderByDescending(r => r.deadCharacters.Characters.Count).First();
        Character c = race.deadCharacters.Characters.OrderByDescending(x => x.Life.Events.Count).First();
        int daysInYear = race.timeCounter.daysInYear, daysInMonth = race.timeCounter.daysInMonth;
        output.WriteLine($"{c.Data.name} ({race.raceProperties.RaceName}), {c.Life.Events.Count} events:");
        foreach (LifeEvent e in c.Life.Events)
            output.WriteLine($"  Y{e.Day / daysInYear} M{e.Day % daysInYear / daysInMonth + 1}  {e.Plain}");
        Assert.True(c.Life.Events.Count >= 4);
    }
}
