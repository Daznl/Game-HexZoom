using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using SimPlanet;

/// <summary>
/// Find anyone, living or dead, and read their life. The filtering is done by the simulation between two days and comes back a
/// page at a time, so the list stays quick however many people there are; one person's page is asked for when it is opened.
/// </summary>
public partial class PeoplePanel : VBoxContainer
{
    public event Action? Asked;
    public event Action<int>? Fly;
    public event Action<int, int>? FollowChanged;   // race, id; -1 to stop

    private OptionButton _race = null!, _status = null!, _age = null!, _gender = null!, _town = null!, _work = null!, _calling = null!,
        _level = null!, _family = null!, _cause = null!, _sort = null!;
    private LineEdit _search = null!;
    private Label _summary = null!, _count = null!;
    private ItemList _list = null!;
    private RichTextLabel _page = null!;
    private Button _back = null!, _fly = null!, _follow = null!, _previous = null!, _next = null!;

    private PeopleFilter _filter = new PeopleFilter();
    private IReadOnlyList<PersonLine> _rows = Array.Empty<PersonLine>();
    private IReadOnlyList<(int tile, string name)> _towns = Array.Empty<(int, string)>();
    private IReadOnlyList<(string id, string title)> _kinds = Array.Empty<(string, string)>();
    private PersonKey? _person;
    private PersonView? _view;
    private readonly Stack<PersonKey> _before = new();
    private double _typed = -1;
    private PersonKey? _followed;

    public PersonKey? Followed
    {
        get => _followed;
        set { _followed = value; ShowButtons(); }
    }

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 6);
        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 8);
        AddChild(top);
        _race = Ui.Options(i => ChooseRace(i - 1), "Every race");
        _race.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        _race.CustomMinimumSize = new Vector2(150, 0);
        top.AddChild(_race);
        _search = new LineEdit { PlaceholderText = "Search by name", ClearButtonEnabled = true, CustomMinimumSize = new Vector2(180, 0) };
        _search.TextChanged += _ => _typed = 0.25;
        _search.TextSubmitted += _ => { _typed = -1; Apply(f => f.Name = _search.Text); };
        top.AddChild(_search);
        _summary = Ui.Label("", Ui.Dim);
        _summary.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _summary.ClipText = true;
        top.AddChild(_summary);
        top.AddChild(Ui.Button("Reset", ResetFilters, "Back to everyone alive"));

        var filters = new GridContainer { Columns = 5 };
        filters.AddThemeConstantOverride("h_separation", 4);
        filters.AddThemeConstantOverride("v_separation", 4);
        AddChild(filters);
        _status = Ui.Options(i => Apply(f => f.Status = i), "Alive", "Dead", "Alive or dead");
        _age = Ui.Options(i => Apply(f => f.Age = i), "Any age", "Children", "Adults", "Elders");
        _gender = Ui.Options(i => Apply(f => f.Gender = i), "Either sex", "Male", "Female");
        _town = Ui.Options(i => Apply(f => f.Town = i <= 0 || i > _towns.Count ? -1 : _towns[i - 1].tile), "Anywhere");
        _work = Ui.Options(i => Apply(f => f.Work = i <= 0 ? null : i == 1 ? "" : _kinds[i - 2].id), "Any work now");
        _calling = Ui.Options(i => Apply(f => f.Calling = i <= 0 ? null : i == 1 ? "" : _kinds[i - 2].id), "Any skill");
        _level = Ui.Options(i => Apply(f => f.Level = i - 1), "Any level");
        _family = Ui.Options(i => Apply(f => f.Family = i), "Any family", "Partnered", "Never partnered", "Widowed", "Parents", "No children");
        _cause = Ui.Options(i => Apply(f => f.Cause = i), "Any death", "Accident", "Old age", "Hunger", "Illness", "On an expedition", "Hunting", "In a raid");
        _sort = Ui.Options(i => Apply(f => f.Sort = i), "By name", "Oldest first", "Youngest first", "Newest born", "Highest level", "Most children", "Longest story");
        foreach (OptionButton button in new[] { _status, _age, _gender, _town, _work, _calling, _level, _family, _cause, _sort }) filters.AddChild(button);

        var split = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        split.AddThemeConstantOverride("separation", 8);
        AddChild(split);
        var left = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1, CustomMinimumSize = new Vector2(260, 0) };
        split.AddChild(left);
        var pages = new HBoxContainer();
        _previous = Ui.Button("<", () => Turn(-1), "The page before");
        _next = Ui.Button(">", () => Turn(1), "The next page");
        _count = Ui.Label("", Ui.Dim, Ui.Small);
        _count.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _count.HorizontalAlignment = HorizontalAlignment.Center;
        _count.ClipText = true;
        pages.AddChild(_previous);
        pages.AddChild(_count);
        pages.AddChild(_next);
        left.AddChild(pages);
        _list = new ItemList { SizeFlagsVertical = SizeFlags.ExpandFill, FocusMode = FocusModeEnum.None };
        _list.AddThemeFontSizeOverride("font_size", Ui.Font);
        _list.ItemSelected += i => { if (i >= 0 && i < _rows.Count) Open(new PersonKey(_rows[(int)i].Race, _rows[(int)i].Id), remember: false); };
        left.AddChild(_list);

        var right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.35f };
        split.AddChild(right);
        var buttons = new HBoxContainer();
        _back = Ui.Button("Back", GoBack, "The person before");
        _fly = Ui.Button("Fly to them", () => { if (_view != null && _view.Tile >= 0) Fly?.Invoke(_view.Tile); });
        _follow = Ui.Button("Follow", ToggleFollow, "Keep the map on them as they go about", toggle: true);
        buttons.AddChild(_back);
        buttons.AddChild(_fly);
        buttons.AddChild(_follow);
        right.AddChild(buttons);
        _page = Ui.Rich();
        _page.MetaClicked += meta =>
        {
            if (_person is PersonKey now && int.TryParse(meta.AsString(), out int id)) Open(new PersonKey(now.Race, id), remember: true);
        };
        right.AddChild(Ui.Wrap(_page));
        Reset();
    }

    public void Reset()
    {
        if (_race == null) return;
        _followed = null;
        _person = null;
        _view = null;
        _before.Clear();
        _rows = Array.Empty<PersonLine>();
        _towns = Array.Empty<(int, string)>();
        _list.Clear();
        _count.Text = "";
        _summary.Text = "";
        Ui.Offer(_race, new[] { "Every race" }, 0);
        ResetFilters();
        ShowPage(null);
    }

    private void ResetFilters()
    {
        _filter = new PeopleFilter { Race = _filter.Race };
        _search.Text = "";
        _typed = -1;
        foreach (OptionButton b in new[] { _status, _age, _gender, _town, _work, _calling, _level, _family, _cause, _sort }) b.Selected = 0;
        Asked?.Invoke();
    }

    // A filter is never changed once the simulation has it: a new one replaces it.
    private void Apply(Action<PeopleFilter> change)
    {
        PeopleFilter next = _filter.Copy();
        next.Page = 0;
        change(next);
        _filter = next;
        Asked?.Invoke();
    }

    private void Turn(int by) => Apply(f => f.Page = Math.Max(0, _filter.Page + by));

    public void Search(string name)
    {
        _search.Text = name;
        Apply(f => f.Name = name);
    }

    private void ChooseRace(int race)
    {
        foreach (OptionButton b in new[] { _town, _work, _calling }) b.Selected = 0;
        Apply(f => { f.Race = race; f.Town = -1; f.Work = null; f.Calling = null; });
    }

    public void ShowRace(int race)
    {
        if (_race.ItemCount > race + 1) _race.Selected = race + 1;
        ChooseRace(race);
    }

    public void Tick(double delta)
    {
        if (_typed < 0) return;
        _typed -= delta;
        if (_typed < 0) Apply(f => f.Name = _search.Text);
    }

    public void Fill(PanelQuery query)
    {
        query.People = _filter;
        query.Person = _person;
    }

    public void Open(PersonKey key, bool remember)
    {
        if (remember && _person is PersonKey old && (old.Id != key.Id || old.Race != key.Race)) _before.Push(old);
        _person = key;
        _view = null;
        ShowButtons();
        Asked?.Invoke();
    }

    private void GoBack()
    {
        if (_before.Count == 0) return;
        _person = _before.Pop();
        _view = null;
        ShowButtons();
        Asked?.Invoke();
    }

    private void ToggleFollow()
    {
        if (_person is not PersonKey who) return;
        bool already = _followed is PersonKey f && f.Race == who.Race && f.Id == who.Id;
        if (already) FollowChanged?.Invoke(-1, -1);
        else FollowChanged?.Invoke(who.Race, who.Id);
    }

    private void ShowButtons()
    {
        if (_back == null) return;
        _back.Disabled = _before.Count == 0;
        _fly.Disabled = _view == null || _view.Tile < 0;
        _follow.Disabled = _view == null;
        _follow.SetPressedNoSignal(_person is PersonKey p && _followed is PersonKey f && p.Race == f.Race && p.Id == f.Id);
    }

    public void Show(PanelData data, SimSnapshot snapshot)
    {
        Ui.Offer(_race, new[] { "Every race" }.Concat(snapshot.Races.Select(r => r.Name)).ToList(), _filter.Race + 1);
        if (data.People is PeopleView people && ReferenceEquals(people.Filter, _filter)) ShowList(people);
        if (data.Person is PersonView person && _person is PersonKey key && person.Race == key.Race && person.Id == key.Id) ShowPage(person);
    }

    private void ShowList(PeopleView view)
    {
        _rows = view.Rows;
        _towns = view.Towns;
        _kinds = view.Kinds;
        Ui.Offer(_town, new[] { "Anywhere" }.Concat(_towns.Select(t => t.name)).ToList(),
            1 + Math.Max(-1, _towns.ToList().FindIndex(t => t.tile == _filter.Town)));
        int Chosen(string? id) => id == null ? 0 : id == "" ? 1 : 2 + Math.Max(0, _kinds.ToList().FindIndex(k => k.id == id));
        Ui.Offer(_work, new[] { "Any work now", "Out of work" }.Concat(_kinds.Select(k => k.title)).ToList(), Chosen(_filter.Work));
        Ui.Offer(_calling, new[] { "Any skill", "No skill yet" }.Concat(_kinds.Select(k => k.title)).ToList(), Chosen(_filter.Calling));
        _town.TooltipText = _filter.Race < 0 ? "Choose a race to pick one of its settlements" : "Where they live";
        Ui.Offer(_level, new[] { "Any level" }.Concat(view.Levels).ToList(), _filter.Level + 1);

        _summary.Text = $"{view.Alive:N0} alive   {view.Dead:N0} dead   {view.Masters:N0} masters";
        int first = view.Page * PeopleFilter.PageSize;
        _count.Text = view.Total == 0 ? "Nobody matches" : $"{first + 1:N0}-{first + view.Rows.Count:N0} of {view.Total:N0}";
        _previous.Disabled = view.Page == 0;
        _next.Disabled = first + view.Rows.Count >= view.Total;

        while (_list.ItemCount > _rows.Count) _list.RemoveItem(_list.ItemCount - 1);
        for (int i = 0; i < _rows.Count; i++)
        {
            PersonLine p = _rows[i];
            string text = $"{(p.Alive ? "" : "† ")}{p.Name}, {p.Age}, {p.Role}, {p.Town}";
            if (i >= _list.ItemCount) _list.AddItem(text);
            else if (_list.GetItemText(i) != text) _list.SetItemText(i, text);
            _list.SetItemTooltip(i, _filter.Race < 0 && p.Race < _race.ItemCount - 1 ? $"{text}\nof the {_race.GetItemText(p.Race + 1)}" : text);
            _list.SetItemCustomFgColor(i, !p.Alive ? Ui.Dead : p.Master ? Ui.Gold : Ui.Text);
            bool chosen = _person is PersonKey k && k.Race == p.Race && k.Id == p.Id;
            if (chosen) _list.Select(i);
            else if (_list.IsSelected(i)) _list.Deselect(i);
        }
    }

    private void ShowPage(PersonView? p)
    {
        _view = p;
        ShowButtons();
        if (p == null)
        {
            Ui.Keep(_page, "[color=#999]Pick someone from the list to read their life.[/color]");
            return;
        }
        static string Link(PersonRef r) => $"[url={r.Id}]{(r.Alive ? "" : "† ")}{r.Name}[/url]";
        static string Links(IReadOnlyList<PersonRef> people) => people.Count == 0 ? "[color=#999]none[/color]" : string.Join(", ", people.Select(Link));

        var sb = new StringBuilder();
        sb.Append($"[b]{p.Name}[/b]  [color={Ui.Hex(Ui.RaceText(p.Race))}]{p.RaceName}[/color]\n");
        sb.Append(p.Alive ? "[color=#7bd389]Alive[/color]" : $"[color={Ui.Hex(Ui.Dead)}]{p.Death}[/color]");
        sb.Append($", {p.Gender.ToLowerInvariant()}, age {p.Age} [color=#999](lifespan about {p.LifeSpan})[/color], {p.Arrived}\n");
        if (p.Town != "") sb.Append($"{(p.Alive ? "Lives in" : "Last lived in")} {p.Town}{(p.Home == "" ? "" : $", {(p.Home == "no house" ? "with no house" : "in a " + p.Home)}")}\n");
        if (p.Alive) sb.Append($"[b]Now:[/b] {p.Now}\n");

        sb.Append("\n[b]Work[/b]\n");
        if (p.Alive) sb.Append($"Job: {p.Job}\n");
        if (p.Calling != "") sb.Append($"Skill: [color={(p.Master ? Ui.Hex(Ui.Gold) : "#ffffff")}]{p.Calling}[/color]\n[color=#999]Has done: {string.Join(", ", p.WorkDone)}[/color]\n");
        else sb.Append("[color=#999]No experience yet[/color]\n");

        if (p.Alive) sb.Append($"\n[b]Health[/b]\n{string.Join("\n", p.Health)}\n");

        sb.Append("\n[b]Family[/b]\n");
        sb.Append($"Partner: {(p.Partner is PersonRef partner ? Link(partner) : "[color=#999]none[/color]")}\n");
        sb.Append($"Parents: {Links(p.Parents)}\n");
        sb.Append($"Children ({p.Children.Count}): {Links(p.Children)}\n");
        sb.Append($"Brothers and sisters ({p.Siblings.Count}): {Links(p.Siblings)}\n");
        if (p.StepSiblings.Count > 0) sb.Append($"Half brothers and sisters ({p.StepSiblings.Count}): {Links(p.StepSiblings)}\n");
        if (p.Household.Count > 0) sb.Append($"Lives with: {Links(p.Household)}\n");

        sb.Append($"\n[b]Life[/b] [color=#999]({p.Life.Count} events)[/color]\n");
        foreach (LifeLine e in p.Life)
        {
            string text = e.Text.Replace("{0}", e.Other is PersonRef a ? Link(a) : "someone").Replace("{1}", e.Other2 is PersonRef b ? Link(b) : "someone");
            string? colour = (LifeEventKind)e.Kind switch
            {
                LifeEventKind.Birth or LifeEventKind.Child => "#a0e7a0",
                LifeEventKind.Partner => "#f497da",
                LifeEventKind.Widowed or LifeEventKind.Death => "#e08080",
                LifeEventKind.Level => "#ffd166",
                LifeEventKind.Expedition or LifeEventKind.Moved => "#7bdff2",
                _ => null,
            };
            sb.Append($"[color=#999]{e.Date}[/color]  {(colour == null ? text : $"[color={colour}]{text}[/color]")}\n");
        }
        bool same = _page.GetMeta("who", "").AsString() == $"{p.Race}:{p.Id}";
        _page.SetMeta("who", $"{p.Race}:{p.Id}");
        Ui.Keep(_page, sb.ToString());
        if (!same) Callable.From(() => _page.ScrollToLine(0)).CallDeferred();
    }
}
