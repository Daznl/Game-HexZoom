using System.Linq;

// Monthly, for one race: each settlement starts a building on the land it wants (Town.WantsLand, left by
// JobManager.BalanceFoodWorkers). The builders raise it like any other building (BuilderWorkforce), from the
// settlement's wood, and when it is finished its slots stand on the tile (Sites.Raised).
public static class LandPlanner
{
    // Land buildings a settlement raises at once: one, plus one per this many of its people.
    public const int PeoplePerExtraSite = 200;
    // Above everyday work and clearing, below the builders of a new settlement (Founding.BuilderPriority).
    public const int BuilderPriority = 30;

    public static void Update(RaceManager race)
    {
        if (race.gameManager?.Land == null) return;
        BuildingCatalogue catalogue = BuildingCatalogue.Standard;
        foreach (Town town in race.buildingManager.AllTowns)
        {
            Job job = town.WantsLand;
            town.WantsLand = null;
            // The job may have gone, or its land been built or begun, since it was wanted.
            if (job?.Site == null || job.Site.Raising > 0 || job.SiteSlot != job.Site.Capacity || !race.jobManager.availableJobs.Contains(job)) continue;
            int underWay = town.constructionsInProgress.Count(c => c.building.Definition.IsLand);
            if (underWay >= 1 + Settlements.People(town, race) / PeoplePerExtraSite) continue;

            string siteKind = Sites.Kinds.First(k => Sites.OfKind(job.Stock, k) == job.Site);
            var materials = new MaterialCheck(race, town);
            BuildingDefinition kind = catalogue.LandOf(siteKind)
                .Where(b => catalogue.Unlocked(b, race.technology) && materials.CanGet(b))
                .OrderByDescending(b => b.Slots).ThenBy(b => b.Labour).FirstOrDefault();
            if (kind == null) continue;

            Construction construction = race.buildingManager.StartHouse(town, kind);
            construction.TileX = job.TileX;
            construction.TileY = job.TileY;
            job.Site.Raising += kind.Slots;
        }
    }
}
