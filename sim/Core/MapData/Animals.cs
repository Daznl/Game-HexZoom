using System;
using System.Collections.Generic;
using System.Linq;

// The wild animals of the world (see sim/docs/ANIMALS.md). A tile's animals are bits of a number (Block.animals), one bit a
// species, in this order: add new species at the end. Which tiles each lives on is the planet's business (dotnet/HexZoom.Core/Wildlife.cs, the same list in the same order);
// square maps have none, and behave as before.
public enum Animal
{
    SmallGame, Deer, Bison, Seal, Zebra,
    // The wild ancestors of the animals that can be kept.
    WildCattle, WaterBuffalo, WildBoar, WildSheep, WildGoat, WildHorse, WildAss, WildCamel, Guanaco, Reindeer, Junglefowl, Elephant, Wildcat, Bees,
    // Predators.
    Wolf, BigCat, Bear,
}

public static class Animals
{
    /// <summary>One species: what it is called, and how fast its numbers grow back a year at their fastest (0: not hunted for food).</summary>
    public sealed class Species
    {
        public Animal Animal;
        public string Name;
        public float Growth;
        public bool Predator;
        public bool Hunted => Growth > 0;
        /// <summary>What a day's hunting of it brings home, beside a deer's 1.</summary>
        public float Meat = 1f;
        /// <summary>The chance a year that someone who hunts it for a living is killed by it.</summary>
        public float Danger;
    }

    private static Species S(Animal animal, string name, float growth, float meat = 1f, float danger = 0f, bool predator = false) =>
        new Species { Animal = animal, Name = name, Growth = growth, Meat = meat, Danger = danger, Predator = predator };

    // Small, quick-breeding animals come back fast, big slow ones hardly at all.
    public static readonly IReadOnlyList<Species> All = new[]
    {
        S(Animal.SmallGame, "small game", 0.9f, 0.8f, 0f), S(Animal.Deer, "deer", 0.5f, 1f, 0.002f), S(Animal.Bison, "bison", 0.3f, 1.4f, 0.012f), S(Animal.Seal, "seals", 0.3f, 1.2f, 0.006f),
        S(Animal.Zebra, "zebra", 0.4f, 1.1f, 0.004f), S(Animal.WildCattle, "wild cattle", 0.3f, 1.4f, 0.012f), S(Animal.WaterBuffalo, "wild buffalo", 0.3f, 1.4f, 0.015f),
        S(Animal.WildBoar, "wild boar", 0.7f, 1.1f, 0.008f), S(Animal.WildSheep, "wild sheep", 0.45f, 0.9f, 0.003f), S(Animal.WildGoat, "wild goats", 0.45f, 0.9f, 0.004f),
        S(Animal.WildHorse, "wild horses", 0.35f, 1.2f, 0.004f), S(Animal.WildAss, "wild asses", 0.35f, 1.0f, 0.003f), S(Animal.WildCamel, "wild camels", 0.25f, 1.2f, 0.003f),
        S(Animal.Guanaco, "guanacos", 0.35f, 1.0f, 0.002f), S(Animal.Reindeer, "reindeer", 0.45f, 1.1f, 0.002f), S(Animal.Junglefowl, "junglefowl", 0f),
        S(Animal.Elephant, "elephants", 0.1f, 1.6f, 0.025f), S(Animal.Wildcat, "wildcats", 0f), S(Animal.Bees, "wild bees", 0f),
        S(Animal.Wolf, "wolves", 0f, predator: true), S(Animal.BigCat, "big cats", 0f, predator: true), S(Animal.Bear, "bears", 0f, predator: true),
    };

    public static int Bit(Animal animal) => 1 << (int)animal;

    private static int Bits(params Animal[] animals) => animals.Aggregate(0, (bits, a) => bits | Bit(a));

    // What a people can do with the animals at hand (see TechnologyManager.ConditionsMet).
    /// <summary>Species that can be herded.</summary>
    public static readonly int Herded = Bits(Animal.WildCattle, Animal.WaterBuffalo, Animal.WildBoar, Animal.WildSheep, Animal.WildGoat,
        Animal.WildHorse, Animal.WildAss, Animal.WildCamel, Animal.Guanaco, Animal.Reindeer);
    public static readonly int Ridden = Bits(Animal.WildHorse, Animal.WildCamel);
    /// <summary>Strong enough to pull a cart.</summary>
    public static readonly int Draught = Bits(Animal.WildCattle, Animal.WaterBuffalo, Animal.WildHorse, Animal.WildAss);
    public static readonly int Ploughing = Bits(Animal.WildCattle, Animal.WaterBuffalo);
    public static readonly int Carrying = Bits(Animal.WildCattle, Animal.WildHorse, Animal.WildAss, Animal.WildCamel, Animal.Guanaco, Animal.Reindeer);
    public static bool Has(int animals, Animal animal) => (animals & Bit(animal)) != 0;
    public static IEnumerable<Species> In(int animals) => All.Where(s => Has(animals, s.Animal));
    public static bool AnyHunted(int animals) => In(animals).Any(s => s.Hunted);

    /// <summary>What a day's hunting brings home on a tile with these animals, beside deer: the mean of the hunted species.</summary>
    public static float Meat(int animals) => Mean(animals, s => s.Meat, 1f);

    /// <summary>The chance a year that a hunter on a tile with these animals is killed by one.</summary>
    public static float Danger(int animals) => Mean(animals, s => s.Danger, 0f);

    private static float Mean(int animals, Func<Species, float> of, float none)
    {
        float sum = 0;
        int count = 0;
        foreach (Species s in All)
            if (s.Hunted && Has(animals, s.Animal)) { sum += of(s); count++; }
        return count == 0 ? none : sum / count;
    }

    /// <summary>How fast the game of a tile grows back: the mean of the hunted species on it.</summary>
    public static float Growth(int animals)
    {
        float sum = 0;
        int count = 0;
        foreach (Species s in All)
            if (s.Hunted && Has(animals, s.Animal)) { sum += s.Growth; count++; }
        return count == 0 ? 0f : sum / count;
    }
}
