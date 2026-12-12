using System;
using System.Collections.Generic;
using Godot;

namespace HexZoomGame;

/// <summary>
/// Old river courses (a kind's reaches run from young and gently winding to old and loopy), grown the way real ones are: the outer bank of every bend wears away, so bends swell and creep downstream,
/// until a loop's neck gets so thin that the river breaks through it and leaves the loop behind as an oxbow. (A cut down form of
/// Howard and Knutson's model.) It's worked out once for a set of reaches from (0, 0) to (1, 0), and hex_map.gdshader lays one along
/// each river hex, as loopy as that ground is flat. It only draws: the world, its land and its heights know nothing of it.
///
/// The picture has Points texels a row and Rows rows a reach: the channel, then its two last abandoned loops, newest first.
/// Each texel is how far along and across. A loop that was never cut has -9 along. Change the numbers with the shader's.
/// </summary>
public partial class Meanders : RefCounted
{
    private const int Points = 64, Rows = 3, PerKind = 16;
    private const double Belt = 0.2; // how far from the straight line the valley lets it stray
    private static readonly double[] Widths = { 0.048, 0.068, 0.095 }; // many small bends, some, or a few big ones

    public Image Paths()
    {
        var data = new float[Points * Rows * PerKind * Widths.Length * 2];
        for (int kind = 0; kind < Widths.Length; kind++)
            for (int which = 0; which < PerKind; which++)
            {
                var (channel, loops) = Grow(Widths[kind], new Random(7919 * kind + which + 1), (12 + which * 8) * (kind == 2 ? 3 : 2 + kind) / (kind == 2 ? 1 : 2));
                int reach = kind * PerKind + which;
                Store(data, reach * Rows, channel);
                for (int i = 0; i < Rows - 1; i++)
                    Store(data, reach * Rows + 1 + i, i < loops.Count ? loops[loops.Count - 1 - i] : null);
            }
        var bytes = new byte[data.Length * sizeof(float)];
        Buffer.BlockCopy(data, 0, bytes, 0, bytes.Length);
        return Image.CreateFromData(Points, Rows * PerKind * Widths.Length, false, Image.Format.Rgf, bytes);
    }

    private static void Store(float[] data, int row, List<(double X, double Y)>? path)
    {
        var even = path == null ? null : Smoothed(Resample(path, Points));
        for (int i = 0; i < Points; i++)
        {
            data[(row * Points + i) * 2] = even == null ? -9f : (float)even[i].X;
            data[(row * Points + i) * 2 + 1] = even == null ? 0f : (float)even[i].Y;
        }
    }

    /// <summary>Rounds off corners too sharp for a river of any width to turn.</summary>
    private static List<(double X, double Y)> Smoothed(List<(double X, double Y)> path)
    {
        for (int pass = 0; pass < 3; pass++)
        {
            var old = path.ToArray();
            for (int i = 1; i < path.Count - 1; i++)
                path[i] = ((old[i - 1].X + 2 * old[i].X + old[i + 1].X) / 4, (old[i - 1].Y + 2 * old[i].Y + old[i + 1].Y) / 4);
        }
        return path;
    }

    /// <summary>Lets a nearly straight reach wander for so many floods. Gives the channel and the loops it cut off, oldest first.</summary>
    private static (List<(double X, double Y)>, List<List<(double X, double Y)>>) Grow(double width, Random random, int floods)
    {
        double step = width * 0.55;
        var path = new List<(double X, double Y)>();
        var loops = new List<List<(double X, double Y)>>();
        // A hex sees only part of a river, and bends creep downstream, so a long reach is grown and its middle taken.
        const double From = -1.5, Long = 4;
        int count = (int)(Long / step) + 1;
        double drift = 0;
        for (int i = 0; i <= count; i++)
        {
            double x = From + Long * i / count;
            drift = drift * 0.7 + (random.NextDouble() - 0.5) * width * 1.2;
            path.Add((x, drift * Ends((x - From) / Long)));
        }
        for (int flood = 0; flood < floods; flood++)
        {
            int n = path.Count;
            var bend = new double[n];
            for (int i = 1; i < n - 1; i++)
            {
                double ax = path[i].X - path[i - 1].X, ay = path[i].Y - path[i - 1].Y;
                double bx = path[i + 1].X - path[i].X, by = path[i + 1].Y - path[i].Y;
                double length = (Math.Sqrt(ax * ax + ay * ay) + Math.Sqrt(bx * bx + by * by)) / 2;
                bend[i] = Math.Clamp(Math.Atan2(ax * by - ay * bx, ax * bx + ay * by) / Math.Max(length, 1e-9) * width, -0.7, 0.7);
            }
            // The fast water lags behind the bend: what wears a bank is this bend a little, and the ones upstream more.
            var moved = new (double X, double Y)[n];
            double behind = 0, weight = 0, fade = Math.Exp(-step / (width * 1.4));
            for (int i = 0; i < n; i++)
            {
                behind = behind * fade + bend[i];
                weight = weight * fade + 1;
                double wear = 2.5 * behind / weight - bend[i];
                var (px, py) = path[Math.Max(i - 1, 0)];
                var (qx, qy) = path[Math.Min(i + 1, n - 1)];
                double tx = qx - px, ty = qy - py, long_ = Math.Max(Math.Sqrt(tx * tx + ty * ty), 1e-9);
                wear += (random.NextDouble() - 0.5) * 0.12; // no bank is the same all along
                double far = wear * width * 0.4 * Ends((path[i].X - From) / Long);
                double x = path[i].X + ty / long_ * far, y = path[i].Y - tx / long_ * far;
                // The valley's sides are harder than the flood plain.
                if (Math.Abs(y) > Belt) y = Math.Sign(y) * (Belt + (Math.Abs(y) - Belt) * 0.3);
                moved[i] = (x, y);
            }
            for (int i = 1; i < n - 1; i++)
                path[i] = (moved[i].X * 0.8 + (moved[i - 1].X + moved[i + 1].X) * 0.1, moved[i].Y * 0.8 + (moved[i - 1].Y + moved[i + 1].Y) * 0.1);
            path = Resample(path, Math.Max((int)(Length(path) / step) + 1, 8));
            // Floods break through any neck that has worn thin.
            int apart = (int)(width * 4 / step);
            for (int i = 0; i < path.Count - apart; i++)
                for (int j = path.Count - 1; j >= i + apart; j--)
                {
                    double dx = path[i].X - path[j].X, dy = path[i].Y - path[j].Y;
                    if (dx * dx + dy * dy > width * width * 1.7) continue;
                    loops.Add(path.GetRange(i + 1, j - i - 1));
                    path.RemoveRange(i + 1, j - i - 1);
                    break;
                }
        }
        int first = path.FindLastIndex(at => at.X < 0), last = path.FindIndex(first + 1, at => at.X > 1);
        var channel = path.GetRange(first, last - first + 1);
        channel[0] = (0, 0);
        channel[^1] = (1, 0);
        loops.RemoveAll(loop => !loop.TrueForAll(at => at.X > 0.04 && at.X < 0.96));
        return (Held(channel), loops.ConvertAll(Held));
    }

    /// <summary>Brought back to the straight line at both ends, and never doubling back past them.</summary>
    private static List<(double X, double Y)> Held(List<(double X, double Y)> path) =>
        path.ConvertAll(at => (Math.Clamp(at.X, -0.02, 1.02), at.Y * Ends(at.X)));

    /// <summary>The ends stay put, so a river meets the next hex's where it always did.</summary>
    private static double Ends(double x)
    {
        double t = Math.Clamp(Math.Min(x, 1 - x) / 0.16, 0, 1);
        return t * t * (3 - 2 * t);
    }

    private static double Length(List<(double X, double Y)> path)
    {
        double total = 0;
        for (int i = 1; i < path.Count; i++) total += Between(path[i - 1], path[i]);
        return total;
    }

    private static double Between((double X, double Y) a, (double X, double Y) b) =>
        Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    private static List<(double X, double Y)> Resample(List<(double X, double Y)> path, int count)
    {
        double each = Length(path) / (count - 1), done = 0;
        var even = new List<(double X, double Y)> { path[0] };
        int i = 1;
        for (int k = 1; k < count - 1; k++)
        {
            double wanted = each * k;
            while (i < path.Count - 1 && done + Between(path[i - 1], path[i]) < wanted) done += Between(path[i - 1], path[i++]);
            double share = Math.Clamp((wanted - done) / Math.Max(Between(path[i - 1], path[i]), 1e-9), 0, 1);
            even.Add((path[i - 1].X + (path[i].X - path[i - 1].X) * share, path[i - 1].Y + (path[i].Y - path[i - 1].Y) * share));
        }
        even.Add(path[^1]);
        return even;
    }
}
