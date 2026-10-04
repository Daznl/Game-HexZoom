using RaceProgression.Compat;

// One line of a race's counters (see CharacterFunctions.UpdateCounterText), e.g. Section "Population",
// Label "Alive", Value "<color=lime>12</color>" (Unity rich-text markup).
public class CounterStat
{
    public string Section { get; }
    public string Label { get; }
    public string Value { get; }

    public CounterStat(string section, string label, string value)
    {
        Section = section;
        Label = label;
        Value = value;
    }
}
