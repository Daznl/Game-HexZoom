using System;
using Xunit;

// Wild animals and hunting (see sim/docs/ANIMALS.md).
public class AnimalTests
{
    private static int Deer => Animals.Bit(Animal.Deer);

    private static TileStock Ground(int animals, double game = 10_000) =>
        new TileStock { Animals = animals, Game = game, GameFull = 10_000 };

    [Fact]
    public void Species_fit_the_bits_of_a_tile_and_each_is_listed_once_in_order()
    {
        var all = (Animal[])Enum.GetValues(typeof(Animal));
        Assert.True(all.Length <= 31);
        Assert.Equal(all.Length, Animals.All.Count);
        for (int i = 0; i < all.Length; i++) Assert.Equal(all[i], Animals.All[i].Animal);
    }

    [Fact]
    public void The_worlds_list_of_species_is_the_simulations()
    {
        Assert.Equal(Enum.GetNames(typeof(Animal)), Enum.GetNames(typeof(HexZoom.Creature)));
        for (int i = 0; i < Animals.All.Count; i++) Assert.Equal(Animals.All[i].Name, HexZoom.Wildlife.Names[i]);
    }

    [Fact]
    public void Thinned_game_gives_a_hunter_less()
    {
        var land = new LandStocks();
        Assert.Equal(100f, Land.Take(land, Ground(Deer), GameResource.BonusFood, 100));
        Assert.Equal(100f, Land.Take(land, Ground(Deer, 5_000), GameResource.BonusFood, 100));
        Assert.Equal(50f, Land.Take(land, Ground(Deer, 2_500), GameResource.BonusFood, 100));
        Assert.True(Land.Limits(GameResource.BonusFood, Ground(Deer)));
        // Where the animals aren't known (the square maps) hunting is as it was.
        Assert.False(Land.Limits(GameResource.BonusFood, Ground(0)));
        Assert.Equal(100f, Land.Take(land, Ground(0, 2_500), GameResource.BonusFood, 100));
    }

    [Fact]
    public void A_small_catch_from_thinned_game_adds_up_over_days()
    {
        var land = new LandStocks();
        TileStock stock = Ground(Deer, 4_000);
        float caught = 0;
        for (int day = 0; day < 100; day++) caught += Land.Take(land, stock, GameResource.BonusFood, 4);
        // Four a day at a little under four fifths of a load.
        Assert.InRange(caught, 290f, 320f);
    }

    [Fact]
    public void A_hunters_load_depends_on_the_animal_and_the_country()
    {
        var land = new LandStocks();
        Assert.Equal(140f, Land.Take(land, Ground(Animals.Bit(Animal.Bison)), GameResource.BonusFood, 100));
        Assert.Equal(80f, Land.Take(land, Ground(Animals.Bit(Animal.SmallGame)), GameResource.BonusFood, 100));
        Assert.True(Animals.Danger(Animals.Bit(Animal.Elephant)) > Animals.Danger(Deer));
        Assert.Equal(0f, Animals.Danger(Animals.Bit(Animal.SmallGame) | Animals.Bit(Animal.Wolf)));
        Assert.Equal(0f, Animals.Danger(0));
    }

    [Fact]
    public void Ordinary_land_with_animals_holds_a_little_game()
    {
        MapData.Block Tile(int animals) => new MapData.Block { blockType = MapData.Blocktype.Lowland, animals = animals, resourcesAmount = new int[7], fishStock = 0 };
        Assert.Equal(Land.ThinGamePoints * Land.WildGamePerPoint, Land.Untouched(Tile(Deer), 0, 0).GameFull);
        Assert.Equal(0, Land.Untouched(Tile(Animals.Bit(Animal.Wolf)), 0, 0).GameFull);
        Assert.Equal(0, Land.Untouched(Tile(0), 0, 0).GameFull);
    }

    [Fact]
    public void Quick_breeders_come_back_faster_than_slow_ones()
    {
        var land = new LandStocks();
        TileStock boar = Ground(Animals.Bit(Animal.WildBoar), 5_000), elephant = Ground(Animals.Bit(Animal.Elephant), 5_000);
        land.Regrowing.Add(boar);
        land.Regrowing.Add(elephant);
        for (int month = 0; month < 12; month++) Land.Month(land);
        Assert.True(boar.Game > elephant.Game + 1_000, $"{boar.Game} {elephant.Game}");
    }

    [Fact]
    public void Game_hunted_to_nothing_stays_gone_until_some_wander_in()
    {
        var land = new LandStocks();
        TileStock stock = Ground(Deer, 210);
        Land.Take(land, stock, GameResource.BonusFood, 1000);
        Assert.Equal(0, stock.Game);
        for (int month = 0; month < 24; month++) Land.Month(land, null, _ => false);
        Assert.Equal(0, stock.Game);
        for (int month = 0; month < 12 * 40; month++) Land.Month(land, null, _ => true);
        Assert.True(stock.Game > 9_000, $"{stock.Game}");
    }

    [Fact]
    public void Only_some_animals_can_be_ridden_or_yoked()
    {
        Assert.Equal(0, Animals.Ridden & Animals.Bit(Animal.WildCattle));
        Assert.NotEqual(0, Animals.Ploughing & Animals.Bit(Animal.WildCattle));
        // Pigs and sheep can be herded, but pull and carry nothing.
        int small = Animals.Bit(Animal.WildBoar) | Animals.Bit(Animal.WildSheep);
        Assert.Equal(small, Animals.Herded & small);
        Assert.Equal(0, (Animals.Ridden | Animals.Draught | Animals.Carrying) & small);
        Assert.Equal(0, Animals.Herded & (Animals.Bit(Animal.Deer) | Animals.Bit(Animal.Zebra) | Animals.Bit(Animal.Elephant)));
    }
}
