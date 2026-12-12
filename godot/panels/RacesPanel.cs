using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SimPlanet;

/// <summary>
/// Every race side by side: a line each, the columns in groups, sorted by clicking a column's heading, with a little graph over the
/// years and a button that flies to the capital. Clicking a race tells more about it below. "Everything" is every number the
/// simulation keeps, a column a race.
/// </summary>
public partial class RacesPanel : VBoxContainer
{
    public event Action<int>? Fly;
    public event Action<int>? OpenPeople;

    private readonly List<Button> _tabs = new();
    private Tree _table = null!;
    private RichTextLabel _about = null!;
    private Chart _chart = null!;
    private Control _below = null!;
    private RacesView? _view;
    private int _tab;
    private int _sortColumn = -1;       // -1 the races' own order
    private bool _descending = true;
    private int _selected;
    private string _built = "";         // what the table's columns were made for
    // "Everything" is some 2,000 cells: filling it takes a good part of a tenth of a second, so it isn't done twice a second.
    private const ulong EverythingEvery = 2000;    // milliseconds
    private ulong _filled;
    private bool _stale;

    private int Everything => PanelTabs.Count;
    private static IReadOnlyList<RaceTab> PanelTabs => RacesView.Columns;

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 6);
        var bar = new HFlowContainer();
        AddChild(bar);
        foreach (string name in PanelTabs.Select(t => t.Name).Append("Everything"))
        {
            int tab = _tabs.Count;
            var button = Ui.Button(name, () => ShowTab(tab), "", toggle: true);
            _tabs.Add(button);
            bar.AddChild(button);
        }

        _table = Ui.Table();
        _table.ColumnTitleClicked += (column, button) => Sort((int)column);
        _table.ItemSelected += () =>
        {
            var item = _table.GetSelected();
            if (item == null || _tab == Everything) return;
            _selected = item.GetMetadata(0).AsInt32();
            ShowRace();
        };
        _table.ButtonClicked += (item, column, id, mouse) => FlyToCapital(item.GetMetadata(0).AsInt32());
        AddChild(_table);

        var below = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        below.AddThemeConstantOverride("separation", 8);
        _below = below;
        AddChild(below);
        var left = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.7f };
        below.AddChild(left);
        var buttons = new HBoxContainer();
        buttons.AddChild(Ui.Button("Fly to capital", () => FlyToCapital(_selected)));
        buttons.AddChild(Ui.Button("Its people", () => OpenPeople?.Invoke(_selected)));
        left.AddChild(buttons);
        _about = Ui.Rich();
        left.AddChild(Ui.Wrap(_about));
        _chart = new Chart { CustomMinimumSize = new Vector2(230, 90), SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        below.AddChild(_chart);
        ShowTab(0);
    }

    public void Reset()
    {
        _view = null;
        _selected = 0;
        _sortColumn = -1;
        _built = "";
        _table?.Clear();
        if (_about != null) Ui.Keep(_about, "");
        _chart?.Show(Array.Empty<int>(), Enumerable.Empty<(string, float[], Color)>());
    }

    public void ShowTab(int tab)
    {
        _tab = tab;
        _sortColumn = -1;
        for (int i = 0; i < _tabs.Count; i++) _tabs[i].SetPressedNoSignal(i == tab);
        _below.Visible = tab != Everything;
        // A line a race takes only the room its lines need, and leaves the rest for what is said below it.
        _table.SizeFlagsVertical = tab == Everything ? SizeFlags.ExpandFill : SizeFlags.Fill;
        if (tab == Everything) _table.CustomMinimumSize = Vector2.Zero;
        _built = "";
        if (_view != null) Show(_view);
    }

    /// <summary>Sorts by a column of the table (0 is the race's name); again turns it round.</summary>
    public void Sort(int column)
    {
        if (_tab == Everything || _view == null) return;
        if (column > PanelTabs[_tab].Columns.Length) return; // the graphs
        if (_sortColumn == column) _descending = !_descending;
        else { _sortColumn = column; _descending = column != 0; }
        Show(_view);
    }

    private void FlyToCapital(int race)
    {
        RaceRow? row = _view?.Rows.FirstOrDefault(r => r.Index == race);
        if (row != null && row.CapitalTile >= 0) Fly?.Invoke(row.CapitalTile);
    }

    private IEnumerable<RaceRow> Ordered()
    {
        IEnumerable<RaceRow> rows = _view!.Rows;
        if (_sortColumn < 0 || _tab == Everything) return rows;
        if (_sortColumn == 0) return _descending ? rows.OrderByDescending(r => r.Name) : rows.OrderBy(r => r.Name);
        int c = _sortColumn - 1;
        bool words = rows.All(r => r.Tabs[_tab][c].Sort == 0) && rows.Any(r => r.Tabs[_tab][c].Text != "0");
        if (words) return _descending ? rows.OrderByDescending(r => r.Tabs[_tab][c].Text) : rows.OrderBy(r => r.Tabs[_tab][c].Text);
        return _descending ? rows.OrderByDescending(r => r.Tabs[_tab][c].Sort) : rows.OrderBy(r => r.Tabs[_tab][c].Sort);
    }

    public void Show(RacesView view)
    {
        _view = view;
        if (_tab != Everything) ShowTable();
        else if (_built == "" || Time.GetTicksMsec() - _filled >= EverythingEvery) ShowEverything();
        else _stale = true;
    }

    public override void _Process(double delta)
    {
        if (_stale && _view != null && _tab == Everything && IsVisibleInTree() && Time.GetTicksMsec() - _filled >= EverythingEvery) ShowEverything();
    }

    private void Columns(string key, IReadOnlyList<string> titles, int firstWidth, int width)
    {
        _built = key;
        _table.Clear();
        _table.Columns = titles.Count;
        _table.ColumnTitlesVisible = true;
        for (int i = 0; i < titles.Count; i++)
        {
            _table.SetColumnTitle(i, titles[i]);
            _table.SetColumnExpand(i, true);
            _table.SetColumnExpandRatio(i, i == 0 ? 2 : 1);
            _table.SetColumnClipContent(i, true);
            _table.SetColumnCustomMinimumWidth(i, i == 0 ? firstWidth : width);
        }
        _table.CreateItem();
    }

    private void ShowTable()
    {
        RaceTab tab = PanelTabs[_tab];
        bool graph = tab.Series.Length > 0;
        var titles = new List<string> { "Race" };
        titles.AddRange(tab.Columns);
        if (graph) titles.Add("Over the years");
        for (int i = 1; i <= tab.Columns.Length; i++)
            if (i == _sortColumn) titles[i] += _descending ? " ▼" : " ▲";

        var rows = Ordered().ToList();
        int width = tab.Columns.Length > 7 ? 74 : 66;
        string key = $"{_tab}:{rows.Count}:{_sortColumn}:{_descending}";
        if (_built != key)
        {
            Columns(key, titles, 118, width);
            if (graph) _table.SetColumnCustomMinimumWidth(titles.Count - 1, 96);
            foreach (var _ in rows) _table.CreateItem(_table.GetRoot());
        }

        _table.CustomMinimumSize = new Vector2(0, Math.Min(rows.Count * 22 + 46, Size.Y * 0.68f));

        var item = _table.GetRoot().GetFirstChild();
        foreach (RaceRow row in rows)
        {
            item.SetText(0, row.Name + (row.Extinct ? " †" : ""));
            item.SetTooltipText(0, row.Name + (row.Extinct ? " (died out)" : ""));
            item.SetCustomColor(0, row.Extinct ? Ui.Dead : Ui.RaceText(row.Index));
            item.SetMetadata(0, row.Index);
            bool has = item.GetButtonCount(0) > 0;
            if (!has && row.CapitalTile >= 0) item.AddButton(0, Pin(row.Index), 0, false, "Fly to the capital");
            for (int c = 0; c < tab.Columns.Length; c++)
            {
                Cell cell = row.Tabs[_tab][c];
                item.SetText(c + 1, cell.Text);
                item.SetTooltipText(c + 1, cell.Text);
                item.SetTextAlignment(c + 1, _tab == 6 && c == 0 || _tab == 2 && c == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right);
            }
            if (graph)
            {
                int column = tab.Columns.Length + 1;
                float[] values = _view!.Series[tab.Series[0]][row.Index];
                float top = Math.Max(1, _view.Series[tab.Series[0]].Max(v => v.Length == 0 ? 0 : v.Max()));
                int race = row.Index;
                item.SetCellMode(column, TreeItem.TreeCellMode.Custom);
                item.SetCustomDrawCallback(column, Callable.From<TreeItem, Rect2>((_, room) => Chart.Line(_table, room.Grow(-2), values, top, Ui.RaceText(race), 1.2f)));
                item.SetTooltipText(column, $"{tab.Series[0]} a year; every race to the same scale");
            }
            if (row.Index == _selected && _table.GetSelected() != item) item.Select(0);
            item = item.GetNext();
        }
        _table.QueueRedraw();
        ShowRace();
    }

    private static readonly Dictionary<int, Texture2D> Pins = new();

    // The button by a race's name: a dot in its colour.
    private static Texture2D Pin(int race)
    {
        if (Pins.TryGetValue(race, out Texture2D? known)) return known;
        var image = Image.CreateEmpty(14, 14, false, Image.Format.Rgba8);
        for (int x = 0; x < 14; x++)
            for (int y = 0; y < 14; y++)
            {
                float d = new Vector2(x - 6.5f, y - 6.5f).Length();
                if (d < 4.5f) image.SetPixel(x, y, Ui.RaceColour(race));
                else if (d < 6.2f) image.SetPixel(x, y, Colors.White);
            }
        return Pins[race] = ImageTexture.CreateFromImage(image);
    }

    private void ShowRace()
    {
        RaceRow? row = _view?.Rows.FirstOrDefault(r => r.Index == _selected);
        if (row == null || _tab == Everything) return;
        Ui.Keep(_about, $"[b][color={Ui.Hex(Ui.RaceText(row.Index))}]{row.Name}[/color][/b]\n" + string.Join("\n", row.About));
        var names = PanelTabs[_tab].Series.Length > 0 ? PanelTabs[_tab].Series : new[] { "pop" };
        _chart.Show(_view!.Years[row.Index], names.Select((n, i) => (Said(n), _view.Series[n][row.Index], i == 0 ? Ui.RaceText(row.Index) : Ui.Dim)));
    }

    private static string Said(string series) => series switch
    {
        "pop" => "People", "births" => "Born a year", "deaths" => "Died a year", "towns" => "Settlements", "food" => "Food in store",
        "wealth" => "Wealth", "employed" => "At work", "known" => "Land known", _ => series,
    };

    private void ShowEverything()
    {
        _stale = false;
        _filled = Time.GetTicksMsec();
        var rows = _view!.Rows;
        RaceRow? template = rows.OrderByDescending(r => r.Stats.Count).FirstOrDefault();
        if (template == null) return;
        var keys = template.Stats.Select(s => (s.Section, s.Label)).ToList();
        var values = rows.Select(r => r.Stats.GroupBy(s => (s.Section, s.Label)).ToDictionary(g => g.Key, g => g.First())).ToList();
        string key = $"all:{rows.Count}:{keys.Count}";
        if (_built != key)
        {
            var titles = new List<string> { "" };
            titles.AddRange(rows.Select(r => r.Name));
            Columns(key, titles, 150, 92);
            string section = "";
            foreach (var (s, label) in keys)
            {
                if (s != section)
                {
                    section = s;
                    var head = _table.CreateItem(_table.GetRoot());
                    head.SetText(0, s);
                    head.SetCustomColor(0, Ui.Gold);
                }
                var item = _table.CreateItem(_table.GetRoot());
                item.SetText(0, label);
                item.SetMetadata(0, $"{s}\n{label}");
            }
        }
        for (var item = _table.GetRoot().GetFirstChild(); item != null; item = item.GetNext())
        {
            string at = item.GetMetadata(0).VariantType == Variant.Type.String ? item.GetMetadata(0).AsString() : "";
            if (at.Length == 0) continue;
            int cut = at.IndexOf('\n');
            var wanted = (at[..cut], at[(cut + 1)..]);
            for (int r = 0; r < rows.Count; r++)
            {
                if (!values[r].TryGetValue(wanted, out StatLine stat)) continue;
                string text = Ui.Plain(stat.Value);
                item.SetText(r + 1, text);
                item.SetTooltipText(r + 1, rows[r].Name + ": " + text + (stat.Hover == null ? "" : "\n" + stat.Hover));
                item.SetTextAlignment(r + 1, HorizontalAlignment.Right);
            }
        }
    }
}
