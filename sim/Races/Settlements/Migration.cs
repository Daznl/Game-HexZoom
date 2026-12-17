// A household moving from one settlement of its race to another: it gives up its house and lives in the new place, homeless
// until a house is built there. Its people set out with their share of food (Travel.Moved), and leave work behind them
// (JobManager.LeaveOtherSettlementsWork). Used for people looking for work (Settlements.Migrate) and for families driven off
// by famine (Shocks).
public static class Migration
{
    public static Town Of(LivingGroup group, RaceManager race) =>
        group.CurrentHome?.Town ?? group.Town ?? race.buildingManager.StartingTown;

    public static void Move(LivingGroup group, Town from, Town to)
    {
        if (group.CurrentHome != null)
        {
            Building house = group.CurrentHome;
            house.ClearOccupantGroup();
            from.OccupiedHouse.Remove(house);
            if (!from.UnoccupiedHouse.Contains(house)) from.UnoccupiedHouse.Add(house);
        }
        group.Town = to;
    }
}
