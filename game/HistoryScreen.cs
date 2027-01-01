using System.Linq;
using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>The log of the campaign, newest first, with the date once for each day.</summary>
public partial class HistoryScreen : Control
{
    private static readonly string[] Filters = ["all", "operations", "base", "council"];
    private static string _from = "res://GlobeScene.tscn";
    private static string _filter = "all";

    private Campaign _campaign = null!;
    private Localizer _text = null!;
    private VBoxContainer _rows = null!;
    private readonly System.Collections.Generic.Dictionary<string, Button> _buttons = new();

    /// <summary>Opens the log, to go back to this screen afterwards.</summary>
    public static void Open(SceneTree tree, string from)
    {
        _from = from;
        tree.ChangeSceneToFile("res://HistoryScreen.tscn");
    }

    public override void _Ready()
    {
        _campaign = Settings.Campaign!;
        _text = GameFiles.LoadText();
        _text.Use(Settings.Language);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Style.Apply();
        Style.Backdrop(this);

        var margin = new MarginContainer();
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride($"margin_{side}", 10);
        AddChild(margin);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 8);
        margin.AddChild(column);

        var top = new HBoxContainer();
        column.AddChild(top);
        var title = Style.Title(_text.Text("history.title"), 24);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        top.AddChild(title);
        foreach (var filter in Filters)
        {
            var button = new Button { Text = _text.Text($"history.filter.{filter}"), ToggleMode = true, CustomMinimumSize = new Vector2(180, 40) };
            button.Pressed += () =>
            {
                _filter = filter;
                Draw();
            };
            top.AddChild(button);
            _buttons[filter] = button;
        }

        var sheet = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        column.AddChild(sheet);
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        sheet.AddChild(scroll);
        _rows = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(_rows);

        var back = new Button { Text = _text.Text("history.back"), CustomMinimumSize = new Vector2(200, 40), SizeFlagsHorizontal = SizeFlags.ShrinkEnd };
        back.Pressed += () => GetTree().ChangeSceneToFile(_from);
        column.AddChild(back);

        Draw();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Keycode: Key.Escape }) GetTree().ChangeSceneToFile(_from);
    }

    private static string Kind(string key) => key switch
    {
        "news.researched" or "news.made" or "news.built" or "news.arrived" or "news.stalled" or "news.psiTrained"
            or "history.bought" or "history.sold" => "base",
        "news.month" or "news.debt" or "news.fundingUp" or "news.fundingDown" or "news.pact" => "council",
        _ => "operations",
    };

    private static Color Colour(string key) => key switch
    {
        "news.researched" or "history.won" => Style.Brass,
        "history.lost" or "history.fallen" or "news.craftLost" or "news.baseAttack" or "news.debt" or "news.pact" or "news.expired" => Style.Alert,
        _ => Style.Text,
    };

    private void Draw()
    {
        foreach (var (filter, button) in _buttons) button.SetPressedNoSignal(filter == _filter);
        foreach (var child in _rows.GetChildren())
        {
            _rows.RemoveChild(child);
            child.QueueFree();
        }

        var entries = Enumerable.Reverse(_campaign.State.History)
            .Where(e => _filter == "all" || Kind(e.Key) == _filter).ToList();
        if (entries.Count == 0) _rows.AddChild(new Label { Text = _text.Text("history.empty") });

        var day = -1;
        foreach (var entry in entries)
        {
            var first = entry.Day != day;
            if (first && day >= 0) _rows.AddChild(new HSeparator());
            day = entry.Day;

            var row = new HBoxContainer();
            _rows.AddChild(row);
            var date = new Label
            {
                Text = first ? _campaign.DateOf(entry.Day).ToString("yyyy-MM-dd") : "",
                CustomMinimumSize = new Vector2(150, 0),
            };
            date.AddThemeColorOverride("font_color", Style.Dim);
            row.AddChild(date);
            var line = new Label
            {
                Text = _text.Describe(new Notice(entry.Key, entry.Id, entry.Number)),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
            };
            line.AddThemeColorOverride("font_color", Colour(entry.Key));
            row.AddChild(line);
        }
    }
}
