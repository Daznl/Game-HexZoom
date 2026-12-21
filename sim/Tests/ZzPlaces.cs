using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using SimPlanet;
using SimPlanet.Saving;
using Xunit;

// Temporary, not committed: lists what each save holds, to choose what to photograph.
public class ZzPlaces
{
    [Fact]
    public void Dump()
    {
        string folder = Environment.GetEnvironmentVariable("ZZ_SAVES");
        if (folder == null) return;
        foreach (string file in Directory.GetFiles(folder, "*.hxz"))
        {
            HistorySession s = HistorySession.Load(file, null, TestWorld.DataDirectory, out _);
            var game = s.Run.GameManager;
            int year = s.Day / 360;
            var towns = new List<object>();
            var races = s.Run.Races.RaceDataHolder.raceManagersList;
            foreach (RaceManager r in races)
            {
                if (r.buildingManager?.AllTowns == null) continue;
                var census = Settlements.Census(r);
                foreach (Town t in r.buildingManager.AllTowns.Concat(r.buildingManager.Ruins))
                {
                    bool river = false, coast = false;
                    foreach (var (x, y) in r.Grid.Touching(t.Location.x, t.Location.y).Append((t.Location.x, t.Location.y)))
                    {
                        var b = game.BlockAt(x, y);
                        if (b == null) continue;
                        river |= b.isRiver || b.isLake;
                        coast |= b.isCoast || !b.isLake && ExpeditionManager.IsWater(b);
                    }
                    towns.Add(new
                    {
                        race = r.raceProperties.RaceName, name = t.Name, tile = t.Location.y * HexGrid.Row + t.Location.x, people = census.GetValueOrDefault(t),
                        founded = t.FoundedYear, tier = t.TownLevel, works = t.Works.Select(w => w.Definition.Id).ToList(), ruin = t.Abandoned,
                        abandoned = t.AbandonedYear, houses = t.Houses.Count, empty = t.UnoccupiedHouse.Count, fallen = t.RuinedHouses, river, coast,
                        failing = LifeCycle.Failing(t),
                    });
                }
            }
            var tiles = new List<object>();
            foreach (TileStock stock in game.Land.Tiles.Values)
            {
                if (!stock.AnyBuilt) continue;
                var kinds = new Dictionary<string, object>();
                foreach (string kind in Sites.Kinds)
                {
                    Site site = Sites.OfKind(stock, kind);
                    if (site.Peak == 0) continue;
                    var states = new int[5];
                    for (int slot = 0; slot < site.Peak; slot++)
                        states[slot < site.Capacity && site.Rests(slot) ? 4 : (int)Sites.StateOf(stock, site, slot)]++;
                    kinds[kind] = states;
                }
                tiles.Add(new
                {
                    tile = stock.Y * HexGrid.Row + stock.X, kinds, soil = stock.SoilFull > 0 ? stock.Soil / stock.SoilFull : 0,
                    animals = stock.Pasture.Herd.Animals, species = stock.Pasture.Herd.Species.ToString(), ore = stock.Ore, fish = stock.Fish,
                });
            }
            File.WriteAllText(file + ".json", JsonConvert.SerializeObject(new { year, towns, tiles }));
        }
    }
}
