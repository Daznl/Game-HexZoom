using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using static MapData;

// Herds are animals (L4).
public class HerdTests
{
    private static (LandFixture f, TileStock stock) Pasture(int slots = 3, int animals = 0, HerdSpecies species = HerdSpecies.Cattle)
    {
        var f = new LandFixture();
        f.Clear();
        TileStock stock = f.FieldTile;
        Sites.Found(stock.Pasture, slots, 0);
        Put(f, stock, animals, species);
        f.Town.Store.Food = 100_000_000;
        return (f, stock);
    }

    private static void Put(LandFixture f, TileStock stock, int animals, HerdSpecies species)
    {
        stock.Pasture.Herd.Animals = animals;
        stock.Pasture.Herd.Species = species;
        stock.Pasture.Herd.Age = 1f;
        f.Game.Ledger.In(Ledger.Livestock, "test", animals);
    }

    private static void Month(LandFixture f, int year, int month)
    {
        f.At(year, month);
        Herds.Month(f.Game, f.Holder, f.Clock);
    }

    private static void Balanced(LandFixture f) =>
        Assert.DoesNotContain(Ledger.Mismatches(f.Game, f.Holder.raceManagersList),
                              m => m.StartsWith(Ledger.Livestock) || m.StartsWith(Ledger.Game) || m.StartsWith(TradeMaterial.Hides));

    [Theory]
    [InlineData(HerdSpecies.Cattle, false, 2)]
    [InlineData(HerdSpecies.Sheep, false, 4)]
    [InlineData(HerdSpecies.Pigs, false, 5)]
    [InlineData(HerdSpecies.Sheep, true, 4)]
    public void A_herd_breeds_once_a_year_by_its_kind(HerdSpecies species, bool breeding, int born)
    {
        var (f, stock) = Pasture(8, 20, species);
        if (breeding) f.Learn("selective_breeding");
        Month(f, 1, 0);
        Assert.Equal(20 + born, stock.Pasture.Herd.Animals);
        // The part of a young one owed is carried over.
        Assert.Equal(20 * Herds.Growth(species) * (breeding ? Herds.BreedingBonus : 1f) - born, stock.Pasture.Herd.Carry, 4);
        Month(f, 1, 1);
        Assert.Equal(20 + born, stock.Pasture.Herd.Animals);
        Balanced(f);
    }

    [Fact]
    public void A_short_winter_takes_some_of_a_herd_and_after_a_poor_harvest_more()
    {
        var (f, stock) = Pasture(8, 20);
        Month(f, 1, 9);
        Assert.Equal(20, stock.Pasture.Herd.Animals);
        f.Town.Store.Food = 0;
        f.Harvest(1f);
        Month(f, 1, 9);
        Assert.Equal(20 - 3, stock.Pasture.Herd.Animals);
        f.Harvest(0.5f);
        stock.Pasture.Herd.Animals = 20;
        Month(f, 2, 9);
        Assert.Equal(20 - 8, stock.Pasture.Herd.Animals);
    }

    [Fact]
    public void Murrain_takes_a_third_to_a_half_and_is_not_every_year()
    {
        var (f, stock) = Pasture(8, 40);
        int struck = 0, years = 400;
        for (int year = 1; year <= years; year++)
        {
            stock.Pasture.Herd.Animals = 40;
            Month(f, year, 3);
            int lost = 40 - stock.Pasture.Herd.Animals;
            if (lost == 0) continue;
            struck++;
            Assert.InRange(lost, (int)(40 * HealthManager.MinMurrainLoss), 40 * HealthManager.MaxMurrainLoss + 1);
        }
        Assert.InRange(struck, 2, 30);
    }

    [Fact]
    public void A_herd_is_never_over_its_pastures_room()
    {
        var (f, stock) = Pasture(1, Herds.PerSlot);
        for (int year = 1; year <= 5; year++)
        {
            Month(f, year, 0);
            Assert.True(stock.Pasture.Herd.Animals <= Herds.Room(stock.Pasture));
        }
        Balanced(f);
    }

    [Fact]
    public void Animals_over_the_room_are_driven_to_another_pasture_of_the_settlement()
    {
        var (f, stock) = Pasture(1, Herds.PerSlot + 6);
        TileStock other = f.FieldTiles.First(s => s != stock && f.Race.jobManager.TownOfTile(s.X, s.Y) == f.Town);
        Sites.Found(other.Pasture, 2, 0);
        Month(f, 1, 1);
        Assert.Equal(Herds.PerSlot, stock.Pasture.Herd.Animals);
        Assert.Equal(6, other.Pasture.Herd.Animals);
        Assert.Equal(HerdSpecies.Cattle, other.Pasture.Herd.Species);
        Balanced(f);
    }

    [Fact]
    public void An_empty_pasture_is_stocked_from_a_herd_with_animals_to_spare()
    {
        var (f, stock) = Pasture(2, 14);
        f.Learn("husbandry");
        TileStock other = f.FieldTiles.First(s => s != stock && f.Race.jobManager.TownOfTile(s.X, s.Y) == f.Town);
        Sites.Found(other.Pasture, 2, 0);
        Month(f, 1, 1);
        Assert.True(other.Pasture.Herd.Animals > 0, "not stocked");
        Assert.Equal(14, stock.Pasture.Herd.Animals + other.Pasture.Herd.Animals);
        Balanced(f);
    }

    [Fact]
    public void Animals_are_bought_from_a_race_it_trades_with()
    {
        var (f, stock) = Pasture(2, 0);
        f.Learn("husbandry", "barter", "trade_routes");
        RaceManager seller = f.Holder.raceManagersList.First(r => r != f.Race && r.jobManager != null && r.jobManager.Jobs.Any(j => j.SiteTag == "food"));
        if (!seller.hasSpawnedInitialCharacters) seller.characterFunctions.SpawnInitialCharacters(seller, seller.timeCounter);
        Town market = seller.buildingManager.StartingTown;
        TileStock theirs = seller.jobManager.Jobs.First(j => j.SiteTag == "food" && j.Town == market).Stock;
        Sites.Found(theirs.Pasture, 2, 0);
        Put(f, theirs, 14, HerdSpecies.Sheep);
        market.Store.Food = 100_000_000;
        // Neighbours, for the test: the drive is no further than from home.
        market.Location = f.Town.Location;
        f.Race.technology.Contacts.Add(seller);
        seller.technology.Contacts.Add(f.Race);
        // Merchants carry the trade.
        f.Race.trades.Coverage["merchant"] = 1f;
        Assert.True(Market.RaceReach(f.Race, seller) > 0f, "no trade between them");

        f.Town.Wealth = 0f;
        Month(f, 1, 1);
        Assert.Equal(0, stock.Pasture.Herd.Animals);
        f.Town.Wealth = 1000f;
        float had = market.Wealth;
        Month(f, 1, 2);
        int bought = stock.Pasture.Herd.Animals;
        Assert.True(bought > 0);
        Assert.Equal(14, bought + theirs.Pasture.Herd.Animals);
        Assert.Equal(1000f - f.Town.Wealth, market.Wealth - had, 3);
        Assert.True(f.Town.Wealth < 1000f);
    }

    [Fact]
    public void Taming_takes_game_from_the_tile_and_leaves_the_last_wild_ones()
    {
        var (f, stock) = Pasture(3, 0);
        f.Learn("animal_taming", "husbandry");
        stock.Animals = Animals.Bit(Animal.WildSheep);
        double had = stock.Game;
        stock.GameFull = stock.Game = 1000;
        f.Game.Ledger.In(Ledger.Game, "test", 1000 - had);
        for (int month = 1; month <= 60; month++)
            if (month % 3 != 0) Month(f, 1, 1);
        Assert.Equal(HerdSpecies.Sheep, stock.Pasture.Herd.Species);
        Assert.InRange(stock.Pasture.Herd.Animals, 1, Herds.Room(stock.Pasture) / 2);
        Assert.Equal(1000 - stock.Pasture.Herd.Animals * Herds.Meat(HerdSpecies.Sheep), stock.Game, 3);
        Balanced(f);

        stock.Pasture.Herd.Animals = 0;
        stock.Game = Land.GoneShare * stock.GameFull + Herds.Meat(HerdSpecies.Sheep) - 1;
        Month(f, 2, 1);
        Assert.Equal(0, stock.Pasture.Herd.Animals);
    }

    [Fact]
    public void Wild_animals_are_caught_nearby_and_driven_to_a_pasture_that_has_none()
    {
        var (f, stock) = Pasture(3, 0);
        f.Learn("animal_taming", "husbandry");
        stock.Animals = 0;
        foreach (var (x, y) in f.Race.jobManager.WorkedTiles.ToList())
            if (f.Game.Land.At(x, y) is TileStock other && other != stock) other.Animals = 0;
        TileStock wild = f.FieldTiles.First(s => s != stock && f.Race.Grid.Steps(stock.X, stock.Y, s.X, s.Y) <= Herds.CatchRange);
        wild.Animals = Animals.Bit(Animal.WildSheep);
        wild.Game = wild.GameFull = 1000;
        double here = stock.Game;
        Month(f, 1, 1);
        Assert.Equal(1, stock.Pasture.Herd.Animals);
        Assert.Equal(HerdSpecies.Sheep, stock.Pasture.Herd.Species);
        Assert.Equal(1000 - Herds.Meat(HerdSpecies.Sheep), wild.Game, 3);
        Assert.Equal(here, stock.Game, 3);
    }

    [Fact]
    public void A_herd_without_pasture_dies_off_and_is_booked_out()
    {
        var (f, stock) = Pasture(1, 6);
        stock.Pasture.Capacity = 0;
        Month(f, 1, 1);
        Assert.Equal(0, stock.Pasture.Herd.Animals);
        Balanced(f);
    }

    // The bundled map's settlement lies in the mountains: its open land made into lowland, and its work described again.
    private static LandFixture Meadows(Blocktype ground = Blocktype.Lowland)
    {
        var f = new LandFixture();
        f.Clear();
        f.Learn("animal_taming", "agriculture", "husbandry");
        f.At(3, Site.Autumn);
        f.Town.Store.Food = 100_000_000;
        foreach (TileStock stock in f.FieldTiles.ToList())
        {
            f.BlockOf(stock).blockType = ground;
            if (ground != Blocktype.Lowland)
            {
                f.BlockOf(stock).isRiver = false;
                Assert.False(Terrain.Ploughable(f.Race, f.BlockOf(stock)), $"{ground} is ploughland to this race");
            }
            f.Race.jobManager.Rewild(f.Race, stock.X, stock.Y);
        }
        return f;
    }

    [Fact]
    public void One_herder_tends_a_whole_pasture()
    {
        var (_, stock) = Pasture(3, Herds.PerHerder);
        Assert.Equal(1f, Herds.Share(stock.Pasture, 0));
        Assert.Equal(0f, Herds.Share(stock.Pasture, 1));
        stock.Pasture.Herd.Animals = Herds.PerHerder / 3;
        Assert.Equal(1f / 3f, Herds.Share(stock.Pasture, 0), 4);
        stock.Pasture.Herd.Animals = 1;
        Assert.Equal(0f, Herds.Share(stock.Pasture, 0));
    }

    [Fact]
    public void The_fields_round_a_pasture_feed_more_animals_and_make_work_for_more_herders()
    {
        var (f, stock) = Pasture(3, Herds.PerHerder);
        Sites.Found(stock.Field, 6, 0);
        Month(f, 1, 1);
        Assert.Equal(6 * Herds.PerFieldSlot, stock.Pasture.Herd.Stubble);
        Assert.Equal(2 * Herds.PerHerder, Herds.Room(stock.Pasture));
        Put(f, stock, 2 * Herds.PerHerder, HerdSpecies.Cattle);
        Assert.Equal(1f, Herds.Share(stock.Pasture, 1));
        Assert.Equal(0f, Herds.Share(stock.Pasture, 2));
        // Without the fields it carries only its own.
        stock.Field.Capacity = 0;
        Month(f, 1, 2);
        Assert.Equal(Herds.PerHerder, Herds.Room(stock.Pasture));
        Assert.True(stock.Pasture.Herd.Animals <= Herds.PerHerder);
    }

    [Fact]
    public void Two_pastures_share_the_grazing_of_a_field()
    {
        var (f, stock) = Pasture(1, 0);
        TileStock other = f.FieldTiles.First(s => s != stock && f.Race.jobManager.TownOfTile(s.X, s.Y) == f.Town && f.Race.Grid.Neighbours(stock.X, stock.Y).Any(n => n.x == s.X && n.y == s.Y));
        Sites.Found(other.Pasture, 1, 0);
        Sites.Found(stock.Field, 5, 0);
        Month(f, 1, 1);
        Assert.Equal(5 * Herds.PerFieldSlot, stock.Pasture.Herd.Stubble + other.Pasture.Herd.Stubble);
    }

    [Fact]
    public void Good_ground_is_kept_for_the_plough()
    {
        LandFixture f = Meadows();
        List<LandWant> Pastures() => f.Race.jobManager.LandCandidates(f.Race, f.Town).Where(w => w.Kind == "pasture").ToList();
        Sites.Found(f.FieldTile.Pasture, 1, 0);
        Put(f, f.FieldTile, Herds.PerHerder, HerdSpecies.Cattle);
        // No fields to speak of: no good ground for grass.
        Assert.Empty(Pastures());
        Sites.Found(f.FieldTile.Field, 30, 0);
        Assert.NotEmpty(Pastures());
        // And only among them, where the herd has their fallow.
        Assert.All(Pastures(), w => Assert.True(f.Race.Grid.Steps(w.X, w.Y, f.FieldTile.X, f.FieldTile.Y) <= 1, $"pasture away from the fields at {w.X},{w.Y}"));
        // With hills in reach, the herds go there.
        LandWant some = Pastures().First(w => w.X != f.FieldTile.X || w.Y != f.FieldTile.Y);
        TileStock hill = f.Game.Land.At(some.X, some.Y);
        f.BlockOf(hill).blockType = Blocktype.DryLand;
        f.BlockOf(hill).isRiver = false;
        Assert.False(Terrain.Ploughable(f.Race, f.BlockOf(hill)));
        f.Race.jobManager.Rewild(f.Race, hill.X, hill.Y);
        Assert.All(Pastures(), w => Assert.True(w.X == hill.X && w.Y == hill.Y));
    }

    [Fact]
    public void Good_ground_feeds_far_more_people_under_crops_than_under_grass()
    {
        // Three slots of each, at the same distance: all their workers against the pasture's one herder.
        float crops = JobManager.FoodSlots.Take(3).Sum(s => s.yield);
        Assert.True(crops >= 3f * JobManager.HerdSlots[0].yield, $"crops {crops}, grass {JobManager.HerdSlots[0].yield}");
    }

    [Fact]
    public void Poor_ground_loses_less_as_grazing_than_as_fields()
    {
        var f = new LandFixture();
        Block block = f.BlockOf(f.FieldTile);
        block.blockType = Blocktype.Lowland;
        block.isRiver = block.isSnowCovered = false;
        float crops = Terrain.Fertility(f.Race, block), grass = Terrain.Grazing(f.Race, block);
        block.isSnowCovered = true;
        Assert.Equal(0.5f, Terrain.Fertility(f.Race, block) / crops, 3);
        Assert.Equal(0.75f, Terrain.Grazing(f.Race, block) / grass, 3);
        block.isSnowCovered = false;
        block.hasWood = true;
        Assert.Equal(Terrain.WoodlandGrazing, Terrain.Grazing(f.Race, block) / grass, 3);
        block.hasWood = false;
        // A river's rich soil is for crops: grass is no better for it.
        block.isSnowCovered = false;
        block.isRiver = true;
        Assert.True(Terrain.Fertility(f.Race, block) > crops);
        Assert.Equal(grass, Terrain.Grazing(f.Race, block), 4);
    }

    [Fact]
    public void New_pasture_is_reckoned_by_its_animals_and_never_put_before_a_better_field()
    {
        LandFixture f = Meadows(Blocktype.DryLand);
        TileStock stock = f.FieldTile;
        Sites.Found(stock.Pasture, 3, 0);
        Put(f, stock, Herds.PerHerder, HerdSpecies.Cattle);
        Assert.Equal(1f / 3f, Herds.Promise(f.Race, stock, true), 4);
        TileStock empty = f.FieldTiles.First(s => s != stock);
        Assert.Equal(Herds.NewShare, Herds.Promise(f.Race, empty, true));
        var wants = f.Race.jobManager.LandCandidates(f.Race, f.Town);
        Assert.Contains(wants, w => w.Kind == "pasture");
        // Where a tile could be either, the field comes first.
        foreach (LandWant grass in wants.Where(w => w.Kind == "pasture" && w.Slot == 0))
            if (wants.FindIndex(w => w.Kind == "field" && w.Slot == 0 && !w.Woodland && w.X == grass.X && w.Y == grass.Y) is int field and >= 0
                && wants[field].Worth > grass.Worth)
                Assert.True(field < wants.FindIndex(w => w.Kind == "pasture" && w.Worth <= grass.Worth), $"pasture before the field at {grass.X},{grass.Y}");
    }

    [Fact]
    public void Of_two_pastures_the_one_beside_the_fields_comes_first()
    {
        LandFixture f = Meadows(Blocktype.DryLand);
        TileStock herd = f.FieldTile;
        Sites.Found(herd.Pasture, 3, 0);
        Put(f, herd, Herds.PerHerder, HerdSpecies.Cattle);
        var before = f.Race.jobManager.LandCandidates(f.Race, f.Town).Where(w => w.Kind == "pasture").ToList();
        LandWant last = before.Last(w => w.Worth == before[0].Worth);
        Assert.NotSame(before[0], last);
        Sites.Found(f.Game.Land.At(last.X, last.Y).Field, 1, 0);
        LandWant first = f.Race.jobManager.LandCandidates(f.Race, f.Town).First(w => w.Kind == "pasture");
        Assert.True(f.Race.Grid.Steps(first.X, first.Y, last.X, last.Y) <= 1, $"first {first.X},{first.Y}, field at {last.X},{last.Y}");
    }
}
