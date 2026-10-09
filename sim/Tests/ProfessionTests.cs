using System.IO;
using System.Linq;
using Xunit;

// Experience, levels and callings (docs/PROFESSIONS_PLAN.md, phase 2).
public class ProfessionTests
{
    private static readonly ProfessionCatalogue Catalogue = ProfessionCatalogue.Standard;

    private static void WorkMonths(Profession p, string kind, int from, int months)
    {
        for (int m = from; m < from + months; m++) p.Work(kind, m, Catalogue);
    }

    private static int LevelIndex(string id) => Catalogue.Levels.FindIndex(l => l.Id == id);

    [Fact]
    public void Catalogue_LoadsAndCoversEveryTradeAndGatheringKind()
    {
        foreach (string kind in ProfessionCatalogue.GatheringKinds)
            Assert.False(string.IsNullOrEmpty(Catalogue.Kind(kind).TitleName));
        foreach (TradeDefinition trade in TradeCatalogue.Standard.Trades)
            Assert.Same(trade, Catalogue.Kind(trade.Id).Trade);
        Assert.Equal(0.8f, Catalogue.Levels[0].Multiplier);
        Assert.Equal(1.3f, Catalogue.Levels[Catalogue.MasterLevel].Multiplier);
    }

    [Fact]
    public void Catalogue_RejectsUnknownKinds()
    {
        string json = "{ \"levels\": [ {\"id\":\"novice\",\"name\":\"Novice\",\"atShare\":0}, {\"id\":\"journeyman\",\"name\":\"Journeyman\",\"atShare\":0.5} ], "
                    + "\"kinds\": [ {\"id\":\"juggling\",\"title\":\"Juggler\"} ] }";
        Assert.Throws<InvalidDataException>(() => ProfessionCatalogue.Parse(json, TradeCatalogue.Standard));
    }

    [Fact]
    public void Every_Job_Maps_To_A_Known_Kind()
    {
        foreach (GameResource r in System.Enum.GetValues(typeof(GameResource)))
        {
            if (r is GameResource.Craft or GameResource.Service) continue;
            string kind = WorkKind.Of(new Job("x", r, 1, 0, null));
            Assert.Contains(kind, ProfessionCatalogue.GatheringKinds);
        }
        var smith = TradeCatalogue.Standard.Trade("smith");
        Assert.Equal("smith", WorkKind.Of(new Job("x", GameResource.Craft, 0, 0, null) { Trade = smith }));
        Assert.Equal(WorkKind.Idle, WorkKind.Of(null));
    }

    [Fact]
    public void Experience_Climbs_Through_The_Levels_At_The_Kinds_Pace()
    {
        // Smiths master in 15 years, woodcutters in 8.
        var smith = new Profession();
        WorkMonths(smith, "smith", 0, 12 * 5);
        var cutter = new Profession();
        WorkMonths(cutter, "woodcutting", 0, 12 * 8);

        Assert.Equal(5f, smith.Years("smith", 60, Catalogue), 3);
        Assert.Equal(LevelIndex("journeyman"), smith.Level("smith", 60, Catalogue));
        Assert.Equal(Catalogue.MasterLevel, cutter.Level("woodcutting", 96, Catalogue));
        Assert.Equal("Master Woodcutter", cutter.Title(96, Catalogue, null));

        var novice = new Profession();
        WorkMonths(novice, "farming", 0, 3);
        Assert.Equal("Farmer", novice.Title(3, Catalogue, null));
    }

    [Fact]
    public void A_Month_Counts_Once()
    {
        var p = new Profession();
        p.Work("farming", 10, Catalogue);
        p.Work("farming", 10, Catalogue);
        Assert.Equal(1f / 12f, p.Years("farming", 10, Catalogue), 4);
        p.Work(WorkKind.Idle, 11, Catalogue);
        Assert.DoesNotContain(p.History(11, Catalogue), h => h.kind == WorkKind.Idle);
    }

    [Fact]
    public void Calling_Is_The_Kind_With_Most_Experience()
    {
        var p = new Profession();
        WorkMonths(p, "potter", 0, 30);
        WorkMonths(p, "farming", 30, 6);
        Assert.Equal("potter", p.Calling(36, Catalogue));
        Assert.Equal("farming", p.History(36, Catalogue).Last().kind);
    }

    [Fact]
    public void Skill_Fades_After_Two_Years_Out_But_A_Skilled_Worker_Stays_A_Journeyman()
    {
        var p = new Profession();
        WorkMonths(p, "potter", 0, 12 * 8); // 8 years: Master (masterYears 8)
        int last = 12 * 8 - 1;
        Assert.Equal(Catalogue.MasterLevel, p.Level("potter", last, Catalogue));

        Assert.Equal(8f, p.Years("potter", last + 24, Catalogue), 3);       // two years out: no fade yet
        Assert.True(p.Years("potter", last + 36, Catalogue) < 8f);           // three: fading
        Assert.Equal(LevelIndex("journeyman"), p.Level("potter", last + 12 * 200, Catalogue)); // never below journeyman

        var beginner = new Profession();
        WorkMonths(beginner, "potter", 0, 12);
        Assert.True(beginner.Years("potter", 12 * 200, Catalogue) < 0.1f);   // a beginner forgets
    }

    [Fact]
    public void Related_Work_Lends_A_Share_Of_Experience()
    {
        var p = new Profession();
        WorkMonths(p, "smith", 0, 12 * 10);
        int month = 12 * 10;
        Assert.Equal(0f, p.Years("weaponsmith", month, Catalogue));
        Assert.Equal(6f, p.EffectiveYears("weaponsmith", month, Catalogue), 2);   // smith -> weaponsmith 0.6
        Assert.Equal(LevelIndex("journeyman"), p.Level("weaponsmith", month, Catalogue)); // skilled at 8.75 of 15
    }
}

// Skill counts (phase 3): a worker's level changes what their job gives.
public class SkillTests
{
    private static RaceManager Race()
    {
        RaceProgression.Compat.Rng.InitState(1);
        var previous = RaceProgression.Compat.Debug.Sink;
        RaceProgression.Compat.Debug.Sink = (level, message) => { };
        try
        {
            var races = new RaceSystem(TestWorld.LoadedGameManager(), new TimeCounter());
            races.CreateRaces.CreateRacesStart();
            return races.RaceDataHolder.raceManagersList.First(r => r.jobManager?.Jobs != null && r.technology != null);
        }
        finally { RaceProgression.Compat.Debug.Sink = previous; }
    }

    private static Character Worker(RaceManager race, string kind, int years)
    {
        var c = new Character(race, null, null, race.timeCounter);
        int month = race.professions.Month;
        for (int m = month - years * 12; m < month; m++) c.Profession.Work(kind, m, race.professions.Catalogue);
        return c;
    }

    [Fact]
    public void A_master_gathers_more_than_a_novice()
    {
        var race = Race();
        var job = new Job("farm", GameResource.MainFood, 100, 0, null);
        // Against the old balance (a typical workforce at x1.1): nobody on it counts as a Journeyman.
        Assert.Equal(91, ResourceManager.JobYield(job, race.technology));

        job.AssignedCharacter = Worker(race, "farming", 0);
        Assert.Equal(73, ResourceManager.JobYield(job, race.technology));   // 0.8 / 1.1
        job.AssignedCharacter = Worker(race, "farming", 16); // farming masters in 16 years
        Assert.Equal(118, ResourceManager.JobYield(job, race.technology));  // 1.3 / 1.1
        Assert.Equal(1.5f / 1.15f, race.professions.Practice(job), 4);
    }

    [Fact]
    public void Skill_follows_the_kind_of_work_not_the_person()
    {
        var race = Race();
        var smith = Worker(race, "smith", 15);
        var farm = new Job("farm", GameResource.MainFood, 100, 0, null) { AssignedCharacter = smith };
        Assert.Equal(0.8f / 1.1f, race.professions.Skill(farm), 4);
        var forge = new Job("forge", GameResource.Craft, 0, 10, null) { Trade = TradeCatalogue.Standard.Trade("smith"), AssignedCharacter = smith };
        Assert.Equal(1.3f / 1.1f, race.professions.Skill(forge), 4);
    }
}
