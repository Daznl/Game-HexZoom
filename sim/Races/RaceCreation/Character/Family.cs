using RaceProgression.Compat;
using System;
using System.Collections.Generic;
using static MapData;

public enum Gender
{
    Male,
    Female
}

public class Couple
{
    public List<Character> characters { get; set; }

    public Couple(Character partner1, Character partner2)
    {
        characters = new List<Character> { partner1, partner2 };
    }
}

public class LivingGroup
{
    public List<Character> Members { get; set; }
    public bool IsHoused { get; set; }
    public Building CurrentHome { get; set; } // This could be null for homeless groups
    // The settlement the household lives in, or last lived in while homeless (null: the capital).
    public Town Town { get; set; }

    public LivingGroup(List<Character> members, bool isHoused, Building currentHome = null)
    {
        Members = members;
        IsHoused = isHoused;
        CurrentHome = currentHome;
    }
}

public struct Date
{
    public int Years { get; set; }
    public int Days { get; set; }

    public Date(int years, int days)
    {
        Years = years;
        Days = days;
    }

    public override string ToString()
    {
        return $"Year: {Years}, Day: {Days}";
    }

}
