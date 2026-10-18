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

    // Land on a river is a little richer (flood plains).
    public const float RiverBonus = 0.15f;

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
        block == null ? 1f : Fertility(race.raceProperties.LandPreference, block);

    public static float Fertility(RacePreference.RaceLandPreference preference, Block block)
    {
        float fertility = BaseFertility.GetValueOrDefault(block.blockType, 1f);
        int liking = Liking(preference, block.blockType);
        if (liking >= 20) fertility = Math.Max(fertility, HomeFertility);
        else if (liking >= 10) fertility = Math.Max(fertility, LikedFertility);
        else if (liking >= 5) fertility = Math.Max(fertility, FamiliarFertility);
        if (block.isRiver) fertility += RiverBonus;
        if (block.isSnowCovered) fertility *= SnowCoverFertility;
        return fertility;
    }
}
