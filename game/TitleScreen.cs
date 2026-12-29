using System.Linq;
using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

public partial class TitleScreen : Control
{
    public override void _Ready()
    {
        // Fails at startup, with the reason in the log, if the data is invalid.
        GameFiles.LoadWeapons();

        var background = new ColorRect { Color = new Color("101a33") };
        background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(background);

        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 8);
        center.AddChild(column);

        var title = new Label { Text = ProjectSettings.GetSetting("application/config/name").AsString(), HorizontalAlignment = HorizontalAlignment.Center };
        title.AddThemeFontSizeOverride("font_size", 64);
        column.AddChild(title);

        var quit = new Button
        {
            CustomMinimumSize = new Vector2(280, 40),
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
        };
        quit.Pressed += () => GetTree().Quit();
        column.AddChild(quit);

        var start = new Button
        {
            CustomMinimumSize = new Vector2(280, 40),
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
        };
        start.Pressed += () =>
        {
            Settings.Campaign = null;
            Settings.Battle = null;
            GetTree().ChangeSceneToFile("res://EquipScreen.tscn");
        };
        column.AddChild(start);
        column.MoveChild(start, quit.GetIndex());
        start.GrabFocus();

        Button Add()
        {
            var button = new Button { CustomMinimumSize = new Vector2(280, 40), SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
            column.AddChild(button);
            column.MoveChild(button, start.GetIndex());
            return button;
        }

        var resume = Saves.HasCampaign ? Add() : null;
        var fresh = Add();
        var quickLoad = Saves.HasQuickBattle ? Add() : null;
        resume?.GrabFocus();

        var language = new Button
        {
            CustomMinimumSize = new Vector2(280, 40),
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
        };
        column.AddChild(language);
        column.MoveChild(language, quit.GetIndex());

        var mission = new Button
        {
            CustomMinimumSize = new Vector2(280, 40),
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
        };
        column.AddChild(mission);
        column.MoveChild(mission, quit.GetIndex());

        var artTest = new Button { CustomMinimumSize = new Vector2(280, 40), SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        artTest.Pressed += () => GetTree().ChangeSceneToFile("res://ArtTest.tscn");
        column.AddChild(artTest);
        column.MoveChild(artTest, quit.GetIndex());

        var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ShrinkCenter };

        var eased = new CheckButton
        {
            ButtonPressed = Settings.Eased,
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
        };
        eased.Toggled += on => Settings.Eased = on;
        column.AddChild(eased);
        column.MoveChild(eased, quit.GetIndex());

        var night = new CheckButton
        {
            ButtonPressed = Settings.Night,
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
        };
        night.Toggled += on => Settings.Night = on;
        column.AddChild(night);
        column.MoveChild(night, quit.GetIndex());
        column.AddChild(row);
        column.MoveChild(row, quit.GetIndex());

        CheckButton Toggle(bool on, System.Action<bool> changed)
        {
            var toggle = new CheckButton { ButtonPressed = on, SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
            toggle.Toggled += value => changed(value);
            row.AddChild(toggle);
            return toggle;
        }

        var sound = Toggle(Settings.Sound, on => Settings.Sound = on);
        var hints = Toggle(Settings.Hints, on =>
        {
            Settings.Hints = on;
            // Turning them on again shows every hint once more.
            if (on) foreach (var id in Hint.All) Settings.SeeHint(id, false);
        });
        Nightwatch.Game.Sound.Prepare(GetTree());

        var text = GameFiles.LoadText();
        text.Use(Settings.Language);
        var levels = GameFiles.LoadCampaignRules().Difficulties;
        var difficulty = new Button { CustomMinimumSize = new Vector2(280, 40), SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        column.AddChild(difficulty);
        column.MoveChild(difficulty, fresh.GetIndex() + 1);

        // Random first, then each type in turn.
        var types = new System.Collections.Generic.List<string?> { null };
        types.AddRange(GameFiles.LoadMissions().Missions.Select(m => m.Id));

        void Refresh()
        {
            mission.Text = text.Text("title.mission", text.Text($"mission.{Settings.Mission ?? "random"}"));
            start.Text = text.Text("title.start");
            fresh.Text = text.Text("title.campaign");
            difficulty.Text = text.Text("title.difficulty", text.Text($"difficulty.{levels[Settings.Difficulty].Id}"));
            if (resume is not null) resume.Text = text.Text("title.continue");
            if (quickLoad is not null) quickLoad.Text = text.Text("title.loadBattle");
            eased.Text = text.Text("title.eased");
            night.Text = text.Text("title.night");
            sound.Text = text.Text("title.sound");
            hints.Text = text.Text("title.hints");
            quit.Text = text.Text("title.quit");
            artTest.Text = text.Text("title.artTest");
            language.Text = text.Text("title.language", text.Text("language.name"));
        }

        var problem = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        column.AddChild(problem);

        void Open(bool campaign)
        {
            try
            {
                GetTree().ChangeSceneToFile(Saves.Load(campaign));
            }
            catch (System.Exception e)
            {
                GD.PushError(e.ToString());
                problem.Text = text.Text("title.badSave");
            }
        }

        if (resume is not null) resume.Pressed += () => Open(true);
        if (quickLoad is not null) quickLoad.Pressed += () => Open(false);
        var confirming = false;
        fresh.Pressed += () =>
        {
            // A second press is needed to write over a campaign.
            if (Saves.HasCampaign && !confirming)
            {
                confirming = true;
                fresh.Text = text.Text("title.overwrite");
                return;
            }

            Settings.Campaign = GameFiles.NewCampaign(Settings.NewSeed(), Settings.Eased, Settings.Difficulty);
            Settings.Battle = null;
            Settings.Outcome = null;
            Saves.Write();
            GetTree().ChangeSceneToFile("res://GlobeScene.tscn");
        };

        difficulty.Pressed += () =>
        {
            Settings.Difficulty = (Settings.Difficulty + 1) % levels.Count;
            Refresh();
        };

        mission.Pressed += () =>
        {
            Settings.Mission = types[(types.IndexOf(Settings.Mission) + 1) % types.Count];
            Refresh();
        };

        language.Pressed += () =>
        {
            text.Next();
            Settings.Language = text.Language;
            Refresh();
        };
        Refresh();

        var version = new Label { Text = GameInfo.Version };
        version.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight, LayoutPresetMode.Minsize, 16);
        AddChild(version);
    }
}
