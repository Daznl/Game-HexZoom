using Godot;
using SimPlanet;

/// <summary>
/// The Races, Technology and People panels, one at a time, at the side of the planet. They read only the snapshots the simulation
/// hands over (SimHost.Seen), and say what they have open with a PanelQuery, so only that is put in the next one. main.gd places the
/// dock, and moves the map when it is asked to fly to a place or follow somebody.
/// </summary>
public partial class PanelDock : PanelContainer
{
    public const int NoPanel = 0, RacesKind = 1, TechnologyKind = 2, PeopleKind = 3, EventsKind = 4, HistoryKind = 5;
    private static readonly string[] Names = { "", "Races", "Technology", "People", "Events", "History" };

    [Signal] public delegate void ChangedEventHandler();           // opened, closed or switched
    [Signal] public delegate void FlyToEventHandler(int tile);
    [Signal] public delegate void ShowPlaceEventHandler(int tile); // an event was chosen: go there and open it

    private SimHost _host = null!;
    private readonly Label _title = Ui.Label("", Ui.Gold, Ui.Big);
    private readonly Label _note = Ui.Label("", Ui.Dim, Ui.Font);
    private RacesPanel _races = null!;
    private TechnologyPanel _technology = null!;
    private PeoplePanel _people = null!;
    private EventsPanel _events = null!;
    private HistoryPanel _history = null!;
    private PersonKey? _follow;
    private PanelData? _shown;
    private int _generation = -1;
    private bool _dirty = true;

    public int Kind { get; private set; }
    public bool IsOpen => Kind != NoPanel;

    private bool _everything;
    /// <summary>For tests: ask for all three panels at once, whichever is showing.</summary>
    public bool AskEverything { get => _everything; set { _everything = value; _dirty = true; } }

    public void Setup(RefCounted host) => _host = (SimHost)host;

    public override void _Ready()
    {
        // The wheel over a panel scrolls the panel, and never goes on to zoom the planet.
        MouseForcePassScrollEvents = false;
        MouseFilter = MouseFilterEnum.Stop;
        AddThemeStyleboxOverride("panel", Ui.Box(new Color(0.09f, 0.1f, 0.13f, 0.95f), 10, 10));
        ClipContents = true;

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 6);
        AddChild(column);
        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 10);
        column.AddChild(top);
        top.AddChild(_title);
        _note.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _note.ClipText = true;
        top.AddChild(_note);
        top.AddChild(Ui.Button("Close", Close, "Close the panel (Esc)"));

        _races = new RacesPanel();
        _technology = new TechnologyPanel();
        _people = new PeoplePanel();
        _events = new EventsPanel();
        _history = new HistoryPanel();
        foreach (Control panel in Panels)
        {
            panel.SizeFlagsVertical = SizeFlags.ExpandFill;
            panel.Visible = false;
            column.AddChild(panel);
        }
        _technology.Asked += () => _dirty = true;
        _people.Asked += () => _dirty = true;
        _races.Fly += tile => EmitSignal(SignalName.FlyTo, tile);
        _races.OpenPeople += race => { Open(PeopleKind); _people.ShowRace(race); };
        _people.Fly += tile => EmitSignal(SignalName.FlyTo, tile);
        _people.FollowChanged += Follow;
        _events.Chosen += e => EmitSignal(SignalName.ShowPlace, e.Tile);
        _history.Chosen += e => EmitSignal(SignalName.ShowPlace, e.Tile);
        _events.PauseChanged += mask => _host.PauseOn = mask;
        Visible = false;
    }

    private Control[] Panels => new Control[] { _races, _technology, _people, _events, _history };

    public void Toggle(int kind)
    {
        if (Kind == kind) Close();
        else Open(kind);
    }

    public void Open(int kind)
    {
        if (kind < RacesKind || kind > HistoryKind) { Close(); return; }
        Kind = kind;
        Visible = true;
        _title.Text = Names[kind];
        _races.Visible = kind == RacesKind;
        _technology.Visible = kind == TechnologyKind;
        _people.Visible = kind == PeopleKind;
        _events.Visible = kind == EventsKind;
        _history.Visible = kind == HistoryKind;
        _dirty = true;
        _shown = null;
        EmitSignal(SignalName.Changed);
    }

    public void Close()
    {
        if (!IsOpen) return;
        Kind = NoPanel;
        Visible = false;
        _dirty = true;
        GetViewport()?.GuiReleaseFocus(); // a search box mustn't keep the keys once it can't be seen
        EmitSignal(SignalName.Changed);
    }

    // ---- Following ----

    // What is switched on in the list of events, for a save; given back to it after a load.
    private int[]? _restore;

    public int[] EventsState() => _events.State();
    public void RestoreEvents(int[] state) => _restore = state;

    public bool Following => _follow != null;

    private void Follow(int race, int id)
    {
        _follow = race < 0 ? null : new PersonKey(race, id);
        _people.Followed = _follow;
        _dirty = true;
    }

    public void StopFollowing() => Follow(-1, -1);

    /// <summary>The level 3 hex the followed person is on, or -1.</summary>
    public int FollowTile => _follow is PersonKey key && _host.Seen?.Panels?.Follow is FollowView f && f.Race == key.Race && f.Id == key.Id ? f.Tile : -1;

    public string FollowText => _follow is PersonKey key && _host.Seen?.Panels?.Follow is FollowView f && f.Race == key.Race && f.Id == key.Id
        ? $"Following {f.Name}: {f.Now}" : _follow == null ? "" : "Looking for them...";

    public override void _Process(double delta)
    {
        if (_host == null) return;
        if (_host.Generation != _generation) // another history: nobody in the old one is in this one
        {
            _generation = _host.Generation;
            _follow = null;
            _shown = null;
            _races.Reset();
            _technology.Reset();
            _people.Reset();
            _events.Reset();
            _history.Reset();
            _dirty = true;
        }
        if (_restore != null)
        {
            _events.Restore(_restore);
            _restore = null;
        }
        if (IsOpen && Kind == PeopleKind) _people.Tick(delta);
        if (_dirty)
        {
            _dirty = false;
            var query = new PanelQuery { Follow = _follow };
            if (Kind == RacesKind || Kind == HistoryKind || AskEverything) query.Races = true;
            if (Kind == TechnologyKind || AskEverything) _technology.Fill(query);
            if (Kind == PeopleKind || AskEverything) _people.Fill(query);
            _host.Ask(Kind == NoPanel && _follow == null && !AskEverything ? null : query);
        }
        if (!IsOpen) return;

        SimSnapshot? now = _host.Seen;
        _note.Text = now == null
            ? (_host.StateCode == 1 ? _host.Status : "No history yet: press New history below.")
            : $"Year {now.Year}, {now.SeasonName}";
        foreach (Control panel in Panels) panel.Modulate = now == null ? new Color(1, 1, 1, 0.35f) : Colors.White;
        if (Kind == EventsKind) _events.Tick(delta, _host.Log, now);
        if (Kind == HistoryKind) _history.Tick(delta, _host.Log, now?.Year ?? 0);
        if (now == null || ReferenceEquals(now.Panels, _shown)) return;
        _shown = now.Panels;
        if (_shown == null) return;
        if (Kind == RacesKind && _shown.Races != null) _races.Show(_shown.Races);
        if (Kind == TechnologyKind) _technology.Show(_shown.Technology, now);
        if (Kind == PeopleKind) _people.Show(_shown, now);
        if (Kind == HistoryKind && _shown.Races != null) _history.Show(_shown.Races);
    }
}
