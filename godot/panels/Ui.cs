using System.Collections.Generic;
using System.Text.RegularExpressions;
using Godot;

/// <summary>The look the panels share with the rest of the game: dark boxes, gold for what is switched on, each race its map colour.</summary>
public static class Ui
{
    public static readonly Color Gold = new Color(1.0f, 0.82f, 0.25f);
    public static readonly Color Text = new Color(0.87f, 0.89f, 0.92f);
    public static readonly Color Dim = new Color(0.58f, 0.61f, 0.66f);
    public static readonly Color Dead = new Color(0.72f, 0.56f, 0.56f);
    public const int Small = 12, Font = 13, Big = 17;

    // The same as RACES in hex_map.gdshader: change them together.
    private static readonly Color[] Races =
    {
        new Color(0.90f, 0.10f, 0.29f), new Color(0.20f, 0.45f, 0.95f), new Color(0.98f, 0.78f, 0.05f), new Color(0.18f, 0.72f, 0.30f),
        new Color(0.60f, 0.12f, 0.78f), new Color(1.00f, 0.50f, 0.10f), new Color(0.10f, 0.88f, 0.92f), new Color(0.96f, 0.25f, 0.85f),
        new Color(0.55f, 0.33f, 0.12f), new Color(0.00f, 0.45f, 0.50f), new Color(0.62f, 0.55f, 1.00f), new Color(0.60f, 0.62f, 0.05f),
        new Color(1.00f, 0.58f, 0.72f), new Color(0.05f, 0.10f, 0.55f), new Color(0.98f, 0.90f, 0.62f), new Color(0.45f, 0.85f, 0.65f),
    };

    public static Color RaceColour(int race) => Races[((race % 16) + 16) % 16];

    /// <summary>A race's colour made light enough to read as text on the dark panels.</summary>
    public static Color RaceText(int race) => RaceColour(race).Lightened(0.3f);

    public static StyleBoxFlat Box(Color background, int margin, int corner = 8)
    {
        var box = new StyleBoxFlat { BgColor = background };
        box.SetCornerRadiusAll(corner);
        box.SetContentMarginAll(margin);
        return box;
    }

    public static Label Label(string text, Color colour, int size = Font)
    {
        var label = new Label { Text = text };
        label.AddThemeColorOverride("font_color", colour);
        label.AddThemeFontSizeOverride("font_size", size);
        return label;
    }

    public static Button Button(string text, System.Action pressed, string tip = "", bool toggle = false)
    {
        var button = new Button { Text = text, FocusMode = Control.FocusModeEnum.None, ToggleMode = toggle, TooltipText = tip };
        button.AddThemeFontSizeOverride("font_size", Font);
        if (toggle)
        {
            var chosen = Box(new Color(Gold, 0.25f), 4, 6);
            chosen.BorderColor = Gold;
            chosen.SetBorderWidthAll(2);
            button.AddThemeStyleboxOverride("pressed", chosen);
            button.AddThemeStyleboxOverride("hover_pressed", chosen);
        }
        button.Pressed += pressed;
        return button;
    }

    public static OptionButton Options(System.Action<int> chosen, params string[] items)
    {
        var button = new OptionButton
        {
            FocusMode = Control.FocusModeEnum.None, ClipText = true, FitToLongestItem = false,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        button.AddThemeFontSizeOverride("font_size", Font);
        foreach (string item in items) button.AddItem(item);
        button.ItemSelected += i => chosen((int)i);
        return button;
    }

    /// <summary>Changes what an OptionButton offers only when it differs, keeping the choice.</summary>
    public static void Offer(OptionButton button, IReadOnlyList<string> items, int chosen)
    {
        bool same = button.ItemCount == items.Count;
        for (int i = 0; same && i < items.Count; i++) same = button.GetItemText(i) == items[i];
        if (!same)
        {
            button.Clear();
            foreach (string item in items) button.AddItem(item);
        }
        if (items.Count > 0) button.Selected = System.Math.Clamp(chosen, 0, items.Count - 1);
    }

    public static RichTextLabel Rich(bool scrolls = true)
    {
        var label = new RichTextLabel
        {
            BbcodeEnabled = true, ScrollActive = scrolls, FitContent = !scrolls,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        };
        label.AddThemeFontSizeOverride("normal_font_size", Font);
        label.AddThemeFontSizeOverride("bold_font_size", Font);
        label.AddThemeFontSizeOverride("italics_font_size", Font);
        label.AddThemeColorOverride("default_color", Text);
        return label;
    }

    /// <summary>Sets a scrolling text without jumping back to the top.</summary>
    public static void Keep(RichTextLabel label, string text)
    {
        if (label.GetMeta("text", "").AsString() == text) return;
        label.SetMeta("text", text);
        double scroll = label.GetVScrollBar().Value;
        label.Text = text;
        Callable.From(() => label.GetVScrollBar().Value = scroll).CallDeferred();
    }

    public static PanelContainer Wrap(Control content, int margin = 8)
    {
        var panel = new PanelContainer { SizeFlagsHorizontal = content.SizeFlagsHorizontal, SizeFlagsVertical = content.SizeFlagsVertical, SizeFlagsStretchRatio = content.SizeFlagsStretchRatio };
        panel.AddThemeStyleboxOverride("panel", Box(new Color(0.14f, 0.15f, 0.19f), margin, 6));
        panel.AddChild(content);
        return panel;
    }

    public static Tree Table()
    {
        var tree = new Tree
        {
            HideRoot = true, FocusMode = Control.FocusModeEnum.None, SelectMode = Tree.SelectModeEnum.Row,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        };
        tree.AddThemeFontSizeOverride("font_size", Font);
        tree.AddThemeFontSizeOverride("title_button_font_size", Small);
        tree.AddThemeConstantOverride("v_separation", 2);
        tree.AddThemeConstantOverride("h_separation", 4);
        return tree;
    }

    private static readonly Regex ColourTag = new Regex("<color=([^>]+)>");

    /// <summary>The simulation writes its colours as Unity did: &lt;color=lime&gt;.</summary>
    public static string BbCode(string unity) => ColourTag.Replace(unity ?? "", "[color=$1]").Replace("</color>", "[/color]");

    private static readonly Regex AnyTag = new Regex("<[^>]+>");
    public static string Plain(string unity) => AnyTag.Replace(unity ?? "", "");

    public static string Hex(Color colour) => "#" + colour.ToHtml(false);
}
