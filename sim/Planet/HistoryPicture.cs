using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Numerics;
using System.Text;
using HexZoom;
using static MapData;

namespace SimPlanet
{
    /// <summary>
    /// The planet drawn flat with the map's north up: land and sea, each race's homeland in its colour with its borders, rivers,
    /// roads between settlements, and the settlements themselves by size. The one hexagon of the map, with its opposite edges joined.
    /// </summary>
    public sealed class HistoryPicture
    {
        public static readonly (byte r, byte g, byte b)[] RaceColours =
        {
            (230, 25, 75), (60, 120, 230), (245, 190, 20), (60, 180, 75), (145, 30, 180), (245, 130, 48), (70, 240, 240),
            (240, 50, 230), (160, 110, 40), (0, 128, 128), (170, 110, 240), (128, 128, 0), (255, 150, 170), (0, 0, 128),
            (250, 220, 140), (100, 200, 160),
        };

        private readonly PlanetWorld planet;
        private readonly HexGrid grid;
        private readonly int scale;           // pixels to a level 1 hex across
        private readonly int width, height;
        private readonly int[] tileAt;        // each pixel's tile, or -1 outside the map
        private readonly Complex zoomTwice;
        private readonly Complex centre;
        private readonly double pixelsPerTile;

        public HistoryPicture(PlanetWorld planet, int tilePixels = 3)
        {
            this.planet = planet;
            grid = planet.Grid;
            Complex zoom = new Hex(2, 1).Position;
            zoomTwice = zoom * zoom;
            pixelsPerTile = tilePixels;
            scale = tilePixels * 7;
            // The map's hexagon of level 1 hexes, in the map's frame, is about (2R + 2) hexes wide; leave a margin.
            double reach = (planet.Source.Radius + 1.5);
            width = (int)Math.Ceiling(reach * 2 * 1.0 * scale);
            height = (int)Math.Ceiling(reach * 2 * Math.Sqrt(3) / 2 * 1.15 * scale);
            width -= width % 2; height -= height % 2;
            centre = new Complex(width / 2.0, height / 2.0);
            tileAt = new int[width * height];
            Planet p = planet.Source.Planet;
            for (int py = 0; py < height; py++)
                for (int px = 0; px < width; px++)
                {
                    Complex way = new Complex((px + 0.5 - centre.Real) / scale, (centre.Imaginary - py - 0.5) / scale);
                    Hex hex = Hex.At(way * zoomTwice);
                    int n = -1;
                    if (hex.Parent.Parent.Length <= p.Radius) n = (int)p.NumberOf(new PlanetCell(3, hex));
                    tileAt[py * width + px] = n;
                }
        }

        // Where a tile is, in pixels (the middle of it, in the map's frame; a position past an edge is as if the map went on).
        private Complex Pixel(Complex tilesFromMiddle) =>
            new Complex(centre.Real + tilesFromMiddle.Real * scale, centre.Imaginary - tilesFromMiddle.Imaginary * scale);

        private Dictionary<int, Complex> places = new Dictionary<int, Complex>();
        private Complex Place(int tile)
        {
            if (places.TryGetValue(tile, out Complex at)) return at;
            // The tile's hex on level 3 is a petal of a petal of a level 1 hex: its position in level 1 hexes is the hex's / zoom^2.
            int root = tile / 49, a = tile / 7 % 7, b = tile % 7;
            Hex hex = Hex.FromSpiralIndex(root).Child(a).Child(b);
            at = hex.Position / zoomTwice;
            places[tile] = at;
            return at;
        }

        // ---- Colours ----

        private static (byte r, byte g, byte b) Terrain(Block b)
        {
            if (b.isOcean)
                return b.blockType == Blocktype.Deepwater ? ((byte)18, (byte)38, (byte)88) : b.blockType == Blocktype.Water ? ((byte)30, (byte)68, (byte)130) : ((byte)62, (byte)122, (byte)172);
            if (b.isLake) return (90, 150, 200);
            (byte, byte, byte) c = b.blockType switch
            {
                Blocktype.Sand => ((byte)224, (byte)208, (byte)152),
                Blocktype.DryLand => ((byte)200, (byte)176, (byte)112),
                Blocktype.Lowland => ((byte)136, (byte)176, (byte)84),
                Blocktype.Land => ((byte)108, (byte)152, (byte)72),
                Blocktype.Hill => ((byte)146, (byte)146, (byte)84),
                Blocktype.Highland => ((byte)156, (byte)130, (byte)94),
                Blocktype.Mountain => ((byte)124, (byte)114, (byte)104),
                Blocktype.Peak => ((byte)196, (byte)196, (byte)196),
                Blocktype.Snow => ((byte)244, (byte)248, (byte)252),
                Blocktype.Swamp => ((byte)84, (byte)114, (byte)84),
                _ => ((byte)120, (byte)120, (byte)120),
            };
            if (b.hasWood || b.hasBonusWood) c = Mix(c, (24, 84, 40), 45);
            if (b.isSnowCovered) c = Mix(c, (240, 244, 250), 40);
            if (b.isRiver) c = Mix(c, (60, 120, 210), b.riverSize >= 2 ? 80 : 55);
            return c;
        }

        private static (byte r, byte g, byte b) Mix((byte r, byte g, byte b) a, (int r, int g, int b) c, int percent) =>
            ((byte)((a.r * (100 - percent) + c.r * percent) / 100), (byte)((a.g * (100 - percent) + c.g * percent) / 100), (byte)((a.b * (100 - percent) + c.b * percent) / 100));

        // ---- Drawing ----

        /// <param name="towns">Every settlement: where, how big (1-5), and which race (an index into RaceColours).</param>
        public byte[] Draw(IEnumerable<(int tile, int level, int race)> towns, TileLayer<byte> roads, int[] ownerOfTile)
        {
            var rgb = new byte[width * height * 3];
            var baseColour = new (byte r, byte g, byte b)[grid.Count];
            for (int n = 0; n < grid.Count; n++)
            {
                var c = Terrain(planet.Blocks[n]);
                int owner = ownerOfTile[n];
                if (owner >= 0 && !ExpeditionManager.IsWater(planet.Blocks[n])) c = Mix(c, Colour(owner), 38);
                baseColour[n] = c;
            }
            for (int i = 0; i < width * height; i++)
            {
                int n = tileAt[i];
                (byte r, byte g, byte b) c = n < 0 ? ((byte)12, (byte)12, (byte)16) : baseColour[n];
                rgb[i * 3] = c.r; rgb[i * 3 + 1] = c.g; rgb[i * 3 + 2] = c.b;
            }

            // Borders: where the land of one race meets another's, or unowned land, along the pixels between.
            for (int py = 0; py < height - 1; py++)
                for (int px = 0; px < width - 1; px++)
                {
                    int a = tileAt[py * width + px];
                    if (a < 0) continue;
                    foreach (int other in new[] { tileAt[py * width + px + 1], tileAt[(py + 1) * width + px] })
                    {
                        if (other < 0 || other == a) continue;
                        bool landA = !ExpeditionManager.IsWater(planet.Blocks[a]), landB = !ExpeditionManager.IsWater(planet.Blocks[other]);
                        if (!landA || !landB || ownerOfTile[a] == ownerOfTile[other]) continue;
                        int owner = ownerOfTile[a] >= 0 ? ownerOfTile[a] : ownerOfTile[other];
                        if (owner < 0) continue;
                        var edge = Mix(Colour(owner), (0, 0, 0), 45);
                        Put(rgb, px, py, edge);
                    }
                }

            // Roads: half a link from each tile that has one, so a road over the joined edge shows at both ends.
            var sides = Enumerable.Range(0, 6).Select(d => new Hex(0, 0).Neighbor((HexDirection)d).Position / zoomTwice).ToArray();
            for (int n = 0; n < grid.Count; n++)
            {
                byte links = roads[n];
                if (links == 0) continue;
                Complex from = Pixel(Place(n));
                for (int side = 0; side < 6; side++)
                {
                    if ((links & GameManager.RoadBit(side)) == 0) continue;
                    Complex to = Pixel(Place(n) + sides[side] * 0.5);
                    Line(rgb, from, to, (92, 58, 24));
                }
            }

            // Settlements: a disc as wide as the settlement is big, in the race's colour, ringed in black.
            foreach (var (tile, level, race) in towns)
            {
                Complex at = Pixel(Place(tile));
                double radius = (1.2 + level * 1.1) * pixelsPerTile / 3.0;
                Disc(rgb, at, radius + 1.0, (10, 10, 10));
                Disc(rgb, at, radius, Colour(race));
            }
            return Encode(rgb, width, height);
        }

        /// <summary>The map in muted colours with the tiles asked for picked out: where a species lives.</summary>
        public byte[] DrawRange(Func<int, bool> lives, (int r, int g, int b) colour)
        {
            var baseColour = new (byte r, byte g, byte b)[grid.Count];
            for (int n = 0; n < grid.Count; n++)
            {
                var c = Mix(Terrain(planet.Blocks[n]), (128, 128, 128), 45);
                baseColour[n] = lives(n) ? Mix(c, colour, 75) : c;
            }
            var rgb = new byte[width * height * 3];
            for (int i = 0; i < width * height; i++)
            {
                int n = tileAt[i];
                (byte r, byte g, byte b) c = n < 0 ? ((byte)12, (byte)12, (byte)16) : baseColour[n];
                rgb[i * 3] = c.r; rgb[i * 3 + 1] = c.g; rgb[i * 3 + 2] = c.b;
            }
            return Encode(rgb, width, height);
        }

        private static (byte r, byte g, byte b) Colour(int race) => RaceColours[race % RaceColours.Length];

        private void Put(byte[] rgb, int x, int y, (byte r, byte g, byte b) c)
        {
            if (x < 0 || y < 0 || x >= width || y >= height) return;
            int i = (y * width + x) * 3;
            rgb[i] = c.r; rgb[i + 1] = c.g; rgb[i + 2] = c.b;
        }

        private void Line(byte[] rgb, Complex a, Complex b, (byte, byte, byte) c)
        {
            int steps = (int)Math.Ceiling(Math.Max(Math.Abs(b.Real - a.Real), Math.Abs(b.Imaginary - a.Imaginary)) * 1.5) + 1;
            for (int i = 0; i <= steps; i++)
            {
                double t = i / (double)steps;
                int x = (int)Math.Round(a.Real + (b.Real - a.Real) * t), y = (int)Math.Round(a.Imaginary + (b.Imaginary - a.Imaginary) * t);
                Put(rgb, x, y, c);
            }
        }

        private void Disc(byte[] rgb, Complex at, double radius, (byte, byte, byte) c)
        {
            int r = (int)Math.Ceiling(radius);
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                    if (dx * dx + dy * dy <= radius * radius + 0.25) Put(rgb, (int)Math.Round(at.Real) + dx, (int)Math.Round(at.Imaginary) + dy, c);
        }

        // ---- PNG ----

        private static byte[] Encode(byte[] rgb, int width, int height)
        {
            using var body = new MemoryStream();
            using (var zip = new ZLibStream(body, CompressionLevel.Optimal, leaveOpen: true))
                for (int y = 0; y < height; y++)
                {
                    zip.WriteByte(0);
                    zip.Write(rgb, y * width * 3, width * 3);
                }
            var header = new byte[13];
            BinaryPrimitives.WriteInt32BigEndian(header, width);
            BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
            header[8] = 8;
            header[9] = 2;
            using var png = new MemoryStream();
            png.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
            Chunk(png, "IHDR", header);
            Chunk(png, "IDAT", body.ToArray());
            Chunk(png, "IEND", new byte[0]);
            return png.ToArray();
        }

        private static void Chunk(Stream png, string type, byte[] data)
        {
            byte[] content = Encoding.ASCII.GetBytes(type).Concat(data).ToArray();
            var number = new byte[4];
            BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
            png.Write(number);
            png.Write(content);
            uint crc = 0xFFFFFFFF;
            foreach (byte b in content)
            {
                crc ^= b;
                for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? 0xEDB88320 ^ (crc >> 1) : crc >> 1;
            }
            BinaryPrimitives.WriteUInt32BigEndian(number, ~crc);
            png.Write(number);
        }
    }
}
