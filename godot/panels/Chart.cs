using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>A small graph of one or two things over the years.</summary>
public partial class Chart : Control
{
    private readonly List<(string name, float[] values, Color colour)> _lines = new();
    private int[] _years = Array.Empty<int>();

    public void Show(int[] years, IEnumerable<(string name, float[] values, Color colour)> lines)
    {
        _years = years;
        _lines.Clear();
        _lines.AddRange(lines);
        QueueRedraw();
    }

    /// <summary>A line through the values across a rectangle, from 0 at the bottom.</summary>
    public static void Line(CanvasItem on, Rect2 room, float[] values, float top, Color colour, float width = 1.5f)
    {
        if (values.Length < 2 || top <= 0) return;
        var points = new Vector2[values.Length];
        for (int i = 0; i < values.Length; i++)
            points[i] = new Vector2(room.Position.X + room.Size.X * i / (values.Length - 1), room.End.Y - room.Size.Y * Math.Clamp(values[i] / top, 0f, 1f));
        on.DrawPolyline(points, colour, width, true);
    }

    public override void _Draw()
    {
        var font = GetThemeDefaultFont();
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0, 0, 0, 0.25f));
        float top = _lines.Count == 0 ? 0 : _lines.Max(l => l.values.Length == 0 ? 0 : l.values.Max());
        if (_years.Length < 2)
        {
            DrawString(font, new Vector2(6, 16), "A graph starts after two years", HorizontalAlignment.Left, -1, Ui.Small, Ui.Dim);
            return;
        }
        var room = new Rect2(6, 4 + 15 * _lines.Count, Size.X - 12, Size.Y - 22 - 15 * _lines.Count);
        for (int i = 0; i < _lines.Count; i++)
        {
            var (name, values, colour) = _lines[i];
            string now = values.Length == 0 ? "" : values[^1].ToString("N0");
            DrawString(font, new Vector2(6, 15 + 15 * i), $"{name}: {now}", HorizontalAlignment.Left, Size.X - 12, Ui.Small, colour);
            Line(this, room, values, Math.Max(top, 1), colour);
        }
        DrawString(font, new Vector2(6, Size.Y - 4), $"year {_years[0]}", HorizontalAlignment.Left, -1, Ui.Small, Ui.Dim);
        DrawString(font, new Vector2(6, Size.Y - 4), $"{_years[^1]}   top {top:N0}", HorizontalAlignment.Right, Size.X - 12, Ui.Small, Ui.Dim);
    }
}
