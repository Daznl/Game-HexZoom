using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using SimPlanet;

/// <summary>
/// One race's technology: the tree with eras across and branches down (known, being learned, not yet possible, closed), what each
/// technology does, how it is learned, where this race got it and the buildings it allows; and the Buildings view, what the race can
/// raise and what each of the rest still needs. The definitions are the simulation's fixed tables; what the race has of them comes
/// in the snapshot.
/// </summary>
public partial class TechnologyPanel : VBoxContainer
{
    public event Action? Asked;

    private static readonly Color KnownColour = new Color("#2f6b3a");
    private static readonly Color LearningColour = new Color("#2a466e");
    private static readonly Color LockedColour = new Color(0.16f, 0.17f, 0.2f);
    private static readonly Color ClosedColour = new Color("#4a2626");
    private static readonly Color ProgressColour = new Color("#7bdff2");
    private const string BuildingColour = "#d4a373";

    private static readonly Dictionary<string, Color> Branches = new()
    {
        { "Food", new Color("#9ef01a") }, { "Animals", new Color("#ff8c61") }, { "Crafting", new Color("#ffd166") },
        { "Building", new Color("#d4a373") }, { "Exploration", new Color("#4cc9f0") }, { "Society", new Color("#f497da") },
        { "Warfare", new Color("#ef476f") }, { "Magic", new Color("#b8b8ff") },
    };

    private sealed class Card
    {
        public Control Panel = null!;
        public StyleBoxFlat Style = null!;
        public Label Name = null!;
        public ProgressBar Bar = null!;
    }

    private OptionButton _race = null!;
    private Button _treeButton = null!, _buildingsButton = null!;
    private RichTextLabel _summary = null!, _details = null!, _buildings = null!;
    private SplitContainer _split = null!;
    private ScrollContainer _scroll = null!;
    private Control _buildingsBox = null!;
    private readonly Dictionary<string, Card> _cards = new();
    private TechView? _view;
    private string? _selected;
    private bool _showBuildings;
    private int _chosen;

    private static TechnologyTree Tree => TechnologyTree.Standard;
    private static BuildingCatalogue Catalogue => BuildingCatalogue.Standard;

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 6);
        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 8);
        AddChild(top);
        _race = Ui.Options(i => Choose(i));
        _race.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        _race.CustomMinimumSize = new Vector2(160, 0);
        top.AddChild(_race);
        _treeButton = Ui.Button("Tree", () => ShowBuildings(false), "", toggle: true);
        _buildingsButton = Ui.Button("Buildings", () => ShowBuildings(true), "", toggle: true);
        top.AddChild(_treeButton);
        top.AddChild(_buildingsButton);
        _summary = Ui.Rich(false);
        _summary.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _summary.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        top.AddChild(_summary);

        _split = new SplitContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        AddChild(_split);
        var left = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 2.2f };
        _split.AddChild(left);
        _scroll = new ScrollContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        left.AddChild(_scroll);
        _buildings = Ui.Rich();
        _buildings.MetaClicked += meta => Select(meta.AsString());
        _buildingsBox = Ui.Wrap(_buildings);
        left.AddChild(_buildingsBox);
        _details = Ui.Rich();
        _details.MetaClicked += meta => Select(meta.AsString());
        var side = Ui.Wrap(_details);
        side.CustomMinimumSize = new Vector2(280, 150);
        _split.AddChild(side);
        Resized += Arrange;
        ShowBuildings(false);
    }

    // Side by side where there is room for both, one above the other where there isn't.
    private void Arrange()
    {
        bool above = Size.X < 1000;
        if (_split.Vertical != above) _split.Vertical = above;
    }

    public void Reset()
    {
        _view = null;
        _chosen = 0;
        _selected = null;
        if (_summary == null) return;
        _summary.Text = "";
        Ui.Keep(_details, "");
        Ui.Keep(_buildings, "");
        _race.Clear();
    }

    public void Fill(PanelQuery query) => query.TechRace = _chosen;

    public void Choose(int race)
    {
        _chosen = race;
        if (_race.ItemCount > race) _race.Selected = race;
        Asked?.Invoke();
    }

    public void ShowBuildings(bool show)
    {
        _showBuildings = show;
        _treeButton.SetPressedNoSignal(!show);
        _buildingsButton.SetPressedNoSignal(show);
        _scroll.Visible = !show;
        _buildingsBox.Visible = show;
        Refresh();
    }

    /// <summary>Shows a technology's details, and brings it into sight in the tree.</summary>
    public void Select(string id)
    {
        if (Tree.Get(id) == null) return;
        _selected = id;
        if (_showBuildings) ShowBuildings(false);
        else Refresh();
        if (_cards.TryGetValue(id, out Card? card)) _scroll.CallDeferred(ScrollContainer.MethodName.EnsureControlVisible, card.Panel);
    }

    public void Show(TechView? view, SimSnapshot snapshot)
    {
        Ui.Offer(_race, snapshot.Races.Select(r => r.Name).ToList(), _chosen);
        if (view == null || view.Race != _chosen) return;
        _view = view;
        if (_cards.Count == 0) Build(); // the tables are only read once the simulation has sent something, so they are loaded
        Refresh();
    }

    private void Build()
    {
        var grid = new GridContainer { Columns = Tree.Eras.Count + 1, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 4);
        grid.AddThemeConstantOverride("v_separation", 6);
        _scroll.AddChild(grid);
        grid.AddChild(new Control());
        foreach (string era in Tree.Eras)
        {
            var head = Ui.Label(era, Colors.White, Ui.Font + 1);
            head.HorizontalAlignment = HorizontalAlignment.Center;
            grid.AddChild(head);
        }
        foreach (string branch in Tree.Categories)
        {
            var label = Ui.Label(branch, Branches.GetValueOrDefault(branch, Ui.Text), Ui.Small);
            label.VerticalAlignment = VerticalAlignment.Top;
            grid.AddChild(label);
            for (int era = 0; era < Tree.Eras.Count; era++)
            {
                var cell = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
                cell.AddThemeConstantOverride("separation", 3);
                foreach (TechnologyDefinition tech in Tree.Technologies.Where(t => t.Category == branch && t.Era == era)) cell.AddChild(MakeCard(tech));
                grid.AddChild(cell);
            }
        }
    }

    private Control MakeCard(TechnologyDefinition tech)
    {
        var style = Ui.Box(LockedColour, 4, 3);
        style.ContentMarginTop = style.ContentMarginBottom = 2;
        var buildings = Allows(tech.Id).ToList();
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(104, 0), MouseFilter = MouseFilterEnum.Pass };
        panel.TooltipText = $"{tech.Name}\n{tech.Description}" + (buildings.Count > 0 ? "\n\nBuildings: " + string.Join(", ", buildings.Select(b => b.Name)) : "");
        panel.AddThemeStyleboxOverride("panel", style);
        panel.GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) { _selected = tech.Id; Refresh(); }
        };
        var box = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        box.AddThemeConstantOverride("separation", 1);
        panel.AddChild(box);
        var name = Ui.Label(tech.Name, Ui.Text, Ui.Small);
        name.ClipText = true;
        name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        box.AddChild(name);
        if (buildings.Count > 0)
        {
            var allows = Ui.Label(buildings.Count == 1 ? "+ " + buildings[0].Name : $"+ {buildings.Count} buildings", new Color(BuildingColour), Ui.Small - 2);
            allows.ClipText = true;
            allows.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            box.AddChild(allows);
        }
        var bar = new ProgressBar { CustomMinimumSize = new Vector2(0, 3), ShowPercentage = false, MaxValue = 1, Step = 0.001, MouseFilter = MouseFilterEnum.Ignore };
        var back = Ui.Box(new Color(0, 0, 0, 0.35f), 0, 0);
        var fill = Ui.Box(ProgressColour, 0, 0);
        bar.AddThemeStyleboxOverride("background", back);
        bar.AddThemeStyleboxOverride("fill", fill);
        box.AddChild(bar);
        _cards[tech.Id] = new Card { Panel = panel, Style = style, Name = name, Bar = bar };
        return panel;
    }

    private static IEnumerable<BuildingDefinition> Allows(string tech) => Catalogue.Buildings.Where(b => b.AllRequirements.Contains(tech));

    private TechStatus Status(string id) => _view != null && _view.Techs.TryGetValue(id, out TechStatus s) ? s : default;
    private bool Knows(string id) => Status(id).State == 2;

    private void Refresh()
    {
        if (_view == null) return;
        foreach (var (id, card) in _cards)
        {
            TechStatus s = Status(id);
            card.Style.BgColor = s.State switch { 2 => KnownColour, 1 => LearningColour, 3 => ClosedColour, _ => LockedColour };
            bool selected = id == _selected;
            card.Style.SetBorderWidthAll(selected ? 2 : 0);
            card.Style.BorderColor = Ui.Gold;
            card.Name.AddThemeColorOverride("font_color", s.State == 0 ? Ui.Dim : Ui.Text);
            card.Bar.Visible = s.State == 1 && s.Progress > 0;
            card.Bar.Value = s.Progress;
        }
        _summary.Text = _view.Started
            ? $"Era [b]{_view.Era}[/b]   Known [b]{_view.KnownCount}[/b] of {Tree.Technologies.Count}   Rule [b]{_view.Government}[/b]   Races met [b]{_view.Contacts}[/b]"
            : $"{_view.RaceName} arrive in year {_view.StartYear}.";
        Ui.Keep(_details, _selected != null && Tree.Get(_selected) is TechnologyDefinition def ? Details(def) : Overview());
        if (_showBuildings) Ui.Keep(_buildings, Buildings());
    }

    private string Overview()
    {
        var sb = new StringBuilder();
        sb.Append("Races learn by doing: gathering, hunting, mining, building, exploring, living together, hardship and meeting other races. ");
        sb.Append("Click a technology to see how.\n");
        sb.Append("[color=#5fbf6f]■[/color] known  [color=#5a8fd0]■[/color] being learned or possible  [color=#777]■[/color] not yet possible  [color=#ef476f]■[/color] closed\n\n");
        sb.Append("[b]What it gives them[/b]\n");
        if (_view!.Bonuses.Count == 0) sb.Append("  nothing yet\n");
        foreach (string line in _view.Bonuses) sb.Append($"  • {line}\n");
        if (_view.Activities.Count > 0) sb.Append($"\n[b]What they do most[/b]\n  {string.Join(", ", _view.Activities)}\n");
        sb.Append("\n[b]Discoveries[/b]\n");
        if (_view.Discoveries.Count == 0) sb.Append("  none yet\n");
        foreach (var (year, id, from) in _view.Discoveries)
            sb.Append($"  Y{year}  [url={id}]{Tree.Get(id).Name}[/url]{(from == null ? "" : $" [color=#999](from the {from})[/color]")}\n");
        return sb.ToString();
    }

    private string Details(TechnologyDefinition def)
    {
        TechStatus s = Status(def.Id);
        var sb = new StringBuilder();
        sb.Append($"[b]{def.Name}[/b]   [color={Ui.Hex(Branches.GetValueOrDefault(def.Category, Ui.Text))}]{def.Category}[/color], {Tree.Eras[def.Era]} era\n");
        sb.Append($"[i]{def.Description}[/i]\n");
        sb.Append(s.State switch
        {
            2 => s.From != null ? $"[color=#9ef01a]Known: learned from the {s.From} in year {s.Year}[/color]"
                : s.Year >= 0 ? $"[color=#9ef01a]Known: found out themselves in year {s.Year}[/color]" : "[color=#9ef01a]Known[/color]",
            1 => $"[color=#7bdff2]Being learned: {s.Progress:P0}[/color]",
            3 => "[color=#ef476f]Closed: this race chose another government[/color]",
            _ => s.Progress > 0 ? $"[color=#999]Waiting ({s.Progress:P0} learned)[/color]" : "[color=#999]Not yet possible[/color]",
        } + "\n");

        if (def.Effects.Count > 0)
        {
            sb.Append("\n[b]What it does[/b]\n");
            foreach (var (key, value) in def.Effects) sb.Append($"  • {TechEffect.Describe(key, value)}\n");
        }
        foreach (string unlock in def.Unlocks) sb.Append($"  • {unlock}\n");

        var buildings = Allows(def.Id).ToList();
        if (buildings.Count > 0)
        {
            sb.Append("\n[b]Buildings it allows[/b]\n");
            foreach (BuildingDefinition b in buildings)
            {
                sb.Append($"  • [color={BuildingColour}]{b.Name}[/color]: {Role(b)}   {Count(b)}\n");
                var others = b.AllRequirements.Where(id => id != def.Id).Distinct().ToList();
                if (others.Count > 0) sb.Append($"      with {string.Join(", ", others.Select(Link))}\n");
            }
        }

        sb.Append("\n[b]Learned by[/b]\n  ");
        sb.Append(string.Join(", ", def.LearnedBy.OrderByDescending(kv => kv.Value).Select(kv => TechEffect.DescribeActivity(kv.Key))));
        sb.Append(def.Insight ? "\n" : " (only these, or another race)\n");
        if (def.Requires.Count > 0 || def.RequiresAny.Count > 0 || def.MinPopulation > 0 || def.MinTowns > 0 || def.MinContacts > 0)
        {
            sb.Append("\n[b]Needs[/b]\n");
            foreach (string id in def.Requires) sb.Append($"  • {Link(id)}\n");
            if (def.RequiresAny.Count > 0) sb.Append($"  • one of {string.Join(", ", def.RequiresAny.Select(Link))}\n");
            if (def.MinPopulation > 0) sb.Append($"  • {Met(_view!.People >= def.MinPopulation)}{def.MinPopulation} people[/color]\n");
            if (def.MinTowns > 0) sb.Append($"  • {Met(_view!.Settlements >= def.MinTowns)}{def.MinTowns} settlements[/color]\n");
            if (def.MinContacts > 0) sb.Append($"  • {Met(_view!.Contacts >= def.MinContacts)}{def.MinContacts} other race(s) met[/color]\n");
        }
        var leads = Tree.Technologies.Where(t => t.Requires.Contains(def.Id) || t.RequiresAny.Contains(def.Id)).ToList();
        if (leads.Count > 0) sb.Append($"\n[b]Leads to[/b]\n  {string.Join(", ", leads.Select(t => Link(t.Id)))}\n");
        return sb.ToString();
    }

    private static string Met(bool met) => met ? "[color=#9ef01a]" : "[color=#ef8080]";
    private string Link(string id) => $"[url={id}]{Met(Knows(id))}{Tree.Get(id).Name}[/color][/url]";

    private static string Role(BuildingDefinition b)
    {
        if (b.IsHouse) return $"home for {b.Capacity}";
        if (b.IsWorkplace) return $"workplace for {b.Workers} × {TradeCatalogue.Standard.Trade(b.Trade)?.Title(null) ?? b.Trade}";
        if (b.IsLand) return $"{b.SiteKind} for {b.Slots} workers, out on the land";
        return b.MinTier <= 1 ? "civic, one in every settlement" : $"civic, one in every {Settlements.Tiers[b.MinTier - 1].Name.ToLowerInvariant()} and bigger";
    }

    private string Count(BuildingDefinition b)
    {
        int have = _view!.Built.GetValueOrDefault(b.Id), going = _view.Raising.GetValueOrDefault(b.Id);
        // Land belongs to its tile and isn't counted by kind: only what is being raised is known.
        if (b.IsLand) return going > 0 ? $"{going} being built" : "";
        if (have == 0 && going == 0) return "[color=#999]none built[/color]";
        return $"[color=#9ef01a]{have} built[/color]" + (going > 0 ? $", [color=#7bdff2]{going} going up[/color]" : "");
    }

    private bool Unlocked(BuildingDefinition b) => b.Requires.All(Knows) && (b.RequiresAny.Count == 0 || b.RequiresAny.Any(Knows));

    // What the race can raise, with how many it has; then the rest, closest first, with what each still needs.
    private string Buildings()
    {
        var sb = new StringBuilder();
        var unlocked = Catalogue.Buildings.Where(Unlocked).ToList();
        sb.Append($"[b]{unlocked.Count}[/b] of {Catalogue.Buildings.Count} kinds of building known. Settlements raise them as they need them.\n");
        foreach (var (category, heading) in new[] { ("Housing", "Homes"), ("Workplace", "Workplaces"), ("Civic", "Civic buildings"), ("Land", "Land") })
        {
            var known = unlocked.Where(b => b.Category == category).ToList();
            sb.Append($"\n[b][color={BuildingColour}]{heading}[/color][/b] ({known.Count} of {Catalogue.Buildings.Count(b => b.Category == category)})\n");
            if (known.Count == 0) sb.Append("  none yet\n");
            foreach (BuildingDefinition b in known) sb.Append($"  • [b]{b.Name}[/b]: {Role(b)}   {Count(b)}\n{Extras(b)}");
        }
        var locked = Catalogue.Buildings.Where(b => !Unlocked(b))
            .OrderBy(b => b.Requires.Count(id => !Knows(id)) + (b.RequiresAny.Count > 0 && !b.RequiresAny.Any(Knows) ? 1 : 0))
            .ThenBy(b => b.AllRequirements.Max(id => Tree.Get(id).Era)).ThenBy(b => b.Name).ToList();
        sb.Append($"\n[b]Still to come[/b] ({locked.Count}, closest first)\n");
        foreach (BuildingDefinition b in locked)
        {
            var needs = b.Requires.Select(Link).ToList();
            if (b.RequiresAny.Count > 0) needs.Add("one of " + string.Join(" / ", b.RequiresAny.Select(Link)));
            sb.Append($"  • [b]{b.Name}[/b]: {Role(b)}\n      needs {string.Join(", ", needs)}\n{Extras(b)}");
        }
        return sb.ToString();
    }

    private static string Extras(BuildingDefinition b)
    {
        var sb = new StringBuilder();
        if (b.Effects.Count > 0) sb.Append($"      [color=#aaa]{string.Join(", ", b.Effects.Select(e => TechEffect.Describe(e.Key, e.Value)))}[/color]\n");
        if (b.Replaces != null) sb.Append($"      [color=#aaa]replaces the {Catalogue.Get(b.Replaces)?.Name ?? b.Replaces}[/color]\n");
        string cost = b.Cost.Count == 0 ? "no materials" : string.Join(", ", b.Cost.Select(c => $"{c.Key} {c.Value}"));
        sb.Append($"      [color=#888]costs {cost}, {b.Labour} days of work[/color]\n");
        return sb.ToString();
    }
}
