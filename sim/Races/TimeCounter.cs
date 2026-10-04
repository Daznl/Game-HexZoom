using RaceProgression.Compat;
using System;
using System.Collections;
using System.Collections.Generic;

// The simulation clock. The host calls Update once per rendered frame with the frame's real duration
// and whether the pause key (Space) was pressed.
//
// Fixed HANDOFF.md bug #1. Unity added Time.fixedDeltaTime * daysInYear (7.2 days) per frame but fired
// OnDayIncremented only once per frame, and only noticed a month or year when a frame landed exactly on
// its first day. Most monthly/yearly events were skipped, including every race's start year, so no
// characters ever spawned. The clock now advances one day at a time and fires every day, month and
// year event in order.
public class TimeCounter
{
    public int daysInYear = 12 * 30; // 12 months * 30 days
    public int daysInMonth = 30; // Each month has 30 days

    // Simulation speed. One year per real second, which is what Unity's
    // "deltaTime * daysInYear" was aiming for.
    public double DaysPerSecond = 12 * 30;

    // Most days simulated in one Update, so a slow frame can't snowball. Time lost beyond this is dropped.
    public int MaxDaysPerUpdate = 30;

    private double elapsedDays;
    public int totalDays;
    private bool isCounting = false;
    public int currentYear;
    public int currentMonth;

    public bool IsCounting => isCounting;

    // Text shown in the time display (Unity rich-text markup).
    public string TimeText { get; private set; }

    // Declare the event
    public event Action OnYearIncremented;
    public event Action OnMonthIncremented;
    public event Action OnDayIncremented;
    public event Action<string> OnTimeTextChanged;


    // A dictionary to hold RaceManagers and their raceStarts
    private Dictionary<int, List<Action<TimeCounter>>> raceStartActions = new Dictionary<int, List<Action<TimeCounter>>>();
    public void SubscribeToRaceStart(int raceStart, Action<TimeCounter> action)
    {
        if (!raceStartActions.ContainsKey(raceStart))
        {
            raceStartActions[raceStart] = new List<Action<TimeCounter>>();
        }
        raceStartActions[raceStart].Add(action);
    }

    // Unity: Start()
    public TimeCounter()
    {
        elapsedDays = 0;
        totalDays = 0;
        currentMonth = 0;
        UpdateTimeDisplay();
    }

    public void ToggleCounting()
    {
        isCounting = !isCounting;
    }

    // Unity: Update(). togglePressed replaces Input.GetKeyDown(KeyCode.Space); deltaSeconds is the
    // real time since the last frame.
    public void Update(bool togglePressed, double deltaSeconds)
    {
        if (togglePressed)
        {
            isCounting = !isCounting;
        }

        if (!isCounting) return;

        elapsedDays += deltaSeconds * DaysPerSecond;
        int targetDays = (int)Math.Floor(elapsedDays);

        int daysThisUpdate = 0;
        while (totalDays < targetDays && daysThisUpdate < MaxDaysPerUpdate)
        {
            AdvanceOneDay();
            daysThisUpdate++;
        }

        if (totalDays < targetDays)
        {
            // Fell behind (slow frame): drop the backlog rather than trying to catch up.
            elapsedDays = totalDays;
        }

        if (daysThisUpdate > 0)
        {
            UpdateTimeDisplay();
        }
    }

    // Advances the clock by exactly one day and fires that day's events: the day, then the month if
    // this is the first day of a month, then the year (and any race starting that year).
    public void AdvanceOneDay()
    {
        totalDays++;
        currentMonth = totalDays / daysInMonth;
        currentYear = totalDays / daysInYear;

        // Trigger NewDayStarted event for each new day
        OnDayIncremented?.Invoke();

        if (totalDays % daysInMonth == 0)
        {
            // Invoke the month incremented event
            OnMonthIncremented?.Invoke();
        }

        if (totalDays % daysInYear == 0)
        {
            // Invoke the year incremented event
            OnYearIncremented?.Invoke();

            if (raceStartActions.ContainsKey(currentYear))
            {
                foreach (var action in raceStartActions[currentYear])
                {
                    action(this);
                }
                raceStartActions.Remove(currentYear); // Consider if you want to keep this
            }
        }
    }

    private void UpdateTimeDisplay()
    {
        int days = totalDays % daysInYear % daysInMonth; // Days in the current month
        int years = totalDays / daysInYear; // Total years passed
        int months = (totalDays % daysInYear) / daysInMonth; // Months in the current year

        TimeText = string.Format("<color=#FFFFFF>{0} Years, {1} Months, {2} Days</color>", years, months, days);
        OnTimeTextChanged?.Invoke(TimeText);
    }
}
