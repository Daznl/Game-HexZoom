using System;
using System.Collections.Generic;
using System.Numerics;
using HexZoom;

/// <summary>
/// Turns the generator's frames (see MakingFrame) into pictures of the flat map, on the thread the world is being made on.
/// It only reads them.
/// </summary>
public sealed class MakingPainter
{
    public const int Width = 900, Height = 780;

    private readonly WorldBridge _bridge;
    private readonly int[] _hexOf = new int[Width * Height]; // the level 3 hex under each pixel, or -1 off the map

    public MakingPainter(Planet planet, WorldBridge bridge)
    {
        _bridge = bridge;
        // The map is a hexagon of level 1 hexes, Radius rings of them round hex 0: just fit it in.
        double scale = Math.Max((2 * planet.Radius + 2.0) / Width, (Math.Sqrt(3) * planet.Radius + 2.0) / Height);
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                var at = new Complex((x - Width / 2.0) * scale, (Height / 2.0 - y) * scale);
                Hex hex = Hex.At(at * Complex.Pow(new Hex(2, 1).Position, 2));
                _hexOf[y * Width + x] = hex.Parent.Parent.Length <= planet.Radius ? (int)planet.NumberOf(new PlanetCell(3, hex)) : -1;
            }
    }

    private static readonly Dictionary<MakingStep, string> Titles = new()
    {
        [MakingStep.Plates] = "Tectonic plates spread from their starting points",
        [MakingStep.Continents] = "Continents grow, taking no notice of the plates",
        [MakingStep.Mountains] = "Where plates meet, mountains rise and trenches and rifts open",
        [MakingStep.Sea] = "The sea pours in",
        [MakingStep.Plains] = "Old land wears down to plains, and plateaus spread behind the ranges",
        [MakingStep.Weather] = "Wind carries rain across the land",
        [MakingStep.Rivers] = "Rivers cut their valleys",
        [MakingStep.Coasts] = "Waves cut cliffs and move the sand",
        [MakingStep.Lakes] = "Water fills the rivers and lakes",
        [MakingStep.Land] = "Forests, deserts, ice and grass take hold",
    };

    // One colour per Land, in the enum's order.
    private static readonly int[] Lands =
    {
        0x142b47, 0x1f4a6e, 0x3a7f8c, 0xd8c690, 0xc99a4e, 0x7fa650, 0x6a9440, 0x8a7a45,
        0x7a6340, 0x5c4a3c, 0xeef0f0, 0xcfe0e6, 0x2f6b34, 0x4d6a55, 0x17572f, 0x8f9b86,
    };

    public void Paint(MakingFrame frame)
    {
        var colours = new int[frame.Count];
        for (int n = 0; n < colours.Length; n++) colours[n] = Colour(frame, n);
        var pixels = new byte[Width * Height * 3];
        for (int i = 0; i < _hexOf.Length; i++)
        {
            int c = _hexOf[i] < 0 ? 0x1a1b21 : colours[_hexOf[i]];
            pixels[i * 3] = (byte)(c >> 16);
            pixels[i * 3 + 1] = (byte)(c >> 8);
            pixels[i * 3 + 2] = (byte)c;
        }
        _bridge.AddFrame(pixels, Titles[frame.Step]);
    }

    private static int Colour(MakingFrame f, int n)
    {
        switch (f.Step)
        {
            case MakingStep.Plates:
            case MakingStep.Continents:
                int plate = f.Plate(n);
                if (plate < 0) return 0x20242c;
                int colour = Wheel(plate, f.Step == MakingStep.Plates ? 0.55 : 0.30);
                return f.Step == MakingStep.Continents && f.Continent(n) >= 0 ? Mix(colour, 0xc8b88a, 0.7) : colour;
            case MakingStep.Mountains:
                return Ramp(f.Height(n), (-4000, 0x101828), (-1000, 0x2c3440), (0, 0x55564c), (1000, 0x8a7a55), (3000, 0xc0a880), (5500, 0xf2eee6));
            case MakingStep.Land:
                return f.River(n) && (int)f.Land(n) > 2 ? 0x3f8fd0 : Lands[(int)f.Land(n)];
        }
        int height = f.Height(n);
        if (height <= 0) return Ramp(height, (-5000, 0x0e1f36), (-1500, 0x1c4064), (0, 0x3a7390));
        if (f.Step == MakingStep.Lakes && f.Lake(n)) return 0x4a9ac0;
        int land = Ramp(height, (0, 0x6f8a55), (500, 0x9a9460), (1500, 0x8a6e48), (3000, 0x70584a), (5500, 0xf2eee6));
        if (f.Step == MakingStep.Weather) return Mix(Ramp(f.Rain(n), (0, 0xd8b45a), (400, 0xb4b85c), (900, 0x4f9a50), (1800, 0x1c6a70)), land, 0.25);
        return f.Step >= MakingStep.Rivers && f.River(n) ? 0x58b0f0 : land;
    }

    private static int Ramp(int value, params (int At, int Colour)[] stops)
    {
        if (value <= stops[0].At) return stops[0].Colour;
        for (int i = 1; i < stops.Length; i++)
            if (value <= stops[i].At)
                return Mix(stops[i].Colour, stops[i - 1].Colour, (value - stops[i - 1].At) / (double)(stops[i].At - stops[i - 1].At));
        return stops[^1].Colour;
    }

    private static int Mix(int a, int b, double share)
    {
        int Part(int shift) => (int)(((a >> shift) & 255) * share + ((b >> shift) & 255) * (1 - share)) << shift;
        return Part(16) | Part(8) | Part(0);
    }

    private static int Wheel(int i, double strength)
    {
        double hue = i * 0.618034 % 1.0 * 6;
        double x = 1 - Math.Abs(hue % 2 - 1);
        var (r, g, b) = (int)hue switch { 0 => (1.0, x, 0.0), 1 => (x, 1.0, 0.0), 2 => (0.0, 1.0, x), 3 => (0.0, x, 1.0), 4 => (x, 0.0, 1.0), _ => (1.0, 0.0, x) };
        int Part(double v) => (int)(255 * (v * strength + 0.25 * (1 - strength) + 0.1));
        return Part(r) << 16 | Part(g) << 8 | Part(b);
    }
}
