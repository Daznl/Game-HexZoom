using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using static MapData;

// Formats rich inspection details for any map tile based on the world JSON and simulation state.
public static class TileInspectorFormatter
{
    private static readonly RiverSpriteManager riverSpriteManager = new RiverSpriteManager();

    public static string FormatTileDetails(GameManager gameManager, int x, int y, Func<int, string> getRaceName = null)
    {
        if (gameManager?.gameMapBlocks == null || gameManager.LoadedWorld == null)
        {
            return "[color=#e06c75]No map data loaded.[/color]";
        }

        int size = gameManager.mapSize;
        if (x < 0 || y < 0 || x >= size || y >= size)
        {
            return $"[color=#e06c75]Tile ({x}, {y}) is outside the map boundaries (0..{size - 1}).[/color]";
        }

        Block block = gameManager.gameMapBlocks[x, y];
        World world = gameManager.LoadedWorld;
        var sb = new StringBuilder();

        int godotCellY = size - 1 - y;

        // Header: Coordinates & Elevation
        sb.AppendLine($"[b][size=+3][color=#e5c07b]Tile ({x}, {y})[/color][/size][/b]");
        sb.AppendLine($"[color=#7f848e]World Grid: [X: {x}, Y: {y}] | Render Cell: [X: {x}, Y: {godotCellY}][/color]");
        sb.AppendLine();

        // 1. Terrain & Elevation
        sb.AppendLine("[b][color=#61afef]═══ TERRAIN & GEOGRAPHY ═══[/color][/b]");
        sb.AppendLine($"[b]Block Type:[/b] {FormatBlockTypeName(block.blockType)}{(block.isSnowCovered ? " [color=#e0f2fe](under snow)[/color]" : "")}");
        sb.AppendLine($"[b]Elevation Tier:[/b] {GetElevationTier(block.blockType)}");

        var geoFeatures = new List<string>();
        if (block.features != null)
        {
            foreach (var feature in block.features)
                geoFeatures.Add($"{feature.type}: [color=#d19a66]{feature.name}[/color] ({feature.blocks.Count} tiles)");
        }
        var waterBody = world.FindWaterBody(x, y);
        if (waterBody != null)
        {
            geoFeatures.Add($"Water Body: [color=#56b6c2]{waterBody.name}[/color] ({waterBody.type}, {waterBody.blocks?.Count ?? 0} tiles)");
        }
        if (block.isOcean)
        {
            string oceanName = !string.IsNullOrEmpty(world.ocean?.name) ? world.ocean.name : "Great Ocean";
            geoFeatures.Add($"Ocean ([color=#61afef]{oceanName}[/color], Zone {block.ocean})");
        }
        if (block.isCoast)
        {
            geoFeatures.Add("[color=#98c379]Coastline (Ocean Shore)[/color]");
        }

        // Lake lookup
        if (block.isLake)
        {
            string lakeName = FindLakeName(world, block.Lake, x, y, out int lakeSize);
            geoFeatures.Add($"Lake: [color=#56b6c2]{lakeName}[/color] (Index #{block.Lake}, {lakeSize} tiles)");
        }

        // Mountain Range lookup
        if (block.isMountainRange)
        {
            string rangeName = FindMountainRangeName(world, block.territory, block.mountainRange, out int rangeSize);
            geoFeatures.Add($"Mountain Range: [color=#d19a66]{rangeName}[/color] (Index #{block.mountainRange}, {rangeSize} tiles)");
        }

        // Named Peak lookup
        string peakName = FindPeakName(world, block.territory, x, y);
        if (!string.IsNullOrEmpty(peakName))
        {
            geoFeatures.Add($"Summit: [color=#e5c07b]{peakName}[/color]");
        }

        // Forest lookup
        if (IsForestTile(world, x, y, out string forestName))
        {
            geoFeatures.Add($"Forest: [color=#98c379]{forestName}[/color]");
        }

        if (geoFeatures.Count > 0)
        {
            sb.AppendLine($"[b]Geological Features:[/b] {string.Join(" • ", geoFeatures)}");
        }
        else
        {
            sb.AppendLine("[b]Geological Features:[/b] Open Terrain");
        }
        sb.AppendLine();

        // 2. Territory Information
        sb.AppendLine("[b][color=#61afef]═══ TERRITORY & REGION ═══[/color][/b]");
        if (block.isTerritory && block.territory >= 0)
        {
            Territory territory = world.territory?.FirstOrDefault(t => t.id == block.territory);
            if (territory != null)
            {
                string biomeColor = GetBiomeColor(territory.biome);
                sb.AppendLine($"[b]Territory:[/b] [color=#e5c07b]{territory.name}[/color] (ID: #{territory.id})");
                sb.AppendLine($"[b]Biome:[/b] [color={biomeColor}]{territory.biome}[/color]");

                bool isCapital = territory.center != null && territory.center.x == x && territory.center.y == y;
                string capitalText = isCapital ? " [color=#e5c07b]★ [TERRITORY CAPITAL / CENTER][/color]" : "";
                sb.AppendLine($"[b]Territory Center:[/b] ({territory.center?.x ?? 0}, {territory.center?.y ?? 0}){capitalText}");
                sb.AppendLine($"[b]Territory Size:[/b] {territory.blocks?.Count ?? 0} tiles");

                // Check borders
                string borderText = FindBorderInfo(territory, world, x, y);
                if (!string.IsNullOrEmpty(borderText))
                {
                    sb.AppendLine($"[b]Border Status:[/b] [color=#e5c07b]{borderText}[/color]");
                }

                // Land connections
                if (territory.landConnections != null && territory.landConnections.Count > 0)
                {
                    var connStrs = territory.landConnections.Select(cid =>
                    {
                        var ct = world.territory.FirstOrDefault(t => t.id == cid);
                        return ct != null ? $"{ct.name} (#{cid})" : $"Territory #{cid}";
                    });
                    sb.AppendLine($"[b]Neighboring Territories:[/b] {string.Join(", ", connStrs)}");
                }
            }
            else
            {
                sb.AppendLine($"[b]Territory ID:[/b] #{block.territory} (unnamed)");
            }
        }
        else
        {
            sb.AppendLine("[color=#7f848e]Neutral Waters / Unclaimed Wilderness (No Territory)[/color]");
        }
        sb.AppendLine();

        // 3. Hydrology & River Details
        sb.AppendLine("[b][color=#61afef]═══ HYDROLOGY & RIVERS ═══[/color][/b]");
        if (block.isRiver || block.river.isRiver)
        {
            RiverBlockData r = block.river;
            string riverName = FindRiverName(world, r.riverNumber);
            string pieceStyle = GetPieceStyleName(r);

            sb.AppendLine($"[b]River:[/b] [color=#61afef]{riverName}[/color] (ID: #{r.riverNumber})");
            sb.AppendLine($"[b]River Segment Type:[/b] [color=#98c379]{pieceStyle}[/color]");
            sb.AppendLine($"[b]Flow Index:[/b] Step {r.internalRiverNumber} from source");
            sb.AppendLine($"[b]Inflow From:[/b] {FormatDirection(r.previousRiverDirection, true)}");
            sb.AppendLine($"[b]Outflow Towards:[/b] {FormatDirection(r.nextRiverDirection, false)}");

            if (r.firstMergeDirection != Direction.NoDirection)
            {
                sb.AppendLine($"[b]Tributary Confluence:[/b] Inflow from {FormatDirection(r.firstMergeDirection, true)}");
            }
            if (r.secondMergeDirection != Direction.NoDirection)
            {
                sb.AppendLine($"[b]Secondary Confluence:[/b] Inflow from {FormatDirection(r.secondMergeDirection, true)}");
            }
        }
        else if (block.isLake)
        {
            sb.AppendLine("[color=#56b6c2]Lake Basin (Standing freshwater reservoir, no flowing river segment)[/color]");
        }
        else if (block.blockType == Blocktype.Water || block.blockType == Blocktype.Shallowwater || block.blockType == Blocktype.Deepwater)
        {
            sb.AppendLine("[color=#61afef]Open Saltwater / Oceanic Basin[/color]");
        }
        else
        {
            sb.AppendLine("[color=#7f848e]None (No river passes through this tile)[/color]");
        }
        sb.AppendLine();

        // 4. Natural Resources
        sb.AppendLine("[b][color=#61afef]═══ NATURAL RESOURCES ═══[/color][/b]");
        var resItems = new List<string>();
        int totalYield = 0;

        if (block.hasFood && block.resourcesAmount[0] > 0)
        {
            resItems.Add($"• [color=#98c379]Food:[/color] {block.resourcesAmount[0]}");
            totalYield += block.resourcesAmount[0];
        }
        if (block.hasBonusFood && block.resourcesAmount[1] > 0)
        {
            resItems.Add($"• [color=#a3e635]Bonus Food (Wild Game/Fish):[/color] {block.resourcesAmount[1]}");
            totalYield += block.resourcesAmount[1];
        }
        if (block.hasWood && block.resourcesAmount[2] > 0)
        {
            resItems.Add($"• [color=#d19a66]Timber / Wood:[/color] {block.resourcesAmount[2]}");
            totalYield += block.resourcesAmount[2];
        }
        if (block.hasBonusWood && block.resourcesAmount[3] > 0)
        {
            resItems.Add($"• [color=#e5c07b]Ancient Timber (Bonus Wood):[/color] {block.resourcesAmount[3]}");
            totalYield += block.resourcesAmount[3];
        }
        if (block.hasMainOre && block.resourcesAmount[4] > 0)
        {
            resItems.Add($"• [color=#60a5fa]Main Ore (Stone / Iron):[/color] {block.resourcesAmount[4]}");
            totalYield += block.resourcesAmount[4];
        }
        if (block.hasBonusOre && block.resourcesAmount[5] > 0)
        {
            resItems.Add($"• [color=#818cf8]Rich Mineral Vein (Bonus Ore):[/color] {block.resourcesAmount[5]}");
            totalYield += block.resourcesAmount[5];
        }
        if (block.hasLuxuryResource && block.resourcesAmount[6] > 0)
        {
            resItems.Add($"• [color=#f43f5e]Luxury Resource (Gems / Gold):[/color] {block.resourcesAmount[6]}");
            totalYield += block.resourcesAmount[6];
        }

        if (resItems.Count > 0)
        {
            foreach (var item in resItems) sb.AppendLine(item);
            sb.AppendLine($"[b]Total Resource Deposits:[/b] [color=#e5c07b]{totalYield} units[/color]");
        }
        else
        {
            sb.AppendLine("[color=#7f848e]None (Barren / No natural resource deposits on this tile)[/color]");
        }
        // What is left, once the tile has been worked (see TileStock).
        if (gameManager.Land?.At(x, y) is TileStock stock)
        {
            string Left(string what, double now, double full, double taken, bool regrows) => full <= 0 ? null
                : $"• {what}: {now:N0} of {full:N0} left{(now <= 0 ? ", worked out" : regrows && now < full ? ", regrowing" : "")} ({taken:N0} taken)";
            var left = new[]
            {
                Left("Wood", stock.Wood, stock.WoodFull, stock.WoodTaken, true),
                Left("Ore", stock.Ore, stock.OreFull, stock.OreTaken, false),
                Left("Rare stone", stock.Stone, stock.StoneFull, stock.StoneTaken, false),
                Left("Game", stock.Game, stock.GameFull, stock.GameTaken, true),
                Left("Fish", stock.Fish, stock.FishFull, stock.FishTaken, true),
            }.Where(l => l != null).ToList();
            // How the forest is managed (see Forests).
            if (stock.WoodFull > 0)
            {
                string forest = stock.Forest switch
                {
                    Forestry.WorkedHard => "Forest, worked hard (cut down to a quarter while its settlement is short of wood)",
                    Forestry.Clearing => $"Being cleared for fields (since Y{stock.ClearingYear})",
                    Forestry.Cleared => $"Cleared land (Y{stock.ClearedYear}), farmed",
                    _ => "Forest, kept (cut only down to half, so it regrows)",
                };
                left.Insert(0, $"• {forest}");
                if (stock.Forest == Forestry.Cleared) left.RemoveAll(l => l.StartsWith("• Wood"));
            }
            if (left.Count > 0)
            {
                sb.AppendLine("[b]Left on the land:[/b]");
                foreach (string l in left) sb.AppendLine(l);
            }
        }
        sb.AppendLine();

        // 5. Civilization & Settlement
        sb.AppendLine("[b][color=#61afef]═══ CIVILIZATION & STRUCTURES ═══[/color][/b]");
        if (gameManager.mapBuildings != null &&
            x < gameManager.mapBuildings.GetLength(0) &&
            y < gameManager.mapBuildings.GetLength(1) &&
            gameManager.mapBuildings[x, y] != null)
        {
            var building = gameManager.mapBuildings[x, y];
            string raceName = getRaceName?.Invoke(building.OwnerID) ?? $"Race #{building.OwnerID}";
            sb.AppendLine($"[b]Structure Type:[/b] [color=#e5c07b]{building.Type}[/color]");
            if (building.Name != null) sb.AppendLine($"[b]Settlement:[/b] [color=#e5c07b]{building.Name}[/color]");
            if (building.Founded != null) sb.AppendLine($"[b]Founded:[/b] {building.Founded}");
            if (building.Buildings != null) sb.AppendLine($"[b]Buildings:[/b] {building.Buildings}");
            if (building.Wealth != null) sb.AppendLine($"[b]Wealth:[/b] {building.Wealth}");
            sb.AppendLine($"[b]Controlling Civilization:[/b] {raceName} (Owner ID: #{building.OwnerID})");
            sb.AppendLine($"[b]Building Sprite:[/b] {building.BuildingSprite ?? "Default"}");
        }
        else
        {
            sb.AppendLine("[color=#7f848e]Unsettled Wilderness (No active structures or inhabitants)[/color]");
        }

        return sb.ToString().TrimEnd();
    }

    private static string FormatBlockTypeName(Blocktype bt)
    {
        return bt switch
        {
            Blocktype.Deepwater => "[color=#1e3a8a]Deep Water[/color]",
            Blocktype.Water => "[color=#2563eb]Water[/color]",
            Blocktype.Shallowwater => "[color=#38bdf8]Shallow Water[/color]",
            Blocktype.Sand => "[color=#fde047]Sand[/color]",
            Blocktype.Lowland => "[color=#86efac]Lowland[/color]",
            Blocktype.DryLand => "[color=#ca8a04]Dry Land[/color]",
            Blocktype.Land => "[color=#22c55e]Land[/color]",
            Blocktype.Hill => "[color=#65a30d]Hill[/color]",
            Blocktype.Highland => "[color=#a16207]Highland[/color]",
            Blocktype.Mountain => "[color=#94a3b8]Mountain[/color]",
            Blocktype.Peak => "[color=#f8fafc]Peak (Snowcapped)[/color]",
            Blocktype.Snow => "[color=#e0f2fe]Snow[/color]",
            Blocktype.Swamp => "[color=#4d7c0f]Swamp[/color]",
            Blocktype.Swamplowland => "[color=#3f6212]Swamp Lowland[/color]",
            _ => bt.ToString()
        };
    }

    private static string GetElevationTier(Blocktype bt)
    {
        return bt switch
        {
            Blocktype.Deepwater => "Abyssal Trench / Deep Sea (-3)",
            Blocktype.Water => "Open Ocean / Continental Basin (-2)",
            Blocktype.Shallowwater => "Coastal Shallows / Reef (-1)",
            Blocktype.Sand => "Sea Level / Coastal Beach (0)",
            Blocktype.Lowland => "Low Elevation Basin / Meadow (1)",
            Blocktype.DryLand => "Arid Lowland (1)",
            Blocktype.Swamp => "Lowland Wetlands / Marsh (1)",
            Blocktype.Swamplowland => "Lowland Bog (1)",
            Blocktype.Land => "Standard Mainland (2)",
            Blocktype.Hill => "Moderate Elevation / Rolling Hills (3)",
            Blocktype.Highland => "High Elevation / Plateau (4)",
            Blocktype.Mountain => "Alpine Elevation / Rugged Mountain (5)",
            Blocktype.Snow => "Alpine Elevation / High Snow (5)",
            Blocktype.Peak => "Extreme Summit / Glacial Peak (6)",
            _ => "Unknown"
        };
    }

    private static string GetBiomeColor(string biome)
    {
        if (string.IsNullOrEmpty(biome)) return "#abb2bf";
        return biome.ToLowerInvariant() switch
        {
            "desert" => "#e5c07b",
            "swamp" => "#7fa87f",
            "mountain" => "#d19a66",
            "plains" => "#98c379",
            "temperate" => "#61afef",
            "island" => "#56b6c2",
            _ => "#abb2bf"
        };
    }

    private static string FormatDirection(Direction dir, bool isInflow)
    {
        return dir switch
        {
            Direction.up => isInflow ? "South (Upwards stream)" : "North (Flows Up)",
            Direction.down => isInflow ? "North (Downwards stream)" : "South (Flows Down)",
            Direction.left => isInflow ? "East (Leftwards stream)" : "West (Flows Left)",
            Direction.right => isInflow ? "West (Rightwards stream)" : "East (Flows Right)",
            Direction.NoDirection => isInflow ? "None (Origin / Spring)" : "None (Mouth / Terminus)",
            _ => "None"
        };
    }

    private static string GetPieceStyleName(RiverBlockData r)
    {
        string key = riverSpriteManager.DetermineSprite(r);
        return key switch
        {
            "riverStartSprite" => "Source / Headwaters (Spring)",
            "riverStartSpriteLeft" => "Source / Headwaters (Spring)",
            "riverStartSpriteUp" => "Source / Headwaters (Spring)",
            "riverStartSpriteRight" => "Source / Headwaters (Spring)",
            "riverEndSprite" => "River Mouth / Estuary (Lake / Ocean Entry)",
            "riverEndSpriteLeft" => "River Mouth / Estuary (Lake / Ocean Entry)",
            "riverEndSpriteUp" => "River Mouth / Estuary (Lake / Ocean Entry)",
            "riverEndSpriteRight" => "River Mouth / Estuary (Lake / Ocean Entry)",
            "riverStraightSprite" => "Straight River Channel (Vertical)",
            "riverStraightSpriteHorizontal" => "Straight River Channel (Horizontal)",
            "riverBendSprite" => "River Meander / Bend (Down-Right)",
            "riverBendSpriteDL" => "River Meander / Bend (Up-Right)",
            "riverBendSpriteLU" => "River Meander / Bend (Up-Left)",
            "riverBendSpriteUR" => "River Meander / Bend (Down-Left)",
            "riverTripleSprite" => "3-Way Confluence (Tributary Merge)",
            "riverTripleSprite1" => "3-Way Confluence (Tributary Merge)",
            "riverTripleSprite2" => "3-Way Confluence (Tributary Merge)",
            "riverTripleSprite3" => "3-Way Confluence (Tributary Merge)",
            "riverQuadSprite" => "4-Way Crossroads Confluence",
            _ => "Flowing River Channel"
        };
    }

    private static string FindLakeName(World world, int lakeIndex, int x, int y, out int lakeSize)
    {
        lakeSize = 0;
        if (world?.territory != null)
        {
            foreach (var t in world.territory)
            {
                if (t.lakes != null && lakeIndex >= 0 && lakeIndex < t.lakes.Count)
                {
                    var l = t.lakes[lakeIndex];
                    if (l.blocks != null && l.blocks.Any(c => c.x == x && c.y == y))
                    {
                        lakeSize = l.blocks.Count;
                        return !string.IsNullOrEmpty(l.name) ? l.name : $"Lake {lakeIndex}";
                    }
                }
            }
            // Fallback by index in any territory
            foreach (var t in world.territory)
            {
                if (t.lakes != null && lakeIndex >= 0 && lakeIndex < t.lakes.Count)
                {
                    var l = t.lakes[lakeIndex];
                    lakeSize = l.blocks?.Count ?? 0;
                    return !string.IsNullOrEmpty(l.name) ? l.name : $"Lake {lakeIndex}";
                }
            }
        }
        return $"Lake {lakeIndex}";
    }

    private static string FindMountainRangeName(World world, int territoryId, int rangeIndex, out int rangeSize)
    {
        rangeSize = 0;
        if (world?.territory != null)
        {
            var t = world.territory.FirstOrDefault(terr => terr.id == territoryId);
            if (t?.mountainRanges != null && rangeIndex >= 0 && rangeIndex < t.mountainRanges.Count)
            {
                var r = t.mountainRanges[rangeIndex];
                rangeSize = r.blocks?.Count ?? 0;
                return !string.IsNullOrEmpty(r.name) ? r.name : $"Mountain Range {rangeIndex}";
            }
            foreach (var anyT in world.territory)
            {
                if (anyT.mountainRanges != null && rangeIndex >= 0 && rangeIndex < anyT.mountainRanges.Count)
                {
                    var r = anyT.mountainRanges[rangeIndex];
                    rangeSize = r.blocks?.Count ?? 0;
                    return !string.IsNullOrEmpty(r.name) ? r.name : $"Mountain Range {rangeIndex}";
                }
            }
        }
        return $"Mountain Range {rangeIndex}";
    }

    private static string FindPeakName(World world, int territoryId, int x, int y)
    {
        if (world?.territory != null)
        {
            var t = world.territory.FirstOrDefault(terr => terr.id == territoryId);
            var pk = t?.peaks?.FirstOrDefault(p => p.x == x && p.y == y);
            if (pk != null && !string.IsNullOrEmpty(pk.name)) return pk.name;

            foreach (var anyT in world.territory)
            {
                var p = anyT.peaks?.FirstOrDefault(loc => loc.x == x && loc.y == y);
                if (p != null && !string.IsNullOrEmpty(p.name)) return p.name;
            }
        }
        return null;
    }

    private static bool IsForestTile(World world, int x, int y, out string forestName)
    {
        forestName = null;
        if (world?.forests != null)
        {
            foreach (var f in world.forests)
            {
                if (f.blocks != null && f.blocks.Any(c => c.x == x && c.y == y))
                {
                    forestName = !string.IsNullOrEmpty(f.name) ? f.name : "Woodland Forest";
                    return true;
                }
            }
        }
        if (world?.forestBlocks != null && world.forestBlocks.Any(c => c.x == x && c.y == y))
        {
            forestName = "Woodland Forest";
            return true;
        }
        return false;
    }

    private static string FindRiverName(World world, int riverNumber)
    {
        if (world?.rivers != null)
        {
            var r = world.rivers.FirstOrDefault(riv => riv.number == riverNumber);
            if (r != null && !string.IsNullOrEmpty(r.name)) return r.name;
        }
        return $"River {riverNumber}";
    }

    private static string FindBorderInfo(Territory territory, World world, int x, int y)
    {
        if (territory.borders == null) return null;
        foreach (var border in territory.borders)
        {
            if (border.blocks != null && border.blocks.Any(c => c.x == x && c.y == y))
            {
                var neighbor = world.territory?.FirstOrDefault(t => t.id == border.number);
                string neighborName = neighbor != null ? neighbor.name : $"Territory #{border.number}";
                return $"Border with {neighborName}";
            }
        }
        return null;
    }
}
