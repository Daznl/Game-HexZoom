using RaceProgression.Compat;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

public class Character
{
    public CharacterData Data;
    public FamilyRelations FamilyRelations;
    public LinkManager LinkManager;
    // Experience in each kind of work and the calling it gives (see Profession).
    public Profession Profession = new Profession();
    // What has happened in their life (see LifeLog).
    public readonly LifeLog Life = new LifeLog();
    // Unique within the race, in order of birth (names repeat).
    public readonly int Id;
    public TimeCounter timeCounter;
    // TimeCounter.totalDays of this character's most recent birth given; enforces BirthSpacingDays.
    public int LastBirthDay = int.MinValue / 2;
    // The settlement they last lived in (see Travel.Moved: when their home changes they set out from it).
    public Town FedBy;

    public Character(RaceManager raceManager, Character parent1, Character parent2, TimeCounter timeCounterInstance, Gender? specifiedGender = null)
    {
        string race = raceManager.raceProperties.RaceName;
        this.timeCounter = timeCounterInstance;
        Id = ++raceManager.CharactersEverBorn;

        // Initialize CharacterData first
        this.Data = new CharacterData(
            GenerateFullName(),
            specifiedGender ?? (Gender)Rng.Range(0, 2),
            race,
            GetCurrentDate(),
            true, // This could be adjusted based on actual homelessness status after living group assignment
            null, // Initial home, adjusted later if needed
            null // Initialize LivingWith directly based on character situation
        );

        // Initialize other properties
        this.FamilyRelations = new FamilyRelations();
        this.LinkManager = new LinkManager();
        this.LinkManager.IsLinked = false;
        this.LinkManager.LinkTime = 0;
        this.Data.lifeSpan = Rng.Range(raceManager.raceProperties.LifeSpan - 10, raceManager.raceProperties.LifeSpan + 10);
        this.LinkManager.LinkDates = new List<Date>();
        this.LinkManager.DelinkDates = new List<Date>();

        //if the character is not a starting character
        if (parent1 != null && parent2 != null)
        {
            // Now it's safe to use Data property
            FamilyRelations.Parents.Add(parent1);
            FamilyRelations.Parents.Add(parent2);

            FamilyRelations.AddSiblings(this, parent1, parent2);
            FamilyRelations.AddStepSiblings(this, parent1, parent2);
            // Add the new character to the parent's living group, if it exists
            raceManager.livingTogetherManager.AddCharacterToGroup(this, parent1.Data.LivingGroup);

            //if there are parents add the character to those parents
            parent1?.FamilyRelations.Children.Add(this);
            parent2?.FamilyRelations.Children.Add(this);

            int day = timeCounter.totalDays;
            Town town = raceManager.buildingManager == null ? null : Settlements.HomeOf(this, raceManager);
            Life.Add(day, LifeEventKind.Birth, town == null ? "Born to {0} and {1}" : $"Born to {{0}} and {{1}} in {town.Name}", parent1, parent2);
            parent1.Life.Add(day, LifeEventKind.Child, Data.gender == Gender.Male ? "A son, {0}, was born" : "A daughter, {0}, was born", this);
            parent2.Life.Add(day, LifeEventKind.Child, Data.gender == Gender.Male ? "A son, {0}, was born" : "A daughter, {0}, was born", this);
        }
        //is a starting character
        else
        {
            Town initialTown = raceManager.buildingManager.StartingTown;
            // For characters without parents, create a new living group
            var newGroup = new LivingGroup(new List<Character> { this }, false);
            raceManager.livingTogetherManager.AddLivingGroup(newGroup);
            // Since it's a new group, directly assign the character's LivingGroup to this new group
            this.Data.LivingGroup = newGroup;
            Life.Add(timeCounter.totalDays, LifeEventKind.Birth, initialTown == null ? $"One of the first {race}" : $"One of the first {race}, at {initialTown.Name}");
        }  
    }

    
    private string GenerateFullName()
    {
        string firstName = TextFileFunctions.GetRandomLineFromTextFile("TextFile/CharacterFirstNames");
        string lastName = TextFileFunctions.GetRandomLineFromTextFile("TextFile/CharacterLastNames");
        return $"{firstName} {lastName}";
    }

    public Date GetCurrentDate()
    {
        int currentYear = timeCounter.currentYear;
        int daysInYear = timeCounter.daysInYear;
        Date currentDate = new Date(currentYear, timeCounter.totalDays % daysInYear);

        return currentDate;
    }    
}
