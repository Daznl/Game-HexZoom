using System;
using System.Collections.Generic;

// A person's life story, for the People tab: dated events from birth to death. Written where
// things happen (birth, partner, children, coming of age, levels, expeditions, death) and by a
// monthly check for moves and changes of work (see LifeRecorder). It never changes the simulation.
public enum LifeEventKind : byte { Birth, Child, Partner, Widowed, CameOfAge, Work, Level, Moved, Expedition, Death }

public readonly struct LifeEvent
{
    public readonly int Day;           // TimeCounter.totalDays
    public readonly LifeEventKind Kind;
    // "{0}" and "{1}" stand for Other and Other2 (the screen links them to those people).
    public readonly string Text;
    public readonly Character Other;
    public readonly Character Other2;

    public LifeEvent(int day, LifeEventKind kind, string text, Character other, Character other2)
    {
        Day = day;
        Kind = kind;
        Text = text;
        Other = other;
        Other2 = other2;
    }

    // The text with plain names, for logs and tests.
    public string Plain => Text.Replace("{0}", Other?.Data.name ?? "someone").Replace("{1}", Other2?.Data.name ?? "someone");
}

public class LifeLog
{
    private List<LifeEvent> events;

    public IReadOnlyList<LifeEvent> Events => (IReadOnlyList<LifeEvent>)events ?? Array.Empty<LifeEvent>();

    // What the monthly check last saw (see LifeRecorder): their town, the work last logged, and
    // a different kind of work they have been doing for PendingMonths since PendingSince.
    public Town LastTown;
    public string LastWork;
    public string PendingWork;
    public int PendingSince;
    public int PendingMonths;

    // Kept in date order: an event can be logged after the fact (see LifeRecorder).
    public void Add(int day, LifeEventKind kind, string text, Character other = null, Character other2 = null)
    {
        events ??= new List<LifeEvent>(4);
        int at = events.Count;
        while (at > 0 && events[at - 1].Day > day) at--;
        events.Insert(at, new LifeEvent(day, kind, text, other, other2));
    }

    // The day they died, or -1 while alive.
    public int DeathDay
    {
        get
        {
            if (events == null) return -1;
            for (int i = events.Count - 1; i >= 0; i--)
            {
                if (events[i].Kind == LifeEventKind.Death) return events[i].Day;
            }
            return -1;
        }
    }
}
