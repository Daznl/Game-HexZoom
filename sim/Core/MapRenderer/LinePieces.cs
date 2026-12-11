using System;
using System.Collections.Generic;

// Shapes of river and road pieces, one per map tile (docs/MAP_ART_PLAN.md). A piece has an arm
// towards each neighbour it joins; every arm meets the tile edge at its midpoint, square to the
// edge, with the half-width given for that edge, so pieces join their neighbours without seams.
// Two arms at a right angle make a quarter-circle bend instead of a corner. The result is a signed
// distance per pixel (row-major, y down): <= 0 inside the line, small positive values are its
// edge. The renderer colours it.
public static class LinePieces
{
    public const int Size = 32;
    private const float Half = Size / 2f;

    // Arm half-widths at the right, left, up and down edges (0 = no arm); centre is the half-width
    // at the middle of the tile. Returns null when there are no arms.
    public static float[] SignedDistance(float right, float left, float up, float down, float centre)
    {
        var arms = new List<(float dx, float dy, float width)>(4);
        if (right > 0) arms.Add((1, 0, right));
        if (left > 0) arms.Add((-1, 0, left));
        if (up > 0) arms.Add((0, -1, up));
        if (down > 0) arms.Add((0, 1, down));
        if (arms.Count == 0) return null;

        var field = new float[Size * Size];
        bool bend = arms.Count == 2 && arms[0].dx * arms[1].dx + arms[0].dy * arms[1].dy == 0;
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                field[y * Size + x] = bend ? BendDistance(px, py, arms[0], arms[1]) : ArmsDistance(px, py, arms, centre);
            }
        }
        return field;
    }

    // Straight arms from the centre to each edge midpoint, widening from centre to edge width.
    private static float ArmsDistance(float px, float py, List<(float dx, float dy, float width)> arms, float centre)
    {
        float best = float.MaxValue;
        foreach (var (dx, dy, width) in arms)
        {
            float along = Math.Clamp(((px - Half) * dx + (py - Half) * dy) / Half, 0f, 1f);
            float cx = Half + dx * Half * along, cy = Half + dy * Half * along;
            float d = Distance(px - cx, py - cy) - (centre + (width - centre) * along);
            if (d < best) best = d;
        }
        return best;
    }

    // Quarter circle of radius Half around the tile corner between the two arms' edges.
    private static float BendDistance(float px, float py, (float dx, float dy, float width) a, (float dx, float dy, float width) b)
    {
        float cornerX = Half + (a.dx + b.dx) * Half, cornerY = Half + (a.dy + b.dy) * Half;
        float vx = px - cornerX, vy = py - cornerY;
        float r = Distance(vx, vy);
        // 0 at arm a's edge midpoint, 1 at arm b's: the angle from the corner, as a fraction of 90 degrees.
        float ax = Half + a.dx * Half - cornerX, ay = Half + a.dy * Half - cornerY;
        float cos = r > 0 ? Math.Clamp((vx * ax + vy * ay) / (r * Half), -1f, 1f) : 1f;
        float t = Math.Clamp((float)(Math.Acos(cos) / (Math.PI / 2)), 0f, 1f);
        return Math.Abs(r - Half) - (a.width + (b.width - a.width) * t);
    }

    private static float Distance(float x, float y) => (float)Math.Sqrt(x * x + y * y);
}
