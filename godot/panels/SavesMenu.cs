using System;
using System.Globalization;
using Godot;
using SimPlanet.Saving;

/// <summary>
/// The saved histories of this world, over the game: a list with each one's picture, name, year, people, races and date; Save,
/// Save as, load, delete (which asks first) and how often to autosave. Also the game's message boxes, and the banner that says
/// which history was carried on. It saves and deletes through SimHost; loading and starting anew are main.gd's to do.
/// </summary>
public partial class SavesMenu : Control
{
    [Signal] public delegate void LoadChosenEventHandler(string file);
    [Signal] public delegate void NewChosenEventHandler();
    [Signal] public delegate void SavingEventHandler();           // about to save: main.gd hands over how the screen looks

    private static readonly int[] Intervals = { 0, 5, 10, 25, 50 };

    private SimHost _host = null!;
    private Control _menu = null!, _ask = null!;
    private PanelContainer _window = null!, _banner = null!;
    private readonly VBoxContainer _list = new();
    private readonly LineEdit _name = new() { PlaceholderText = "A name for this history", MaxLength = 60 };
    private OptionButton _interval = null!;
    private Button _save = null!, _saveAs = null!, _yes = null!, _no = null!;
    private Label _current = null!, _asked = null!, _bannerText = null!, _status = null!;
    private Action? _confirmed;

    /// <summary>Whether something is on the screen that takes the mouse and keys (the banner doesn't).</summary>
    public bool IsOpen => _menu.Visible || _ask.Visible;
    public bool BannerShown => _banner.Visible;
    public string Message => _ask.Visible ? _asked.Text : "";

    public void Setup(RefCounted host) => _host = (SimHost)host;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        BuildBanner();
        BuildMenu();
        BuildAsk();
    }

    // ---- The list ----

    private static Control Shade(out PanelContainer window, Color dim)
    {
        var shade = new ColorRect { Color = dim, MouseFilter = MouseFilterEnum.Stop, Visible = false, MouseForcePassScrollEvents = false };
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var middle = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        middle.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        shade.AddChild(middle);
        window = new PanelContainer();
        window.AddThemeStyleboxOverride("panel", Ui.Box(new Color(0.09f, 0.1f, 0.13f, 0.98f), 14, 10));
        middle.AddChild(window);
        return shade;
    }

    private void BuildMenu()
    {
        _menu = Shade(out _window, new Color(0, 0, 0, 0.45f));
        _menu.Name = "Menu";
        AddChild(_menu);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 8);
        _window.AddChild(column);

        var top = new HBoxContainer();
        column.AddChild(top);
        var title = Ui.Label("Saved histories", Ui.Gold, Ui.Big);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        top.AddChild(title);
        top.AddChild(Ui.Button("Close", Close, "Back to the planet (Esc)"));

        _current = Ui.Label("", Ui.Text);
        column.AddChild(_current);
        var saving = new HBoxContainer();
        saving.AddThemeConstantOverride("separation", 8);
        column.AddChild(saving);
        _save = Ui.Button("Save", Save, "Save this history (Ctrl+S)");
        saving.AddChild(_save);
        saving.AddChild(new VSeparator());
        _name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _name.TextSubmitted += _ => SaveAs(false);
        saving.AddChild(_name);
        _saveAs = Ui.Button("Save as", () => SaveAs(false), "Save under this name, which the history goes by from then on (Ctrl+Shift+S)");
        saving.AddChild(_saveAs);

        var more = new HBoxContainer();
        more.AddThemeConstantOverride("separation", 8);
        column.AddChild(more);
        more.AddChild(Ui.Label("Autosave", Ui.Dim));
        _interval = Ui.Options(i => _host.AutosaveYears = Intervals[i]);
        foreach (int years in Intervals) _interval.AddItem(years == 0 ? "never" : $"every {years} years");
        _interval.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        _interval.FitToLongestItem = true;
        _interval.ClipText = false;
        more.AddChild(_interval);
        var note = Ui.Label($"and on leaving; the last {SaveStore.AutosavesKept} of each history are kept", Ui.Dim, Ui.Small);
        note.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        more.AddChild(note);
        more.AddChild(Ui.Button("New history", () => { Close(); EmitSignal(SignalName.NewChosen); }, "Start again on this world, with the seed in the box below"));
        _status = Ui.Label("", Ui.Dim, Ui.Small);
        column.AddChild(_status);

        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        column.AddChild(scroll);
        _list.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _list.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(_list);
    }

    public void Open()
    {
        _window.CustomMinimumSize = new Vector2(Mathf.Min(760, Size.X - 40), Mathf.Min(760, Size.Y - 60));
        _menu.Visible = true;
        _status.Text = "";
        _name.Text = _host.HistoryName;
        Refresh();
    }

    /// <summary>Opens with the name box ready to type a new name.</summary>
    public void OpenToName()
    {
        Open();
        if (_name.Editable) { _name.GrabFocus(); _name.SelectAll(); }
    }

    public void Close()
    {
        _menu.Visible = false;
        _ask.Visible = false;
        _confirmed = null;
        GetViewport()?.GuiReleaseFocus();
    }

    /// <summary>Esc: the question first, then the list, then the banner. False if there was nothing to close.</summary>
    public bool Back()
    {
        if (_ask.Visible) { _ask.Visible = false; _confirmed = null; return true; }
        if (_menu.Visible) { Close(); return true; }
        if (_banner.Visible) { _banner.Visible = false; return true; }
        return false;
    }

    public void Status(string text, bool bad)
    {
        _status.Text = text;
        _status.AddThemeColorOverride("font_color", bad ? Ui.Dead : Ui.Dim);
    }

    public void Refresh()
    {
        if (!_menu.Visible) return;
        bool running = _host.StateCode == 2;
        _current.Text = running ? $"Now playing: {_host.HistoryName}, year {_host.Year}" : "No history is running.";
        _save.Disabled = _saveAs.Disabled = !running;
        _name.Editable = running;
        _interval.Selected = Math.Max(0, Array.IndexOf(Intervals, _host.AutosaveYears));

        foreach (Node row in _list.GetChildren()) { _list.RemoveChild(row); row.QueueFree(); }
        var entries = _host.Entries();
        if (entries.Count == 0) _list.AddChild(Ui.Label("Nothing saved yet for this world.", Ui.Dim));
        foreach (SaveEntry entry in entries) _list.AddChild(Row(entry));
    }

    private Control Row(SaveEntry entry)
    {
        var box = new PanelContainer();
        box.SetMeta("file", entry.File);
        box.AddThemeStyleboxOverride("panel", Ui.Box(new Color(1, 1, 1, 0.05f), 8, 6));
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        box.AddChild(row);
        var picture = new TextureRect
        {
            CustomMinimumSize = new Vector2(104, 92), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, Texture = Picture(entry.Picture),
        };
        row.AddChild(picture);
        var text = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
        row.AddChild(text);
        var name = Ui.Label(entry.Failed ? System.IO.Path.GetFileNameWithoutExtension(entry.File) : entry.Name, Ui.Text, Ui.Big);
        name.ClipText = true;
        text.AddChild(name);
        if (entry.Problem == null)
            text.AddChild(Ui.Label(string.Format(CultureInfo.InvariantCulture, "Year {0}   {1:N0} people   {2} races", entry.Year, entry.People, entry.Races), Ui.Text));
        else text.AddChild(Ui.Label(entry.Problem, Ui.Dead));
        text.AddChild(Ui.Label($"Saved {entry.Saved:yyyy-MM-dd HH:mm}{(entry.Auto ? "   autosave" : "")}", Ui.Dim, Ui.Small));
        var load = Ui.Button("Load", () => { Close(); EmitSignal(SignalName.LoadChosen, entry.File); }, "Carry this history on");
        var delete = Ui.Button("Delete", () => Ask($"Delete '{entry.Name}'{(entry.Auto ? " (an autosave)" : "")}, year {entry.Year}? It can't be undone.", "Delete", () =>
        {
            string why = _host.Delete(entry.File);
            Refresh();
            Status(why == "" ? $"Deleted '{entry.Name}'." : why, why != "");
        }), "Delete this save");
        load.SizeFlagsVertical = delete.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        row.AddChild(load);
        row.AddChild(delete);
        return box;
    }

    private static Texture2D? Picture(byte[]? png)
    {
        if (png == null) return null;
        var image = new Image();
        return image.LoadPngFromBuffer(png) == Error.Ok ? ImageTexture.CreateFromImage(image) : null;
    }

    // ---- Saving ----

    public void Save()
    {
        EmitSignal(SignalName.Saving);
        string why = _host.Save();
        if (why != "") Tell(why);
        else Status("Saving...", false);
    }

    private void SaveAs(bool replace)
    {
        EmitSignal(SignalName.Saving);
        string name = _name.Text, why = _host.SaveAs(name, replace);
        if (why == "exists") Ask($"Replace the save '{name.Trim()}'?", "Replace", () => SaveAs(true));
        else if (why != "") Tell(why);
        else
        {
            _name.ReleaseFocus();
            Status("Saving...", false);
        }
    }

    // ---- Questions and messages ----

    private void BuildAsk()
    {
        _ask = Shade(out PanelContainer window, new Color(0, 0, 0, 0.55f));
        _ask.Name = "Confirm";
        AddChild(_ask);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 12);
        window.AddChild(column);
        _asked = Ui.Label("", Ui.Text, 15);
        _asked.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _asked.CustomMinimumSize = new Vector2(520, 0);
        column.AddChild(_asked);
        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        buttons.AddThemeConstantOverride("separation", 10);
        column.AddChild(buttons);
        _yes = Ui.Button("", () =>
        {
            Action? then = _confirmed;
            _confirmed = null;
            _ask.Visible = false;
            then?.Invoke();
        });
        _no = Ui.Button("Cancel", () => { _confirmed = null; _ask.Visible = false; });
        buttons.AddChild(_yes);
        buttons.AddChild(_no);
    }

    private void Ask(string question, string yes, Action then)
    {
        _asked.Text = question;
        _yes.Text = yes;
        _no.Visible = true;
        _confirmed = then;
        _ask.Visible = true;
    }

    /// <summary>A message the player has to close.</summary>
    public void Tell(string message)
    {
        _asked.Text = message;
        _yes.Text = "OK";
        _no.Visible = false;
        _confirmed = null;
        _ask.Visible = true;
    }

    // ---- The banner ----

    private void BuildBanner()
    {
        _banner = new PanelContainer { Name = "Banner", Visible = false };
        _banner.AddThemeStyleboxOverride("panel", Ui.Box(new Color(0.09f, 0.1f, 0.13f, 0.95f), 8, 8));
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        _banner.AddChild(row);
        _bannerText = Ui.Label("", Ui.Gold, 14);
        row.AddChild(_bannerText);
        row.AddChild(Ui.Button("Other saves", () => { _banner.Visible = false; Open(); }, "All the saved histories (Ctrl+O)"));
        row.AddChild(Ui.Button("New history", () => { _banner.Visible = false; EmitSignal(SignalName.NewChosen); }, "Start again instead. This one stays saved."));
        row.AddChild(Ui.Button("Dismiss", () => _banner.Visible = false));
        AddChild(_banner);
    }

    public void ShowBanner(string text)
    {
        _bannerText.Text = text;
        _banner.Visible = true;
        _banner.Size = Vector2.Zero;
    }

    public void HideBanner() => _banner.Visible = false;

    public override void _Process(double delta)
    {
        if (_banner.Visible) _banner.Position = new Vector2(Mathf.Max(8, (Size.X - _banner.Size.X) / 2), 96);
    }
}
