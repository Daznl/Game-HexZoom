using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SimPlanet;

/// <summary>
/// The whole world's history: people and settlements by race over the years, and under them a timeline of the big events, a row for
/// each kind. A mark tells what it was when the mouse is over it, and a click goes there.
/// </summary>
public partial class HistoryPanel : VBoxContainer
{
    public event Action<SimEvent>? Chosen;

    private RichTextLabel _legend = null!;
    private Lines _people = null!, _towns = null!;
    private Timeline _timeline = null!;
    private int _built = -1;
    private double _wait;

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 6);
        _legend = Ui.Rich(false);
        _legend.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _legend.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        AddChild(_legend);
        _people = new Lines("People") { SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 90) };
        _towns = new Lines("Settlements") { SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 90) };
        AddChild(_people);
        AddChild(_towns);
        _timeline = new Timeline { Name = "Timeline", CustomMinimumSize = new Vector2(0, 8 * Timeline.Row + 20) };
        _timeline.Chosen += e => Chosen?.Invoke(e);
        AddChild(_timeline);
    }

    public void Reset()
    {
        if (_legend == null) return;
        _built = -1;
        _legend.Text = "";
        _people.Set(Array.Empty<int[]>(), Array.Empty<float[]>(), 0);
        _towns.Set(Array.Empty<int[]>(), Array.Empty<float[]>(), 0);
        _timeline.Set(Array.Empty<SimEvent>(), 0);
    }

    public void Show(RacesView view)
    {
        int last = view.Day / 360;
        _legend.Text = string.Join("   ", view.Rows.Select(r => $"[color={Ui.Hex(Ui.RaceColour(r.Index))}]■[/color]\u00a0{r.Name}{(r.Extinct ? "\u00a0†" : "")}"));
        _people.Set(view.Years, view.Series["pop"], last);
        _towns.Set(view.Years, view.Series["towns"], last);
    }

    private static bool Major(SimEvent e) => e.Important || e.Kind is EventKind.Arrival or EventKind.Founded or EventKind.Landed;

    public void Tick(double delta, IReadOnlyList<SimEvent> log, int year)
    {
        _wait -= delta;
        if (_wait > 0 || log.Count == _built && _timeline.Year == year) return;
        _wait = 0.5;
        _built = log.Count;
        _timeline.Set(log.Where(Major).ToList(), year);
    }

    /// <summary>One line a race, all to the same scale, from the first year to the last.</summary>
    private partial class Lines : Control
    {
        private readonly string _title;
        private IReadOnlyList<int[]> _years = Array.Empty<int[]>();
        private IReadOnlyList<float[]> _values = Array.Empty<float[]>();
        private int _last;

        public Lines(string title) => _title = title;

        public void Set(IReadOnlyList<int[]> years, IReadOnlyList<float[]> values, int last)
        {
            _years = years;
            _values = values;
            _last = last;
            QueueRedraw();
        }

        public override void _Draw()
        {
            var font = GetThemeDefaultFont();
            DrawRect(new Rect2(Vector2.Zero, Size), new Color(0, 0, 0, 0.25f));
            float top = 0;
            foreach (float[] v in _values)
                foreach (float x in v) top = Math.Max(top, x);
            DrawString(font, new Vector2(6, 15), top <= 0 ? $"{_title} by race" : $"{_title} by race, top {top:N0}", HorizontalAlignment.Left, -1, Ui.Small, Ui.Text);
            if (top <= 0 || _last < 2) return;
            var room = new Rect2(6, 20, Size.X - 12, Size.Y - 24);
            for (int r = 0; r < _values.Count; r++)
            {
                if (_values[r].Length < 2) continue;
                var points = new Vector2[_values[r].Length];
                for (int i = 0; i < points.Length; i++)
                    points[i] = new Vector2(room.Position.X + room.Size.X * _years[r][i] / _last, room.End.Y - room.Size.Y * _values[r][i] / top);
                DrawPolyline(points, Ui.RaceColour(r).Lightened(0.15f), 1.5f, true);
            }
        }
    }

    public partial class Timeline : Control
    {
        public const int Row = 19;
        private const int Margin = 82;
        public event Action<SimEvent>? Chosen;
        public int Year { get; private set; }
        private IReadOnlyList<SimEvent> _events = Array.Empty<SimEvent>();

        public void Set(IReadOnlyList<SimEvent> events, int year)
        {
            _events = events;
            Year = year;
            QueueRedraw();
        }

        /// <summary>Where an event's mark is (for tests too).</summary>
        public Vector2 Mark(SimEvent e) => new Vector2(
            Margin + (Size.X - Margin - 10) * Math.Clamp(e.Day / (360f * Math.Max(1, Year)), 0f, 1f), (int)e.Category * Row + Row / 2f);

        public IReadOnlyList<SimEvent> Events => _events;

        private SimEvent? At(Vector2 point)
        {
            SimEvent? best = null;
            float near = 7f;
            foreach (SimEvent e in _events)
            {
                float d = Mark(e).DistanceTo(point);
                if (d <= near) { near = d; best = e; }
            }
            return best;
        }

        public override void _Draw()
        {
            var font = GetThemeDefaultFont();
            DrawRect(new Rect2(Vector2.Zero, Size), new Color(0, 0, 0, 0.25f));
            for (int c = 0; c < EventsPanel.Categories.Length; c++)
            {
                DrawString(font, new Vector2(6, c * Row + 14), EventsPanel.Categories[c], HorizontalAlignment.Left, Margin - 8, Ui.Small, Ui.Dim);
                DrawLine(new Vector2(Margin, c * Row + Row / 2f), new Vector2(Size.X - 6, c * Row + Row / 2f), new Color(1, 1, 1, 0.08f));
            }
            int step = Year > 300 ? 100 : Year > 120 ? 25 : Year > 40 ? 10 : 5;
            for (int y = 0; y <= Year; y += step)
            {
                float x = Margin + (Size.X - Margin - 10) * y / Math.Max(1, Year);
                DrawString(font, new Vector2(x - 8, EventsPanel.Categories.Length * Row + 14), y == 0 ? "Y0" : y.ToString(), HorizontalAlignment.Left, -1, Ui.Small, Ui.Dim);
            }
            foreach (SimEvent e in _events)
            {
                Vector2 at = Mark(e);
                if (e.Important) DrawCircle(at, 6f, Ui.Gold);
                DrawCircle(at, e.Important ? 4f : 3f, Ui.RaceColour(e.Race).Lightened(0.15f));
            }
        }

        public override string _GetTooltip(Vector2 atPosition) => At(atPosition) is SimEvent e ? $"Year {e.Year}: {e.Text}" : "";

        public override void _GuiInput(InputEvent @event)
        {
            if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click && At(click.Position) is SimEvent e)
            {
                Chosen?.Invoke(e);
                AcceptEvent();
            }
        }
    }
}
