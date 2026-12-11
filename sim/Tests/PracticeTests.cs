using System;
using System.Linq;
using Xunit;

// A technology advances only from work one era below it (see TechnologyManager, "Practice").
public class PracticeTests
{
    private static readonly TechnologyTree Tree = TechnologyTree.Standard;

    private static TechnologyManager NewManager() => new TechnologyManager(null, Tree);

    private static void LearnWithPrerequisites(TechnologyManager tech, string id)
    {
        var def = Tree.Get(id);
        foreach (string r in def.Requires) LearnWithPrerequisites(tech, r);
        if (def.RequiresAny.Count > 0 && !def.RequiresAny.Any(tech.Knows)) LearnWithPrerequisites(tech, def.RequiresAny[0]);
        tech.Learn(id, 0);
    }

    [Fact]
    public void A_farmer_works_with_every_food_technology_the_race_knows()
    {
        var tech = NewManager();
        Assert.Equal(1, tech.LineEras(TechActivity.Food));        // picking berries: Primal
        tech.Learn("basket_weaving", 0);
        Assert.Equal(0b11, tech.LineEras(TechActivity.Food));
        LearnWithPrerequisites(tech, "agriculture");
        Assert.Equal(0b111, tech.LineEras(TechActivity.Food));
        // Living together never goes beyond Tribal.
        Assert.Equal(TechnologyManager.HeadcountEras, tech.LineEras(TechActivity.Community));
    }

    // The Plough (Classical) needs Agriculture, Animal Husbandry and Iron Working. Food gathered
    // with only Primal and Tribal know-how doesn't move it; farming with Agriculture does.
    [Fact]
    public void Berry_pickers_never_push_a_classical_technology()
    {
        var tech = NewManager();
        foreach (string id in Tree.Get("plough").Requires) LearnWithPrerequisites(tech, id);
        Assert.Equal(TechnologyManager.TechState.Available, tech.State(Tree.Get("plough")));

        for (int day = 0; day < 100; day++)
        {
            tech.AddActivity(TechActivity.Food, 1000f, 0b11); // Primal and Tribal work only
            tech.AdvanceDay(0);
        }
        Assert.Equal(0f, tech.Progress("plough"));

        tech.AddActivity(TechActivity.Food, 1000f); // farmers who know Agriculture (Ancient)
        tech.AdvanceDay(0);
        Assert.True(tech.Progress("plough") > 0f);
    }

    // Mortar & Arches (Classical) is learned by building. Builders of timber houses (Tribal) don't
    // move it; masons building stone houses (Masonry, Ancient) do. With no ore there are no stone
    // houses, so the race is stuck with timber.
    [Fact]
    public void Timber_builders_never_reach_mortar_and_arches()
    {
        var tech = NewManager();
        foreach (string id in Tree.Get("construction").Requires) LearnWithPrerequisites(tech, id);
        var timber = BuildingCatalogue.Standard.Get("timber_house");
        var stone = BuildingCatalogue.Standard.Get("stone_house");

        for (int day = 0; day < 100; day++)
        {
            tech.AddActivity(TechActivity.Build, 1000f, tech.BuilderEras(timber));
            tech.AdvanceDay(0);
        }
        Assert.Equal(0f, tech.Progress("construction"));

        tech.AddActivity(TechActivity.Build, 1000f, tech.BuilderEras(stone));
        tech.AdvanceDay(0);
        Assert.True(tech.Progress("construction") > 0f);
    }

    [Fact]
    public void Trades_work_at_the_era_of_their_title()
    {
        var tech = NewManager();
        var shaman = TradeCatalogue.Standard.Trades.First(t => t.Id == "shaman");
        LearnWithPrerequisites(tech, "shamanism");
        Assert.Equal(1 << 1, tech.TradeEras(shaman));        // Shaman: Tribal
        LearnWithPrerequisites(tech, "priesthood");
        Assert.Equal(1 << 1 | 1 << 2, tech.TradeEras(shaman)); // Priest: Ancient as well
    }

    // With every kind of work done at every era the rules allow, the whole tree can be learned
    // (one government only). Population, town and contact conditions are skipped here.
    [Fact]
    public void Every_technology_can_be_reached_by_practice()
    {
        var tech = NewManager();
        var houses = BuildingCatalogue.Standard.Houses;
        var trades = TradeCatalogue.Standard.Trades;
        for (int day = 0; day < 20000 && tech.Known.Count < Tree.Technologies.Count; day++)
        {
            foreach (TechActivity a in Enum.GetValues(typeof(TechActivity))) tech.AddActivity(a, 5000f);
            foreach (var house in houses.Where(h => h.Requires.All(tech.Knows))) tech.AddActivity(TechActivity.Build, 5000f, tech.BuilderEras(house));
            foreach (var trade in trades.Where(t => t.Unlocked(tech) && t.Activity.HasValue)) tech.AddActivity(trade.Activity.Value, 5000f, tech.TradeEras(trade));
            tech.AdvanceDay(0);
            // Conditions (population, towns, contacts) aren't modelled here.
            foreach (var t in Tree.Technologies.Where(t => tech.State(t) == TechnologyManager.TechState.Locked && tech.PrerequisitesMet(t) && !tech.ConditionsMet(t)))
            {
                if (tech.Progress(t.Id) == 0f) tech.Learn(t.Id, 0);
            }
        }
        var missing = Tree.Technologies.Where(t => !tech.Knows(t.Id) && tech.State(t) != TechnologyManager.TechState.Closed).Select(t => t.Id).ToList();
        Assert.True(missing.Count == 0, "never learned: " + string.Join(", ", missing));
    }

    [Fact]
    public void Neighbours_only_teach_a_race_that_does_the_work_below()
    {
        var teacher = new RaceManager(new TimeCounter(), null);
        teacher.technology = NewManager();
        LearnWithPrerequisites(teacher.technology, "copper_working");

        var pupil = NewManager();
        foreach (string id in Tree.Get("copper_working").Requires) LearnWithPrerequisites(pupil, id);
        pupil.Contacts.Add(teacher);

        // No ore worked at all: nothing is picked up from the neighbour.
        pupil.AddActivity(TechActivity.Food, 10f);
        pupil.AdvanceDay(0);
        Assert.Equal(0f, pupil.Progress("copper_working"));

        // A little mining (Tribal): now the neighbour's knowledge helps too.
        pupil.AddActivity(TechActivity.Ore, 1f);
        pupil.AdvanceDay(0);
        float withTeacher = pupil.Progress("copper_working");
        Assert.True(withTeacher > 1f, $"progress {withTeacher}"); // far more than the 1 point mined
    }
}
