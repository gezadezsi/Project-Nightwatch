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
        column.AddThemeConstantOverride("separation", 20);
        center.AddChild(column);

        var title = new Label { Text = ProjectSettings.GetSetting("application/config/name").AsString(), HorizontalAlignment = HorizontalAlignment.Center };
        title.AddThemeFontSizeOverride("font_size", 64);
        column.AddChild(title);

        var quit = new Button
        {
            CustomMinimumSize = new Vector2(240, 56),
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
        };
        quit.Pressed += () => GetTree().Quit();
        column.AddChild(quit);

        var start = new Button
        {
            CustomMinimumSize = new Vector2(240, 56),
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
        };
        start.Pressed += () => GetTree().ChangeSceneToFile("res://EquipScreen.tscn");
        column.AddChild(start);
        column.MoveChild(start, quit.GetIndex());
        start.GrabFocus();

        var language = new Button
        {
            CustomMinimumSize = new Vector2(240, 56),
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
        };
        column.AddChild(language);
        column.MoveChild(language, quit.GetIndex());

        var mission = new Button
        {
            CustomMinimumSize = new Vector2(240, 56),
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
        };
        column.AddChild(mission);
        column.MoveChild(mission, quit.GetIndex());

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

        var text = GameFiles.LoadText();
        text.Use(Settings.Language);

        // Random first, then each type in turn.
        var types = new System.Collections.Generic.List<string?> { null };
        types.AddRange(GameFiles.LoadMissions().Missions.Select(m => m.Id));

        void Refresh()
        {
            mission.Text = text.Text("title.mission", text.Text($"mission.{Settings.Mission ?? "random"}"));
            start.Text = text.Text("title.start");
            eased.Text = text.Text("title.eased");
            night.Text = text.Text("title.night");
            quit.Text = text.Text("title.quit");
            language.Text = text.Text("title.language", text.Text("language.name"));
        }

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
