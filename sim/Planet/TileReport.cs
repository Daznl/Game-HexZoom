using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using static MapData;

namespace SimPlanet
{
    /// <summary>
    /// What the history knows about one level 3 hex, as lines for the game's inspector: what is left on the land, how its forest is managed,
    /// who works there, and the settlement on it. Read by the simulation's thread between two days and then never changed.
    ///
    /// Reading must not change anything, or watching a hex would change the history: several of the simulation's lookups make an entry on
    /// first asking (Land.Of, TradeManager.Of), so none of those is used here.
    /// </summary>
    public sealed class TileReport
    {
        public int Tile;
        public IReadOnlyList<string> Land;        // what is left, the forest, who works there
        public IReadOnlyList<string> Settlement;  // empty when no settlement stands (or is being founded) here

        internal static TileReport Read(PlanetHistory.HistoryRun run, IReadOnlyList<RaceManager> races, int tile)
        {
            var (x, y) = HexGrid.NameOf(tile);
            var land = new List<string>();
            var settlement = new List<string>();
            GameManager game = run.GameManager;
            Block block = game.gameMapBlocks[x, y];

            TileStock stock = game.Land.At(x, y);
            bool untouched = stock == null;
            stock ??= global::Land.Untouched(block, x, y);
            Left(land, stock, untouched);
            var built = global::Sites.Kinds.Select(k => (kind: k, site: global::Sites.OfKind(stock, k))).Where(s => s.site.Peak > 0 || s.site.Raising > 0)
                              .Select(s => $"{(s.kind == "racks" ? "drying racks" : s.kind)} {s.site.Capacity}{(s.site.Raising > 0 ? " (being built)" : "")}").ToList();
            if (built.Count > 0) land.Add("Built here (places): " + string.Join(", ", built));
            Workers(land, races, x, y);

            foreach (RaceManager race in races)
            {
                if (race.buildingManager?.StartingTown == null) continue;
                Town town = race.buildingManager.AllTowns.FirstOrDefault(t => t.Location.x == x && t.Location.y == y);
                if (town != null) Describe(settlement, race, town);
                foreach (Town ruin in race.buildingManager.Ruins.Where(t => t.Location.x == x && t.Location.y == y))
                {
                    settlement.Add($"Ruins of {ruin.Name} of the {race.raceProperties.RaceName}, abandoned in year {ruin.AbandonedYear}");
                    settlement.Add($"  Still standing: {ruin.Houses.Count} houses, {ruin.Works.Count} other buildings; fallen: {ruin.RuinedHouses + ruin.RuinedWorks}");
                }
                foreach (TownConstruction site in race.buildingManager.Foundings)
                    if (!site.Built && !site.Abandoned && site.location.x == x && site.location.y == y)
                    {
                        settlement.Add($"{site.town.Name} is being founded here by the {race.raceProperties.RaceName}");
                        settlement.Add($"Built: {100 * site.progress / Math.Max(1, site.totalToConstruct)}%");
                        if (site.town.FoundingStory != null) settlement.Add("Why here: " + site.town.FoundingStory);
                    }
            }
            return new TileReport { Tile = tile, Land = land, Settlement = settlement };
        }

        private static string N(double value) => Math.Floor(value).ToString("N0", CultureInfo.InvariantCulture);

        private static void Left(List<string> lines, TileStock stock, bool untouched)
        {
            var left = new List<string>();
            void One(string what, double now, double full, bool regrows)
            {
                if (full <= 0) return;
                left.Add($"  {what}: {N(now)} of {N(full)}{(now <= 0 ? ", worked out" : regrows && now < full ? ", regrowing" : "")}");
            }
            if (stock.Forest != Forestry.Cleared) One("Wood", stock.Wood, stock.WoodFull, true);
            One("Ore", stock.Ore, stock.OreFull, false);
            One("Stone", stock.Stone, stock.StoneFull, false);
            One("Gold and silver", stock.Precious, stock.PreciousFull, false);
            One("Game", stock.Game, stock.GameFull, true);
            One("Fish", stock.Fish, stock.FishFull, true);
            if (left.Count == 0) lines.Add("Left on the land: no wood, ore, stone, game or fish");
            else
            {
                lines.Add(untouched ? "Left on the land (untouched):" : "Left on the land:");
                lines.AddRange(left);
            }
            if (stock.WoodFull <= 0) return;
            lines.Add("Forest: " + (untouched ? "nobody works it" : stock.Forest switch
            {
                Forestry.WorkedHard => "worked hard, cut to a quarter while wood is short",
                Forestry.Clearing => $"being cleared for fields since year {stock.ClearingYear}",
                Forestry.Cleared => $"cleared in year {stock.ClearedYear}, now farmed",
                _ => "kept, cut only to half so that it grows back",
            }));
        }

        private static string Work(GameResource resource) => resource switch
        {
            GameResource.MainFood => "farming",
            GameResource.MainWood or GameResource.BonusWood => "cutting wood",
            GameResource.MainOre or GameResource.BonusOre => "mining",
            GameResource.LuxuryResource => "quarrying rare stone",
            GameResource.Precious => "digging gold and silver",
            GameResource.BonusFood => "hunting",
            GameResource.Fish => "fishing",
            GameResource.Herd => "herding",
            _ => "working",
        };

        private static void Workers(List<string> lines, IReadOnlyList<RaceManager> races, int x, int y)
        {
            var found = new List<string>();
            foreach (RaceManager race in races)
            {
                if (race.jobManager?.Jobs == null) continue;
                var here = race.jobManager.Jobs.Where(j => j.TileX == x && j.TileY == y && j.AssignedCharacter != null)
                                              .GroupBy(j => (town: j.Town ?? race.Capital, what: Work(j.ResourceType)));
                foreach (var group in here)
                {
                    var names = group.Select(j => j.AssignedCharacter.Data.name).ToList();
                    string who = string.Join(", ", names.Take(4)) + (names.Count > 4 ? $" and {names.Count - 4} more" : "");
                    found.Add($"  {names.Count} {group.Key.what} for {group.Key.town?.Name ?? race.raceProperties.RaceName}: {who}");
                }
            }
            if (found.Count == 0) lines.Add("Nobody works here");
            else
            {
                lines.Add("Who works here:");
                lines.AddRange(found);
            }
        }

        private static void Describe(List<string> lines, RaceManager race, Town town)
        {
            var tier = Settlements.Tier(town);
            int people = Settlements.People(town, race);
            bool capital = Settlements.IsCapital(town, race);
            lines.Add(town.Name);
            lines.Add($"{(capital ? "Capital " : "")}{tier.Name.ToLowerInvariant()} of the {race.raceProperties.RaceName}".TrimStart());
            lines.Add($"People: {N(people)}");
            if (town.WaterSupport > 0) // measured monthly; nothing to say before the first time
            {
                float capacity = Settlements.Capacity(town);
                string limit = Settlements.Limit(town);
                lines.Add($"Can support: {N(capacity)}, limited by {limit}" + (people > capacity ? $" ({people / capacity:0.0}x over)" : ""));
                int wells = Settlements.Wells(town);
                lines.Add($"  food for {N(town.FoodSupport)}; water for {N(town.WaterSupport)} ({wells} {(wells == 1 ? "well" : "wells")}"
                          + (Settlements.IsWaterside(town, race) ? ", beside water" : "") + ")"
                          + (town.FuelSupport < float.MaxValue ? $"; fuel for {N(town.FuelSupport)}" : ""));
                if (town.CrowdStrain > 0)
                    lines.Add($"  crowded town life: {1f - Settlements.StrainBirthFactor(town):P0} fewer births, {town.CrowdStrain * Settlements.StrainIllness:P0} more illness");
                if (capacity > Math.Min(town.FoodSupport, Math.Min(town.WaterSupport, town.FuelSupport)))
                    lines.Add($"  (a place always supports {N(Settlements.MinCapacity)}, living off the land round it)");
            }
            lines.Add($"Founded: year {town.FoundedYear}");
            lines.Add("Why here: " + (town.FoundingStory ?? (town.FoundedFor == null
                ? $"the first settlement of the {race.raceProperties.RaceName}, where they began"
                : $"for {town.FoundedFor}")));

            int eat = Math.Max(1, race.raceProperties.FoodConsumption);
            int food = town.Store.Food + town.Store.BonusFood;
            int fed = town.FoodState.People;
            lines.Add($"Food: {N(food)}" + (fed > 0 ? $", {N(food / (double)(town.FoodState.Rations(fed) * eat))} days' worth" : ""));
            if (fed > 0) lines.Add($"Diet: {Diet.Name(town.FoodState.Variety)}");

            var stores = new List<string>
            {
                $"wood {N(town.Store.Wood + town.Store.BonusWood)}",
                $"ore {N(town.Store.Ore + town.Store.BonusOre)}",
                $"rare stone {N(town.Store.LuxuryResource)}",
                $"gold and silver {N(town.Store.Precious)}",
            };
            if (race.trades != null)
                foreach (var (id, amount) in race.trades.HoldingsSoFar(town))
                    if (amount >= 1) stores.Add($"{id.Replace('_', ' ')} {N(amount)}");
            lines.Add("Stores: " + string.Join(", ", stores));

            lines.Add($"Houses: {town.Houses.Count}, with beds for {N(town.Beds)}");
            lines.Add("Buildings: " + (TownPlanner.Describe(town) ?? "none yet"));
            var raising = town.constructionsInProgress.GroupBy(c => c.building.Definition.Name)
                              .Select(g => g.Count() == 1 ? g.Key : $"{g.Key} x{g.Count()}").ToList();
            if (raising.Count > 0) lines.Add("Being built: " + string.Join(", ", raising));
        }
    }
}
