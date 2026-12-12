namespace SimPlanet
{
    // The numbers that turn a planet's climate into what the simulation finds on a tile. Few on purpose: the balance step (plan,
    // stage 3) tunes these and nothing else. Everything is whole numbers, so every machine makes the same world from a seed.
    public static class PlanetTuning
    {
        // ---- The hex correction ----
        // A worker's reach of 3 steps covers 37 hexes on the planet where it covered 25 squares on the map the sim was balanced on, so a
        // town would feed half as many again. Each tile's food is scaled by this many per cent (25/37 = 68) to keep a town's fields
        // worth what they were. This is the one number for it: the planet's generator is not touched.
        public const int FarmYieldPercent = 85;

        // ---- Wood (richness 0-100; the sim's WoodPerPoint turns it into timber) ----
        // Forest and jungle: 15 at the driest forest (rain 90 % of what the warmth dries up), rising 1 for every 2 points wetter up to +50.
        public const int ForestBase = 15, ForestMostWetter = 50;
        // Warm lands grow more: +15 from 20 degrees up (tenths), -15 below freezing; jungle gets +10 more and a bonus-wood stand of 25-45.
        public const int WarmForest = 15, ColdForest = 15, JungleExtra = 10, JungleBonusBase = 25;
        // Open woodland on other lands (not forest by the land rules): from this wetness up, so many in a thousand, richness 15-45.
        public const int WoodlandFrom = 50, WoodlandPerMille = 5, WoodlandMostPerMille = 450;
        public const int WoodlandBase = 15, WoodlandRange = 30;

        // ---- Game (bonus food; GamePerPoint 20 a point) ----
        // Chance in a thousand on each land (see Planet.GamePerMille), richness 5 + rain up to 20 + up to 20 by dice.
        public const int GameBase = 5, GameByRain = 20, GameByDice = 20;
        // Under this wetness (a quarter of what the warmth could dry up) there is a quarter of the game.
        public const int GameDryWetness = 25;

        // ---- Ore and stones (richness 0-100): kind's base + 0-39 by dice + 8 for each of the 6 neighbours holding the same ----
        public const int OreScale = 100;   // per cent: raise it to make mines richer (they are scarcer here than on Aethelgard)
        public const int StoneScale = 100; // the same for the rare stones

        // ---- Fish (stock a tile starts with; the sim's old fixed amounts were 5,000 sea, 2,000 lake, 1,000 shore) ----
        public const int ShelfFish = 5000, SeaFish = 3500, DeepFish = 1500, LakeFish = 2000, DeepLakeFish = 1600, CoastFish = 1000;
        public const int NearLandPercent = 25, RiverMouthPercent = 25;

        // ---- Rivers ----
        // A river tile (isRiver) is one with a river at least this big: 1 a river, 2 a big river, 3 a great one. Streams (size 0)
        // stay on the tile's sides and in its fish, and are not bridged.
        public const int RiverFromSize = 1;

        // ---- The land rules the sim's types need ----
        public const int DryWetness = 50;     // warm land (8 degrees up) drier than this is DryLand, not Land
        public const int WarmFrom = 80;       // tenths of a degree
        public const int SnowBelow = -60;     // tenths: colder than this and the ground lies under snow (Tundra's own line)
        public const int LowlandBelow = 250;  // metres: forest and jungle stand on Lowland under this, Land over it

        // ---- Homelands ----
        // One race to this many tiles of land that isn't ice (13 on a radius 30 planet), at most this many, and none under this much land.
        public const int LandPerRace = 2900, MostRaces = 16, MinLandForRace = 300;
        // A stretch of land smaller than this share of the average homeland (per cent) is left to sailors; one over WorthASeedShare gets a race.
        public const int SmallestLandShare = 35, WorthASeedShare = 60;
        // How far apart homelands start, as a share (per cent) of a homeland's radius; and how good a place must be (0-100) to start on.
        public const int SeedApartShare = 75, LivableQuality = 25;
        // A start needs at least this many trees within 3 steps (a race with none sends its whole first band for wood and starves).
        public const int MinWoodAtStart = 3;
        // And at least this much farming within 3 steps of where a race spawns, in flat fields (the 37 tiles hold 17 to 30 on most starts; below 24 a start was twice as likely to starve).
        public const float MinStartFertility = 24f;
        // How much the land a race likes counts against how good a place to live it is, in per cent.
        public const int AffinityWeight = 40;
        // What entering a tile costs while the land is shared out: a step, and what rough land, big rivers and swamp add.
        public const int StepCost = 10, MountainCost = 40, PeakCost = 80, HighlandCost = 8, HillCost = 4, SwampCost = 10, DesertCost = 6;
        public const int BigRiverCost = 30, GreatRiverCost = 60, SnowCoverCost = 4;
    }
}
