using System;
using System.Linq;
using static MapData;

// The soil of cropland (package L3, docs/DECISIONS.md 130 on). Cropping tires it, resting restores it and herds dung it, and a
// field's yield follows it. A resting slot is closed for the year and keeps its place on the tile: it is not a ruin.
public static class Tilth
{
    // What one field slot worked for a whole year takes from the tile's soil.
    public const double Wear = 0.05, PloughWear = 0.03, RotationWear = 0.02;
    // What a year's rest gives back, and what the dung of a slot's worth of animals (Herds.PerSlot) adds to it.
    public const double Rest = 0.04, Dung = 0.03;
    // Without crop rotation: the years a field is cropped before it lies fallow, and the soil it must be above to be cropped again.
    public const int CroppedYears = 2;
    public const double Recovered = 0.8;
    // With crop rotation: the share of a tile's field slots that rest each year (selective breeding brings dung and fodder crops).
    public const float HalfShare = 0.5f, ThirdShare = 0.33f;

    // A crop's share of a full yield on soil this strong.
    public static float Yield(double soil) => 0.4f + 0.6f * (float)soil;

    // The same for a job: 1 for anything that isn't a field.
    public static float Yield(Job job) => job.SiteTag == "food" && job.Stock != null ? Yield(job.Stock.Soil) : 1f;

    // The soil a tile starts with and can get back to: its terrain's fertility for the race that first works it, at most 1.
    public static double Full(RaceManager race, Block block) =>
        Math.Min(1f, Terrain.Fertility(race.raceProperties.LandPreference, block));

    // A field slot worked for one day. What it takes is charged in autumn.
    public static void Cropped(RaceManager race, Job job)
    {
        if (job.SiteTag != "food" || job.Site == null || race.timeCounter == null) return;
        TechnologyManager tech = race.technology;
        double wear = tech?.Knows("crop_rotation") == true ? RotationWear : tech?.Knows("plough") == true ? PloughWear : Wear;
        job.Site.Wear += wear / race.timeCounter.daysInYear;
        job.Site.CropDays++;
    }

    // Once a month for the whole world, before the races' months: autumn charges the soil for the cropping, and each new year the
    // rested land recovers and it is settled which fields rest in the year ahead.
    public static void Month(GameManager game, RaceDataHolder races, TimeCounter clock)
    {
        int month = Sites.MonthOfYear(clock);
        bool autumn = month >= Site.Autumn && month < Site.Autumn + 3;
        if (!autumn && month != 0) return;
        foreach (TileStock stock in game.Land.Tiles.Values)
        {
            Site field = stock.Field;
            if (autumn)
            {
                stock.Soil = Math.Max(0, stock.Soil - field.Wear);
                field.Wear = 0;
            }
            else NewYear(game, races, stock);
        }
    }

    private static void NewYear(GameManager game, RaceDataHolder races, TileStock stock)
    {
        Site field = stock.Field;
        bool cropped = field.CropDays > 0;
        field.CropDays = 0;

        // What rested in the year gone by gets some strength back.
        double gain = Rest * field.Resting;
        if (field.Fallow || !cropped) gain = Math.Max(gain, Rest);
        if (gain > 0 && stock.Soil < stock.SoilFull)
        {
            gain += Dung * Grazing(game, stock);
            stock.Soil = Math.Min(stock.SoilFull, stock.Soil + gain);
        }

        // Which slots rest in the year ahead, by what the race working the tile knows (nobody: nothing changes but recovery).
        RaceManager owner = races?.raceManagersList.FirstOrDefault(r =>
            r.jobManager != null && r.aliveCharacters.Characters.Count > 0 && r.jobManager.IsWorked(stock.X, stock.Y));
        if (owner?.technology?.Knows("crop_rotation") == true)
        {
            field.Fallow = false;
            field.CropYears = 0;
            if (field.Capacity == 0) { field.Resting = 0; return; }
            // The turn moves on past the slots that have just rested.
            field.RestFrom = (field.RestFrom + field.Resting) % field.Capacity;
            // Parts of a slot add up, so a single-slot plot rests every other or every third year.
            field.RestOwed += field.Capacity * (owner.technology.Knows("selective_breeding") ? ThirdShare : HalfShare);
            field.Resting = (int)field.RestOwed;
            field.RestOwed -= field.Resting;
            return;
        }

        field.Resting = 0;
        field.RestOwed = 0;
        if (field.Fallow)
        {
            // Land that can't hold more than Recovered is cropped again once it is as good as it gets.
            if (stock.Soil > Math.Min(Recovered, stock.SoilFull - 0.001)) field.Fallow = false;
        }
        else if (!cropped) field.CropYears = 0;
        else if (owner != null && ++field.CropYears >= CroppedYears)
        {
            field.Fallow = true;
            field.CropYears = 0;
        }
    }

    // The animals on the tile and beside it, as a share of the dung it can take in: all of it from a slot's worth up.
    private static double Grazing(GameManager game, TileStock stock) =>
        Math.Min(1.0, (stock.Pasture.Herd.Animals + game.Grid.Neighbours(stock.X, stock.Y).Sum(n => game.Land.At(n.x, n.y)?.Pasture.Herd.Animals ?? 0))
                      / (double)Herds.PerSlot);
}
