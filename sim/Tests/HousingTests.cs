using System.Collections.Generic;
using System.IO;
using System.Linq;
using RaceProgression.Compat;
using Xunit;

public class HousingTests
{
    private const double Frame = 1.0 / 60;
    private static readonly BuildingCatalogue Catalogue = BuildingCatalogue.Standard;

    [Fact]
    public void Catalogue_loads_and_houses_grow_with_technology()
    {
        var houses = Catalogue.Houses.ToList();
        Assert.Equal(new[] { "mud_hut", "hut", "timber_house", "stone_house", "large_house" }, houses.Select(h => h.Id));
        Assert.Equal(new[] { 6, 8, 12, 16, 20 }, houses.Select(h => h.Capacity));
        // The mud hut needs nothing, so a race with no trees can always build.
        Assert.Empty(Catalogue.Get("mud_hut").Requires);
        Assert.Empty(Catalogue.Get("mud_hut").Cost);
        Assert.All(houses, h => Assert.All(h.Requires, id => Assert.NotNull(TechnologyTree.Standard.Get(id))));
        Assert.NotNull(TechnologyTree.Standard.Get(BuilderWorkforce.CompaniesTechnology));
    }

    [Fact]
    public void Catalogue_rejects_unknown_technologies_and_materials()
    {
        string Wrap(string house) => "{ \"materials\": [\"wood\"], \"buildings\": [ { \"id\": \"mud_hut\", \"category\": \"Housing\", \"capacity\": 6, \"labour\": 10 }, " + house + " ] }";
        Assert.Throws<InvalidDataException>(() => BuildingCatalogue.Parse(Wrap("{ \"id\": \"x\", \"category\": \"Housing\", \"capacity\": 8, \"labour\": 10, \"requires\": [\"nope\"] }"), TechnologyTree.Standard));
        Assert.Throws<InvalidDataException>(() => BuildingCatalogue.Parse(Wrap("{ \"id\": \"x\", \"category\": \"Housing\", \"capacity\": 8, \"labour\": 10, \"cost\": { \"gold\": 5 } }"), TechnologyTree.Standard));
        Assert.Throws<InvalidDataException>(() => BuildingCatalogue.Parse(Wrap("{ \"id\": \"x\", \"category\": \"Housing\", \"capacity\": 0, \"labour\": 10 }"), TechnologyTree.Standard));
    }

    [Fact]
    public void Construction_keeps_its_building()
    {
        var house = new Building(Catalogue.Get("hut"));
        var site = new Construction(house, new Town("t", new Vector2Int(0, 0), 1));
        Assert.Same(house, site.building);
        Assert.Equal(Catalogue.Get("hut").Labour, site.totalToConstruct);
    }

    [Fact]
    public void Materials_are_paid_as_the_work_progresses()
    {
        var site = new Construction(new Building(Catalogue.Get("stone_house")), new Town("t", new Vector2Int(0, 0), 1)); // wood 100, ore 300, labour 1800
        var store = new ResourceStruct(0, 1000, 30, 0, 0, 20, 0); // 50 ore in all, main and bonus

        // A tenth of the work costs a tenth of the materials.
        site.progress += BuildingManager.PayForWork(ref store, site, 180);
        Assert.Equal(180, site.progress);
        Assert.Equal(10, site.paid["wood"]);
        Assert.Equal(30, site.paid["ore"]);
        Assert.Equal(990, store.Wood);
        Assert.Equal(20, BuildingMaterial.Stock(store, "ore"));

        // Then ore runs short: only the work the remaining 20 ore pays for gets done.
        int done = BuildingManager.PayForWork(ref store, site, 1000);
        site.progress += done;
        Assert.Equal(120, done);
        Assert.Equal(50, site.paid["ore"]);
        Assert.Equal(0, BuildingMaterial.Stock(store, "ore"));
        Assert.Equal(0, BuildingManager.PayForWork(ref store, site, 100));
    }

    // Runs the bundled world and checks housing every month.
    [Trait("Category", "Simulation")]
    [Fact]
    public void Houses_follow_need_and_companies_come_with_Master_Builders()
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

            int maxBuilderJobs = 0, maxCompanies = 0;
            clock.OnMonthIncremented += () =>
            {
                foreach (var rm in rms.Where(r => r.hasSpawnedInitialCharacters))
                {
                    var houses = rm.buildingManager.AllTowns.SelectMany(t => t.Houses).ToList();
                    Assert.All(houses, h => Assert.NotNull(h.Definition));
                    Assert.Equal(houses.Count, houses.Distinct().Count());

                    var sites = HousingPlanner.Sites(rm);
                    int builderJobs = sites.Sum(s => s.jobs.Count);
                    Assert.True(builderJobs <= BuilderWorkforce.Capacity(rm), $"{builderJobs} builder jobs > capacity {BuilderWorkforce.Capacity(rm)}");
                    maxBuilderJobs = System.Math.Max(maxBuilderJobs, builderJobs);

                    var companies = rm.housing.Builders.Companies;
                    if (companies.Count > 0) Assert.True(rm.technology.Knows(BuilderWorkforce.CompaniesTechnology));
                    Assert.All(companies, c => Assert.InRange(c.Members.Count, 1, BuilderCompany.MaxMembers));
                    Assert.All(companies, c => Assert.Contains(c.Leader, c.Members));
                    Assert.Equal(companies.Sum(c => c.Members.Count), companies.SelectMany(c => c.Members).Distinct().Count());
                    maxCompanies = System.Math.Max(maxCompanies, companies.Count);

                    // Everyone in a house is in exactly one household.
                    var housed = rm.livingTogetherManager.LivingGroups.SelectMany(g => g.Members).ToList();
                    Assert.Equal(housed.Count, housed.Distinct().Count());
                }
            };

            clock.Update(true, Frame);
            while (clock.totalDays < 160 * clock.daysInYear) clock.Update(false, Frame);

            var alive = rms.Where(r => r.aliveCharacters.Characters.Count > 0).ToList();
            Assert.NotEmpty(alive);
            foreach (var rm in alive)
            {
                // No cap: a race with more people than 10 houses hold grows past the old 10 houses,
                // and there are beds for (nearly) everyone.
                int beds = rm.buildingManager.AllTowns.Sum(t => t.Beds);
                if (rm.aliveCharacters.Characters.Count > 60)
                    Assert.True(rm.buildingManager.AllTowns.Sum(t => t.Houses.Count) > 10, rm.raceProperties.RaceName + " stayed small");
                Assert.True(rm.housing.HomelessPeople <= rm.aliveCharacters.Characters.Count / 10, $"{rm.raceProperties.RaceName}: {rm.housing.HomelessPeople} homeless");
                Assert.True(beds >= rm.aliveCharacters.Characters.Count * 0.9, $"{rm.raceProperties.RaceName}: {beds} beds for {rm.aliveCharacters.Characters.Count}");
            }
            // Bigger houses arrive with technology, and building companies form.
            Assert.Contains(rms.SelectMany(r => r.buildingManager.AllTowns.SelectMany(t => t.Houses)), h => h.Capacity >= 12);
            Assert.True(maxCompanies > 0, "no building companies formed");
            Assert.True(maxBuilderJobs > 3, "builder jobs never grew");
        }
        finally
        {
            Debug.Sink = previousSink;
        }
    }
}
