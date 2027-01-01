// The village calendar: which day it is.
// Plain C#: no nodes. The hub subscribes OnDayAdvanced to GameEvents.DayAdvanced in _Ready.
// Raid days and the Bantayan warning join in phase 2.
public sealed class Calendar
{
    // Day 1 is the first day of the game.
    public int Day { get; private set; } = 1;

    public void OnDayAdvanced(int day)
    {
        Day = day;
    }
}
