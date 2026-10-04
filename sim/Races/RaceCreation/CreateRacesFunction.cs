using System;
using RaceProgression.Compat;
using System.Collections;
using System.Collections.Generic;
using static MapData;
using static RacePreference;

public struct RaceProperties
{
    public string RaceName;
    public int LifeSpan;
    public int RaceStart;
    public int WorkingAge;
    public int BirthingAge;
    public int MaximumChildAmount;
    public int FertileUntilAge;
    public int BirthSpacingDays;
    public int TimeBeforeCanGiveBirth;
    public int BirthChance;
    public int LinkingChance;
    public int DeLinkingChance;
    public int RandomDeathChance;
    public int BirthStaticChance;
    public int RandomDeathStaticChance;
    public int LinkStaticChance;
    public string Description;
    // New fields for land and resource preferences
    public RacePreference.RaceLandPreference LandPreference;
    //public RacePreference.RaceResourcePreference ResourcePreference;

    //Stats
    public int Stamina;
    public int GatheringRate;
    public int MovementCost;
    public int FoodConsumption;
}

public class CreateRacesFunction
{
    //public RaceRelatedFunctions raceRelatedFunctions;
    public RacePreference racePreference;
    public RacePreferenceManager racePreferenceManager;
    public RaceProperties CreateRace()
    {
        //Debug.Log("Create Races Script");
        RaceProperties properties = new RaceProperties();

        properties.BirthStaticChance = 5000;
        properties.RandomDeathStaticChance = 1000000;
        properties.LinkStaticChance = 20000;

        // Set the race name
        properties.RaceName = TextFileFunctions.GetRandomLineFromTextFile("TextFile/RaceNames");

        // Set random values for the other fields
        properties.LifeSpan = Rng.Range(20, 100);

        // Ancient/longer-lived races emerge earlier in the world (starting around Year 5),
        // while shorter-lived races emerge later (up to Year 50).
        float lifespanNormalized = (100 - properties.LifeSpan) / 80f;
        int calculatedStart = 5 + (int)Math.Round(lifespanNormalized * 45f);
        int jitter = Rng.Range(-2, 3);
        properties.RaceStart = Math.Clamp(calculatedStart + jitter, 2, 50);

        properties.BirthingAge = (int)(0.2f * (properties.LifeSpan + 5));
        //Debug.Log("LifeSpan = " + properties.LifeSpan + "BirthingAge = " + properties.BirthingAge);

        // Children start working a little before adulthood, scaled to lifespan
        // (was a flat 20, which short-lived races barely reached).
        properties.WorkingAge = Math.Max(4, (int)(0.15f * (properties.LifeSpan + 5)));

        // Shorter-lived races have more children: 7 at lifespan 20, 4 at lifespan 100.
        properties.MaximumChildAmount = Math.Clamp((int)Math.Round(7.75f - properties.LifeSpan / 27f), 4, 7);

        // Women can have children from BirthingAge until about 60% of the lifespan.
        properties.FertileUntilAge = Math.Max(properties.BirthingAge + 5, (int)(0.6f * properties.LifeSpan));

        // Minimum gap between a woman's children: half a year at lifespan 20, 2.5 years at lifespan 100.
        properties.BirthSpacingDays = (int)(0.025f * properties.LifeSpan * 360);

        properties.TimeBeforeCanGiveBirth = (int)(0.01f * (properties.LifeSpan));

        properties.BirthChance = (int)(-0.03f * (properties.LifeSpan + 20) + 26);
        //Debug.Log("Birthchance = " + properties.BirthChance);

        properties.LinkingChance = (int)(-0.09f * ((properties.LifeSpan) - 500) + 10);
        //Debug.Log("LifeSpan = " + properties.LifeSpan + "RandomLinkingChance = " + properties.LinkingChance);

        properties.DeLinkingChance = (int)(0.05*(-0.09f * ((properties.LifeSpan) - 500)));

        //between 50 and 0
        // Chance per million per day. Scaled so about a quarter of a race dies of accidents or
        // illness before reaching its lifespan (35 at lifespan 20, 7 at lifespan 100). It was
        // nearly flat (37-43), so long-lived races lost most people before old age.
        properties.RandomDeathChance = (int)(700f / properties.LifeSpan);
        //Debug.Log("LifeSpan = " + properties.LifeSpan + "RandomDeathchance = " + properties.RandomDeathChance);

        RaceLandPreference landPref = racePreferenceManager.GetRandomLandPreference();

        properties.LandPreference = landPref;
        /*properties.ResourcePreference = resourcePref;*/

        //Stats
        properties.Stamina = 7;
        properties.GatheringRate = 1;
        properties.MovementCost = 1;
        // One food a day per person, so a farmer (1-5 food a day) feeds about two people.
        properties.FoodConsumption = 1;
        

        return properties;
    }
}
