using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using SimPlanet;

/// <summary>
/// What has happened, newest first: filtered by kind and by race, small things of a kind gathered into one line a year, and a click
/// goes to the place. The kinds under "Pause on" halt the history on the very day of one.
/// </summary>
public partial class EventsPanel : VBoxContainer
{
    public static readonly string[] Categories = { "Settlements", "Plague", "Hunger", "Contact", "Discovery", "Voyages", "Lost scouts", "Races" };

    public event Action<SimEvent>? Chosen;
    public event Action<int>? PauseChanged;     // a bit for each category

    private const int Page = 80;            // lines at a time: laying out more stalls a frame (300 took 140 ms)
    private const double Every = 1.0;       // seconds between rebuilds while events keep coming
    private int _lines = Page;
    private Button _older = null!;

    private readonly List<Button> _shown = new(), _pausing = new();
    private OptionButton _race = null!;
    private Button _important = null!, _group = null!;
    private Label _count = null!;
    private RichTextLabel _list = null!;
    private readonly Dictionary<int, SimEvent> _bySeq = new();
    private IReadOnlyList<SimEvent> _log = Array.Empty<SimEvent>();
    private int _built = -1;        // the log's length when the list was made
    private double _wait;

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 6);
        var top = new HBoxContainer();
        AddChild(top);
        _race = Ui.Options(_ => Dirty(), "Every race");
        top.AddChild(_race);
        _important = Ui.Button("Important", Dirty, "Only what is worth a pop-up", toggle: true);
        _group = Ui.Button("Gather", Dirty, "Small things of one kind, one race and one year on one line", toggle: true);
        _group.ButtonPressed = true;
        top.AddChild(_important);
        top.AddChild(_group);

        AddChild(Chips("Show", _shown, true, Dirty));
        AddChild(Chips("Pause on", _pausing, false, () => PauseChanged?.Invoke(PauseMask)));
        _count = Ui.Label("", Ui.Dim, Ui.Small);
        _count.ClipText = true;
        AddChild(_count);
        _list = Ui.Rich();
        _list.MetaClicked += meta =>
        {
            if (int.TryParse(meta.AsString(), out int seq) && _bySeq.TryGetValue(seq, out SimEvent? e)) Chosen?.Invoke(e);
        };
        AddChild(Ui.Wrap(_list));
        _older = Ui.Button("Show older", () => { _lines += Page; _built = -1; _wait = 0; }, "Another 80 lines");
        _older.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        AddChild(_older);
    }

    private Control Chips(string title, List<Button> into, bool on, Action changed)
    {
        var flow = new HFlowContainer();
        flow.AddChild(Ui.Label(title, Ui.Dim, Ui.Small));
        foreach (string name in Categories)
        {
            var chip = Ui.Button(name, changed, "", toggle: true);
            chip.AddThemeFontSizeOverride("font_size", Ui.Small);
            chip.SetPressedNoSignal(on);
            into.Add(chip);
            flow.AddChild(chip);
        }
        return flow;
    }

    private static int Mask(List<Button> chips) => chips.Select((b, i) => b.ButtonPressed ? 1 << i : 0).Sum();
    public int PauseMask => Mask(_pausing);

    private void Dirty() { _built = -1; _wait = 0; _lines = Page; }

    /// <summary>{kinds shown, kinds paused on, important only, gathered}.</summary>
    public int[] State() => new[] { Mask(_shown), PauseMask, _important.ButtonPressed ? 1 : 0, _group.ButtonPressed ? 1 : 0 };

    public void Restore(int[] state)
    {
        if (state.Length != 4) return;
        for (int i = 0; i < _shown.Count; i++) _shown[i].SetPressedNoSignal((state[0] & (1 << i)) != 0);
        for (int i = 0; i < _pausing.Count; i++) _pausing[i].SetPressedNoSignal((state[1] & (1 << i)) != 0);
        _important.SetPressedNoSignal(state[2] != 0);
        _group.SetPressedNoSignal(state[3] != 0);
        PauseChanged?.Invoke(PauseMask);
        Dirty();
    }

    public void Reset()
    {
        _log = Array.Empty<SimEvent>();
        _bySeq.Clear();
        if (_race == null) return;
        Ui.Offer(_race, new[] { "Every race" }, 0);
        Dirty();
    }

    public void Tick(double delta, IReadOnlyList<SimEvent> log, SimSnapshot? snapshot)
    {
        _wait -= delta;
        if (snapshot != null && _race.ItemCount != snapshot.Races.Count + 1)
            Ui.Offer(_race, new[] { "Every race" }.Concat(snapshot.Races.Select(r => r.Name)).ToList(), _race.Selected);
        _log = log;
        if (_wait > 0 || log.Count == _built) return;
        // New events don't move the lines under the mouse, so that the one about to be clicked stays put.
        if (_built >= 0 && _list.GetGlobalRect().HasPoint(GetGlobalMousePosition())) return;
        _wait = Every;
        _built = log.Count;
        Build();
    }

    private static string Many(EventKind kind, int n) => kind switch
    {
        EventKind.Founded => $"{n} settlements founded",
        EventKind.Grew => $"{n} settlements grow",
        EventKind.Shrank => $"{n} settlements shrink",
        EventKind.Emptied => $"{n} settlements left empty",
        EventKind.Capital => $"the capital moved {n} times",
        EventKind.GivenUp => $"{n} foundings given up",
        EventKind.Plague => $"plague in {n} settlements",
        EventKind.Famine => $"famine in {n} settlements",
        EventKind.Technology => $"{n} technologies learned",
        EventKind.Voyage => $"{n} voyages set out",
        EventKind.Sighted => $"land sighted across the sea {n} times",
        EventKind.Lost => $"{n} expeditions lost",
        _ => $"{n} times: {kind.ToString().ToLowerInvariant()}",
    };

    private void Build()
    {
        int kinds = Mask(_shown), race = _race.Selected - 1;
        bool important = _important.ButtonPressed, gather = _group.ButtonPressed;
        var lines = new List<(SimEvent latest, int count)>();
        var at = new Dictionary<(int year, int race, EventKind kind), int>();
        int matching = 0;
        bool more = false;
        for (int i = _log.Count - 1; i >= 0; i--)
        {
            SimEvent e = _log[i];
            if ((kinds & (1 << (int)e.Category)) == 0 || race >= 0 && e.Race != race || important && !e.Important) continue;
            matching++;
            var key = (e.Year, e.Race, e.Kind);
            if (gather && !e.Important && at.TryGetValue(key, out int line)) { lines[line] = (lines[line].latest, lines[line].count + 1); continue; }
            if (lines.Count >= _lines) { more = true; continue; }
            if (gather && !e.Important) at[key] = lines.Count;
            lines.Add((e, 1));
        }

        _bySeq.Clear();
        var sb = new StringBuilder();
        foreach (var (e, count) in lines)
        {
            _bySeq[e.Seq] = e;
            string race_ = e.Race + 1 < _race.ItemCount ? _race.GetItemText(e.Race + 1) : "";
            string text = count == 1 ? e.Text : $"The {race_}: {Many(e.Kind, count)}";
            sb.Append($"[color=#999]Y{e.Year}[/color]  [color={Ui.Hex(Ui.RaceColour(e.Race))}]●[/color] [url={e.Seq}]{(e.Important ? $"[color={Ui.Hex(Ui.Gold)}]{text}[/color]" : text)}[/url]\n");
        }
        _count.Text = matching == 0 ? "Nothing yet" : $"{matching:N0} events" + (more ? $", the newest {lines.Count} lines" : "") + ". Click one to go there.";
        Ui.Keep(_list, sb.ToString());
        _older.Visible = more;
    }
}
