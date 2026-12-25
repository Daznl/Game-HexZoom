// What a field grows, by the climate of its tile. The picture draws it (SimPlanet.FolkMap) and blight goes for one of them
// (Races: Shocks).
public static class Crops
{
    public const int Wheat = 0, Barley = 1, Millet = 2, Rice = 3;
    public static readonly string[] Names = { "wheat", "barley", "millet", "rice" };

    // Warmth in tenths of a degree, rain in mm a year, and whether there is water to flood a paddy with.
    public static int Of(int temperature, int rain, bool water)
    {
        if (temperature < 80) return Barley;
        if (temperature >= 200 && (rain >= 1400 || water && rain >= 900)) return Rice;
        if (temperature >= 180 && rain < 700) return Millet;
        return Wheat;
    }
}
