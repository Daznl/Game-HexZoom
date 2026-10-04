using RaceProgression.Compat;
using System.Collections;
using System.Collections.Generic;
using System;
public class RaceRelatedFunctions
{
    public TimeCounter timeCounter;
    public CreateRacesFunction createRacesFunction;
    public GameManager gameManager;

    // Unity: Awake() found the TimeCounter in the scene; createRacesFunction was set in the inspector.
    public RaceRelatedFunctions(TimeCounter timeCounter, CreateRacesFunction createRacesFunction, GameManager gameManager)
    {
        this.timeCounter = timeCounter;
        this.createRacesFunction = createRacesFunction;
        this.gameManager = gameManager;
    }

    // Unity instantiated the RaceManager prefab and handed it a UI Text for its counters.
    public RaceManager CreateRaceManager(RaceProperties raceProperties)
    {
        // Debug.Log("Create Race Manager");
        RaceManager raceManager = new RaceManager(timeCounter, gameManager);
        raceManager.raceProperties = raceProperties;
        return raceManager;
    }
    public Dictionary<string, RaceProperties> CreateRaceDictionary(int numRaces)
    {
        Dictionary<string, RaceProperties> raceDictionary = new Dictionary<string, RaceProperties>();
        //Debug.Log("CreateRaceDictonary");
        for (int i = 1; i <= numRaces; i++)
        {
            RaceProperties race = createRacesFunction.CreateRace();
            raceDictionary.Add("Race" + i, race);
            // Debug.Log("Added race " + i + " to the dictionary: " + race.ToString());
        }

        return raceDictionary;
    }

    // Unity wrote these into the first N UI Text boxes (the scene had six); now every race gets one
    // and the UI displays the list.
    public List<string> WriteRaceProperties(Dictionary<string, RaceProperties> raceDictionary)
    {
        //writes the raceproperties to the text objects
        List<string> raceTexts = new List<string>();

        foreach (string raceName in raceDictionary.Keys)
        {
            RaceProperties race = raceDictionary[raceName];
            string raceText = string.Format("<color=#000000>RaceName:</color> <color=#FFFFFF>{0}</color>\n<color=#000000>LifeSpan:</color> <color=#FFFFFF>{1}</color>\n<color=#000000>RaceStart:</color> <color=#FFFFFF>{2}</color>\n<color=#000000>BirthingAge:</color> <color=#FFFFFF>{3}</color>\n<color=#000000>MaximumChildAmount:</color> <color=#FFFFFF>{4}</color>\n<color=#000000>TimeBeforeCanGiveBirth:</color> <color=#FFFFFF>{5}</color>\n<color=#000000>BirthChance:</color> <color=#FFFFFF>{6}%</color>\n<color=#000000>LinkingChance:</color> <color=#FFFFFF>{7}%</color>\n<color=#000000>DeLinkingChance:</color> <color=#FFFFFF>{8}%</color>\n<color=#000000>RandomDeathChance:</color> <color=#FFFFFF>{9}%</color>",
            race.RaceName, race.LifeSpan, race.RaceStart, race.BirthingAge, race.MaximumChildAmount, race.TimeBeforeCanGiveBirth, (float)(race.BirthChance / (float)race.BirthStaticChance * 100f), (float)(race.LinkingChance / (float)race.LinkStaticChance * 100f), (float)(race.DeLinkingChance / (float)race.LinkStaticChance * 100f), (float)(race.RandomDeathChance / (float)race.RandomDeathStaticChance * 100f));
            raceTexts.Add(raceText);
        }

        return raceTexts;
    }
}
