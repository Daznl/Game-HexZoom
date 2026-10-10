using RaceProgression.Compat;
using System.Collections.Generic;
using System.Linq;
using System;

public class FamilyRelations
{
    public List<Character> Parents { get; set; } = new List<Character>();
    public List<Character> Children { get; set; } = new List<Character>();
    public List<Character> Siblings { get; set; } = new List<Character>();
    public List<Character> StepSiblings { get; set; } = new List<Character>();

    public void AddSiblings(Character newCharacter, Character parent1, Character parent2)
    {
        if (parent1 != null && parent2 != null)
        {
            var commonChildren = parent1.FamilyRelations.Children.Intersect(parent2.FamilyRelations.Children).ToList();
            foreach (var sibling in commonChildren)
            {
                if (sibling != newCharacter)
                {
                    newCharacter.FamilyRelations.Siblings.Add(sibling);
                    sibling.FamilyRelations.Siblings.Add(newCharacter);
                }
            }
        }
    }

    public void AddStepSiblings(Character newCharacter, Character parent1, Character parent2)
    {
        if (parent1 != null && parent2 != null)
        {
            var parent1UniqueChildren = parent1.FamilyRelations.Children.Except(parent2.FamilyRelations.Children).ToList();
            var parent2UniqueChildren = parent2.FamilyRelations.Children.Except(parent1.FamilyRelations.Children).ToList();


            var stepSiblings = parent1UniqueChildren.Union(parent2UniqueChildren).ToList();

            foreach (var stepSibling in stepSiblings)
            {
                if (stepSibling != newCharacter)
                {
                    newCharacter.FamilyRelations.StepSiblings.Add(stepSibling);
                    stepSibling.FamilyRelations.StepSiblings.Add(newCharacter);
                }
            }
            // (A Unity-era debug check here logged every step-sibling as an error, "Character Not
            // In Both Lists"; unique children are never in both lists by definition, so it was removed.)
        }
    }

    public bool IsSibling(Character other)
    {
        return Siblings.Contains(other);
    }
}