using System.IO;
using System.Linq;
using RaceProgression.Compat;
using Xunit;

public class TechnologyTests
{
    private static readonly TechnologyTree Tree = TechnologyTree.Standard;

    // A race-less manager: Population is 0, so only technologies without conditions can be learned.
    private static TechnologyManager NewManager() => new TechnologyManager(null, Tree);

    // Runs days of one activity until the technology is known, or gives up.
    private static int DaysToLearn(TechnologyManager tech, string id, TechActivity activity, float perDay, int maxDays = 100000)
    {
        for (int day = 1; day <= maxDays; day++)
        {
            tech.AddActivity(activity, perDay);
            tech.AdvanceDay(0);
            if (tech.Knows(id)) return day;
        }
        return -1;
    }

    [Fact]
    public void Standard_tree_loads_and_is_valid()
    {
        Assert.True(Tree.Technologies.Count >= 80);
        Assert.Equal(5, Tree.Eras.Count);
        Assert.All(Tree.Technologies, t => Assert.True(t.Cost > 0));
        // Every era has technologies, and every category is used.
        Assert.All(Enumerable.Range(0, Tree.Eras.Count), era => Assert.Contains(Tree.Technologies, t => t.Era == era));
        Assert.All(Tree.Categories, c => Assert.Contains(Tree.Technologies, t => t.Category == c));
        // A prerequisite is never from a later era.
        foreach (var tech in Tree.Technologies)
        {
            foreach (string id in tech.Requires.Concat(tech.RequiresAny))
            {
                Assert.True(Tree.Get(id).Era <= tech.Era, $"{tech.Id} requires later-era {id}");
            }
        }
    }

    [Fact]
    public void Parse_rejects_unknown_prerequisites_and_cycles()
    {
        string Tech(string id, string requires) =>
            $"{{\"id\":\"{id}\",\"name\":\"{id}\",\"era\":0,\"category\":\"Food\",\"requires\":[{requires}],\"learnedBy\":{{\"food\":1}}}}";
        string File(params string[] techs) =>
            $"{{\"eras\":[\"A\"],\"categories\":[\"Food\"],\"technologies\":[{string.Join(",", techs)}]}}";

        Assert.Throws<InvalidDataException>(() => TechnologyTree.Parse(File(Tech("a", "\"missing\""))));
        Assert.Throws<InvalidDataException>(() => TechnologyTree.Parse(File(Tech("a", "\"b\""), Tech("b", "\"a\""))));
        Assert.Single(TechnologyTree.Parse(File(Tech("a", ""))).Technologies);
    }

    [Fact]
    public void Gathering_food_teaches_foraging_lore_and_applies_its_effect()
    {
        var tech = NewManager();
        var lore = Tree.Get("foraging_lore");
        Assert.Equal(TechnologyManager.TechState.Available, tech.State(lore));

        int days = DaysToLearn(tech, "foraging_lore", TechActivity.Food, 10f);
        Assert.Equal((int)System.Math.Ceiling(lore.Cost / 10f), days);
        Assert.Equal(lore.Effects["foodYield"], tech.Modifier(TechEffect.FoodYield), 3);
        Assert.Equal(TechnologyManager.TechState.Available, tech.State(Tree.Get("basket_weaving")));
    }

    [Fact]
    public void Activities_only_teach_the_technologies_that_use_them()
    {
        var tech = NewManager();
        DaysToLearn(tech, "foraging_lore", TechActivity.Food, 10f);
        Assert.True(tech.Progress("stone_tools") > 0); // learned partly from gathering
        Assert.Equal(0f, tech.Progress("animism"));    // learned from faith and community only
    }

    [Fact]
    public void Prerequisites_and_conditions_lock_technologies()
    {
        var tech = NewManager();
        Assert.Equal(TechnologyManager.TechState.Locked, tech.State(Tree.Get("agriculture")));

        tech.Learn("foraging_lore", 0);
        tech.Learn("basket_weaving", 0);
        tech.Learn("seed_gathering", 0);
        // Agriculture needs a population of 30, and this race has nobody.
        Assert.True(tech.PrerequisitesMet(Tree.Get("agriculture")));
        Assert.Equal(TechnologyManager.TechState.Locked, tech.State(Tree.Get("agriculture")));
    }

    [Fact]
    public void Choosing_a_government_closes_the_others()
    {
        var tech = NewManager();
        tech.Learn("despotism", 0);
        Assert.Equal(TechnologyManager.TechState.Known, tech.State(Tree.Get("despotism")));
        foreach (string id in new[] { "monarchy", "republic", "theocracy" })
        {
            Assert.Equal(TechnologyManager.TechState.Closed, tech.State(Tree.Get(id)));
        }
    }

    [Fact]
    public void Feudalism_needs_any_one_of_its_governments()
    {
        var tech = NewManager();
        tech.Learn("code_of_laws", 0);
        var feudalism = Tree.Get("feudalism");
        Assert.False(tech.PrerequisitesMet(feudalism));
        tech.Learn("theocracy", 0);
        Assert.True(tech.PrerequisitesMet(feudalism));
    }

    [Fact]
    public void Magic_needs_rare_stones_not_everyday_insight()
    {
        var tech = NewManager();
        tech.Learn("animism", 0);
        // Plenty of community life, but no luxury gathering: crystal lore never moves.
        for (int day = 0; day < 1000; day++)
        {
            tech.AddActivity(TechActivity.Community, 100f);
            tech.AdvanceDay(0);
        }
        Assert.Equal(0f, tech.Progress("crystal_lore"));
        Assert.True(tech.Knows("oral_tradition")); // while ordinary technologies are learned

        Assert.True(DaysToLearn(tech, "crystal_lore", TechActivity.Luxury, 50f) > 0);
    }

    [Fact]
    public void Effects_stack_and_multipliers_never_go_negative()
    {
        var tech = NewManager();
        Assert.Equal(1f, tech.Multiplier(TechEffect.Disease));
        tech.Learn("fire", 0);           // -10%
        tech.Learn("herbalism", 0);      // -20%
        Assert.Equal(0.7f, tech.Multiplier(TechEffect.Disease), 3);
        foreach (var t in Tree.Technologies) tech.Learn(t.Id, 0);
        Assert.True(tech.Multiplier(TechEffect.Disease) >= 0f);
    }

    [Fact]
    public void Job_yield_applies_technology_bonuses()
    {
        var tech = NewManager();
        var farm = new Job("farm", GameResource.MainFood, 100, 0, null);
        var hunt = new Job("hunt", GameResource.BonusFood, 100, 0, null);
        var wood = new Job("wood", GameResource.MainWood, 100, 0, null);
        Assert.Equal(100, ResourceManager.JobYield(farm, tech));

        tech.Learn("foraging_lore", 0); // +5% food
        tech.Learn("stone_tools", 0);   // +5% all gathering
        tech.Learn("spear_hunting", 0); // +15% hunting
        // Food has diminishing returns (bonus / (1 + bonus)): +10% gives +9%, +20% gives +17%.
        Assert.Equal(109, ResourceManager.JobYield(farm, tech));
        Assert.Equal(117, ResourceManager.JobYield(hunt, tech));
        Assert.Equal(105, ResourceManager.JobYield(wood, tech)); // other work gets the full bonus
        Assert.Equal(100, ResourceManager.JobYield(farm, null));
    }

    [Trait("Category", "Simulation")]
    [Fact]
    public void Races_progress_through_the_eras_in_a_simulation()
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

            clock.Update(true, 1.0 / 60);
            while (clock.totalDays < 120 * clock.daysInYear) clock.Update(false, 1.0 / 60);

            var started = races.RaceDataHolder.raceManagersList.Where(r => r.hasSpawnedInitialCharacters).ToList();
            Assert.NotEmpty(started);
            foreach (var rm in started)
            {
                var tech = rm.technology;
                // Every Primal technology is known within a few decades of starting.
                Assert.All(Tree.Technologies.Where(t => t.Era == 0), t => Assert.True(tech.Knows(t.Id), $"{rm.raceProperties.RaceName} lacks {t.Id}"));
                Assert.True(tech.CurrentEra >= 1);
                // ...but nobody has finished the tree.
                Assert.True(tech.Known.Count < Tree.Technologies.Count);
                Assert.Equal(tech.Known.Count, tech.Discoveries.Count);
                Assert.True(tech.ActivityTotals[TechActivity.Food] > 0);
            }
        }
        finally
        {
            Debug.Sink = previousSink;
        }
    }
}
