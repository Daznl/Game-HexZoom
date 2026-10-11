using RaceProgression.Compat;
using System.Collections;
using System.Collections.Generic;

public class RacePreference
{
    public enum RaceLandPreference
    {
        Lowland, Land, Highland, Mountain, Desert, Swamp
    }

    public Dictionary<RaceLandPreference, Dictionary<MapData.Blocktype, int>> LandPreferences =
        new Dictionary<RaceLandPreference, Dictionary<MapData.Blocktype, int>>()
    {
        {
            RaceLandPreference.Lowland,
            new Dictionary<MapData.Blocktype, int>
            {
                { MapData.Blocktype.Lowland, 20 },
                { MapData.Blocktype.Land, 10 }
            }
        },
        {
            RaceLandPreference.Land,
            new Dictionary<MapData.Blocktype, int>
            {
                { MapData.Blocktype.Land, 20 },
                { MapData.Blocktype.Lowland, 10 },
                { MapData.Blocktype.Hill, 10 }
            }
        },
        {
            RaceLandPreference.Highland,
            new Dictionary<MapData.Blocktype, int>
            {
                { MapData.Blocktype.Highland, 20 },
                { MapData.Blocktype.Hill, 10 },
                { MapData.Blocktype.Mountain, 10 },
                { MapData.Blocktype.Peak, 5 },
                { MapData.Blocktype.Snow, 5 }
            }
        },
        {
            RaceLandPreference.Mountain,
            new Dictionary<MapData.Blocktype, int>
            {
                { MapData.Blocktype.Highland, 5 },
                { MapData.Blocktype.Mountain, 20 },
                { MapData.Blocktype.Peak, 30 },
                { MapData.Blocktype.Snow, 20 }
            }
        },
        {
            RaceLandPreference.Desert,
            new Dictionary<MapData.Blocktype, int>
            {
                { MapData.Blocktype.Sand, 20 },
                { MapData.Blocktype.DryLand, 100 }
            }
        },
        {
            RaceLandPreference.Swamp,
            new Dictionary<MapData.Blocktype, int>
            {
                { MapData.Blocktype.Swamp, 20 },
                { MapData.Blocktype.Swamplowland, 20 }
            }
        },
    };

}
