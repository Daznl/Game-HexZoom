using System;
using System.IO;
using System.Linq;
using System.Threading;
using HexZoom;
using SimPlanet;
using Xunit;

// What the game's panels read from the running simulation (sim/Planet/PanelReader.cs).
public class PanelTests
{
    private static readonly string[] TimelineFiles = { "timeline.txt", "timeline.csv", "timeline-events.csv" };

    private static string Temp(string name) => Path.Combine(Path.GetTempPath(), "hexzoom-panels-" + name + "-" + Guid.NewGuid().ToString("N"));

    private static PanelData Ask(LiveSim sim, PanelQuery query, Func<PanelData, bool> until)
    {
        sim.Ask(query);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            PanelData data = sim.Latest.Panels;
            if (data != null && until(data)) return data;
            Assert.NotEqual(LiveState.Failed, sim.State);
            Assert.True(watch.Elapsed.TotalSeconds < 60, "no answer: " + sim.Status);
            Thread.Sleep(1);
        }
    }

    [Fact]
    public void All_the_panels_asking_all_through_a_history_tell_what_is_there_and_leave_it_as_it_was()
    {
        const int years = 30;
        string expected = Temp("reference");
        PlanetHistory.Run(new PlanetWorld(new HexWorld { Seed = 42, Radius = 30 }),
            new HistoryOptions { WorldFile = "god-world.json", Seed = 1, Years = years, Pictures = false, OutDirectory = expected }, TestWorld.DataDirectory);

        var sim = new LiveSim(new HexWorld { Seed = 42, Radius = 30 }, 1, TestWorld.DataDirectory, "god-world.json seed 1", false, LiveSim.Max);
        sim.PauseAtDay = 90;
        sim.Start();
        try
        {
            Assert.NotNull(sim.WaitForDay(90, 120000));
            var random = new Random(11);
            PersonKey? person = null;
            // A season at a time, so the panels ask all through the history however fast the machine runs it.
            for (int day = 180; day <= years * 360; day += 90)
            {
                var filter = new PeopleFilter
                {
                    Race = random.Next(-1, 3), Status = random.Next(3), Sort = random.Next(7), Page = random.Next(2),
                    Family = random.Next(6), Age = random.Next(4), Level = random.Next(-1, 2), Name = random.Next(3) == 0 ? "a" : "",
                };
                sim.PauseAtDay = day;
                var query = new PanelQuery { Races = true, TechRace = random.Next(13), People = filter, Person = person, Follow = person };
                PanelData data = Ask(sim, query, d => d.People?.Filter == filter);
                if (data.People.Rows.Count > 0)
                {
                    PersonLine line = data.People.Rows[random.Next(data.People.Rows.Count)];
                    person = new PersonKey(line.Race, line.Id);
                }
                while (sim.Latest.Day < day) Thread.Sleep(1);
            }

            // Paused, everything still answers, with what is there.
            var all = new PeopleFilter { Race = -1 };
            var everything = new PanelQuery { Races = true, TechRace = 0, People = all };
            PanelData now = Ask(sim, everything, d => d.People?.Filter == all && d.People.Day == years * 360);
            SimSnapshot snapshot = sim.Latest;
            Assert.Equal(snapshot.Races.Count, now.Races.Rows.Count);
            foreach (RaceRow row in now.Races.Rows.Where(r => !r.Extinct && r.CapitalTile >= 0))
            {
                Assert.Equal(PanelTests.Tabs, row.Tabs.Length);
                for (int tab = 0; tab < row.Tabs.Length; tab++) Assert.Equal(Columns(tab), row.Tabs[tab].Length);
                Assert.Equal(snapshot.Races[row.Index].People, (int)row.Tabs[0][0].Sort);
                Assert.NotNull(snapshot.TownAt(row.CapitalTile));
                Assert.Contains(row.About, l => l.StartsWith("Capital: "));
                Assert.NotEmpty(row.Stats);
                Assert.Equal(now.Races.Years[row.Index].Length, now.Races.Series["pop"][row.Index].Length);

            }
            Assert.Contains(now.Races.Years, years => years.Length > 20); // a graph over the years
            Assert.Equal(snapshot.People, now.People.Total);
            Assert.Equal(snapshot.People, now.People.Alive);
            Assert.Equal(Math.Min(PeopleFilter.PageSize, now.People.Total), now.People.Rows.Count);
            Assert.True(now.Technology.Started && now.Technology.KnownCount > 0);
            Assert.Equal(now.Technology.KnownCount, now.Technology.Techs.Values.Count(t => t.State == 2));
            Assert.Equal(now.Technology.KnownCount, now.Technology.Discoveries.Count);

            // Someone with family: their page, their links, and following them.
            var parents = new PeopleFilter { Race = -1, Family = 4, Sort = 5 };
            PersonLine mother = Ask(sim, new PanelQuery { People = parents }, d => d.People?.Filter == parents).People.Rows.First();
            var key = new PersonKey(mother.Race, mother.Id);
            PanelData page = Ask(sim, new PanelQuery { Person = key, Follow = key }, d => d.Person?.Id == mother.Id);
            Assert.Equal(mother.Name, page.Person.Name);
            Assert.NotEmpty(page.Person.Children);
            Assert.NotEmpty(page.Person.Life);
            Assert.NotEmpty(page.Person.Health);
            Assert.DoesNotContain(" at 1", page.Person.Now);
            Assert.InRange(page.Person.Tile, 0, snapshot.Owner.Length - 1);
            Assert.Equal(page.Person.Tile, page.Follow.Tile);
            var child = new PersonKey(mother.Race, page.Person.Children[0].Id);
            PanelData other = Ask(sim, new PanelQuery { Person = child }, d => d.Person?.Id == child.Id);
            Assert.Contains(other.Person.Parents, p => p.Id == mother.Id);

            // Nothing asked, nothing sent.
            sim.Ask(null);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (sim.Latest.Panels != null && watch.Elapsed.TotalSeconds < 10) Thread.Sleep(1);
            Assert.Null(sim.Latest.Panels);

            string folder = Temp("asked");
            sim.WriteTimeline(folder);
            foreach (string file in TimelineFiles)
                Assert.True(File.ReadAllBytes(Path.Combine(expected, file)).AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(folder, file))), $"with the panels open {file} differs");
        }
        finally { Assert.True(sim.Stop()); }
    }

    private const int Tabs = 7;
    private static int Columns(int tab) => new[] { 6, 7, 7, 6, 7, 6, 9 }[tab];
}
