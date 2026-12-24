using System;
using System.Collections.Generic;
using static MapData;

// How well land feeds a race (see docs/EXPLORATION_AND_SETTLEMENTS.md, "Terrain and farming").
// Flat land farms best, rough and high land less, mountains hardly at all; river land is a little
// richer. A race farms its own kind of land (its land preference) as well as flat land: mountain
// folk raise crops and goats on the slopes where other races go hungry.
public static class Terrain
{
    // Share of the food a flat tile gives, by terrain.
    public static readonly IReadOnlyDictionary<Blocktype, float> BaseFertility = new Dictionary<Blocktype, float>
    {
        { Blocktype.Lowland, 1f }, { Blocktype.Land, 1f },
        { Blocktype.Swamplowland, 0.7f }, { Blocktype.Hill, 0.7f },
        { Blocktype.Highland, 0.55f }, { Blocktype.DryLand, 0.5f },
        { Blocktype.Swamp, 0.4f }, { Blocktype.Sand, 0.35f },
        { Blocktype.Mountain, 0.25f }, { Blocktype.Peak, 0.1f }, { Blocktype.Snow, 0.1f },
    };

    // Land on a river is a little richer (flood plains). On a planet the bigger rivers (size 2 and 3) leave more:
    // half as much again, then twice.
    public const float RiverBonus = 0.15f;

    // A river that counts for where a race starts. On a planet a tile holds many more rivers than a flat map's did (8-10 % of land
    // against 1.8 %, so one is nearly always in reach); only the big ones count there (2.0-2.6 %). Square maps have no sizes.
    public static bool IsMajorRiver(Block block) => block.isRiver && (block.riverSize < 0 || block.riverSize >= 2);

    // What a river does to going over it. Square maps have no sizes (riverSize -1): a river is a river. On a planet a big
    // river (2) costs twice as much to bridge and slows a crossing by a quarter, a great river (3) four times and by half.
    public static float CrossingFactor(Block block) => CrossingFactor(block.riverSize);
    public static float CrossingFactor(int riverSize) => riverSize switch { 2 => 2f, 3 => 4f, _ => 1f };
    public static float RiverDrag(Block block) => block.riverSize switch { 2 => 1.25f, 3 => 1.5f, _ => 1f };

    // Snow-covered land, hill or highland gives this share of what it would bare: a short,
    // cold growing season.
    public const float SnowCoverFertility = 0.5f;

    // A race's liking for a terrain (RacePreference, 5-100) lifts its fertility to at least this.
    public const float HomeFertility = 1f;      // liking 20 or more: its home terrain
    public const float LikedFertility = 0.85f;  // 10 or more
    public const float FamiliarFertility = 0.6f; // 5 or more

    // Water tiles count this much towards a site's value (fishing, before boats).
    public const float WaterSiteValue = 0.5f;

    private static readonly RacePreference Preferences = new RacePreference();

    // How much a race likes a terrain (0 if not at all).
    public static int Liking(RacePreference.RaceLandPreference preference, Blocktype type) =>
        Preferences.LandPreferences.TryGetValue(preference, out var liked) ? liked.GetValueOrDefault(type) : 0;

    // Share of a flat tile's food this tile gives the race (1 = flat land). Without a map, 1.
    public static float Fertility(RaceManager race, Block block) =>
        block == null ? 1f : Fertility(race.raceProperties.LandPreference, block) * (race.gameManager?.FertilityScale ?? 1f);

    // Share of the best pasture's yield this tile gives: grass bears poor ground better than crops do, so it falls half as fast,
    // and rich ground grazes no better than good. Under trees there is only browse and acorns.
    public const float WoodlandGrazing = 0.5f;
    public static float Grazing(RaceManager race, Block block) =>
        block == null ? 1f : (0.5f + 0.5f * Math.Min(1f, Fertility(race.raceProperties.LandPreference, block)))
                             * (block.hasWood || block.hasBonusWood ? WoodlandGrazing : 1f) * (race.gameManager?.FertilityScale ?? 1f);

    // Ground at least this good for a race's crops is for the plough: herds take it only as far as a farming village needs them
    // (JobManager.LandCandidates). Hills, dry land, highland and swamp are under it, unless the race is at home there.
    public const float Arable = 0.75f;
    public static bool Ploughable(RaceManager race, Block block) =>
        block == null || Fertility(race.raceProperties.LandPreference, block) >= Arable;

    public static float Fertility(RacePreference.RaceLandPreference preference, Block block)
    {
        float fertility = BaseFertility.GetValueOrDefault(block.blockType, 1f);
        int liking = Liking(preference, block.blockType);
        if (liking >= 20) fertility = Math.Max(fertility, HomeFertility);
        else if (liking >= 10) fertility = Math.Max(fertility, LikedFertility);
        else if (liking >= 5) fertility = Math.Max(fertility, FamiliarFertility);
        if (block.isRiver) fertility += block.riverSize > 1 ? RiverBonus * (1f + 0.5f * (block.riverSize - 1)) : RiverBonus;
        if (block.isSnowCovered) fertility *= SnowCoverFertility;
        return fertility;
    }
}
