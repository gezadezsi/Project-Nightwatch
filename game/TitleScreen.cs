using System.Collections.Generic;
using System.Linq;
using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>The main menu, with a page for quick battles and one for settings.</summary>
public partial class TitleScreen : Control
{
    private Localizer _text = null!;
    private VBoxContainer _column = null!;
    private Label _problem = null!;
    private string _page = "main";

    public override void _Ready()
    {
        // Fails at startup, with the reason in the log, if the data is invalid.
        GameFiles.LoadWeapons();

        Style.Apply();
        Style.Backdrop(this, 0);
        Nightwatch.Game.Sound.Prepare(GetTree());
        _text = GameFiles.LoadText();
        _text.Use(Settings.Language);

        // The menu stands at the left, clear of the picture's middle.
        var side = new CenterContainer { Position = new Vector2(36, 0) };
        side.SetAnchor(Side.Bottom, 1);
        AddChild(side);
        var panel = new PanelContainer();
        side.AddChild(panel);
        _column = new VBoxContainer { CustomMinimumSize = new Vector2(360, 0) };
        _column.AddThemeConstantOverride("separation", 10);
        panel.AddChild(_column);

        var version = new Label { Text = GameInfo.Version };
        version.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight, LayoutPresetMode.Minsize, 16);
        AddChild(version);

        Show("main");
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape } && _page != "main") Show("main");
    }

    /// <summary>Builds a page afresh, so that every text follows the language chosen.</summary>
    private void Show(string page, string? focus = null)
    {
        _page = page;
        foreach (var child in _column.GetChildren())
        {
            _column.RemoveChild(child);
            child.QueueFree();
        }

        var name = page == "main" ? ProjectSettings.GetSetting("application/config/name").AsString() : _text.Text($"title.{page}");
        var title = Style.Title(name.ToUpperInvariant(), 28);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        _column.AddChild(title);
        _column.AddChild(new HSeparator());

        switch (page)
        {
            case "quick": Quick(focus); break;
            case "settings": Options(focus); break;
            default: Main(focus); break;
        }
    }

    private Button Add(string text, System.Action pressed, bool focus = false)
    {
        var button = new Button { Text = text, CustomMinimumSize = new Vector2(340, 40), SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        button.Pressed += pressed;
        _column.AddChild(button);
        if (focus) button.GrabFocus();
        return button;
    }

    private void Main(string? focus)
    {
        if (Saves.HasCampaign) Add(_text.Text("title.continue"), () => Open(true), focus is null);

        var confirming = false;
        Button fresh = null!;
        fresh = Add(_text.Text("title.campaign"), () =>
        {
            // A second press is needed to write over a campaign.
            if (Saves.HasCampaign && !confirming)
            {
                confirming = true;
                fresh.Text = _text.Text("title.overwrite");
                return;
            }

            Settings.Campaign = GameFiles.NewCampaign(Settings.NewSeed(), Settings.Eased, Settings.Difficulty);
            Settings.Battle = null;
            Settings.Outcome = null;
            Saves.Write();
            GetTree().ChangeSceneToFile("res://GlobeScene.tscn");
        }, focus is null && !Saves.HasCampaign);

        Add(_text.Text("title.quick"), () => Show("quick"), focus == "quick");
        Add(_text.Text("title.settings"), () => Show("settings"), focus == "settings");
        Add(_text.Text("title.quit"), () => GetTree().Quit());

        _problem = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        _column.AddChild(_problem);
    }

    private void Quick(string? focus)
    {
        Add(_text.Text("title.start"), () =>
        {
            Settings.Campaign = null;
            Settings.Battle = null;
            GetTree().ChangeSceneToFile("res://EquipScreen.tscn");
        }, focus is null);

        // Random first, then each type in turn.
        var types = new List<string?> { null };
        types.AddRange(GameFiles.LoadMissions().Missions.Select(m => m.Id));
        Add(_text.Text("title.mission", _text.Text($"mission.{Settings.Mission ?? "random"}")), () =>
        {
            Settings.Mission = types[(types.IndexOf(Settings.Mission) + 1) % types.Count];
            Show("quick", "mission");
        }, focus == "mission");
        Add(_text.Text("title.time", _text.Text(Settings.Night ? "time.night" : "time.day")), () =>
        {
            Settings.Night = !Settings.Night;
            Show("quick", "time");
        }, focus == "time");
        if (Saves.HasQuickBattle) Add(_text.Text("title.loadBattle"), () => Open(false));
        Add(_text.Text("title.back"), () => Show("main", "quick"));

        _problem = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        _column.AddChild(_problem);
    }

    private void Options(string? focus)
    {
        var levels = GameFiles.LoadCampaignRules().Difficulties;

        // One press moves a setting on to its next value.
        void Choice(string id, string label, System.Action next) =>
            Add(label, () =>
            {
                next();
                Show("settings", id);
            }, focus == id);

        string OnOff(bool on) => _text.Text(on ? "title.on" : "title.off");

        Choice("language", _text.Text("title.language", _text.Text("language.name")), () =>
        {
            _text.Next();
            Settings.Language = _text.Language;
        });
        Choice("difficulty", _text.Text("title.difficulty", _text.Text($"difficulty.{levels[Settings.Difficulty].Id}")),
            () => Settings.Difficulty = (Settings.Difficulty + 1) % levels.Count);
        Choice("damage", _text.Text("title.damage", _text.Text(Settings.Eased ? "title.damageEased" : "title.damageOriginal")),
            () => Settings.Eased = !Settings.Eased);
        Choice("sound", _text.Text("title.sound", OnOff(Settings.Sound)), () => Settings.Sound = !Settings.Sound);
        Choice("hints", _text.Text("title.hints", OnOff(Settings.Hints)), () =>
        {
            Settings.Hints = !Settings.Hints;
            // Turning them on again shows every hint once more.
            if (Settings.Hints) foreach (var id in Hint.All) Settings.SeeHint(id, false);
        });

        var note = new Label
        {
            Text = _text.Text("title.settingsNote"),
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(340, 0),
        };
        note.AddThemeFontSizeOverride("font_size", 13);
        note.AddThemeColorOverride("font_color", Style.Dim);
        _column.AddChild(note);

        Add(_text.Text("title.back"), () => Show("main", "settings"), focus is null);
    }

    private void Open(bool campaign)
    {
        try
        {
            GetTree().ChangeSceneToFile(Saves.Load(campaign));
        }
        catch (System.Exception e)
        {
            GD.PushError(e.ToString());
            _problem.Text = _text.Text("title.badSave");
        }
    }
}
